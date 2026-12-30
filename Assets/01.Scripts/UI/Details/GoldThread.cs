using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static GameLab.UI.Details.Inlay;

namespace GameLab.UI.Details
{
    public sealed partial class UiDetails
    {
        static void ToTheMark(Inlay m, int stage, Vector2 endOfSpool, Vector2 drag, float t, bool hover)
        {
            if (stage < 0 || stage > 2)
                return;
            // Draw the moving loose end up to the real brass eye. The other
            // end of the hoop points to the currently reachable outcome.
            var eye = At(146, 86);
            float pulled = Mathf.Clamp01(drag.magnitude / 124f);
            var link = Vector2.Lerp(endOfSpool, eye, .36f) + At(13, 19 * (1 - pulled));
            Nib(m, endOfSpool, link, eye + At(3, -12), eye, Amber, Honey, 3.8f, 2.35f, 1.35f, 1, 22);
            float x = (stage - 1) * 266, side = stage == 0 ? -1 : 1;
            float turn = Ease(t), slack = (1 - pulled) * (1.0f - .3f * turn);
            var a = At(165 * side, 86);
            var b = At(side * (257 + slack * 43), 61 - slack * 31);
            var c = At(x + side * (stage == 1 ? 132 : 96 + slack * 31), -148 + 20 * slack);
            var d = At(x, -156);
            Nib(m, a, b, c, d, Amber, Honey, 1.08f, 1.9f, 1.4f, 1, 50);
            var spot = Along(a, b, c, d, turn);
            m.Spark(spot.x, spot.y, 6.3f, Rise(t));
            m.Rule(0, -156, 656, Amber, .63f, 1.42f);
            m.Glint(x, -156, hover ? 171 : 132, hover ? .86f : .55f, Honey);
            m.Ring(x, -156, 12.45f, 12.45f, 1.45f, Amber, .86f);
            m.Ring(x, -156, 16.4f, 16.4f, 1.1f, Honey, .72f * Rise(t), .75f * turn, .27f);
        }

        static void EndOfSilk(Inlay m, Vector2 tip, float t)
        {
            // The short end follows the spool as it settles. Fray both tips
            // around the single breaking point and leave a gap between them.
            float p = Ease(Part(t, 0, .5f)), settle = Ease(Part(t, .25f, 1));
            float flick = Rise(Part(t, .02f, .61f));
            var meeting = At(8, -25);
            var loose = meeting + At(28 * p, -9 * settle + flick * 13);
            var fallen = meeting + At(-35 * p, -21 * settle - flick * 7);
            var a = tip;
            var b = tip + At(62, -7 - flick * 37);
            var c = At(137, -49 + flick * 18);
            Nib(m, a, b, c, loose, Honey, Amber, 2.22f, 2.69f, 1.21f, 1, 36);
            var k = At(-194, -18 - 29 * settle);
            Nib(m, k, At(-131, -21 + flick * 26), At(-104, -64 - 21 * settle), fallen, Amber, Honey, .35f, 2.34f, 1.51f, 1, 35);
            for (int i = -1; i <= 1; i += 2)
            {
                var v = i < 0 ? loose : fallen;
                Nib(m, v, v + At(4 * i, 1), v + At(7 * i, 4), v + At(13 * i, 3.5f * i), Amber, Honey, 1.24f, 1.08f, .29f, 1, 9);
                Nib(m, v, v + At(3 * i, -1), v + At(9 * i, -7), v + At(9 * i, -11), Amber, Honey, 1.17f, .86f, .26f, 1, 9);
            }

            m.Spark(meeting.x, meeting.y, 9, Rise(Part(t, 0, .43f)));
            for (int i = 0; i < 7; i++)
            {
                float u = Part(t, .018f * i, .62f + .056f * i);
                var point = meeting + At((i * 71 % 103 - 51) * u, 21 * Rise(u) - u * u * (42 + i * 3));
                m.Bead(point.x, point.y, i % 2 == 0 ? 1.87f : 1.23f, Amber, Rise(u));
            }

            m.Rule(0, -104, 640, Amber, .59f);
            m.Bead(0, -104, 3, Amber);
        }

