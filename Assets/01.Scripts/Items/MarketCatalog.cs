using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

[Serializable]
internal sealed class MarketCatalog
{
    [Header("상점 · 후반 진열과 연계 상품 시작 층")]
    [Min(1)] public int largerShopFloor = 10;
    public Vector2Int stockCount = new(7, 14);
    public Vector2Int minimumSide = new(5, 7);
    [Header("가격표에 없는 신규 상품의 기본가")]
    [Min(2)] public int basePrice=ItemSupplyTable.DefaultBase, tierStep=ItemSupplyTable.DefaultStep,
        consumablePrice=ItemSupplyTable.DefaultConsumable;
    readonly System.Random marketRoll = new(), tierRoll = new();
    internal MerchantStock Stock { get; private set; }
    internal void Reset() => Stock = null;

    // float Progress(int floor, int floors) =>
    // 층 진행도. 1층 0, 마지막 층 직전 1
    internal float Progress(int floor, int floors) =>
        Mathf.InverseLerp(1, floors > 2 ? floors - 1 : Mathf.Max(2, largerShopFloor), floor);

    int Retail(ItemData item) => ItemSupplyTable.Price(item.Data, basePrice, tierStep, consumablePrice);

    internal ItemData[] Weapons(ItemData[] available, int floor, int floors) =>
        ItemSupplyTable.Weapons(available.Where(item => item.Data.category == ItemCategory.Weapon &&
            WeaponTiers.InSupply(item.Data,floor)), Progress(floor, floors), marketRoll)
            .Select(item => StockItem(item, floor, available)).ToArray();

    ItemData StockItem(ItemData item, int floor, ItemData[] available)
    {
        var next = WeaponTiers.Supply(item, floor, Dungeon.NodeType.Shop, tierRoll);
        return next == item || Array.IndexOf(available, next) >= 0 ? next : item;
    }

    internal MerchantStock Open(ItemData[] available, int floor, int floors, BagInventory bag,
        int gold, Func<ItemRecord, bool> pending, ItemData extra=null)
    {
        bool later = floor >= largerShopFloor;
        int wanted = later ? stockCount.y : stockCount.x;
        int side = Mathf.Clamp(later ? minimumSide.y : minimumSide.x, 3, 12);
        if (Stock == null) bag.ReleasePacts();
        // var pool = available.Where(i => i.Data.category != ItemCategory.Event && WeaponTiers.InSupply(i.Data)).ToArray();
        // 이벤트 아이템, 등장하지 않는 무기, 이미 가진 맥동 코어는 진열에서 제외
        var pool = available.Where(i => i.Data.category != ItemCategory.Event && WeaponTiers.InSupply(i.Data,floor) &&
            !ItemSupplyTable.CoreOwned(i.Data, bag)).ToArray();
        if (!TrySelect(pool, wanted, Progress(floor, floors), marketRoll, Stock, out var goods, out var recommendations))
            return null;
        var linked = later ? PreferLink(recommendations, goods, bag, gold, Retail, pending) : null;
        for (int i = 0; i < goods.Length; i++)
        {
            var original = goods[i];
            goods[i] = StockItem(original, floor, available);
            if (original == linked) linked = goods[i];
        }
        var next = MerchantStock.Create(extra ? goods.Append(extra).ToArray() : goods, bag, Retail, side, linked, Stock);
        if(next==null && extra)next=MerchantStock.Create(goods,bag,Retail,side,linked,Stock);
        if (next != null) Stock = next;
        return next;
    }

