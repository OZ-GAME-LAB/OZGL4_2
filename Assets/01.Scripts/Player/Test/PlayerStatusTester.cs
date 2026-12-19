using UnityEngine;

public class PlayerStatusTester : MonoBehaviour
{
    [SerializeField] private PlayerStatus _playerStatus;

    private void OnEnable()
    {
        _playerStatus.HpChanged += HandleHpChanged;
        _playerStatus.MpChanged += HandleMpChanged;
        _playerStatus.Died += HandleDied;
    }

    private void OnDisable()
    {
        _playerStatus.HpChanged -= HandleHpChanged;
        _playerStatus.MpChanged -= HandleMpChanged;
        _playerStatus.Died -= HandleDied;
    }

    [ContextMenu("Damage 10")]
    private void TestDamage()
    {
        _playerStatus.TakeDamage(10);
    }

    [ContextMenu("Heal 10")]
    private void TestHeal()
    {
        _playerStatus.Heal(10);
    }

    [ContextMenu("Use Mp 1")]
    private void TestUseMp()
    {
        _playerStatus.UseMp(1);
    }

    [ContextMenu("Refill Mp")]
    private void TestRefillMp()
    {
        _playerStatus.RefillMp();
    }

    private void HandleHpChanged(int currentHp, int maxHp)
    {
        Debug.Log("HP: " + currentHp + " / " + maxHp);
    }

    private void HandleMpChanged(int currentMp, int maxMp)
    {
        Debug.Log("MP: " + currentMp + " / " + maxMp);
    }

    private void HandleDied()
    {
        Debug.Log("플레이어 사망");
    }
}
