using TMPro;
using UnityEngine;
using static GameLab.UI.Details.Inlay;

namespace GameLab.UI.Details
{
    public sealed partial class UiDetails
    {
        enum EndArt
        {
            Rain,
            Bread,
            Bell,
            Ink,
            Needle
        }

        // Entrance caches rest positions before the first canvas paint. Move both the target and
        // its current sample by the same distance. The authored delay, scale, fade and hit timing stay intact.
        static void Seat(UiEntrance animation, UiWidget widget, float x, float y, float w, float h)
        {
            var anchor = widget.anchor;
            Vector2 delta = Vector2.zero;
            Vector3 factor = Vector3.one;
            if (animation && animation.Running)
            {
                foreach (var part in animation.parts)
                    if (part.rect == anchor)
                    {
                        delta = anchor.anchoredPosition - part.rest;
                        part.rest = At(x, -y);
                        factor = new Vector3(anchor.localScale.x / part.size.x, anchor.localScale.y / part.size.y, 1);
                        part.size = Vector3.one;
                        break;
                    }
            }

            // Result prefabs enlarge each widget independently. Authored widths here are already at the design resolution.
            anchor.localScale = factor;
            Place(anchor, x + delta.x, y - delta.y, w, h);
        }

        void EngraveEnding(UiPanel page)
        {
            const float axis = 454;
            var entrance = page.GetComponent<UiEntrance>();
            var still = page.GetComponentInChildren<EndingStill>(true);
            var heading = page.Find("panel_vellum_0");
            var record = page.Find("panel_j-stats_0");
            var values = record.texts;
            var copy = heading.texts;
            var home = page.Find("control_j-btn_0");
            var replay = page.Find("control_j-btn_1");
            var stamp = Badge(heading.anchor, "North", compass, 76, 76, 0, 167);
            var silver = Screen<ItemBrowser>().unlocks.monochrome;
            EndArt kind = EndArt.Rain;
            Color ink = Amber;
            var ornament = Accent(heading.anchor, "Ending mark", 700, 408, (m, t) =>
            {
                for (int i = -1; i <= 1; i += 2)
                    m.Rule(179 * i, 167, 229, ink, .71f, 1.3f);
                EtchLastLine(m, t, kind, ink);
            });
            var table = Accent(record.anchor, "Three columns", 816, 158, (m, t) =>
            {
                // Keep the third column legible over the light edge of the open book.
                if (kind == EndArt.Ink || kind == EndArt.Bread)
                    m.Glow(217, -5, 252, 119, new Color32(10, 9, 19, 255), kind == EndArt.Ink ? .58f : .38f);
                m.Rule(0, 72, 705, ink, .82f, 1.3f);
                m.Rule(0, -72, 705, ink, .75f, 1.3f);
                for (int i = -1; i <= 1; i += 2)
                {
                    m.Divide(i * 111, -1, 94, ink, .54f);
                    m.Bead(i * 111, -1, 3.3f, ink);
                }
            });
            table.transform.SetAsFirstSibling();
            void Command(UiWidget button, float x)
            {
                Seat(entrance, button, x, 785, 317, 70);
                var text = button.texts[0];
                Fit(text, 26, 22);
                text.alignment = TextAlignmentOptions.MidlineGeoAligned;
                Center(text, 0, 0, 296, 52);
                button.control.GetComponent<ButtonFinish>().Refresh();
            }

            void Line(TMP_Text field, float y, float size, float min, float h, Color tint, bool title)
            {
                Center(field, 0, 375 - y, 681, h);
                Fit(field, size, min);
                field.alignment = TextAlignmentOptions.MidlineGeoAligned;
                field.color = tint;
                if (title && serif)
                    field.font = serif;
                field.fontStyle = FontStyles.Normal;
            }

            EndArt Art()
            {
                if (showcase.Current == "result/loss")
                    return EndArt.Rain;
                if (!still.gameObject.activeInHierarchy)
                    return EndArt.Bell;
                return still.mainTexture.name switch
                {
                    "predSign" => EndArt.Ink,
                    "vowRepaired" => EndArt.Needle,
                    _ => EndArt.Bread
                };
            }

            string last = null;
            Listen(heading.anchor, open =>
            {
                if (!record.anchor.gameObject.activeInHierarchy || showcase.currentPanel != page)
                    return;
                if (!open && last == copy[1].text && copy[1].alignment == TextAlignmentOptions.MidlineGeoAligned)
                    return;
                last = copy[1].text;
                kind = Art();
                bool loss = kind == EndArt.Rain;
                ink = loss ? new Color32(182, 201, 218, 255) : Amber;
                stamp.material = loss ? silver : null;
                stamp.color = loss ? new Color32(208, 222, 235, 245) : Color.white;
                Seat(entrance, heading, axis, 375, 720, 406);
                heading.graphic.enabled = false;
                Line(copy[0], 285, 22.5f, 19, 40, loss ? ink : Honey, false);
                Line(copy[1], 374, loss ? 54 : 62, 43, 102, Pearl, true);
                Line(copy[2], 493, 26.5f, 21, 48, Linen, true);
                Seat(entrance, record, axis, 627, 705, 144);
                record.graphic.enabled = false;
                for (int i = 0; i < values.Length && i < 6; i++)
                {
                    bool number = i % 2 == 1;
                    var t = values[i];
                    if (number && serif)
                        t.font = serif;
                    t.fontStyle = FontStyles.Normal;
                    Center(t, (i / 2 - 1) * 222, (number ? -27 : 25) + 3, 200, number ? 49 : 35);
                    Fit(t, number ? 31f : 22.5f, number ? 21 : 19);
                    t.alignment = TextAlignmentOptions.MidlineGeoAligned;
                    t.color = number ? Pearl : Linen;
                }

                Command(home, 280);
                Command(replay, 628);
                table.SetVerticesDirty();
                ornament.Play(DurationOfMark(kind));
            });
        }
    }
}
