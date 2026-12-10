using System;

public sealed class TurnBattle
{
    public int PlayerHP { get; private set; }
    public int EnemyHP { get; private set; }
    public int Mana { get; private set; }
    public int Round { get; private set; } = 1;
    public int Shield { get; private set; }
    public int PendingDamage => enemyAttack - Shield;
    public bool CanAct => !Finished && Mana > 0;
    public bool Finished => PlayerHP == 0 || EnemyHP == 0;
    public string Message { get; private set; } = "Choose an action.";
    readonly int maxMana, attack, guard, enemyAttack;

    public TurnBattle(int hp, int enemyHP, int mana, int attack, int guard, int enemyAttack)
    {
        PlayerHP = Math.Max(1, hp);
        EnemyHP = Math.Max(1, enemyHP);
        Mana = maxMana = Math.Max(1, mana);
        this.attack = Math.Max(1, attack);
        this.guard = Math.Max(0, guard);
        this.enemyAttack = Math.Max(0, enemyAttack);
    }

    public void Attack()
    {
        if (!CanAct) return;
        int damage = Math.Min(EnemyHP, attack);
        EnemyHP -= damage;
        Message = "Attack dealt " + damage + ".";
        Mana--;
    }

    public void Defend()
    {
        if (!CanAct) return;
        Shield += Math.Min(guard, enemyAttack - Shield);
        Message = "Guard raised to " + Shield + ".";
        Mana--;
    }

    public void EndTurn()
    {
        if (Finished) return;
        int damage = Math.Min(PlayerHP, PendingDamage);
        PlayerHP -= damage;
        Shield = 0;
        Message = "Enemy dealt " + damage + ".";
        if (Finished) return;
        Round++;
        Mana = maxMana;
    }
}
