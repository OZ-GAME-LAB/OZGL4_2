using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static GameLab.UI.Details.Inlay;

namespace GameLab.UI.Details
{
    public sealed partial class UiDetails
    {
        System.Action releaseTitle;
        // Sharp through the middle, tapering to points. Leave the night sky
        // visible between the four rays, even at maximum intensity.
        static void GuidingStar(Inlay g, float x, float y, float radius, float power, float flare)
        {
            var core = At(x, y);
            Color hi = Fade(new Color32(255, 252, 227, 255), power);
            Color warm = Fade(Amber, power);
            Color deep = Fade(new Color32(175, 108, 43, 255), power);
            float v = radius * (1.14f + .34f * flare);
            float u = radius * (.9f + .28f * flare);
            for (int side = -1; side <= 1; side += 2)
                for (int cap = -1; cap <= 1; cap += 2)
                {
                    var tip = At(x + u * side, y);
                    var knee = At(x + radius * .24f * side, y + radius * .29f * cap);
                    var end = At(x, y + v * cap);
                    g.Quad(core, tip, knee, end, hi, cap > 0 ? hi : warm, side == cap ? warm : deep, side < 0 ? hi : warm);
                    if (flare > .001f)
                        g.Line(knee, At(x + u * .76f * side, y + v * .57f * cap), .95f, Fade(Pearl, flare * power), Fade(Amber, 0));
                }

            g.Line(At(x, y - v * .77f), At(x, y + v * .91f), 1.04f, warm, hi);
        }

        static void FooterStar(Inlay g, float x, float y, float width, float phase, float alpha)
        {
            // 같은 장식이 짧은 '설정'에서도 이웃 메뉴까지 뻗지 않게 실제 글자 폭에 맞춘다.
            var reach = Mathf.Min(67, width * .46f + 8) * (.38f + .62f * Ease(phase));
            var flash = Rise(Part(phase, .1f, .92f));
            float radius = 4.8f + 2.4f * flash;
            for (int side = -1; side <= 1; side += 2)
            {
                float tip = x + side * reach;
                var inside = At(x + side * (radius + 3), y);
                g.Line(inside, At(tip, y), 1.3f, Fade(Honey, .95f * alpha), Fade(Amber, 0));
                g.Line(inside, At(x + side * reach * .74f, y), .82f, Fade(Pearl, .88f * alpha), Fade(Honey, 0));
            }

            g.Glow(x, y, 21 + 15 * flash, 10 + 2 * flash, Amber, (.22f + .14f * flash) * alpha);
            GuidingStar(g, x, y, radius, alpha, flash * .8f);
        }

