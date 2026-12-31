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
    internal PlayerCombo Combo { get; set; }
    private bool _isBattleOver;
    private bool _isStatusReactionEnabled = true;

    internal SpellbladeActor Spellblade { get; private set; }
    internal LuciaActor Lucia { get; private set; }

    // 12/26 전찬우 · 선택한 모험가의 공격 및 방어 모션 연결. AI 검토 시 사용자에게 공유.
    internal BerserkerActor Berserker { get; private set; }
    internal ClockworkActor Clockwork { get; private set; }
    internal AssassinActor Assassin { get; private set; }

    internal static bool Available(int number) => number switch
    {
        1 => true,
        2 => ClockworkActor.Model,
        3 => SpellbladeActor.Model,
        4 => LuciaActor.Model,
        5 => BerserkerActor.Model,
        6 => AssassinActor.Model,
        _ => false
    };

    internal static void SelectAdventurer(PlayerStatus player, int number)
    {
        if (!player) return;
        if (number != 6) AssassinActor.Select(player, null);
        if (number != 2) ClockworkActor.Select(player, null);
        if (number != 3) SpellbladeActor.Select(player, null);
        if (number != LuciaActor.Number) LuciaActor.Select(player, null);
        if (number != 5) BerserkerActor.Select(player, null);
        if (number == 5) BerserkerActor.Select(player, BerserkerActor.Model);
        if (number == 6) AssassinActor.Select(player, AssassinActor.Model);
        if (number == 2) ClockworkActor.Select(player, ClockworkActor.Model);
        if (number == 3) SpellbladeActor.Select(player, SpellbladeActor.Model);
        if (number == LuciaActor.Number) LuciaActor.Select(player, LuciaActor.Model);
    }

    // internal int Adventurer => Clockwork ? 2 : Lucia ? LuciaActor.Number : Spellblade ? 3 : 1;
    internal int Adventurer => Assassin ? 6 : Berserker ? 5 : Clockwork ? 2 : Lucia ? LuciaActor.Number : Spellblade ? 3 : 1;

    AdventurerMotion.Turn _turn;
    internal AdventurerMotion.Turn ActiveTurn => _turn != null && _turn.Selected ? _turn : null;

    internal void FocusAdventurer(Transform target)
    {
        if (!target && _turn == null) return;
        if (!_animator || !_animator.isHuman || _animator.transform != transform) return;
        _turn ??= new AdventurerMotion.Turn(_animator);
        _turn.Focus(target);
    }

    AdventurerGuard _guard;
    internal AdventurerGuard Guard
    {
        get
        {
            if (_isBattleOver || Adventurer != 1 || !_animator || !_animator.isHuman || !_animator.isActiveAndEnabled)
                return null;
            if (!_guard)
            {
                if (!TryGetComponent<PlayerWeaponVisual>(out var gear) || !gear.HasLoadout) return null;
                _guard = gameObject.AddComponent<AdventurerGuard>();
                _guard.Bind(_animator, gear);
            }
            return _guard;
        }
    }

    public void SetVisualAnimator(Animator animator)
    {
        _turn?.Reset();
        _turn = null;
        if (_guard) _guard.enabled = false;
        Berserker = animator.GetComponent<BerserkerActor>();
        Clockwork = animator.GetComponent<ClockworkActor>();
        Assassin = animator.GetComponent<AssassinActor>();
        Lucia = animator.GetComponent<LuciaActor>();
        Spellblade = animator.GetComponent<SpellbladeActor>();
        _lastPose = 0;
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
        _turn?.Reset();
        _turn = null;
        if (_guard) _guard.enabled = false;
        if (_playerStatus == null)
        {
            return;
        }

        _playerStatus.Damaged -= HandleDamaged;
        _playerStatus.Died -= HandleDied;
        _playerStatus.StatusReset -= HandleStatusReset;
    }

    internal GameLab.UI.UiRoot BattleUi { get; set; }
    internal float TravelRate => BattleUi ? BattleUi.AttackSpeed : 1f;
    double? lastStrike;
    internal void BeginStrike() => lastStrike=null;
    internal void MarkStrike() => lastStrike=Time.timeAsDouble;

    // 애니메이션 이벤트 이후 투사체가 도착하기까지는 가속하지 않는다.
    internal float AttackRate(float untilRelease)
    {
        float rate=TravelRate;
        if(rate<=1f)return 1f;
        return lastStrike.HasValue
            ? GameLab.UI.BattlePace.After(rate,(float)(Time.timeAsDouble-lastStrike.Value))
            : GameLab.UI.BattlePace.Before(rate,untilRelease,Time.deltaTime);
    }

    // 12/20 전찬우 · Attack 1.25배, 검 끝이 뻗는 14/45 지점까지 가방 예비 동작 동기화 · AI 검토 시 사용자에게 공유
    internal float SwingProgress
    {
        get
        {
            if (Combo && !Combo.Opening) return Combo.Progress;
            if (Assassin) return Assassin.Progress;
            if (Clockwork) return Clockwork.Progress;
            var state = _animator.IsInTransition(0)
                ? _animator.GetNextAnimatorStateInfo(0) : _animator.GetCurrentAnimatorStateInfo(0);

            if (Lucia) return LuciaMagic.SwingProgress(state);
            if (Berserker)
            {
                float hit = state.shortNameHash == BerserkerActor.HeavyState ? BerserkerActor.Slam :
                    state.shortNameHash == _attackHash ? BerserkerActor.Cut :
                    state.shortNameHash == _attackRangedStateHash ? BerserkerActor.Wave :
                    state.shortNameHash == _attackMagicStateHash ? BerserkerActor.Cast : 0f;
                return hit > 0 ? Mathf.Clamp01(state.normalizedTime / hit) : 0f;
            }
            if (state.shortNameHash == _attackRangedStateHash)
            {
                // return Mathf.Clamp01(state.normalizedTime / (Spellblade ? SpellbladeActor.RangedImpact : _rangedImpactRatio));
                return Mathf.Clamp01(state.normalizedTime / (Spellblade ? SpellbladeActor.RangedImpact : Adventurer == 1 ? AdventurerMotion.BowHit : _rangedImpactRatio));
            }

            if (state.shortNameHash == _attackMagicStateHash)
            {
                // return Mathf.Clamp01(state.normalizedTime / (Spellblade ? SpellbladeActor.MagicImpact : _magicImpactRatio));
                return Mathf.Clamp01(state.normalizedTime / (Spellblade ? SpellbladeActor.MagicImpact : Adventurer == 1 ? AdventurerMotion.SpellHit : _magicImpactRatio));
            }

            return state.shortNameHash == _attackHash ? Mathf.Clamp01(state.normalizedTime / (Spellblade ? SpellbladeActor.MeleeImpact : 14f / 45f)) : 0f;
        }
    }

    public void SetWeaponStyle(AttackStyle style)
    {
        if (Clockwork || Assassin) return;
        // 마검사의 활 교체는 사격 클립에 포함된다. 대기와 피격에는 검을 든다.
        // _animator.SetFloat(_weaponStyleHash, Spellblade ? 0f : (float)style);
        _animator.SetFloat(_weaponStyleHash, Spellblade || Berserker ? 0f : (float)style);
    }

    public void PlayAttack(AttackStyle style = AttackStyle.Melee)
    {
        if (_isBattleOver || (_playerStatus != null && _playerStatus.IsDead))
        {
            return;
        }

        if (Assassin)
        {
            Assassin.Attack(style, GetComponent<PlayerAttackMotion>().AttackTarget);
            return;
        }

        if (Clockwork)
        {
            Clockwork.Attack(style, GetComponent<PlayerAttackMotion>().AttackTarget);
            return;
        }

        // 무기 전환은 모험가 보법에서 처리한다. 이전 대기 자세가 먼저 바뀌면 무릎이 한 프레임 동안 펴진다.
        if (Berserker || Adventurer == 1 && TryGetComponent<AdventurerMotion>(out var form) && form.enabled)
        {
            _animator.ResetTrigger(_attackHash);
            int action = style == AttackStyle.Melee ? _attackHash :
                style == AttackStyle.Ranged ? _attackRangedStateHash : _attackMagicStateHash;
            if (Berserker && style == AttackStyle.Melee)
                action = BerserkerActor.HeavyState;
            _animator.CrossFadeInFixedTime(action, style == AttackStyle.Melee ? .104f : .132f, 0, 0f);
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

    // public void PlayGuardReady()
    public void PlayGuardReady() => PlayGuardReady(null);

    internal void PlayGuardReady(Transform source)
    {
        if (Assassin) { if (!_isBattleOver) Assassin.Guard(source); return; }
        if (Clockwork) { if (!_isBattleOver) Clockwork.Guard(source); return; }
        bool hasShield = _animator.GetFloat(_weaponStyleHash) < 0.5f;

        if (_isBattleOver || hasShield == false)
        {
            return;
        }

        // if (Spellblade)
        if (Guard is { } guard)
        {
            guard.Raise(source, false);
            return;
        }
        if (Spellblade || Berserker)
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

        if (Assassin) { Assassin.Receive(blockedAmount, hpDamage); return; }
        if (Clockwork) { Clockwork.Receive(blockedAmount, hpDamage); return; }
        if ((blockedAmount > 0 || hpDamage > 0) && Guard is { } guard)
        {
            guard.Receive(blockedAmount, hpDamage);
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

        // if (Spellblade)
        // 방어 파괴와 완전 방어를 동시에 예약하면 피격 4프레임 뒤에 막기가 다시 시작된다.
        if (Spellblade || Berserker || Lucia)
        {
            _animator.ResetTrigger(_guardHitHash);
            _animator.ResetTrigger(_guardBreakHash);
            if (Lucia && hpDamage <= 0)
            {
                // 막기 성공 시 방어 자세에서 양발을 벌리는 구간만 부드럽게 잇는다.
                _animator.CrossFadeInFixedTime("Base Layer.GuardHit", .14f, 0, 0f);
                return;
            }
            _animator.SetTrigger(hpDamage > 0 ? _guardBreakHash : _guardHitHash);
            return;
        }
        _animator.SetTrigger(_guardHitHash);

        if (hpDamage > 0)
        {
            _animator.SetTrigger(_guardBreakHash);
        }
    }

    // 가방은 전투가 끝나면 먼저 닫힌다. 입장·퇴장 소리는 실제 포즈가 시작될 때 한 번만 낸다.
    private GameLab.UI.UiRoot _audioRoot;
    private int _lastPose;

    // 실제 사망 클립의 진행률로 착지음과 화면 전환을 맞춘다.
    internal float FallProgress
    {
        get
        {
            if (!_isBattleOver || !_animator || !_animator.isActiveAndEnabled) return 0f;
            // 두 캐릭터의 쓰러짐은 각자의 PlayableGraph에서 재생된다.
            if (Clockwork) return Clockwork.FallProgress;
            if (Assassin) return Assassin.FallProgress;
            if (!_animator.runtimeAnimatorController) return 0f;
            var state = _animator.IsInTransition(0) ? _animator.GetNextAnimatorStateInfo(0) : _animator.GetCurrentAnimatorStateInfo(0);
            return state.shortNameHash == _dieHash ? Mathf.Clamp01(state.normalizedTime) : 0f;
        }
    }

    private void LateUpdate()
    {
        if (!_animator || !_animator.isActiveAndEnabled || Clockwork || Assassin || !_animator.runtimeAnimatorController) return;
        var state = _animator.IsInTransition(0) ? _animator.GetNextAnimatorStateInfo(0) : _animator.GetCurrentAnimatorStateInfo(0);
        int pose = state.shortNameHash;
        if (_turn != null && !_isBattleOver && (!Combo || Combo.Opening))
            _turn.Update(pose, _animator.IsInTransition(0) || (_guard && _guard.enabled && !_guard.TurningToAttack));
        if (pose == _lastPose) return;

        string cue = null;
        float gain = .49f;
        if (pose == _battleStartStateHash && !Berserker)
            cue = Lucia ? "RoseEnter" : Spellblade ? "SilverEnter" : "PlainEnter";
        else if (pose == _victoryHash && !Berserker)
        {
            cue = Lucia ? "RoseRest" : Spellblade ? "SilverRest" : "PlainRest";
            gain = Lucia ? .61f : .40f;
        }
        else if (pose == _dieHash)
        {
            // 각각 등이 바닥에 닿는 시점. 피격음은 기존 타격 경로에서 처리한다.
            float contact = Lucia ? .18f : Berserker ? .48f : Spellblade ? .49f : .61f;
            if (state.normalizedTime < contact) return;
            cue = Lucia ? "RoseFall" : Berserker ? "GreatFall" : Spellblade ? "SilverFall" : "PlainFall";
            gain = Berserker ? .81f : .67f;
        }
        _lastPose = pose;
        if (cue == null) return;
        if (!_audioRoot) _audioRoot = FindFirstObjectByType<GameLab.UI.UiRoot>();
        if (_audioRoot) _audioRoot.PlayAccent(Resources.Load<AudioClip>("CombatContacts/" + cue), gain);
    }

    public void PlayVictory()
    {
        if (_isBattleOver)
        {
            return;
        }

        _isBattleOver = true;
        if (Assassin) { Assassin.Finish(true); return; }
        if (Clockwork) { Clockwork.Finish(true); return; }
        ResetActionTriggers();
        _animator.SetTrigger(_victoryHash);
    }

    public void PlayBattleStart()
    {
        _isBattleOver = false;
        if (Assassin) { Assassin.Wake(); return; }
        if (Clockwork) { Clockwork.Wake(); return; }
        ResetActionTriggers();
        SetWeaponStyle(AttackStyle.Melee);
        _lastPose = 0;
        _animator.Play(_battleStartStateHash, 0, 0f);
    }

    private void ResetActionTriggers()
    {
        if (_guard) _guard.enabled = false;
        _animator.ResetTrigger(_attackHash);
        _animator.ResetTrigger(_hitHash);
        _animator.ResetTrigger(_guardHitHash);
        _animator.ResetTrigger(_guardBreakHash);
    }

    private void HandleStatusReset()
    {
        _isBattleOver = false;
        if (Assassin) { Assassin.ResetPose(); return; }
        if (Clockwork) { Clockwork.ResetPose(); return; }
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
        if (Assassin) { Assassin.Finish(false); return; }
        if (Clockwork) { Clockwork.Finish(false); return; }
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
