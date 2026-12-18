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

        Vector3 targetPoint = unit.HitPoint(unit.transform.position);
        return _attackMotion.PlayAttackAsync(targetPoint, cancellationToken);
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
        _battle = null;
    }

    private void HandleEnemyDamaged(int slot, int damage, int hpLeft)
    {
        if (_isAutoPlayingAttack == false)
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