        void TitleFocus(UiControl play, bool primary)
        {
            var focus = Watch(play.button);
            var label = play.label;
            if (play.TryGetComponent<SilkLight>(out var silk) && silk.halo && silk.halo.TryGetComponent<Graphic>(out var flat))
                flat.enabled = false;
            float duration = primary ? .54f : .39f;
            bool visible = false, held = false;
            float light = 0, phase = 1, age = 0;
            float left = -94, right = 94, top = 18f, bottom = -24f;
            var ivory = new Color32(255, 249, 221, 255);
            var copper = primary ? new Color32(210, 139, 59, 255) : new Color32(239, 171, 81, 255);
            var pale = new Color32(255, 254, 244, 255);
            void Burnish(TMP_TextInfo lines)
            {
                if (light <= 0)
                    return;
                // Tint the original glyph vertices, preserving the SDF and any
                // inherited opacity. No duplicate title text or background plate.
                for (int i = 0; i < lines.characterCount; i++)
                {
                    var glyph = lines.characterInfo[i];
                    if (!glyph.isVisible)
                        continue;
                    var mesh = lines.meshInfo[glyph.materialReferenceIndex];
                    float hit = Mathf.Lerp(left - 62, right + 62, phase);
                    for (int j = 0; j < 4; j++)
                    {
                        int n = glyph.vertexIndex + j;
                        var v = mesh.vertices[n];
                        float t = Mathf.InverseLerp(bottom, top, v.y);
                        float flash = 1 - Mathf.Clamp01(Mathf.Abs(v.x + v.y * .28f - hit) / 65f);
                        Color fill = Color.Lerp(copper, ivory, Mathf.Pow(t, .79f));
                        Color c = Color.Lerp(label.color, Color.Lerp(fill, pale, Ease(flash)), light);
                        c.a = mesh.colors32[n].a / 255f;
                        mesh.colors32[n] = c;
                    }
                }
            }

            label.OnPreRenderText += Burnish;
            releaseTitle += () =>
            {
                if (label)
                    label.OnPreRenderText -= Burnish;
            };
            void Recolour()
            {
                if (!label)
                    return;
                // TMP skips mesh generation when only the canvas is dirty. Touch
                // just the existing colour stream during a sweep, and request a
                // normal redraw once when returning control to UiControl.
                if (light <= 0)
                {
                    label.havePropertiesChanged = true;
                    return;
                }

                Burnish(label.textInfo);
                label.UpdateVertexData(TMP_VertexDataUpdateFlags.Colors32);
            }

            void Station(Inlay g, int dir, float t)
            {
                float tip = dir < 0 ? left : right;
                float a = light;
                // Two glints catch opposing corners as the type warms up.
                float q = dir < 0 ? Part(t, 0, .53f) : Part(t, .37f, 1);
                float v = (dir < 0 ? top : bottom) + dir * 6f;
                float u = tip + dir * (9.5f + 2.5f * Ease(q));
                GuidingStar(g, u, v, 6.3f + 4.3f * Rise(q), a, Rise(q));
                g.Bead(u + dir * 9, v + dir * 7, 1.66f, Honey, a * .91f);
            }

            var cursor = Accent(label.transform, primary ? "Letter glints" : "Footer star", primary ? 390 : 186, primary ? 90 : 74, (g, t) =>
            {
                if (primary)
                {
                    Station(g, -1, t);
                    Station(g, 1, t);
                }
                else
                    FooterStar(g, (left + right) * .5f, bottom - 10, right - left, t, light);
            });
            cursor.Show(false);
            void Clear()
            {
                held = false;
                light = 0;
                visible = false;
                phase = 1;
                cursor.Show(false);
                Recolour();
            }

            Listen(play, first =>
            {
                bool hot = focus.Hot && play.button.IsInteractable() && showcase.Current == "title" && !Root.HasModal;
                bool down = hot && focus.Held;
                if (hot && !visible)
                {
                    label.ForceMeshUpdate();
                    var bounds = label.textBounds;
                    if (bounds.size.x > 1)
                    {
                        left = bounds.min.x;
                        right = bounds.max.x;
                        top = bounds.max.y;
                        bottom = bounds.min.y;
                    }

                    age = 0;
                    cursor.Show(true);
                    cursor.Play(duration);
                }

                bool change = down != held || hot != visible;
                visible = hot;
                held = down;
                float target = hot ? down ? .62f : 1 : 0;
                float value = Calm ? target : Mathf.MoveTowards(light, target, Time.unscaledDeltaTime * (down ? 16 : hot ? 6.4f : 8.1f));
                float progress = Calm ? 1 : Ease(Part(age, .025f, duration));
                age += Time.unscaledDeltaTime;
                if (change || light != value || phase != progress && light > 0)
                {
                    phase = progress;
                    light = value;
                    cursor.SetVerticesDirty();
                    Recolour();
                }

                if (!visible && light <= 0)
                    cursor.Show(false);
            }, Clear);
        }

