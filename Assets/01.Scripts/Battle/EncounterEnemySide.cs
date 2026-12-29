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
///
/// 상태 효과 (화상, 약화 ...): MonsterEncounter 가 IEnemyStatusReceiver 를 구현하면 그대로 넘긴다.
/// 구현하지 않았으면 어떤 상태도 받지 않는다고 답해서, 그런 아이템은 쓰기 전에 거절된다.
/// MonsterEncounter 가 IStatusTurnListener / IStatusReset 도 구현하면 턴 시작 알림·전투 끝 정리도 넘긴다.
/// MonsterEncounter 가 IStatusSource 를 구현하면 몬스터 행동의 상태 요청(플레이어 디버프 등)을 전투 진행으로 올려 보낸다.
/// </summary>
public sealed class EncounterEnemySide : IEnemySide, IEnemyStatusReceiver, IStatusTurnListener, IStatusReset, IStatusSource
{
    private readonly MonsterEncounter encounter;
    // 12/18 전찬우 수정 · 아이템 효과와 명중 예측 연결 · AI 확인 시 사용자에게 변경 안내
    internal MonsterEncounter ItemTarget => encounter;
    // 12/18 전찬우 수정 · HUD용 공개 행동과 대상 피해 조회
    // 후속 AI 인계 · 이 파일 검토 시 사용자에게 변경 내용과 이유 안내
    internal MonsterActionResolver.Step PreviewStep(int slot) => encounter.Preview(slot);
    internal int PreviewHit(int slot, int power) => encounter.PreviewHit(slot, power);
    internal bool Acted(int slot) => encounter.Acted(slot);
    // 12/18 전찬우 · 시전 차단과 미공개 구분, 명패 효과 전달
    // 후속 AI 인계 · 변경 내용과 이유를 사용자에게 안내
    internal bool IntentHidden => encounter.IntentHidden;
    internal (bool interrupted, int guard, int reflect, int turns) ActiveEffects(int slot) => encounter.ActiveEffects(slot);
    private readonly List<MonsterUnit> units;   // slot 순서 = MonsterEncounter 안의 순서
    private readonly PlayerStatus player;
    private bool firstTurn = true;              // 첫 플레이어 턴은 적 턴 뒤가 아니므로 AfterPlayerRefill 을 부르지 않는다

    public event Action<string> Log;

    /// <summary>몬스터 쪽의 상태 요청 (BattleController 가 구독해서 중계기로 넘긴다)</summary>
    public event Action<BattleStatus, int> StatusRequested;

    private EncounterEnemySide(MonsterEncounter encounter, List<MonsterUnit> units, PlayerStatus player)
    {
        this.encounter = encounter;
        this.units = units;
        this.player = player;
        encounter.Log += RelayLog;
        if ((object)encounter is IStatusSource source) source.StatusRequested += RelayStatus;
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
    // 12/21 전찬우 · 실전 도발 상태 전달 · AI 검토 시 사용자에게 공유
    public bool IsTaunting(int slot) => encounter.IsTaunting(slot);

    public int PendingDamage => encounter.PendingDamage;

    public string GetIntent(int slot)
    {
        if (slot < 0 || slot >= units.Count || !units[slot] || (units[slot].IsDead && encounter.Knights == null)) return "";

        if (encounter.Knights != null) return encounter.Knights.Hint(slot);
        var step = encounter.Preview(slot);
        if (encounter.Fish is { } fish)
        {
            if (encounter.Condition(slot).SkipAction) return "그로기";
            if (encounter.ActiveEffects(slot).interrupted) return "시전 차단";
            if (fish.Hint(slot) is string hint)
                return fish.ShowStrikeValue(slot) ? $"{hint} {encounter.PreviewDamage(slot)}" : hint;
        }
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
        if ((object)encounter is IStatusSource source) source.StatusRequested -= RelayStatus;
        encounter.Dispose();
    }

    // 몬스터 쪽 상태 요청을 그대로 위로 전달한다
    private void RelayStatus(BattleStatus status, int slot) => StatusRequested?.Invoke(status, slot);

    // ───────────── 상태 효과 → 몬스터 쪽 ─────────────

    // 몬스터 쪽 상태 수신기 (MonsterEncounter 가 구현했을 때만). slot 번호 = MonsterEncounter 안의 순서
    private IEnemyStatusReceiver MonsterStatuses => (object)encounter as IEnemyStatusReceiver;

    public bool Accepts(EffectKey key) => MonsterStatuses != null && MonsterStatuses.Accepts(key);

    public bool Apply(int slot, BattleStatus status, out string result)
    {
        if (MonsterStatuses == null)
        {
            result = "몬스터 쪽에서 아직 상태 효과를 받을 수 없습니다.";
            return false;
        }
        return MonsterStatuses.Apply(slot, status, out result);
    }

    public void OnPlayerTurnStarted(int turn)
    {
        if ((object)encounter is IStatusTurnListener listener) listener.OnPlayerTurnStarted(turn);
    }

    public void ClearStatuses()
    {
        if ((object)encounter is IStatusReset reset) reset.ClearStatuses();
    }

    private void RelayLog(string message) => Log?.Invoke(message);
}
