using System;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static GameLab.UI.Details.Inlay;

namespace GameLab.UI.Details
{
    public sealed partial class UiDetails
    {
        // Derive row centres from the two existing rules, even if their parent is
        // scaled. The button, hit owner, icon and type share one layout calculation.
        readonly struct FormArea
        {
            public readonly RectTransform leaf;
            public readonly float top, height;
            public FormArea(GameOptions opt, int page)
            {
                leaf = (RectTransform)opt.pages[page].transform;
                top = Centre(leaf, Field<RectTransform>(opt, "Gold leaf 2")).y;
                height = top - Centre(leaf, Field<RectTransform>(opt, "Gold leaf 3")).y;
            }

            static Vector2 Centre(RectTransform root, Component c)
            {
                var tr = R(c);
                return root.InverseTransformPoint(tr.TransformPoint(tr.rect.center));
            }

            public float Row(float index) => top - (index + .5f) * (height / 3);
            public float X(Component c) => Centre(leaf, c).x;
            public float Y(Component c) => Centre(leaf, c).y;
            public void AtHeight(Component c, float y)
            {
                var tr = R(c);
                var delta = leaf.TransformVector(Vector3.up * (y - Y(c)));
                tr.anchoredPosition += (Vector2)tr.parent.InverseTransformVector(delta);
            }
        }

        void SpaceScreenRows(GameOptions opt)
        {
            var frame = new FormArea(opt, 2);
            var page = frame.leaf;
            var ratio = opt.ratio;
            float a = frame.Row(0), b = frame.Row(1), c = frame.Row(2);
            void Label(int row, string headline, string detail)
            {
                // In the two stock faces the title ink is 28 units tall and the
                // smaller line is 18. Centre the pair by its outer two edges.
                const float pitch = 39, halfTitle = 14, halfDetail = 9;
                float centre = frame.Row(row);
                var caption = Field<TMP_Text>(page, detail);
                frame.AtHeight(Field<TMP_Text>(page, headline), centre + (pitch + halfDetail - halfTitle) * .5f);
                frame.AtHeight(caption, centre - (pitch + halfTitle - halfDetail) * .5f);
                caption.rectTransform.anchoredPosition += At(-1.3f, 0);
            }

            Label(0, "Setting", "Detail");
            Label(1, "Setting 1", "Detail 1");
            Label(2, "Reduce motion", "Motion detail");
            frame.AtHeight(opt.switches[3], a);
            frame.AtHeight(opt.switches[4], c);
            frame.AtHeight(Field<RectTransform>(page, "Gold leaf"), (a + b) * .5f);
            frame.AtHeight(Field<RectTransform>(page, "Motion line"), (b + c) * .5f);
            // The first emblem includes its foot. The second is a bare display, so it
            // needs its own centre. Leave the original icon art intact.
            var display = Field<RectTransform>(page, "Display");
            var rim = Field<RectTransform>(display, "Screen rim");
            var foot = Field<RectTransform>(display, "Stand");
            float visualCentre = (frame.Y(rim) + rim.rect.height * .5f + frame.Y(foot) - foot.rect.height * .5f) * .5f;
            frame.AtHeight(display, frame.Y(display) + a - visualCentre);
            var outline = Field<RectTransform>(page, "Display 1");
            frame.AtHeight(outline, frame.Y(outline) + b - frame.Y(Field<RectTransform>(outline, "Screen rim")));
            for (int j = 0; j < 3; j++)
                frame.AtHeight(Field<RectTransform>(page, "Motion bar " + j), c + (1 - j) * 10);
            Fit(ratio, 26.5f, 17);
            ratio.color = Honey;
            // The read-only digits sit on the same axis as the two real buttons.
            ratio.rectTransform.anchoredPosition += At(-.8f, 0);
            frame.AtHeight(ratio, b + 14.8f);
            // Dimensions are read from the very viewport used by UiShowcase.Aspect.
            // No resolution setter and no fullscreen or display API calls here.
            var detailText = Field<TMP_Text>(page, "Detail 1");
            var pixels = Text(ratio.transform, "Viewport pixels", detailText, 174, 29, 19.5f, Quiet, 0, -33.5f);
            int previousWidth = -1, previousHeight = -1;
            Listen(ratio, first =>
            {
                int w = UnityEngine.Screen.width, h = UnityEngine.Screen.height;
                if (!first && w == previousWidth && h == previousHeight)
                    return;
                previousWidth = w;
                previousHeight = h;
                pixels.text = w > 0 && h > 0 ? w + " × " + h : "";
            });
        }

