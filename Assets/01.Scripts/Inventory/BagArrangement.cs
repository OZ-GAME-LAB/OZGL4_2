using System;
using System.Collections.Generic;
using UnityEngine;

public sealed partial class BagInventory
{
    // 교환은 지금 차지한 칸을 그대로 맞바꿀 때만 허용한다.
    internal BagItem SwapTarget(BagItem item, Vector2Int at, ItemRecord shape)
    {
        if (item == null || item.Locked || IsExpanding || at == item.Position || !items.Contains(item)) return null;
        var original = item.Record;
        if (shape.width != original.width || shape.height != original.height) return null;
        BagItem other = null;
        for (int y = 0; y < shape.height; y++)
        for (int x = 0; x < shape.width; x++)
        {
            if (shape.IsOccupied(x, y) != original.IsOccupied(x, y)) return null;
            if (!shape.IsOccupied(x, y)) continue;
            var occupant = ItemAt(at + new Vector2Int(x, y));
            if (occupant == null || occupant == item || occupant.Locked || occupant.Position != at) return null;
            other ??= occupant;
            if (other != occupant) return null;
        }
        if (other == null || other.Size != item.Size) return null;
        foreach (var cell in other.OccupiedCells())
            if (!item.OccupiesLocal(cell - at)) return null;
        foreach (var rule in PlacementRules)
            if (rule != null && (!rule.CanPlace(this, shape, at, item) ||
                !rule.CanPlace(this, other.Record, item.Position, other))) return null;
        return other;
    }

    internal bool TrySwap(BagItem item, BagItem pose, BagItem other)
    {
        if (item == null || pose == null || other == null || item.Uid != pose.Uid || item.Data != pose.Data ||
            SwapTarget(item, pose.Position, pose.Record) != other) return false;
        var from = item.Position;
        var to = other.Position;
        bool turned = item.QuarterTurns != pose.QuarterTurns;
        item.Position = to;
        item.CopyRotationFrom(pose);
        other.Position = from;
        if (turned) ItemRotated?.Invoke(item);
        ItemMoved?.Invoke(item, from);
        ItemMoved?.Invoke(other, to);
        NotifyChanged();
        return true;
    }

    // 위치와 방향을 함께 검증한 뒤 한 번만 알린다. 현재 위치에서 회전할 공간은 필요 없다.
    public bool TryMoveAs(BagItem item, BagItem preview)
    {
        if (item == null || preview == null || !items.Contains(item) || item.Data != preview.Data ||
            item.Uid != preview.Uid || IsExpanding || !CanPlace(preview.Record, preview.Position, item)) return false;
        // 12/18 전찬우 수정 · 거래·전리품 정리 중 봉인 보호 · AI 확인 시 사용자에게 변경 안내
        if (item.Locked) return false;
        var from = item.Position;
        bool turn = item.QuarterTurns != preview.QuarterTurns;
        if (!turn && from == preview.Position) return true;
        item.Position = preview.Position;
        item.CopyRotationFrom(preview);
        if (turn) ItemRotated?.Invoke(item);
        if (from != item.Position) ItemMoved?.Invoke(item, from);
        NotifyChanged();
        return true;
    }

    /// <summary>
    /// 가방 정리와 전리품 선택을 위한 임시 배치. 확정 전까지 원본과 획득 이벤트를 건드리지 않는다.
    /// 같은 아이템이 여러 번 떨어질 수 있으므로 원본 목록의 인덱스로 선택 결과를 돌려준다.
    /// </summary>
    public sealed class Arrangement : IDisposable
    {
        readonly BagInventory source;
        readonly List<BagItem> originals = new();
        readonly List<BagItem> offers = new();
        readonly List<BagItem> discarded = new();
        bool closed;

