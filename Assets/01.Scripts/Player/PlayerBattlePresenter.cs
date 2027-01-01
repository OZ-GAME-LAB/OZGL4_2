using UnityEngine;
using System.Threading;
using Cysharp.Threading.Tasks;
using OZGL4.BattleCore;
using OZGL4.Monsters;
using System.Collections.Generic;

public class PlayerBattlePresenter : MonoBehaviour
{
    private readonly struct PendingHit
    {
        public readonly int BlockedAmount;
        public readonly int HpDamage;

        public PendingHit(int blockedAmount, int hpDamage)
        {
            BlockedAmount = blockedAmount;
            HpDamage = hpDamage;
        }
    }

    [SerializeField] private PlayerStatus _playerStatus;
    [SerializeField] private PlayerAnimation _playerAnimation;
    [SerializeField] private PlayerAttackMotion _attackMotion;
    [SerializeField] private PlayerEffects _playerEffects;
    [SerializeField] private PlayerWeaponVisual _weaponVisual;
    [SerializeField] private Transform _headPoint;
    [SerializeField] private bool _isAutoPlayingAttack = true;

    private BattleDemo _battleDemo;
    private ChaTierView _hitSource;
    private BattleController _battle;
    internal event System.Action<MonsterUnit, int, int> Struck;
    private readonly Queue<PendingHit> _pendingHitQueue = new Queue<PendingHit>();
    private bool _isDeathPending;
    private bool _isEnabled;
    private bool _isSubscribed;
    private CancellationToken _destroyToken;

    public bool IsPlayingAction
    {
        get { return _attackMotion != null && _attackMotion.IsAttacking; }
    }

    public Transform HeadPoint
    {
        get { return _headPoint; }
    }

    private bool IsHitDelayed
    {
        get
        {
            if (_hitSource == null || _battle == null || _hitSource.Tracks(_battle) == false)
            {
                return false;
            }

            return _battle.Phase == BattlePhase.EnemyTurn || _hitSource.PendingHits;
        }
    }

    private void Awake()
    {
        if (_playerStatus == null)
        {
            _playerStatus = GetComponent<PlayerStatus>();
        }

        if (_playerAnimation == null)
        {
            _playerAnimation = GetComponent<PlayerAnimation>();
        }

        if (_attackMotion == null)
        {
            _attackMotion = GetComponent<PlayerAttackMotion>();
        }

        if (_playerEffects == null)
        {
            _playerEffects = GetComponent<PlayerEffects>();
        }

        if (_weaponVisual == null)
        {
            _weaponVisual = GetComponent<PlayerWeaponVisual>();
        }

        _destroyToken = this.GetCancellationTokenOnDestroy();
    }

    public void Init(BattleDemo battleDemo)
    {
        if (_battleDemo == battleDemo)
        {
            return;
        }

        Unsubscribe();
        _battleDemo = battleDemo;

        if (_isEnabled)
        {
            Subscribe();
        }
    }

    private void OnEnable()
    {
        _isEnabled = true;
        Subscribe();
    }

    private void Start()
    {
        if (_battleDemo == null)
        {
            Debug.LogWarning("PlayerBattlePresenter 가 Init 을 받지 못했습니다. BattleDemo 의 Player Status 칸에 이 플레이어가 들어 있는지 확인하세요.", this);
        }
    }

    private void OnDisable()
    {
        _isEnabled = false;
        Unsubscribe();
    }

    // 12/20 전찬우 · 직접 사용한 무기는 돌진 후 판정, 시연용 경로 유지 · AI 검토 시 사용자에게 공유
    internal float SwingProgress => _playerAnimation ? _playerAnimation.SwingProgress : 0f;

    internal void FinishRecovery()
    {
        if (_attackMotion) _attackMotion.FinishRecovery();
    }

    internal bool CanCombo => _playerAnimation && !_playerAnimation.Clockwork && _attackMotion &&
        _attackMotion.CanCombo;

