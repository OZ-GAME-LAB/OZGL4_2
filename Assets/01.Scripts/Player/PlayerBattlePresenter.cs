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

    internal bool TryPlayItemAttack(BattleController match, int slot, System.Action onContact,
    AttackStyle style = AttackStyle.Melee)
    {
        if (!_isAutoPlayingAttack || !isActiveAndEnabled || _battle != match || !_battleDemo ||
            _battleDemo.Stage == null || !_attackMotion || !_attackMotion.isActiveAndEnabled ||
            !_playerAnimation || !_playerAnimation.isActiveAndEnabled || IsPlayingAction ||
            (_playerStatus && _playerStatus.IsDead) || _destroyToken.IsCancellationRequested) return false;
        var unit = _battleDemo.Stage.GetUnit(slot);
        if (!unit || unit.IsDead) return false;

        if (_weaponVisual != null)
        {
            _weaponVisual.Equip(style);
        }

        _attackMotion.PlayAttackAsync(MeleeContact(unit), _destroyToken, onContact, style).Forget();
        return true;
    }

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

        Vector3 targetPoint = MeleeContact(unit);
        AttackStyle style = _weaponVisual != null ? _weaponVisual.CurrentStyle : AttackStyle.Melee;
        return _attackMotion.PlayAttackAsync(targetPoint, cancellationToken, null, style);
    }

    // 12/20 전찬우 · 매 프레임 연산을 피하도록 돌진 직전에만 앞면 측정 · AI 검토 시 사용자에게 공유
    private Mesh _contactMesh;

    private void OnDestroy()
    {
        if (_contactMesh) Destroy(_contactMesh);
    }

    private Vector3 MeleeContact(MonsterUnit unit)
    {
        var origin = transform.position;
        var target = unit.transform.position;
        var hit = unit.HitPoint(target);
        var axis = Vector3.ProjectOnPlane(target - origin, Vector3.up);
        if (axis.sqrMagnitude < .0001f) return hit;

        // 검이 지나갈 폭과 높이 안에서만 검사. 바깥쪽 날개와 꼬리 제외
        var forward = axis.normalized;
        var frame = Matrix4x4.TRS(origin, Quaternion.LookRotation(forward), Vector3.one).inverse;
        var nearest = float.PositiveInfinity;
        using var skinsLease = UnityEngine.Pool.ListPool<SkinnedMeshRenderer>.Get(out var skins);
        using var verticesLease = UnityEngine.Pool.ListPool<Vector3>.Get(out var vertices);
        unit.GetComponentsInChildren(true, skins);
        foreach (var skin in skins)
        {
            if (!skin.enabled || !skin.sharedMesh || !skin.gameObject.activeSelf) continue;
            if (unit.gameObject.activeInHierarchy && !skin.gameObject.activeInHierarchy) continue;
            if (!_contactMesh) _contactMesh = new Mesh { name = "Melee contact" };
            skin.BakeMesh(_contactMesh, useScale: false);
            _contactMesh.GetVertices(vertices);
            var toStrike = frame * skin.localToWorldMatrix;
            for (int i = 0; i < vertices.Count; i++)
            {
                var point = toStrike.MultiplyPoint3x4(vertices[i]);
                if (Mathf.Abs(point.x) > .65f || point.y < .35f || point.y > 1.9f) continue;
                nearest = Mathf.Min(nearest, point.z);
            }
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
        if (!_isAutoPlayingAttack || IsPlayingAction)
        {
            return;
        }

        PlayAttackAsync(slot, _destroyToken).Forget();
    }

    private void HandlePlayerGuarded(int amount)
    {
        if (_playerEffects != null)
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
        else if (item.Record.Effect == EffectKey.Boost)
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
        while (_attackMotion != null && _attackMotion.IsAttacking)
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

        if (_playerAnimation != null)
        {
            _playerAnimation.PlayGuardReady();
        }
    }

    private void HandleHitPresented(ChaTierView.PlayerHit hit)
    {
        if (_pendingHitQueue.Count == 0)
        {
            return;
        }

        PendingHit pending = _pendingHitQueue.Dequeue();
        PlayHit(pending.BlockedAmount, pending.HpDamage);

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

    private void PlayHit(int blockedAmount, int hpDamage)
    {
        if (_playerAnimation != null)
        {
            _playerAnimation.PlayHit(blockedAmount, hpDamage);
        }

        if (_playerEffects != null)
        {
            _playerEffects.PlayHit(blockedAmount, hpDamage);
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