        public BagInventory Grid { get; } = new();
        public IReadOnlyList<BagItem> Offers => offers;
        public IReadOnlyList<BagItem> Owned => originals;
        public int Limit { get; }
        public int Taken
        {
            get { int n = 0; foreach (var offer in offers) if (Contains(offer)) n++; return n; }
        }
        public bool HasUnpacked => originals.Exists(it => !Contains(it));
        public int DiscardCount => discarded.Count;
        public bool CanFinish => !closed && !HasUnpacked && (offers.Count == 0 || Taken > 0 || DiscardCount > 0);
        public bool Contains(BagItem item) => Grid.items.Contains(item);

        public Arrangement(BagInventory bag, IReadOnlyList<ItemData> rewards, int limit)
        {
            if (bag == null || bag.IsExpanding) throw new InvalidOperationException("Bag is not ready");
            if (rewards == null || (rewards.Count > 0 && limit <= 0)) throw new ArgumentException(nameof(rewards));
            source = bag;
            Grid.ResetGrid(source.OpenCells);
            Grid.PlacementRules.AddRange(source.PlacementRules);
            Grid.nextUid = source.nextUid;
            Grid.MaxWidth = source.MaxWidth;
            Grid.MaxHeight = source.MaxHeight;
            foreach (var item in source.Items)
            {
                var copy = item.PreviewCopy();
                originals.Add(copy);
                Grid.items.Add(copy);
            }
            foreach (var data in rewards)
            {
                if (!data) throw new ArgumentException(nameof(rewards));
                offers.Add(new BagItem(Grid.nextUid++, data, Vector2Int.zero));
            }
            Limit = Mathf.Clamp(limit, 0, offers.Count);
            source.Changed += Dispose;
        }

        static void CopyPose(BagItem from, BagItem to)
        {
            to.Position = from.Position;
            to.CopyRotationFrom(from);
        }

        bool OnTray(BagItem item) => !closed && item != null && !Contains(item)
            && (offers.Contains(item) || originals.Contains(item));

        public bool Rotate(BagItem item, int direction)
        {
            if (!OnTray(item) || direction == 0) return false;
            item.ApplyTurn(direction, item.Turned(direction));
            return true;
        }

        public bool CanPack(BagItem item, Vector2Int at, ItemRecord record) => OnTray(item)
            && (!offers.Contains(item) || Taken < Limit) && Grid.CanPlace(record, at);

        public bool Pack(BagItem item, Vector2Int at, BagItem preview = null)
        {
            if (item == null) return false;
            var pose = preview ?? item;
            if (item.Uid != pose.Uid || item.Data != pose.Data || !CanPack(item, at, pose.Record)) return false;
            item.CopyRotationFrom(pose);
            item.Position = at;
            Grid.items.Add(item);
            Grid.NotifyChanged();
            return true;
        }

        public bool Pack(BagItem item)
        {
            if (!OnTray(item)) return false;
            if (offers.Contains(item) && Taken >= Limit) return false;
            GetBounds(Grid.openOrder, out var min, out var max);
            // 클릭해서 담을 때만 빈칸과 맞는 방향을 찾는다. 직접 놓을 때는 지정한 방향을 지킨다.
            int attempts = item.Size != Vector2Int.one ? 4 : 1;
            for (int turn = 0; turn < attempts; turn++)
            {
                for (int y = min.y; y <= max.y; y++)
                    for (int x = min.x; x <= max.x; x++)
                        if (Pack(item, new Vector2Int(x,y))) return true;
                if (attempts > 1) Rotate(item, 1);
            }
            return false;
        }

        public bool Unpack(BagItem item)
        {
            if (item==null || !item.CanRemove) return false;
            if (closed || !Contains(item)) return false;
            // 전리품을 내려놓으면 바닥에서 처음 보였던 방향을 복원한다. 소지품의 방향은 유지한다.
            if (offers.Contains(item))
                while (item.QuarterTurns != 0) item.ApplyTurn(1, item.Turned(1));
            return Grid.Remove(item);
        }

        // Only the draft changes until Commit. Unclaimed offers still go back to the floor.
        // 12/20 전찬우 · 정리 중 휴지통 복원 · AI 확인 시 사용자에게 변경 안내
        readonly HashSet<BagItem> inBin = new();
        public bool Reclaim(BagItem item)
        {
            if (closed || !inBin.Remove(item)) return false;
            discarded.Remove(source.Find(item.Uid));
            originals.Add(item);
            return true;
        }

