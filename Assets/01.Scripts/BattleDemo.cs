using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class BattleDemo : MonoBehaviour
{
    [SerializeField, Min(1)] int playerHP = 30, enemyHP = 40, maxMana = 3, attack = 5;
    [SerializeField, Min(0)] int guard = 8, enemyAttack = 16;
    [SerializeField] OverheadHealthBar playerBar, enemyBar;
    [SerializeField] Button attackButton, turnEndButton, restartButton;
    [SerializeField] TMP_Text restartText;

    public TurnBattle Battle { get; private set; }

    void Awake() => Restart();

    public void Restart()
    {
        Battle = new TurnBattle(playerHP, enemyHP, maxMana, attack, guard, enemyAttack);
        Refresh();
    }

    public void Attack()
    {
        Battle.Attack();
        Refresh();
    }

    public void Defend()
    {
        Battle.Defend();
        Refresh();
    }

    public void EndTurn()
    {
        Battle.EndTurn();
        Refresh();
    }

    void Refresh()
    {
        attackButton.interactable = Battle.CanAct;
        turnEndButton.interactable = !Battle.Finished;
        playerBar.Set(Battle.PlayerHP, playerHP, $"Mana  {Battle.Mana} / {maxMana}");
        enemyBar.Set(Battle.EnemyHP, enemyHP, Battle.Finished ? "Battle over" : $"Next: Attack  {Battle.PendingDamage}");
        restartButton.gameObject.SetActive(Battle.Finished);
        if (Battle.Finished)
            restartText.text = Battle.EnemyHP == 0 ? "Victory / Restart" : "Defeat / Restart";
    }
}
