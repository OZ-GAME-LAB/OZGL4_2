using UnityEngine;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine.InputSystem;

public class PlayerMotionTester : MonoBehaviour
{
    [SerializeField] private PlayerAttackMotion _attackMotion;
    [SerializeField] private PlayerEffects _playerEffects;
    [SerializeField] private Transform _testTarget;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    [SerializeField] private string _testBuffId = "Strength";
    [SerializeField] private string _testDebuffId = "Vulnerable";
#endif

    private CancellationToken _destroyToken;

    private void Awake()
    {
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

    private void Update()
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        Keyboard keyboard = Keyboard.current;

        if (keyboard == null)
        {
            return;
        }

        if (keyboard.digit6Key.wasPressedThisFrame && _testTarget != null)
        {
            Debug.Log("[6] 공격 이동");
            PlayAttackAsync().Forget();
        }

        if (keyboard.digit7Key.wasPressedThisFrame)
        {
            Debug.Log("[7] 회복 이펙트");
            _playerEffects.PlayItemUse();
            _playerEffects.Play(PlayerEffectType.Heal);
        }

        if (keyboard.digit8Key.wasPressedThisFrame)
        {
            Debug.Log("[8] 버프 " + _testBuffId);
            _playerEffects.ShowStatusEffect(_testBuffId, true);
        }

        if (keyboard.digit9Key.wasPressedThisFrame)
        {
            Debug.Log("[9] 디버프 " + _testDebuffId);
            _playerEffects.ShowStatusEffect(_testDebuffId, false);
        }

        if (keyboard.digit0Key.wasPressedThisFrame)
        {
            Debug.Log("[0] 상태 효과 모두 끄기");
            _playerEffects.HideAllStatusEffects();
        }
#endif
    }

    private async UniTaskVoid PlayAttackAsync()
    {
        await _attackMotion.PlayAttackAsync(_testTarget.position, _destroyToken);
        Debug.Log("공격 연출 끝, 다음 행동 가능");
    }
}