        void SpaceKeyRows(GameOptions opt)
        {
            var area = new FormArea(opt, 3);
            var page = area.leaf;
            var frame = Run.battlePanel.bag.keycap;
            var divider = Field<RectTransform>(page, "Key divider");
            float centre = area.top - area.height * .5f;
            const float titles = 62;
            // Reserve the same inset at both ends of the two lists.
            float step = (area.height - titles - 19) / 3;
            if (!frame || !frame.sprite)
                return;
            area.AtHeight(divider, centre);
            for (int col = 0; col < 2; col++)
            {
                var clone = Field<TMP_Text>(opt.pages[2].transform, "Setting");
                var head = Text(page, "Key chapter " + col, clone, 400, 40, 24, Honey);
                head.text = col == 0 ? "가방 조작" : "전투와 메뉴";
                var mid = Field<RectTransform>(page, col == 0 ? "Gold leaf" : "Gold leaf 2");
                head.rectTransform.anchoredPosition += At(area.X(mid) - area.X(head), 0);
                area.AtHeight(head, area.top - 39);
                for (int i = 0; i < 3; i++)
                {
                    int row = col * 3 + i;
                    var role = Field<TMP_Text>(page, "Action " + row);
                    var key = Field<TMP_Text>(page, "Key " + row);
                    float y = centre + step * (1 - i) - titles * .5f;
                    area.AtHeight(role, y);
                    area.AtHeight(key, y);
                    if (i < 2)
                    {
                        int stripe = col * 2 + i;
                        var rule = Field<RectTransform>(page, stripe == 0 ? "Gold leaf" : "Gold leaf " + stripe);
                        area.AtHeight(rule, y - step * .5f);
                    }

                    KeyLine(key, frame);
                }
            }
        }

        static void FoilCurve(Inlay g, float x, float radius, float length, float halfWidth, Color ink, float progress = 1)
        {
            if (progress <= 0)
                return;
            const int n = 54;
            const float feather = .56f;
            Vector2 a = default, b = default, c = default, d = default;
            Color zero = Fade(ink, 0);
            void Join(float u, float v, float y)
            {
                var dir = At(u, v);
                var center = At(x, y);
                var inside = center + dir * (radius - halfWidth - feather);
                var inner = center + dir * (radius - halfWidth + feather);
                var outer = center + dir * (radius + halfWidth - feather);
                var outside = center + dir * (radius + halfWidth + feather);
                if (a != default)
                {
                    g.Quad(a, inside, inner, b, zero, zero, ink, ink);
                    g.Quad(b, inner, outer, c, ink, ink, ink, ink);
                    g.Quad(c, outer, outside, d, ink, ink, zero, zero);
                }

                a = inside;
                b = inner;
                c = outer;
                d = outside;
            }

            if (length > 0)
            {
                for (int s = 1; s >= -1; s -= 2)
                    for (int i = 0; i <= n / 2; i++)
                    {
                        float pi = 2f * Mathf.PI * i / n;
                        Join(s * Mathf.Cos(pi), s * Mathf.Sin(pi), s * length);
                    }

                Join(1, 0, length);
            }
            else
            {
                int steps = Mathf.Max(1, Mathf.CeilToInt(n * progress));
                for (int i = 0; i <= steps; i++)
                {
                    float angle = (.36f + progress * i / steps) * Mathf.PI * 2;
                    Join(Mathf.Cos(angle), Mathf.Sin(angle), 0);
                }
            }
        }

        static void ReadingMouse(Inlay g, bool wheel)
        {
            const float radius = 8.15f, reach = 4.45f;
            FoilCurve(g, 0, radius, reach, .8f, Fade(Quiet, .95f));
            g.Rule(0, 1.2f, 15.5f, Quiet, .93f, 1.3f);
            if (wheel)
            {
                g.Line(0, 2.9f, 0, 8.8f, 3.45f, Honey);
                g.Line(-.4f, 4, -.4f, 8, 1.1f, Pearl);
            }
            else
            {
                g.Line(0, 1.1f, 0, 11.4f, 1.3f, Quiet);
                for (int j = 0; j < 6; j++)
                {
                    float x = -6.4f + j;
                    float high = reach + Mathf.Sqrt((radius - 1.8f) * (radius - 1.8f) - Mathf.Max(0, (x + .45f) * (x + .45f)));
                    g.Line(At(x + .45f, 2.35f), At(x + .45f, high), 1.05f, Amber, Honey);
                }
            }
        }

