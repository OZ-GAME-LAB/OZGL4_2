using System;

namespace OZGL4.Monsters
{
    // 적 턴의 시작 번호를 포함하고 종료 번호를 제외한다.
    internal struct MonsterEffectState
    {
        public int Power, Vulnerability;
        public int PowerEnd { get; private set; }
        public int VulnerabilityEnd { get; private set; }
        MonsterUnit caster;

        public void Refresh(int round)
        {
            if (round >= PowerEnd || !caster || caster.IsDead) Power = 0;
            if (round >= VulnerabilityEnd) Vulnerability = 0;
        }

        public void Apply(MonsterUnit unit, MonsterActionRecord action, int round)
        {
            if (action.key == MonsterActionKey.AllyDamageUp)
            {
                caster = unit;
                Power = action.value;
                PowerEnd = round + action.turns;
            }
            else
            {
                Vulnerability = action.value;
                VulnerabilityEnd = round + action.turns;
            }
        }

        public int Damage(int attack, int percent, int selfPower = 0) =>
            (int)Math.Min(int.MaxValue, attack * (decimal)percent * (100m + Power + selfPower) * (100m + Vulnerability) / 1000000m);
    }
}
