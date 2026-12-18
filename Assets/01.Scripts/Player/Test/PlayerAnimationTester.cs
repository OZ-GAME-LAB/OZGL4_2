using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerAnimationTester : MonoBehaviour
{
    [SerializeField] private PlayerStatus _playerStatus;
    [SerializeField] private PlayerAnimation _playerAnimation;
    [SerializeField] private int _damage = 10;
    [SerializeField] private int _block = 5;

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
    }

    private void OnEnable()
    {
        _playerAnimation.BattleStartFinished += HandleBattleStartFinished;
        _playerStatus.HpChanged += HandleHpChanged;
        _playerStatus.MpChanged += HandleMpChanged;
        _playerStatus.BlockChanged += HandleBlockChanged;
        _playerStatus.Damaged += HandleDamaged;
        _playerStatus.Died += HandleDied;
    }

    private void OnDisable()
    {
        _playerAnimation.BattleStartFinished -= HandleBattleStartFinished;
        _playerStatus.HpChanged -= HandleHpChanged;
        _playerStatus.MpChanged -= HandleMpChanged;
        _playerStatus.BlockChanged -= HandleBlockChanged;
        _playerStatus.Damaged -= HandleDamaged;
        _playerStatus.Died -= HandleDied;
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;

        if (keyboard == null)
        {
            return;
        }

        if (keyboard.digit1Key.wasPressedThisFrame)
        {
            _playerStatus.ResetStatus();
            _playerAnimation.PlayBattleStart();
        }

        if (keyboard.digit2Key.wasPressedThisFrame)
        {
            _playerAnimation.PlayAttack();
        }

        if (keyboard.digit3Key.wasPressedThisFrame)
        {
            _playerStatus.AddBlock(_block);
        }

        if (keyboard.digit4Key.wasPressedThisFrame)
        {
            _playerStatus.TakeDamage(_damage);
        }

        if (keyboard.digit5Key.wasPressedThisFrame)
        {
            _playerAnimation.PlayVictory();
        }
    }

    private void HandleBattleStartFinished()
    {
        Debug.Log("전투 시작 모션 끝, 첫 턴 시작 가능");
    }

    private void HandleHpChanged(int currentHp, int maxHp)
    {
        Debug.Log("HP: " + currentHp + " / " + maxHp);
    }

    private void HandleMpChanged(int currentMp, int maxMp)
    {
        Debug.Log("MP: " + currentMp + " / " + maxMp);
    }

    private void HandleBlockChanged(int currentBlock)
    {
        Debug.Log("방어도: " + currentBlock);
    }

    private void HandleDamaged(int blockedAmount, int hpDamage)
    {
        Debug.Log("피격! 막은 양: " + blockedAmount + ", HP 피해: " + hpDamage);
    }

    private void HandleDied()
    {
        Debug.Log("플레이어 사망");
    }
}
