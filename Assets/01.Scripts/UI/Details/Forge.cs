using System;
using System.Globalization;
using TMPro;
using UnityEngine;
using static GameLab.UI.Details.Inlay;

namespace GameLab.UI
{
    public sealed partial class RunSession
    {
        internal bool RestHasEnchantments => forged;
    }
}

namespace GameLab.UI.Details
{
    public sealed partial class UiDetails
    {
        // A phrase (e.g. guard penetration) is not a pair of amounts. Give it the full
        // width. Extract the shared name only for two exact, matching integer fields.
        static bool MeasureChange(string before, string after, out string unit, out string left, out string right, out string change)
        {
            left = right = change = unit = "";
            if (string.IsNullOrEmpty(before) || string.IsNullOrEmpty(after))
                return false;
            int pos = before.LastIndexOf(' ');
            if (pos <= 0 || after.LastIndexOf(' ') != pos || !before.AsSpan(0, pos).SequenceEqual(after.AsSpan(0, pos)))
                return false;
            const NumberStyles style = NumberStyles.AllowLeadingSign;
            var culture = CultureInfo.InvariantCulture;
            if (!int.TryParse(before.AsSpan(pos + 1), style, culture, out int a) || !int.TryParse(after.AsSpan(pos + 1), style, culture, out int b) || a == b)
                return false;
            unit = before.Substring(0, pos);
            left = before.Substring(pos + 1);
            right = after.Substring(pos + 1);
            change = ((long)b - a).ToString("+0;-0;0", culture);
            return true;
        }

        // The station remains the sole writer of the underlying values. Only the
        // visible TMP string changes. The next reveal can supply a completely new pair.
        sealed class Inscription : ITextPreprocessor
        {
            readonly TMP_Text field;
            readonly ITextPreprocessor prior;
            string shown;
            internal Inscription(TMP_Text field)
            {
                this.field = field;
                prior = field.textPreprocessor;
                field.textPreprocessor = this;
            }

            public string PreprocessText(string input) => shown ?? prior?.PreprocessText(input) ?? input;
            internal void Display(string text)
            {
                if (shown == text)
                    return;
                shown = text;
                field.havePropertiesChanged = true;
            }
        }

