using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static GameLab.UI.Details.Inlay;

namespace GameLab.UI.Details
{
    public sealed partial class UiDetails
    {
        static void StampWin(Inlay m, float x, float y, float t)
        {
            float impression = Part(t, .32f, .62f);
            float light = Rise(Part(t, .46f, .92f));
            float size = 1 + .11f * (1 - Ease(impression)) - .052f * Rise(impression);
            float opacity = Ease(Part(t, .24f, .51f));
            if (opacity <= 0)
                return;
            var centre = At(x, y);
            var green = new Color32(57, 73, 56, 255);
            var deep = new Color32(27, 38, 35, 255);
            Color Tone(Vector2 dir, float k)
            {
                float incidence = .5f + .5f * (dir.y * .866f - dir.x * .5f);
                return Color.Lerp(Bronze, Pearl, Mathf.Clamp01(incidence * k + light * .18f));
            }

            Vector2 Scale(Vector2 d, float r) => centre + d * (r * size);
            const int count = 40;
            Vector2 a = Vector2.right;
            for (int i = 1; i <= count; i++)
            {
                float angle = i * (Mathf.PI * 2 / count);
                var b = At(Mathf.Cos(angle), Mathf.Sin(angle));
                void Edge(float r, float to, Color ac, Color bc, Color ad, Color bd)
                {
                    m.Quad(Scale(a, r), Scale(b, r), Scale(b, to), Scale(a, to), Fade(ac, opacity), Fade(bc, opacity), Fade(bd, opacity), Fade(ad, opacity));
                }

                Color bevelA = Tone(a, 1), bevelB = Tone(b, 1);
                Color goldA = Tone(a, .73f), goldB = Tone(b, .73f);
                var enamelA = Color.Lerp(deep, green, .5f + .5f * a.y);
                var enamelB = Color.Lerp(deep, green, .5f + .5f * b.y);
                Edge(15.5f, 14.3f, Fade(bevelA, 0), Fade(bevelB, 0), bevelA, bevelB);
                Edge(14.3f, 13, bevelA, bevelB, goldA, goldB);
                Edge(13, 12.1f, goldA, goldB, Shade, Shade);
                Edge(12.1f, 10.7f, Shade, Shade, enamelA, enamelB);
                Edge(10.7f, 0, enamelA, enamelB, deep, deep);
                a = b;
            }

            var check = Fade(Color.Lerp(Honey, Pearl, .54f + light * .46f), opacity);
            void Stroke(Vector2 p, Vector2 q)
            {
                Vector2 dir = q - p;
                var side = At(-dir.y, dir.x).normalized;
                var width = side * size * .93f;
                var soft = side * size * 1.96f;
                var edge = Fade(check, 0);
                m.Quad(p - width, p + width, q + width, q - width, check, check, check, check);
                m.Quad(p + width, p + soft, q + soft, q + width, check, edge, edge, check);
                m.Quad(p - soft, p - width, q - width, q - soft, edge, check, check, edge);
            }

            Stroke(centre + At(-6.7f, .35f) * size, centre + At(-1.35f, -4.36f) * size);
            Stroke(centre + At(-2.9f, -4.46f) * size, centre + At(6.85f, 5.13f) * size);
            if (light > 0)
                m.Glint(x - 5, y + 12, 21, light * .79f, Amber);
        }

