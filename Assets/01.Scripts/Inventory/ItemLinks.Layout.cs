using System;
using UnityEngine;

public static partial class ItemLinks
{
    // 가방의 북쪽은 y가 작아지는 쪽이다. 빈 홈과 칼등도 아이템과 같이 회전한다.
    internal static Vector2Int Local(BagItem item, int x, int y)
    {
        var point = new Vector2Int(x, y);
        var data = item.Data.Data;
        var size = new Vector2Int(data.width, data.height);
        for (int i = 0; i < item.QuarterTurns; i++)
        {
            point = BagItem.TurnCell(point, size, 1);
            size = new Vector2Int(size.y, size.x);
        }
        return item.Position + point;
    }

    internal static BagItem Pocket(BagInventory bag, BagItem scissors)
    {
        var cell = Local(scissors, 1, 0);
        var item = bag.ItemAt(cell);
        return item != null && item.CanRemove && item.Record.category == ItemCategory.Consumable ? item : null;
    }

    internal static int Wall(BagInventory bag, BagItem sword)
    {
        int walls = 0;
        for (int x = 0; x < 3; x++) if (!bag.IsOpen(Local(sword,x,-1))) walls++;
        return walls;
    }

    internal static bool Beside(BagItem a, BagItem b)
    {
        if (a == b || a == null || b == null) return false;
        foreach (var cell in a.OccupiedCells())
            foreach (var delta in Step)
                if (b.OccupiesLocal(cell + delta - b.Position)) return true;
        return false;
    }

    internal static bool Aligned(BagItem gem, BagItem gear, bool column)
    {
        foreach (var cell in gear.OccupiedCells())
            if (column ? cell.x == gem.Position.x : cell.y == gem.Position.y) return true;
        return false;
    }

    internal static bool Diagonal(BagItem gem, BagItem gear)
    {
        foreach (var cell in gear.OccupiedCells())
            if (Math.Abs(cell.x - gem.Position.x) == 1 && Math.Abs(cell.y - gem.Position.y) == 1) return true;
        return false;
    }

    internal static bool Across(BagItem gem, BagItem source, BagItem target)
    {
        if (target == source || !Direct(target)) return false;
        foreach (var d in Step)
            if (source.OccupiesLocal(gem.Position + d - source.Position) &&
                target.OccupiesLocal(gem.Position - d - target.Position)) return true;
        return false;
    }

    internal static bool Shield(BagItem gear) => gear.Record.id != 12010 &&
        gear.Record.category == ItemCategory.Armor && gear.Record.Effect == EffectKey.Block;

    internal static bool GemRange(int id, Vector2Int offset) => id switch
    {
        13015 => Math.Abs(offset.x) == 1 && Math.Abs(offset.y) == 1,
        13016 => (offset.x == 0) != (offset.y == 0),
        13019 => offset.x == 0 && offset.y != 0,
        13017 or 13020 or 13024 => Math.Abs(offset.x) + Math.Abs(offset.y) == 1,
        _ => false
    };
}
