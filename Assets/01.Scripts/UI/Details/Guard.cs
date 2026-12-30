using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static GameLab.UI.Details.Inlay;

namespace GameLab.UI.Details
{
    public sealed partial class UiDetails
    {
        static void ArmouredBand(Inlay m, float y, float a, float t, bool hit, bool split)
        {
            var light = Rise(Part(t, .015f, .75f));
            var iron = new Color32(89, 56, 31, 245);
            var ochre = new Color32(186, 131, 65, 239);
            var leaf = new Color32(242, 197, 124, 255);
            var gilding = Color.Lerp(leaf, Pearl, light * .86f);
            var evening = new Color32(125, 161, 190, 255);
            var plate = new Color32(21, 20, 28, 253);
            void Line(float x1, float y1, float x2, float y2, float w, Color left, Color right, float alpha = 1) => m.Line(At(x1, y1 + y), At(x2, y2 + y), w, Fade(left, a * alpha), Fade(right, a * alpha));
            void Face(float x1, float top1, float bottom1, float x2, float top2, float bottom2, Color c0, Color c1, float alpha = 1) => m.Quad(At(x1, y + bottom1), At(x1, y + top1), At(x2, y + top2), At(x2, y + bottom2), Fade(c0, a * alpha), Fade(c1, a * alpha), Fade(c1, a * alpha), Fade(c0, a * alpha));
            // Use the shield enamel under the brass rim.
            var top = new Color32(36, 44, 57, 248);
            Face(-71, 24, -24, 68, 24, -24, plate, top);
            Face(-78, 17, -17, -71, 24, -24, plate, top);
            Face(68, 24, -24, 75, 17, -17, plate, top);
            m.Glow(-44, y + 7, 43, 21, evening, .16f * a);
            m.Glow(46, y, 36, 23, Shade, .33f * a);
            m.Edge(-1.5f, y, 153, 48, 7, iron, a);
            m.Edge(-1.5f, y, 151, 46, 6, ochre, .92f * a);
            m.Edge(-1.5f, y, 145, 40, 4, evening, .33f * a);
            for (int k = -1; k <= 1; k += 2)
            {
                Line(-71, k * 23, -26, k * 23, 1.1f, leaf, Fade(leaf, .36f));
                Line(16, k * 23, 68, k * 23, 1.1f, Fade(leaf, .23f), leaf);
                Line(68, k * 23, 74, k * 17, 1.05f, gilding, leaf);
                Line(-71, k * 23, -77, k * 17, 1.05f, gilding, leaf);
            }

            m.Glow(-52, y, 21, 21, evening, a * (.12f + .44f * light));
            m.Divide(22, y, 33, leaf, .49f * a);
            m.Rule(-12, y + 22.8f, 94, gilding, .96f * a);
            m.Rule(25, y - 23.2f, 83, gilding, .68f * a);
            if (hit)
            {
                m.Rule(-26, y + 21, 95, Pearl, a * light, 1.8f);
                m.Glow(-51, y, 32, 21, Pearl, .45f * light * a);
                if (split)
                {
                    Line(23, 21, 20, 14, 1.38f, Pearl, leaf, light);
                    Line(20, 14, 24, 9, 1.21f, leaf, Pearl, light);
                    Line(24, 9, 20, -6, .93f, Pearl, Fade(leaf, 0), light);
                }
            }
            else
            {
                float edge = 23;
                m.Glint(-45 + 96 * Ease(t), y - edge, 48, a * Rise(t), gilding);
                m.Rule(-14, y + edge, 89, Pearl, a * light * .89f, 1.24f);
            }
        }

