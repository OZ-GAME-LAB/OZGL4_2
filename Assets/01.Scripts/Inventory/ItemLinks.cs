using System;
using System.Collections.Generic;
using UnityEngine;

// 가방 좌표는 아래가 +Y. 출구와 사선도 아이콘과 함께 시계 방향으로 회전.
public static partial class ItemLinks
{
    static readonly Vector2Int[] Step = { Vector2Int.down, Vector2Int.right, Vector2Int.up, Vector2Int.left };
    public static bool Direct(BagItem item) => item != null && item.Record.category == ItemCategory.Weapon &&
        (item.Record.Effect != EffectKey.Burn || LeavesEcho(item));
    public static bool LeavesEcho(BagItem item) => item.Record.FamilyId is 11002 or 11008;
    // public static bool IsPipe(EffectKey key) => key is EffectKey.StraightPipe or EffectKey.ElbowPipe or EffectKey.ForkPipe;
    // 전류와 홍옥 효과를 이어 주는 관인지 확인한다.
    public static bool IsPipe(EffectKey key) => key is EffectKey.StraightPipe or EffectKey.ElbowPipe or EffectKey.ForkPipe or
        EffectKey.ChargePipe or EffectKey.ValvePipe or EffectKey.CopyPipe;
    // 들어온 길을 직각으로 꺾어 내보내는 관인지 확인한다. 밸브관은 어느 갈래를 열어도 몸통과 직각이다.
    internal static bool Bends(BagItem pipe) => pipe.Record.Effect is EffectKey.ElbowPipe or EffectKey.ValvePipe;
    public static bool CanEnhance(ItemRecord data) => data.category == ItemCategory.Weapon ||
        data.category == ItemCategory.Armor && data.Effect != EffectKey.SealBuff ||
        data.Effect is EffectKey.AdjacentAttackBonus or EffectKey.ColumnAttackBonus or EffectKey.RowBlockBonus;
    public static bool CanUse(ItemRecord data) => data.category is ItemCategory.Weapon or ItemCategory.Armor or ItemCategory.Consumable ||
        data.Effect is EffectKey.PulseCore or EffectKey.BladeWheel or EffectKey.Ember or EffectKey.RemedyPouch;
    public static bool Equipment(BagItem item) => item.Record.category is ItemCategory.Weapon or ItemCategory.Armor;
    public static bool Touches(BagItem single, BagItem target)
    {
        if (target == null || target == single) return false;
        foreach (var d in Step)
            if (target.OccupiesLocal(single.Position + d - target.Position)) return true;
        return false;
    }

    // 12/19 전찬우 · 쐐기 황옥과 곡괭이의 직접 인접 판정 · AI 확인 시 사용자에게 변경 안내
    public static bool CanStagger(BagItem weapon) =>
        Direct(weapon) && weapon.Record.id is not (11014 or 11017);

    public static bool Contact(BagItem source,BagItem other)
    {
        if (source==null || other==null || source==other) return false;
        switch (source.Record.id)
        {
            case 11019: return other.Record.category == ItemCategory.Consumable && other.OccupiesLocal(Local(source,1,0) - other.Position);
            case 11021: return Direct(other) && other.Record.id != 11021 && Beside(source,other);
            case 13015: return Direct(other) && (other.Record.id is 11018 or 11024 or 11034 || other.Record.manaCost >= 2) && Diagonal(source,other);
            case 13016: return Shield(other) && Aligned(source,other,false) || CanStagger(other) && Aligned(source,other,true);
            case 13017: return other.Record.id == 11014 && Touches(source,other);
            case 13019: return Direct(other) && !LeavesEcho(other) && Aligned(source,other,true);
            case 13020: return Direct(other) && Touches(source,other);
            case 13024: return (Direct(other) || other.Record.category == ItemCategory.Consumable) && Touches(source,other);
        }
        var key=source.Record.Effect;
        if(key==EffectKey.WedgeAmber)return CanStagger(other) && Touches(source,other);
        // 12/19 전찬우 · 빛바랜 조각은 연계 제외 · AI 확인 시 사용자에게 변경 안내
        if(source.Record.id==Gauntlet.FadedShard)return false;
        if(source.Record.category==ItemCategory.Gem && other.Record.id==11016 && Touches(source,other))return true;
        if(key is EffectKey.EchoPearl or EffectKey.TwinRuby or EffectKey.GamblerDie or EffectKey.BladeWheel)
            return (key==EffectKey.EchoPearl?LeavesEcho(other):Direct(other)) && Touches(source,other);
        if (key!=EffectKey.PulseCore && !IsPipe(key)) return false;
        for(int side=0;side<4;side++)
        {
            if (key==EffectKey.PulseCore ? side!=(1+source.QuarterTurns)%4 : !Port(source,side))continue;
            if (!other.OccupiesLocal(source.Position+Step[side]-other.Position))continue;
            // 12/19 전찬우 · 코어와 관 끝의 룰렛 연결 · AI 확인 시 사용자에게 변경 안내
            // return Equipment(other) || Port(other,(side+2)%4) ||
            return Equipment(other) || other.Record.Effect==EffectKey.BladeWheel || Port(other,(side+2)%4) ||
                (IsPipe(key) && other.Record.Effect==EffectKey.AdjacentAttackBonus);
        }
        return false;
    }

