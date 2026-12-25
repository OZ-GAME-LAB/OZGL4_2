using System;
using System.Linq;
using OZGL4.Save;
using UnityEngine;

// 가방 내용을 판 저장에 담고 되돌린다
public sealed partial class BagInventory
{
    internal BagSave CaptureRun() => new BagSave
    {
        cells = openOrder.ToArray(),
        pendingCells = PendingCells,
        items = items.Select(item => new BagItemSave
        {
            id = item.Data.Data.id,
            position = item.Position,
            turns = item.QuarterTurns,
            enhancement = item.Enhancement,
            bottles = item.Bottles,
            healPerBottle = item.HealPerBottle,
            deliveryLoop = item.DeliveryLoop,
            kills = item.Kills,
            awakened = item.Awakened
        }).ToArray()
    };

    /// <summary>
    /// 저장된 칸과 아이템으로 가방을 다시 채운다.
    /// 없는 아이템이 있거나 놓을 수 없는 자리면 false. 실제 가방에 쓰기 전에 빈 가방으로 먼저 확인한다.
    /// </summary>
    internal bool RestoreRun(BagSave save, Func<int, ItemData> find)
    {
        if (save?.cells == null || save.items == null || save.cells.Length == 0 || save.pendingCells < 0) return false;
        ResetGrid(save.cells);
        foreach (var entry in save.items)
        {
            ItemData data = find(entry.id);
            if (!data || entry.turns < 0 || entry.turns > 3 || entry.enhancement < 0 || entry.kills < 0) return false;
            var item = new BagItem(nextUid++, data, entry.position);
            for (int i = 0; i < entry.turns; i++) item.ApplyTurn(1, item.Turned(1));
            item.Enhancement = entry.enhancement;
            item.Bottles = entry.bottles;
            item.HealPerBottle = entry.healPerBottle;
            if (entry.deliveryLoop < 0 || entry.deliveryLoop > 0 && item.Record.category != ItemCategory.Consumable) return false;
            item.DeliveryLoop = entry.deliveryLoop;
            item.Kills = entry.kills;
            item.Awakened = entry.awakened;
            if (!CanPlace(item.Record, item.Position)) return false;
            items.Add(item);
            ItemAdded?.Invoke(item);
        }
        PendingCells = save.pendingCells;
        NotifyChanged();
        return true;
    }
}