        void Temper(ForgeStation station)
        {
            if (!station || !FirstLink(station))
                return;
            var card = station.card;
            var ledger = station.ledger;
            var panel = station.GetComponentInParent<UiPanel>(true);
            var submit = panel.Find("control_j-btn_3").control.button;
            bool wide = true;
            var heading = new Inscription(card.current);
            var coming = new Inscription(card.next);
            var note = new Inscription(card.note);
            var before = new Inscription(card.before);
            var after = new Inscription(card.after);
            TMP_Text attribute = null, term = null, result = null, value = null;
            TMP_Text[] extra = Array.Empty<TMP_Text>();
            var gilt = new Color32(255, 216, 143, 255);
            void Label(TMP_Text t, float u, float y, float width, float height, float size, float small)
            {
                Fit(t, size, small);
                t.alignment = TextAlignmentOptions.Midline;
                Place(t, u, y, width, height);
            }

            // 수치가 들어갈 자리에서, 장비를 고르기 전까지만 부여 순서를 보여 준다.
            var steps = new[] { "장비 선택", "효과 비교", "마력 부여" };
            var guide = Accent(ledger, "Enchanting steps", 718, 64, (g, _) =>
            {
                for (float x = -120f; x <= 120f; x += 240f)
                {
                    var left = new Vector2(x - 39, 0);
                    var end = new Vector2(x + 35, 0);
                    g.Line(left, end, 1.45f, Fade(Bronze, .25f), Fade(Honey, .79f));
                    for (int side = -1; side <= 1; side += 2)
                        g.Line(end + new Vector2(-8, side * 6), end, 1.8f, Fade(Amber, .4f), Fade(Honey, .95f));
                }
                g.Rule(-240, -23, 132, Amber, .93f, 1.65f);
            });
            Place(guide, 540, 462, 718, 64);
            for (int i = 0; i < steps.Length; ++i)
            {
                var step = Text(guide.transform, "Step " + (i + 1), card.current, 156, 46, 25,
                    i == 0 ? Honey : Quiet, (i - 1) * 240, 0);
                step.alignment = TextAlignmentOptions.Midline;
                step.text = steps[i];
            }
            attribute = Text(ledger, "Attribute", card.current, 244, 43, 23, Quiet);
            result = Text(ledger, "Delta", card.next, 244, 43, 23, Quiet);
            term = Text(ledger, "Property", card.before, 247, 56, 30, Linen);
            value = Text(ledger, "Amount", card.after, 247, 56, 32, gilt);
            extra = new[]
            {
                attribute,
                term,
                result,
                value
            };
            Label(attribute, 248, 418, 244, 43, 23, 20);
            Label(result, 832, 418, 244, 43, 23, 20);
            Label(term, 248, 467, 252, 55, 30, 20);
            Label(value, 832, 467, 252, 55, 32, 21);
            // ForgeArrival reads these rest positions and draws their original
            // transitions. Do not move them again on every animation tick.
            void Geometry(bool three)
            {
                wide = three;
                float left = three ? 459 : 320.4f, right = three ? 621 : 759.6f;
                Label(card.current, left, 418, three ? 144 : 363, 43, 23, 18);
                Label(card.next, right, 418, three ? 144 : 363, 43, 23, 18);
                Label(card.before, left, 467, three ? 101 : 376, 56, 32, 21);
                Label(card.after, right, 467, three ? 101 : 376, 56, 32, 21);
                Label(card.arrow, 540, 467, three ? 60 : 88, 62, three ? 26 : 36, 22);
                foreach (var label in extra)
                    Set(label, three);
            }

            Geometry(true);
            Label(card.caption, 540, 518, 884, 36, 21, 17);
            Label(card.note, 540, 553, 904, 36, 21, 17);
            card.current.color = Quiet;
            card.next.color = Honey;
            card.before.color = Linen;
            card.after.color = gilt;
            card.caption.color = Quiet;
            card.note.color = Linen;
            bool completed = false, live = false, queued = false;
            float opacity = 0;
            var inlay = Accent(ledger, "Ledger reflection", 904, 134, (g, t) =>
            {
                if (!live || opacity <= 0)
                    return;
                if (wide)
                {
                    g.Divide(-145, 0, 85, Amber, .45f * opacity);
                    g.Divide(145, 0, 85, Amber, .45f * opacity);
                }

                float x = wide ? 292 : 219.6f;
                float width = wide ? 121 : 233;
                float movement = Part(t, .05f, .81f);
                g.Rule(x, -50, width, Amber, opacity * (completed ? .92f : .52f), 1.15f);
                if (t < 1)
                {
                    float p = x + (Ease(movement) - .5f) * width * .56f;
                    g.Glint(p, -50, width * .55f, opacity * Rise(movement) * .87f, Honey);
                    if (completed)
                        g.Spark(x, -50, 6, opacity * Rise(Part(t, .44f, 1)));
                }
            });
            Place(inlay, 540, 441, 904, 134);
            string rawBefore = null, rawAfter = null, current = null, next = null, hint = null;
            int last = -1;
            bool running = false, ready = false, backToMap = false;
            BagItem selected = null;
            Listen(station, entered =>
            {
                var item = station.Selected;
                bool busy = station.Busy, can = submit.IsInteractable();
                int left = Run.Attempts;
                bool fixedChoice = Run.RestHasEnchantments;
                bool changed = entered || selected != item || rawBefore != card.before.text || rawAfter != card.after.text || current != card.current.text || next != card.next.text || hint != card.note.text || running != busy || last != left || ready != can || backToMap != fixedChoice;
                if (changed)
                {
                    bool wasBusy = running;
                    running = busy;
                    last = left;
                    selected = item;
                    ready = can;
                    backToMap = fixedChoice;
                    rawBefore = card.before.text;
                    rawAfter = card.after.text;
                    current = card.current.text;
                    next = card.next.text;
                    hint = card.note.text;
                    live = item != null;
                    bool waiting = !live && !card.portrait.enabled;
                    Set(guide, waiting);
                    completed = live && !busy && left == 0;
                    bool numeric = MeasureChange(rawBefore, rawAfter, out var metric, out var first, out var second, out var delta);
                    bool split = live && numeric;
                    if (split != wide)
                        Geometry(split);
                    bool applied = live && station.ShowingResult;
                    // Never cover an equipment restriction or a rejection message.
                    bool again = live && fixedChoice && can && left > 0 && !busy && hint == "마력을 부여하면 이곳에서 휴식할 수 없어요.";
                    if (split)
                    {
                        Put(attribute, "강화 항목");
                        Put(term, metric);
                        Put(result, delta[0] == '-' ? "감소량" : "증가량");
                        Put(value, delta);
                    }

                    before.Display(split ? first : null);
                    after.Display(split ? second : null);
                    heading.Display(split ? (applied ? "부여 전" : "현재") : applied && item.Enhancement > 1 ? "부여 전   +" + (item.Enhancement - 1) : null);
                    coming.Display(split ? (applied ? "부여 완료" : "부여 후") : null);
                    note.Display(again ? (left == 1 ? "한 번 더 부여하거나 지도로 돌아갈 수 있어요." : $"{left}회 더 부여하거나 지도로 돌아갈 수 있어요.") : null);
                    if (entered || !busy || wasBusy)
                        queued = live;
                    if (busy || !live)
                        inlay.Finish();
                    inlay.SetVerticesDirty();
                }

                float visible = live ? card.after.color.a : 0;
                if (Mathf.Abs(opacity - visible) > .001f)
                {
                    opacity = visible;
                    inlay.SetVerticesDirty();
                    foreach (var label in extra)
                        label.canvasRenderer.SetAlpha(busy ? visible : 1);
                }

                if (queued && !Root.IsBlocked && !busy && visible >= .99f)
                {
                    queued = false;
                    inlay.Play(completed ? .65f : .47f);
                }
            }, () =>
            {
                opacity = 0;
                queued = live = false;
                foreach (var label in extra)
                    label.canvasRenderer.SetAlpha(1);
                inlay.Finish();
            });
        }
    }
}