    public static bool HasSpace(BagInventory bag, BagItem item)
    {
        foreach (var d in Step)
        {
            var cell = item.Position + d;
            if (bag.IsOpen(cell) && bag.ItemAt(cell)==null) return true;
        }
        return false;
    }

    static bool Port(BagItem pipe, int direction)
    {
        int side = (direction - pipe.QuarterTurns + 4) % 4;
        return pipe.Record.Effect switch {
            EffectKey.StraightPipe => side == 1 || side == 3,
            // 증폭관은 직선관과 같은 양쪽 두 방향을 잇는다.
            EffectKey.ChargePipe => side == 1 || side == 3,
            // 복제관도 직선관과 같은 양쪽 두 방향을 잇는다.
            EffectKey.CopyPipe => side == 1 || side == 3,
            // 밸브관은 T자의 몸통과 열린 갈래 하나만 잇는다. 닫힌 갈래는 막혀 있다.
            EffectKey.ValvePipe => side == 3 || side == ValveOutlet(pipe),
            EffectKey.ElbowPipe => side == 0 || side == 3,
            EffectKey.ForkPipe => side != 1,
            _ => false
        };
    }

    // 돌리지 않은 그림을 기준으로 밸브관의 열린 갈래가 있는 면. 처음에는 위쪽이 열려 있다.
    static int ValveOutlet(BagItem valve) => valve.ValveTurn == 0 ? 0 : 2;

    // 전류가 이어진 한 구간. 앞 아이템의 마지막 칸과 다음 아이템에 들어가는 칸을 함께 담는다.
    public readonly struct CurrentLeg
    {
        public readonly BagItem from, to;
        public readonly Vector2Int exit, entry;
        internal CurrentLeg(BagItem from, BagItem to, Vector2Int exit, Vector2Int entry)
        {
            this.from=from;
            this.to=to;
            this.exit=exit;
            this.entry=entry;
        }
    }

    // 남은 전류가 가방 벽에 닿은 자리. last 는 마지막으로 지난 아이템의 칸, end 는 벽 앞 칸이다.
    public readonly struct CurrentEnd
    {
        public readonly BagItem from;
        public readonly Vector2Int last, end, step;
        internal CurrentEnd(BagItem from, Vector2Int last, Vector2Int end, Vector2Int step)
        {
            this.from=from;
            this.last=last;
            this.end=end;
            this.step=step;
        }
    }

