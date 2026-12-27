using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using static GameLab.UI.Details.Inlay;

namespace GameLab.UI
{
    public sealed partial class MerchantCounter
    {
        internal Button RestockControl => refresh;
        internal TMP_Text RestockLabel => refreshLabel;
        internal UiWidget PriceConfirmation => submit;
        internal int AvailableGold => wallet;

        internal enum QuoteKind
        {
            None,
            Trade,
            Short
        }

        internal QuoteKind Quotation { get; private set; }

        internal void DescribeUnaffordableItem()
        {
            if (Quotation != QuoteKind.Short || Selected == null)
                return;
            status.text = Stats(Selected);
            status.color = new Color32(244, 218, 175, 255);
        }
    }
}

namespace GameLab.UI.Details
{
    public sealed partial class UiDetails
    {
        void DressShelf(MerchantCounter merchant)
        {
            var rack = merchant.stock;
            var linkedPrices = new Dictionary<BagItemView, Action<bool>>();
            Action<bool> Make(BagItemView view, MerchantPrice tag)
            {
                var plate = R(tag);
                float delay = 0;
                var gleam = Accent(plate, "New stock", 1, 1, (m, t) =>
                {
                    if (t >= 1 || t <= delay)
                        return;
                    var area = m.rectTransform.rect;
                    float p = Part(t, delay, 1);
                    float y = area.yMax - .4f;
                    float x = (Ease(p) - .5f) * (area.width - 9);
                    m.Glint(x, y, 23, Rise(p), Honey);
                    m.Glow(x, y, 9, 4, Amber, .61f * Rise(p));
                });
                StretchToParent(gleam);
                BagItem product = null;
                return roll =>
                {
                    if (!tag || !tag.gameObject.activeInHierarchy || view.entry?.source == null)
                        return;
                    bool fresh = product != view.entry.source;
                    product = view.entry.source;
                    if (roll && fresh)
                    {
                        delay = Mathf.Clamp01(view.entry.position.x * view.owner.CellStep.x / R(rack).rect.width) * .52f;
                        gleam.Play(.46f);
                    }
                    else if (fresh)
                        gleam.Finish();
                };
            }

            int last = -1;
            Listen(rack, first =>
            {
                int left = Run.RefreshesLeft;
                bool roll = !first && last > left;
                last = left;
                foreach (var tile in rack.Items)
                {
                    if (!tile || !tile.isActiveAndEnabled)
                        continue;
                    if (!linkedPrices.TryGetValue(tile, out var styleTag))
                    {
                        var tag = tile.GetComponentInChildren<MerchantPrice>(true);
                        if (!tag)
                            continue;
                        styleTag = Make(tile, tag);
                        linkedPrices.Add(tile, styleTag);
                    }

                    styleTag(roll);
                }
            });
            WhenCreated(() => merchant.RestockControl, b => NewStock(merchant, b));
        }