    // 직전 진열에 없던 상품을 우선한다. 교체할 수 없으면 기존 재고를 유지한다.
    internal static bool TrySelect(ItemData[] pool, int wanted, float progress, System.Random rng,
        MerchantStock previous, out ItemData[] goods, out ItemData[] recommendations)
    {
        IEnumerable<ItemData> Order(IGrouping<ItemCategory, ItemData> group) => group.Key switch
        {
            ItemCategory.Weapon => ItemSupplyTable.Weapons(group, progress, rng),
            ItemCategory.Gem or ItemCategory.Armor or ItemCategory.Support => ShelfOrder(group, progress, rng),
            _ => group
        };

        // 각 분류에서 하나씩 번갈아 진열. 연계 후보까지 같은 추첨 순서 사용.
        var ordered = pool.OrderBy(_ => rng.Next()).GroupBy(x => x.Data.category)
            .SelectMany(g => Order(g).Select((data, index) => (data, index)))
            .OrderBy(p => p.index).Select(p => p.data).ToArray();
        if (previous != null)
        {
            // 재구매품도 같은 진열대에 놓인다. 일반 상품과 연계 후보에 같은 제한을 적용한다.
            if (previous.Buybacks.Any(x => x.Record.Effect == EffectKey.RemedyPouch))
                ordered = ordered.Where(x => x.Data.Effect != EffectKey.RemedyPouch).ToArray();
            // 이미 구매해서 비어 있는 칸도 직전 진열 목록에 포함
            var fresh = ordered.Where(x => !previous.WasDisplayed(x)).ToArray();
            if (fresh.Length == 0 && previous.RemainingProducts >= Mathf.Min(wanted, ordered.Length))
            {
                goods = recommendations = null;
                return false;
            }
            if (fresh.Length >= wanted) ordered = fresh;
            else ordered = ordered.OrderBy(previous.WasDisplayed).ToArray();
        }
        goods = ordered.Take(Mathf.Max(1, wanted)).ToArray();
        recommendations = previous == null ? ordered : ordered.Where(x => !previous.WasDisplayed(x)).ToArray();
        return true;
    }

    // 보스 직전까지 1·2·3티어 가중치 6:3:1 → 1:3:6. 품목 수가 많은 티어도 같은 기준으로 추첨
    // static IEnumerable<ItemData> ShelfOrder(IEnumerable<ItemData> shuffled,float progress,System.Random rng)
    internal static IEnumerable<ItemData> ShelfOrder(IEnumerable<ItemData> shuffled,float progress,System.Random rng)
    {
        int low=Mathf.RoundToInt(Mathf.Lerp(60,10,progress));
        var tiers=shuffled.GroupBy(x=>x.Data.tier).Select(group=>(
            weight:group.Key switch { ItemTier.Tier1=>low,ItemTier.Tier2=>30,_=>70-low },
            stock:new Queue<ItemData>(group))).ToArray();
        int total=tiers.Sum(t=>t.weight);
        while(total>0)
        {
            int n=rng.Next(total);
            foreach(var tier in tiers)
            {
                if(tier.stock.Count==0)continue;
                n-=tier.weight;
                if(n>=0)continue;
                yield return tier.stock.Dequeue();
                if(tier.stock.Count==0)total-=tier.weight;
                break;
            }
        }
    }

    // 후반 진열 목록에서 한 자리만 보정. 이미 나온 연계 상품은 그대로 둔다.
    internal static ItemData PreferLink(ItemData[] ordered, ItemData[] goods, BagInventory bag,
        int gold, Func<ItemData,int> price, Func<ItemRecord,bool> unavailable)
    {
        if (goods.Length == 0 || bag.IsExpanding || bag.Items.Count == 0 || bag.UsedCount >= bag.OpenCount)
            return null;

        var owned = bag.Items.Select(i => i.Record.FamilyId).ToHashSet();
        var choices = ordered.Where(x => !owned.Contains(x.Data.FamilyId) && !unavailable(x.Data))
            .OrderByDescending(x => price(x) <= gold);
        foreach (var item in choices)
        {
            using var trial = new BagInventory.Arrangement(bag, new[] { item }, 1);
            if (!TryLink(trial)) continue;
            if (Array.IndexOf(goods, item) < 0)
            {
                int index = Array.FindLastIndex(goods, x => x.Data.category == item.Data.category);
                goods[index < 0 ? goods.Length - 1 : index] = item;
            }
            return item;
        }
        return null;
    }

    enum Link { None, Sequence, Gate, Neighbours, Touch, Line, Ruby, Core, Pipe }