    internal bool TryPlayItemAttack(BattleController match, int slot, System.Action onContact,
        // 12/26 전찬우 · 모험가별 공격 위치와 전용 방어 효과 반영. AI 검토 시 사용자에게 공유.
    // AttackStyle style = AttackStyle.Melee)
        AttackStyle style = AttackStyle.Melee, bool chained = false, PlayerCombo.Input follow = null)
    {
        if (!_isAutoPlayingAttack || !isActiveAndEnabled || _battle != match || !_battleDemo ||
            _battleDemo.Stage == null || !_attackMotion || !_attackMotion.isActiveAndEnabled ||
            !_playerAnimation || !_playerAnimation.isActiveAndEnabled || IsPlayingAction ||
            (_playerStatus && _playerStatus.IsDead) || _destroyToken.IsCancellationRequested) return false;
        var unit = _battleDemo.Stage.GetUnit(slot);
        // if (!unit || unit.IsDead) return false;
        // 연쇄 공격은 판정이 먼저 끝나므로, 화면에 아직 서 있는 적이면 공격 동작을 재생한다.
        // 기사 영혼은 체력이 0이어도 전투에서 직접 선택할 수 있는 동안에는 무기가 닿을 때 소멸한다.
        if (!unit || unit.IsDead && !(chained && IsStanding(unit)) &&
            !(match.Knights?.IsSoul(slot) == true && match.CanTarget(slot))) return false;

        if (_weaponVisual != null)
        {
            _weaponVisual.Equip(style);
        }

        Vector3 contact = MeleeContact(unit, style);
        if (!chained && follow != null && CanCombo)
        {
            var origin = transform.position;
            if (_attackMotion.StartCombo(style, unit.transform, contact, onContact, follow,
                () => ContactFrom(unit, style, origin), _destroyToken)) return true;
        }
        _attackMotion.PlayAttackAsync(contact, _destroyToken, onContact, style).Forget();
        return true;
    }

    // 판정으로는 쓰러졌지만 마지막 타격을 기다리며 서 있는 적인지 확인한다.
    private static bool IsStanding(MonsterUnit unit)
    {
        return unit.TryGetComponent<MonsterAppearance>(out var view) && view.DefeatVisual &&
            view.DefeatVisual.isActiveAndEnabled && !view.DefeatVisual.Dying;
    }

    // 한 번의 사용으로 무기가 여러 번 발동할 때 매번 다가가 공격하는 모험가인지 확인한다.
    internal bool RepeatsStrikes => _playerAnimation && _playerAnimation.Clockwork;

    // 공격을 마치고 대기 자세로 돌아올 때까지 남은 시간(초)
    internal float ActionRemaining => IsPlayingAction && RepeatsStrikes ? _playerAnimation.Clockwork.Remaining : 0f;

    // 연쇄가 발동마다 공격 동작을 재생하는 동안에는 피해 신호로 돌진하지 않는다.
    internal bool HoldAutoAttack { get; set; }

    // 연쇄 공격이 아직 남아 있는지 알려 준다. 승리 자세는 이 공격이 모두 끝난 뒤에 취한다.
    internal System.Func<bool> StrikesPending { get; set; }

    public UniTask PlayAttackAsync(int slot, CancellationToken cancellationToken)
    {
        if (_attackMotion == null || _battleDemo == null || _battleDemo.Stage == null)
        {
            return UniTask.CompletedTask;
        }

        MonsterUnit unit = _battleDemo.Stage.GetUnit(slot);

        if (unit == null)
        {
            return UniTask.CompletedTask;
        }

        // 12/20 전찬우 · 대형 몬스터 안쪽으로 파고들지 않도록 몸 앞면에서 정지 · AI 검토 시 사용자에게 공유
        // Vector3 targetPoint = unit.HitPoint(unit.transform.position);
        if (_attackMotion.IsAttacking || cancellationToken.IsCancellationRequested)
            return UniTask.CompletedTask;

        AttackStyle style = _weaponVisual != null ? _weaponVisual.CurrentStyle : AttackStyle.Melee;
        Vector3 targetPoint = MeleeContact(unit, style);
        return _attackMotion.PlayAttackAsync(targetPoint, cancellationToken, null, style);
    }

    // 12/20 전찬우 · 매 프레임 연산을 피하도록 돌진 직전에만 앞면 측정 · AI 검토 시 사용자에게 공유
    private Mesh _contactMesh;

    private void OnDestroy()
    {
        if (_contactMesh) Destroy(_contactMesh);
    }

