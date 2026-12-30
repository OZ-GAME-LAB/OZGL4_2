using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static GameLab.UI.Details.Inlay;

namespace GameLab.UI
{
    public sealed partial class RunSession
    {
        internal int PendingCoins
        {
            get
            {
                int amount = 0;
                if (rewards != null)
                    foreach (var chest in rewards)
                        amount += chest.gold;
                return amount;
            }
        }
    }

    public sealed partial class InventoryDesk
    {
        internal IReadOnlyList<BagItem> OfferedLoot => Reward && !onBench && !sampleTray ? arrangement.Offers : null;

        internal bool HasPackedItem(BagItem item) => arrangement != null && arrangement.Contains(item);
        internal bool HasItemOnFloor => unpacked.Count != 0;
        internal TMP_Text TreasureLabel => lootBalance;
        internal BagGrid InventoryGrid => Grid;
    }
}

namespace GameLab.UI.Details
{
    public sealed partial class UiDetails
    {
        void LabelTreasure(InventoryDesk desk)
        {
            var deskTitle = desk.counter;
            var message = desk.trayNote;
            var help = desk.guidance;
            var top = desk.TreasureLabel;
            var original = Field<RawImage>(top, "Gold coin");
            var divider = Field<Image>(top, "Separator");
            var startTitle = R(deskTitle).anchoredPosition;
            var startNote = R(message).anchoredPosition;
            var startHelp = help.margin;
            var startBalance = R(top).anchoredPosition;
            var startAlign = top.alignment;
            var startDivide = R(divider).anchoredPosition;
            var startIcon = R(original).anchoredPosition;
            // Measure each icon with its own label. The two visible groups straddle the original rail midpoint.
            const float mid = 486;
            void AlignCounts(float itemWidth)
            {
                float balanceWidth = Mathf.Min(top.rectTransform.rect.width, top.GetPreferredValues(top.text).x);
                top.alignment = TextAlignmentOptions.Midline;
                float split = mid + (itemWidth + 50 - balanceWidth - 40) * .5f;
                float gap = Mathf.Clamp((440 - itemWidth - balanceWidth - 90) * .5f, 14, 35);
                float at = split + gap + 40 + balanceWidth * .5f;
                R(top).anchoredPosition = new Vector2(at, 4);
                float left = R(top).rect.width * .5f;
                R(divider).anchoredPosition = new Vector2(left + split - at, startDivide.y);
                R(original).anchoredPosition = new Vector2(left - balanceWidth * .5f - 25, startIcon.y);
                R(deskTitle).anchoredPosition = new Vector2(split - gap - itemWidth * .5f, 4);
            }

            var atlas = Field<RawImage>(Screen<ItemBrowser>().unlocks.confirmation.transform, "Spool");
            var pouch = Badge(deskTitle.transform, "Loose items", atlas.texture, 40, 40, -81, 1);
            pouch.uvRect = new Rect(.008f, .341f, .236f, .321f);
            var coin = Badge(help.transform, "Automatic gold", original.texture, 32, 32);
            coin.uvRect = original.uvRect;
            var gold = Accent(coin.transform, "Rim light", 45, 45, (m, t) => m.Spark(-9 + 15 * Ease(t), 10, 6, Rise(t)));
            var summary = Accent(deskTitle.transform, "Count reflection", 179, 20, (m, t) =>
            {
                m.Glint(8 + 49 * Ease(t), -17, 46, Rise(Part(t, .22f, .72f)), Amber);
            });
            var confirm = Accent(desk.confirm.transform, "Accept light", 242, 24, (m, t) =>
            {
                m.Glint(-83 + 166 * Ease(Part(t, .42f, 1)), 0, 85, Rise(Part(t, .42f, 1)), Amber);
            }, 0, 29);
            var check = Accent(message.transform, "Last pickup", 39, 37, (m, t) =>
            {
                m.Ring(0, 0, 12, 12, 1.36f, Amber, .84f);
                m.Line(-6, 0, -1, -4, 2.2f, Honey);
                m.Line(-1, -4, 7, 5, 2.2f, Honey);
                m.Spark(8, 8, 6, Rise(t));
            });
            BagGrid grid = null;
            BagItem received = null;
            var ring = Accent(desk.transform, "Slot reflection", 500, 480, (m, t) =>
            {
                if (received == null || !grid || !desk.HasPackedItem(received) || t >= 1)
                    return;
                float a = Rise(Part(t, .15f, .84f));
                if (a < .005f)
                    return;
                foreach (var q in received.OccupiedCells())
                {
                    Vector2 p = m.rectTransform.InverseTransformPoint(grid.CellCenter(q));
                    float w = grid.CellStep.x - 7, h = grid.CellStep.y - 7;
                    m.Edge(p.x, p.y, w, h, 5, Amber, .9f * a);
                    m.Glint(p.x, p.y + h * .5f, w * .81f, a, Honey);
                }
            });
            var taken = new HashSet<BagItem>();
            bool live = false, hasGold = false;
            string lastHelp = null, lastNote = null, lastTitle = null, lastBalance = null;
            void Clear()
            {
                Set(coin, false);
                Set(pouch, false);
                check.Show(false);
                ring.Show(false);
                confirm.Show(false);
                summary.Show(false);
                if (live)
                {
                    R(deskTitle).anchoredPosition = startTitle;
                    R(top).anchoredPosition = startBalance;
                    R(divider).anchoredPosition = startDivide;
                    R(original).anchoredPosition = startIcon;
                    R(message).anchoredPosition = startNote;
                    help.margin = startHelp;
                    top.alignment = startAlign;
                }

                lastBalance = null;
                hasGold = live = false;
                taken.Clear();
                received = null;
                lastHelp = lastNote = lastTitle = null;
            }

            Clear();
            Listen(deskTitle, open =>
            {
                var loot = showcase.Loot;
                var candidates = desk.OfferedLoot;
                if (loot == null || loot.Opening || loot.GoldOnly || candidates == null)
                {
                    if (live)
                        Clear();
                    return;
                }

                if (!live || open)
                {
                    Clear();
                    live = true;
                    grid = desk.InventoryGrid;
                    ring.transform.SetParent(grid.content, false);
                    ring.transform.SetAsLastSibling();
                    Center(ring, 0, 0, grid.content.rect.width, grid.content.rect.height);
                    ring.Show(true);
                    summary.Show(true);
                    confirm.Show(true);
                    Set(pouch, true);
                }

                bool fresh = false;
                for (int i = 0; i < candidates.Count; i++)
                {
                    var offered = candidates[i];
                    if (desk.HasPackedItem(offered))
                    {
                        if (taken.Add(offered))
                        {
                            received = offered;
                            fresh = true;
                        }
                    }
                    else
                    {
                        taken.Remove(offered);
                        if (received == offered)
                            received = null;
                    }
                }

                if (lastTitle != deskTitle.text || fresh || lastBalance != top.text)
                {
                    lastBalance = top.text;
                    lastTitle = deskTitle.text = $"전리품 {desk.FloorCount}개";
                    float span = deskTitle.GetPreferredValues(lastTitle).x;
                    AlignCounts(span);
                    Center(pouch, -span * .5f - 30, 1, 40, 40);
                }

                bool available = loot.HasCoins && !desk.HasItemOnFloor;
                if (lastHelp != help.text || hasGold != available)
                {
                    if (!desk.HasItemOnFloor)
                    {
                        help.text = available ? "남은 금화는 다음으로 넘어갈 때 자동으로 챙깁니다." : "남은 전리품은 두고 갑니다.";
                    }

                    Set(coin, available);
                    // The inventory reads the guidance anchor to position both native action buttons.
                    // Allocate type space inside its existing box, keeping that shared anchor fixed.
                    help.margin = startHelp + new Vector4(available ? 38 : 0, 0, 0, 0);
                    if (available)
                    {
                        float ink = help.GetPreferredValues(help.text).x - help.margin.x - help.margin.z;
                        Center(coin, (help.margin.x - help.margin.z - ink) * .5f - 22, 0, 32, 32);
                        if (!hasGold)
                            gold.Play(.44f);
                    }

                    hasGold = available;
                    lastHelp = help.text;
                }

                if (lastNote != message.text || fresh)
                {
                    bool plain = message.text == "클릭하거나 끌어서 가방과 바닥 사이로 물건을 옮기세요.";
                    if (plain)
                        message.text = "클릭하거나 끌어서 가방에 담으세요.";
                    if (fresh && received != null)
                    {
                        string title = received.Record.displayName;
                        string suffix = message.text.StartsWith("빈칸에 맞춰") ? " 돌려 담았습니다." : " 담았습니다.";
                        string post = message.text.StartsWith("다 담았습니다.") ? "   확정하기 전까지 바꿀 수 있습니다." : "";
                        message.text = title + Particle(title) + " 가방에" + suffix + post;
                        ring.transform.SetAsLastSibling();
                        ring.Play(.66f);
                        summary.Play(.74f);
                        confirm.Play(.74f);
                        check.Play(.58f);
                        check.Show(true);
                        Center(check, -message.GetPreferredValues(message.text).x * .5f - 23, 0, 39, 37);
                    }
                    else
                        check.Show(false);
                    lastNote = message.text;
                }

                if (received == null)
                    check.Show(false);
                var noteAt = startNote + Vector2.right * (check.gameObject.activeSelf ? 20 : 0);
                if (R(message).anchoredPosition != noteAt)
                    R(message).anchoredPosition = noteAt;
            }, Clear);
        }

        static string Particle(string item)
        {
            if (string.IsNullOrEmpty(item))
                return "";
            char last = item[^1];
            return last >= '가' && last <= '힣' ? (last - '가') % 28 == 0 ? "를" : "을" : "";
        }
    }
}
