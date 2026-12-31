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
    // public static bool IsPipe(EffectKey key) => key is EffectKey.StraightPipe or EffectKey.ElbowPipe or EffectKey.ForkPipe or
    //     EffectKey.ChargePipe or EffectKey.ValvePipe or EffectKey.CopyPipe or EffectKey.ResetPipe;
    public static bool IsPipe(EffectKey key) => key.IsCurrent(out var part) && part == CurrentPart.Pipe;
    // 들어온 길을 직각으로 꺾어 내보내는 관인지 확인한다. 밸브관은 어느 갈래를 열어도 몸통과 직각이다.
    internal static bool Bends(BagItem pipe) => pipe.Record.Effect is EffectKey.ElbowPipe or EffectKey.ValvePipe;
    public static bool CanEnhance(ItemRecord data) => data.category == ItemCategory.Weapon ||
        data.category == ItemCategory.Armor && data.Effect != EffectKey.SealBuff ||
        data.Effect is EffectKey.AdjacentAttackBonus or EffectKey.ColumnAttackBonus or EffectKey.RowBlockBonus;
    public static bool CanUse(ItemRecord data) => data.category is ItemCategory.Weapon or ItemCategory.Armor or ItemCategory.Consumable ||
        data.Effect is EffectKey.PulseCore or EffectKey.BladeWheel or EffectKey.Ember or EffectKey.RemedyPouch;
    // 덩굴처럼 아이템을 봉인하는 효과가 묶을 수 있는 아이템인지 확인한다. 무기와 전류 부품(맥동 코어, 관)은 묶지 않는다.
    // 기계기사는 코어로만 무기를 쓰므로, 코어가 묶이면 봉인을 풀 방법이 없어진다.
    public static bool CanBind(ItemRecord data) => data.category != ItemCategory.Weapon && CanUse(data) &&
        !data.Effect.IsCurrent(out _);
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
        // 공명관은 입구와 출구를 포함해 상하좌우에 놓인 보석과 이어진다.
        if (Resonates(source,other)) return true;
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

    // 공명관의 효과를 키우는 보석인지 확인한다. 상하좌우만 세고 대각선은 세지 않으며, 보석 연계가 없는 빛바랜 조각은 제외한다.
    static bool Resonates(BagItem pipe, BagItem gem) => pipe.Record.Effect == EffectKey.ResonancePipe &&
        gem.Record.category == ItemCategory.Gem && gem.Record.id != Gauntlet.FadedShard && Touches(pipe,gem);

    // 공명관 상하좌우에 놓인 보석의 수
    public static int Resonators(BagInventory bag, BagItem pipe)
    {
        int count = 0;
        foreach (var gem in bag.Items) if (Resonates(pipe,gem)) count++;
        return count;
    }

    // 공명관이 다음 무기의 피해나 방패의 방어도에 더해 주는 수치. 보석 하나당 관의 수치만큼 늘어난다.
    public static int Resonance(BagInventory bag, BagItem pipe) => Resonators(bag,pipe) * pipe.Record.value;

    // 과열관에서 전류 길을 따라 cells 칸 떨어진 자리에 남아 있는 열. 바로 다음 칸이 1이고, 한 칸 멀어질 때마다 1씩 줄어든다.
    public static int Heat(BagItem pipe, int cells) => Math.Max(0,pipe.Record.value - (cells - 1));

    // 공명관과 과열관의 수치를 받는 장비인지 확인한다. 직격 무기는 피해가, 방패는 방어도가 늘어난다.
    public static bool TakesBonus(BagItem item) => Direct(item) || Shield(item);

    // 전류가 싣고 가는 추가 수치와 그 수치를 만든 관
    public readonly struct Bonus
    {
        // 관이 없으면 null
        public readonly BagItem[] pipes;
        public readonly int amount;
        internal Bonus(BagItem[] pipes, int amount)
        {
            this.pipes=pipes;
            this.amount=amount;
        }
        // 관 하나의 수치를 더한 값
        internal Bonus Add(BagItem pipe, int extra) => new(Append(pipes,pipe),amount + extra);
        // 관은 그대로 두고 수치만 바꾼 값. 수치가 없으면 관도 담지 않는다.
        internal Bonus Part(int share) => share > 0 ? new(pipes,share) : default;
        public bool From(BagItem pipe) => pipes != null && Array.IndexOf(pipes,pipe) >= 0;
    }

    // 지난 과열관과 그 관을 지난 자리. at 은 코어에서 그 관까지 지나온 칸 수이다.
    readonly struct Heater
    {
        internal readonly BagItem pipe;
        internal readonly int at;
        internal Heater(BagItem pipe, int at)
        {
            this.pipe=pipe;
            this.at=at;
        }
    }

    // 갈래마다 따로 이어지도록 원래 배열은 그대로 두고 하나를 더한 새 배열을 만든다. 이미 있으면 원래 배열을 돌려준다.
    static BagItem[] Append(BagItem[] list, BagItem item)
    {
        if (list == null) return new[] { item };
        if (Array.IndexOf(list,item) >= 0) return list;
        var next = new BagItem[list.Length + 1];
        list.CopyTo(next,0);
        next[^1] = item;
        return next;
    }

    // 지난 과열관을 기록한다. 같은 관을 다시 지나면 처음 온도로 돌아간다.
    static Heater[] Ignite(Heater[] list, BagItem pipe, int at)
    {
        var next = new List<Heater>();
        if (list != null) foreach (var heater in list) if (heater.pipe != pipe) next.Add(heater);
        next.Add(new Heater(pipe,at));
        return next.ToArray();
    }

    // walked 칸을 지나온 전류에 남아 있는 열을 모두 더한다.
    static Bonus Warmth(Heater[] list, int walked)
    {
        var sum = default(Bonus);
        if (list != null)
            foreach (var heater in list)
                if (Heat(heater.pipe,walked - heater.at) is > 0 and var heat) sum = sum.Add(heater.pipe,heat);
        return sum;
    }

    // 관 하나를 따로 지나는 길의 번호. 교차관은 세로가 0, 가로가 1이고 다른 관과 장비는 모두 0이다.
    static int Lane(BagItem item, int dir) => item.Record.Effect == EffectKey.CrossPipe ? dir % 2 : 0;

    // dir 방향으로 들어온 길이 관의 side 면으로 나갈 수 있는지 확인한다. 교차관은 들어온 방향 그대로만 나간다.
    static bool Leaves(BagItem pipe, int dir, int side) => side != (dir + 2) % 4 && Port(pipe,side) &&
        (pipe.Record.Effect != EffectKey.CrossPipe || side == dir);

    static bool Port(BagItem pipe, int direction)
    {
        int side = (direction - pipe.QuarterTurns + 4) % 4;
        return pipe.Record.Effect switch {
            EffectKey.StraightPipe => side == 1 || side == 3,
            // 증폭관은 직선관과 같은 양쪽 두 방향을 잇는다.
            EffectKey.ChargePipe => side == 1 || side == 3,
            // 복제관도 직선관과 같은 양쪽 두 방향을 잇는다.
            EffectKey.CopyPipe => side == 1 || side == 3,
            // 초기화관도 직선관과 같은 양쪽 두 방향을 잇는다.
            EffectKey.ResetPipe => side == 1 || side == 3,
            // 공명관도 직선관과 같은 양쪽 두 방향을 잇는다.
            EffectKey.ResonancePipe => side == 1 || side == 3,
            // 과열관도 직선관과 같은 양쪽 두 방향을 잇는다.
            EffectKey.OverheatPipe => side == 1 || side == 3,
            // 교차관은 네 방향이 모두 열려 있다. 어느 면으로 나갈지는 Leaves 가 정한다.
            EffectKey.CrossPipe => true,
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
        // 바로 앞 구간의 순번. 코어에서 나온 첫 구간이면 -1
        public readonly int previous;
        internal CurrentLeg(BagItem from, BagItem to, Vector2Int exit, Vector2Int entry, int previous)
        {
            this.previous=previous;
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
        // 벽에 닿기 직전 구간의 순번. 지난 구간이 없으면 -1
        public readonly int leg;
        internal CurrentEnd(BagItem from, Vector2Int last, Vector2Int end, Vector2Int step, int leg)
        {
            this.leg=leg;
            this.from=from;
            this.last=last;
            this.end=end;
            this.step=step;
        }
    }

    // 전류의 양이 바뀐 자리와 바뀐 뒤의 양
    public readonly struct CurrentLevel
    {
        // 바뀐 자리로 들어온 구간의 순번. 코어에서 나온 처음 양이면 -1
        public readonly int leg;
        public readonly int power;
        public readonly Vector2Int cell;
        // 갈림관에서 나뉜 전류가 나가는 방향. 갈림관이 아니면 0
        public readonly Vector2Int toward;
        // 장비가 마나를 써서 줄어든 값인지
        public readonly bool gear;
        internal CurrentLevel(int leg, int power, Vector2Int cell, Vector2Int toward = default, bool gear = false)
        {
            this.leg=leg;
            this.power=power;
            this.cell=cell;
            this.toward=toward;
            this.gear=gear;
        }
    }

    // 맥동 코어의 전류를 화살촉 방향으로 흘려보내고, 벽까지 가고 남은 전류를 돌려준다.
    // - 빈칸과 보석, 소모품은 그대로 지나가고 관을 만나면 관의 모양대로 꺾인다.
    // - 장비와 룰렛을 만나면 spend(아이템, 남은 전류)가 정한 만큼 전류가 줄어든다.
    //   음수이거나 남은 전류보다 크면 발동도 소모도 없이 지나간다.
    // - 갈림관은 들어온 전류를 두 갈래로 반씩 나눈다. 홀수면 남는 1은 사라지고, 1이 들어오면 시계 방향 첫 갈래로만 간다.
    //   갈래마다 전류가 따로 흐르며, 한 갈래에서 남은 전류는 다른 갈래로 넘어가지 않는다.
    // - 증폭관을 지나면 전류가 그 관의 수치만큼 늘어난다. 한 바퀴에는 처음 지난 증폭관 하나만 적용된다.
    // - 복제관을 지나면 그 전류가 다음에 발동하는 장비를 copy(장비, 복제관)로 알려 준다. 추가 발동은 전류를 쓰지 않는다.
    //   장비 없이 복제관을 연달아 지나면 마지막 하나만 적용되고, 갈림관 뒤에서는 두 갈래를 통틀어 먼저 발동한 장비 하나에만 적용된다.
    //   복제관 하나는 한 번 쏠 때 한 번만 적용된다.
    // - 공명관을 지나면 그 전류가 다음에 발동하는 직격 무기나 룰렛, 방패 하나를 tune(장비, 추가 수치)로 알려 준다. copy 보다 먼저 부른다.
    //   무기는 피해가, 방패는 방어도가 늘어난다. 직격하지 않는 무기와 방패가 아닌 방어구는 건너뛴다. 받을 장비 없이 여러 개를 지나면 수치를 모두 더한다.
    //   갈림관에서 전류가 나뉘면 추가 수치도 반씩 나눈다. 홀수면 남는 1은 사라지고, 1이면 시계 방향 첫 갈래로만 간다.
    //   전류가 1이라 한 갈래로만 흐르면 추가 수치도 나누지 않는다. 공명관 하나는 한 바퀴에 한 번만 적용된다.
    // - 과열관을 지나면 그 뒤로 발동하는 직격 무기와 룰렛, 방패를 heat(장비, 추가 수치)로 알려 준다. copy 보다 먼저 부른다.
    //   수치는 관에서 장비에 들어간 칸까지 전류가 지나온 칸 수로 정한다. 빈칸과 다른 관, 여러 칸짜리 장비 안에서 지난 칸도 모두 센다.
    //   열이 남아 있는 동안 여러 장비에 적용되고, 과열관이 여러 개면 남은 열을 더한다. 갈림관에서 나뉘지 않는다.
    // - 같은 관과 장비는 한 번 쏠 때 한 번만 지나간다. 이미 지난 관을 다시 만나면 그 앞에서 멈춘다.
    //   교차관은 가로와 세로를 서로 다른 길로 보므로 방향마다 한 번씩 지나갈 수 있다.
    // - 초기화관을 지나면 그 뒤로 흐르는 전류가 관의 수치로 바뀌고 새 바퀴가 시작된다.
    //   새 바퀴에서는 이미 지난 관을 다시 지나고, 이미 발동한 무기도 전류를 내고 다시 발동하며, 증폭관과 공명관, 과열관도 다시 적용된다.
    //   아직 쓰지 않은 공명관의 추가 수치와 남은 열은 초기화관을 지나도 이어진다.
    //   방어구와 룰렛은 다시 발동하지 않는다. 초기화관은 하나당 한 번만 작동하므로 바퀴 수는 놓인 초기화관 수를 넘지 않는다.
    // - boost 는 전류를 실제로 늘리거나 초기화한 관을 지난 순서대로 알려 준다.
    // - probe 가 true 이면 전류의 양은 그대로 두고 닿을 수 있는 곳만 찾는다.
    // - leg 는 지나간 순서대로 부르며, 부른 순서가 구간의 순번이다. route 에는 지난 관을 겹치지 않게 담는다.
    // - level 은 코어에서 나온 처음 양과, 관이나 장비를 지나며 전류의 양이 실제로 바뀐 자리를 알려 준다.
    public static int Flow(BagInventory bag, BagItem core, int power, Func<BagItem,int,int> spend,
        List<BagItem> route = null, Action<CurrentLeg> leg = null, Action<CurrentEnd> wall = null,
        Action<BagItem,int,int> split = null, Action<BagItem,BagItem> copy = null, Action<BagItem> boost = null, bool probe = false,
        Action<CurrentLevel> level = null, Action<BagItem,Bonus> tune = null, Action<BagItem,Bonus> heat = null)
    {
        // var passed = new HashSet<BagItem> { core };
        // 초기화관을 지나지 않은 전류의 바퀴. 뒤 바퀴에서 지난 관과 장비도 함께 담는다.
        var whole = new Lap();
        // 이미 작동한 초기화관
        var restarted = new HashSet<BagItem>();
        // 지금까지 지나간 구간의 수
        int legs = 0;
        // 이미 장비를 추가로 발동시킨 복제관
        var copied = new HashSet<BagItem>();
        // 모든 갈래에서 쓰지 못하고 남은 전류의 합
        long left = 0;
        // power 는 이 갈래에 흐르는 전류, copier 는 다음 장비를 기다리는 복제관, tuner 는 다음 무기나 방패를 기다리는 공명관의 추가 수치, heaters 는 지나온 과열관, walked 는 코어에서 지나온 칸 수, previous 는 이 갈래가 마지막으로 지난 구간의 순번, lap 은 이 갈래가 속한 바퀴
        void Walk(BagItem from, Vector2Int last, int dir, int power, BagItem copier, Bonus tuner, Heater[] heaters, int walked, int previous, Lap lap)
        {
            void Advance(BagItem to, Vector2Int entry)
            {
                lap.passed.Add((to,Lane(to,dir)));
                whole.passed.Add((to,Lane(to,dir)));
                leg?.Invoke(new CurrentLeg(from,to,last,entry,previous));
                previous = legs++;
            }
            var cell = last + Step[dir];
            for (; power > 0 && bag.IsOpen(cell); cell += Step[dir])
            {
                walked++;
                var next = bag.ItemAt(cell);
                // 여러 칸짜리 장비는 마지막으로 지난 칸에서 다음 구간이 이어진다.
                if (next == from) { last = cell; continue; }
                if (next == null) continue;
                if (IsPipe(next.Record.Effect))
                {
                    int back = (dir + 2) % 4;
                    // if (!Port(next,back) || !passed.Add(next))
                    if (!Port(next,back) || lap.passed.Contains((next,Lane(next,dir))))
                    {
                        // 막힌 관 앞에서 멈춘 전류도 남은 전류로 센다.
                        left += power;
                        return;
                    }
                    if (route != null && !route.Contains(next)) route.Add(next);
                    Advance(next,cell);
                    int before = power;
                    if (next.Record.Effect == EffectKey.ResetPipe && restarted.Add(next))
                    {
                        lap = new Lap();
                        lap.passed.Add((next,Lane(next,dir)));
                        if (!probe) power = Math.Max(1,next.Record.value);
                        boost?.Invoke(next);
                    }
                    if (!lap.charged && next.Record.Effect == EffectKey.ChargePipe)
                    {
                        lap.charged = whole.charged = true;
                        // 경로만 찾을 때는 전류가 int 최대치로 들어오므로 넘치지 않게 막는다.
                        power = (int)Math.Min(int.MaxValue,(long)power+next.Record.value);
                        boost?.Invoke(next);
                    }
                    if (power != before) level?.Invoke(new CurrentLevel(previous,power,cell));
                    if (next.Record.Effect == EffectKey.CopyPipe && !copied.Contains(next)) copier = next;
                    // 보석이 닿은 공명관만 다음 무기나 방패를 기다린다. 이미 기다리는 추가 수치가 있으면 더한다.
                    if (next.Record.Effect == EffectKey.ResonancePipe && Resonance(bag,next) is > 0 and var ring) tuner = tuner.Add(next,ring);
                    if (next.Record.Effect == EffectKey.OverheatPipe) heaters = Ignite(heaters,next,walked);
                    // 갈림관의 첫 갈래와 둘째 갈래로 갈 전류. 다른 관은 출구가 하나라 그대로 내보낸다.
                    int share = power, second = 0;
                    // 갈래마다 가져갈 공명관의 추가 수치
                    Bonus carried = tuner, other = default;
                    if (next.Record.Effect == EffectKey.ForkPipe)
                    {
                        second = probe ? power : power / 2;
                        share = Math.Max(1,second);
                        split?.Invoke(next,share,second);
                        // 두 갈래로 모두 흐를 때만 공명관의 추가 수치를 전류와 같은 방법으로 나눈다.
                        if (second > 0 && tuner.amount > 0)
                        {
                            other = tuner.Part(tuner.amount / 2);
                            carried = tuner.Part(Math.Max(1,tuner.amount / 2));
                        }
                    }
                    for (int side=0; side<4; side++)
                    {
                        if (!Leaves(next,dir,side)) continue;
                        if (share > 0 && share != power) level?.Invoke(new CurrentLevel(previous,share,cell,Step[side]));
                        if (share > 0) Walk(next,cell,side,share,copier,carried,heaters,walked,previous,lap);
                        share = second;
                        carried = other;
                    }
                    return;
                }
                // if (!Equipment(next) && next.Record.Effect != EffectKey.BladeWheel || passed.Contains(next)) continue;
                if (!Equipment(next) && next.Record.Effect != EffectKey.BladeWheel || lap.passed.Contains((next,0))) continue;
                // 새 바퀴에서 다시 발동하는 것은 무기뿐이다.
                if (whole.passed.Contains((next,0)) && next.Record.category != ItemCategory.Weapon) continue;
                int cost = spend(next,power);
                // 지나치기만 한 장비는 전류가 더 많은 다른 갈래에서 발동할 수 있다.
                if (cost < 0 || cost > power) continue;
                power -= cost;
                Advance(next,cell);
                if (cost > 0) level?.Invoke(new CurrentLevel(previous,power,cell,gear:true));
                bool boosted = TakesBonus(next) || next.Record.Effect == EffectKey.BladeWheel;
                if (tuner.amount > 0 && boosted)
                {
                    tune?.Invoke(next,tuner);
                    tuner = default;
                }
                if (heat != null && boosted && Warmth(heaters,walked) is { amount: > 0 } warm) heat(next,warm);
                if (copier != null)
                {
                    if (copied.Add(copier)) copy?.Invoke(next,copier);
                    copier = null;
                }
                from = next;
                last = cell;
            }
            if (power <= 0) return;
            left += power;
            wall?.Invoke(new CurrentEnd(from,last,cell-Step[dir],Step[dir],previous));
        }
        level?.Invoke(new CurrentLevel(-1,power,core.Position));
        Walk(core,core.Position,(1+core.QuarterTurns)%4,power,null,default,null,0,-1,whole);
        return (int)Math.Min(int.MaxValue,left);
    }

    // 전류가 흐르는 한 바퀴. 이 바퀴에서 지난 관과 장비, 증폭관이 이미 적용됐는지를 담는다.
    // 교차관은 가로와 세로를 따로 담는다.
    sealed class Lap
    {
        internal readonly HashSet<(BagItem item,int lane)> passed = new();
        internal bool charged;
    }
    public static List<BagItem> Trace(BagInventory bag, BagItem start, List<BagItem> route = null, Action<BagItem,BagItem> edge = null)
    {
        var result = new List<BagItem>();
        // 코어는 마나 제한 없이 전류가 닿을 수 있는 모든 장비를 찾는다.
        if (start.Record.Effect == EffectKey.PulseCore)
        {
            // Flow(bag,start,int.MaxValue,(item,_) => { result.Add(item); return 0; },route,
            //     link => edge?.Invoke(link.from,link.to));
            Flow(bag,start,int.MaxValue,(item,_) => { if (!result.Contains(item)) result.Add(item); return 0; },route,
                link => edge?.Invoke(link.from,link.to),probe:true);
            return result;
        }
        // var visited = new HashSet<BagItem> { start };
        // 이미 지난 관과 찾은 무기. 교차관은 가로와 세로를 따로 담는다.
        var visited = new HashSet<(BagItem item,int lane)> { (start,0) };
        bool ruby = start.Record.Effect == EffectKey.AdjacentAttackBonus;
        void Walk(Vector2Int from, int dir)
        {
            var cell = from + Step[dir];
            if (!bag.IsOpen(cell)) return;
            var next = bag.ItemAt(cell);
            // if (next == null || visited.Contains(next)) return;
            if (next == null || visited.Contains((next,Lane(next,dir)))) return;
            // 홍옥은 기존 무기 판정 유지
            // if (Equipment(next))
            if (Equipment(next) || (!ruby && next.Record.Effect==EffectKey.BladeWheel))
            {
                if (!ruby || next.Record.category == ItemCategory.Weapon)
                {
                    // visited.Add(next);
                    visited.Add((next,0));
                    result.Add(next);
                    edge?.Invoke(bag.ItemAt(from),next);
                }
                return;
            }
            int back = (dir + 2) % 4;
            if (!Port(next,back)) return;
            // visited.Add(next);
            // route?.Add(next);
            visited.Add((next,Lane(next,dir)));
            if (route != null && !route.Contains(next)) route.Add(next);
            edge?.Invoke(bag.ItemAt(from),next);
            for (int side=0; side<4; side++)
                // if (side != back && Port(next,side)) Walk(cell,side);
                if (Leaves(next,dir,side)) Walk(cell,side);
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

    public static ProjectilePath Shot(BagInventory bag, BagItem item, BagItem blocked = null)
        => TraceShot(bag, item, blocked, null, null);

    // 드래그 중에는 원래 자리를 비우고 교환 상대만 그 자리에서 계산한다.
    internal static ProjectilePath PreviewShot(BagInventory bag, BagItem pose, BagItem original, BagItem partner)
        => TraceShot(bag, pose, null, original, partner);

    // 드래그한 물건의 원래 자리와 교환 상대를 실제 경로와 안내선에 똑같이 반영한다.
    internal static BagItem ShotOccupant(BagInventory bag, Vector2Int cell, BagItem original, BagItem partner)
    {
        var other = bag.ItemAt(cell);
        if (original == null) return other;
        return other == original ? partner : other == partner ? null : other;
    }

    static ProjectilePath TraceShot(BagInventory bag, BagItem item, BagItem blocked, BagItem original, BagItem partner)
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
            if (original != null && item.OccupiesLocal(cell - item.Position)) break;
            var other = ShotOccupant(bag, cell, original, partner);
            if (other == null) open++;
            else if (other == blocked) break;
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