        // Lay out the live TMP string. There is still one label per binding, so the
        // original Korean text, key order, face, fallback glyphs and line stay intact.
        void KeyLine(TMP_Text line, Image original)
        {
            var key = line.rectTransform;
            string binding = line.text;
            var tokens = Regex.Matches(binding, @"적\s+클릭|[+/]|[^\s+/]+");
            if (tokens.Count == 0)
                return;
            float cursor = key.rect.width * .5f;
            var centres = new float[tokens.Count];
            var colours = new Color32[tokens.Count];
            Fit(line, 20.5f);
            for (int j = tokens.Count - 1; j >= 0; j--)
            {
                string word = tokens[j].Value;
                bool operatorKey = word is "/" or "+";
                bool pointer = word is "휠" or "적 클릭";
                bool symbol = pointer;
                // Key widths come from the body face. Arrow and digit keys share a cell.
                float glyph = line.GetPreferredValues(word).x;
                float width = operatorKey ? Mathf.Max(12, glyph + 1) : pointer ? glyph + (symbol ? 25 : 0) : Mathf.Max(37, Mathf.Ceil(glyph) + 17);
                float centre = cursor - width * .5f;
                cursor -= width + 6.75f;
                centres[j] = centre + (symbol ? 12.5f : 0);
                colours[j] = word == "Space" ? Honey : operatorKey ? Quiet : pointer ? Honey : Linen;
                if (symbol)
                {
                    bool rotate = word == "휠";
                    Accent(key, "Pointer action", 20, 28, (g, _) => ReadingMouse(g, rotate), centre - width * .5f + 8.5f);
                }

                if (pointer || operatorKey)
                    continue;
                // Reuse the exact nine-sliced Space outline from TalkingBag. There is
                // no button, hit target or focus effect on this read-only legend.
                var edge = Icon(key, "Binding " + j, original.sprite, width, 35, centre, 0);
                edge.preserveAspect = false;
                edge.type = original.type;
                edge.pixelsPerUnitMultiplier = original.pixelsPerUnitMultiplier;
                edge.color = word == "Space" ? new Color32(255, 208, 134, 245) : new Color32(245, 219, 182, 210);
            }

            line.OnPreRenderText += info =>
            {
                if (line.text != binding || info.characterCount < 1)
                    return;
                for (int j = 0; j < tokens.Count; j++)
                {
                    float lo = float.PositiveInfinity, hi = float.NegativeInfinity;
                    float below = float.PositiveInfinity, above = float.NegativeInfinity;
                    int begin = tokens[j].Index, last = begin + tokens[j].Length;
                    for (int i = 0; i < info.characterCount; i++)
                    {
                        ref var ch = ref info.characterInfo[i];
                        if (!ch.isVisible || ch.index < begin || ch.index >= last)
                            continue;
                        var v = info.meshInfo[ch.materialReferenceIndex].vertices;
                        lo = Mathf.Min(lo, v[ch.vertexIndex].x);
                        hi = Mathf.Max(hi, v[ch.vertexIndex + 2].x);
                        below = Mathf.Min(below, v[ch.vertexIndex].y);
                        above = Mathf.Max(above, v[ch.vertexIndex + 2].y);
                    }

                    if (lo > hi)
                        continue;
                    var target = key.rect.center;
                    var offset = new Vector3(target.x + centres[j] - (lo + hi) * .5f, target.y - (below + above) * .5f);
                    for (int i = 0; i < info.characterCount; i++)
                    {
                        ref var ch = ref info.characterInfo[i];
                        if (!ch.isVisible || ch.index < begin || ch.index >= last)
                            continue;
                        var mesh = info.meshInfo[ch.materialReferenceIndex];
                        for (int k = ch.vertexIndex; k < ch.vertexIndex + 4; k++)
                        {
                            mesh.vertices[k] += offset;
                            var tone = colours[j];
                            tone.a = mesh.colors32[k].a;
                            mesh.colors32[k] = tone;
                        }
                    }
                }
            };
            line.SetVerticesDirty();
        }
    }
}
