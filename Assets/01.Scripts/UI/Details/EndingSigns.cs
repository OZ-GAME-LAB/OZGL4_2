using UnityEngine;
using static GameLab.UI.Details.Inlay;

namespace GameLab.UI.Details
{
    public sealed partial class UiDetails
    {
        static float DurationOfMark(EndArt art) => art switch
        {
            EndArt.Rain => 1.04f,
            EndArt.Bread => .92f,
            EndArt.Bell => 1.12f,
            EndArt.Ink => .91f,
            _ => 1.1f
        };
        // Each curve has a changing nib width and a single feathered strip on both sides.
        // Share the same section at adjoining segments to avoid bright seams on oblique lines.
        readonly struct PenSection
        {
            readonly Vector2 l, inside, outside, r;
            readonly Color c, edge;
            public PenSection(Vector2 p, Vector2 n, float w, Color ink)
            {
                float radius = Mathf.Max(.03f, .5f * w - .43f);
                l = p - n * (radius + .96f);
                inside = p - n * radius;
                outside = p + n * radius;
                r = p + n * (radius + .96f);
                c = Fade(ink, ink.a * Mathf.Clamp01(w * .99f));
                edge = Fade(c, 0);
            }

            public void Join(Inlay m, PenSection b)
            {
                m.Quad(l, inside, b.inside, b.l, edge, c, b.c, b.edge);
                m.Quad(inside, outside, b.outside, b.inside, c, c, b.c, b.c);
                m.Quad(outside, r, b.r, b.outside, c, edge, b.edge, b.c);
            }
        }

        static void Nib(Inlay m, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color baseTone, Color shine, float start, float middle, float end, float show = 1, int steps = 18)
        {
            if (show < .002f || baseTone.a < .002f)
                return;
            PenSection previous = default;
            for (int i = 0; i <= steps; i++)
            {
                float u = show * i / steps, v = 1 - u;
                Vector2 p = Along(a, b, c, d, u);
                var tangent = (b - a) * (v * v) + (c - b) * (2 * u * v) + (d - c) * (u * u);
                var normal = At(-tangent.y, tangent.x).normalized;
                var width = Mathf.Lerp(start, end, u) + (middle - (start + end) * .5f) * Rise(u);
                var section = new PenSection(p, normal, width, Color.Lerp(baseTone, shine, Rise(u)));
                if (i > 0)
                    previous.Join(m, section);
                previous = section;
            }
        }

