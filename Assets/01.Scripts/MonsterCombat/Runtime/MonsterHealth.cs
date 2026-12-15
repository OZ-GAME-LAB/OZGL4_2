using System;

namespace OZGL4.Monsters
{
    internal sealed class MonsterHealth
    {
        public int CurrentHp { get; private set; }
        public int MaxHp { get; }

        public MonsterHealth(int maxHp)
        {
            if (maxHp <= 0)
                throw new ArgumentOutOfRangeException(nameof(maxHp));

            MaxHp = maxHp;
            Reset();
        }

        public int TakeDamage(int amount)
        {
            int applied = Math.Min(CurrentHp, Math.Max(0, amount));
            CurrentHp -= applied;
            return applied;
        }

        public int Heal(int amount)
        {
            if (CurrentHp == 0)
                return 0;

            int restored = Math.Min(MaxHp - CurrentHp, Math.Max(0, amount));
            CurrentHp += restored;
            return restored;
        }

        public void Reset() => CurrentHp = MaxHp;
    }
}
