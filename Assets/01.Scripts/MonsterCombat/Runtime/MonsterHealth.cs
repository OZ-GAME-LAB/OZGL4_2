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

        internal event Action<MonsterHealth> Damaged;
        internal event Action Defeated;

        public int TakeDamage(int amount, Action<int> recordHit = null)
        {
            int applied = Math.Min(CurrentHp, Math.Max(0, amount));
            CurrentHp -= applied;
            recordHit?.Invoke(applied);
            if (applied > 0)
            {
                Damaged?.Invoke(this);
                if (CurrentHp == 0)
                    Defeated?.Invoke();
            }
            return applied;
        }

        internal void Reassemble(int hp)
        {
            if (CurrentHp != 0 || hp <= 0 || hp > MaxHp) throw new InvalidOperationException("기사 재조립 HP 오류");
            CurrentHp = hp;
        }

        public int Heal(int amount)
        {
            if (CurrentHp == 0)
                return 0;

            int restored = Math.Min(MaxHp - CurrentHp, Math.Max(0, amount));
            CurrentHp += restored;
            return restored;
        }

        // End of a temporary target's lifetime. This is not a kill.
        internal void Retire() => CurrentHp = 0;

#if UNITY_EDITOR
        // 패턴 연습의 시작 체력은 피격으로 집계하지 않는다.
        internal void BeginAtHalfHealth() => CurrentHp = Math.Max(1, MaxHp / 2);
#endif
        public void Reset() => CurrentHp = MaxHp;
    }
}