        static void GiltEnds(Inlay m, float x, float gap, float length, Color gold)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                var start = x + side * gap;
                m.Line(At(start, 0), At(start + side * length, 0), 1.6f, gold, Fade(gold, 0));
                m.Bead(start, 0, 3, gold);
            }
        }

        void FitBouts(ArenaBoard board)
        {
            var chart = Field<RectTransform>(board, "대진표/승리 보상");
            LineLeather(chart.parent);
            var venue = board.Venue;
            var earnings = board.Earnings;
            var trim = Accent(venue.transform.parent, "Duel", 550, 56, (m, t) =>
                GiltEnds(m, 0, board.HeaderWidth * .5f + 9, 80, new Color32(234, 181, 113, 168)),
                0, venue.rectTransform.anchoredPosition.y);
            var chest = Accent(earnings.transform.parent, "Prize pool", 530, 68, (m, t) =>
            {
                m.Glow(0, 0, 251, 34, new Color32(171, 98, 49, 255), .28f);
                float gap = earnings.GetPreferredValues(earnings.text).x * .5f + 19;
                GiltEnds(m, 0, gap, 55, new Color32(222, 183, 119, 192));
            }, 0, earnings.rectTransform.anchoredPosition.y);
            chest.transform.SetSiblingIndex(earnings.transform.GetSiblingIndex());
            var state = Field<TMP_Text>(chart, "현재 체력");
            var legal = Field<TMP_Text>(chart, "안내");
            Inlay hp = null;
            var caption = Text(chart, "Gauge title", state, 122, 45, 22, Linen, -206, -127);
            caption.text = "현재 체력";
            caption.alignment = TextAlignmentOptions.MidlineLeft;
            Center(state, 202, -127, 130, 47);
            Fit(state, 23, 18);
            state.alignment = TextAlignmentOptions.MidlineRight;
            state.OnPreRenderText += AlignReadout;
            Center(legal, 0, -172, 555, 42);
            Fit(legal, 19.7f, 17);
            hp = Accent(chart, "Current life", 264, 18, (m, t) =>
            {
                float progress = Mathf.Clamp01(Run.player.CurrentHp / (float)Mathf.Max(1, Run.player.MaxHp));
                const float width = 242;
                m.Line(-122, 0, 122, 0, 13, Fade(Amber, .42f));
                m.Line(-121, 0, 121, 0, 11, Shade);
                float x = width * progress - 121;
                if (progress > 0)
                {
                    var bottom = new Color32(145, 60, 42, 255);
                    var top = new Color32(229, 141, 107, 255);
                    m.Quad(At(-121, -4), At(-121, 4), At(x, 4), At(x, -4), bottom, top, top, bottom);
                    m.Line(-121, 3, x, 3, 1, Fade(Pearl, .44f));
                    m.Line(x, -4, x, 4, 1.8f, Honey);
                }

                m.Bead(-124, 0, 3.7f, Amber);
                m.Bead(124, 0, 3.7f, Amber);
            }, 0, -127);
            var accents = new Inlay[3];
            var wins = new bool[3];
            var highlights = new Transform[3];
            var progressLabels = new TMP_Text[3];
            var blazes = new Polish[3];
            var fresh = new bool[3];
            for (int j = 0; j < 3; j++)
            {
                int n = j;
                var row = Field<RectTransform>(chart, "경기 " + (j + 1));
                var original = highlights[j] = Field<RectTransform>(row, "Spotlight");
                var wash = Field<Image>(original, "Amber");
                var glow = Field<RawImage>(original, "fx-halo");
                var enemy = Field<Image>(row, "상대");
                var label = progressLabels[j] = Field<TMP_Text>(row, "경기");
                wash.color = new Color32(149, 57, 54, 64);
                glow.color = Fade(glow.color, .34f);
                blazes[j] = new Polish(this, enemy);
                Fit(label, 21, 18);
                var prize = Field<TMP_Text>(row, "추가 보상");
                Center(prize, -27, -17, 294, 34);
                Fit(prize, 21, 16);
                prize.alignment = TextAlignmentOptions.MidlineLeft;
                var light = Accent(row, "Match seal", 555, 96, (m, t) =>
                {
                    bool chosen = original.gameObject.activeSelf;
                    if (chosen)
                    {
                        m.Glow(180, 0, 68, 21, new Color32(225, 135, 50, 255), .3f);
                        GiltEnds(m, 180, 52, 15, new Color32(251, 196, 108, 217));
                        float hit = Part(t, .21f, 1);
                        for (int k = -1; k <= 1; k += 2)
                        {
                            m.Bead(k * 267, 0, 4.43f, Amber);
                            m.Divide(k * 267, 0, 59, Amber, .62f);
                            m.Line(At(k * 267, 0), At(k * (k < 0 ? 251 : 243), 0), 1.14f, Fade(Amber, .91f), Fade(Amber, 0));
                            m.Glint(k * (262 + 6 * Ease(hit)), 0, 21, Rise(hit), Amber);
                        }
                    }
                    else if (wins[n])
                    {
                        StampWin(m, 153, 0, fresh[n] ? t : 1);
                    }
                });
                accents[j] = light;
            }

            int hpNow = -1, hpLimit = -1;
            int previous = -1;
            float start = 0;
            Listen(board, open =>
            {
                int current = Array.FindIndex(highlights, x => x.gameObject.activeSelf);
                if ((open || hpNow != Run.player.CurrentHp || hpLimit != Run.player.MaxHp))
                {
                    hpNow = Run.player.CurrentHp;
                    hpLimit = Run.player.MaxHp;
                    state.text = $"{hpNow} / {Run.player.MaxHp}";
                    hp.SetVerticesDirty();
                }

                if (open || current != previous)
                {
                    trim.SetVerticesDirty();
                    chest.SetVerticesDirty();
                    previous = current;
                    start = Time.unscaledTime;
                    for (int j = 0; j < 3; j++)
                    {
                        var label = progressLabels[j];
                        wins[j] = j < current;
                        fresh[j] = j == current - 1;
                        if (wins[j])
                        {
                            Center(label, 200, 0, 69, 44);
                            label.color = new Color32(232, 210, 165, 255);
                        }
                        else
                            Center(label, 180, 0, 128, 44);
                        if (wins[j])
                            accents[j].Play(fresh[j] ? .76f : 0);
                        else
                            accents[j].Play(current > 0 ? .49f : .42f);
                    }
                }

                for (int j = 0; j < 3; j++)
                    blazes[j].Update(Calm || j != current ? 1 : Part(Time.unscaledTime - start, .03f, .43f));
            });
        }
    }
}
