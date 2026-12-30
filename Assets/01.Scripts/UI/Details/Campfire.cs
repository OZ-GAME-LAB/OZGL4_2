using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static GameLab.UI.Details.Inlay;

namespace GameLab.UI.Details
{
    public sealed partial class UiDetails
    {
        // Keep the same drag target and the original meal coroutine. Only its
        // drawing order and the path from the actual release to the jaw change.
        // The native button still launches from the campfire.
        sealed class MealCarry
        {
            readonly RectTransform slot;
            readonly Transform page;
            readonly int order;
            readonly Vector2 origin;
            readonly RoadView road;
            Vector2 release;
            bool held;
            public MealCarry(RoadView owner)
            {
                road = owner;
                slot = R(owner.food);
                page = slot.parent;
                order = slot.GetSiblingIndex();
                origin = slot.anchoredPosition;
            }

            public void Return()
            {
                held = false;
                if (!slot || !page || slot.parent == page)
                    return;
                slot.SetParent(page, false);
                slot.SetSiblingIndex(order);
                slot.anchoredPosition = origin;
            }

            void ToFront()
            {
                if (slot.parent != page)
                    return;
                slot.SetParent(road.transform, false);
                slot.SetSiblingIndex(road.bag.transform.GetSiblingIndex() + 1);
            }

            public bool Step()
            {
                if (road.WaitingForChoice && slot.anchoredPosition != origin)
                {
                    ToFront();
                    release = slot.anchoredPosition;
                    held = true;
                    return true;
                }

                if (!road.EatingItem)
                {
                    Return();
                    return false;
                }

                ToFront();
                if (held)
                {
                    var jaw = road.bag.face.jaw.rectTransform;
                    var local = R(road).InverseTransformPoint(jaw.TransformPoint(jaw.rect.center));
                    var target = (Vector2)local - At(R(road).rect.xMin, R(road).rect.yMax);
                    // Drive the approach from the live scale so a long frame or
                    // a motion preference cannot desynchronise it from the bite.
                    float u = Mathf.Sqrt(Mathf.Clamp01(1 - slot.localScale.x));
                    slot.anchoredPosition = Vector2.Lerp(release, target, u) + At(0, Mathf.Sin(u * Mathf.PI) * 13);
                }

                return true;
            }
        }

