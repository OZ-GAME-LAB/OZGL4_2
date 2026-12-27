using TMPro;
using UnityEngine;
using static GameLab.UI.Details.Inlay;

namespace GameLab.UI.Details
{
    public sealed partial class UiDetails
    {
        // CampChoice keeps the native press, focus, raycast, compass and seal animation.
        // The stat group is a sibling, not a child, of the recovery control in PF_Rest.
        void Warmth(RestGauge meter)
        {
            if (!meter || !FirstLink(meter))
                return;
            var page = meter.GetComponentInParent<UiPanel>(true);
            var info = page.Find("panel_j-stats_0").anchor;
            // Do not tint the forecast through the cloth or take focus away from the actual choices.
            // UiEntrance owns the CanvasGroup and re-enables its raycasts as it fades in.
            // Only the two native buttons accept input. Stat graphics are read-only.
            foreach (var glyph in info.GetComponentsInChildren<UnityEngine.UI.Graphic>(true))
                glyph.raycastTarget = false;
            var now = meter.currentLabel;
            var gain = meter.gainLabel;
            var target = meter.nextLabel;
            var max = meter.capacityLabel;
            var step = Field<TMP_Text>(info, "Next");
            var notice = Field<TMP_Text>(info, "Full message");
            bool exit = false;
            const float w = 700, h = 181;
            const float baseX = 1440;
            float x = baseX + 40;
            float valueY = 522;
            float length = 414;
            const float first = 1273, end = 1687;
            Color bronze = new Color32(221, 177, 116, 255), dim = new Color32(214, 194, 159, 255);
            var title = page.Find("control_j-btn_1").texts[0];
            void Caption(TMP_Text t, float size, bool left = false, bool right = false)
            {
                Fit(t, size);
                t.alignment = left ? TextAlignmentOptions.MidlineLeft : right ? TextAlignmentOptions.MidlineRight : TextAlignmentOptions.Midline;
            }

            for (int i = 0; i < 2; i++)
            {
                bool fire = i == 0;
                var ctrl = page.Find("control_j-btn_" + (1 - i));
                var panel = Field<RectTransform>(ctrl.anchor, "Panel");
                var state = ctrl.anchor.GetComponentInChildren<CampChoice>(true);
                var focus = Watch(state.button);
                var emblem = state.seal.transform.parent;
                var label = ctrl.texts[0];
                var route = state.cursor.GetComponent<TMP_Text>();
                Place(ctrl.anchor, baseX, 517.5f + i * 203, w, h);
                Center(panel, 0, 0, w, h);
                Center(state.field, 0, 0, w, h);
                Center(state.upper, 0, h * .5f, w, 1.45f);
                Center(state.lower, 0, -h * .5f, w, 1.45f);
                Center(emblem, -261, 0, 132, 132);
                state.field.color = new Color32(43, 28, 27, 146);
                state.accent = fire ? new Color32(254, 191, 110, 255) : new Color32(152, 215, 212, 255);
                state.shade = fire ? new Color32(77, 45, 29, 158) : new Color32(36, 54, 55, 159);
                state.upper.color = state.lower.color = Fade(bronze, .64f);
                Caption(route, 28);
                Caption(label, 34, true);
                label.color = Pearl;
                Center(label, -29, fire ? 40.5f : 26, 276, 56);
                if (!fire)
                {
                    var link = Field<TMP_Text>(panel, "Action");
                    var rule = Field<TMP_Text>(panel, "Explanation");
                    Center(link, 171.5f, 26, 156, 42);
                    Caption(link, 24, false, true);
                    link.color = new Color32(169, 223, 219, 255);
                    Center(rule, 40, -26, length, 46);
                    Caption(rule, 23, true);
                    rule.color = Quiet;
                }

                var glimmer = Accent(emblem, "Embers and facets", 152, 164, (g, t) =>
                {
                    if (t >= 1)
                        return;
                    if (fire)
                    {
                        if (exit)
                            return;
                        for (int n = 0; n < 3; n++)
                        {
                            float u = Part(t, .12f * n, .74f + .12f * n);
                            float dx = 11 * n - 10 + 5 * Mathf.Sin(5 * u + n * 3.2f);
                            float y = 10 + 44 * u;
                            g.Glow(dx, y, 6, 7, Amber, .48f * Rise(u));
                            g.Spark(dx, y, 2.6f, Rise(u) * .9f);
                        }
                    }
                    else
                    {
                        g.Spark(-8, 29, 8, Rise(Part(t, 0, .64f)) * .92f);
                        g.Spark(23, 8, 4.5f, Rise(Part(t, .38f, 1)) * .8f);
                    }
                });
                bool hot = false;
                Listen(state, enter =>
                {
                    bool active = focus.Hot && state.button.IsInteractable() && !Root.CapturesGameInput;
                    if (enter)
                        glimmer.Finish();
                    if (active && !hot)
                        glimmer.Play(fire ? .6f : .47f);
                    hot = active;
                    float f = Mathf.InverseLerp(.25f, .73f, state.emblemGlow.color.a);
                    route.color = Fade(Honey, Mathf.SmoothStep(0, 1, f));
                    if (enter && fire)
                    {
                        state.seal.color = exit ? new Color32(214, 184, 150, 216) : Color.white;
                        state.emblemGlow.canvasRenderer.SetAlpha(exit ? .53f : 1);
                        state.accent = exit ? bronze : new Color32(254, 191, 110, 255);
                        state.shade = exit ? new Color32(70, 48, 34, 161) : new Color32(77, 45, 29, 158);
                    }
                }, () => hot = false);
            }

            Place(meter, x, 562, length, 16);
            Place(gain, end - 78, 477, 156, 44);
            Caption(gain, 24, false, true);
            gain.color = Honey;
            Caption(now, 25, true);
            Caption(target, 25, true);
            Caption(step, 21);
            Caption(max, 21, true);
            now.color = Pearl;
            target.color = Honey;
            step.color = bronze;
            max.color = dim;
            notice.color = Quiet;
            Caption(notice, 23, true);
            // Keep numeric TMP fields separate. VisitStage drives the gauge, the count and
            // the highlight on the destination during recovery. Reserve three digits at both ends.
            float row = first + 29;
            Place(now, row, valueY, 58, 40);
            Place(step, row + 36, valueY, 38, 40);
            Place(target, row + 67, valueY, 65, 40);
            Place(max, row + 130, valueY, 76, 40);
            target.rectTransform.pivot = max.rectTransform.pivot = new Vector2(0, .5f);
            void Row(bool single)
            {
                float dest = target.GetPreferredValues(target.text).x;
                float gap = 9;
                float offset = single ? first - 1 : row + 67;
                float y = valueY;
                target.rectTransform.anchoredPosition = new Vector2(offset, -y);
                max.rectTransform.anchoredPosition = new Vector2(offset + dest + gap, -y);
                now.enabled = step.enabled = !single;
            }

            bool resolved = false;
            Listen(page, enter =>
            {
                if (enter)
                {
                    // UiPanel.Render orders every widget again on each visit, including the return from the forge.
                    info.SetAsLastSibling();
                    exit = !meter.enabled;
                    resolved = false;
                    Center(title, -29, exit ? 26 : 40.5f, 276, 56);
                    Place(notice, x, exit ? 543.5f : 522, length, 45);
                    Row(false);
                }

                if (!meter.enabled)
                {
                    return;
                }

                bool done = now.text == target.text;
                if (resolved != done)
                {
                    Row(done);
                    resolved = done;
                }

                if (done && gain.text != "회복 완료")
                    gain.text = "회복 완료";
            });
        }
    }
}
