using UnityEngine;
using System;

namespace OZGL4.Monsters
{
    internal sealed class WraithSeal : BladeParticles
    {
        readonly Vector4[] samples;
        internal WraithSeal(KnightRegalia data) : base(data.seal)
        {
            samples = data.charge;
        }

        public Vector4 At(float clock)
        {
            float t = Mathf.Clamp(clock, 0, samples.Length - 1);
            int n = (int)t;
            return Vector4.Lerp(samples[n], samples[Math.Min(n + 1, samples.Length - 1)], t - n);
        }

        void Floor(int k, Vector3 origin, Vector3 right, Vector3 front, float radius, float angle, Color c, float amount)
        {
            if (amount < .001f)
                return;
            Vector3 x = (right * Mathf.Cos(angle) + front * Mathf.Sin(angle)) * (1.44f * radius);
            Vector3 y = (front * Mathf.Cos(angle) - right * Mathf.Sin(angle)) * (1.44f * radius);
            for (int i = 0; i < 4; i++)
            {
                int a = i >> 1, b = i % 2;
                V(origin + x * (2 * a - 1) + y * (2 * b - 1), Vector3.up, a, b, 0, k < 6 ? -1 : -2, c, amount);
                spans.Add(new Vector2(.5f, 0));
            }

            Q(k);
        }

        internal void Draw(float clock, int active, Vector3[] ground, Vector3 side, Vector3 face, MonsterSpeedProfile pr)
        {
            Clear();
            var tip = pr.SwordTip;
            var grip = pr.Emitter;
            var s = At(clock);
            Color hue = new(.00025f, .00028f, .00032f), edge = new(.0016f, .0017f, .0018f);
            float charge = s.x, mark = s.y, flash = s.z, open = s.w;
            float t = clock / 60f;
            float length = Vector3.Distance(tip, grip);
            float filled = Mathf.SmoothStep(0, 1, Mathf.Clamp01((clock - 4f) / 35f));
            pr.SetBlade(charge, Mathf.Lerp(.32f, length + .4f, filled));
            if (charge > .01f && filled > .025f)
            {
                Vector3 dir = (tip - grip).normalized, root = grip + dir * .28f;
                var ax = Vector3.Cross(dir, face);
                if (ax.sqrMagnitude < .015f)
                    ax = Vector3.Cross(dir, side);
                ax.Normalize();
                var cross = Vector3.Cross(ax, dir);
                Vector3 end = Vector3.Lerp(root, tip, filled);
                const float scale = 1.17f;
                Strip(9, root - dir * .1f, end + dir * .24f, .54f * scale, hue, charge * .91f);
                Strip(2, end + dir * .08f, root - dir * .12f, .55f * scale, edge, charge * .75f);
                Strip(0, root, end, .3f, hue, .47f * charge);
                for (int j = 0; j < 22; j++)
                {
                    float u = Mathf.Repeat(R(51 + j) + t * (.77f + R(j) * .54f), 1);
                    float a = R(21 + j) * 6.283f + 2.51f * t + u * 3;
                    Vector3 off = ax * Mathf.Cos(a) + cross * Mathf.Sin(a);
                    float trail = Mathf.Sin(Mathf.PI * u), reach = (.045f + .128f * u) * scale;
                    Vector3 p = Vector3.Lerp(root, end, u) + off * reach + Vector3.up * (.14f * u);
                    float heat = charge * trail;
                    if (j % 2 == 0)
                    {
                        Vector3 drift = dir * .33f + Vector3.up * .23f + off * .09f;
                        Strip(9, p - drift * .65f, p + drift * .53f, .24f * scale, hue, .65f * heat);
                    }

                    float size = (.15f + .19f * R(j + 24)) * scale;
                    Strip(8, p - dir * size * .48f, p + dir * size * .59f, size, hue, .76f * heat);
                }

                for (int j = 0; j < 32; j++)
                {
                    float v = Mathf.Repeat(R(j) * .96f + t * (.74f + R(j + 4) * .4f), 1);
                    float phi = j * 2.4f + t * 1.2f;
                    var pos50 = Vector3.Lerp(root, end, R(39 + j)) + (ax * Mathf.Cos(phi) + cross * Mathf.Sin(phi)) * v * .36f * scale + Vector3.up * v * .38f;
                    Strip(3, pos50, pos50 + Vector3.up * .104f + ax * (R(j + 90) - .5f) * .08f, .041f, hue, charge * 1.75f * Mathf.Sin(v * Mathf.PI));
                }
            }

            if (mark > .001f)
            {
                for (int i = 0; i < 3; i++)
                {
                    if ((active & (1 << i)) == 0)
                        continue;
                    var center = ground[i] + Vector3.up * .009f;
                    float size = 1.156f * (.63f + .37f * open);
                    float spin = (1 - open) * .61f + (clock - 88) * .0026f;
                    float brightness = mark * (1 + .044f * Mathf.Sin(9 * t + i));
                    Floor(6, center, side, face, size, 0, hue, brightness * .50f + flash * .11f);
                    Floor(4, center, side, face, size, spin, edge, brightness * 1.42f);
                    Floor(5, center, side, face, size, -spin * .68f, hue, brightness * 1.31f);
                    Floor(7, center, side, face, (.61f + open * .78f), 0, hue, flash * .66f);
                    float decay = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(93, 129, clock));
                    for (int j = 0; j < 34 && decay > .002f; j++)
                    {
                        int h = i * 39 + j;
                        float angle = R(h + 34) * Mathf.PI * 2;
                        float u = Mathf.Clamp01((clock - 77 - 5.71f * R(h + 81)) / (15 + 23 * R(h + 7)));
                        float speed = Mathf.Sin(u * Mathf.PI);
                        var lift = Vector3.up * (.36f + .55f * R(h + 22));
                        var outward = side * Mathf.Cos(angle + u * .23f) + face * Mathf.Sin(angle + u * .23f);
                        var p = center + outward * (size * (.72f + .23f * R(44 + h))) + lift * (1 - (1 - u) * (1 - u));
                        float m = speed * decay * brightness;
                        if (j % 3 == 0)
                            Strip(1, p - lift * (u * .57f), p + lift * .18f, .25f, hue, 1.3f * m);
                        if (j % 2 == 0)
                            Strip(8, p - lift * .36f, p + lift * .29f, .49f, hue, m * .6f);
                        Strip(3, p - lift * .073f, p + lift * (.044f + R(h + 81) * .082f), .04f, edge, 1.84f * m);
                    }
                }
            }

            Flush();
        }
    }
}
