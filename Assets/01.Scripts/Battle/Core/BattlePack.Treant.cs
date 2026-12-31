using System;
using System.Linq;
using OZGL4.Monsters;

namespace OZGL4.BattleCore
{
    public sealed partial class BattlePack
    {
        TreantTurn Trees => projection == null ? enemies.Trees : projection.Trees;

        // 점유한 가방 칸은 유지한다. 전투 중 새로 발동하는 효과와 부품 경로에서만 건너뛴다.
        internal BagItem Captured => Trees?.Captured;

        internal bool BoundByTree(BagItem gear) =>
            Trees != null && Trees.Holder(gear) != TreantRole.None;

        internal string BindingHint(BagItem gear) => Trees?.Holder(gear) switch
        {
            TreantRole.Root => "덩굴목을 직접 치면 아이템을 되찾습니다.",
            TreantRole.Hook => "가시 덩굴목을 직접 치면 아이템을 되찾습니다.",
            _ => VineHint
        };

        internal string BindingName(BagItem gear) => Trees?.Holder(gear) switch
        {
            TreantRole.Root or TreantRole.Hook => "뿌리에 잡힘",
            _ => "덩굴 봉인"
        };

        // 같은 물약을 검을 쓰기 전과 후에 두 번 세지 않는다. 비용과 회복량은 실제 장비값을 쓴다.
        bool CanFollow(BagItem strike, BagItem next, int mp)
        {
            int price = strike == null ? 0 : ManaCost(strike);
            int second = ManaCost(next);
            bool paid = false;
            bool Enough()
            {
                if (!paid && mp >= price)
                {
                    paid = true;
                    mp = strike?.Awakened == true ? 0 : mp - price;
                }
                return paid && mp >= second;
            }
            if (Enough()) return true;
            foreach (var item in bag.Items)
            {
                if (item.Record.Effect != EffectKey.Mana || spent.Contains(item) || IsBound(item)) continue;
                int cost = ManaCost(item);
                if (cost > mp) continue;
                mp = Math.Max(mp, Math.Min(actor.MaxMp, mp - cost + InventoryActions.BaseAmount(item)));
                if (Enough()) return true;
            }
            return false;
        }

        bool AvailableToTree(BagItem item) => TreantTurn.CanSnare(item) &&
            !IsBound(item) && !CoreOnly(item);

        // 보석과 연결 부품은 장착 중에 발동하므로 남은 마나가 없어도 잡을 수 있다.
        bool WithinReach(BagItem weapon, BagItem item, int mp) =>
            ItemLinks.CanUse(item.Record) ? CanFollow(weapon, item, mp) :
                weapon == null || ManaCost(weapon) <= mp;

        void PrepareBindings()
        {
            var turn = Trees;
            if (turn == null || !turn.Binding) return;
            // 매번 첫 방패만 잡지 않도록 2턴은 첫 번째, 4턴은 두 번째 후보를 예고한다.
            BagItem first = null;
            foreach (var item in bag.Items)
            {
                if (!AvailableToTree(item)) continue;
                foreach (var blade in bag.Items)
                {
                    if (!ItemLinks.Direct(blade) || CoreOnly(blade) || spent.Contains(blade) ||
                        !WithinReach(blade, item, actor.CurrentMp)) continue;
                    if (first == null && turn.Round == 4)
                    {
                        first = item;
                        break;
                    }
                    turn.PrepareHook(item);
                    return;
                }
            }
            if (first != null) turn.PrepareHook(first);
        }

        void CommitBinding(BagItem gear, int slot, bool core)
        {
            var turn = Trees;
            if (turn == null || !turn.Binding || turn.Watched == null) return;
            var item = turn.Watched;
            if (!ItemLinks.Direct(gear))
            {
                // 먼저 마신 물약의 실물과 예고를 함께 지우고 다음 검으로 다른 물건을 잡지 않는다.
                if (gear == item && gear.Record.category == ItemCategory.Consumable) turn.CancelWatch();
                return;
            }
            // 예고한 물약을 먼저 마셨다면 다른 물건을 대신 잡지 않는다.
            bool usable = !core && item != null && bag.Items.Contains(item) && AvailableToTree(item) &&
                WithinReach(null, item, projection?.Mp ?? actor.CurrentMp);
            turn.Used(gear, slot, usable);
        }
    }
}