    // 전류가 무기에 닿기 전에 다음 자세의 보폭만 구한다. 발동할 때는 최신 타점을 다시 읽는다.
    internal bool TryClockworkAim(int slot, AttackStyle style, out Transform target, out Vector3 contact)
    {
        target = null;
        contact = default;
        if (!RepeatsStrikes || !isActiveAndEnabled || !_battleDemo || _battleDemo.Stage == null || slot < 0)
            return false;
        var unit = _battleDemo.Stage.GetUnit(slot);
        if (!unit || unit.IsDead && !IsStanding(unit)) return false;
        target = unit.transform;
        contact = MeleeContact(unit, style);
        return true;
    }

    private Vector3 MeleeContact(MonsterUnit unit, AttackStyle style) =>
        ContactFrom(unit, style, transform.position);

    private Vector3 ContactFrom(MonsterUnit unit, AttackStyle style, Vector3 origin)
    {
        var target = unit.transform.position;
        var hit = unit.HitPoint(target);
        var axis = Vector3.ProjectOnPlane(target - origin, Vector3.up);
        if (axis.sqrMagnitude < .0001f) return hit;

        // 검이 지나갈 폭과 높이 안에서만 검사. 바깥쪽 날개와 꼬리 제외
        var forward = axis.normalized;
        bool knight = _playerAnimation && _playerAnimation.Clockwork;
        if (knight && style == AttackStyle.Magic) return target + Vector3.up * (origin.y + .64f - target.y);
        if (knight && style == AttackStyle.Ranged)
            return new Vector3(hit.x, Mathf.Clamp(hit.y, origin.y + .62f, origin.y + 1.45f), hit.z) - forward * .16f;
        var frame = Matrix4x4.TRS(origin, Quaternion.LookRotation(forward), Vector3.one).inverse;
        // 3번은 창끝이나 꼬리의 최단점 대신 타격 높이에서 몸통 앞면을 찾는다.
        bool spellbladeContact = _playerAnimation && _playerAnimation.Spellblade;
        // 루시아는 찌르기와 내려찍기의 검 끝이 만나는 높이를 기준으로 삼는다.
        bool luciaMelee = style == AttackStyle.Melee && _playerAnimation && _playerAnimation.Lucia;
        bool thrustAtKnight = luciaMelee && !_playerAnimation.Lucia.WillDive && unit.TryGetComponent<KnightVeil>(out _);
        float contactHeight = luciaMelee
            ? Mathf.Clamp(hit.y - origin.y, .65f, .92f)
            : Mathf.Clamp(hit.y - origin.y, .82f, 1.28f);
        // bool bossContact = _playerAnimation && (_playerAnimation.Lucia || spellbladeContact) &&
        bool adventurer = _playerAnimation && _playerAnimation.Adventurer == 1;
        bool adventurerMelee = (adventurer || knight) && style == AttackStyle.Melee;
        if (adventurerMelee) contactHeight = knight ? ClockworkActor.EdgeHeight : Mathf.Clamp(hit.y - origin.y, .97f, 1.17f);
        // 흑룡에게 대검을 내릴 때 주둥이와 꼬리를 제외하고 날이 지나는 높이의 몸통을 쓴다.
        bool greatSlam = style == AttackStyle.Melee && _playerAnimation && _playerAnimation.Berserker &&
            unit.Grade == MonsterGrade.FinalBoss;
        if (greatSlam) contactHeight = Mathf.Clamp(hit.y - origin.y, .65f, 1.55f);
        bool bossContact = _playerAnimation && (_playerAnimation.Lucia || spellbladeContact || adventurer || knight || greatSlam) &&
            unit.Grade is MonsterGrade.MidBoss or MonsterGrade.FinalBoss;
        if (bossContact)
        {
            if (style != AttackStyle.Melee) contactHeight = Mathf.Clamp(hit.y - origin.y, .82f, 1.65f);
            else if (spellbladeContact) contactHeight = 1.02f;
        }
        // 마검사 근접만 청룡의 주둥이와 정예 어인의 방패 앞면을 구분한다.
        bool bladeMelee = spellbladeContact && style == AttackStyle.Melee;
        var profile = bladeMelee ? unit.GetComponent<MonsterSpeedProfile>() : null;
        bool longBody = profile && profile.dragonVfx;
        bool guardGear = profile && profile.contactMeshes?.Length > 0 && unit.TryGetComponent<FishmanRelic>(out _);
        // 쌍검의 교차점에 맞춘다. 흑룡은 앞발 사이로 들어가지 않도록 가슴 아래쪽을 기준으로 삼는다.
        bool twinCut = style == AttackStyle.Melee && _playerAnimation && _playerAnimation.Assassin;
        if (twinCut) contactHeight = unit.Grade == MonsterGrade.FinalBoss ? 1.40f : 1.16f;
        var bodyFront = float.PositiveInfinity;
        var nearest = float.PositiveInfinity;
        using var skinsLease = UnityEngine.Pool.ListPool<SkinnedMeshRenderer>.Get(out var skins);
        using var verticesLease = UnityEngine.Pool.ListPool<Vector3>.Get(out var vertices);
        unit.GetComponentsInChildren(true, skins);
        foreach (var skin in skins)
        {
            if (!skin.enabled || !skin.sharedMesh || !skin.gameObject.activeSelf) continue;
            if (unit.gameObject.activeInHierarchy && !skin.gameObject.activeInHierarchy) continue;
            if (!_contactMesh) _contactMesh = new Mesh { name = "Melee contact" };
            // 쌍검도 보스와 루시아처럼 모델 배율을 맞춰서 타격점을 찾는다.
            skin.BakeMesh(_contactMesh, useScale: luciaMelee || bossContact || twinCut);
            _contactMesh.GetVertices(vertices);
            var toStrike = frame * skin.localToWorldMatrix;
            bool body = guardGear && System.Array.IndexOf(profile.contactMeshes, skin.name) >= 0;
            for (int i = 0; i < vertices.Count; i++)
            {
                var point = toStrike.MultiplyPoint3x4(vertices[i]);
                if (twinCut)
                {
                    float side = Mathf.Abs(point.x);
                    float height = Mathf.Abs(point.y - contactHeight);
                    if (side > .52f || height > .455f) continue;
                    float margin = Mathf.Max(0, side - .16f) + Mathf.Max(0, height - .155f);
                    nearest = Mathf.Min(nearest, point.z + 1.07f * margin);
                    continue;
                }
                if (bossContact)
                {
                    // 몸통 아래 빈틈 너머의 꼬리나 높이 든 날개를 찍지 않도록 검끝 주변만 쓴다.
                    float side = Mathf.Abs(point.x);
                    float height = Mathf.Abs(point.y - contactHeight);
                    if (side > .92f || height > .62f) continue;
                    float offset = Mathf.Max(0, side - .28f) * .78f + Mathf.Max(0, height - .19f) * .82f;
                    nearest = Mathf.Min(nearest, point.z + offset);
                    continue;
                }
                if (adventurerMelee)
                {
                    // 검이 지나가는 높이에서 몸통 쪽으로 들어가되 창끝과 날개 때문에 멀어지지 않게 한다.
                    float side = Mathf.Abs(point.x);
                    float dy = Mathf.Abs(point.y - contactHeight);
                    if (side > .62f || dy > .43f) continue;
                    nearest = Mathf.Min(nearest, point.z + Mathf.Max(0, side - .18f) * .82f +
                        Mathf.Max(0, dy - .14f) * .86f);
                    continue;
                }
                if (luciaMelee)
                {
                    // 한쪽으로 내민 기사의 검에 찌르기가 멈추지 않게, 검끝이 지나는 갑옷 부분을 찾는다.
                    if (thrustAtKnight && (Mathf.Abs(point.x) > .2f || Mathf.Abs(point.y - contactHeight) > .24f)) continue;
                    // 방패 끝이 검의 경계를 넘나들 때도 정지 위치가 튀지 않게 한다.
                    // 검의 축에서 멀수록 뒤로 물러나는 거리를 줄인다.
                    float side = Mathf.Max(0f, Mathf.Abs(point.x) - .45f);
                    float vertical = Mathf.Max(0f, Mathf.Abs(point.y - contactHeight) - .48f);
                    float offset = side * .5f + vertical * .55f;
                    nearest = Mathf.Min(nearest, point.z + offset);
                    continue;
                }
                if (Mathf.Abs(point.x) > .65f || point.y < .35f || point.y > 1.9f) continue;
                if (spellbladeContact && (Mathf.Abs(point.x) > .28f || Mathf.Abs(point.y - contactHeight) > .18f)) continue;
                nearest = Mathf.Min(nearest, point.z);
                if (body) bodyFront = Mathf.Min(bodyFront, point.z);
            }
        }
        if (twinCut)
        {
            if (!float.IsFinite(nearest)) return hit;
            float inset = unit.Grade == MonsterGrade.FinalBoss ? .04f : .08f;
            return origin + forward * Mathf.Clamp(nearest + inset, 0f, axis.magnitude) + Vector3.up * contactHeight;
        }
        if (bossContact)
        {
            if (!float.IsFinite(nearest)) return hit;
            float reach = Mathf.Clamp(nearest + .045f, 0f, axis.magnitude);
            return origin + forward * reach + Vector3.up * contactHeight;
        }
        if (adventurerMelee)
        {
            float depth = axis.magnitude;
            if (!float.IsFinite(nearest)) nearest = depth;
            if (unit.Grade == MonsterGrade.Normal &&
                !(unit.TryGetComponent<MonsterSpeedProfile>(out var shape) && shape.dragonVfx))
                nearest = Mathf.Max(nearest, depth - .42f);
            return origin + forward * Mathf.Clamp(nearest + .07f, 0, depth) + Vector3.up * contactHeight;
        }
        if (luciaMelee && float.IsFinite(nearest))
        {
            // 섬광과 루시아의 이동은 같은 점을 쓴다. 기사 갑옷과 청룡 주둥이의 여백만 줄인다.
            float inset = .09f;
            if (unit.TryGetComponent<KnightVeil>(out _))
            {
                if (_playerAnimation.Lucia.WillDive) inset += .40f;
            }
            else if (unit.TryGetComponent<MonsterSpeedProfile>(out var model) && model.dragonVfx &&
                     !_playerAnimation.Lucia.WillDive)
            {
                inset += .32f;
            }
            return origin + forward * Mathf.Clamp(nearest + inset, 0f, axis.magnitude) + Vector3.up * contactHeight;
        }
        if (spellbladeContact)
        {
            float depth = axis.magnitude;
            if (!float.IsFinite(nearest)) nearest = depth;
            if (unit.Grade == MonsterGrade.Normal && !longBody) nearest = Mathf.Max(nearest, depth - .32f);
            // 방패 두께만큼 여유를 두되, 앞으로 뻗은 창끝을 타격점으로 삼지 않는다.
            if (guardGear && float.IsFinite(bodyFront))
                nearest = Mathf.Max(nearest, bodyFront - .26f);
            return origin + forward * Mathf.Clamp(nearest + .055f, 0f, depth) + Vector3.up * contactHeight;
        }
        if (!float.IsFinite(nearest)) return hit;

        var pointOnBody = origin + forward * Mathf.Max(0f, nearest);
        pointOnBody.y = Mathf.Clamp(hit.y, origin.y + .65f, origin.y + 1.55f);
        return pointOnBody;
    }

