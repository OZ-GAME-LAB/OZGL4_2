using UnityEngine;
using System;
using System.Collections.Generic;

namespace OZGL4.Monsters
{
    internal sealed class FlameTrail : BladeParticles
    {
        readonly List<(Vector3 lo, Vector3 high)> past = new(15);
        int hit = -1, previous = -1;
        Vector3 spark, bladeDir;
        public FlameTrail(Material[] mats) : base(mats)
        {
        }

        public override void Hide()
        {
            base.Hide();
            past.Clear();
            hit = previous = -1;
        }

        public void Draw(Vector3 hilt, Vector3 tip, float power, bool contact, int n)
        {
            if (power < .01f)
            {
                Hide();
                return;
            }

            var root = Vector3.Lerp(hilt, tip, .245f);
            if (previous == n && past.Count > 0)
                past[0] = (root, tip);
            else
            {
                if (previous >= 0 && n > previous + 1)
                {
                    var last = past[0];
                    for (int i = Math.Max(previous + 1, n - 13); i < n; i++)
                    {
                        float u = (float)(i - previous) / (n - previous);
                        past.Insert(0, (Vector3.Lerp(last.lo, root, u), Vector3.Lerp(last.high, tip, u)));
                    }
                }

                past.Insert(0, (root, tip));
                if (past.Count > 14)
                    past.RemoveRange(14, past.Count - 14);
            }

            previous = n;
            if (contact && hit < 0)
            {
                spark = tip;
                bladeDir = (tip - root).normalized;
                hit = n;
            }

            Clear();
            var(a, b) = past[0];
            var dir = (b - a).normalized;
            float t = n / 60f;
            var axis = Vector3.Cross(dir, Vector3.forward).normalized;
            if (axis.sqrMagnitude < .001f)
                axis = Vector3.right;
            var up = Vector3.Cross(dir, axis);
            var hue = new Color(.84f, .158f, .024f);
            var edge = new Color(1, .38f, .043f);
            var core = Color.Lerp(edge, Color.white, .61f);
            float flash = hit < 0 ? 0 : Mathf.Exp(-(n - hit) * .27f);
            float p = power * (1 + .2f * flash);
            float slip = Mathf.PingPong(t * 1.45f, .34f);
            Strip(0, a - dir * .09f, b + dir * .095f, .76f, hue, .54f * p, 2);
            Strip(0, a, b + dir * .13f, .262f, edge, .55f * p, 2);
            Strip(0, a, b + dir * .12f, .32f, core, 2.35f * p, 0);
            Strip(2, a, b + dir * .18f, .52f, hue, 1.1f * p, 1, slip, slip + .65f);
            Strip(1, b + dir * .1f, a, .74f, edge, 1.02f * p, 0, slip, slip + .65f);
            Mist(b, .54f, hue, p * .99f);
            for (int j = 0; j < 27; j++)
            {
                float phase = Mathf.Repeat(t * (1.03f + R(j) * .44f) + R(j + 9), 1);
                var rim = Vector3.Lerp(a, b, phase);
                float ang = R(j + 3) * 6.28f + t * 4;
                var v = (axis * Mathf.Cos(ang) + up * Mathf.Sin(ang));
                var pt = rim + v * (.04f + R(j + 7) * .185f) + Vector3.up * (.15f * phase);
                float dim = Mathf.Sin(phase * Mathf.PI) * p;
                if (j % 2 == 0)
                    Strip(3, pt - dir * .13f, pt + dir * .19f + Vector3.up * .23f, .285f, edge, 2.1f * dim);
                else
                    Strip(0, pt, pt + dir * (.035f + R(j + 7) * .102f), .018f + R(j) * .013f, core, dim * 2.17f, 2);
            }

            float speed = 0;
            for (int i = 1; i < past.Count; i++)
                speed += Vector3.Distance(past[i].high, past[i - 1].high);
            float sweep = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.92f, 2.98f, speed)) * p;
            if (hit >= 0)
                sweep *= 1 - Mathf.SmoothStep(0, 1, (n - hit) / 15f);
            Vector3 SamplePoint(float f, bool top)
            {
                Vector3 Pt(int k)
                {
                    var pair = past[Mathf.Clamp(k, 0, past.Count - 1)];
                    return top ? pair.high : pair.lo;
                }

                int i = Mathf.FloorToInt(f);
                float u = f - i;
                var l = Pt(i - 1);
                var c = Pt(i);
                var d = Pt(i + 1);
                var r = Pt(i + 2);
                return c + .5f * u * ((d - l) + u * ((2 * l - 5 * c + 4 * d - r) + u * (3 * (c - d) + r - l)));
            }

            for (int i = 0; i < (past.Count - 1) * 4; i++)
            {
                for (int mode = 0; mode < 3; mode++)
                {
                    for (int j = i; j <= i + 1; j++)
                    {
                        var basePos = SamplePoint(j * .25f, false);
                        var tipPos = SamplePoint(j * .25f, true);
                        float dt = j * .25f / Mathf.Max(1, past.Count - 1), fade = Mathf.Pow(1 - dt, 1.85f) * sweep;
                        var delta = tipPos - basePos;
                        spans.Add(new Vector2(dt, 1));
                        spans.Add(new Vector2(dt, 1));
                        var col = mode == 0 ? hue : mode == 1 ? edge : core;
                        float bottom = mode == 0 ? .23f : mode == 1 ? .56f : .95f;
                        bottom = Mathf.Lerp(bottom, 1, Mathf.SmoothStep(0, 1, dt));
                        float alpha = mode == 0 ? 1.13f : mode == 1 ? 1.64f : 2.3f;
                        int style = mode == 2 ? 2 : 1;
                        V(basePos + delta * bottom, dir, .09f + .9f * dt, 0, 0, style, col, fade * alpha);
                        V(tipPos + delta * .03f, dir, .09f + .9f * dt, 1, 0, style, col, fade * alpha);
                    }

                    Q(mode == 0 ? 2 : mode == 1 ? 4 : 0);
                }
            }

            if (hit >= 0 && n - hit < 20)
            {
                float age = (n - hit) / 20f;
                Mist(spark, .86f, edge, flash * 1.4f);
                Mist(spark, .51f, core, flash * 1.88f);
                Strip(0, spark - Vector3.right * .7f, spark + Vector3.right * .7f, .143f, core, flash * 1.5f);
                for (int i = 0; i < 25; i++)
                {
                    var launch = (new Vector3(2 * R(i + 23) - 1, 2 * R(i + 11) - .85f, 2 * R(i + 47) - 1) - bladeDir * .15f).normalized;
                    float range = (.37f + R(i + 89) * .74f) * (1 - Mathf.Pow(1 - age, 2.5f));
                    var at = spark + launch * range - Vector3.up * age * age * .33f;
                    Strip(0, at, at + launch * ((1 - age) * .14f + .04f), .038f, i % 3 == 0 ? core : edge, p * (1 - age) * 3f, 2);
                }
            }

            Flush();
        }
    }
}
