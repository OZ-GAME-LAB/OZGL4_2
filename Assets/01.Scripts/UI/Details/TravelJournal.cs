using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static GameLab.UI.Details.Inlay;

namespace GameLab.UI
{
    public sealed partial class RunSession
    {
        internal JourneyHud JourneyBar => journey;
        internal AdventureJournal ActiveJournal => logbook;
        internal ArenaBoard TournamentBoard => board;
    }
}

namespace GameLab.UI.Details
{
    public sealed partial class UiDetails
    {
        void MeasureVitals(JourneyHud hud)
        {
            void Graduations(RectTransform fill, string label, bool health)
            {
                var rail = (RectTransform)fill.parent;
                float amount = fill.anchorMax.x, old = amount;
                string level = hud.level.text;
                var track = Accent(rail, label, 1, 1, (m, phase) =>
                {
                    float width = m.rectTransform.rect.width;
                    float top = m.rectTransform.rect.height * .5f - .6f;
                    if (width < 50 || top < 1)
                        return;
                    // Keep the fill continuous. Snap only the tick strokes to
                    // screen pixels so identical divisions do not change weight.
                    var rt = m.rectTransform;
                    var cv = m.canvas.rootCanvas;
                    Camera camera = cv.renderMode == RenderMode.ScreenSpaceOverlay ? null : cv.worldCamera;
                    float ScreenX(float x) => RectTransformUtility.WorldToScreenPoint(camera, rt.TransformPoint(rt.rect.center + At(x, 0))).x;
                    float origin = ScreenX(0);
                    float scale = Mathf.Max(.1f, (ScreenX(width * .5f) - origin) * 2 / width);
                    float step = Mathf.Max(1, Mathf.Round(scale)) / scale;
                    float SnapStroke(float x, float w) => (Mathf.Round(origin + (x - w * .5f) * scale) - origin) / scale + w * .5f;
                    float start = -width * .5f;
                    float end = start + amount * width;
                    Color glint = health ? new Color32(255, 180, 123, 255) : new Color32(255, 225, 161, 255);
                    bool update = phase < 1 && !Calm;
                    bool spent = old > amount;
                    if (health && spent && update)
                    {
                        float tail = start + Mathf.Lerp(old, amount, Ease(phase)) * width;
                        m.Line(At(end, top - .7f), At(tail, top - .7f), 1.35f, Fade(glint, .86f * (1 - phase)), Fade(glint, .29f * (1 - phase)));
                    }

                    for (int i = 1; i < 10; i++)
                    {
                        bool centre = i == 5;
                        float stroke = centre ? step * 2 : step;
                        float x = SnapStroke(start + width * (i * .1f), stroke);
                        bool on = x < end;
                        bool same = Mathf.Abs(x - end) <= stroke * .5f + step;
                        float h = centre ? top : top * .86f;
                        if (same)
                            continue;
                        if (on)
                        {
                            m.Line(x, -h, x, h, stroke, Fade(Shade, centre ? .84f : .73f));
                            float ridge = x + (stroke + step) * .5f;
                            if (ridge + step * .5f < end)
                                m.Line(ridge, -h, ridge, h, step, Fade(Pearl, centre ? .57f : .42f));
                        }
                        else
                        {
                            m.Line(At(x, top), At(x, centre ? -top : -top * .54f), stroke, Fade(Honey, centre ? .93f : .8f), Fade(Amber, centre ? .62f : .29f));
                        }
                    }

                    if (amount > 0 && amount < 1)
                    {
                        m.Line(end - .72f, -top, end - .72f, top, 1.4f, Fade(Pearl, .92f));
                        m.Line(end + .46f, -top, end + .46f, top, 1, Fade(Shade, .92f));
                    }

                    if (!update || !health && spent)
                        return;
                    float x0 = spent ? end : start + Mathf.Lerp(old, amount, Ease(phase)) * width;
                    float strength = Rise(phase);
                    float right = Mathf.Min(end, x0 + 4);
                    float left = Mathf.Max(start, x0 - 16);
                    if (right - left < .5f)
                        return;
                    m.Line(At(left, 0), At(right, 0), top * 1.62f, Fade(glint, 0), Fade(Pearl, strength * .75f));
                    m.Line(At(left, top * .52f), At(right, top * .52f), 1, Fade(Pearl, 0), Fade(Color.white, strength));
                });
                StretchToParent(track);
                Listen(rail, open =>
                {
                    bool reset = hud.level.text != level;
                    if (!open && !reset && Mathf.Approximately(amount, fill.anchorMax.x))
                    {
                        if (Calm)
                            track.Finish();
                        return;
                    }

                    level = hud.level.text;
                    old = amount;
                    amount = fill.anchorMax.x;
                    if (open || reset || Calm)
                    {
                        track.Finish();
                        track.SetVerticesDirty();
                    }
                    else
                        track.Play(health ? .32f : .4f);
                });
            }

            Graduations(hud.healthBar, "Life notches", true);
            Graduations(hud.expBar, "Experience notches", false);
        }

