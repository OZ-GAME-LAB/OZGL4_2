using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static GameLab.UI.Details.Inlay;
using System.Linq;

namespace GameLab.UI.Details
{
    public sealed partial class UiDetails
    {
        void LeftBehind(InventoryDesk desk)
        {
            var window = desk.discardName.transform.parent;
            var loss = Field<TMP_Text>(window, "Confirm");
            var hint = desk.discardHint;
            var gold = Field<RawImage>(desk.TreasureLabel, "Gold coin");
            var cancel = R(desk.discardCancel);
            var confirm = R(desk.discardAccept);
            var slots = desk.promptIcons.Select(i => R(i.transform.parent)).ToArray();
            var start = new Vector2[slots.Length];
            var scale = new Vector3[slots.Length];
            var previousLoss = new LabelLayout(loss);
            var previousHint = new LabelLayout(hint);
            Vector2 left = cancel.anchoredPosition, right = confirm.anchoredPosition;
            bool active = false;
            int amount = 0;
            var divider = Accent(window, "What stays", 576, 246, (g, t) =>
            {
                float enter = Rise(t);
                g.Rule(0, -32, 484, Amber, .58f);
                if (amount > 0)
                    g.Glint(0, -32, 125, .78f * enter, Honey);
            });
            var coin = Badge(divider.transform, "Retained coin", gold.texture, 42, 42);
            coin.uvRect = gold.uvRect;
            var lights = new Inlay[slots.Length];
            for (int i = 0; i < slots.Length; i++)
            {
                int id = i;
                lights[i] = Accent(slots[i], "Unclaimed", 90, 90, (g, t) =>
                {
                    if (!desk.promptIcons[id].enabled)
                        return;
                    float p = Part(t, .084f * id, .48f + .084f * id);
                    g.Glow(0, -23, 44, 26, Amber, .26f * Rise(p));
                    g.Glint(-24 + 48 * Ease(p), -40, 39, .95f * Rise(p), Honey);
                });
                lights[i].transform.SetAsFirstSibling();
                lights[i].Show(false);
            }

            divider.Show(false);
            void Restore()
            {
                if (!active)
                    return;
                active = false;
                for (int i = 0; i < slots.Length; i++)
                {
                    slots[i].anchoredPosition = start[i];
                    slots[i].localScale = scale[i];
                    lights[i].Show(false);
                }

                previousLoss.Restore();
                previousHint.Restore();
                divider.Show(false);
                cancel.anchoredPosition = left;
                confirm.anchoredPosition = right;
            }

            void Line(TMP_Text field, float x, float y, float w, float size, Color tint)
            {
                Fit(field, size, 18);
                field.color = tint;
                Center(field, x, y, w, 42);
            }

            Listen(desk.discardPrompt.transform, _ =>
            {
                if (!desk.LeavingLoot)
                {
                    Restore();
                    return;
                }

                if (active)
                    return;
                active = true;
                int shown = slots.Count(s => s.gameObject.activeSelf);
                amount = showcase.Loot?.HasCoins == true ? Run.PendingCoins : 0;
                float step = Mathf.Min(103, 528f / Mathf.Max(1, shown));
                for (int i = 0; i < slots.Length; i++)
                {
                    var slot = slots[i];
                    start[i] = slot.anchoredPosition;
                    scale[i] = slot.localScale;
                    if (!slot.gameObject.activeSelf)
                        continue;
                    slot.anchoredPosition = At((i - (shown - 1) * .5f) * step, 69);
                    slot.localScale = scale[i] * Mathf.Min(1, step / 96);
                    lights[i].Show(true);
                    lights[i].Play(.84f);
                }

                divider.Show(true);
                divider.Play(.63f);
                Set(coin, amount > 0);
                Line(loss, 0, -4, 554, 24.5f, Clay);
                if (amount > 0)
                {
                    hint.text = $"남은 금화 {amount:N0}개는 자동으로 챙깁니다.";
                    Line(hint, 21, -60, 477, 22, Linen);
                    Center(coin, -hint.GetPreferredValues(hint.text).x * .5f - 5, -60, 35, 35);
                }
                else
                    Line(hint, 0, -60, 532, 22, Linen);
                AlignInside(cancel, window, -132, -126);
                AlignInside(confirm, window, 132, -126);
            }, Restore);
        }
    }
}
