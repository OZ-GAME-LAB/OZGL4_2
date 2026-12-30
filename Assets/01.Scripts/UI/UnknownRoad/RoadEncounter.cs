using System;
using System.Collections.Generic;
using System.Linq;
using Dungeon;
using OZGL4.Growth;

namespace GameLab.UI
{
    // 숫자는 이어하기 파일의 칸 기록이기도 하므로 순서를 바꾸지 않는다.
    internal enum RoadKind { Enchant = 1, Thread, Gems, Meal, Well, Sign }

    internal sealed class RoadEncounter
    {
        internal static readonly int[,] Gems = {
            { 13002, 13001, 13007, 11009 }, { 13003, 13005, 13008, 12005 }, { 13004, 13006, 13009, 11011 }
        };
        internal static readonly int[] Odds = { 70, 60, 50 };
        internal static int More(int n) => (3 * n + 1) / 2;
        internal const int Limit = InventoryActions.MaxEnhancement;

        internal readonly MapData map;
        internal readonly MapNode node, target;
        internal readonly bool newBranch;
        internal readonly List<BagItem> equipment;
        internal readonly RoadKind kind;
        internal readonly int[] stones = new int[3];
        internal readonly bool[] spent = new bool[4];
        internal readonly int meal, lamp;
        internal readonly List<ItemData> drops = new();
        readonly Random roll;
        readonly Func<int, ItemData> item;
        internal int chosen, turns, threads, gold = 10, before, mana;
        internal bool done, lost, jackpot, fed;
        internal BagItem Gear => equipment[chosen];
        internal int Color => stones[chosen];
        internal int Matches => stones.Count(x => x == Color);
        internal static int PrizeGold(int matches) => matches == 3 ? 66 : matches == 2 ? 22 : 10;
        internal int Price => PrizeGold(Matches);
        internal int Prize => Gems[Color, Matches - 1];
        static readonly int[] Costs = { 10, 15, 25 };
        internal int Purse { get; private set; } = 40;
        internal int NextCost => done || turns >= Costs.Length ? 0 : Costs[turns];
        internal int FromWallet => Math.Max(0, NextCost - Purse);
        internal int Paid { get; private set; }
        internal bool CanThrow(RunGold wallet) => !done && !spent[chosen] && NextCost > 0 && wallet.Gold >= FromWallet;
        internal ItemData Item(int id) => item(id);

        internal RoadEncounter(MapData map, MapNode current, BagInventory bag, bool canEarnThread, Func<int, ItemData> lookup, RoadKind practice = default)
        {
            this.map = map;
            node = current;
            item = lookup;
            int seed = unchecked(map.Seed * 397 ^ current.Floor * 1789 ^ current.Lane * 97);
            roll = new Random(seed);
            target = RoadMap.StampTarget(map, current);
            newBranch = target != null && !node.Next.Contains(target);
            equipment = bag.Items.Where(i => ItemLinks.Equipment(i) && ItemLinks.CanEnhance(i.Record) && i.Enhancement < Limit).ToList();
            var menu = new List<int>();
            for (int id = 11001; id <= 11017; id++) AddGear(id);
            for (int id = 12001; id <= 12007; id++) AddGear(id);
            void AddGear(int id)
            {
                var data = item(id);
                if (data && RunGrowth.CanAppear(id) && data.Data.category is ItemCategory.Weapon or ItemCategory.Armor)
                    menu.Add(id);
            }
            var pool = new List<RoadKind>();
            if (equipment.Count >= 2) pool.Add(RoadKind.Enchant);
            if (canEarnThread) pool.Add(RoadKind.Thread);
            if (Gems.Cast<int>().All(id => item(id))) pool.Add(RoadKind.Gems);
            int mealIndex = pool.Count;
            if (!bag.Items.Any(i => i.Record.id == 15007) && item(15007) && item(13001)) pool.Add(RoadKind.Well);
            if (target != null) pool.Add(RoadKind.Sign);
            // 후보 선별만 독립적으로 뽑아 같은 경로의 보상과 재입장 결과를 보존한다.
            if (menu.Count > 0 && (!Dungeon.RunMode.Endless || practice != default || pool.Count == 0 ||
                new Random(seed ^ 0x46a0c1).Next(100) < 39))
                pool.Insert(mealIndex, RoadKind.Meal);
            if (pool.Count == 0) return;

            var seen = map.Floors.SelectMany(row => row).Where(n => n.Visited && n != node && n.RoadEvent != 0)
                .Select(n => (RoadKind)n.RoadEvent).ToArray();
            var fresh = pool.Except(seen).ToList();
            if (fresh.Count > 0) pool = fresh;
            else if (pool.Count > 1) pool.Remove(seen.LastOrDefault());
            bool Risk(RoadKind k) => k is RoadKind.Thread or RoadKind.Gems or RoadKind.Well;
            if (Risk(seen.LastOrDefault()) && pool.Exists(k => !Risk(k))) pool.RemoveAll(Risk);
            // 갈림길 조건을 충족하는 기회가 드물어 그때 우선 제시한다.
            kind = practice != default && pool.Contains(practice) ? practice :
                pool.Contains(RoadKind.Sign) ? RoadKind.Sign : pool[roll.Next(pool.Count)];
            switch (kind)
            {
                case RoadKind.Thread: threads = roll.Next(1, 11); break;
                case RoadKind.Gems:
                    for (int i = 0; i < 3; i++) stones[i] = roll.Next(3);
                    if (Matches == 3) SetGems();
                    break;
                case RoadKind.Meal: meal = menu[roll.Next(menu.Count)]; break;
                case RoadKind.Well: lamp = roll.Next(4); break;
            }
        }