        void LineLeather(Transform frame)
        {
            // The leather textures let the map lettering show through. Cover only the interior, below the art.
            var backing = Badge(frame, "Leather lining", Texture2D.whiteTexture, 1, 1);
            backing.color = Shade;
            var lining = backing.rectTransform;
            lining.SetAsFirstSibling();
            lining.anchorMin = Vector2.zero;
            lining.anchorMax = Vector2.one;
            lining.offsetMin = At(28, 28);
            lining.offsetMax = At(-28, -28);
        }

        // The final glyph can be a number, a unit or a Hangul syllable.
        // Justifying TMP advance widths still leaves their faces out of line.
        static void AlignReadout(TMP_TextInfo info)
        {
            if (info.lineCount != 1 || info.lineInfo[0].visibleCharacterCount == 0)
                return;
            var text = info.textComponent;
            float offset = text.rectTransform.rect.xMax - text.margin.z - info.lineInfo[0].lineExtents.max.x;
            for (int i = 0; i < info.characterCount; i++)
            {
                ref var glyph = ref info.characterInfo[i];
                if (!glyph.isVisible)
                    continue;
                var points = info.meshInfo[glyph.materialReferenceIndex].vertices;
                for (int k = glyph.vertexIndex; k < glyph.vertexIndex + 4; k++)
                    points[k].x += offset;
            }
        }

        void WritePage(AdventureJournal book)
        {
            var journal = Field<RectTransform>(book, "Journal");
            LineLeather(journal);
            var name = Field<TMP_Text>(journal, "Title");
            const float left = 321, right = 768;
            Set(Field<RawImage>(journal, "Seal"), false);
            Place(name, right, 121, 416, 65);
            Fit(name, 44, 36);
            Place(book.chapter, right, 204, 428, 42);
            Fit(book.chapter, 22, 18);
            Place(book.location, right, 251, 430, 45);
            Fit(book.location, 28, 22);
            Place(book.note, right, 309, 438, 62);
            Fit(book.note, 19, 16);
            Set(Field<HudTrim>(journal, "Gold leaf"), false);
            var seam = Accent(journal, "Leaf", 420, 27, (m, t) =>
            {
                m.Rule(-96, 0, 188, Amber, .78f);
                m.Rule(96, 0, 188, Amber, .78f);
                m.Bead(0, 0, 3.32f, Honey);
            });
            Place(seam, right, 171, 420, 27);
            Place(book.hero, left, 406, 366, 40);
            Fit(book.hero, 24, 20);
            Place(book.section, right, 406, 370, 40);
            Fit(book.section, 24, 20);
            var player = Field<RectTransform>(journal, "Player");
            var record = R(book.recordRows.transform);
            Place(player, left - 19, 504, 376, 148);
            Place(record, right, 504, 376, 148);
            Place(book.empty.transform, right, 504, 411, 156);
            Fit(book.emptyTitle, 23, 19);
            Fit(book.emptyCopy, 19, 16);
            var token = Field<RawImage>(book.empty.transform, "Compass");
            var gleam = Accent(token.transform, "Departure", 65, 64, (m, t) => m.Spark(15, 19 - 21 * Ease(t), 8, Rise(t)));
            bool seen = false;
            Listen(token, open =>
            {
                if (open && !seen)
                {
                    seen = true;
                    gleam.Play(.41f);
                }
            });
        }
    }
}