        void SetHearth(RoadView road)
        {
            var page = Page(road, RoadKind.Meal);
            var aura = Field<RoadShade>(page, "Aura");
            var naturalAura = aura.gameObject.activeSelf;
            var originalName = new LabelLayout(road.foodName);
            var originalDetails = new LabelLayout(road.facts);
            bool moving = false, warm = false;
            var flame = Accent(page, "Embers", 810, 405, (m, t) =>
            {
                float u = Ease(t);
                m.Rule(0, -170, 736, Amber, .52f);
                m.Bead(0, -170, 3.4f, Amber);
                if (moving)
                    return;
                float fire = warm ? 1 : .68f;
                m.Rule(0, 0, 302, Amber, fire, 1.22f);
                m.Rule(0, 0, 85, Honey, fire);
                m.Glint(0, 0, 79, .65f * fire, Honey);
                for (int i = 0; i < 16; i++)
                {
                    var span = 10 + 29 * (i % 5);
                    float f = Part(t, i * .021f, .61f + i * .024f);
                    float y = 5 + (i * 47 % 72) * f;
                    float x = (i % 2 == 1 ? 1 : -1) * (span + 9 * Mathf.Sin(f * 4 + i * 3));
                    m.Bead(x, y, i % 4 == 0 ? 1.73f : .99f, i % 3 == 1 ? Honey : Amber, .94f * Rise(f));
                }

                for (int i = 0; i < 3; i++)
                {
                    float y = i * 15, x = i * 31;
                    var a = At(-624 + x, -225 + y);
                    var b = At(-521, -26 + y);
                    var c = At(-212, 40 - y);
                    var d = At(0, 0);
                    var f = Part(u, i * .14f, .72f + .14f * i);
                    float strength = Rise(f);
                    float trail = Mathf.Max(0, f - .08f);
                    var tip = Along(a, b, c, d, f);
                    var end = Along(a, b, c, d, trail);
                    m.Line(end, tip, 1.15f, Fade(Amber, 0), Fade(Honey, .84f * strength));
                    m.Spark(tip.x, tip.y, 6.2f - i, strength);
                }

                m.Glint(0, 0, 142, Rise(Part(u, .51f, 1)), Amber);
            });
            Place(flame, 1245, 563, 1336, 612);
            flame.transform.SetSiblingIndex(road.food.transform.GetSiblingIndex());
            var foodLight = new Polish(this, road.food);
            float start = 0;
            var limit = Text(page, "Duration", road.story, 369, 42, 23, Quiet);
            var maximum = Text(page, "Mana", road.summary, 367, 60, 39, Linen);
            var change = Text(page, "Gain", road.summary, 377, 69, 46, new Color32(174, 234, 248, 255));
            var name = Text(page, "Offered item", road.story, 380, 44, 22, new Color32(242, 216, 181, 255));
            float xText = 1437;
            Place(limit, xText, 407, 369, 42);
            Place(maximum, xText, 480, 367, 60);
            Place(change, xText, 559, 377, 69);
            Place(name, xText, 660, 380, 44);
            var plaque = Accent(page, "Hearth rules", 818, 442, (m, t) =>
            {
                m.Glow(-205, 0, 237, 214, new Color32(33, 98, 153, 255), .31f);
                m.Divide(0, 0, 313, Amber, .72f);
                m.Rule(0, 208, 827, Amber, .55f);
                m.Rule(0, -208, 827, Amber, .55f);
                m.Bead(0, 208, 3.2f, Amber);
                m.Bead(0, -208, 3.2f, Amber);
                m.Rule(197, -80, 284, Amber, .65f);
                float step = Part(t, .31f, .86f);
                m.Glint(102 + 187 * Ease(step), -80, 87, Rise(step) * .89f, Honey);
                m.Spark(280, -80, 8, Rise(Part(t, .66f, 1)));
            });
            Place(plaque, 1245, 533, 846, 445);
            plaque.transform.SetSiblingIndex(road.manaDrop.transform.GetSiblingIndex());
            // Trim the guard band between atlas rows. Enlarge only the active tile, never its neighbours.
            {
                var region = road.manaDrop.uvRect;
                region.yMin += region.height * .049f;
                road.manaDrop.uvRect = region;
                var atlas = road.manaDrop.texture;
                float height = 324 * (region.height * atlas.height) / (region.width * atlas.width);
                Place(road.manaDrop, 1040, 533, 324, height);
            }

            var sparkle = Accent(road.manaDrop.transform, "Mana glint", 212, 176, (m, t) =>
            {
                float f = Part(t, 0, .57f);
                m.Spark(13, 111 - 119 * Ease(f), 17, Rise(f));
                m.Glow(14, 46, 53, 78, Moon, .13f * Rise(f));
            });
            var lift = new MealCarry(road);
            bool fed = false, over = false;
            bool away = false;
            Listen(page, open =>
            {
                bool done = road.collect.gameObject.activeSelf;
                bool eaten = road.manaDrop.gameObject.activeSelf;
                bool now = eaten;
                if (open || fed != now || done != over)
                {
                    fed = now;
                    over = done;
                    away = false;
                    if (done)
                        lift.Return();
                    if (fed)
                    {
                        var e = road.ActiveEvent;
                        limit.text = "이번 모험 동안";
                        maximum.text = "최대 마나";
                        change.text = $"{e.mana}    <size=80%><color=#C89C62>→</color></size>    <color=#98DFF9>{Run.player.MaxMp}</color>";
                        var item = e.Item(e.meal).Data.displayName;
                        name.text = item + Particle(item) + " 먹었습니다.";
                        plaque.Play(.68f);
                        sparkle.Play(.68f);
                    }
                    else if (!done)
                    {
                        start = Time.unscaledTime;
                        Place(road.foodName, 1245, 627, 730, 66);
                        Place(road.facts, 1245, 684, 989, 54);
                        var stats = road.facts.text;
                        const string sep = "    ·    ";
                        road.facts.text = stats.Replace(sep, "      <color=#D0A063>·</color>      ");
                        flame.Play(.86f);
                    }
                    else
                    {
                        originalName.Restore();
                        originalDetails.Restore();
                    }

                    Set(limit, fed);
                    Set(maximum, fed);
                    Set(change, fed);
                    Set(name, fed);
                    plaque.Show(fed);
                    Set(aura, naturalAura && !fed && (done));
                    road.facts.enabled = road.foodName.enabled = road.summary.enabled = !fed;
                    flame.Show(!done);
                }

                if (done)
                {
                    foodLight.Update(1);
                    return;
                }

                bool active = lift.Step();
                bool hot = !active && road.WaitingForChoice && road.food.raycastTarget && (Pointed(road.food) || Pointed(road.right));
                if (active != moving || warm != hot)
                {
                    bool struck = hot && !warm;
                    moving = active;
                    warm = hot;
                    if (struck || !moving && away)
                    {
                        flame.Play(.79f);
                        start = Time.unscaledTime;
                    }

                    if (moving)
                        flame.Finish();
                    flame.SetVerticesDirty();
                    away = moving;
                }

                float time = Calm || away ? 1 : Part((Time.unscaledTime - start) / .68f, .41f, 1);
                foodLight.Update(time);
            }, () =>
            {
                lift.Return();
                road.summary.enabled = true;
            });
        }
    }
}