    private void Subscribe()
    {
        if (_isSubscribed || _battleDemo == null)
        {
            return;
        }

        _isSubscribed = true;
        _battleDemo.BattleStarted += HandleBattleStarted;

        if (_battleDemo.TryGetComponent(out _hitSource))
        {
            _hitSource.HitPresented += HandleHitPresented;
            _hitSource.StrikeStarting += HandleStrikeStarting;
        }

        if (_playerStatus != null)
        {
            _playerStatus.Damaged += HandlePlayerDamaged;
            _playerStatus.Died += HandlePlayerDied;
        }

        SetStatusReactionEnabled(false);

        if (_battleDemo.Battle != null && _battleDemo.Battle.Finished == false)
        {
            BindBattle(_battleDemo.Battle);
        }
    }

    private void Unsubscribe()
    {
        if (_isSubscribed == false)
        {
            return;
        }

        _isSubscribed = false;

        if (_battleDemo != null)
        {
            _battleDemo.BattleStarted -= HandleBattleStarted;
        }

        if (_hitSource != null)
        {
            _hitSource.HitPresented -= HandleHitPresented;
            _hitSource.StrikeStarting -= HandleStrikeStarting;
            _hitSource = null;
        }

        if (_playerStatus != null)
        {
            _playerStatus.Damaged -= HandlePlayerDamaged;
            _playerStatus.Died -= HandlePlayerDied;
        }

        SetStatusReactionEnabled(true);
        UnbindBattle();
        FlushPendingHits();
    }