        public bool Discard(BagItem item)
        {
            if (item==null || !item.CanRemove) return false;
            // 12/20 전찬우 · 임시 보관품도 버리기 허용 · AI 확인 시 사용자에게 변경 안내
            // if (closed || !Contains(item) || !originals.Remove(item)) return false;
            if (closed || (offers.Count > 0 && !Contains(item)) || !originals.Remove(item)) return false;
            discarded.Add(source.Find(item.Uid));
            inBin.Add(item);
            // return Grid.Remove(item);
            return !Contains(item) || Grid.Remove(item);
        }

        public bool Commit(out int[] picked) => Commit(out picked, false);

        // Only after the loot warning is accepted. Failed validation leaves the draft recoverable.
        public bool CommitLoot(out int[] picked, bool goldOnly = false) => Commit(out picked, true, goldOnly);

        bool Commit(out int[] picked, bool leaveOnFloor, bool goldOnly = false)
        {
            picked = Array.Empty<int>();
            if (closed || (leaveOnFloor ? offers.Count == 0 && !goldOnly : !CanFinish)) return false;
            int onFloor = leaveOnFloor ? originals.FindAll(it => !Contains(it)).Count : 0;
            if (Taken > Limit || Grid.items.Count != originals.Count - onFloor + Taken) return false;
            // 배치 규칙 자체가 바뀌었거나 제삼자가 임시 가방을 수정한 경우도 확인한다.
            Grid.PlacementRules.Clear();
            Grid.PlacementRules.AddRange(source.PlacementRules);
            foreach (var item in Grid.items)
            {
                if (!originals.Contains(item) && !offers.Contains(item)) return false;
                foreach (var p in item.OccupiedCells()) if (!source.IsOpen(p)) return false;
                if (!Grid.CanPlace(item.Record, item.Position, item)) return false;
            }
            int explicitDiscards = discarded.Count;
            if (onFloor > 0)
                foreach (var item in originals)
                    if (!Contains(item)) discarded.Add(source.Find(item.Uid));
            Dispose();
            var moved = new List<(BagItem item, Vector2Int from)>();
            var turned = new List<BagItem>();
            var added = new List<BagItem>();
            var indices = new List<int>();
            foreach (var item in discarded) source.items.Remove(item);
            foreach (var copy in originals)
            {
                if (!Contains(copy)) continue;
                var item = source.Find(copy.Uid);
                if (item.Position != copy.Position) moved.Add((item, item.Position));
                if (item.QuarterTurns != copy.QuarterTurns) turned.Add(item);
                CopyPose(copy, item);
            }
            for (int i = 0; i < offers.Count; i++)
            {
                var offer = offers[i];
                if (!Contains(offer)) continue;
                var item = new BagItem(source.nextUid++, offer.Data, offer.Position);
                CopyPose(offer, item);
                // 12/19 전찬우 · 거래 후 성장 유지 · AI 확인 시 사용자에게 변경 안내
                // 기존 강화 단계까지 거래 시점에 한 번만 복사
                item.Enhancement=offer.Enhancement;
                item.Kills=offer.Kills;
                item.Awakened=offer.Awakened;
                source.items.Add(item);
                added.Add(item);
                indices.Add(i);
            }
            picked = indices.ToArray();
            // 모든 변경을 적용한 뒤 구독자가 최종 배치를 보도록 한다.
            foreach (var item in discarded) source.ItemRemoved?.Invoke(item);
            foreach (var item in turned) source.ItemRotated?.Invoke(item);
            foreach (var move in moved) source.ItemMoved?.Invoke(move.item, move.from);
            foreach (var item in added) source.ItemAdded?.Invoke(item);
            if (explicitDiscards > 0) source.DiscardCommitted?.Invoke(explicitDiscards);
            source.NotifyChanged();
            return true;
        }

        public void Dispose()
        {
            if (closed) return;
            closed = true;
            source.Changed -= Dispose;
        }
    }
}