    static Link Match(BagItem source, BagItem target)
    {
        var a = source.Record;
        var b = target.Record;
        switch (a.Effect)
        {
            case EffectKey.PulseCore when ItemLinks.Equipment(target) || b.Effect == EffectKey.BladeWheel:
                return Link.Core;
            case EffectKey.Gate when b.Effect is EffectKey.SteelCrossbow or EffectKey.WindBow:
                return Link.Gate;
            case EffectKey.TwinRuby or EffectKey.BladeWheel or EffectKey.GamblerDie when ItemLinks.Direct(target):
                return Link.Neighbours;
            case EffectKey.EchoPearl when ItemLinks.LeavesEcho(target):
            case EffectKey.WedgeAmber when ItemLinks.CanStagger(target):
                return Link.Touch;
            case EffectKey.RowBlockBonus when b.Effect == EffectKey.Block:
            case EffectKey.ColumnAttackBonus when ItemLinks.Direct(target):
                return Link.Line;
            case EffectKey.AdjacentAttackBonus when ItemLinks.Direct(target):
                return Link.Ruby;
            case EffectKey.Flail or EffectKey.Crescent when b.Effect == EffectKey.Block:
            case EffectKey.Censer when b.Effect is EffectKey.Burn or EffectKey.Ember:
            case EffectKey.Burn when b.Effect == EffectKey.Ember:
            case EffectKey.RemedyPouch when b.id == 14001 && source.Bottles < a.value:
                return Link.Sequence;
        }
        return a.id == 11015 && (b.FamilyId is 11004 or 11012) ? Link.Sequence : Link.None;
    }

    // 발동할 무기가 없는 룰렛과 직격 보너스를 받을 수 없는 무기는 제외.
    static List<BagItem> Receivers(BagInventory grid, BagItem source)
    {
        var hits = ItemLinks.Trace(grid, source);
        if (source.Record.Effect == EffectKey.AdjacentAttackBonus)
            hits.RemoveAll(x => !ItemLinks.Direct(x));
        else
            hits.RemoveAll(x => x.Record.Effect == EffectKey.BladeWheel && ItemLinks.NearbyWeapons(grid, x).Count == 0);
        return hits;
    }

    static bool Connected(Link kind, BagInventory grid, BagItem source, BagItem target, int before)
    {
        switch (kind)
        {
            case Link.Sequence: return true;
            case Link.Gate: return ItemLinks.Shot(grid, target).gate == source;
            case Link.Neighbours:
                var weapons = ItemLinks.NearbyWeapons(grid, source);
                return weapons.Contains(target) && weapons.Any(w => w.Record.FamilyId != target.Record.FamilyId);
            case Link.Touch: return ItemLinks.Contact(source, target);
            case Link.Line: return InventoryActions.Affects(source, target);
            case Link.Ruby: return ItemLinks.Trace(grid, source).Contains(target);
            case Link.Core:
                var receivers = Receivers(grid, source);
                return receivers.Count >= 2 && receivers.Contains(target);
            case Link.Pipe:
                int count = Receivers(grid, source).Count;
                return count > before && (source.Record.Effect != EffectKey.PulseCore || count >= 2);
            default: return false;
        }
    }

    // 진열과 클릭 구매에 같은 배치 검사 사용. 드래그 좌표와 원래 가방은 보존.
    internal static bool TryLink(BagInventory.Arrangement draft)
    {
        var item = draft.Offers[0];
        bool pipe = ItemLinks.IsPipe(item.Record.Effect);
        var checks = new List<(Link kind, BagItem source, BagItem target, int before)>();
        foreach (var other in draft.Owned)
        {
            if (pipe)
            {
                if (other.Record.Effect is EffectKey.PulseCore or EffectKey.AdjacentAttackBonus)
                    checks.Add((Link.Pipe, other, item, Receivers(draft.Grid, other).Count));
                continue;
            }
            var kind = Match(item, other);
            if (kind != Link.None) checks.Add((kind, item, other, 0));
            kind = Match(other, item);
            if (kind != Link.None) checks.Add((kind, other, item, 0));
        }
        if (checks.Count == 0) return false;
        var pose = item.PreviewCopy();
        int turns = item.Size == Vector2Int.one && !pipe && item.Record.Effect != EffectKey.PulseCore ? 1 : 4;
        for (int turn = 0; turn < turns; turn++)
        {
            foreach (var cell in draft.Grid.OpenCells)
            {
                if (!draft.Pack(item, cell, pose)) continue;
                foreach (var check in checks)
                    if (Connected(check.kind, draft.Grid, check.source, check.target, check.before)) return true;
                draft.Unpack(item);
            }
            if (turn + 1 < turns) pose.ApplyTurn(1, pose.Turned(1));
        }
        return false;
    }
}
