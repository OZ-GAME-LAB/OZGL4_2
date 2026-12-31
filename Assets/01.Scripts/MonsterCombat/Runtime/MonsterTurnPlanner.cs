using System;
using Key = MonsterActionKey;

namespace OZGL4.Monsters
{
    public sealed class MonsterTurnPlanner
    {
        public MonsterUnit Unit { get; }
        public MonsterActionSource Source { get; }
        public MonsterActionRecord Intent { get; private set; }
        public bool Interrupted { get; private set; }
        public bool Released => chargedRound != 0 && chargedRound == plannedRound;
        public int HealTarget { get; internal set; } = -1;
        public int Stolen { get; internal set; }
        public int Guard { get; internal set; }
        internal int GuardUntil, TauntUntil;
        int plannedRound, chargedRound;
        int selfPower, powerEnd, reflect, reflectEnd;
        public int SelfPower => plannedRound <= powerEnd ? selfPower : 0;
        public int Reflect => plannedRound <= reflectEnd ? reflect : 0;
        public int PowerTurns => Math.Max(0, powerEnd - plannedRound + 1);
        public int ReflectTurns => Math.Max(0, reflectEnd - plannedRound + 1);
        public int ItemUses { get; private set; }
        public int HideIn => Source.Record.specialKey == MonsterSpecialKey.HideIntent
            ? (Source.Record.specialValue - plannedRound % Source.Record.specialValue) % Source.Record.specialValue : -1;

        // 성공한 아이템 사용 한 건마다 호출한다. 다단 공격의 피격 횟수와 구분한다.
        internal bool CountUse()
        {
            if (Unit.IsDead || Source.Record.specialKey != MonsterSpecialKey.ForceEndTurn) return false;
            ItemUses = (ItemUses + 1) % Source.Record.specialValue;
            return ItemUses == 0;
        }

        internal void ClearReflection() => reflectEnd = reflect = 0;

        internal void Buff(MonsterActionRecord action)
        {
            if (action.key == Key.SelfBuff)
            {
                selfPower = action.value;
                powerEnd = plannedRound + action.turns;
            }
            else
            {
                reflect = action.value;
                reflectEnd = plannedRound + action.turns;
            }
        }

        public MonsterTurnPlanner(MonsterUnit unit, DataManager data, int id) : this(unit, data, id, false) { }

        internal MonsterTurnPlanner(MonsterUnit unit, DataManager data, int id, bool attach)
            : this(unit, new MonsterActionSource(data, id, unit), attach) { }

        internal Func<int, MonsterActionRecord> ScriptedIntent { get; set; }

        internal MonsterTurnPlanner(MonsterUnit unit, MonsterActionSource source, bool attach = false)
        {
            Unit = unit;
            Source = source;
            int id = Source.Record.id;
            var r = Source.Record;
            if (attach)
            {
                if (!unit.InitializedExternally || unit.MaxHp != r.hp || unit.AttackDamage != r.attack)
                    throw new InvalidOperationException($"몬스터 {id} 스폰 초기화 불일치");
                return;
            }
            if (!unit.TryInitialize(r.hp, r.attack))
                throw new InvalidOperationException($"몬스터 {id} 초기화 전에 HP 조회 또는 중복 초기화");
        }

        internal void Reset()
        {
            plannedRound = chargedRound = GuardUntil = TauntUntil = Stolen = Guard = 0;
            ItemUses = selfPower = powerEnd = reflect = reflectEnd = 0;
            Intent = default;
        }

        internal bool NeedsDraw(int round) => !Unit.IsDead && plannedRound != round &&
            chargedRound < round && ScriptedIntent == null;

        internal void Plan(int round, Func<float> roll, MonsterActionRecord? prepared = null)
        {
            if (plannedRound == round || Unit.IsDead) return;
            plannedRound = round;
            Interrupted = false;
            if (chargedRound < round)
                Intent = prepared ?? ScriptedIntent?.Invoke(round) ?? Source.Pick(roll?.Invoke());
        }

        internal void Charge() => chargedRound = plannedRound + Intent.turns;

        internal void CancelCast() => Interrupted = true;

        internal bool Interrupt(bool magic)
        {
            if (!Unit.IsElite || Interrupted ||
                Intent.key != (magic ? Key.AllyDamageUp : Key.DamageTakenUp)) return false;
            Interrupted = true;
            return true;
        }
    }
}
