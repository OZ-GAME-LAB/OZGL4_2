using UnityEngine;
using System;
using System.Threading;
using Cysharp.Threading.Tasks;

public class PlayerAttackMotion : MonoBehaviour
{

    [Header("이동")]
    [SerializeField] private float _dashDuration = 0.15f; // 적 앞 이동 시간
    [SerializeField] private float _returnDuration = 0.3f; // 제자리 돌아오는 시간
    [SerializeField] private float _stopDistance = 1.2f; // 이동시 몬스터와 벌어지는 거리
    [SerializeField, Range(0f, 1f)] private float _attackStartRatio = 0.6f; // 공격 모션 시작 시간

    [Header("대기 한도")]
    [SerializeField] private float _impactTimeout = 1f; // 타격 대기 시간
    [SerializeField] private float _finishTimeout = 0.6f; // 공격 끝 대기 시간

    [Header("참조")]
    [SerializeField] private PlayerAnimation _playerAnimation;
    [SerializeField] private PlayerStatus _playerStatus;
    [SerializeField] private PlayerEffects _playerEffects;
    [SerializeField] private Transform _moveRoot;

    public event Action<Vector3> AttackImpacted;

    private bool _isAttacking;
    private bool _isImpactReceived;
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

    public async UniTask PlayAttackAsync(Vector3 targetPoint, CancellationToken cancellationToken)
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
        _isFinishReceived = false;

        Vector3 homePosition = _moveRoot.position;
        Vector3 attackPosition = CalculateAttackPosition(homePosition, targetPoint);

        using (CancellationTokenSource linkedSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _destroyToken))
        {
            CancellationToken token = linkedSource.Token;

            try
            {
                await DashAsync(homePosition, attackPosition, token);
                await WaitImpactAsync(token);
                RaiseAttackImpacted(targetPoint);
                await WaitFinishAsync(token);
                await ReturnAsync(attackPosition, homePosition, token);
            }
            finally
            {
                if (_moveRoot != null)
                {
                    _moveRoot.position = homePosition;
                }

                _isAttacking = false;
            }
        }
    }

    private async UniTask DashAsync(Vector3 fromPosition, Vector3 toPosition, CancellationToken cancellationToken)
    {
        bool isAttackStarted = false;
        float elapsed = 0f;

        while (elapsed < _dashDuration)
        {
            elapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(elapsed / _dashDuration);
            _moveRoot.position = Vector3.LerpUnclamped(fromPosition, toPosition, EaseOutCubic(progress));

            if (isAttackStarted == false && progress >= _attackStartRatio)
            {
                isAttackStarted = true;
                _playerAnimation.PlayAttack();
            }

            await UniTask.Yield(PlayerLoopTiming.Update, cancellationToken);
        }

        _moveRoot.position = toPosition;

        if (isAttackStarted == false)
        {
            _playerAnimation.PlayAttack();
        }
    }

    private async UniTask ReturnAsync(Vector3 fromPosition, Vector3 toPosition, CancellationToken cancellationToken)
    {
        float elapsed = 0f;

        while (elapsed < _returnDuration)
        {
            elapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(elapsed / _returnDuration);
            _moveRoot.position = Vector3.LerpUnclamped(fromPosition, toPosition, EaseInOutQuad(progress));
            await UniTask.Yield(PlayerLoopTiming.Update, cancellationToken);
        }

        _moveRoot.position = toPosition;
    }

    private async UniTask WaitImpactAsync(CancellationToken cancellationToken)
    {
        float elapsed = 0f;

        while (_isImpactReceived == false && elapsed < _impactTimeout)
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

        while (_isFinishReceived == false && elapsed < _finishTimeout)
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

        if (distance <= _stopDistance)
        {
            return homePosition;
        }

        Vector3 direction = toTarget / distance;
        Vector3 attackPosition = targetPoint - direction * _stopDistance;
        attackPosition.y = homePosition.y;
        return attackPosition;
    }

    private void HandleAttackImpacted()
    {
        _isImpactReceived = true;
    }

    private void HandleAttackFinished()
    {
        _isFinishReceived = true;
    }

    private void RaiseAttackImpacted(Vector3 targetPoint)
    {
        if (_playerEffects != null)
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
