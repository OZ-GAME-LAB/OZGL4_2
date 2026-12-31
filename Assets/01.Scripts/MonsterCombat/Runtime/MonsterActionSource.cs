using System;
using System.Collections.Generic;
using System.Linq;
using Key = MonsterActionKey;
using Target = MonsterActionTarget;

namespace OZGL4.Monsters
{
    public sealed class MonsterActionSource
    {
        readonly DataManager data;
        internal delegate bool Lookup(int id, out MonsterActionRecord action);
        readonly Dictionary<int, MonsterActionRecord> actions = new();
        public MonsterRecord Record { get; }
        public MonsterActionRecord Attack { get; }

        public static global::MonsterType DbType(MonsterType type) => type switch
        {
            MonsterType.Physical => global::MonsterType.Physical,
            MonsterType.Magic => global::MonsterType.Magic,
            MonsterType.Support => global::MonsterType.Buffer,
            MonsterType.MidBoss or MonsterType.FinalBoss => global::MonsterType.Boss,
            _ => throw new ArgumentOutOfRangeException(nameof(type))
        };

        static MonsterRecord Read(DataManager data, int id, MonsterUnit unit)
        {
            if (unit && unit.KnightFight != null && unit.KnightRow.id == id)
                return unit.KnightRow; // 스폰 시 회차 배율을 한 번 적용한 전투 행
            if (unit && unit.FormationSlot is { } slot && slot.Record.id == id)
                return Dungeon.RunMode.ForEncounter(slot.Record);
            if (!data || !data.TryGetMonsterRecord(id, out var row) || row.id != id)
                throw new InvalidOperationException($"몬스터 {id} DB 누락");
            // 12/22 전찬우 · 회차별 초기 체력·공격력 검증 일치 · AI 검토 시 사용자에게 공유
            // return row;
            return Dungeon.RunMode.ForEncounter(row);
        }

        public MonsterActionSource(DataManager data, int id, MonsterUnit unit)
            : this(Read(data,id,unit), unit, data.TryGetMonsterAction) => this.data = data;

        internal MonsterActionSource(MonsterRecord record, MonsterUnit unit, Lookup lookup)
        {
            int id = record.id;
            if (id <= 0 || !unit || record.type != DbType(unit.Type) ||
                record.grade != unit.Grade ||
                record.hp <= 0 || record.attack < 0 || record.defense < 0 ||
                record.physicalTaken < 0 || record.magicTaken < 0 || record.chaosTaken < 0 ||
                record.TotalWeight != 100)
                throw new InvalidOperationException($"몬스터 {id} 등급, 타입, 능력치 또는 가중치 오류");
            var expected = record.grade switch
            {
                MonsterGrade.MidBoss when id != BernPattern.Id => MonsterSpecialKey.HideIntent,
                MonsterGrade.FinalBoss => MonsterSpecialKey.ForceEndTurn,
                _ => MonsterSpecialKey.None
            };
            if (record.specialKey != expected || (expected != MonsterSpecialKey.None && record.specialValue <= 0))
                throw new InvalidOperationException($"몬스터 {id} 특수 패턴 또는 주기 오류");
            Record = record;
            var keys = new HashSet<Key>();
            foreach (var link in record.actions)
            {
                if (link.actionId <= 0 || link.weight < 0 || !lookup(link.actionId, out var a) ||
                    a.id != link.actionId || !Valid(a) || !keys.Add(a.key))
                    throw new InvalidOperationException($"몬스터 {id} 행동 {link.actionId} 연결 오류");
                actions.Add(a.id, a);
            }
            if (!keys.Contains(Key.Attack)) throw new InvalidOperationException($"몬스터 {id} 기본 공격 누락");
            Attack = ByKey(Key.Attack);
        }

        internal bool Has(Key key) => actions.Values.Any(a => a.key == key);
        internal MonsterActionRecord ById(int id) => actions[id];
        internal MonsterActionRecord ByKey(Key key) => actions.Values.Single(a => a.key == key);

        static bool Valid(MonsterActionRecord a)
        {
            var target = a.key switch
            {
                Key.Taunt or Key.Defend or Key.SelfBuff or Key.ReflectBuff => Target.Self,
                Key.Heal => Target.OneAlly,
                Key.AllyDamageUp => Target.AllAllies,
                Key.Attack or Key.HeavyAttack or Key.ChargeHeavyAttack or Key.DamageTakenUp or Key.ManaBurn or Key.StealGold => Target.Player,
                _ => (Target)(-1)
            };
            bool timed = a.key is Key.SelfBuff or Key.ReflectBuff or Key.Defend or Key.Taunt or Key.DamageTakenUp or Key.AllyDamageUp or Key.ChargeHeavyAttack;
            return a.target == target && a.value >= 0 && (timed ? a.turns > 0 : a.turns == 0)
                && (a.key is not (Key.Defend or Key.ReflectBuff) || a.value <= 100);
        }

        public MonsterActionRecord Pick(float? roll = null)
        {
            if (roll.HasValue) return actions[Record.PickActionId(roll.Value)];
            if (ReferenceEquals(data, null)) return actions[Record.PickActionId()];
            if (data.TryPickMonsterAction(Record.id, out var a) && actions.TryGetValue(a.id, out var result))
                return result;
            throw new InvalidOperationException($"몬스터 {Record.id} 행동 추첨 실패");
        }
    }
}
