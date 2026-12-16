using System;

// 실제 전투와 테스트 상대가 같은 사용 요청을 받을 수 있도록 판정은 대상에 맡긴다.
public interface IItemTarget
{
    bool TryApply(ItemRecord data, int amount, out string result);
}

public sealed class InventoryActions
{
    public const int MaxEnhancement = 3;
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
            if (Affects(gem, item)) total += gem.Record.value + gem.Enhancement;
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
            int amount = data.value + item.Enhancement + Bonus(item);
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