    private void SetStatusReactionEnabled(bool isEnabled)
    {
        if (_playerAnimation != null)
        {
            _playerAnimation.SetStatusReactionEnabled(isEnabled);
        }

        if (_playerEffects != null)
        {
            _playerEffects.SetStatusReactionEnabled(isEnabled);
        }
    }

    private void HandleBattleStarted(BattleController battle)
    {
        BindBattle(battle);
        if (CanCombo) _attackMotion.WarmCombo();

        if (_weaponVisual != null)
        {
            _weaponVisual.Equip(AttackStyle.Melee);
        }

        if (_playerAnimation != null)
        {
            _playerAnimation.PlayBattleStart();
        }
    }

    private void BindBattle(BattleController battle)
    {
        UnbindBattle();
        _pendingHitQueue.Clear();
        _isDeathPending = false;

        _battle = battle;
        _battle.EnemyDamaged += HandleEnemyDamaged;
        _battle.PlayerGuarded += HandlePlayerGuarded;
        _battle.PlayerHealed += HandlePlayerHealed;
        _battle.BattleEnded += HandleBattleEnded;

        if (_battle.Pack != null)
        {
            _battle.Pack.Triggered += HandleItemTriggered;
        }
    }

    private void UnbindBattle()
    {
        if (_battle == null)
        {
            return;
        }

        _battle.EnemyDamaged -= HandleEnemyDamaged;
        _battle.PlayerGuarded -= HandlePlayerGuarded;
        _battle.PlayerHealed -= HandlePlayerHealed;
        _battle.BattleEnded -= HandleBattleEnded;

        if (_battle.Pack != null)
        {
            _battle.Pack.Triggered -= HandleItemTriggered;
        }

        _battle = null;
    }