    // 맥동 코어의 전류를 화살촉 방향으로 흘려보내고, 벽까지 가고 남은 전류를 돌려준다.
    // - 빈칸과 보석, 소모품은 그대로 지나가고 관을 만나면 관의 모양대로 꺾인다.
    // - 장비와 룰렛을 만나면 spend(아이템, 남은 전류)가 정한 만큼 전류가 줄어든다.
    //   음수이거나 남은 전류보다 크면 발동도 소모도 없이 지나간다.
    // - 갈림관은 들어온 전류를 두 갈래로 반씩 나눈다. 홀수면 남는 1은 사라지고, 1이 들어오면 시계 방향 첫 갈래로만 간다.
    //   갈래마다 전류가 따로 흐르며, 한 갈래에서 남은 전류는 다른 갈래로 넘어가지 않는다.
    // - 증폭관을 지나면 전류가 그 관의 수치만큼 늘어난다. 한 번 쏜 전류에는 처음 지난 증폭관 하나만 적용된다.
    // - 복제관을 지나면 그 전류가 다음에 발동하는 장비를 copy(장비, 복제관)로 알려 준다. 추가 발동은 전류를 쓰지 않는다.
    //   장비 없이 복제관을 연달아 지나면 마지막 하나만 적용되고, 갈림관 뒤에서는 두 갈래를 통틀어 먼저 발동한 장비 하나에만 적용된다.
    public static int Flow(BagInventory bag, BagItem core, int power, Func<BagItem,int,int> spend,
        List<BagItem> route = null, Action<CurrentLeg> leg = null, Action<CurrentEnd> wall = null,
        Action<BagItem,int,int> split = null, Action<BagItem,BagItem> copy = null)
    {
        var passed = new HashSet<BagItem> { core };
        // 이번 전류가 이미 늘어났는지
        bool charged = false;
        // 이미 장비를 추가로 발동시킨 복제관
        var copied = new HashSet<BagItem>();
        // 모든 갈래에서 쓰지 못하고 남은 전류의 합
        long left = 0;
        // power 는 이 갈래에 흐르는 전류, copier 는 다음 장비를 기다리는 복제관
        void Walk(BagItem from, Vector2Int last, int dir, int power, BagItem copier)
        {
            var cell = last + Step[dir];
            for (; power > 0 && bag.IsOpen(cell); cell += Step[dir])
            {
                var next = bag.ItemAt(cell);
                // 여러 칸짜리 장비는 마지막으로 지난 칸에서 다음 구간이 이어진다.
                if (next == from) { last = cell; continue; }
                if (next == null) continue;
                if (IsPipe(next.Record.Effect))
                {
                    int back = (dir + 2) % 4;
                    if (!Port(next,back) || !passed.Add(next))
                    {
                        // 막힌 관 앞에서 멈춘 전류도 남은 전류로 센다.
                        left += power;
                        return;
                    }
                    route?.Add(next);
                    leg?.Invoke(new CurrentLeg(from,next,last,cell));
                    if (!charged && next.Record.Effect == EffectKey.ChargePipe)
                    {
                        charged = true;
                        // 경로만 찾을 때는 전류가 int 최대치로 들어오므로 넘치지 않게 막는다.
                        power = (int)Math.Min(int.MaxValue,(long)power+next.Record.value);
                    }
                    if (next.Record.Effect == EffectKey.CopyPipe) copier = next;
                    // 갈림관의 첫 갈래와 둘째 갈래로 갈 전류. 다른 관은 출구가 하나라 그대로 내보낸다.
                    int share = power, second = 0;
                    if (next.Record.Effect == EffectKey.ForkPipe)
                    {
                        second = power / 2;
                        share = Math.Max(1,second);
                        split?.Invoke(next,share,second);
                    }
                    for (int side=0; side<4; side++)
                    {
                        if (side == back || !Port(next,side)) continue;
                        if (share > 0) Walk(next,cell,side,share,copier);
                        share = second;
                    }
                    return;
                }
                if (!Equipment(next) && next.Record.Effect != EffectKey.BladeWheel || passed.Contains(next)) continue;
                int cost = spend(next,power);
                // 지나치기만 한 장비는 전류가 더 많은 다른 갈래에서 발동할 수 있다.
                if (cost < 0 || cost > power) continue;
                passed.Add(next);
                power -= cost;
                if (copier != null)
                {
                    if (copied.Add(copier)) copy?.Invoke(next,copier);
                    copier = null;
                }
                leg?.Invoke(new CurrentLeg(from,next,last,cell));
                from = next;
                last = cell;
            }
            if (power <= 0) return;
            left += power;
            wall?.Invoke(new CurrentEnd(from,last,cell-Step[dir],Step[dir]));
        }
        Walk(core,core.Position,(1+core.QuarterTurns)%4,power,null);
        return (int)Math.Min(int.MaxValue,left);
    }

