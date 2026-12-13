using System;

public sealed class TurnBattle
{
    private readonly PlayerStatus player;
    private readonly int attack, guard, enemyAttack;

    public int EnemyHP { get; private set; }
    public int Round { get; private set; }
    public int PendingDamage => Math.Max(0, enemyAttack - player.CurrentBlock);
    public bool Finished => player.IsDead || EnemyHP == 0;
    public bool CanAct => !Finished && player.CanUseMp(1);

    public TurnBattle(PlayerStatus player, int enemyHP, int attack, int guard, int enemyAttack)
    {
        this.player = player;
        EnemyHP = Math.Max(1, enemyHP);
        this.attack = Math.Max(1, attack);
        this.guard = Math.Max(0, guard);
        this.enemyAttack = Math.Max(0, enemyAttack);
        StartPlayerTurn();
    }

    private void StartPlayerTurn()
    {
        if (Finished) return;

        Round++;
        player.RefillMp();
        player.ResetBlock();
    }

    public void Attack()
    {
        if (!CanAct) return;

        player.UseMp(1);
        EnemyHP = Math.Max(0, EnemyHP - attack);
    }

    public void Defend()
    {
        if (!CanAct) return;

        player.UseMp(1);
        player.AddBlock(guard);
    }

    public void EndTurn()
    {
        if (Finished) return;

        player.TakeDamage(enemyAttack);
        StartPlayerTurn();
    }
}
