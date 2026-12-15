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
            _ => throw new ArgumentOutOfRangeException(nameof(type))
        };

        static MonsterRecord Read(DataManager data, int id)
        {
            if (!data || !data.TryGetMonsterRecord(id, out var row) || row.id != id)
                throw new InvalidOperationException($"몬스터 {id} DB 누락");
            return row;
        }

        public MonsterActionSource(DataManager data, int id, MonsterUnit unit)
            : this(Read(data,id), unit, data.TryGetMonsterAction) => this.data = data;

        internal MonsterActionSource(MonsterRecord record, MonsterUnit unit, Lookup lookup)
        {
            int id = record.id;
            if (id <= 0 || !unit || record.type != DbType(unit.Type) ||
                record.grade != (unit.IsElite ? MonsterGrade.Elite : MonsterGrade.Normal) ||
                record.hp <= 0 || record.attack < 0 || record.TotalWeight != 100)
                throw new InvalidOperationException($"몬스터 {id} 등급, 타입, 능력치 또는 가중치 오류");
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
        internal MonsterActionRecord ByKey(Key key) => actions.Values.Single(a => a.key == key);

        static bool Valid(MonsterActionRecord a)
        {
            var target = a.key switch
            {
                Key.Taunt or Key.Defend => Target.Self,
                Key.Heal => Target.OneAlly,
                Key.AllyDamageUp => Target.AllAllies,
                Key.Attack or Key.ChargeHeavyAttack or Key.DamageTakenUp or Key.ManaBurn or Key.StealGold => Target.Player,
                _ => (Target)(-1)
            };
            bool timed = a.key is Key.Defend or Key.Taunt or Key.DamageTakenUp or Key.AllyDamageUp or Key.ChargeHeavyAttack;
            return a.target == target && a.value >= 0 && (timed ? a.turns > 0 : a.turns == 0)
                && (a.key != Key.Defend || a.value <= 100);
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
