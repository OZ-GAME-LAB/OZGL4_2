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
        [SerializeField] private bool isElite;
        [SerializeField, Min(1)] private int maxHp = 26;
        [SerializeField, Min(0)] private int attackDamage = 8;

        private MonsterHealth health;
        private int? externalAttack;

        public MonsterType Type => type;
        public bool IsElite => isElite;
        public int CurrentHp => Health.CurrentHp;
        public int MaxHp => Health.MaxHp;
        public bool IsDead => CurrentHp == 0;
        public int AttackDamage => externalAttack ?? Mathf.Max(0, attackDamage);

        internal MonsterHealth Health => health ??= new MonsterHealth(Mathf.Max(1, maxHp));

        /// <summary>
        /// 새 인스턴스의 HP를 조회하거나 피해를 주기 전에 한 번 호출한다.
        /// 외부 데이터로 생성할 때는 성공한 개체만 전투와 HUD에 등록한다.
        /// </summary>
        public bool TryInitialize(int maxHp, int attackDamage)
        {
            if (health != null || maxHp < 1 || attackDamage < 0)
                return false;

            health = new MonsterHealth(maxHp);
            externalAttack = attackDamage;
            return true;
        }

        // 코어 데이터 타입에 의존하지 않고 조회 결과와 프리팹의 종류를 대조한다.
        public bool TryInitialize(MonsterType? sourceType, bool? sourceIsElite, int? maxHp, int? attackDamage)
        {
            return sourceType == type && sourceIsElite == isElite &&
                   maxHp.HasValue && attackDamage.HasValue &&
                   TryInitialize(maxHp.Value, attackDamage.Value);
        }

        public int TakeDamage(int amount) => Health.TakeDamage(amount);
    }
}
