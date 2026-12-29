using OZGL4.Monsters;
using System;
using System.Linq;
using UnityEngine.Rendering;
using UnityEngine;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    internal sealed partial class BossField
    {
        // A clipped camera volume sampled against the wing tips and the arena floor.
        Material mistMaterial;
        Mesh windVolume;
        Texture3D windNoise;
        Transform heroSpine, heroChest, heroNeck, heroLeft, heroRight;
        readonly Vector3[] windCorners = new Vector3[4];
        static readonly int[] windQuad =
        {
            0,
            2,
            1,
            1,
            2,
            3
        };
        void InitWind()
        {
            var wind = Resources.Load<Shader>("GameLab/Boss/Squall");
            if (!wind || !wind.isSupported || !SystemInfo.supports3DTextures)
                return;
            mistMaterial = new Material(wind)
            {
                hideFlags = HideFlags.HideAndDontSave,
                renderQueue = 3048
            };
            windVolume = new Mesh()
            {
                hideFlags = HideFlags.HideAndDontSave
            };
            windVolume.MarkDynamic();
            const int resolution = 64;
            windNoise = new Texture3D(resolution, resolution, resolution, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear
            };
            var data = new Color32[resolution * resolution * resolution];
            var rng = new System.Random(35671);
            for (int i = 0; i < data.Length; i++)
                data[i] = new Color32((byte)rng.Next(256), (byte)rng.Next(256), (byte)rng.Next(256), 255);
            windNoise.SetPixels32(data);
            windNoise.Apply(false, true);
            mistMaterial.SetTexture("_Curl", windNoise);
            var cam = lens.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            bool hasDepth = cam && cam.requiresDepthTexture;
            mistMaterial.SetVector("_Options", new Vector4(hasDepth ? 1 : 0, cam && cam.requiresColorTexture ? 1 : 0, 0, 0));
            var hero = actors.player;
            var joints = hero.GetComponentsInChildren<Transform>(true);
            Transform HeroJoint(HumanBodyBones key, params string[] names)
            {
                var anim = hero.GetComponentsInChildren<Animator>(true).FirstOrDefault(b => b && b.isHuman && b.isActiveAndEnabled);
                var b = anim ? anim.GetBoneTransform(key) : null;
                if (b)
                    return b;
                return joints.FirstOrDefault(t => t.gameObject.activeInHierarchy && names.Any(v => t.name.EndsWith(v, StringComparison.OrdinalIgnoreCase)));
            }

            heroSpine = HeroJoint(HumanBodyBones.Spine, "Spine1", "Spine", "spine_01");
            heroChest = HeroJoint(HumanBodyBones.Chest, "Chest", "Spine2", "spine_02", "spine1");
            heroNeck = HeroJoint(HumanBodyBones.Neck, "Neck", "neck_01");
            heroLeft = HeroJoint(HumanBodyBones.LeftUpperArm, "LeftArm", "LUpperArm");
            heroRight = HeroJoint(HumanBodyBones.RightUpperArm, "RightArm", "RUpperArm");
        }

        void DisposeWind()
        {
            if (windVolume)
                UnityEngine.Object.Destroy(windVolume);
            if (mistMaterial)
                UnityEngine.Object.Destroy(mistMaterial);
            if (windNoise)
                UnityEngine.Object.Destroy(windNoise);
        }

        void DrawPressure(Vector3 basePos, Vector3 aim, Vector3 side, float runway, float pressure, float travel, float now, float charge, float fall, float outflow, float blast, float follow)
        {
            if (!mistMaterial)
                return;
            if (pressure < .002f || outflow < .002f || fall + charge < .005f)
                return;
            float s = travel * runway;
            Vector3 Local(Vector3 p)
            {
                Vector3 vec = p - basePos;
                return new Vector3(Vector3.Dot(vec, aim), vec.y, Vector3.Dot(vec, side));
            }

            var one = Local(beat.WingTip(true));
            var two = Local(beat.WingTip(false));
            if (one.z < two.z)
            {
                var z = two;
                two = one;
                one = z;
            }

            mistMaterial.SetVector("_Source", basePos);
            mistMaterial.SetVector("_Axis", new Vector4(aim.x, 0, aim.z, runway));
            mistMaterial.SetVector("_Side", side);
            mistMaterial.SetVector("_NearWing", one);
            mistMaterial.SetVector("_FarWing", two);
            mistMaterial.SetVector("_Storm", new Vector4(1, pressure, 1, now));
            mistMaterial.SetVector("_Wake", new Vector4(charge, fall, 1, outflow));
            mistMaterial.SetVector("_Arrival", new Vector4(s, travel, blast, follow));
            Vector2 lower = Vector2.one, upper = Vector2.zero;
            for (int k = 0; k < 8; k++)
            {
                var p = basePos + aim * ((k & 1) != 0 ? Max(4.6f, s + 3.3f) : -3.6f) + Vector3.up * ((k & 2) != 0 ? (charge > .001f ? 8.5f : 4.27f) : -.06f) + side * ((k & 4) != 0 ? 7.01f : -7.01f);
                var q = (Vector2)lens.WorldToViewportPoint(p);
                lower = Vector2.Min(lower, q);
                upper = Vector2.Max(upper, q);
            }

            lower = Vector2.Max(Vector2.zero, lower);
            upper = Vector2.Min(Vector2.one, upper);
            for (int i = 0; i < 4; i++)
                windCorners[i] = lens.ViewportToWorldPoint(new Vector3((i & 1) > 0 ? upper.x : lower.x, (i & 2) > 0 ? upper.y : lower.y, Max(lens.nearClipPlane + .5f, 2.1f)));
            windVolume.Clear();
            windVolume.vertices = windCorners;
            windVolume.triangles = windQuad;
            var draw = new RenderParams(mistMaterial)
            {
                camera = lens,
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false,
                lightProbeUsage = LightProbeUsage.Off
            };
            Graphics.RenderMesh(draw, windVolume, 0, Matrix4x4.identity);
        }

        void BendHero(Vector3 axis, float u, float contact, float pressure, bool stopped)
        {
            if (!beat.Landed)
                return;
            var x = Max(0, u - contact);
            var kick = (1 - Ease(.025f, .158f, x)) * (1 + .28f * Sin(x * 87));
            var catchUp = Ease(.09f, .159f, x) * (1 - Ease(.166f, .273f, x));
            var amount = pressure * (stopped ? .443f : .93f);
            var push = Vector3.Cross(Vector3.up, axis);
            float thrust = amount * (kick - .27f * catchUp);
            Tilt(heroSpine, push, 13.4f * thrust);
            Tilt(heroSpine, Vector3.up, -7 * thrust);
            Tilt(heroChest, push, 8.25f * thrust);
            Tilt(heroNeck, -push, 4.14f * thrust);
            if (!stopped)
            {
                Tilt(heroLeft, -axis, 11.68f * thrust);
                Tilt(heroRight, axis, 11.22f * thrust);
            }
        }
    }
}
