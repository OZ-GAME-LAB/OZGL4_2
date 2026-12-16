using System;
using System.Collections.Generic;
using OZGL4.BattleCore;
using OZGL4.Monsters;

/// <summary>
/// 몬스터 담당의 MonsterEncounter 를 전투 진행의 적 쪽(IEnemySide)으로 이어 준다.
///
/// - 플레이어 공격 → MonsterEncounter.TryHit (물리/마법 배율, 가드, 반사, 도발 반영)
/// - 적 턴 → BeginEnemyTurn → Next / Impact 를 행동마다 반복
/// - 플레이어 턴 시작 → AfterPlayerRefill (마나 감소 적용)
///
/// HP의 주인은 MonsterUnit(몬스터 쪽)이다. 그래서 이 모드에서는 BattleStage 가 피해를 따로 복사하지 않는다.
/// 몬스터 데이터(ID, 행동 시트)가 완전하지 않으면 TryCreate 가 false 를 돌려주고, 호출자는 SimpleEnemySide 를 쓴다.
/// </summary>
public sealed class EncounterEnemySide : IEnemySide
{
    private readonly MonsterEncounter encounter;
    private readonly List<MonsterUnit> units;   // slot 순서 = MonsterEncounter 안의 순서
    private readonly PlayerStatus player;
    private bool firstTurn = true;              // 첫 플레이어 턴은 적 턴 뒤가 아니므로 AfterPlayerRefill 을 부르지 않는다

    public event Action<string> Log;

    private EncounterEnemySide(MonsterEncounter encounter, List<MonsterUnit> units, PlayerStatus player)
    {
        this.encounter = encounter;
        this.units = units;
        this.player = player;
        encounter.Log += RelayLog;
    }

    /// <summary>
    /// 스포너가 만든 몬스터로 MonsterEncounter 를 만든다.
    /// 몬스터 ID 가 없거나 시트 데이터가 맞지 않으면 false 와 이유를 돌려준다.
    /// </summary>
    public static bool TryCreate(IReadOnlyList<MonsterSpawner.SpawnedMonster> spawned, DataManager data,
        PlayerStatus player, IPartyGold gold, out EncounterEnemySide side, out string error)
    {
        side = null;
        error = null;

        if (data == null) { error = "DataManager 없음"; return false; }

        var monsters = new List<MonsterSpawner.SpawnedMonster>();
        var units = new List<MonsterUnit>();
        foreach (var monster in spawned)
        {
            if (monster.Unit == null) continue;
            if (monster.MonsterId <= 0) { error = $"{monster.Unit.name} 에 몬스터 ID 가 없음"; return false; }
            monsters.Add(monster);
            units.Add(monster.Unit);
        }
        if (monsters.Count == 0) { error = "생성된 몬스터 없음"; return false; }

        try
        {
            var encounter = new MonsterEncounter(monsters, data, player, gold);
            side = new EncounterEnemySide(encounter, units, player);
            return true;
        }
        catch (Exception e)
        {
            // MonsterEncounter 는 데이터가 맞지 않으면 생성 중에 예외를 던진다
            error = e.Message;
            return false;
        }
    }

    public int GetHp(int slot) => slot >= 0 && slot < units.Count && units[slot] ? units[slot].CurrentHp : 0;

    public int ForcedTarget => encounter.ForcedTarget;

    public int PendingDamage => encounter.PendingDamage;

    public string GetIntent(int slot)
    {
        if (slot < 0 || slot >= units.Count || !units[slot] || units[slot].IsDead) return "";

        var step = encounter.Preview(slot);
        if (step == null) return "?";

        string name = string.IsNullOrEmpty(step.Action.displayName) ? step.Action.key.ToString() : step.Action.displayName;
        return step.Strike ? $"{name} {encounter.PreviewDamage(slot)}" : name;
    }

    public int Hit(int slot, int damage)
    {
        // 공격 버튼은 물리 공격으로 처리한다 (아이템 효과가 붙으면 magic 여부를 받는다)
        return encounter.TryHit(slot, damage, false, out int applied) ? applied : 0;
    }

    public bool NotifyPlayerAction() => encounter.NotifyItemUsed();

    public void BeginEnemyTurn(bool usedGuard) => encounter.BeginEnemyTurn(usedGuard);

    public bool TryPlayNext(out EnemyTurnStep step)
    {
        step = default;
        var ticket = encounter.Next();
        if (ticket == null) return false;

        int slot = units.IndexOf(ticket.Actor.Unit);
        string name = string.IsNullOrEmpty(ticket.Action.displayName) ? ticket.Action.key.ToString() : ticket.Action.displayName;
        int before = player.CurrentHp;
        encounter.Impact(ticket);
        step = new EnemyTurnStep(slot, name, before - player.CurrentHp);
        return true;
    }

    public void OnPlayerTurnStarted()
    {
        if (firstTurn)
        {
            firstTurn = false;
            return;
        }
        encounter.AfterPlayerRefill();
    }

    public void Dispose()
    {
        encounter.Log -= RelayLog;
        encounter.Dispose();
    }

    private void RelayLog(string message) => Log?.Invoke(message);
}