    public static List<BagItem> Trace(BagInventory bag, BagItem start, List<BagItem> route = null, Action<BagItem,BagItem> edge = null)
    {
        var result = new List<BagItem>();
        // 코어는 마나 제한 없이 전류가 닿을 수 있는 모든 장비를 찾는다.
        if (start.Record.Effect == EffectKey.PulseCore)
        {
            Flow(bag,start,int.MaxValue,(item,_) => { result.Add(item); return 0; },route,
                link => edge?.Invoke(link.from,link.to));
            return result;
        }
        var visited = new HashSet<BagItem> { start };
        bool ruby = start.Record.Effect == EffectKey.AdjacentAttackBonus;
        void Walk(Vector2Int from, int dir)
        {
            var cell = from + Step[dir];
            if (!bag.IsOpen(cell)) return;
            var next = bag.ItemAt(cell);
            if (next == null || visited.Contains(next)) return;
            // 홍옥은 기존 무기 판정 유지
            // if (Equipment(next))
            if (Equipment(next) || (!ruby && next.Record.Effect==EffectKey.BladeWheel))
            {
                if (!ruby || next.Record.category == ItemCategory.Weapon)
                {
                    visited.Add(next);
                    result.Add(next);
                    edge?.Invoke(bag.ItemAt(from),next);
                }
                return;
            }
            int back = (dir + 2) % 4;
            if (!Port(next,back)) return;
            visited.Add(next);
            route?.Add(next);
            edge?.Invoke(bag.ItemAt(from),next);
            for (int side=0; side<4; side++)
                if (side != back && Port(next,side)) Walk(cell,side);
        }
        if (ruby)
            for (int dir=0; dir<4; dir++) Walk(start.Position,dir);
        else Walk(start.Position,(1+start.QuarterTurns)%4);
        return result;
    }

    public const int PrismId = 15012;

    public enum Passage { None, Burn, Stagger, Weaken }

    // 12/18 전찬우 추가 · 투사체 경로와 첫 변환문 판정 공유 · AI 확인 시 사용자에게 변경 안내
    public readonly struct ProjectilePath
    {
        public readonly Vector2Int origin, step;
        public readonly int open, length, distance;
        public readonly BagItem gate, prism, crystal;
        public readonly int bend;
        public readonly Vector2Int exit;
        public Vector2Int CellAt(int index) => bend == 0 || index <= bend
            ? origin + step * index : origin + step * bend + exit * (index - bend);

        public Passage Effect => distance switch {
            1 => Passage.Burn, 2 => Passage.Stagger, >=3 => Passage.Weaken, _ => Passage.None
        };
        public int ExtraStagger => Effect==Passage.Stagger ? 2 : 0;

        internal ProjectilePath(Vector2Int origin, Vector2Int step, int open, int length, BagItem gate, int distance,
            BagItem prism, int bend, Vector2Int exit, BagItem crystal)
        {
            this.origin=origin;
            this.step=step;
            this.open=open;
            this.length=length;
            this.gate=gate;
            this.distance=distance;
            this.prism=prism;
            this.bend=bend;
            this.exit=exit;
            this.crystal=crystal;
        }
    }

    public static ProjectilePath Shot(BagInventory bag, BagItem item)
    {
        if (item==null || item.Record.Effect is not (EffectKey.WindBow or EffectKey.SteelCrossbow)) return default;
        bool bow = item.Record.Effect == EffectKey.WindBow;
        int direction = ((bow ? 3 : 0) + item.QuarterTurns) % 4;
        var origin = Local(item, bow ? 0 : 1, bow ? 1 : 0);
        var step = Step[direction];
        var exit = step;
        int open = 0, length = 0, distance = 0, bend = 0;
        BagItem gate = null, prism = null, crystal = null;
        for (var cell = origin + step; bag.IsOpen(cell); cell += exit)
        {
            var other = bag.ItemAt(cell);
            if (other == null) open++;
            else if (other.Record.Effect == EffectKey.Gate)
            {
                if (gate == null) { gate = other; distance = length + 1; }
            }
            else if (other.Record.id == PrismId && prism == null)
            {
                var north = Step[other.QuarterTurns];
                var east = Step[(other.QuarterTurns + 1) % 4];
                if (-step != north && -step != east) break;
                exit = -step == north ? east : north;
                prism = other;
                bend = length + 1;
            }
            else
            {
                if (other.Record.id == 13021 && gate != null) crystal = other;
                break;
            }
            length++;
        }
        return new ProjectilePath(origin,step,open,length,gate,distance,prism,bend,exit,crystal);
    }

    public static List<BagItem> NearbyWeapons(BagInventory bag,BagItem center)
    {
        var choices = new List<BagItem>();
        foreach (var d in Step)
        {
            var item = bag.ItemAt(center.Position+d);
            if (Direct(item) && !choices.Contains(item)) choices.Add(item);
        }
        return choices;
    }
}
