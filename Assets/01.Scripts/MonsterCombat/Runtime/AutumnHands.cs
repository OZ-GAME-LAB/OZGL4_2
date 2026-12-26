using System;
using UnityEngine;
using System.Linq;
using static UnityEngine.Mathf;
using U = UnityEngine.Object;

namespace OZGL4.Monsters
{
    internal sealed class AutumnHands : IDisposable
    {
        readonly SkinnedMeshRenderer skin;
        readonly Material shell, trail;
        readonly GameObject target, veil;
        readonly Mesh stream;
        const int strands = 28, steps = 17;
        readonly Vector3[] pts = new Vector3[strands * (steps + 1) * 2];
        readonly Color[] mask = new Color[strands * (steps + 1) * 2];
        internal AutumnHands(Animator model, Shader fx)
        {
            var source = model.GetComponentsInChildren<SkinnedMeshRenderer>()
               .Where(s => s.enabled && s.sharedMesh).OrderByDescending(s => s.sharedMesh.vertexCount).FirstOrDefault();
            if (!source)
                throw new System.IO.InvalidDataException("Missing guard renderer");
            shell = new Material(fx);
            trail = new Material(fx);
            trail.SetFloat("_PassFX", 1);
            target = new GameObject("Arm coating");
            target.transform.SetParent(source.transform, false);
            target.layer = source.gameObject.layer;
            skin = target.AddComponent<SkinnedMeshRenderer>();
            skin.sharedMesh = source.sharedMesh;
            skin.bones = source.bones;
            skin.rootBone = source.rootBone;
            skin.sharedMaterials = Enumerable.Repeat(shell, source.sharedMesh.subMeshCount).ToArray();
            skin.localBounds = source.localBounds;
            skin.forceMatrixRecalculationPerRender = true;
            skin.updateWhenOffscreen = true;
            skin.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            veil = new GameObject("Soft dispersal");
            veil.layer = target.layer;
            var draw = veil.AddComponent<MeshRenderer>();
            draw.sharedMaterial = trail;
            draw.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            stream = new Mesh();
            stream.MarkDynamic();
            veil.AddComponent<MeshFilter>().sharedMesh = stream;
            var uv = new Vector2[pts.Length];
            var tri = new int[steps * strands * 6];
            int cursor = 0;
            for (int j = 0; j < strands; j++)
            for (int k = 0; k <= steps; k++)
            {
                int v = 2 * (j * (steps + 1) + k);
                uv[v] = new Vector2(0, k / (float)steps);
                uv[v + 1] = new Vector2(1, k / (float)steps);
                if (k > 0)
                {
                    tri[cursor++] = v - 2;
                    tri[cursor++] = v;
                    tri[cursor++] = v + 1;
                    tri[cursor++] = v - 2;
                    tri[cursor++] = v + 1;
                    tri[cursor++] = v - 1;
                }
            }
            stream.vertices = pts;
            stream.uv = uv;
            stream.colors = mask;
            stream.triangles = tri;
        }
        static float E(float a, float b, float t) => SmoothStep(0, 1, InverseLerp(a, b, t));
        internal void Hide()
        {
            if (target)
                target.SetActive(false);
            if (veil)
                veil.SetActive(false);
        }
        internal void Show(TreantGuardPose pose, float f, Camera eye)
        {
            if (!target.activeSelf)
            {
                target.SetActive(true);
                veil.SetActive(true);
            }
            shell.SetVector("_Left", pose.left.position);
            shell.SetVector("_Right", pose.right.position);
            shell.SetVector("_HandL", pose.palmL.position);
            shell.SetVector("_HandR", pose.palmR.position);
            var deep = new Color(.069f, .025f, .003f);
            var light = new Color(.85f, .46f, .127f);
            float pulse = E(10, 35, f) * E(112, 79, f) * (.73f + .35f * E(61, 38, f));
            void Paint(Material m, float v)
            {
                m.SetFloat("_TimeFrame", f);
                m.SetFloat("_Gain", v);
                m.SetVector("_Hot", (Vector4)light);
                m.SetVector("_Cool", (Vector4)deep);
            }
            Paint(shell, pulse * .72f);
            Paint(trail, .41f * E(15, 39, f) * E(122, 79, f));
            var cam = eye.transform;
            for (int n = 0; n < strands; n++)
            {
                var el = (n % 2 == 0 ? pose.left : pose.right).position;
                var palm = (n % 2 == 0 ? pose.palmL : pose.palmR).position;
                float seed = Repeat(.618034f * n + .128f, 1), offset = Repeat(.40379f * n + .68f, 1);
                float angle = n * 2.4f + f * .026f;
                var dir = (palm - el).normalized;
                var across = Vector3.Cross(dir, cam.forward).normalized;
                var normal = Vector3.Cross(dir, across);
                var origin = Vector3.LerpUnclamped(el, palm, .25f + seed * .97f) + (normal * Cos(angle) + across * Sin(angle)) * .34f - cam.forward * .116f;
                var away = Vector3.ProjectOnPlane(origin - pose.chest.position, Vector3.up).normalized;
                float drift = 1.04f * (.63f + offset * .92f);
                float scatter = E(66, 107, f);
                for (int j = 0; j <= steps; j++)
                {
                    float v = j / (float)steps;
                    float wav = Sin(6.62f * v + angle - f * .097f);
                    var side = cam.right * (Cos(n * 1.63f) + wav * .47f);
                    var p = origin + (Vector3.up * (.65f + seed * .73f) + side * .47f + away * .36f) * (v * drift + scatter * .63f * v) +
                         cam.right * (.24f * Sin(n * 1.48f + v * 5.2f - f * .041f) * v) + across * .17f * wav * v;
                    var u = cam.right * (.16f + .165f * offset) * (1 - .57f * v) + cam.up * (.077f * wav);
                    int idx = 2 * (n * (steps + 1) + j);
                    pts[idx] = p - u;
                    pts[idx + 1] = p + u;
                    mask[idx] = mask[idx + 1] = new Color(seed, (.26f + .41f * offset) * (.8f + .2f * Sin(n + f * .09f)), 0, 1);
                }
            }
            stream.vertices = pts;
            stream.colors = mask;
            stream.RecalculateBounds();
        }
        public void Dispose()
        {
            if (veil)
                U.Destroy(veil);
            if (target)
                U.Destroy(target);
            U.Destroy(stream);
            U.Destroy(shell);
            U.Destroy(trail);
        }
    }
}
