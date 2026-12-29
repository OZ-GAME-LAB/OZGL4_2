using OZGL4.Monsters;
using System.Collections.Generic;
using System;
using UnityEngine.Rendering;
using UnityEngine;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    internal sealed partial class BossField
    {
        Material streakMaterial;
        Mesh streakMesh;
        readonly List<Vector3> streakPoints = new();
        readonly List<Color> streakColors = new();
        readonly List<Vector4> streakUv = new();
        readonly List<int> streakIndices = new();
        void InitStreaks()
        {
            if (streakMaterial)
                return;
            var settings = Resources.Load<Material>("GameLab/Boss/Tendrils");
            if (!settings)
                return;
            streakMaterial = new Material(settings)
            {
                hideFlags = HideFlags.HideAndDontSave,
                renderQueue = 3051
            };
            streakMesh = new Mesh()
            {
                hideFlags = HideFlags.HideAndDontSave
            };
            streakMesh.MarkDynamic();
            var data = lens.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            streakMaterial.SetFloat("_HasScene", data && data.requiresColorTexture ? 1 : 0);
        }

        void DisposeStreaks()
        {
            if (streakMesh)
                UnityEngine.Object.Destroy(streakMesh);
            if (streakMaterial)
                UnityEngine.Object.Destroy(streakMaterial);
        }

        void Ribbon(Func<float, Vector3> point, Func<float, Vector3> half, int mode, float phase, Color tone, float opacity, int amount = 24)
        {
            if (opacity < .003f || streakPoints.Count > 63000)
                return;
            InitStreaks();
            if (!streakMaterial)
                return;
            tone.a = opacity;
            for (int i = 0; i <= amount; i++)
            {
                float t = i / (float)amount;
                var p = point(t);
                var v = half(t);
                int n = streakPoints.Count;
                streakPoints.Add(p - v);
                streakPoints.Add(p + v);
                streakUv.Add(new Vector4(t, 0, mode, phase));
                streakUv.Add(new Vector4(t, 1, mode, phase));
                streakColors.Add(tone);
                streakColors.Add(tone);
                if (i == 0)
                    continue;
                streakIndices.Add(n - 2);
                streakIndices.Add(n);
                streakIndices.Add(n - 1);
                streakIndices.Add(n - 1);
                streakIndices.Add(n);
                streakIndices.Add(n + 1);
            }
        }

        void Glint(Vector3 at, float r, float spin, int mode, float travel, Color tint, float power)
        {
            if (power < .004f || r <= 0)
                return;
            var x = lens.transform.right;
            var y = lens.transform.up;
            var a = x * Cos(spin) + y * Sin(spin);
            var b = y * Cos(spin) - x * Sin(spin);
            Ribbon(t => at + a * ((t * 2 - 1) * r), t => b * r, mode, travel, tint, power, 1);
        }

        void Trace(Func<float, Vector3> p, float size, int mode, float phase, Color tint, float opacity, int count = 24)
        {
            if (opacity < .002f)
                return;
            var e = lens.transform.forward;
            Vector3 Wide(float t)
            {
                var delta = p(Min(1, t + .01f)) - p(Max(0, t - .01f));
                return Vector3.Cross(e, delta).normalized * (size * (.37f + .63f * Sin(PI * t)));
            }

            Ribbon(p, Wide, mode, phase, tint, opacity, count);
        }

        void FlushStreaks()
        {
            if (!streakMesh || !streakMaterial || streakPoints.Count == 0)
                return;
            streakMesh.Clear();
            streakMesh.SetVertices(streakPoints);
            streakMesh.SetUVs(0, streakUv);
            streakMesh.SetColors(streakColors);
            streakMesh.SetTriangles(streakIndices, 0);
            var draw = new RenderParams(streakMaterial)
            {
                camera = lens,
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false,
                lightProbeUsage = LightProbeUsage.Off
            };
            Graphics.RenderMesh(draw, streakMesh, 0, Matrix4x4.identity);
            streakPoints.Clear();
            streakColors.Clear();
            streakIndices.Clear();
            streakUv.Clear();
        }

        float Scatter(float seed) => Repeat(Sin(seed * 7.399f + .47f) * 16829.441f, 1);
        void DrainTrails(Vector3 source, Vector3 dest, float sec)
        {
            var x = lens.transform.right;
            var y = lens.transform.up;
            var z = -lens.transform.forward;
            var icy = new Color(.126f, .72f, 1.64f);
            var e = new Color(.44f, 1.24f, 2.05f);
            for (int i = 0; i < drainCount; i++)
            {
                float side = i == 0 ? 1 : -1;
                float time = sec - i * .117f;
                float gain = Ease(.104f, .234f, time) * (1 - Ease(.72f, .872f, time));
                float v = Ease(.107f, .735f, time);
                Vector3 Tour(float u)
                {
                    float f = Sin(u * PI);
                    return Vector3.Lerp(source, dest, u) + y * f * (side > 0 ? .635f : -.84f) + x * f * (.34f * side + .784f) + z * f * (2.39f + .19f * side) + y * (.23f * Sin(u * PI * 2.4f) * f);
                }

                var p = Tour(v);
                var total = Min(.62f, v);
                Vector3 Track(float u) => Tour(v - total * (1 - u));
                Trace(Track, .318f, 0, sec * 6 + i, icy, gain * 1.05f);
                Trace(Track, .083f, 2, sec * 4 + i, e, gain * .88f);
                Glint(p, .51f, 0, 5, sec, icy, gain * .97f);
                Glint(p, .24f, 0, 5, sec, new Color(1.53f, 2.1f, 2.55f), gain);
                for (int j = 0; j < 14; j++)
                {
                    float q = Scatter(j + 9 * i);
                    var d = Track(q);
                    float a = j * 4.39f + sec * 5;
                    d += (x * Cos(a) + y * Sin(a)) * .23f * (1 - q * q);
                    Glint(d, .064f + .05f * Scatter(j + 6), 0, 5, sec, e, gain * .81f * q);
                }
            }
        }
    }
}
