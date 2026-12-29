using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 가방 안에 놓인 아이템 하나.
/// 같은 아이템(ItemData)을 여러 개 가질 수 있으므로 고유 번호(Uid)로 구분한다.
/// </summary>
[Serializable]
public sealed class BagItem
{
    // 가방 안에서만 쓰는 고유 번호 (UI 에서 아이템을 찾을 때 사용)
    public int Uid { get; }

    // 원본 아이템 데이터 (ItemDatabase 의 서브에셋)
    public ItemData Data { get; }

    // 아이템 모양의 왼쪽 위 칸이 놓인 가방 좌표 (x 는 오른쪽, y 는 아래쪽으로 증가)
    public Vector2Int Position { get; internal set; }

    // 기존 구현은 항상 원본의 점유 방향을 사용했다.
    // public ItemRecord Record => Data.Data;
    public int QuarterTurns { get; private set; }
    public int Enhancement { get; internal set; }
    // 12/18 전찬우 수정 · 주머니와 봉인 상태 보존 · AI 확인 시 사용자에게 변경 안내
    public int Bottles { get; internal set; }
    public int HealPerBottle { get; internal set; }
    // 12/19 전찬우 · 비상 주머니 수동 사용 · AI 확인 시 사용자에게 변경 안내
    // public bool AutoDrink { get; internal set; } = true;
    public bool Locked => Record.Effect==EffectKey.SealedPact;
    public bool CanRemove => !Locked && Bottles==0;
    ItemRecord rotated;
    // 12/19 전찬우 · 권갑별 처치 수와 회전 후 성장 유지 · AI 확인 시 사용자에게 변경 안내
    // public ItemRecord Record => QuarterTurns == 0 ? Data.Data : rotated;
    public int Kills { get; internal set; }
    // 12/19 전찬우 · 권갑마다 각성 여부 보관 · AI 확인 시 사용자에게 변경 안내
    public bool Awakened { get; internal set; }
    internal int DeliveryLoop { get; set; }
    // 밸브관에서 열린 갈래 (돌리지 않은 그림 기준 0 위쪽, 1 아래쪽). 전투 중에만 바뀐다.
    internal int ValveTurn { get; set; }
    public ItemRecord Record
    {
        get
        {
            var d=QuarterTurns==0 ? Data.Data : rotated;
            if(d.id!=Gauntlet.Id || Kills==0)return d;
            // 12/19 전찬우 · 초반 피해 하향, 2·6회 진화 · AI 확인 시 사용자에게 변경 안내
            // d.value=Data.Data.value+2*Kills;
            // d.displayName=Kills>=6 ? "장송화" : Kills>=2 ? "봉오리" : Data.Data.displayName;
            d.value=Awakened ? Gauntlet.FinalPower : Gauntlet.Power(Kills);
            d.displayName=Awakened ? Gauntlet.FinalName : Gauntlet.Name(Kills);
            return d;
        }
    }

    // 좌상단 기준, 시계 방향이 양수. 원본 에셋은 다른 복사본과 공유한다.
    public static Vector2Int TurnCell(Vector2Int p, Vector2Int size, int direction) =>
        direction > 0 ? new Vector2Int(size.y-1-p.y, p.x) : new Vector2Int(p.y, size.x-1-p.x);

    public ItemRecord Turned(int direction)
    {
        var src = Record;
        var next = src;
        next.width = src.height;
        next.height = src.width;
        if (!string.IsNullOrEmpty(src.shape))
        {
            var rows = new string[next.height];
            var line = new char[next.width];
            var size = new Vector2Int(next.width, next.height);
            for (int y = 0; y < next.height; y++)
            {
                for (int x = 0; x < next.width; x++)
                {
                    var p = TurnCell(new Vector2Int(x,y), size, -direction);
                    line[x] = src.IsOccupied(p.x,p.y) ? '1' : '0';
                }
                rows[y] = new string(line);
            }
            next.shape = string.Join("/", rows);
        }
        return next;
    }