        // Keep the native readout and its real value throughout the motion.
        void GuardTransition(BattleHud hud, CombatReadout body)
        {
            var badge = Field<RectTransform>(body, "Shield");
            var label = Field<TMP_Text>(body, "Defense");
            var number = hud.defense;
            var shieldCenter = badge.anchoredPosition;
            var shieldSize = badge.sizeDelta;
            var title = label.rectTransform.anchoredPosition;
            var titleSize = label.rectTransform.sizeDelta;
            var titleColor = label.color;
            var labelAlignment = label.alignment;
            var valueColor = number.color;
            var originalPosition = number.rectTransform.anchoredPosition;
            var originalSize = number.rectTransform.sizeDelta;
            var alignment = number.alignment;
            var size = number.fontSizeMax;
            var minimum = number.fontSizeMin;
            int previous = 0;
            float height = 0, from = 0, travelAt = -1, pulseAt = -1, initialX = 0;
            bool mounted = false, hit = false, split = false;
            var chip = Moon;
            var stamp = Accent(body.transform, "Guard reserve", 166, 58, (m, t) =>
            {
                float a = Ease(Part(height, .03f, .82f));
                float breakAt = Ease(Part(t, .02f, .95f));
                if (a > .001f)
                    ArmouredBand(m, -19 * (1 - height), a, t, hit, split);
                if (!split || t >= 1)
                    return;
                float strength = Rise(Part(t, 0, .99f)) * (1 - .3f * t);
                for (int n = 0; n < 8; n++)
                {
                    float side = (n & 1) == 0 ? -1 : 1;
                    float u = Part(t, .034f * (n % 3), 1);
                    float x = side * (n < 4 ? 70 : 33) + side * (n % 3 * 6 + 9) * breakAt;
                    float y = (n % 4 < 2 ? 20 : -22) + (n < 4 ? 21 : 15) * u - (36 + n % 4 * 4) * u * u;
                    var start = At(x, y);
                    var end = At(x + side * (8 - n % 4) * (1 - u), y + (3 - n % 3 * 4) * (1 - u));
                    m.Line(start, end, 2.1f * (1 - u), Fade(chip, strength), Fade(Pearl, strength * .5f));
                    if (n % 3 == 0)
                        m.Spark(x, y, 2.7f, strength);
                }
            });
            stamp.transform.SetSiblingIndex(Mathf.Min(badge.GetSiblingIndex(), label.transform.GetSiblingIndex()));
            Place(stamp, 421, 43, 166, 58);
            stamp.Show(false);
            void ResetText()
            {
                if (!mounted)
                    return;
                badge.anchoredPosition = shieldCenter;
                badge.sizeDelta = shieldSize;
                label.rectTransform.anchoredPosition = title;
                label.rectTransform.sizeDelta = titleSize;
                label.color = titleColor;
                label.alignment = labelAlignment;
                number.rectTransform.anchoredPosition = originalPosition;
                number.rectTransform.sizeDelta = originalSize;
                number.fontSize = number.fontSizeMax = size;
                number.fontSizeMin = minimum;
                number.alignment = alignment;
                number.color = valueColor;
                mounted = false;
            }

            void Hide()
            {
                ResetText();
                stamp.Show(false);
                height = 0;
                previous = 0;
                split = false;
                pulseAt = -1;
            }

            Listen(body, opening =>
            {
                if (Run.Guiding)
                {
                    Hide();
                    return;
                }

                int count = hud.DisplayedBlock;
                bool armed = count > 0;
                if (!armed && previous == 0 && !stamp.isActiveAndEnabled)
                    return;
                float now = Time.unscaledTime;
                bool instant = Calm || opening;
                if (previous != count)
                {
                    bool moving = armed != (previous > 0);
                    hit = count < previous;
                    split = hit && !armed;
                    if (moving)
                    {
                        from = height;
                        travelAt = now;
                        float width = Mathf.Min(originalSize.x, number.GetPreferredValues(number.text).x);
                        initialX = originalPosition.x + (width - originalSize.x) * .5f;
                    }

                    previous = count;
                    pulseAt = now;
                    stamp.Show(true);
                    stamp.Play(instant ? 0 : split ? .37f : .43f);
                }

                if (instant)
                {
                    stamp.Finish();
                    travelAt = pulseAt = -1;
                }

                float elapsed = now - pulseAt;
                if (!armed && (instant || elapsed >= .37f))
                {
                    Hide();
                    return;
                }

                bool redraw = height != (armed ? 1 : 0) || !mounted || number.alignment != TextAlignmentOptions.Center;
                if (!redraw && elapsed > .5f)
                    return;
                float f = instant ? 1 : Ease(armed ? Part(now - travelAt, 0, .235f) : Part(now - travelAt, .052f, .264f));
                height = Mathf.Lerp(from, armed ? 1 : 0, f);
                if (!armed && height <= 0)
                {
                    ResetText();
                    return;
                }

                float shine = instant ? 0 : Rise(Part(elapsed, .025f, .29f));
                badge.anchoredPosition = Vector2.Lerp(shieldCenter, At(369, -43), height);
                badge.sizeDelta = Vector2.Lerp(shieldSize, At(40, 40), height) * (1 + shine * (hit ? -.055f : .098f));
                label.rectTransform.anchoredPosition = At(Mathf.Lerp(title.x, 413, Mathf.Min(1, height * 1.85f)), Mathf.Lerp(title.y, -43, height));
                label.rectTransform.sizeDelta = Vector2.Lerp(titleSize, At(59, 37), height);
                label.color = Color.Lerp(titleColor, new Color32(243, 218, 179, 255), height);
                label.alignment = TextAlignmentOptions.Center;
                number.rectTransform.anchoredPosition = Vector2.Lerp(At(initialX, originalPosition.y), At(468, -43), height);
                number.rectTransform.sizeDelta = At(39, 41);
                number.alignment = TextAlignmentOptions.Center;
                number.fontSize = number.fontSizeMax = Mathf.Lerp(size, 28, height);
                number.fontSizeMin = 15;
                number.color = Color.Lerp(valueColor, new Color32(228, 241, 251, 255), height);
                mounted = true;
            }, Hide);
        }
    }
}
