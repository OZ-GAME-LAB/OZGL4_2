using TMPro;
using UnityEngine;

public sealed class MapPanel : MonoBehaviour
{
    [SerializeField] private PlayerStatus player;
    [SerializeField] private TMP_Text hpText, messageText;
    [SerializeField, Min(0)] private int campHeal = 30, eventAmount = 15;

    // 12/18 신영준 추가 · 플레이어를 실행 중에 생성하므로 생성하는 쪽(PlayerSpawner)이 Awake 전에 넘김
    public void InitPlayer(PlayerStatus playerStatus)
    {
        player = playerStatus;

    }

    private void OnEnable()
    {
        messageText.text = "Where to next?";
        RefreshHp();
    }

    public void Camp()
    {
        player.Heal(campHeal);
        messageText.text = $"Rested at camp. HP +{campHeal}";
        RefreshHp();
    }

    public void RandomEvent()
    {
        if (Random.value < 0.5f)
        {
            player.Heal(eventAmount);
            messageText.text = $"Found a spring. HP +{eventAmount}";
        }
        else
        {
            // 맵 이벤트로는 사망하지 않게 최소 1은 남긴다.
            int damage = Mathf.Min(eventAmount, player.CurrentHp - 1);
            player.TakeDamage(damage);
            messageText.text = $"Stepped on a trap. HP -{damage}";
        }
        RefreshHp();
    }

    private void RefreshHp()
    {
        hpText.text = $"HP {player.CurrentHp} / {player.MaxHp}";
    }
}