    private void HandleEnemyDamaged(int slot, int damage, int hpLeft)
    {
        // 12/20 전찬우 · 이미 돌진한 공격의 피해로 재돌진 방지 · AI 검토 시 사용자에게 공유
        // if (_isAutoPlayingAttack == false)
        // if (!_isAutoPlayingAttack || IsPlayingAction)
        if (!_isAutoPlayingAttack || IsPlayingAction || HoldAutoAttack)
        {
            return;
        }

        // 기사 턴에 들어오는 화상과 반사 피해는 이미 일어난 공격의 결과다.
        // 피해 알림은 유지하고, 이 알림으로 모험가를 기사 앞으로 다시 보내지 않는다.
        if (_battle?.Phase == BattlePhase.EnemyTurn && _battle.Knights != null)
            return;

        // 12/26 전찬우 · 적 턴의 반격·반사 피해가 일반 돌진까지 시작하면 첫 방어 동작이 끊긴다. AI 검토 시 사용자에게 공유.
        if (_playerAnimation && _playerAnimation.Assassin && _battle?.Phase == BattlePhase.EnemyTurn)
            return;

        PlayAttackAsync(slot, _destroyToken).Forget();
    }

    // private bool HasItemMotion => _playerAnimation && (_playerAnimation.Spellblade || _playerAnimation.Lucia);
    // 광전사도 방어와 버프 동작에 전용 효과가 있어 공통 효과를 같이 띄우지 않는다.
    private bool HasItemMotion => _playerAnimation &&
        (_playerAnimation.Spellblade || _playerAnimation.Lucia || _playerAnimation.Berserker || _playerAnimation.Clockwork || _playerAnimation.Assassin);

    private void HandlePlayerGuarded(int amount)
    {
        if (amount > 0 && _playerAnimation && _playerAnimation.Adventurer == 1 && _playerAnimation.Guard is { } guard)
        {
            guard.Raise(null, true);
            return;
        }
        if (_playerEffects != null && !HasItemMotion)
        {
            _playerEffects.Play(PlayerEffectType.BlockGained);
        }
    }