    internal void ApplyTurn(int direction, ItemRecord record)
    {
        rotated = record;
        QuarterTurns = (QuarterTurns + (direction > 0 ? 1 : 3)) % 4;
    }
    internal void CopyRotationFrom(BagItem from)
    {
        rotated = from.rotated;
        QuarterTurns = from.QuarterTurns;
    }

    // 드래그 중에는 이 복사본만 돌린다. 취소하면 원래 아이템에는 변경이 없다.
    internal BagItem PreviewCopy()
    {
        var copy = new BagItem(Uid, Data, Position) { Enhancement = Enhancement };
        copy.Bottles=Bottles;
        copy.Kills=Kills;
        copy.Awakened=Awakened;
        copy.HealPerBottle=HealPerBottle;
        // copy.AutoDrink=AutoDrink;
        copy.CopyRotationFrom(this);
        return copy;
    }
    public Vector2Int Size => new Vector2Int(Record.width, Record.height);

    public BagItem(int uid, ItemData data, Vector2Int position)
    {
        Uid = uid;
        Data = data;
        Position = position;
    }

    /// <summary>모양 기준 좌표(0,0 = 왼쪽 위)에서 실제로 칸을 차지하는지 확인한다.</summary>
    public bool OccupiesLocal(Vector2Int local) => Record.IsOccupied(local.x, local.y);

    /// <summary>이 아이템이 차지하는 가방 좌표를 모두 돌려준다.</summary>
    public IEnumerable<Vector2Int> OccupiedCells() => BagInventory.ShapeCells(Record, Position);
}

/// <summary>
/// 그리드 가방의 데이터 모델. 화면(UI)과 분리되어 있어 전투·상점 등 어디서든 같은 규칙을 쓴다.
///
/// 규칙 요약
/// - 가방은 "열린 칸" 집합으로 이루어진다. 직사각형일 필요가 없다.
/// - 아이템은 ItemRecord 의 shape(1/0 문자열) 모양대로 열린 칸을 차지하며, 다른 아이템과 겹칠 수 없다.
/// - 레벨업하면 확장 칸 수(PendingCells)가 늘어난다.
///   플레이어는 지금 열린 칸(또는 이번에 고른 칸)과 상하좌우로 붙은 칸 중에서 고르고,
///   고른 수가 목표치(SelectionTarget)와 같을 때 ConfirmExpansion 으로 확정한다.
/// </summary>
// public sealed class BagInventory
public sealed partial class BagInventory
{
    // 상하좌우 이웃 방향
    static readonly Vector2Int[] Directions = { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down };

    readonly HashSet<Vector2Int> openCells = new HashSet<Vector2Int>();
    readonly List<Vector2Int> openOrder = new List<Vector2Int>();
    readonly List<BagItem> items = new List<BagItem>();
    readonly List<Vector2Int> selection = new List<Vector2Int>();
    int nextUid = 1;

    /// <summary>가방 내용(칸·아이템·확장 선택)이 바뀔 때마다 호출된다. UI 는 이것만 듣고 다시 그리면 된다.</summary>
    public event Action Changed;

    // 세부 이벤트: 효과음·튜토리얼·보석 효과 재계산 등 특정 변화에만 반응하고 싶을 때 사용한다.
    internal event Action<int> DiscardCommitted;
    internal event Action GauntletAwakened;
    public event Action<BagItem> ItemAdded;
    public event Action<BagItem, Vector2Int> ItemMoved;     // (아이템, 이전 위치)
    public event Action<BagItem> ItemRemoved;
    public event Action<BagItem> ItemRotated;
    public event Action<BagItem> ItemEnhanced;
    public event Action<int> ExpansionGranted;               // 새로 받은 확장 칸 수
    public event Action<IReadOnlyList<Vector2Int>> Expanded; // 이번에 열린 칸들