        void NewStock(MerchantCounter merchant, Button button)
        {
            var prompt = merchant.RestockLabel;
            // The prefab's ButtonMotion already moves and scales this caption.
            // Make the value and engraving share its pivot and the same lift.
            Fit(prompt, 21, 18);
            Center(prompt, 0, -.55f, 208, 40);
            prompt.margin = new Vector4(0, 0, 84, 0);
            var amount = Text(prompt.transform, "Free exchanges", prompt, 55, 36, 21, Honey, 67, 0);
            int left = -1;
            var rule = Accent(prompt.transform, "Exchanges left", 210, 40, (m, t) =>
            {
                float hit = Rise(t);
                m.Divide(19, 0, 31, Amber, .74f);
                if (t < 1)
                    m.Glint(49 + 36 * Ease(t), -13, 56, hit * .89f, Honey);
            });
            // Use the shop's own restock anchor. The button remains inactive and never
            // takes keyboard focus or a pointer event once its allowance is gone.
            var anchor = R(button);
            var notice = Text(anchor.parent, "Free exchange exhausted", prompt, 235, 42, 21,
                new Color32(214, 179, 135, 255), anchor.anchoredPosition.x, anchor.anchoredPosition.y);
            notice.text = "무료 교체 소진";
            notice.ForceMeshUpdate(true);
            float offset = notice.textBounds.extents.x + 13;
            Accent(notice.transform, "End of exchanges", 298, 40, (m, _) =>
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    float x = side * offset;
                    float end = x + side * Mathf.Max(25, 126 - offset);
                    m.Line(At(x, 0), At(end, 0), 1.25f, new Color32(218, 164, 96, 192), new Color32(218, 164, 96, 0));
                    m.Bead(x, 0, 3, new Color32(239, 184, 101, 255), .92f);
                }
            });
            Set(notice, !button.gameObject.activeSelf);
            Listen(merchant.stock, first =>
            {
                int now = Run.RefreshesLeft;
                if (first || now != left)
                    Set(notice, now == 0);
                if (now == 0)
                {
                    left = 0;
                    return;
                }

                if (!first && now == left && prompt.text == "무료 교체")
                    return;
                bool spent = !first && now < left;
                left = now;
                prompt.text = "무료 교체";
                amount.text = now + "회";
                rule.Play(spent ? .42f : 0);
            });
        }

        [SerializeField]
        TitleRelief lockedPrice;
        // Keep the same type, dividers and baseline as a quote changes from
        // affordable to unavailable. The shop still owns the transaction.
        void FitLedger(MerchantCounter merchant)
        {
            var balance = merchant.balance;
            var heading = merchant.totalLabel;
            var parent = balance.transform.parent;
            var titles = new TMP_Text[3];
            var totals = new TMP_Text[3];
            const float mid = 760;
            for (int i = 0; i < 3; i++)
            {
                float x = 1502 + (i - 1) * 139;
                titles[i] = Text(parent, "Ledger column " + i, heading, 131, 24, 17.5f, Quiet);
                totals[i] = Text(parent, "Ledger amount " + i, balance, 131, 31, 23, Linen);
                Place(titles[i], x, mid - 14, 131, 24);
                Place(totals[i], x, mid + 14, 131, 31);
            }

            var tint = Amber;
            var rule = Accent(parent, "Ledger divisions", 415, 64, (m, t) =>
            {
                m.Divide(-69.5f, 0, 52, Amber, .54f);
                m.Divide(69.5f, 0, 52, Amber, .54f);
                if (t >= 1)
                    return;
                float p = Part(t, .19f, 1);
                m.Glint(101 + 76 * Ease(p), -30, 48, Rise(p) * .68f, tint);
            });
            Place(rule, 1502, mid, 415, 64);
            TitleRelief icon = null;
            TMP_Text caption = null;
            LabelLayout saved = default;
            void ShowLock(bool visible)
            {
                if (!visible)
                {
                    if (icon && icon.gameObject.activeSelf)
                    {
                        Set(icon, false);
                        saved.Restore(true);
                    }

                    return;
                }

                if (!icon)
                {
                    var action = merchant.PriceConfirmation;
                    caption = action.texts[0];
                    saved = new LabelLayout(caption);
                    icon = Instantiate(lockedPrice, action.anchor, false);
                    icon.name = "Unavailable";
                    icon.color = Quiet;
                    icon.transform.localScale = Vector3.one * .64f;
                }

                Set(icon, true);
                Fit(caption, 26, 21);
                float label = caption.GetPreferredValues(caption.text, 334, 56).x;
                Center(caption, 16, 0, 336, 52);
                Center(icon, -.5f * label - 5, 0, 32, 37);
            }

            void Present(bool visible)
            {
                balance.enabled = heading.enabled = !visible;
                foreach (var column in titles)
                    Set(column, visible);
                foreach (var field in totals)
                    Set(field, visible);
                rule.Show(visible);
            }

            BagItem previous = null;
            bool on = false, credit = false;
            int held = 0, change = 0;
            MerchantCounter.QuoteKind last = MerchantCounter.QuoteKind.None;
            string info = null;
            void Close()
            {
                ShowLock(false);
                Present(false);
                previous = null;
                on = false;
            }

            Close();
            Listen(parent, enter =>
            {
                var chosen = merchant.Selected;
                var quote = merchant.Quotation;
                bool visible = chosen != null && quote != MerchantCounter.QuoteKind.None;
                if (!visible)
                {
                    if (on)
                        Close();
                    return;
                }

                if (!enter && previous == chosen && held == merchant.AvailableGold && change == merchant.Delta && last == quote && credit == merchant.Selling && merchant.status.text == info)
                    return;
                if (!on)
                    Present(true);
                on = true;
                previous = chosen;
                last = quote;
                credit = merchant.Selling;
                held = merchant.AvailableGold;
                change = merchant.Delta;
                bool shortfall = quote == MerchantCounter.QuoteKind.Short;
                ShowLock(shortfall);
                if (shortfall)
                    merchant.DescribeUnaffordableItem();
                info = merchant.status.text;
                titles[0].text = "보유";
                titles[1].text = shortfall ? "구매가" : credit ? "받는 금액" : "지불";
                titles[2].text = shortfall ? "부족" : credit ? "판매 후" : "구매 후";
                totals[0].text = held + " G";
                totals[1].text = (shortfall ? "" : credit ? "+" : "−") + Mathf.Abs(change) + " G";
                totals[1].color = shortfall ? Linen : credit ? Mint : Honey;
                totals[2].text = (shortfall ? -1 : 1) * (held + change) + " G";
                totals[2].color = shortfall ? Clay : credit ? new Color32(181, 235, 204, 255) : Pearl;
                tint = shortfall ? Clay : credit ? Mint : Amber;
                rule.Play(.37f);
            }, Close);
        }
    }
}
