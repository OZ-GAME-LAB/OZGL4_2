using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

public sealed class BattlePanel : MonoBehaviour
{
    [SerializeField] private PlayerStatus player;
    [SerializeField, Min(1)] private int enemyHp = 30, attack = 5;
    [SerializeField, Min(0)] private int guard = 5, enemyAttack = 12;
    [SerializeField] private OverheadHealthBar playerBar, enemyBar;
    [SerializeField] private Button attackButton, defendButton, endTurnButton;
    [SerializeField] private GameObject resultPanel;
    [SerializeField] private TMP_Text resultText;
    [SerializeField] private UnityEvent won, lost;

    private TurnBattle battle;

    // 12/18 신영준 추가 · 플레이어를 실행 중에 생성하므로 생성하는 쪽(PlayerSpawner)이 Awake 전에 넘김
    public void InitPlayer(PlayerStatus playerStatus)
    {
        player = playerStatus;
    }

    public void Begin()
    {
        battle = new TurnBattle(player, enemyHp, attack, guard, enemyAttack);
        Refresh();
    }

    public void Attack()
    {
        battle.Attack();
        Refresh();
    }

    public void Defend()
    {
        battle.Defend();
        Refresh();
    }

    public void EndTurn()
    {
        battle.EndTurn();
        Refresh();
    }

    public void Continue()
    {
        if (player.IsDead) lost.Invoke();
        else won.Invoke();
    }

    private void Refresh()
    {
        attackButton.interactable = defendButton.interactable = battle.CanAct;
        endTurnButton.interactable = !battle.Finished;

        playerBar.SetHealth(player.CurrentHp, player.MaxHp);
        playerBar.SetStatus($"MP {player.CurrentMp}/{player.MaxMp}   Block {player.CurrentBlock}");
        enemyBar.SetHealth(battle.EnemyHP, enemyHp);
        enemyBar.SetStatus(battle.Finished ? "" : $"Next: Attack {battle.PendingDamage}");

        resultPanel.SetActive(battle.Finished);
        if (battle.Finished)
            resultText.text = player.IsDead ? "Defeat" : "Victory";
    }
}
