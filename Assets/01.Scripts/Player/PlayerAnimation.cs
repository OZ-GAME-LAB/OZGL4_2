using System;
using UnityEngine;

[RequireComponent(typeof(Animator))]
public class PlayerAnimation : MonoBehaviour
{
    private static readonly int _attackHash = Animator.StringToHash("Attack");
    private static readonly int _hitHash = Animator.StringToHash("Hit");
    private static readonly int _guardHitHash = Animator.StringToHash("GuardHit");
    private static readonly int _guardBreakHash = Animator.StringToHash("GuardBreak");
    private static readonly int _dieHash = Animator.StringToHash("Die");
    private static readonly int _victoryHash = Animator.StringToHash("Victory");
    private static readonly int _battleStartStateHash = Animator.StringToHash("BattleStart");
    private static readonly int _attackRangedStateHash = Animator.StringToHash("AttackRanged");
    private static readonly int _attackMagicStateHash = Animator.StringToHash("AttackMagic");
    private static readonly int _weaponStyleHash = Animator.StringToHash("WeaponStyle");
    private static readonly int _guardReadyStateHash = Animator.StringToHash("GuardReady");

    [SerializeField] private PlayerStatus _playerStatus;

    [Header("타격 순간 비율 (타격 프레임 ÷ 전체 프레임)")]
    [SerializeField, Range(0.05f, 1f)] private float _rangedImpactRatio = 0.5f;
    [SerializeField, Range(0.05f, 1f)] private float _magicImpactRatio = 0.8f;

    public event Action AttackImpacted; 
    public event Action AttackFinished;
    public event Action BattleStartFinished;

    private Animator _animator;
    private bool _isBattleOver;
    private bool _isStatusReactionEnabled = true;

    private void Awake()
    {
        _animator = GetComponent<Animator>();

        if (_playerStatus == null)
        {
            _playerStatus = GetComponent<PlayerStatus>();
        }
    }

    private void OnEnable()
    {
        if (_playerStatus == null)
        {
            Debug.LogWarning("PlayerStatus 참조가 비어 있습니다.", this);
            return;
        }

        _playerStatus.Damaged += HandleDamaged;
        _playerStatus.Died += HandleDied;
        _playerStatus.StatusReset += HandleStatusReset;
    }

    private void OnDisable()
    {
        if (_playerStatus == null)
        {
            return;
        }

        _playerStatus.Damaged -= HandleDamaged;
        _playerStatus.Died -= HandleDied;
        _playerStatus.StatusReset -= HandleStatusReset;
    }

    // 12/20 전찬우 · Attack 1.25배, 검 끝이 뻗는 14/45 지점까지 가방 예비 동작 동기화 · AI 검토 시 사용자에게 공유
    internal float SwingProgress
    {
        get
        {
            var state = _animator.IsInTransition(0)
                ? _animator.GetNextAnimatorStateInfo(0) : _animator.GetCurrentAnimatorStateInfo(0);

            if (state.shortNameHash == _attackRangedStateHash)
            {
                return Mathf.Clamp01(state.normalizedTime / _rangedImpactRatio);
            }

            if (state.shortNameHash == _attackMagicStateHash)
            {
                return Mathf.Clamp01(state.normalizedTime / _magicImpactRatio);
            }

            return state.shortNameHash == _attackHash ? Mathf.Clamp01(state.normalizedTime * (45f / 14f)) : 0f;
        }
    }

    public void SetWeaponStyle(AttackStyle style)
    {
        _animator.SetFloat(_weaponStyleHash, (float)style);
    }

    public void PlayAttack(AttackStyle style = AttackStyle.Melee)
    {
        if (_isBattleOver || (_playerStatus != null && _playerStatus.IsDead))
        {
            return;
        }

        SetWeaponStyle(style);

        if (style != AttackStyle.Melee)
        {
            int stateHash = style == AttackStyle.Ranged ? _attackRangedStateHash : _attackMagicStateHash;
            _animator.ResetTrigger(_attackHash);
            _animator.CrossFadeInFixedTime(stateHash, 0.05f, 0, 0f);
            return;
        }

        // 12/20 전찬우 · 등장·피격 중 첫 공격 신호 지연 방지 · AI 검토 시 사용자에게 공유
        // _animator.SetTrigger(_attackHash);
        if (_animator.GetCurrentAnimatorStateInfo(0).IsName("Idle") && !_animator.IsInTransition(0))
        {
            _animator.SetTrigger(_attackHash);
            return;
        }
        _animator.ResetTrigger(_attackHash);
        _animator.CrossFadeInFixedTime("Base Layer.Attack", .05f, 0, 0f);
    }

    public void SetStatusReactionEnabled(bool isEnabled)
    {
        _isStatusReactionEnabled = isEnabled;
    }

    private void HandleDamaged(int blockedAmount, int hpDamage)
    {
        if (_isStatusReactionEnabled == false)
        {
            return;
        }

        PlayHit(blockedAmount, hpDamage);
    }

    public void PlayGuardReady()
    {
        bool hasShield = _animator.GetFloat(_weaponStyleHash) < 0.5f;

        if (_isBattleOver || hasShield == false)
        {
            return;
        }

        _animator.CrossFadeInFixedTime(_guardReadyStateHash, 0.15f, 0, 0f);
    }

    public void PlayHit(int blockedAmount, int hpDamage)
    {
        if (_isBattleOver)
        {
            return;
        }

        if (blockedAmount <= 0)
        {
            _animator.SetTrigger(_hitHash);
            return;
        }

        bool hasShield = _animator.GetFloat(_weaponStyleHash) < 0.5f;

        if (hasShield == false)
        {
            if (hpDamage > 0)
            {
                _animator.SetTrigger(_hitHash);
            }

            return;
        }

        _animator.SetTrigger(_guardHitHash);

        if (hpDamage > 0)
        {
            _animator.SetTrigger(_guardBreakHash);
        }
    }

    public void PlayVictory()
    {
        if (_isBattleOver)
        {
            return;
        }

        _isBattleOver = true;
        ResetActionTriggers();
        _animator.SetTrigger(_victoryHash);
    }

    public void PlayBattleStart()
    {
        _isBattleOver = false;
        ResetActionTriggers();
        SetWeaponStyle(AttackStyle.Melee);
        _animator.Play(_battleStartStateHash, 0, 0f);
    }

    private void ResetActionTriggers()
    {
        _animator.ResetTrigger(_attackHash);
        _animator.ResetTrigger(_hitHash);
        _animator.ResetTrigger(_guardHitHash);
        _animator.ResetTrigger(_guardBreakHash);
    }

    private void HandleStatusReset()
    {
        _isBattleOver = false;
        ResetActionTriggers();
        _animator.Rebind();
        _animator.Update(0f);
    }

    private void HandleDied()
    {
        if (_isStatusReactionEnabled == false)
        {
            return;
        }

        PlayDeath();
    }

    public void PlayDeath()
    {
        if (_isBattleOver)
        {
            return;
        }

        _isBattleOver = true;
        ResetActionTriggers();
        _animator.SetTrigger(_dieHash);
    }

    public void OnAttackImpacted()
    {
        if (AttackImpacted != null)
        {
            AttackImpacted.Invoke();
        }
    }

    public void OnAttackFinished()
    {
        if (AttackFinished != null)
        {
            AttackFinished.Invoke();
        }
    }

    public void OnBattleStartFinished()
    {
        if (BattleStartFinished != null)
        {
            BattleStartFinished.Invoke();
        }
    }
}