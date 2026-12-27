using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static GameLab.UI.Details.Inlay;

namespace GameLab.UI
{
    public sealed partial class InventoryDesk
    {
        internal IReadOnlyList<Vector2Int> ExpansionSpaces => choices;
    }
}

namespace GameLab.UI.Details
{
    public sealed partial class UiDetails
    {
        static readonly Color Suede = new Color32(46, 23, 14, 245);
        static void Pocket(Inlay m, float x, float y, float side, bool lit, bool plus, float heat = 0)
        {
            var tone = lit ? Honey : Amber;
            m.Enamel(x, y, side, side, side * .1f, lit ? new Color32(115, 69, 33, 245) : Suede, lit ? .96f : .82f, tone);
            if (lit)
                m.Glow(x, y, side * .61f, side * .61f, Honey, .11f);
            if (plus)
                Cross(m, x, y, side * .2f, heat);
            else if (!lit)
                m.Bead(x, y, 2.5f, Amber, .59f);
        }

        static void Cross(Inlay m, float x, float y, float radius, float hot)
        {
            var shade = Color.Lerp(Amber, Pearl, hot);
            var edge = Color.Lerp(Bronze, Amber, hot);
            m.Line(x - radius, y - 1.1f, x + radius, y - 1.1f, 2.8f, edge);
            m.Line(x + .8f, y - radius, x + .8f, y + radius, 2.7f, edge);
            m.Line(x - radius, y, x + radius, y, 1.85f, shade);
            m.Line(x, y - radius, x, y + radius, 1.8f, shade);
            m.Bead(x, y, 2.48f, Pearl);
            if (hot > 0)
                m.Glow(x, y, radius * 2, radius * 2, Honey, .16f * hot);
        }

        void ShowLevel(LevelUpView level)
        {
            var parent = Field<CanvasGroup>(level, "Content");
            var gains = Field<TMP_Text>(parent, "Growth Rewards");
            var label = Text(parent.transform, "New storage", gains, 340, 52, 28, Linen, 0, -225);
            var power = Text(parent.transform, "New mana", gains, 302, 52, 28, Linen, 0, -225);
            int count = 0, mp = 0;
            bool visible = false;
            float half = 0, reveal = 0;
            var cells = Accent(parent.transform, "Pending slots", 826, 139, (m, t) =>
            {
                float x = mp > 0 ? -half : 0;
                // Reuse the workshop pocket, including the same brass mark, before the first cell is chosen.
                float diameter = Mathf.Min(55, 297f / Mathf.Max(1, count) - 7);
                for (int j = 0; j < count; j++)
                {
                    float spot = x + (j - (count - 1) * .5f) * (diameter + 9);
                    float f = Part(t, j * .58f / count, .4f + j * .58f / count);
                    Pocket(m, spot, 0, diameter, false, true, Rise(f));
                    m.Spark(spot + diameter * .39f, diameter * .39f, 7.4f, Rise(f));
                }

                if (count > 0 && mp > 0)
                    m.Divide(0, -30, 119, Amber, .64f);
                if (mp > 0)
                {
                    float center = count > 0 ? half : 0;
                    m.Rule(center, 0, 165, Cool, .74f);
                    m.Glint(center, 0, 139, Rise(Part(t, .42f, 1)), Moon);
                }

                float end = count > 0 && mp > 0 ? half + 143 : Mathf.Max(135, count * (diameter + 9) * .5f + 21);
                for (int k = -1; k <= 1; k += 2)
                {
                    // Echo the thread on the next screen, with the light travelling towards the pockets.
                    float edge = end - 9;
                    var tip = At(k * edge, 0);
                    var start = At(k * (edge + 85), 0);
                    var a = At(k * (edge + 55), -7);
                    var b = At(k * (edge + 31), 10);
                    m.Silk(start, a, b, tip, Amber, .62f, 1.42f);
                    m.Bead(tip.x, tip.y, 3, Amber, .88f);
                    var point = Along(start, a, b, tip, Ease(Part(t, 0, .52f)));
                    m.Glint(point.x, point.y, 29, Rise(Part(t, 0, .56f)), Honey);
                }
            }, 0, -148);
            RawImage mana = null;
            var inventory = showcase.testBag;
            var model = inventory.Inventory;
            int lastCells = model?.PendingCells ?? 0;
            int lastMp = Run.player ? Run.player.MaxMp : 0;
            void Hide()
            {
                Set(label, false);
                Set(power, false);
                cells.Show(false);
                if (mana)
                    Set(mana, false);
                gains.enabled = true;
                reveal = 0;
                visible = false;
            }

            Hide();
            Listen(this, _ =>
            {
                var bag = inventory.Inventory;
                if (bag == null || !Run.player)
                    return;
                bool playing = level.gameObject.activeInHierarchy;
                if (playing && !visible)
                {
                    // Sample only the delta paid by this victory, including simultaneous level gains.
                    count = Mathf.Max(0, bag.PendingCells - lastCells);
                    mp = Mathf.Max(0, Run.player.MaxMp - lastMp);
                    visible = true;
                    if (count + mp > 0 && count <= 10)
                    {
                        half = count > 0 && mp > 0 ? 176 : 0;
                        gains.enabled = false;
                        cells.Show(true);
                        if (count > 0)
                        {
                            Set(label, true);
                            Center(label, -half, -225, 332, 52);
                            label.text = $"가방 확장    <color=#FFD187>+{count}칸</color>";
                        }

                        if (mp > 0)
                        {
                            Set(power, true);
                            Center(power, half, -225, 327, 52);
                            power.text = $"최대 마나    <color=#A8E5E7>+{mp}</color>";
                            if (!mana)
                            {
                                var atlas = Field<RawImage>(Screen<ItemBrowser>().unlocks.confirmation.transform, "Spool");
                                mana = Badge(parent.transform, "Mana award", atlas.texture, 77, 77);
                                mana.uvRect = new Rect(.25f, .35f, .25f, 1f / 3 - .0167f);
                            }

                            Center(mana, half - 3, -148, 77, 73);
                            Set(mana, true);
                        }
                    }
                }

                if (!playing && visible)
                    Hide();
                if (playing && !gains.enabled)
                {
                    // Sample the real reward cue before hiding the original lettering. Use
                    // the same reveal for the caption, mana and slots, including reduced motion.
                    float alpha = Calm ? 1 : Mathf.Max(reveal, gains.alpha);
                    if (reveal == 0 && alpha > 0)
                        cells.Play(.64f);
                    reveal = alpha;
                    cells.canvasRenderer.SetAlpha(alpha);
                    if (count > 0)
                        label.canvasRenderer.SetAlpha(alpha);
                    if (mp > 0)
                    {
                        power.canvasRenderer.SetAlpha(alpha);
                        if (mana)
                            mana.canvasRenderer.SetAlpha(alpha);
                    }

                    if (gains.alpha != 0)
                        gains.alpha = 0;
                }

                lastCells = bag.PendingCells;
                lastMp = Run.player.MaxMp;
            });
        }

