using System;

// 실제 전투와 테스트 상대가 같은 사용 요청을 받을 수 있도록 판정은 대상에 맡긴다.
public interface IItemTarget
{
    bool TryApply(ItemRecord data, int amount, out string result);
}

public sealed class InventoryActions
{
    public const int MaxEnhancement = 3;

    public static bool ChangesEffect(ItemRecord data) => data.category == ItemCategory.Weapon &&
        data.FamilyId is 11001 or 11002 or 11003 or 11004 or 11005 or 11006 or 11007
            or 11008 or 11009 or 11010 or 11011 or 11012 or 11013 or 11014;

    // 연계와 대상 보정 전의 장비 수치
    public static int BaseAmount(ItemRecord data, int rank)
    {
        if (rank <= 0 || !ItemLinks.CanEnhance(data)) return data.value;
        if (ChangesEffect(data)) return data.value + rank - 1;
        return data.value + rank + (data.id is 11015 or 12001 ? 1 : 0);
    }

    public static int BaseAmount(BagItem item) => BaseAmount(item.Record, item.Enhancement);

    public static int AttackPower(BagItem item, int mana) => item.Awakened
        ? (mana > 0 ? Gauntlet.ChargedPower(mana) + item.Enhancement : 0)
        : BaseAmount(item);

    readonly BagInventory bag;
    readonly IItemTarget target;
    public event Action<BagItem, int> Used;
    public event Action<BagItem, string> Rejected;

    public InventoryActions(BagInventory bag, IItemTarget target)
    {
        this.bag = bag;
        this.target = target;
    }

    public static bool Affects(BagItem gem, BagItem other)
    {
        if (gem == null || other == null || gem.Record.category != ItemCategory.Gem) return false;
        var point = gem.Position;
        foreach (var p in other.OccupiedCells())
        {
            switch (gem.Record.effectKey)
            {
                case "AdjacentAttackBonus" when other.Record.category == ItemCategory.Weapon:
                    if (Math.Abs(p.x-point.x) + Math.Abs(p.y-point.y) == 1) return true;
                    break;
                case "RowBlockBonus" when other.Record.effectKey == "Block":
                    if (p.y == point.y) return true;
                    break;
                case "ColumnAttackBonus" when other.Record.category == ItemCategory.Weapon:
                    if (p.x == point.x) return true;
                    break;
            }
        }
        return false;
    }

    public int Bonus(BagItem item)
    {
        int total = 0;
        foreach (var gem in bag.Items)
            if (Affects(gem, item)) total += BaseAmount(gem);
        return total;
    }

    public bool TryUse(BagItem item, out string message)
    {
        if (item == null || bag.Find(item.Uid) != item) message = "가방에서 아이템을 고르세요.";
        else if (bag.IsExpanding) message = "확장할 칸을 먼저 정하세요.";
        else if (item.Record.category == ItemCategory.Gem) message = "보석은 가방에 놓으면 효과가 적용됩니다.";
        else
        {
            var data = item.Record;
            int amount = BaseAmount(item) + Bonus(item);
            if (target.TryApply(data, amount, out message))
            {
                if (data.category == ItemCategory.Consumable) bag.Remove(item);
                Used?.Invoke(item,amount);
                return true;
            }
        }
        Rejected?.Invoke(item,message);
        return false;
    }
}