        void SetSpool(RoadView road)
        {
            var page = Page(road, RoadKind.Thread);
            var hoop = Field<RawImage>(page, "Hoop");
            var aura = Field<RoadShade>(page, "Aura");
            var axis = R(hoop).anchoredPosition.x;
            var leftGuide = Field<RoadShade>(page, "FadeIn");
            var rightGuide = Field<RoadShade>(page, "FadeOut");
            var atRisk = road.AmountAtRisk;
            var spool = R(road.spool);
            var stock = new OriginalRect(spool);
            var originalAmount = new LabelLayout(road.quantity);
            var originalRisk = new LabelLayout(atRisk);
            var originalHint = new LabelLayout(road.note);
            var result = Text(page, "Thread outcome", road.summary, 673, 65, 37, Linen);
            var keeps = Text(page, "Original balance", road.story, 763, 45, 23, Quiet);
            bool cut = false, hover = false;
            int stitch = 0, savedStake = 0;
            bool exposed = false;
            Vector2 drag = Vector2.zero, tip = Vector2.zero, home = spool.anchoredPosition;
            var line = Accent(page, "A single thread", 770, 356, (m, t) =>
            {
                if (cut)
                    EndOfSilk(m, tip, t);
                else
                    ToTheMark(m, stitch, tip, drag, t, hover);
            });
            Place(line, axis, 504, 770, 356);
            // Keep the strand on the facing of the hoop. Its eye remains uncovered.
            line.transform.SetSiblingIndex(hoop.transform.GetSiblingIndex() + 1);
            var ink = road.quantity.color;
            var pin = Accent(page, "Choices", 17, 16, (m, t) => m.Bead(0, 0, 2.7f, Amber, .83f));
            Place(pin, axis, 783, 17, 16);
            string shown = null;
            bool over = false;
            void Layout(bool active)
            {
                const float size = 218;
                exposed = active;
                aura.enabled = !exposed;
                road.quantity.color = ink;
                if (!exposed)
                {
                    stock.Restore();
                    originalAmount.Restore();
                    originalRisk.Restore(true);
                }
                else
                {
                    // Pivot on the centre of the wood, not the loose end of the thread.
                    Place(spool, axis, 386, size, size);
                    spool.pivot = At(.413f, .5815f);
                    spool.anchoredPosition = At(axis, -386);
                    Place(road.quantity, axis, 516, 202, 62);
                    Fit(road.quantity, 41, 32);
                    Place(atRisk, R(road.right).anchoredPosition.x, 783, 326, 51);
                    Fit(atRisk, 23, 20);
                }

                home = spool.anchoredPosition;
            }

            Listen(page, open =>
            {
                bool done = road.collect.gameObject.activeSelf;
                if (open || shown != road.quantity.text || done != over)
                {
                    var e = road.ActiveEvent;
                    over = done;
                    shown = road.quantity.text;
                    if (!done)
                        savedStake = e.threads;
                    bool next = !done || e.lost;
                    if (open || exposed != next)
                        Layout(next);
                    cut = exposed && done && e.lost;
                    Set(hoop, !cut);
                    Set(road.quantity, !cut);
                    Set(result, cut);
                    Set(keeps, cut);
                    if (cut)
                    {
                        road.spool.color = new Color32(187, 161, 139, 224);
                        Place(keeps, axis, 657, 763, 45);
                        Fit(keeps, 26, 22);
                        Place(result, axis, 733, 673, 66);
                        Fit(result, 44, 37);
                        keeps.text = "이번 층의 재봉실";
                        result.text = $"{savedStake}개   <color=#CBA678>→</color>   <color=#FFD695>0개</color>";
                    }

                    road.summary.enabled = !cut;
                    pin.Show(exposed && !done);
                    leftGuide.enabled = rightGuide.enabled = !exposed;
                    if (!done && exposed)
                    {
                        Place(road.note, R(road.left).anchoredPosition.x, 783, 330, 51);
                        Fit(road.note, 23, 20);
                        road.note.text = $"지금 멈추면  <color=#FFDE9E>{e.threads}개</color>";
                        atRisk.text = $"<color=#FFDE9E>성공  {RoadEncounter.More(e.threads)}개</color>    ·    <color=#FFC0A1>실패  0개</color>";
                    }

                    for (int i = 0; i < 3; i++)
                    {
                        Set(road.marks[i], !cut);
                        Set(road.chance[i], !cut);
                        Set(road.gains[i], !cut);
                    }

                    stitch = e.turns;
                    line.Show(exposed && (cut || !done));
                    line.Play(cut ? .66f : .72f);
                }

                if (!exposed)
                    return;
                var pull = spool.anchoredPosition - home;
                if (pull != drag)
                {
                    drag = pull;
                    line.SetVerticesDirty();
                    if (!done)
                    {
                        // Clear the count as the bottom of the wood approaches it, including vertical drags.
                        float passes = Ease(Part(-pull.y, 14, 32)) * (1 - Ease(Part(Mathf.Abs(pull.x), 86, 104)));
                        road.quantity.color = Fade(ink, 1 - passes);
                    }
                }

                var tail = spool.TransformPoint(spool.rect.min + Vector2.Scale(spool.rect.size, At(.892f, .306f)));
                Vector2 end = (Vector2)line.rectTransform.InverseTransformPoint(tail) - line.rectTransform.rect.center;
                if ((tip - end).sqrMagnitude > .018f)
                {
                    tip = end;
                    line.SetVerticesDirty();
                }

                bool active = !done && road.WaitingForChoice && (Pointed(road.spool) || Pointed(road.right));
                if (active != hover)
                {
                    hover = active;
                    if (hover)
                        line.Play(.45f);
                    else
                        line.SetVerticesDirty();
                }
            }, () =>
            {
                road.summary.enabled = true;
                road.quantity.color = ink;
                originalHint.Restore(true);
                hover = false;
            });
        }
    }
}