        // Keep the size and position of the approved mark. Fine highlights,
        // the stone and the reflection on the numbers use the same material hues
        // as the logo. The mark follows the actual ink and never floats alone.
        void CrownFacets(Inlay m, float t)
        {
            var umber = new Color32(112, 55, 23, 255);
            var rim = new Color32(192, 117, 40, 255);
            var sun = new Color32(255, 214, 115, 255);
            var cream = new Color32(255, 241, 184, 255);
            float gleam = Rise(t);
            m.Glow(0, -2, 25, 13, Shade, .63f);
            for (int side = -1; side <= 1; side += 2)
            {
                Vector2 P(float x, float y) => At(side * x, y);
                Color face = side < 0 ? sun : Amber;
                m.Quad(P(0, 12), P(7, 0), P(6, -6), P(0, -5), cream, face, rim, sun);
                m.Quad(P(7, 0), P(18, 7), P(13, -6), P(0, -5), rim, Honey, umber, rim);
                m.Quad(P(8, 0), P(17, 6.7f), P(13, -4), P(7, -4.8f), cream, face, Amber, rim);
                m.Line(P(0, 12), P(7, 0), 1.15f, cream, sun);
                m.Line(P(7, 0), P(18, 7.5f), 1.16f, cream, sun);
                m.Line(P(18, 7.5f), P(13, -6), 1.16f, Amber, rim);
                m.Bead(side * 18, 7.8f, 2.4f, Honey);
            }

            m.Bead(0, 12, 2.7f, Honey);
            m.Quad(At(-14, -5), At(14, -5), At(13, -10), At(-13, -10), Amber, cream, rim, umber);
            m.Rule(0, -7, 32, cream, .98f, 1.45f);
            m.Line(-13, -10, 13, -10, 1.1f, sun);
            m.Quad(At(-4.1f, -1), At(0, 5), At(4.1f, -1), At(0, -6.1f), cream, sun, cream, Amber);
            m.Quad(At(-3.1f, -1), At(0, 3.5f), At(3.1f, -1), At(0, -4.9f), new Color32(160, 51, 23, 255), new Color32(255, 175, 82, 255), new Color32(134, 29, 15, 255), new Color32(241, 107, 31, 255));
            GuidingStar(m, -1, 1, 1.4f, .89f, 0);
            if (gleam > .002f)
                GuidingStar(m, -18 + 36 * Ease(t), 7.6f + 4 * gleam, 6.65f, gleam * .95f, gleam);
        }

        void RecordSeal(TitleMenu menu)
        {
            var label = Field<TMP_Text>(menu, "Trail/panel_j-title_0/Best ascent");
            var crown = Accent(label.transform, "Best ascent seal", 51, 39, (m, t) =>
            {
                CrownFacets(m, t);
            });
            var streak = Accent(label.transform, "New best", 210, 10, (m, t) => m.Glint(-60 + 120 * Ease(t), 0, 74, Rise(t) * .72f, Amber), 105, -16);
            string last = label.gameObject.activeSelf ? label.text : null;
            int loop = Dungeon.RunMode.BestLoop, floor = Dungeon.RunMode.BestFloor;
            Listen(label, open =>
            {
                if (!open && last == label.text)
                    return;
                int now = Dungeon.RunMode.BestLoop, stage = Dungeon.RunMode.BestFloor;
                bool record = now > loop || now == loop && stage > floor;
                loop = now;
                floor = stage;
                last = label.text;
                if (serif)
                    label.font = serif;
                Fit(label, 23, 19);
                label.ForceMeshUpdate();
                var ink = label.textBounds;
                float margin = 35;
                float shift = (margin + 20f) * .5f - ink.center.x;
                label.rectTransform.anchoredPosition = At(480 + shift, -1026);
                Center(crown, ink.min.x - margin, ink.center.y, 51, 39);
                Center(streak, ink.max.x - 53, ink.min.y - 4, 139, 10);
                if (open || record)
                    crown.Play(.49f);
                if (record)
                    streak.Play(.54f);
            });
        }

