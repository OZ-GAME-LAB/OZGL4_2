using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GameLab.UI
{
    internal static class MarketCatalog
    {
        // 후반 진열 목록에서 한 자리만 보정. 이미 나온 연계 상품은 그대로 둔다.
        internal static ItemData PreferLink(ItemData[] ordered, ItemData[] goods, BagInventory bag,
            int gold, Func<ItemData,int> price, Func<ItemRecord,bool> unavailable)
        {
            if (goods.Length == 0 || bag.IsExpanding || bag.Items.Count == 0 || bag.UsedCount >= bag.OpenCount)
                return null;

            var owned = bag.Items.Select(i => i.Record.id).ToHashSet();
            var choices = ordered.Where(x => !owned.Contains(x.Data.id) && !unavailable(x.Data))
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
            return a.id == 11015 && (b.id is 11004 or 11012) ? Link.Sequence : Link.None;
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
                    return weapons.Contains(target) && weapons.Any(w => w.Record.id != target.Record.id);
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
}
