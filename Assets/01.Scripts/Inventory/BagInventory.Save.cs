using System;
using System.Linq;
using System.Collections.Generic;
using OZGL4.Save;
using UnityEngine;

// 가방 내용을 판 저장에 담고 되돌린다
public sealed partial class BagInventory
{
    internal BagSave CaptureRun() => new BagSave
    {
        cells = openOrder.ToArray(),
        pendingCells = PendingCells,
        lastMeal = LastMeal.HasValue ? 1 + (int)LastMeal.Value : 0,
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

    bool ValidCells(Vector2Int[] cells, int pending)
    {
        if (cells == null || cells.Length == 0 || pending < 0 || pending > 0 && ExpansionBatch <= 0) return false;
        if (MaxWidth > 0 && MaxHeight > 0 && (long)cells.Length + pending > (long)MaxWidth * MaxHeight) return false;
        GetBounds(cells, out var lo, out var hi);
        if (MaxWidth > 0 && (long)hi.x - lo.x >= MaxWidth ||
            MaxHeight > 0 && (long)hi.y - lo.y >= MaxHeight) return false;

        // 확장으로 연 칸은 최소 한 변이 기존 가방에 닿는다. 왼쪽·위쪽 확장의 음수 좌표도 허용한다.
        var left = new HashSet<Vector2Int>(cells);
        if (left.Count != cells.Length) return false;
        var queue = new Queue<Vector2Int>();
        queue.Enqueue(cells[0]);
        left.Remove(cells[0]);
        while (queue.Count > 0)
        {
            var cell = queue.Dequeue();
            foreach (var direction in Directions)
            {
                var next = cell + direction;
                if (left.Remove(next)) queue.Enqueue(next);
            }
        }
        return left.Count == 0;
    }

    static bool ValidItem(BagItemSave entry, ItemRecord item, Func<int, ItemData> find)
    {
        if (entry.turns is < 0 or > 3 || entry.enhancement is < 0 or > InventoryActions.MaxEnhancement ||
            entry.enhancement > 0 && !ItemLinks.CanEnhance(item)) return false;
        if (entry.kills is < 0 or > Gauntlet.MaxKills || entry.kills > 0 && item.id != Gauntlet.Id ||
            entry.awakened && entry.kills != Gauntlet.MaxKills) return false;
        if (entry.deliveryLoop < 0 || entry.deliveryLoop > 0 && item.category != ItemCategory.Consumable) return false;
        if (entry.bottles == 0) return entry.healPerBottle == 0;
        if (item.Effect != EffectKey.RemedyPouch || entry.bottles < 0 || entry.bottles > item.value) return false;
        var potion = find(14001);
        return potion && entry.healPerBottle == potion.Data.value;
    }

    /// <summary>
    /// 저장된 칸과 아이템으로 가방을 다시 채운다.
    /// 없는 아이템이 있거나 놓을 수 없는 자리면 false. 실제 가방에 쓰기 전에 빈 가방으로 먼저 확인한다.
    /// </summary>
    internal bool RestoreRun(BagSave save, Func<int, ItemData> find)
    {
        if (save?.items == null || !ValidCells(save.cells, save.pendingCells)) return false;
        if (save.lastMeal != 0 && !Enum.IsDefined(typeof(ItemCategory), save.lastMeal - 1)) return false;
        ResetGrid(save.cells);
        if (save.lastMeal != 0) LastMeal = (ItemCategory)(save.lastMeal - 1);
        foreach (var entry in save.items)
        {
            if (entry == null) return false;
            ItemData data = find(entry.id);
            // 구버전 저장에 남은 굴절 프리즘 번호를 복원할 때만 변환한다.
            if (!data && entry.id == 15011) data = find(ItemLinks.PrismId);
            if (!data || !ValidItem(entry, data.Data, find)) return false;
            var item = new BagItem(nextUid++, data, entry.position);
            for (int i = 0; i < entry.turns; i++) item.ApplyTurn(1, item.Turned(1));
            item.Enhancement = entry.enhancement;
            item.Bottles = entry.bottles;
            item.HealPerBottle = entry.healPerBottle;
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