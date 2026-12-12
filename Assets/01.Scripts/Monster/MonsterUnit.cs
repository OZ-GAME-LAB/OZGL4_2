using UnityEngine;

namespace OZGL4.Monsters
{
    public enum MonsterType
    {
        Physical,
        Magic,
        Support
    }

    [DisallowMultipleComponent]
    public sealed class MonsterUnit : MonoBehaviour
    {
        [SerializeField] private MonsterType type;
        [SerializeField, Min(1)] private int maxHp = 26;
        [SerializeField, Min(0)] private int attackDamage = 8;

        private MonsterHealth health;

        public MonsterType Type => type;
        public int CurrentHp => Health.CurrentHp;
        public int MaxHp => Health.MaxHp;
        public bool IsDead => CurrentHp == 0;
        public int AttackDamage => Mathf.Max(0, attackDamage);

        internal MonsterHealth Health => health ??= new MonsterHealth(Mathf.Max(1, maxHp));

        public int TakeDamage(int amount) => Health.TakeDamage(amount);
    }
}
