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

        public MonsterActionSource(DataManager data, int id, MonsterUnit unit)
        {
            this.data = data;
            if (!data || !unit || !data.TryGetMonsterRecord(id, out var record) ||
                record.id != id || record.type != DbType(unit.Type) ||
                record.grade != (unit.IsElite ? MonsterGrade.Elite : MonsterGrade.Normal) ||
                record.hp <= 0 || record.attack < 0 || record.TotalWeight != 100)
                throw new InvalidOperationException($"몬스터 {id} 등급, 타입, 능력치 또는 가중치 오류");
            Record = record;
            var keys = new HashSet<Key>();
            foreach (var link in record.actions)
            {
                if (link.weight < 0 || !data.TryGetMonsterAction(link.actionId, out var a) ||
                    a.id != link.actionId || !Valid(a) || !keys.Add(a.key))
                    throw new InvalidOperationException($"몬스터 {id} 행동 {link.actionId} 연결 오류");
                actions.Add(a.id, a);
            }
            Attack = actions.Values.Single(a => a.key == Key.Attack);
        }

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
            if (data.TryPickMonsterAction(Record.id, out var a) && actions.TryGetValue(a.id, out var result))
                return result;
            throw new InvalidOperationException($"몬스터 {Record.id} 행동 추첨 실패");
        }
    }
}
