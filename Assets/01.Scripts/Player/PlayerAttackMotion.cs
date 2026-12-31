using UnityEngine;
using System;
using System.Threading;
using Cysharp.Threading.Tasks;

public partial class PlayerAttackMotion : MonoBehaviour
{

    [Header("이동")]
    [SerializeField] private float _dashDuration = 0.15f; // 적 앞 이동 시간
    [SerializeField] private float _returnDuration = 0.3f; // 제자리 돌아오는 시간
    // 12/20 전찬우 · 검 끝 1.65m + 검격 여유 0.30m · AI 검토 시 사용자에게 공유
    // [SerializeField] private float _stopDistance = 1.2f; // 이동시 몬스터와 벌어지는 거리
    [SerializeField, Min(0f), Tooltip("몬스터 앞면에서 멈출 거리 (검 길이와 검격 여유 포함)")]
    private float _stopDistance = 1.95f;
    private const float SpellbladeStopDistance = 1.60f;
    // 12/26 전찬우 · 캐릭터별 접근 거리와 타격 시점 반영. AI 검토 시 사용자에게 공유.
    private AdventurerMotion _form;
    [SerializeField, Range(0f, 1f)] private float _attackStartRatio = 0.6f; // 공격 모션 시작 시간

    [Header("대기 한도")]
    [SerializeField] private float _impactTimeout = 1f; // 타격 대기 시간
    [SerializeField] private float _finishTimeout = 0.6f; // 공격 끝 대기 시간

    [Header("참조")]
    [SerializeField] private PlayerAnimation _playerAnimation;
    [SerializeField] private PlayerStatus _playerStatus;
    [SerializeField] private PlayerEffects _playerEffects;
    [SerializeField] private Transform _moveRoot;
    [SerializeField] private PlayerProjectileEffect _projectileEffect;
    [SerializeField] private PlayerSwordEffect _swordEffect;

    public event Action<Vector3> AttackImpacted;

    private bool _isAttacking;
    private bool _isImpactReceived;
    private bool _isImpactApplied;
    // 12/20 전찬우 · 타격 신호에서 이번 공격만 한 번 처리 · AI 검토 시 사용자에게 공유
    private Action _onContact;
    private Vector3 _targetPoint;
    private AttackStyle _attackStyle;
    private CancellationToken _attackToken;
    private bool _isFinishReceived;
    private CancellationToken _destroyToken;

    public bool IsAttacking => _isAttacking && !(sequence && sequence.enabled && sequence.CanAct);

    // 12/25 전찬우 · 모험가의 궤적도 이번 공격에서 정한 좌표를 따른다.
    internal Vector3 AttackTarget => _targetPoint;
    internal bool CanTraceWeapon => _isAttacking && !_isImpactReceived &&
        (_attackStyle == AttackStyle.Melee ? !_swordEffect : !CanLaunchProjectile());

    private void Awake()
    {
        if (_playerAnimation == null)
        {
            _playerAnimation = GetComponent<PlayerAnimation>();
        }

        if (_playerStatus == null)
        {
            _playerStatus = GetComponent<PlayerStatus>();
        }

        if (_playerEffects == null)
        {
            _playerEffects = GetComponent<PlayerEffects>();
        }

        if (_projectileEffect == null)
        {
            _projectileEffect = GetComponent<PlayerProjectileEffect>();
        }

        if (_swordEffect == null)
        {
            _swordEffect = GetComponent<PlayerSwordEffect>();
        }

        if (_moveRoot == null)
        {
            _moveRoot = transform;
        }

        _destroyToken = this.GetCancellationTokenOnDestroy();
    }

    private void OnEnable()
    {
        if (_playerAnimation == null)
        {
            Debug.LogWarning("PlayerAnimation 참조가 비어 있습니다.", this);
            return;
        }

        _playerAnimation.AttackImpacted += HandleAttackImpacted;
        _playerAnimation.AttackFinished += HandleAttackFinished;
    }

    private void OnDisable()
    {
        EndCombo();
        if (_playerAnimation == null)
        {
            return;
        }

        _playerAnimation.AttackImpacted -= HandleAttackImpacted;
        _playerAnimation.AttackFinished -= HandleAttackFinished;
    }

    // 12/20 전찬우 · 기존 호출 유지, 무기 사용은 검격에 연결 · AI 검토 시 사용자에게 공유
    // public async UniTask PlayAttackAsync(Vector3 targetPoint, CancellationToken cancellationToken)
    public UniTask PlayAttackAsync(Vector3 targetPoint, CancellationToken cancellationToken)
        => PlayAttackAsync(targetPoint, cancellationToken, null);

