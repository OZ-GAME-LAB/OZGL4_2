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
    internal Animator VisualAnimator => _animator;
    private bool _isBattleOver;
    private bool _isStatusReactionEnabled = true;

    internal SpellbladeActor Spellblade { get; private set; }
    internal LuciaActor Lucia { get; private set; }

    internal ClockworkActor Clockwork { get; private set; }

    internal static bool Available(int number) => number switch
    {
        1 => true,
        2 => ClockworkActor.Model,
        3 => SpellbladeActor.Model,
        4 => LuciaActor.Model,
        _ => false
    };

    internal static void SelectAdventurer(PlayerStatus player, int number)
    {
        if (!player) return;
        if (number != 2) ClockworkActor.Select(player, null);
        if (number != 3) SpellbladeActor.Select(player, null);
        if (number != LuciaActor.Number) LuciaActor.Select(player, null);
        if (number == 2) ClockworkActor.Select(player, ClockworkActor.Model);
        if (number == 3) SpellbladeActor.Select(player, SpellbladeActor.Model);
        if (number == LuciaActor.Number) LuciaActor.Select(player, LuciaActor.Model);
    }

    internal int Adventurer => Clockwork ? 2 : Lucia ? LuciaActor.Number : Spellblade ? 3 : 1;

    public void SetVisualAnimator(Animator animator)
    {
        Clockwork = animator.GetComponent<ClockworkActor>();
        Lucia = animator.GetComponent<LuciaActor>();
        Spellblade = animator.GetComponent<SpellbladeActor>();
        _animator = animator;
        _animator.Rebind();
        _animator.Update(0f);
    }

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

            if (Lucia) return LuciaMagic.SwingProgress(state);
            if (state.shortNameHash == _attackRangedStateHash)
            {
                return Mathf.Clamp01(state.normalizedTime / (Spellblade ? SpellbladeActor.RangedImpact : _rangedImpactRatio));
            }

            if (state.shortNameHash == _attackMagicStateHash)
            {
                return Mathf.Clamp01(state.normalizedTime / (Spellblade ? SpellbladeActor.MagicImpact : _magicImpactRatio));
            }

            return state.shortNameHash == _attackHash ? Mathf.Clamp01(state.normalizedTime / (Spellblade ? SpellbladeActor.MeleeImpact : 14f / 45f)) : 0f;
        }
    }

    public void SetWeaponStyle(AttackStyle style)
    {
        // 마검사의 활 교체는 사격 클립에 포함된다. 대기와 피격에는 검을 든다.
        _animator.SetFloat(_weaponStyleHash, Spellblade ? 0f : (float)style);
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
            _animator.CrossFadeInFixedTime(stateHash, Spellblade ? .12f : .05f, 0, 0f);
            return;
        }

        if (Lucia && Lucia.TryPlayDive()) return;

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

        if (Spellblade)
        {
            var state = _animator.IsInTransition(0) ? _animator.GetNextAnimatorStateInfo(0) : _animator.GetCurrentAnimatorStateInfo(0);
            if (state.shortNameHash == _guardReadyStateHash) return;
        }
        _animator.CrossFadeInFixedTime(_guardReadyStateHash, .15f, 0, 0f);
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

        if (Spellblade)
        {
            _animator.ResetTrigger(_guardHitHash);
            _animator.ResetTrigger(_guardBreakHash);
            _animator.SetTrigger(hpDamage > 0 ? _guardBreakHash : _guardHitHash);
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