    /// <summary>
    /// 추가 배치 규칙. 기본 규칙(열린 칸, 겹침 없음)을 통과한 뒤 모두 true 를 돌려줘야 놓을 수 있다.
    /// 예: 특정 아이템은 맨 아래 줄에만 놓기, 잠긴 칸 만들기 등을 팀원이 코드 수정 없이 추가할 수 있다.
    /// </summary>
    public readonly List<IBagPlacementRule> PlacementRules = new List<IBagPlacementRule>();

    /// <summary>한 번의 확장에서 고르는 칸 수 (기획: 레벨마다 3칸)</summary>
    public int ExpansionBatch { get; set; } = 3;

    /// <summary>가방 전체 폭·높이 제한. 0 이하이면 제한 없음.</summary>
    public int MaxWidth { get; set; }
    public int MaxHeight { get; set; }

    /// <summary>아직 고르지 않은 확장 칸 수 (레벨업이 여러 번이면 누적)</summary>
    public int PendingCells { get; private set; }

    /// <summary>이번 확장에서 골라야 하는 칸 수</summary>
    public int SelectionTarget => Mathf.Min(ExpansionBatch, PendingCells);

    public bool IsExpanding => PendingCells > 0;

    public IReadOnlyList<Vector2Int> OpenCells => openOrder;
    public IReadOnlyList<BagItem> Items => items;
    public IReadOnlyList<Vector2Int> ExpansionSelection => selection;
    public int OpenCount => openOrder.Count;

    /// <summary>아이템이 차지하고 있는 칸 수</summary>
    public int UsedCount
    {
        get
        {
            int used = 0;
            foreach (var item in items)
                foreach (var _ in item.OccupiedCells()) used++;
            return used;
        }
    }

    public bool CanConfirmExpansion => IsExpanding && selection.Count == SelectionTarget;

    /// <summary>해당 칸을 이번 확장에서 골라 두었는지</summary>
    public bool IsSelectedForExpansion(Vector2Int cell) => selection.Contains(cell);

    // ─────────────────────────────── 칸 ───────────────────────────────

    /// <summary>시작 가방: width x height 직사각형을 (0,0)부터 연다.</summary>
    public void ResetGrid(int width, int height)
    {
        LastMeal = null;
        openCells.Clear();
        openOrder.Clear();
        items.Clear();
        selection.Clear();
        PendingCells = 0;
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                OpenCell(new Vector2Int(x, y));
        NotifyChanged();
    }

    /// <summary>임의의 칸 목록으로 가방을 연다 (저장 데이터 복원 등).</summary>
    public void ResetGrid(IEnumerable<Vector2Int> cells)
    {
        LastMeal = null;
        openCells.Clear();
        openOrder.Clear();
        items.Clear();
        selection.Clear();
        PendingCells = 0;
        foreach (var c in cells) OpenCell(c);
        NotifyChanged();
    }

    public bool IsOpen(Vector2Int cell) => openCells.Contains(cell);

    void OpenCell(Vector2Int cell)
    {
        if (openCells.Add(cell)) openOrder.Add(cell);
    }

    // ─────────────────────────────── 아이템 배치 ───────────────────────────────

    /// <summary>ItemRecord 모양을 position(왼쪽 위)에 놓았을 때 차지하는 가방 좌표들.</summary>
    public static IEnumerable<Vector2Int> ShapeCells(ItemRecord record, Vector2Int position)
    {
        for (int y = 0; y < record.height; y++)
            for (int x = 0; x < record.width; x++)
                if (record.IsOccupied(x, y))
                    yield return position + new Vector2Int(x, y);
    }

    /// <summary>해당 칸에 놓인 아이템 (없으면 null)</summary>
    public BagItem ItemAt(Vector2Int cell)
    {
        foreach (var item in items)
        {
            var local = cell - item.Position;
            if (item.OccupiesLocal(local)) return item;
        }
        return null;
    }

    public BagItem Find(int uid) => items.Find(i => i.Uid == uid);

