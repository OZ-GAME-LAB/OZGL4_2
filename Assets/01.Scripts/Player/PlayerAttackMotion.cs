using UnityEngine;
using System;
using System.Threading;
using Cysharp.Threading.Tasks;

public class PlayerAttackMotion : MonoBehaviour
{

    [Header("이동")]
    [SerializeField] private float _dashDuration = 0.15f; // 적 앞 이동 시간
    [SerializeField] private float _returnDuration = 0.3f; // 제자리 돌아오는 시간
    // 12/20 전찬우 · 검 끝 1.65m + 검격 여유 0.30m · AI 검토 시 사용자에게 공유
    // [SerializeField] private float _stopDistance = 1.2f; // 이동시 몬스터와 벌어지는 거리
    [SerializeField, Min(0f), Tooltip("몬스터 앞면에서 멈출 거리 (검 길이와 검격 여유 포함)")]
    private float _stopDistance = 1.95f;
    private const float SpellbladeStopDistance = 1.60f;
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

    public bool IsAttacking => _isAttacking;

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
        if (_isAttacking)
        {
            return;
        }

        if (_playerStatus != null && _playerStatus.IsDead)
        {
            return;
        }

        _isAttacking = true;
        _isImpactReceived = false;
        _isImpactApplied = false;
        _isFinishReceived = false;
        _attackStyle = style;

        Vector3 homePosition = _moveRoot.position;
        var lucia = _playerAnimation.Lucia;
        var step = _playerAnimation.Spellblade;
        if (step && style == AttackStyle.Melee) targetPoint.y = homePosition.y + 1.02f;
        if (step) step.Target = targetPoint;
        Vector3 attackPosition = !lucia && style == AttackStyle.Melee
            ? CalculateAttackPosition(homePosition, targetPoint)
            : homePosition;
        // 12/20 전찬우 · 선택한 적을 향해 돌진 후 원래 방향으로 복귀 · AI 검토 시 사용자에게 공유
        Quaternion homeRotation = _moveRoot.rotation;
        var aim = Vector3.ProjectOnPlane(targetPoint - homePosition, Vector3.up);
        Quaternion attackRotation = aim.sqrMagnitude > .0001f ? Quaternion.LookRotation(aim) : homeRotation;

        using (CancellationTokenSource linkedSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _destroyToken))
        {
            CancellationToken token = linkedSource.Token;
            _attackToken = token;
            _targetPoint = targetPoint;
            _onContact = onContact;

            if (style == AttackStyle.Melee && _swordEffect != null)
            {
                _swordEffect.StartSwing();
            }

            try
            {
                // await DashAsync(homePosition, attackPosition, token);
                if (step || lucia)
                {
                    if (step) step.StartStep(_moveRoot, attackPosition, attackRotation);
                    else lucia.BeginAim(_moveRoot, targetPoint, attackRotation, style);
                    _playerAnimation.PlayAttack(_attackStyle);
                }
                else await DashAsync(homePosition, attackPosition, homeRotation, attackRotation, token);
                await WaitImpactAsync(token);
                // 12/20 전찬우 · 이벤트 누락 시에만 대기 한도 적용 · AI 검토 시 사용자에게 공유
                // RaiseAttackImpacted(targetPoint);
                if (!_isImpactReceived) HandleAttackImpacted();
                await WaitProjectileAsync(token);
                await WaitFinishAsync(token);
                // await ReturnAsync(attackPosition, homePosition, token);
                if (!step && !lucia) await ReturnAsync(attackPosition, homePosition, attackRotation, homeRotation, token);
                else
                {
                    // 다음 입력이 무기 교체나 착지 끝의 블렌드를 끊지 않도록 한다.
                    float remaining = .2f;
                    while (remaining > 0 && (step ? step.ReturningToIdle : lucia && lucia.ReturningToIdle))
                    {
                        remaining -= Time.deltaTime;
                        await UniTask.Yield(PlayerLoopTiming.Update, token);
                    }
                }
            }
            finally
            {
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
                    var finish = step && step.HasFocus && !token.IsCancellationRequested ? attackRotation : homeRotation;
                    _moveRoot.SetPositionAndRotation(homePosition, finish);
                }
                if (step)
                {
                    step.EndStep();
                    if (style != AttackStyle.Melee) step.RestoreSword();
                }

                if (_swordEffect != null)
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

        float duration = _dashDuration;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(elapsed / duration);
            // _moveRoot.position = Vector3.LerpUnclamped(fromPosition, toPosition, EaseOutCubic(progress));
            float blend = EaseOutCubic(progress);
            _moveRoot.SetPositionAndRotation(Vector3.LerpUnclamped(fromPosition, toPosition, blend),
                Quaternion.SlerpUnclamped(fromRotation, toRotation, blend));

            if (!isAttackStarted && progress >= _attackStartRatio)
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

        float duration = _returnDuration;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(elapsed / duration);
            // _moveRoot.position = Vector3.LerpUnclamped(fromPosition, toPosition, EaseInOutQuad(progress));
            float blend = EaseInOutQuad(progress);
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

        float timeout = _playerAnimation.Lucia || _playerAnimation.Spellblade ? 1.2f : _finishTimeout;
        if (_playerAnimation.Spellblade && _attackStyle == AttackStyle.Melee)
            timeout = 1.55f;
        if (_playerAnimation.Spellblade && _attackStyle == AttackStyle.Ranged)
            timeout = SpellbladeActor.ShotSeconds * (1f - SpellbladeActor.RangedImpact) + .45f;
        while (_isFinishReceived == false && elapsed < timeout)
        {
            elapsed += Time.deltaTime;
            await UniTask.Yield(PlayerLoopTiming.Update, cancellationToken);
        }
    }

    private Vector3 CalculateAttackPosition(Vector3 homePosition, Vector3 targetPoint)
    {
        Vector3 toTarget = targetPoint - homePosition;
        toTarget.y = 0f;
        float distance = toTarget.magnitude;

        float reach = _playerAnimation.Spellblade ? Mathf.Min(_stopDistance, SpellbladeStopDistance) : _stopDistance;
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
            _projectileEffect.Launch(_attackStyle, _targetPoint);
            return;
        }

        ApplyImpact();
    }

    private bool CanLaunchProjectile()
    {
        return _attackStyle != AttackStyle.Melee
            && !_playerAnimation.Spellblade && !_playerAnimation.Lucia
            && _projectileEffect != null
            && _projectileEffect.isActiveAndEnabled;
    }

    private async UniTask WaitProjectileAsync(CancellationToken cancellationToken)
    {
        if (_isImpactApplied || _attackStyle == AttackStyle.Melee || _projectileEffect == null)
        {
            return;
        }

        while (_projectileEffect.IsFlying)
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
        Action contact = _onContact;
        _onContact = null;

        if (_attackStyle == AttackStyle.Melee && _swordEffect != null)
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
        if (_playerEffects != null && !_playerAnimation.Lucia)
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