        static void EtchLastLine(Inlay m, float t, EndArt kind, Color tone)
        {
            const float y = -66;
            float begin = Part(t, .13f, 1);
            float play = Ease(Part(t, .18f, .92f));
            float light = Rise(begin);
            // All five signs occupy the gap between the real TMP title and its last line.
            if (kind == EndArt.Rain)
            {
                float fall = Part(t, .13f, .41f), ring = Part(t, .4f, 1);
                Color moon = Color.Lerp(tone, Color.white, .43f);
                m.Rule(0, y, 204, tone, .76f, 1.18f);
                if (fall > 0 && fall < 1)
                {
                    var point = At((1 - fall) * 4, y + 20 * (1 - fall * fall));
                    var high = point + At(1.04f, 7);
                    Nib(m, high, point + At(0, 2), point + At(0, 1), point, Fade(tone, .18f), moon, 0, 1.84f, 1.2f, 1, 6);
                    m.Glow(point.x, point.y, 2.6f, 5, tone, Rise(fall) * .24f);
                }

                if (ring > 0)
                {
                    float w = 7 + 76 * Mathf.Sqrt(ring), h = 2.1f + ring * 5.2f;
                    float glimmer = Rise(Mathf.Sqrt(ring));
                    for (int sign = -1; sign <= 1; sign += 2)
                    {
                        Nib(m, At(-w, y), At(-w, y + sign * h * 1.46f), At(w, y + sign * h * 1.46f), At(w, y), Fade(tone, .17f * glimmer), Fade(moon, (sign > 0 ? .52f : .8f) * glimmer), 0, 1.36f, 0);
                    }

                    m.Glow(0, y, 41, 6, tone, .24f * glimmer);
                }

                m.Bead(0, y, 3.2f, moon, .71f + .29f * light);
                return;
            }

            if (kind == EndArt.Bread)
            {
                for (int s = -1; s <= 1; s += 2)
                {
                    var root = At(9 * s, y - 1);
                    var tip = At(71 * s, y + 4);
                    var brass = Color.Lerp(Bronze, tone, .61f);
                    var warm = Color.Lerp(tone, Pearl, .4f);
                    Nib(m, root, At(28 * s, y - 3), At(42 * s, y + 1), tip, tone, warm, 1.1f, 1.45f, .28f);
                    for (int k = 0; k < 4; k++)
                    {
                        float u = .29f + k * .158f, x = 13 + k * 10.4f, dy = -1.1f + k * k * .26f;
                        float pass = Rise(Part(begin, u - .26f, u + .27f));
                        var seed = Color.Lerp(warm, Pearl, pass);
                        for (int j = -1; j <= 1; j += 2)
                        {
                            var p = At((x + (j < 0 ? 3 : 0)) * s, y + dy + j * .6f);
                            var q = p + At((10 + k * .25f) * s, j * (7 - k * .7f) + .82f);
                            Nib(m, p, p + At(3 * s, j * 1.3f), q - At(2.7f * s, j * 1.1f), q, brass, seed, .54f, 4.15f - .26f * k, .22f, 1, 7);
                        }

                        if (pass > .003f)
                            m.Glow(s * (x + 6), y + dy, 12, 7, tone, pass * .43f);
                    }

                    Nib(m, At(55 * s, y + 1), At(60 * s, y + 1), At(64 * s, y + 4), At(72 * s, y + 4.5f), brass, warm, .6f, 3.3f, .15f, 1, 7);
                    m.Rule(s * 86, y + 5, 25, tone, .54f, 1.14f);
                    if (begin > 0 && begin < 1)
                    {
                        for (int j = 0; j < 3; j++)
                        {
                            float a = Part(begin, .22f * j, .7f + .13f * j);
                            var p = At(s * (20 + 15 * j + 11 * a), y + 7 + a * (j == 0 ? 9 : 13));
                            m.Bead(p.x, p.y, 1.43f + j * .14f, Honey, .87f * Rise(a));
                        }
                    }
                }

                m.Bead(0, y - 1, 3.6f, Honey);
                return;
            }

            if (kind == EndArt.Bell)
            {
                // The two lines carry an outward pulse. The shorter one follows the strike.
                for (int k = 0; k < 2; k++)
                {
                    float hit = Part(t, .18f + .19f * k, .79f + .21f * k);
                    float at = y + 3 - 7 * k, len = 100 - k * 33;
                    float peak = Mathf.Lerp(.03f, .96f, 1 - (1 - hit) * (1 - hit));
                    float ring = Rise(Mathf.Sqrt(hit));
                    // The highlight shares the edge of each rule, including the falloff at the end.
                    Color Resonance(float u)
                    {
                        float tail = 1 - Mathf.SmoothStep(0, 1, Mathf.Abs(peak - u) / (u < peak ? .59f : .21f));
                        float strength = Mathf.Clamp01(tail * ring);
                        float body = 1 - u;
                        return Fade(Color.Lerp(tone, Pearl, strength), Mathf.Lerp(body * (k == 0 ? .9f : .7f), Mathf.Min(1, 3 * body), strength));
                    }

                    for (int dir = -1; dir <= 1; dir += 2)
                    {
                        Vector2 p = At(0, at);
                        Color start = Resonance(0);
                        for (int n = 1; n <= 24; n++)
                        {
                            float u = n / 24f;
                            var q = At(dir * u * len, at);
                            Color end = Resonance(u);
                            m.Line(p, q, 1.4f, start, end);
                            p = q;
                            start = end;
                        }
                    }

                    m.Glow(0, at, len, 5, tone, .13f * ring);
                }

                m.Glow(0, y + 3, 23, 6, tone, .17f * light);
                m.Bead(0, y + 3, 3.1f, Honey);
                return;
            }

            if (kind == EndArt.Ink)
            {
                // A pen gathers ink near the start and gradually lifts off the page.
                var a = At(-110, y - 2);
                var b = At(-85, y + 7);
                var c = At(18, y - 5);
                var d = At(111, y + 1);
                Nib(m, a, b, c, d, Color.Lerp(Bronze, tone, .64f), Honey, .37f, 2.24f, .03f, play, 41);
                Nib(m, a, At(-103, y + 3.6f), At(-66, y + 2.2f), At(-38, y + .86f), tone, Honey, 0, 2.72f, .01f, Mathf.Min(play * 2, 1), 18);
                var pen = Along(a, b, c, d, play);
                m.Glint(pen.x, pen.y, 39, .92f * Rise(play), Honey);
                return;
            }

            // Running stitch. The last loop is part of the same thread, never a second icon.
            Vector2 Hem(float u) => At(-115 + 230 * u, y + 3.1f * Mathf.Cos(2 * Mathf.PI * u));
            for (int k = 0; k < 19; k++)
            {
                float start = (k + .035f) / 19, end = (k + .76f) / 19;
                float progress = Part(play, start, end);
                if (progress <= 0)
                    break;
                var a = Hem(start);
                var b = Hem(end);
                var step = b - a;
                var colour = Color.Lerp(tone, Pearl, .45f * Rise(progress));
                Nib(m, a, a + step * .28f + At(0, 1.25f), a + step * .72f + At(0, 1.25f), b, Fade(tone, .82f), colour, 1.12f, 2.26f, 1.05f, progress, 6);
                m.Glow(a.x, a.y, 2.6f, 2.6f, Shade, .72f);
            }

            float tie = Part(play, .91f, 1);
            if (tie > 0)
            {
                var knot = Hem(1);
                Nib(m, knot - At(4, 0), knot + At(10, 12), knot + At(12, -3), knot - At(2, 0), tone, Pearl, 1.45f, 1.77f, 1.2f, tie, 12);
            }

            var pointOfLight = Hem(play);
            m.Glint(pointOfLight.x, pointOfLight.y, 37, light * .91f, Honey);
        }
    }
}