    /// <summary>
    /// 아이템을 position 에 놓을 수 있는지 검사한다.
    /// 모양의 모든 칸이 열린 칸이어야 하고, ignore 를 제외한 다른 아이템과 겹치면 안 된다.
    /// </summary>
    public bool CanPlace(ItemRecord record, Vector2Int position, BagItem ignore = null)
    {
        // 12/18 전찬우 수정 · 계약서 이동 제한·주머니 중복 방지 · AI 확인 시 사용자에게 변경 안내
        if (ignore?.Locked==true && ignore.Position!=position) return false;
        if (record.Effect==EffectKey.RemedyPouch && items.Exists(i=>i!=ignore && i.Record.Effect==EffectKey.RemedyPouch)) return false;
        bool any = false;
        foreach (var cell in ShapeCells(record, position))
        {
            any = true;
            if (!openCells.Contains(cell)) return false;
            var other = ItemAt(cell);
            if (other != null && other != ignore) return false;
        }
        if (!any) return false;
        foreach (var rule in PlacementRules)
            if (rule != null && !rule.CanPlace(this, record, position, ignore)) return false;
        return true;
    }

    /// <summary>빈자리를 위→아래, 왼쪽→오른쪽 순서로 찾아 아이템을 넣는다. 자리가 없으면 false.</summary>
    public bool TryAdd(ItemData data, out BagItem added)
    {
        added = null;
        if (!data) return false;
        GetBounds(openOrder, out var lo, out var hi);
        for (int y = lo.y; y <= hi.y; y++)
            for (int x = lo.x; x <= hi.x; x++)
            {
                var pos = new Vector2Int(x, y);
                if (TryAddAt(data, pos, out added)) return true;
            }
        return false;
    }

    /// <summary>지정한 위치(왼쪽 위 기준)에 아이템을 넣는다.</summary>
    public bool TryAddAt(ItemData data, Vector2Int position, out BagItem added)
    {
        added = null;
        if (!data || !CanPlace(data.Data, position)) return false;
        added = new BagItem(nextUid++, data, position);
        items.Add(added);
        ItemAdded?.Invoke(added);
        NotifyChanged();
        return true;
    }

    /// <summary>점유 칸이 모두 비었을 때만 해당 인스턴스의 방향을 바꾼다.</summary>
    public bool TryRotate(BagItem item, int direction, Vector2Int pivot)
    {
        if (direction == 0 || item == null || !items.Contains(item) || !item.OccupiesLocal(pivot)) return false;
        if (item.Locked) return false;
        var next = item.Turned(direction);
        // 먼저 커서 밑의 칸을 유지하고, 벽에 걸리면 원래 경계 상자의 좌상단도 시도한다.
        var old = item.Position;
        var position = old + pivot - BagItem.TurnCell(pivot, item.Size, direction);
        if (!CanPlace(next, position, item))
        {
            if (position == old || !CanPlace(next, old, item)) return false;
            position = old;
        }
        item.ApplyTurn(direction,next);
        item.Position = position;
        ItemRotated?.Invoke(item);
        if (position != old) ItemMoved?.Invoke(item,old);
        NotifyChanged();
        return true;
    }

    public bool TryEnhance(BagItem item, int limit)
    {
        if (item == null || !items.Contains(item) || item.Enhancement >= limit ||
            item.Record.category == ItemCategory.Consumable) return false;
        if (!ItemLinks.CanEnhance(item.Record)) return false;
        item.Enhancement++;
        ItemEnhanced?.Invoke(item);
        NotifyChanged();
        return true;
    }

    /// <summary>가방 안 아이템을 다른 위치로 옮긴다. 놓을 수 없으면 제자리에 둔다.</summary>
    public bool TryMove(BagItem item, Vector2Int position)
    {
        if (item == null || !items.Contains(item)) return false;
        if (!CanPlace(item.Record, position, item)) return false;
        var previous = item.Position;
        item.Position = position;
        ItemMoved?.Invoke(item, previous);
        NotifyChanged();
        return true;
    }

