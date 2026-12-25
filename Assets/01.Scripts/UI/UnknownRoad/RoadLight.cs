using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    // 한 메시에서 금가루, 광환, 수면 파문을 그린다. 개별 파티클 오브젝트는 만들지 않는다.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class RoadLight : MaskableGraphic
    {
        RoadKind kind;
        Vector2 at, burstAt;
        Color tint;
        float clock, elapsed = 10, power;
        bool result, reduced;
        static readonly Color Gold = new Color32(255, 202, 108, 255);

        internal void Present(RoadKind page, Vector2 focus, bool done, bool reduce)
        {
            kind = page;
            at = focus;
            result = done;
            reduced = reduce;
            elapsed = 10;
            signing = -1;
            SetVerticesDirty();
        }

        internal void Burst(Vector2 p, Color c, float strength)
        {
            burstAt = p;
            tint = c;
            power = strength;
            elapsed = 0;
        }

        void Update()
        {
            if (reduced) return;
            clock += Time.unscaledDeltaTime;
            elapsed += Time.unscaledDeltaTime;
            SetVerticesDirty();
        }

        static Vector2 Polar(float a) => new Vector2(Mathf.Cos(a), Mathf.Sin(a));
        static Vector2 Point(Vector2 p) => new Vector2(p.x - 960, 540 - p.y);
        static Color Fade(Color c, float opacity) { c.a *= Mathf.Clamp01(opacity); return c; }

        static void Line(VertexHelper vh, Vector2 a, Vector2 b, float width, Color start, Color end)
        {
            var side = Vector2.Perpendicular(b - a).normalized * (width * .5f);
            int v = vh.currentVertCount;
            vh.AddVert(Point(a + side), start, Vector2.zero);
            vh.AddVert(Point(a - side), start, Vector2.zero);
            vh.AddVert(Point(b - side), end, Vector2.zero);
            vh.AddVert(Point(b + side), end, Vector2.zero);
            vh.AddTriangle(v, v+1, v+2);
            vh.AddTriangle(v, v+2, v+3);
        }

        static void Star(VertexHelper vh, Vector2 p, float r, Color c)
        {
            for (int j = 0; j < 4; j++)
            {
                var d = Polar(j * Mathf.PI / 2 + .19f);
                Line(vh, p, p + d * r * (j % 2 == 0 ? .72f : 1), Mathf.Max(1, r * .18f), c, Fade(c, 0));
            }
        }

        static void Arc(VertexHelper vh, Vector2 p, float radius, float height, float start, float span, Color c, float width)
        {
            var size = new Vector2(radius, height);
            var a = p + Polar(start) * size;
            for (int i = 1; i <= 64; i++)
            {
                var b = p + Polar(start + span * i / 64) * size;
                Line(vh, a, b, width, Fade(c, (i - 1) / 64f), Fade(c, i / 64f));
                a = b;
            }
        }

        float signing = -1;
        readonly Vector2[] trace = new Vector2[15];
        int samples;
        Vector2 imprint;

        internal void Seal(Vector2 center, Vector2 target, float phase)
        {
            if (reduced) return;
            if (signing < 0) samples = 0;
            for (int i = Mathf.Min(trace.Length - 1, samples); i > 0; i--) trace[i] = trace[i - 1];
            samples = Mathf.Min(samples + 1, trace.Length);
            trace[0] = center;
            imprint = target;
            signing = phase;
            SetVerticesDirty();
        }

        void SealLight(VertexHelper vh)
        {
            float t = signing;
            if (t < 0)
            {
                if (result) return;
                float cycle = Mathf.Repeat(clock * .48f, 1);
                Arc(vh, at, 48 + cycle * 19, 48 + cycle * 19, clock, 6.28f,
                    Fade(Gold, .67f * Mathf.Sin(Mathf.PI * cycle)), 1.6f);
                return;
            }
            float fade = 1 - Mathf.SmoothStep(0, 1, (t - .35f) / .13f);
            if (fade > 0)
            {
                for (int i = 1; i < samples; i++)
                {
                    float f = 1 - i / (float)samples;
                    var d = trace[i] - trace[0];
                    if (d.sqrMagnitude < 10609 || (trace[i-1] - trace[0]).sqrMagnitude < 9216) continue;
                    var c = Fade(Gold, f * fade);
                    Line(vh, trace[i-1], trace[i], 13 * f, Fade(c,.24f), Fade(c,.08f));
                    Line(vh, trace[i-1], trace[i], 2.7f, c, Fade(c,.8f));
                    Star(vh, trace[i] + Polar(i * 2.4f) * (38 * (1 - f)), 9 * f, c);
                }
                var p = trace[0];
                float size = Mathf.Lerp(79 + 18 * Mathf.Sin(t * 7.65f), 39, Mathf.SmoothStep(0,1,(t - .31f) * 10));
                for (int i = 0; i < 2; i++)
                {
                    float a = t * 9 + i * Mathf.PI;
                    Arc(vh, p, size, size, a - 2.2f, 2.2f, Fade(Gold, fade), 2);
                    Star(vh, p + Polar(a) * size, 12, Fade(Color.white, fade));
                }
            }
            if (t < .41f) return;
            float age = Mathf.Clamp01((t - .41f) / .48f);
            float expand = 1 - Mathf.Pow(1 - age, 4);
            float power = (1 - age) * (1 - age);
            float radius = 37 + 74 * expand;
            RunMapInk.Disc(vh, Point(imprint), radius, Fade(Gold, .54f * power), 0);
            RunMapInk.Disc(vh, Point(imprint), 55 * (1 - expand), Fade(Color.white, power), .1f);
            for (int i = 0; i < 4; i++)
            {
                float angle = i * Mathf.PI / 2 + age * .34f;
                Arc(vh, imprint, radius, radius, angle - 1.46f, 1.38f, Fade(Gold, power), 2.2f);
                Arc(vh, imprint, radius - 7, radius - 7, angle - 1.43f, 1.3f, Fade(Color.white, .7f * power), 1);
                var atEdge = imprint + Polar(angle) * (radius - 3);
                Star(vh, atEdge, 21 * power + 3, Fade(Color.white, power));
                for (int k = 1; k < 8; k++)
                {
                    var d = Polar(angle - k * Mathf.PI / 16);
                    Line(vh, imprint + d * (radius + 2), imprint + d * (radius + (k == 4 ? 14 : 6)),
                        1.8f, Fade(Gold, power), Fade(Gold, power * .45f));
                }
            }
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (kind == 0 || reduced) return;
            float t = clock;
            for (int i = 1; i <= 33; i++)
            {
                float f = Mathf.Repeat(i * .619f + t * (.045f + i % 5 * .007f), 1);
                var pos = new Vector2(60 + i * 433 % 1792 + 19 * Mathf.Sin(t + i), 1010 - f * 964);
                Star(vh, pos, 3 + i % 6, Fade(Gold, .53f * Mathf.Sin(Mathf.PI * f)));
            }
            if (kind is RoadKind.Enchant or RoadKind.Thread)
            {
                var center = kind == RoadKind.Thread ? new Vector2(1245, 418) : at;
                float r = kind == RoadKind.Thread ? 160 : 129;
                for (int i = 0; i < 2; i++)
                {
                    float a = t * .94f + i * Mathf.PI;
                    Arc(vh, center, r, r, a - 1.9f, 1.9f, Fade(Gold, .78f), 1.7f);
                    Star(vh, center + Polar(a) * r, 14, Color.white);
                }
            }
            if (kind == RoadKind.Well && result)
                for (int i = 0; i < 3; i++)
                {
                    float f = Mathf.Repeat(t * .32f + i / 3f, 1);
                    Arc(vh, new Vector2(1210, 662), f * 400, f * 38, -t, 6.28f,
                        Fade(Color.cyan, .27f * Mathf.Sin(f * Mathf.PI)), 2);
                }
            if (!result && kind == RoadKind.Thread)
            {
                var last = at + new Vector2(49, 17);
                for (int k = 1; k <= 52; k++)
                {
                    float a = k / 52f;
                    var next = at + new Vector2(49 + 54 * a + 8 * Mathf.Sin(7 * a + t),
                        17 + 23 * a + 10 * Mathf.Sin(5 * a - .5f * t) * a);
                    Line(vh, last, next, 2.1f, Gold, Fade(Gold, .8f));
                    last = next;
                }
                Star(vh, last, 16 + 7 * Mathf.Sin(5 * t), Color.white);
            }
            if (!result && kind is RoadKind.Well or RoadKind.Gems)
            {
                var p = new Vector2(at.x, kind == RoadKind.Well ? 566 : 552);
                Line(vh, p - Vector2.right * 109, p, 2, Fade(Gold, 0), Gold);
                Line(vh, p + Vector2.right * 109, p, 2, Fade(Gold, 0), Gold);
                Star(vh, p, 11, Color.white);
            }
            if (kind == RoadKind.Sign) SealLight(vh);
            else if (!result)
            {
                var p = at + Polar(t * .86f) * (kind == RoadKind.Well ? 64 : 83);
                Star(vh, p, 10 + 9 * Mathf.Sin(t * 3), Fade(Color.white, .86f));
            }
            float age = elapsed / .94f;
            if (age >= 1) return;
            float scale = 1 - Mathf.Pow(1 - age, 3);
            Arc(vh, burstAt, 165 * power * scale, 165 * power * scale, 0, 6.28f, Fade(tint, 1 - scale), 5);
            for (int i = 0; i < 38; i++)
            {
                var d = Polar(i * 2.4f);
                var p = burstAt + d * ((53 + i * 71 % 192) * power * scale) + Vector2.up * (age * age * 82);
                Color c = Fade(i % 4 == 1 ? Color.white : tint, 1 - age);
                Line(vh, p, p - d * (44 * (1 - scale)), 2.1f, c, Fade(c, 0));
                Star(vh, p, (1 - age) * (7 + i % 11), c);
            }
        }
    }
}