    private void HandlePlayerHealed(int amount)
    {
        if (_playerEffects == null)
        {
            return;
        }

        _playerEffects.PlayItemUse();
        _playerEffects.Play(PlayerEffectType.Heal);
    }

    private void HandleItemTriggered(BagItem item, IReadOnlyList<BagItem> links, ItemLinks.ProjectilePath path)
    {
        if (_playerEffects == null || item.Record.category != ItemCategory.Consumable)
        {
            return;
        }

        if (item.Record.Effect == EffectKey.Mana)
        {
            _playerEffects.Play(PlayerEffectType.ManaRestored);
        }
        else if (item.Record.Effect == EffectKey.Boost && !HasItemMotion)
        {
            _playerEffects.Play(PlayerEffectType.BuffApplied);
        }
    }

    private void HandleBattleEnded(bool isWon)
    {
        if (_playerEffects != null)
        {
            _playerEffects.HideAllStatusEffects();
        }

        if (isWon)
        {
            PlayVictoryAsync(_battle, _destroyToken).Forget();
        }
    }

    private async UniTaskVoid PlayVictoryAsync(BattleController battle, CancellationToken cancellationToken)
    {
        // while (_attackMotion != null && _attackMotion.IsAttacking)
        // 다음 공격을 기다리는 사이에 승리 자세가 먼저 나오지 않게 한다.
        while (_battle == battle && StrikesPending?.Invoke() == true || _attackMotion != null && _attackMotion.IsAttacking)
        {
            await UniTask.Yield(PlayerLoopTiming.Update, cancellationToken);
        }

        if (_battle != battle || _playerAnimation == null)
        {
            return;
        }

        _playerAnimation.PlayVictory();
    }

    private void HandlePlayerDamaged(int blockedAmount, int hpDamage)
    {
        if (IsHitDelayed)
        {
            _pendingHitQueue.Enqueue(new PendingHit(blockedAmount, hpDamage));
            return;
        }

        PlayHit(blockedAmount, hpDamage);
    }

    private void HandlePlayerDied()
    {
        if (_pendingHitQueue.Count > 0)
        {
            _isDeathPending = true;
            return;
        }

        PlayDeath();
    }

    private void HandleStrikeStarting()
    {
        if (_pendingHitQueue.Count == 0 || _pendingHitQueue.Peek().BlockedAmount <= 0)
        {
            return;
        }

        // if (_playerAnimation != null)
        // 광전사는 방패를 쓸 때 이미 검을 들어 막는다. 적이 닿으면 방어 성공이나 파괴만 재생한다.
        if (_playerAnimation != null && !_playerAnimation.Berserker && !_playerAnimation.Assassin)
        {
            // _playerAnimation.PlayGuardReady();
            var source = _hitSource.IncomingAttacker;
            _playerAnimation.PlayGuardReady(source ? source.transform : null);
        }
    }

    private void HandleHitPresented(ChaTierView.PlayerHit hit)
    {
        if (_pendingHitQueue.Count == 0)
        {
            return;
        }

        PendingHit pending = _pendingHitQueue.Dequeue();
        PlayHit(pending.BlockedAmount, pending.HpDamage, Struck != null);
        Struck?.Invoke(hit.attacker, pending.BlockedAmount, pending.HpDamage);

        if (_isDeathPending && _pendingHitQueue.Count == 0)
        {
            _isDeathPending = false;
            PlayDeath();
        }
    }

    private void FlushPendingHits()
    {
        _pendingHitQueue.Clear();

        if (_isDeathPending)
        {
            _isDeathPending = false;
            PlayDeath();
        }
    }

    private void PlayHit(int blockedAmount, int hpDamage, bool hasContact = false)
    {
        if (_playerAnimation != null)
        {
            _playerAnimation.PlayHit(blockedAmount, hpDamage);
        }

        if (_playerEffects != null)
        {
            _playerEffects.PlayHit(blockedAmount, hpDamage, hasContact);
        }
    }

    private void PlayDeath()
    {
        if (_playerAnimation != null)
        {
            _playerAnimation.PlayDeath();
        }
    }
}
