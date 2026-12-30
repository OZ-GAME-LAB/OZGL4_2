using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static GameLab.UI.Details.Inlay;

namespace GameLab.UI.Details
{
    public sealed partial class UiDetails
    {
        // The controls keep the stock hit rectangles, pointer path, voices and button finishes.
        void LayoutOptions(GameOptions opt)
        {
            foreach (var ctl in opt.switches)
                FitLatch(opt, ctl);
            FitGauge(opt);
            SpaceScreenRows(opt);
            SpaceKeyRows(opt);
        }

        bool MinimalMotion(GameOptions opt) => Calm || opt.ReduceOnPage;
        // A circular bevel and a capsule are the same machined section with different
        // lengths of the straight middle. Draw a single closed contour at each radius.
        // Edge AA comes from joined strips, including the seams at 12 and 6 o'clock.
        static void Mould(Inlay g, float x, float y, float flat, float radius, Color top, Color bottom)
        {
            const int steps = 24;
            const float fringe = .52f;
            var start = At(x - flat, y);
            var end = At(x + flat, y);
            Color mid = Color.Lerp(top, bottom, .5f);
            if (flat > .001f)
                g.Quad(At(x - flat, y - radius + fringe), At(x - flat, y + radius - fringe), At(x + flat, y + radius - fringe), At(x + flat, y - radius + fringe), bottom, top, top, bottom);
            for (int s = -1; s <= 1; s += 2)
            {
                Color tint = s < 0 ? bottom : top;
                var origin = s < 0 ? start : end;
                var u = origin + At(0, s * (radius - fringe));
                var outer = origin + At(0, s * (radius + fringe));
                if (flat > .001f)
                {
                    var h = At(flat * 2 * s, 0);
                    g.Quad(u - h, outer - h, outer, u, tint, Fade(tint, 0), Fade(tint, 0), tint);
                }

                for (int i = 1; i <= steps; i++)
                {
                    var a = i * (Mathf.PI / steps);
                    var dir = i == steps ? At(0, -s) : At(Mathf.Sin(a) * s, Mathf.Cos(a) * s);
                    var v = origin + dir * (radius - fringe);
                    var edge = origin + dir * (radius + fringe);
                    var next = Color.Lerp(bottom, top, .5f + .5f * dir.y);
                    g.Quad(origin, u, v, origin, mid, tint, next, mid);
                    g.Quad(u, outer, edge, v, tint, Fade(tint, 0), Fade(next, 0), next);
                    u = v;
                    outer = edge;
                    tint = next;
                }
            }
        }

        static void BrassLever(Inlay g, float x, float step, float pulse, bool hot, bool held)
        {
            var trim = Color.Lerp(Bronze, Honey, step);
            var highlight = Color.Lerp(new Color32(222, 194, 159, 255), Pearl, step);
            // The top lip is in shadow. The bottom lip catches the light.
            const float length = 21;
            Mould(g, x, -.3f, length, 13.3f, new Color32(73, 44, 26, 255), Color.Lerp(trim, highlight, hot ? .66f : .25f));
            Mould(g, x, .3f, length, 11.8f, new Color32(22, 13, 12, 255), Color.Lerp(new Color32(48, 30, 28, 255), new Color32(112, 59, 24, 255), step));
            var pin = x + length * (2 * step - 1);
            if (step > .06f)
                g.Line(At(x - length, 0), At(pin - 3, 0), 2.35f, Fade(Amber, step * .43f), Fade(Honey, step * .89f));
            // A deep edge, a buffed rim, then a smaller reversed bevel. No particle overlay.
            Mould(g, pin, -.83f, 0, 11.7f, Shade, new Color32(29, 14, 9, 255));
            Mould(g, pin, 0, 0, 10.8f, highlight, Color.Lerp(new Color32(97, 72, 57, 255), new Color32(128, 66, 26, 255), step));
            Mould(g, pin, 0, 0, 9.1f, new Color32(85, 46, 21, 255), highlight);
            var light = Color.Lerp(new Color32(196, 166, 135, 255), new Color32(248, 189, 99, 255), step);
            Mould(g, pin, 0, 0, 8.15f, Color.Lerp(light, highlight, held ? 0 : hot ? .73f : .4f), Color.Lerp(new Color32(98, 75, 62, 255), new Color32(150, 76, 26, 255), step));
            for (int n = -1; n <= 1; n++)
            {
                float u = pin + 3 * n, b = n == 0 ? 4.55f : 3.4f;
                g.Line(u - .33f, -b, u - .33f, b, 1, Fade(Shade, .72f));
                g.Line(u + .72f, -b, u + .72f, b, .84f, Fade(highlight, .65f));
            }

            if (pulse > .003f)
                g.Glow(pin, 5.35f, 10.8f, 3.5f, Pearl, .37f * pulse);
        }