    /// <summary>아이템을 가방에서 뺀다 (판매·버리기·소모품 사용 등).</summary>
    internal ItemCategory? LastMeal { get; private set; }

    internal bool Feed(BagItem item) => Remove(item, true);
    public bool Remove(BagItem item) => Remove(item, false);
    bool Remove(BagItem item, bool feeding)
    {
        if (item!=null && !item.CanRemove) return false;
        if (item == null || !items.Remove(item)) return false;
        if (feeding)
            foreach (var kept in items)
                if (kept.Record.id == 11025) { LastMeal = item.Record.category; break; }
        ItemRemoved?.Invoke(item);
        NotifyChanged();
        return true;
    }

    // ─────────────────────────────── 가방 확장 ───────────────────────────────

    /// <summary>레벨업 보상으로 확장할 칸 수를 더한다. 실제로 열리는 것은 플레이어가 고르고 확정한 뒤다.</summary>
    public void GrantExpansion(int cells)
    {
        if (MaxWidth > 0 && MaxHeight > 0)
            cells = (int)Math.Min(cells, (long)MaxWidth * MaxHeight - OpenCount - PendingCells);
        if (cells <= 0) return;
        PendingCells += cells;
        ExpansionGranted?.Invoke(cells);
        NotifyChanged();
    }

    /// <summary>
    /// 지금 고를 수 있는 확장 후보 칸.
    /// 열린 칸 또는 이미 고른 칸과 상하좌우로 붙어 있고, 크기 제한을 넘지 않는 빈 칸이다.
    /// 이미 고른 칸은 포함하지 않는다.
    /// </summary>
    public List<Vector2Int> ExpansionCandidates()
    {
        var result = new List<Vector2Int>();
        if (!IsExpanding) return result;
        var seen = new HashSet<Vector2Int>();

        void Visit(Vector2Int from)
        {
            foreach (var d in Directions)
            {
                var c = from + d;
                if (openCells.Contains(c) || selection.Contains(c) || !seen.Add(c)) continue;
                if (FitsSizeLimit(c)) result.Add(c);
            }
        }

        foreach (var c in openOrder) Visit(c);
        foreach (var c in selection) Visit(c);
        return result;
    }

    /// <summary>
    /// 확장 후보 칸을 누르면 선택/해제한다.
    /// 해제로 인해 가방과 끊어진 선택 칸은 같이 해제한다.
    /// </summary>
    public bool ToggleExpansionCell(Vector2Int cell)
    {
        if (!IsExpanding) return false;

        if (selection.Remove(cell))
        {
            PruneDisconnectedSelection();
            NotifyChanged();
            return true;
        }

        if (selection.Count >= SelectionTarget) return false;
        if (!ExpansionCandidates().Contains(cell)) return false;
        selection.Add(cell);
        NotifyChanged();
        return true;
    }

    /// <summary>고른 칸을 모두 취소한다 (확장 자체는 남아 있음).</summary>
    public void ClearExpansionSelection()
    {
        if (selection.Count == 0) return;
        selection.Clear();
        NotifyChanged();
    }

    /// <summary>고른 칸을 실제로 연다. 고른 수가 목표치와 같아야 성공한다.</summary>
    public bool ConfirmExpansion()
    {
        if (!CanConfirmExpansion) return false;
        var opened = selection.ToArray();
        foreach (var c in opened) OpenCell(c);
        PendingCells -= opened.Length;
        selection.Clear();
        Expanded?.Invoke(opened);
        NotifyChanged();
        return true;
    }

    // 선택 칸 중 열린 칸과 연결이 끊긴 칸을 제거한다 (가운데 칸을 해제했을 때)
    void PruneDisconnectedSelection()
    {
        var connected = new HashSet<Vector2Int>();
        var queue = new Queue<Vector2Int>();
        foreach (var c in selection)
            foreach (var d in Directions)
                if (openCells.Contains(c + d)) { if (connected.Add(c)) queue.Enqueue(c); break; }

        while (queue.Count > 0)
        {
            var c = queue.Dequeue();
            foreach (var d in Directions)
            {
                var n = c + d;
                if (selection.Contains(n) && connected.Add(n)) queue.Enqueue(n);
            }
        }
        selection.RemoveAll(c => !connected.Contains(c));
    }