        // Preserve the open cards, mode hover and handoff to the adventurer screen.
        void SetLockCaption(AdventureGate gate)
        {
            var button = Field<Button>(gate, "Composition/Crossroads/Journeys/Climb");
            var padlock = Field<CanvasGroup>(button, "Sealed");
            var symbol = Field<RectTransform>(padlock, "Lock");
            var shade = padlock.transform.Find("Shadow");
            var caption = Field<TMP_Text>(button, "Chapter");
            var subHome = R(caption).anchoredPosition;
            var tint = caption.color;
            if (shade)
                Set(shade, false);
            bool shifted = false, wasClosed = false;
            float fade = 1;
            void Reset()
            {
                if (!shifted)
                    return;
                R(caption).anchoredPosition = subHome;
                caption.color = tint;
                shifted = wasClosed = false;
                fade = 1;
            }

            Listen(button, first =>
            {
                if (!padlock.gameObject.activeSelf)
                {
                    Reset();
                    return;
                }

                bool shut = !button.interactable;
                if (first || !shifted || wasClosed != shut)
                {
                    if (!shifted)
                        tint = caption.color;
                    shifted = true;
                    wasClosed = shut;
                    caption.ForceMeshUpdate();
                    float width = shut ? caption.textBounds.size.x : caption.GetPreferredValues("잠김").x;
                    Center(padlock, -(width + 11) * .5f, 86.5f, 42, 42);
                    Center(symbol, 0, 0, 32, 37);
                    symbol.localScale = Vector3.one * .78f;
                    R(caption).anchoredPosition = subHome + (shut ? At(18, 0) : Vector2.zero);
                }

                if (shut)
                    caption.color = new Color32(216, 205, 193, 255);
                else
                {
                    fade = Calm ? 1 : padlock.alpha > 0 ? 0 : Mathf.Min(1, fade + Time.unscaledDeltaTime / .175f);
                    caption.color = Fade(tint, Ease(fade));
                }
            }, Reset);
        }

        static void PlayMark(Inlay g, float x, float y, float radius, float opacity)
        {
            var lo = At(x - radius * .52f, y - radius);
            var hi = At(x - radius * .52f, y + radius);
            var tip = At(x + radius * 1.07f, y);
            var shade = Fade(Shade, opacity * .78f);
            var edge = At(.7f, -1.65f);
            g.Quad(lo + edge, hi + edge, tip + edge, lo + edge, shade, shade, shade, shade);
            g.Quad(lo, hi, tip, lo, Fade(Honey, opacity), Fade(Pearl, opacity), Fade(Linen, opacity), Fade(Honey, opacity));
        }

        void Playbill(UiPanel panel, UiWidget select, TMP_Text time)
        {
            var start = panel.Find("control_start_0");
            var back = panel.Find("control_next_0");
            var b = start.control;
            var watch = Watch(b.button);
            var width = 388;
            var height = 108;
            var x = 113;
            var length = Text(b.transform, "Film length", time, 94, 36, 23, Honey, x, 0);
            float shine = 0;
            var cues = Accent(b.transform, "Film cue", width, height, (g, t) =>
            {
                float light = Calm ? 0 : Rise(t);
                PlayMark(g, -150, 0, 10 + shine, 1);
                g.Divide(52, 0, 46, Honey, .77f);
                if (light > 0)
                    GuidingStar(g, 52, 19 - 38 * Ease(t), 5, light, light);
            });
            bool hot = false;
            Listen(b, first =>
            {
                if (first)
                {
                    Set(time, false);
                    length.text = time.text;
                    float mid = R(panel.Find("logo_h1_0").anchor).anchoredPosition.x;
                    // The two short separators at y=724 belong to the original
                    // room texture. The action and its duration occupy that row.
                    Place(b, mid, 696, width, height);
                    Center(start.graphic, 0, 0, width, height);
                    Center(start.texts[0], -44, 0, 177, 43);
                    Fit(start.texts[0], 27, 23);
                    foreach (var link in new[]
                    {
                        select,
                        back
                    }

                    )
                    {
                        int side = link == select ? -1 : 1;
                        float span = 158;
                        Place(link.anchor, mid + side * (96), 804, span, 54);
                        Center(link.graphic, 0, 0, span - 4, 52);
                        Center(link.texts[0], 0, 1, span - 8, 43);
                        Fit(link.texts[0], 22, 19);
                    }
                }

                bool active = watch.Hot && !watch.Held;
                if (first || hot != active)
                {
                    hot = active;
                    cues.Play(hot ? .53f : 0);
                }

                float next = Calm ? (hot ? 1 : 0) : Mathf.MoveTowards(shine, hot ? 1 : 0, Time.unscaledDeltaTime * 7);
                if (!first && next == shine)
                    return;
                shine = next;
                length.color = Color.Lerp(Honey, Pearl, .76f * shine);
                cues.SetVerticesDirty();
            });
        }
    }
}
