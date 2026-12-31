using UnityEngine;

namespace OZGL4.Monsters
{
    public enum MonsterType
    {
        Physical,
        Magic,
        Support,
        MidBoss,
        FinalBoss
    }

    [DisallowMultipleComponent]
    public sealed class MonsterUnit : MonoBehaviour, IDamageable
    {
        [SerializeField] private MonsterType type;
        [SerializeField] private bool isElite;
        [SerializeField, Min(1)] private int maxHp = 26;
        [SerializeField, Min(0)] private int attackDamage = 8;

        [Header("Optional model anchors")]
        [SerializeField] private Transform visualRoot;
        [SerializeField] private Transform projectileOrigin;
        [SerializeField] private Transform hitPoint;

        public Transform VisualRoot => visualRoot;
        public Vector3 ProjectileOrigin(Vector3 fallback) => projectileOrigin ? projectileOrigin.position : fallback;
        public Vector3 HitPoint(Vector3 fallback) => hitPoint ? hitPoint.position : fallback;

        private MonsterHealth health;
        private int? externalAttack;
        internal bool InitializedExternally => externalAttack.HasValue;
        internal bool BattleAttached { get; set; }
        internal bool HoldingImpact => TryGetComponent<TreantGrowth>(out var growth) && growth.HoldingImpact;
        internal Knights.KnightBattle KnightFight { get; set; }
        internal MonsterRecord KnightRow { get; set; }
        internal EncounterSet.Spawn FormationSlot { get; set; }

        public MonsterType Type => type;
        public bool IsElite => isElite;
        public MonsterGrade Grade => type switch
        {
            MonsterType.MidBoss => MonsterGrade.MidBoss,
            MonsterType.FinalBoss => MonsterGrade.FinalBoss,
            _ => isElite ? MonsterGrade.Elite : MonsterGrade.Normal
        };
        public int CurrentHp => Health.CurrentHp;
        public int MaxHp => Health.MaxHp;
        public bool IsDead => CurrentHp == 0;
        public int AttackDamage => externalAttack ?? Mathf.Max(0, attackDamage);

        /// <summary>개체의 생존 → 사망 전환만 알린다. 전투 결과는 전투 담당이 결정한다.</summary>
        public event System.Action<MonsterUnit> Defeated;

        // 피해량만으로 구분할 수 없는 행동을 알린다. 단일 대상이 없으면 null이다.
        internal MonsterActionKey ResolvedAction { get; set; }
        internal bool ResolvedActionBlocked { get; set; }
        internal event System.Action<MonsterUnit, MonsterActionKey, MonsterUnit> PresentationRequested;

        internal void NotifyPresentation(MonsterActionKey action, MonsterUnit recipient) =>
            PresentationRequested?.Invoke(this, action, recipient);

        internal MonsterHealth Health => health ??= CreateHealth(Mathf.Max(1, maxHp));

        // 스폰 및 체력바 생성이 끝난 뒤 화면 표시만 연결한다.
        private void Start() => MonsterNameplate.Bind(this);

        internal void ResetAppearance()
        {
            gameObject.SetActive(true);
            if (TryGetComponent<MonsterAppearance>(out var appearance)) appearance.ResetPose();
        }

        internal void HideDefeated()
        {
            if (TryGetComponent<MonsterAppearance>(out var appearance)) appearance.HideAfterDeath();
            else gameObject.SetActive(false);
        }

        // 12/19 전찬우 수정 · 아이템 피격 모션 동기화 · AI 확인 시 사용자에게 변경 안내
        internal System.Action<MonsterAppearance> ItemHit { get; set; }

        private MonsterHealth CreateHealth(int hp)
        {
            var state = new MonsterHealth(hp);
            state.Damaged += changed =>
            {
                if (this && HoldingImpact) return;
                if (KnightFight == null && this && TryGetComponent<MonsterAppearance>(out var appearance))
                {
                    // 12/19 전찬우 · 처치 판정은 지연 없이 유지하고 생존한 적의 피격만 접촉과 동기화 · AI 검토 시 사용자에게 공유
                    if (changed.CurrentHp > 0 && ItemHit != null)
                    {
                        ItemHit(appearance);
                        return;
                    }
                    appearance.React(changed.CurrentHp == 0);
                }
            };
            state.Defeated += () => Defeated?.Invoke(this);
            return state;
        }

        /// <summary>비활성 부모 아래에서 DB 초기화를 마친 뒤에만 호출자에게 넘긴다.
        /// 성공 후 전투에 등록하고 활성화한다. 독립 모드는 기존 프리팹 기본값을 사용한다.</summary>
        public static bool TrySpawnExternal(MonsterUnit prefab, Transform inactiveParent, int dataId,
            MonsterType? sourceType, bool? sourceIsElite, int? hp, int? attack,
            out MonsterUnit unit, out string error)
        {
            unit = null;
            string reason = prefab == null ? "프리팹 누락"
                : inactiveParent == null || inactiveParent.gameObject.activeInHierarchy ? "비활성 생성 부모 필요"
                : prefab.Type != sourceType || prefab.IsElite != sourceIsElite ? "타입 또는 등급 불일치"
                : !hp.HasValue || hp < 1 || !attack.HasValue || attack < 0 ? "HP 또는 공격력 오류"
                : null;
            if (reason != null)
            {
                error = $"몬스터 {dataId} 생성 실패 — {reason}";
                return false;
            }

            var instance = Instantiate(prefab, inactiveParent, false);
            if (!instance.TryInitialize(sourceType, sourceIsElite, hp, attack))
            {
                if (Application.isPlaying) Destroy(instance.gameObject);
                else DestroyImmediate(instance.gameObject);
                error = $"몬스터 {dataId} 초기화 실패 — 생성 중 HP 선조회 또는 중복 초기화";
                return false;
            }

            unit = instance;
            error = null;
            return true;
        }

        /// <summary>
        /// 새 인스턴스의 HP를 조회하거나 피해를 주기 전에 한 번 호출한다.
        /// 외부 데이터로 생성할 때는 성공한 개체만 전투와 HUD에 등록한다.
        /// </summary>
        public bool TryInitialize(int maxHp, int attackDamage)
        {
            if (health != null || maxHp < 1 || attackDamage < 0)
                return false;

            health = CreateHealth(maxHp);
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

        // 전투에 등록된 동안에는 MonsterEncounter의 대상 검증과 피해 계산을 거친다.
        void IDamageable.TakeDamage(int amount)
        {
            if (!BattleAttached) TakeDamage(amount);
        }

        public int TakeDamage(int amount) => Health.TakeDamage(amount);
    }
}