    // 후보 칸을 더했을 때 전체 가방 크기가 MaxWidth/MaxHeight 를 넘지 않는지 검사
    bool FitsSizeLimit(Vector2Int candidate)
    {
        if (MaxWidth <= 0 && MaxHeight <= 0) return true;
        GetBounds(openOrder, out var lo, out var hi);
        foreach (var c in selection) { lo = Vector2Int.Min(lo, c); hi = Vector2Int.Max(hi, c); }
        lo = Vector2Int.Min(lo, candidate);
        hi = Vector2Int.Max(hi, candidate);
        var size = hi - lo + Vector2Int.one;
        return (MaxWidth <= 0 || size.x <= MaxWidth) && (MaxHeight <= 0 || size.y <= MaxHeight);
    }

    /// <summary>칸 목록의 최소·최대 좌표를 구한다.</summary>
    public static void GetBounds(IReadOnlyList<Vector2Int> cells, out Vector2Int lo, out Vector2Int hi)
    {
        lo = hi = Vector2Int.zero;
        if (cells.Count == 0) return;
        lo = hi = cells[0];
        foreach (var c in cells) { lo = Vector2Int.Min(lo, c); hi = Vector2Int.Max(hi, c); }
    }

    // 12/19 전찬우 · 처치 성장 직후 가방 갱신 · AI 확인 시 사용자에게 변경 안내
    // 12/19 전찬우 · 긴 변 양쪽 네 칸 일괄 검증 후 소모 · AI 확인 시 사용자에게 변경 안내
    internal BagItem[] Awaken(BagItem glove)
    {
        if(glove.Record.id!=Gauntlet.Id || glove.Awakened || glove.Kills!=Gauntlet.MaxKills ||
            !items.Contains(glove))return null;
        bool vertical=glove.Record.height==2;
        var along=vertical ? Vector2Int.up : Vector2Int.right;
        var across=vertical ? Vector2Int.right : Vector2Int.up;
        var shards=new BagItem[4];
        for(int i=0;i<4;i++)
        {
            var cell=glove.Position+along*(i%2)+across*(i<2?-1:1);
            var gem=ItemAt(cell);
            if(gem==null || !gem.CanRemove)return null;
            int socket=Gauntlet.Socket(gem.Record.id);
            if(socket<0 || shards[socket]!=null)return null;
            shards[socket]=gem;
        }
        glove.Awakened=true;
        GauntletAwakened?.Invoke();
        foreach(var gem in shards)items.Remove(gem);
        foreach(var gem in shards)ItemRemoved?.Invoke(gem);
        NotifyChanged();
        return shards;
    }

    internal void RecordKill(BagItem item)
    {
        // if (item.Record.id!=11017 || item.Kills>=6 || !items.Contains(item))return;
        if (item.Record.id!=Gauntlet.Id || item.Kills>=Gauntlet.MaxKills || !items.Contains(item))return;
        item.Kills++;
        NotifyChanged();
    }

    void NotifyChanged() => Changed?.Invoke();
}

/// <summary>
/// 가방 배치 규칙 확장점. 구현해서 BagInventory.PlacementRules 에 추가하면 CanPlace 판정에 함께 쓰인다.
/// </summary>
public interface IBagPlacementRule
{
    /// <param name="bag">검사 중인 가방</param>
    /// <param name="record">놓으려는 아이템 정보</param>
    /// <param name="position">놓으려는 위치(모양의 왼쪽 위)</param>
    /// <param name="moving">옮기는 중인 아이템 (새로 넣는 경우 null)</param>
    bool CanPlace(BagInventory bag, ItemRecord record, Vector2Int position, BagItem moving);
}