        void ShowExpansion(GrowthBench bench)
        {
            var desk = showcase.inventory;
            var tracker = bench.progress;
            var gridSeam = bench.thread;
            var panel = bench.GetComponent<UiPanel>();
            BagGrid grid = null;
            int count = 0, total = 0;
            var order = new List<Vector2Int>(8);
            var labels = new List<TMP_Text>(4);
            var masked = new List<TMP_Text>(32);
            var buttons = new List<Button>(32);
            int hovered = -1;
            const float step = 116;
            float Station(int n) => (n - (total - 1) * .5f) * step;
            var row = Accent(tracker.transform, "Sewing order", 475, 66, (m, t) =>
            {
                for (int i = 0; i < total; i++)
                {
                    float x = Station(i);
                    bool selected = i < count;
                    if (i > 0)
                    {
                        var from = At(x - step + 25, 0);
                        var to = At(x - 25, 0);
                        if (selected)
                        {
                            m.Silk(from, from + At(19, -10), to + At(-24, 5), to, Honey, .81f, 1.51f);
                            if (i == count - 1)
                                m.Glint(Mathf.Lerp(from.x, to.x, Ease(t)), 0, 27, Rise(t), Amber);
                        }
                        else
                        {
                            for (int n = 0; n < 8; n++)
                            {
                                float q = from.x + 4 + n * (step - 56) / 8;
                                m.Line(q, 0, q + 3.8f, 0, 1.38f, Fade(Amber, .65f));
                            }
                        }
                    }

                    if (count == 0 && !selected)
                    {
                        m.Enamel(x, 0, 49, 49, 4.9f, Suede, .82f, Amber);
                        // The small inset plus is a guide. Only the full-size marks on the bag respond.
                        var dim = Fade(Amber, .53f);
                        m.Line(x - 6, 0, x + 6, 0, 1.65f, dim);
                        m.Line(x, -6, x, 6, 1.65f, dim);
                    }
                    else
                        Pocket(m, x, 0, 49, selected, false);
                    if (selected && i == count - 1)
                        m.Glint(x, 24, 59, Rise(Part(t, .36f, 1)), Amber);
                    else if (!selected && count == 0)
                        m.Spark(x + 21, 20, 5, Rise(Part(t, i * .11f, .69f + i * .11f)));
                }
            });
            var stitch = Accent(gridSeam.transform, "Available openings", 100, 100, (m, t) =>
            {
                if (!grid || total == 0)
                    return;
                var coords = desk.ExpansionSpaces;
                var stepSize = grid.CellStep;
                float w = Mathf.Max(12, stepSize.x - 8), h = Mathf.Max(12, stepSize.y - 8);
                float r = Mathf.Clamp(Mathf.Min(w, h) * .087f, 2, 5.5f);
                for (int n = 0; n < coords.Count; n++)
                {
                    Vector2 p = m.rectTransform.InverseTransformPoint(grid.CellCenter(coords[n]));
                    bool active = n < count;
                    float heat = hovered == n ? 1 : 0;
                    if (active)
                    {
                        m.Edge(p.x, p.y, w, h, r, Honey, .83f);
                        m.Rule(p.x, p.y + h * .5f - 2, w * .85f, Honey, .78f);
                        if (n == count - 1)
                            m.Spark(p.x + w * .5f - 3, p.y + h * .5f - 5, 8, Rise(Part(t, .02f, .51f)));
                    }
                    else
                    {
                        float flicker = count == 0 ? Rise(t) * .56f : 0;
                        m.Edge(p.x, p.y, w, h, r, Amber, .37f + heat * .35f + flicker * .39f);
                        Cross(m, p.x, p.y, Mathf.Clamp(Mathf.Min(w, h) * .19f, 4, 10.5f), Mathf.Max(heat, flicker));
                    }
                }
            });
            var mask = stitch.rectTransform;
            mask.anchorMin = Vector2.zero;
            mask.anchorMax = Vector2.one;
            mask.sizeDelta = Vector2.zero;
            var action = Field<UiControl>(panel, "control_j-btn_0");
            var finish = Accent(action.visual, "Seam finished", 384, 27, (m, t) =>
            {
                float f = Part(t, .37f, 1);
                m.Glint(-112 + 224 * Ease(f), 0, 127, Rise(f), Amber);
            }, 0, 28);
            Place(bench.hint, 1260, 769, 877, 59);
            Fit(bench.hint, 24, 21);
            void Clear()
            {
                foreach (var t in masked)
                    if (t)
                        t.enabled = true;
                masked.Clear();
                buttons.Clear();
            }

            Listen(bench.page, open =>
            {
                var bag = desk.Model;
                if (!bag.IsExpanding)
                    return;
                var picked = bag.ExpansionSelection;
                bool changed = open || grid != showcase.VisibleBag.grid || picked.Count != count || total != bag.SelectionTarget || buttons.Count != desk.ExpansionSpaces.Count;
                if (!changed)
                    for (int n = 0; n < count; n++)
                        if (order[n] != picked[n])
                        {
                            changed = true;
                            break;
                        }

                if (changed)
                {
                    int old = open ? 0 : count;
                    Clear();
                    grid = showcase.VisibleBag.grid;
                    total = bag.SelectionTarget;
                    count = picked.Count;
                    order.Clear();
                    foreach (var coordinate in picked)
                        order.Add(coordinate);
                    tracker.enabled = false;
                    while (labels.Count < total)
                    {
                        var t = Text(tracker.transform, "Stitch " + (labels.Count + 1), bench.hint, 41, 42, 24, Pearl);
                        t.text = (labels.Count + 1).ToString();
                        labels.Add(t);
                    }

                    for (int n = 0; n < labels.Count; n++)
                    {
                        Set(labels[n], n < count);
                        if (n < total)
                            Center(labels[n], Station(n), 0, 41, 42);
                    }

                    // BagGrid builds one sibling per open cell first, followed by the actual choice controls.
                    // Keep the choice button itself, its highlight, keyboard navigation and picked number.
                    for (int i = 0; i < desk.ExpansionSpaces.Count; i++)
                    {
                        var target = grid.content.GetChild(bag.OpenCount + i);
                        if (!target.TryGetComponent<Button>(out var button))
                            continue;
                        buttons.Add(button);
                        var symbol = target.GetComponentInChildren<TMP_Text>(true);
                        if (i >= count && symbol && symbol.text == "+")
                        {
                            masked.Add(symbol);
                            symbol.enabled = false;
                        }
                    }

                    bool adding = count > old;
                    stitch.Play(adding || open ? .44f : 0);
                    row.Play(adding || open ? .53f : 0);
                    if (adding && count == total)
                        finish.Play(.62f);
                    else
                        finish.Finish();
                }

                int hot = -1;
                for (int n = count; n < buttons.Count; n++)
                    if (Pointed(buttons[n]))
                    {
                        hot = n;
                        break;
                    }

                if (hovered != hot)
                {
                    hovered = hot;
                    stitch.SetVerticesDirty();
                }
            }, () =>
            {
                Clear();
                order.Clear();
                grid = null;
                count = total = 0;
                tracker.enabled = true;
            });
        }
    }
}
