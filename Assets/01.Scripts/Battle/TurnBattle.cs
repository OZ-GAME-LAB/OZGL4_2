using System;
using System.Collections.Generic;
using OZGL4.Monsters;

/// <summary>
/// 플레이어 한 명과 적의 턴 진행을 계산한다.
/// 적은 두 가지 방식 중 하나로 정한다.
/// - 숫자 HP 하나로 된 가상의 적 (enemyHP, enemyAttack 생성자)
/// - 씬에 생성된 몬스터들 (MonsterUnit 목록 생성자). 공격은 살아 있는 첫 몬스터에게 들어가고,
///   턴 종료 시 살아 있는 몬스터들의 공격력 합만큼 플레이어가 피해를 받는다.
/// </summary>
public sealed class TurnBattle
{
    private readonly PlayerStatus player;
    private readonly int attack, guard, enemyAttack;
    private readonly List<MonsterUnit> monsters; // null 이면 숫자 HP 하나로 된 적을 쓴다
    private int singleEnemyHp;

    /// <summary>적 전체의 남은 HP. 몬스터를 쓰면 살아 있는 몬스터 HP의 합.</summary>
    public int EnemyHP
    {
        get
        {
            if (monsters == null) return singleEnemyHp;
            int sum = 0;
            foreach (var monster in monsters) sum += monster.CurrentHp;
            return sum;
        }
    }

    /// <summary>적 전체의 최대 HP. 몬스터를 쓰면 몬스터 최대 HP의 합.</summary>
    public int EnemyMaxHP { get; }

    public int Round { get; private set; }

    /// <summary>이번 턴을 끝내면 플레이어가 받을 피해 (방어도 반영).</summary>
    public int PendingDamage => Math.Max(0, IncomingDamage - player.CurrentBlock);

    public bool Finished => player.IsDead || EnemyHP == 0;
    public bool CanAct => !Finished && player.CanUseMp(1);

    /// <summary>공격 버튼이 다음에 때릴 몬스터. 몬스터를 쓰지 않거나 모두 쓰러졌으면 null.</summary>
    public MonsterUnit CurrentTarget => monsters?.Find(m => !m.IsDead);

    // 턴 종료 시 적이 주는 피해. 몬스터를 쓰면 살아 있는 몬스터들의 공격력 합.
    private int IncomingDamage
    {
        get
        {
            if (monsters == null) return enemyAttack;
            int sum = 0;
            foreach (var monster in monsters)
                if (!monster.IsDead) sum += monster.AttackDamage;
            return sum;
        }
    }

    /// <summary>숫자 HP 하나로 된 적과 싸운다.</summary>
    public TurnBattle(PlayerStatus player, int enemyHP, int attack, int guard, int enemyAttack)
    {
        this.player = player;
        singleEnemyHp = Math.Max(1, enemyHP);
        EnemyMaxHP = singleEnemyHp;
        this.attack = Math.Max(1, attack);
        this.guard = Math.Max(0, guard);
        this.enemyAttack = Math.Max(0, enemyAttack);
        StartPlayerTurn();
    }

    /// <summary>씬에 생성된 몬스터들과 싸운다. 비어 있지 않은 목록을 넘겨야 한다.</summary>
    public TurnBattle(PlayerStatus player, IEnumerable<MonsterUnit> monsters, int attack, int guard)
    {
        this.player = player;
        this.monsters = new List<MonsterUnit>(monsters);
        foreach (var monster in this.monsters) EnemyMaxHP += monster.MaxHp;
        this.attack = Math.Max(1, attack);
        this.guard = Math.Max(0, guard);
        StartPlayerTurn();
    }

    private void StartPlayerTurn()
    {
        if (Finished) return;

        Round++;
        player.RefillMp();
        player.ResetBlock();
    }

    /// <summary>MP 1을 써서 적을 공격한다. 몬스터를 쓰면 살아 있는 첫 몬스터에게 피해를 준다.</summary>
    public void Attack()
    {
        if (!CanAct) return;

        player.UseMp(1);
        if (monsters == null)
            singleEnemyHp = Math.Max(0, singleEnemyHp - attack);
        else
            CurrentTarget?.TakeDamage(attack);
    }

    /// <summary>MP 1을 써서 방어도를 얻는다.</summary>
    public void Defend()
    {
        if (!CanAct) return;

        player.UseMp(1);
        player.AddBlock(guard);
    }

    /// <summary>턴을 끝낸다. 적이 공격한 뒤 다음 플레이어 턴을 시작한다.</summary>
    public void EndTurn()
    {
        if (Finished) return;

        player.TakeDamage(IncomingDamage);
        StartPlayerTurn();
    }
}