        internal void Choose(int index)
        {
            if (done || index < 0) return;
            if (kind == RoadKind.Enchant && index < equipment.Count ||
                kind == RoadKind.Gems && index < 3 ||
                kind == RoadKind.Well && index < 4 && !spent[index]) chosen = index;
        }

        // 한 번의 입력으로 한 단계만 진행한다. 결산 중인 화면은 추가 입력을 받지 않는다.
        internal void Resolve(bool right, BagInventory bag, PlayerStatus player, RunGold wallet)
        {
            if (done) return;
            switch (kind)
            {
                case RoadKind.Enchant:
                    if (right) chosen = roll.Next(equipment.Count);
                    before = Gear.Enhancement;
                    int count = Math.Min(Limit - before, right ? 2 : 1);
                    for (int i = 0; i < count; i++) bag.TryEnhance(Gear, Limit);
                    break;
                case RoadKind.Thread:
                    if (!right) break;
                    lost = roll.Next(100) >= Odds[turns++];
                    threads = lost ? 0 : More(threads);
                    if (!lost && turns < 3) return;
                    jackpot = !lost;
                    break;
                case RoadKind.Gems:
                    if (right)
                        for (int i = 0; i < 3; i++)
                            if (i != chosen) stones[i] = roll.Next(3);
                    SetGems();
                    break;
                case RoadKind.Meal:
                    mana = player.MaxMp;
                    if (right)
                    {
                        if (!player.CanIncreaseMaxMp || player.IncreaseMaxMp(1) != 1) return;
                        fed = true;
                    }
                    else drops.Add(item(meal));
                    break;
                case RoadKind.Well:
                    if (right)
                    {
                        if (!CanThrow(wallet)) return;
                        int price = NextCost;
                        Paid = wallet.WithdrawUpTo(FromWallet);
                        Purse = Math.Max(0, Purse - price);
                        turns++;
                        if (chosen == lamp)
                        {
                            jackpot = true;
                            drops.Add(item(15007));
                            drops.Add(item(13001));
                        }
                        else
                        {
                            spent[chosen] = true;
                            if (turns < 3) { chosen = Array.IndexOf(spent, false); return; }
                            lost = true;
                        }
                    }
                    gold = Purse;
                    break;
                case RoadKind.Sign:
                    RoadMap.Stamp(map, node, target, right ? NodeType.Rest : NodeType.Shop);
                    break;
            }
            done = true;
        }

        void SetGems()
        {
            jackpot = Matches == 3;
            gold = Price;
            drops.Add(item(Prize));
            if (jackpot) drops.Add(item(Gems[Color, 3]));
            done = true;
        }
    }
}
