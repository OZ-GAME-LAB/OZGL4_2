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
    public static bool IsPipe(EffectKey key) => key is EffectKey.StraightPipe or EffectKey.ElbowPipe or EffectKey.ForkPipe;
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
            EffectKey.ElbowPipe => side == 0 || side == 3,
            EffectKey.ForkPipe => side != 1,
            _ => false
        };
    }

    public static List<BagItem> Trace(BagInventory bag, BagItem start, List<BagItem> route = null, Action<BagItem,BagItem> edge = null)
    {
        var result = new List<BagItem>();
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