        void FitLatch(GameOptions opt, UiControl ctl)
        {
            var focus = Watch(ctl.button);
            var label = ctl.label;
            // Position the text and the mark as one group on either side of the same centre.
            Center(label, -43, -.68f, 65, 43);
            Fit(label, 22.5f);
            bool on = false, hot = false, held = false, animating = false;
            float started = 0, from = 0, at = 0;
            var mark = Accent(ctl.visual, "Brass slide", 154, 42, (g, t) =>
            {
                BrassLever(g, 29, at, Rise(t), hot, held);
            });
            Listen(ctl, first =>
            {
                var quiet = MinimalMotion(opt);
                bool next = opt.SwitchedOn(ctl);
                bool changed = on != next;
                // Leave the button finish neutral. The sliding lever shows its actual state.
                var sprite = opt.tabOff;
                if (ctl.frame.sprite != sprite)
                    ctl.frame.sprite = sprite;
                if (first || changed || hot != focus.Hot || held != focus.Held)
                {
                    hot = focus.Hot;
                    held = focus.Held;
                    on = next;
                    if (changed && !first)
                    {
                        from = at;
                        started = Time.unscaledTime;
                        animating = !quiet;
                    }

                    if (first || quiet)
                    {
                        at = on ? 1 : 0;
                        animating = false;
                    }

                    mark.Play(!first && !quiet && (changed || hot && !held) ? .205f : 0);
                }

                if (animating)
                {
                    float f = quiet ? 1 : Part(Time.unscaledTime - started, 0, .165f);
                    at = Mathf.Lerp(from, on ? 1 : 0, Ease(f));
                    animating = f < 1;
                    mark.SetVerticesDirty();
                }

                if (quiet)
                    mark.Finish();
                Color tone = held ? Quiet : hot ? Color.white : on ? Honey : Linen;
                if (label.color != tone)
                    label.color = tone;
            });
        }

        // A feathered half pixel per edge keeps neighbouring divisions at the same
        // apparent weight when the slider pitch is fractional (247 / 10 or / 20).
        static void Division(Inlay g, float x, float from, float end, float width, Color lo, Color hi)
        {
            var core = (width - 1f) * .5f;
            var a = At(x - core, from);
            var b = At(x - core, end);
            var c = At(x + core, end);
            var d = At(x + core, from);
            var offset = At(1, 0);
            g.Quad(a, b, c, d, lo, hi, hi, lo);
            g.Quad(a - offset, b - offset, b, a, Fade(lo, 0), Fade(hi, 0), hi, lo);
            g.Quad(d, c, c + offset, d + offset, lo, hi, Fade(hi, 0), Fade(lo, 0));
        }

        // The dial, stops and fill use the same native slider coordinate space.
        void FitGauge(GameOptions opt)
        {
            var slider = opt.volume;
            var hand = slider.handleRect;
            var plate = Field<RectTransform>(slider, "Track");
            var pct = opt.volumeText;
            var track = (RectTransform)hand.parent;
            var fill = (RectTransform)slider.fillRect.parent;
            var focus = slider.GetComponent<HoverLight>();
            if (!focus)
                focus = slider.gameObject.AddComponent<HoverLight>();
            const float width = 247;
            float origin = -10, height = -7.25f;
            Center(track, origin, 0, width, 55);
            Center(plate, origin, height, width + 4, 11);
            Center(fill, origin, height, width, 7);
            Size(hand, 41, 41);
            var baseScale = hand.localScale;
            var offset = hand.anchoredPosition;
            hand.anchoredPosition = new Vector2(offset.x, height);
            Fit(pct, 23, 20);
            pct.alignment = TextAlignmentOptions.Right;
            float level = -1, flare = 0;
            var marks = Accent(track, "Rising stops", width, 56, (g, t) =>
            {
                float x = width * (level - .5f);
                const int count = 20;
                var near = Color.Lerp(Honey, Pearl, flare);
                for (int i = 0; i <= count; i++)
                {
                    float step = (float)i / count;
                    float u = (step - .5f) * width;
                    bool major = i % 5 == 0;
                    float length = 5.25f + step * 15.75f;
                    const float dir = 1;
                    float foot = height + dir * 9;
                    float edge = foot + dir * length;
                    const float span = 4.65f;
                    float gap = Mathf.Abs(u - x);
                    var high = step <= level ? near : Color.Lerp(Quiet, Amber, .3f);
                    var low = step <= level ? new Color32(154, 80, 34, 255) : new Color32(99, 65, 46, 255);
                    float amount = Part(gap, 13, 22) * (step <= level ? 1 : major ? .91f : .83f);
                    if (amount <= 0)
                        continue;
                    Division(g, u, foot, edge, span, Fade(low, amount), Fade(high, amount));
                    if (major)
                        g.Line(u - span * .5f, edge, u + span * .5f, edge, 1.2f, Fade(high, amount));
                }

                if (flare > .01f)
                {
                    g.Glow(x, height, 27, 18, Honey, .19f * flare);
                    g.Glint(x + Mathf.Lerp(-14, 14, t), height, 29, .84f * Rise(t), Pearl);
                }
            });
            marks.transform.SetAsFirstSibling();
            bool signalling = false;
            Listen(slider, first =>
            {
                var quiet = MinimalMotion(opt);
                bool engaged = focus.Hot || focus.Held;
                float v = slider.normalizedValue;
                bool refresh = false;
                if (first || engaged != signalling)
                {
                    signalling = engaged;
                    if (!first && engaged && !quiet)
                    {
                        marks.Play(.21f);
                    }

                    refresh = true;
                }

                float f = engaged ? (focus.Held ? 1 : .7f) : 0;
                if (quiet || first)
                    flare = f;
                else if (flare != f)
                {
                    flare = Mathf.MoveTowards(flare, f, Time.unscaledDeltaTime * 8);
                    refresh = true;
                }

                if (level != v)
                {
                    level = v;
                    refresh = true;
                }

                if (quiet)
                    marks.Finish();
                if (refresh)
                    marks.SetVerticesDirty();
                var size = baseScale * (1 + (quiet ? 0 : .088f * flare));
                if (hand.localScale != size)
                    hand.localScale = size;
                var c = engaged ? Pearl : Linen;
                if (pct.color != c)
                    pct.color = c;
            }, () => hand.localScale = baseScale);
        }
    }
}
