using System;
using System.Linq;
using System.Collections.Generic;

namespace OZGL4.Monsters.Knights
{
    // Adapt only the raw DB records. Cover are knight-specific logic, never fake Defend/Buff hits.
    public static class KnightRows
    {
        public static MonsterRecord Create(MonsterDatabase source, KnightSpec spec)
        {
            if (!source || spec==null || source.Find(spec.Id) || !source.Find(spec.StatSource))
                throw new ArgumentException("원형 누락 또는 중복 ID");
            var row=source.Find(spec.StatSource).Data;
            if(row.type.ToString()!=spec.Kind.ToString() ||
               row.grade!=(spec.Elite ? MonsterGrade.Elite : MonsterGrade.Normal) ||
               row.specialKey!=MonsterSpecialKey.None || row.TotalWeight!=100)
                throw new ArgumentException("기사 원형 DB 형식 불일치 "+spec.Code);
            row.id=spec.Id; row.displayName=spec.Name;
            row.hp=spec.Hp; row.attack=spec.Attack;
            row.physicalTaken=row.magicTaken=row.chaosTaken=100;
            row.description=spec.Arm switch {
                Weapon.Spear => "동료를 한 번 지킨 다음 창으로 찌릅니다.",
                Weapon.Sword => "한손검으로 두 번 연속 벱니다.",
                Weapon.Greatsword => "베고 검을 듭니다. 구슬을 깨면 다음 내려베기가 약해집니다.",
                _ => "지팡이로 혼불을 쏘거나 동료를 회복합니다."
            };
            var actions=row.actions.ToList();
            if(spec.Arm==Weapon.Staff) actions.Add(new MonsterActionWeight(31005,0));
            if(spec.Cycle.Contains(Move.Raise))
            {
                // 첫 베기도 피해가 있는 공격이다. 기존 강공격 항목은 내려베기에만 쓴다.
                actions.Add(new MonsterActionWeight(33003,0));
                if(spec.Elite) actions.Add(new MonsterActionWeight(32004,0));
            }
            var keys=new HashSet<MonsterActionKey>();
            foreach(var weight in actions)
            {
                var asset=source.FindAction(weight.actionId);
                if (!asset || weight.weight<0 || !keys.Add(asset.Data.key))
                    throw new ArgumentException("중복 또는 누락된 행동 "+weight.actionId);
            }
            foreach(var move in spec.Cycle)
            {
                var key=ActionKey(move);
                if (key.HasValue && !keys.Contains(key.Value))
                    throw new ArgumentException(spec.Code+" 행동 누락 "+key);
            }
            if(!keys.Contains(MonsterActionKey.Attack) || !keys.Contains(MonsterActionKey.Defend))
                throw new ArgumentException("필수 행동 누락");
            row.actions=actions.ToArray();
            return row;
        }

        public static MonsterActionKey? ActionKey(Move move)
        {
            switch(move)
            {
                case Move.Hit: case Move.Double: case Move.Raise:
                case Move.Triple: case Move.Bash: return MonsterActionKey.Attack;
                case Move.Cover: return null;
                case Move.Heal10: return MonsterActionKey.Heal;
                case Move.Cleave: return MonsterActionKey.HeavyAttack;
                default: throw new ArgumentOutOfRangeException(nameof(move));
            }
        }

        public static void ValidateSpawn(KnightRoom room, IReadOnlyList<MonsterRecord> rows, int capacity)
        {
            if(room==null || rows==null || rows.Count!=room.Members.Count || capacity<rows.Count)
                throw new ArgumentException("스폰 자리 수 부족 또는 슬롯 누락");
            for(int i=0;i<rows.Count;i++)
            {
                var row=rows[i]; var spec=room.Members[i];
                if(row.id!=spec.Id || row.hp!=spec.Hp || row.attack!=spec.Attack ||
                    row.grade!=(spec.Elite?MonsterGrade.Elite:MonsterGrade.Normal) ||
                    row.type.ToString()!=spec.Kind.ToString() || row.TotalWeight!=100 ||
                    row.magicTaken!=100 || row.physicalTaken!=100 || row.chaosTaken!=100)
                    throw new ArgumentException(room.Code+" 잘못된 스폰 슬롯 "+i);
            }
        }
    }
}