    internal async UniTask PlayAttackAsync(Vector3 targetPoint, CancellationToken cancellationToken, Action onContact, AttackStyle style = AttackStyle.Melee)
    {
        FinishRecovery();
        if (_isAttacking)
        {
            return;
        }

        if (_playerStatus != null && _playerStatus.IsDead)
        {
            return;
        }

        _isAttacking = true;
        _playerAnimation.BeginStrike();
        _isImpactReceived = false;
        _isImpactApplied = false;
        _isFinishReceived = false;
        _attackStyle = style;

        Vector3 homePosition = _moveRoot.position;
        var lucia = _playerAnimation.Lucia;
        var step = _playerAnimation.Spellblade;
        var knight = _playerAnimation.Clockwork;
        var assassin = _playerAnimation.Assassin;
        bool selfDriven = knight || assassin;
        var heavy = _playerAnimation.Berserker;
        // 12/25 전찬우 · 모험가의 검과 방패가 연결된 경우에만 전용 보법을 쓴다.
        var rig = _playerAnimation.VisualAnimator;
        PlayerWeaponVisual equipment = null;
        bool adventurer = _playerAnimation.Adventurer == 1 && rig && rig.isHuman &&
            TryGetComponent<PlayerWeaponVisual>(out equipment) && equipment.HasLoadout && _moveRoot == rig.transform;
        if (adventurer && !_form) _form = gameObject.AddComponent<AdventurerMotion>();
        if (step && style == AttackStyle.Melee) targetPoint.y = homePosition.y + 1.02f;
        if (step) step.Target = targetPoint;
        Vector3 attackPosition = !lucia && style == AttackStyle.Melee
            // ? CalculateAttackPosition(homePosition, targetPoint)
            ? CalculateAttackPosition(homePosition, targetPoint, adventurer)
            : homePosition;
        // 12/20 전찬우 · 선택한 적을 향해 돌진 후 원래 방향으로 복귀 · AI 검토 시 사용자에게 공유
        var track = adventurer ? _playerAnimation.ActiveTurn : null;
        Quaternion homeRotation = _moveRoot.rotation;
        var aim = Vector3.ProjectOnPlane(targetPoint - homePosition, Vector3.up);
        Quaternion attackRotation = aim.sqrMagnitude > .0001f ? Quaternion.LookRotation(aim) : homeRotation;

        using (CancellationTokenSource linkedSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _destroyToken))
        {
            CancellationToken token = linkedSource.Token;
            _attackToken = token;
            _targetPoint = targetPoint;
            _onContact = onContact;

            // if (style == AttackStyle.Melee && _swordEffect != null)
            if (!selfDriven && style == AttackStyle.Melee && _swordEffect != null)
            {
                _swordEffect.StartSwing();
            }

            try
            {
                // await DashAsync(homePosition, attackPosition, token);
                // if (step || lucia)
                if (selfDriven) _playerAnimation.PlayAttack(style);
                else if (adventurer)
                {
                    _form.Begin(rig, equipment, style, attackPosition, attackRotation, targetPoint, track);
                    _playerAnimation.PlayAttack(style);
                }
                else if (step || lucia)
                {
                    if (step) step.StartStep(_moveRoot, attackPosition, attackRotation);
                    else lucia.BeginAim(_moveRoot, targetPoint, attackRotation, style);
                    _playerAnimation.PlayAttack(_attackStyle);
                }
                // else await DashAsync(homePosition, attackPosition, homeRotation, attackRotation, token);
                else
                {
                    if (heavy) heavy.BeginMove(style == AttackStyle.Melee &&
                        Vector3.Distance(homePosition, attackPosition) > BerserkerActor.RunThreshold,
                        style != AttackStyle.Melee);
                    await DashAsync(homePosition, attackPosition, homeRotation, attackRotation, token);
                }
                await WaitImpactAsync(token);
                // 12/20 전찬우 · 이벤트 누락 시에만 대기 한도 적용 · AI 검토 시 사용자에게 공유
                // RaiseAttackImpacted(targetPoint);
                if (!_isImpactReceived) HandleAttackImpacted();
                await WaitProjectileAsync(token);
                await WaitFinishAsync(token);
                // await ReturnAsync(attackPosition, homePosition, token);
                // if (!step && !lucia) await ReturnAsync(attackPosition, homePosition, attackRotation, homeRotation, token);
                if (!step && !lucia && !adventurer && !selfDriven)
                {
                    if (heavy && attackPosition != homePosition) heavy.Retreat();
                    if (heavy && heavy.HasFocus) homeRotation = attackRotation;
                    await ReturnAsync(attackPosition, homePosition, attackRotation, homeRotation, token);
                }
                else
                {
                    // 다음 입력이 무기 교체나 착지 끝의 블렌드를 끊지 않도록 한다.
                    float remaining = .2f;
                    // while (remaining > 0 && (step ? step.ReturningToIdle : lucia && lucia.ReturningToIdle))
                    while (remaining > 0 && (adventurer ? _form.Performing : step ? step.ReturningToIdle : lucia && lucia.ReturningToIdle))
                    {
                        remaining -= Time.deltaTime;
                        await UniTask.Yield(PlayerLoopTiming.Update, token);
                    }
                }
            }
            finally
            {
                if (knight) knight.CancelAttack();
                if (assassin) assassin.CancelAttack();
                if (heavy) heavy.EndMove();
                if (adventurer && _form) _form.End();
                if (lucia)
                {
                    // 루시아는 자체 이동곡선을 사용한다. 선택 방향은 복귀할 때도 유지한다.
                    if (_moveRoot) _moveRoot.position = homePosition;
                    lucia.EndAim();
                }
                else if (_moveRoot != null)
                {
                    // 12/20 전찬우 · 공격 취소 시에도 원래 위치와 방향 복구 · AI 검토 시 사용자에게 공유
                    // _moveRoot.position = homePosition;
                    var finish = (track != null || (step && step.HasFocus)) && !token.IsCancellationRequested ? attackRotation : homeRotation;
                    _moveRoot.SetPositionAndRotation(homePosition, finish);
                }
                if (step)
                {
                    step.EndStep();
                    if (style != AttackStyle.Melee) step.RestoreSword();
                }

                // if (_swordEffect != null)
                if (!selfDriven && _swordEffect != null)
                {
                    _swordEffect.StopSwing();
                }

                _onContact = null;
                _attackToken = default;
                _isAttacking = false;
            }
        }
    }

    // 12/20 전찬우 · 옆 칸의 적도 정면으로 공격하도록 돌진 중 회전 · AI 검토 시 사용자에게 공유
    // private async UniTask DashAsync(Vector3 fromPosition, Vector3 toPosition, CancellationToken cancellationToken)
    private async UniTask DashAsync(Vector3 fromPosition, Vector3 toPosition,
        Quaternion fromRotation, Quaternion toRotation, CancellationToken cancellationToken)
    {
        bool isAttackStarted = false;
        float elapsed = 0f;

        // float duration = _dashDuration;
        bool heavy = _playerAnimation.Berserker;
        bool advance = heavy && fromPosition != toPosition;
        float distance = advance ? Vector3.Distance(fromPosition, toPosition) : 0f;
        float windup = distance > BerserkerActor.RunThreshold ? BerserkerActor.WindupSeconds : 0f;
        float duration = advance ? windup + BerserkerActor.PlantSeconds : heavy ? .085f : _dashDuration;
        float start = advance ? windup / duration : heavy ? .72f : _attackStartRatio;
        // 검기와 균열을 준비하는 동안 회전을 마친다. 발동 시간은 바꾸지 않는다.
        float carry = 0;
        if (heavy && !advance && _attackStyle != AttackStyle.Melee)
        {
            carry = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(6, 28, Quaternion.Angle(fromRotation, toRotation)));
            float span = Mathf.Lerp(duration, .16f, carry);
            start *= duration / span;
            duration = span;
        }
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime * _playerAnimation.TravelRate;
            float progress = Mathf.Clamp01(elapsed / duration);
            // _moveRoot.position = Vector3.LerpUnclamped(fromPosition, toPosition, EaseOutCubic(progress));
            // float blend = EaseOutCubic(progress);
            float blend = advance ? BerserkerActor.Approach(elapsed, distance) :
                heavy ? Mathf.SmoothStep(0f, 1f, progress) : EaseOutCubic(progress);
            float turn = advance ? Mathf.SmoothStep(0f, 1f, elapsed / .155f) : blend;
            turn += carry * .76f * progress * (1 - progress) * (1 - progress);
            _moveRoot.SetPositionAndRotation(Vector3.LerpUnclamped(fromPosition, toPosition, blend),
                // Quaternion.SlerpUnclamped(fromRotation, toRotation, blend));
                Quaternion.SlerpUnclamped(fromRotation, toRotation, turn));

            // if (!isAttackStarted && progress >= _attackStartRatio)
            if (!isAttackStarted && progress >= start)
            {
                isAttackStarted = true;
                _playerAnimation.PlayAttack(_attackStyle);
            }

            await UniTask.Yield(PlayerLoopTiming.Update, cancellationToken);
        }

        // _moveRoot.position = toPosition;
        _moveRoot.SetPositionAndRotation(toPosition, toRotation);

        if (isAttackStarted == false)
        {
            _playerAnimation.PlayAttack(_attackStyle);
        }
    }

    // 12/20 전찬우 · 복귀 끝에 방향이 튀지 않도록 이동과 함께 회전 · AI 검토 시 사용자에게 공유
    // private async UniTask ReturnAsync(Vector3 fromPosition, Vector3 toPosition, CancellationToken cancellationToken)
    private async UniTask ReturnAsync(Vector3 fromPosition, Vector3 toPosition,
        Quaternion fromRotation, Quaternion toRotation, CancellationToken cancellationToken)
    {
        float elapsed = 0f;

        // float duration = _returnDuration;
        bool retreat = _playerAnimation.Berserker && fromPosition != toPosition;
        float duration = retreat ? BerserkerActor.ReturnSeconds : _playerAnimation.Berserker ? .085f : _returnDuration;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime * _playerAnimation.TravelRate;
            float progress = Mathf.Clamp01(elapsed / duration);
            // _moveRoot.position = Vector3.LerpUnclamped(fromPosition, toPosition, EaseInOutQuad(progress));
            // float blend = EaseInOutQuad(progress);
            float blend = retreat ? BerserkerActor.Recovery.Evaluate(progress) : EaseInOutQuad(progress);
            _moveRoot.SetPositionAndRotation(Vector3.LerpUnclamped(fromPosition, toPosition, blend),
                Quaternion.SlerpUnclamped(fromRotation, toRotation, blend));
            await UniTask.Yield(PlayerLoopTiming.Update, cancellationToken);
        }

        // _moveRoot.position = toPosition;
        _moveRoot.SetPositionAndRotation(toPosition, toRotation);
    }

    private async UniTask WaitImpactAsync(CancellationToken cancellationToken)
    {
        float elapsed = 0f;

        // 활을 먼저 꺼낸 뒤 발사한다. 교체 도중 기존 대기 한도가 판정을 앞당기지 않게 한다.
        float timeout = _playerAnimation.Spellblade && _attackStyle == AttackStyle.Ranged
            ? Mathf.Max(_impactTimeout, SpellbladeActor.ShotSeconds * SpellbladeActor.RangedImpact + .45f)
            : _impactTimeout;
        if (_playerAnimation.Clockwork || _playerAnimation.Assassin) timeout = 1.65f;
        while (_isImpactReceived == false && elapsed < timeout)
        {
            elapsed += Time.deltaTime;
            await UniTask.Yield(PlayerLoopTiming.Update, cancellationToken);
        }

        if (_isImpactReceived == false)
        {
            Debug.LogWarning("공격 클립에 OnAttackImpacted Animation Event 가 없거나 늦습니다. 한도 시간으로 진행합니다.", this);
        }
    }

    private async UniTask WaitFinishAsync(CancellationToken cancellationToken)
    {
        float elapsed = 0f;

        // float timeout = _playerAnimation.Lucia || _playerAnimation.Spellblade ? 1.2f : _finishTimeout;
        float timeout = _playerAnimation.Lucia || _playerAnimation.Spellblade || _playerAnimation.Berserker ? 1.2f : _finishTimeout;
        if (_playerAnimation.Spellblade && _attackStyle == AttackStyle.Melee)
            timeout = 1.55f;
        if (_playerAnimation.Spellblade && _attackStyle == AttackStyle.Ranged)
            timeout = SpellbladeActor.ShotSeconds * (1f - SpellbladeActor.RangedImpact) + .45f;
        // while (_isFinishReceived == false && elapsed < timeout)
        if (_form && _form.enabled) timeout = 1.32f;
        if (_playerAnimation.Clockwork || _playerAnimation.Assassin) timeout = 1.65f;
        while (!_isFinishReceived && elapsed < timeout && !(_form && _form.enabled && !_form.Performing))
        {
            elapsed += Time.deltaTime;
            await UniTask.Yield(PlayerLoopTiming.Update, cancellationToken);
        }
    }

    // private Vector3 CalculateAttackPosition(Vector3 homePosition, Vector3 targetPoint)
    private Vector3 CalculateAttackPosition(Vector3 homePosition, Vector3 targetPoint, bool adventurer)
    {
        Vector3 toTarget = targetPoint - homePosition;
        toTarget.y = 0f;
        float distance = toTarget.magnitude;

        float reach = _playerAnimation.Spellblade ? Mathf.Min(_stopDistance, SpellbladeStopDistance) : _stopDistance;
        if (_playerAnimation.Berserker) reach = Mathf.Min(reach, 1.21f * BerserkerActor.Size);
        if (adventurer) reach = Mathf.Min(reach, AdventurerMotion.Reach * _moveRoot.lossyScale.y);
        if (distance <= reach)
        {
            return homePosition;
        }

        Vector3 direction = toTarget / distance;
        Vector3 attackPosition = targetPoint - direction * reach;
        attackPosition.y = homePosition.y;
        return attackPosition;
    }

    private void HandleAttackImpacted()
    {
        // 12/20 전찬우 · 다음 Update까지 기다리지 않고 검격 프레임에 판정 · AI 검토 시 사용자에게 공유
        if (!_isAttacking || _isImpactReceived || _attackToken.IsCancellationRequested || !isActiveAndEnabled) return;
        _isImpactReceived = true;

        if (CanLaunchProjectile())
        {
            // _projectileEffect.Launch(_attackStyle, _targetPoint);
            Projectile.Launch(_attackStyle, _targetPoint);
            return;
        }

        ApplyImpact();
    }

    // 공용 프리팹에 없는 투사체는 광전사 모델이 활성화된 동안만 사용한다.
    private PlayerProjectileEffect Projectile =>
        _playerAnimation.Berserker ? _playerAnimation.Berserker.Projectile : _projectileEffect;

    private bool CanLaunchProjectile()
    {
        return _attackStyle != AttackStyle.Melee
            && !_playerAnimation.Spellblade && !_playerAnimation.Lucia
            // && _projectileEffect != null
            // && _projectileEffect.isActiveAndEnabled;
            && !_playerAnimation.Clockwork && !_playerAnimation.Assassin && Projectile && Projectile.isActiveAndEnabled;
    }

    private async UniTask WaitProjectileAsync(CancellationToken cancellationToken)
    {
        // if (_isImpactApplied || _attackStyle == AttackStyle.Melee || _projectileEffect == null)
        var projectile = Projectile;
        if (_isImpactApplied || _attackStyle == AttackStyle.Melee || !projectile)
        {
            return;
        }

        // while (_projectileEffect.IsFlying)
        while (projectile && projectile.IsFlying)
        {
            await UniTask.Yield(PlayerLoopTiming.Update, cancellationToken);
        }

        // 투사체를 쏘지 못해 이미 처리했다면 두 번 처리하지 않음
        if (_isImpactApplied == false)
        {
            ApplyImpact();
        }
    }

    private void ApplyImpact()
    {
        _isImpactApplied = true;
        if (_playerAnimation) _playerAnimation.MarkStrike();
        Action contact = _onContact;
        _onContact = null;

        // if (_attackStyle == AttackStyle.Melee && _swordEffect != null)
        if (!_playerAnimation.Clockwork && !_playerAnimation.Assassin && _attackStyle == AttackStyle.Melee && _swordEffect != null)
        {
            _swordEffect.PlayHit(_targetPoint);
        }

        RaiseAttackImpacted(_targetPoint);
        contact?.Invoke();
    }

    private void HandleAttackFinished()
    {
        _isFinishReceived = true;
    }

    private void RaiseAttackImpacted(Vector3 targetPoint)
    {
        // if (_playerEffects != null && !_playerAnimation.Lucia)
        if (_playerEffects != null && !_playerAnimation.Lucia && !_playerAnimation.Clockwork && !_playerAnimation.Assassin)
        {
            _playerEffects.PlayAt(PlayerEffectType.AttackImpact, targetPoint);
        }

        if (AttackImpacted != null)
        {
            AttackImpacted.Invoke(targetPoint);
        }
    }

    private static float EaseOutCubic(float progress)
    {
        float inverse = 1f - progress;
        return 1f - inverse * inverse * inverse;
    }

    private static float EaseInOutQuad(float progress)
    {
        if (progress < 0.5f)
        {
            return 2f * progress * progress;
        }

        float inverse = -2f * progress + 2f;
        return 1f - inverse * inverse / 2f;
    }
}
