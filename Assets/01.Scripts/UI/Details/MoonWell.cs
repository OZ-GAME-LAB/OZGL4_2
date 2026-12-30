using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static GameLab.UI.Details.Inlay;

namespace GameLab.UI.Details
{
    public sealed partial class UiDetails
    {
        void SetPool(RoadView road)
        {
            var page = Page(road, RoadKind.Well);
            var lamps = road.lamps;
            const float suspension = 226;
            bool arranged = false;
            float step = 228;
            var stockSlots = new OriginalRect[4];
            var stockNames = new LabelLayout[4];
            var untouched = new Color[4];
            var surface = new float[4];
            var arrow = Field<TMP_Text>(road.ledger.transform, "To");
            var arrowHome = new OriginalRect(arrow);
            var odds = new LabelLayout(road.terms);
            var hintColor = road.note.color;
            var resultColor = road.summary.color;
            var ledgerShade = Accent(road.terms.transform.parent, "Odds shadow", 1030, 99, (m, t) =>
            {
                m.Glow(0, 0, 515, 49, new Color32(5, 9, 24, 255));
                m.Glow(0, 0, 398, 38, new Color32(5, 9, 24, 255), .92f);
            });
            Place(ledgerShade, 1245, 805, 1030, 99);
            ledgerShade.transform.SetSiblingIndex(road.terms.transform.GetSiblingIndex());
            var price = Accent(road.terms.transform.parent, "Wishing gold", 336, 111, (m, t) =>
            {
                m.Glow(0, 0, 154, 55, new Color32(12, 18, 34, 243));
                m.Glow(-91, 0, 51, 51, Amber, .36f);
                m.Ring(-91, 0, 36, 36, 1.2f, Honey, .76f);
                for (int s = -1; s <= 1; s += 2)
                {
                    m.Rule(44 + 71 * s, -20, 36, Amber, .8f);
                    m.Bead(44 + 50 * s, -20, 2.65f, Honey);
                }
            });
            Place(price, 1050, 690, 336, 111);
            price.transform.SetAsFirstSibling();
            float span = 0;
            var payout = Accent(page, "Well result", 752, 144, (m, t) =>
            {
                m.Glow(0, 0, 376, 72, new Color32(5, 15, 38, 255));
                m.Glow(0, 0, 257, 52, new Color32(6, 16, 39, 255), .87f);
                GiltEnds(m, 0, span + 72, 126, new Color32(238, 204, 139, 202));
            });
            Place(payout, 1245, 601, 752, 144);
            var tokens = road.kept;
            var prizes = road.possible;
            var fields = new[]
            {
                new LabelLayout(tokens.caption),
                new LabelLayout(tokens.name),
                new LabelLayout(prizes.caption),
                new LabelLayout(prizes.name)
            };
            var icons = new[]
            {
                new OriginalRect(road.purse),
                new OriginalRect(prizes.first),
                new OriginalRect(prizes.second)
            };
            // Project the moving top of the brass ring into its own suspension plane.
            // The lamp swings when struck, so both coordinates matter.
            Vector2 Handle(RectTransform item)
            {
                var p = R(page).InverseTransformPoint(item.TransformPoint(item.rect.center + At(0, .468f * item.rect.height)));
                return new Vector2(p.x - R(page).rect.xMin - 1245, p.y - R(page).rect.yMax + suspension);
            }

            int selected = -1, previousMask = -1;
            var water = new Inlay[4];
            var lastRipple = new Inlay[4];
            var glass = new Polish[4];
            var warm = new bool[4];
            // The same four anchors determine the chain, the lamp and its reflection.
            var cord = Accent(page, "Moonlit cord", 1064, 114, (m, t) =>
            {
                for (int j = 0; j < 3; j++)
                {
                    float x = (j - 1.5f) * step;
                    Chain(m, At(x, 0), At(x + step, 0), 9, .69f, 22);
                    m.Line(At(x + step * .5f, -9), At(x + step * .5f, -30), 1.12f, Amber, Fade(Amber, .5f));
                    m.Bead(x + step * .5f, -31, 3.1f, Amber);
                }

                for (int j = -1; j <= 1; j += 2)
                    Chain(m, At(j * 1.5f * step, 0), At(j * 487, 18), 7, .52f, 13);
                for (int j = 0; j < 4; j++)
                {
                    float x = (j - 1.5f) * step;
                    var item = lamps[j].art.rectTransform;
                    var hook = Handle(item);
                    m.Line(At(x, 0), hook, 1.48f, Amber, Honey);
                    m.Bead(x, 0, 3.28f, Honey);
                    m.Ring(hook.x, hook.y, 3.2f, 5.2f, 1.38f, Honey, .99f);
                    m.Bead(hook.x, hook.y + 2, 1.55f, Pearl, .84f);
                }
            });
            Place(cord, 1245, suspension, 1064, 151);
            cord.transform.SetSiblingIndex(lamps[0].button.transform.parent.GetSiblingIndex());
            for (int i = 0; i < 4; i++)
            {
                int n = i;
                var pick = lamps[i];
                var parent = pick.button.transform.parent;
                stockSlots[i] = new OriginalRect(parent);
                stockNames[i] = new LabelLayout(pick.label);
                untouched[i] = pick.light.start;
                glass[i] = new Polish(this, pick.art);
                var lake = Accent(parent, "Moon pool", 225, 281, (m, t) =>
                {
                    var lit = pick.button.interactable;
                    if (!lit)
                        return;
                    bool focus = n == selected;
                    float hover = warm[n] ? 1 : 0;
                    float f = Part(t, .22f, 1);
                    float y = surface[n];
                    float reflection = focus ? .97f : .46f + hover * .34f;
                    m.Glow(0, y, 91, 10, Cool, reflection * .35f);
                    for (int i = 0; i < 4; i++)
                    {
                        float shift = (i % 2 == 0 ? 1 : -1) * (4 + 4 * i);
                        float weight = reflection * (1 - .21f * i);
                        m.Rule(shift, y - 2.8f * i, 154 - 28 * i, Moon, .64f * weight, 1.05f);
                        m.Glow(-shift * .52f, y - 3 * i, 35 - 6 * i, 2.8f, Moon, .52f * weight);
                    }

                    m.Ring(0, y - 4, focus ? 87 : 66, 6, 1.22f, Moon, .75f * reflection, .52f, .46f);
                    m.Ring(-3, y - 4, focus ? 82 : 59, 4, .91f, Cool, .58f * reflection, .07f, .29f);
                    if (!focus && !warm[n])
                        return;
                    m.Ring(0, y - 4, 59 + 47 * Ease(f), 5 + 6 * Ease(f), 1.43f, Moon, .91f * Rise(f), .38f, .61f);
                    m.Ring(0, y - 3, 38 + 47 * Ease(f), 4 + 5 * Ease(f), 1.14f, Cool, .88f * Rise(f), .08f, .48f);
                    for (int j = -1; j <= 1; j += 2)
                    {
                        m.Rule(j * 56, -156, 56, Amber, .72f);
                        m.Bead(j * 37, -156, 2.54f, Amber);
                    }
                });
                lake.transform.SetSiblingIndex(pick.art.transform.GetSiblingIndex());
                water[i] = lake;
                // A single widening reflection marks the hit. Never reflash this
                // lamp on another selection, or in reduced-motion mode.
                var wake = Accent(parent, "Fading ripple", 222, 52, (m, t) =>
                {
                    if (t >= 1 || Calm)
                        return;
                    float fade = (1 - t) * (1 - t), r = Ease(t);
                    m.Rule(0, 0, 121 * (1 - r), Moon, .71f * fade, 1.17f);
                    m.Ring(0, -2, 57 + 47 * r, 5 + 7 * r, 1.4f, Moon, fade, .51f, .48f);
                    m.Ring(3, 1, 38 + 43 * r, 4 + 5 * r, 1.16f, Cool, .78f * fade, .12f, .36f);
                    m.Glow(0, 0, 63, 8, Cool, .32f * fade);
                }, 0, -126);
                wake.transform.SetSiblingIndex(pick.art.transform.GetSiblingIndex());
                wake.Show(false);
                lastRipple[n] = wake;
            }

            void Arrange(bool visible)
            {
                arranged = visible;
                step = 220;
                for (int i = 0; i < 4; i++)
                {
                    var p = lamps[i];
                    if (!arranged)
                    {
                        stockSlots[i].Restore();
                        stockNames[i].Restore();
                        Tint(p.light, untouched[i]);
                    }
                    else
                    {
                        Place(p.button.transform.parent, 1245 + (i - 1.5f) * step, 380, 173, 256);
                        Tint(p.light, new Color32(72, 136, 185, 38));
                        Place(p.label, 86.5f, 284, 203, 43);
                        Fit(p.label, 22, 19);
                    }
                }

                cord.Show(arranged);
                cord.SetVerticesDirty();
                arrowHome.Restore();
                if (!arranged)
                {
                    odds.Restore();
                    foreach (var label in fields)
                        label.Restore();
                    foreach (var image in icons)
                        image.Restore();
                    return;
                }

                road.terms.color = new Color32(255, 232, 177, 255);
                Place(road.terms, 1245, 590, 1006, 45);
                Fit(road.terms, 23, 19);
                // The current game's coin flight starts at this point.
                Place(road.purse, 959, 690, 77, 77);
                float keep = 1094;
                Place(tokens.caption, keep, 664, 205, 40);
                Place(tokens.name, keep, 710, 215, 46);
                Fit(tokens.caption, 22, 18);
                Fit(tokens.name, 36, 27);
                Place(prizes.first, 1288, 688, 76, 103);
                Place(prizes.second, 1351, 688, 57, 85);
                float reward = 1559;
                Place(prizes.caption, reward, 664, 341, 40);
                Place(prizes.name, reward, 710, 341, 46);
                Fit(prizes.caption, 22, 18);
                Fit(prizes.name, 23, 19.5f);
                // Both quantities stay on the same baseline. Centre the
                // arrow in the interval between the actual text and lamp.
                var lamp = prizes.first.rectTransform;
                var moneyEnd = keep + VisibleGlyphs(tokens.caption).max.x;
                var lampStart = lamp.anchoredPosition.x - .5f * lamp.rect.width;
                var bounds = VisibleGlyphs(arrow);
                var rect = arrow.rectTransform.rect;
                Place(arrow, .5f * (moneyEnd + lampStart) - bounds.center.x, 689 + bounds.center.y, rect.width, rect.height);
            }

            float start = -1;
            bool wasDone = false;
            Listen(page, open =>
            {
                int alive = 0, choice = -1;
                if (!Calm && cord.isActiveAndEnabled)
                    cord.SetVerticesDirty();
                bool done = road.summary.gameObject.activeSelf;
                for (int i = 0; i < 4; i++)
                {
                    if (lamps[i].button.interactable)
                        alive |= 1 << i;
                    if (lamps[i].light.enabled)
                        choice = i;
                }

                if (open || choice != selected || alive != previousMask || wasDone != done)
                {
                    start = Time.unscaledTime;
                    int vanished = open || done ? 0 : previousMask & ~alive & (1 << road.ActiveEvent.chosen);
                    selected = choice;
                    previousMask = alive;
                    wasDone = done;
                    if (open || arranged == done)
                        Arrange(!done);
                    bool missed = done && road.ActiveEvent.lost;
                    road.note.color = new Color32(255, 231, 196, 255);
                    road.summary.color = missed ? new Color32(255, 226, 166, 255) : resultColor;
                    ledgerShade.Show(arranged);
                    price.Show(arranged);
                    payout.Show(missed);
                    if (missed)
                    {
                        span = road.summary.GetPreferredValues(road.summary.text).x * .5f;
                        payout.SetVerticesDirty();
                    }

                    for (int i = 0; i < 4; i++)
                    {
                        var p = lamps[i];
                        bool lit = p.button.interactable;
                        if (arranged)
                            p.label.color = !lit ? new Color32(170, 184, 207, 236) : Honey;
                        bool cool = arranged && !Calm && (vanished & (1 << i)) != 0;
                        lastRipple[i].Show(cool);
                        if (cool)
                            lastRipple[i].Play(.34f);
                        water[i].Show(lit && arranged);
                        if (lit)
                            water[i].Play(.65f);
                    }
                }

                float t = Calm ? 1 : (Time.unscaledTime - start) / .65f;
                for (int j = 0; j < 4; j++)
                {
                    var pick = lamps[j];
                    if (lastRipple[j].gameObject.activeSelf && (Calm || t > .56f))
                        lastRipple[j].Show(false);
                    if (arranged && pick.button.interactable)
                    {
                        var art = pick.art.rectTransform;
                        var foot = R(pick.button.transform.parent).InverseTransformPoint(art.TransformPoint(art.rect.center - At(0, art.rect.height * .474f)));
                        var depth = foot.y - R(pick.button.transform.parent).rect.center.y - 2.5f;
                        if (Mathf.Abs(surface[j] - depth) > .19f)
                        {
                            surface[j] = depth;
                            water[j].SetVerticesDirty();
                        }
                    }

                    glass[j].Update(arranged && selected == j && pick.button.interactable ? Part(t, 0, .65f) : 1);
                    bool hot = arranged && road.WaitingForChoice && pick.button.interactable && Pointed(pick.art);
                    if (warm[j] != hot)
                    {
                        warm[j] = hot;
                        if (arranged && pick.button.interactable)
                            pick.label.text = hot ? $"{road.ActiveEvent.NextCost} G" : "";
                        water[j].SetVerticesDirty();
                    }
                }
            }, () =>
            {
                ledgerShade.Show(false);
                price.Show(false);
                road.note.color = hintColor;
                road.summary.color = resultColor;
            });
        }
    }
}
