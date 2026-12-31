using System.Collections.Generic;
using OZGL4.BattleCore;
using OZGL4.Monsters;

/// <summary>
/// 전투 3D 무대. 몬스터 오브젝트·머리 위 체력바를 맡는다 (MonsterSpawner 사용).
///
/// - Build: 몬스터를 생성하고, 전투 진행에 넘길 적 목록(EnemySpec)을 slot 순서로 만든다.
/// - Bind: 전투 진행의 이벤트를 듣고 보여 주기만 한다 (피격·회복 → 체력바 갱신, 사망 → 숨김).
///   적 쪽이 단순 규칙(SimpleEnemySide)이면 HP는 진행 쪽에 있으므로 MonsterUnit 에 같은 피해를 복사하고,
///   MonsterEncounter 를 쓰면 MonsterUnit 이 HP의 주인이므로 복사하지 않는다.
/// </summary>
public sealed class BattleStage
{
    private readonly MonsterSpawner spawner;                                       // 없으면 무대 없이 숫자만으로 전투
    private readonly Dictionary<int, MonsterUnit> unitsBySlot = new Dictionary<int, MonsterUnit>();
    private BattleController bound;
    private bool mirrorDamage; // 진행 쪽 피해를 MonsterUnit 에 복사할지

    public BattleStage(MonsterSpawner spawner) => this.spawner = spawner;

    /// <summary>스포너가 지금 만들어 둔 몬스터 목록 (MonsterEncounter 생성용). 스포너가 없으면 빈 목록</summary>
    public IReadOnlyList<MonsterSpawner.SpawnedMonster> Spawned =>
        spawner != null ? spawner.Spawned : System.Array.Empty<MonsterSpawner.SpawnedMonster>();

    /// <summary>slot 의 몬스터 오브젝트 (연출용). 없으면 null</summary>
    public MonsterUnit GetUnit(int slot) => unitsBySlot.TryGetValue(slot, out var unit) ? unit :
        bound?.IsCompanion(slot) == true ? bound.Encounter?.UnitAt(slot) : null;

    /// <summary>스포너 Inspector 설정(Group Id / Monster Ids)대로 몬스터를 만든다.</summary>
    public List<EnemySpec> BuildDefault()
    {
        if (spawner == null) return new List<EnemySpec>();
        spawner.Spawn();
        return CollectSpecs();
    }

    /// <summary>
    /// round 층의 grade 등급 무리를 만든다.
    /// 순서: 층 + 등급에 맞는 무리 → 등급 상관없이 그 층 무리 → 스포너 Inspector 기본 무리
    /// </summary>
    public List<EnemySpec> BuildFor(int round, MonsterGrade grade)
    {
        if (spawner == null) return new List<EnemySpec>();

        bool spawned = spawner.SpawnForRound(round, grade) || spawner.SpawnForRound(round);
        if (!spawned)
        {
            UnityEngine.Debug.LogWarning($"[BattleStage] {round}층 {grade} 무리가 없어 스포너 기본 무리로 전투합니다.", spawner);
            spawner.Spawn();
        }
        return CollectSpecs();
    }

    /// <summary>
    /// 몬스터 무리 ID 로 정해진 무리를 만든다 (투기장처럼 등급별 무리를 미리 골라 둔 경우).
    /// 그 무리를 만들 수 없으면 스포너 Inspector 기본 무리로 대신한다.
    /// </summary>
    public List<EnemySpec> BuildGroup(int groupId)
    {
        if (spawner == null) return new List<EnemySpec>();

        if (!spawner.SpawnGroup(groupId))
        {
            UnityEngine.Debug.LogWarning($"[BattleStage] 무리 {groupId} 를 만들 수 없어 스포너 기본 무리로 전투합니다.", spawner);
            spawner.Spawn();
        }
        return CollectSpecs();
    }

    /// <summary>
    /// 전투 진행의 이벤트를 구독한다. 이전 전투 구독은 풀린다.
    /// mirrorDamage = true 면 받은 피해를 MonsterUnit 에도 넣는다 (HP 주인이 진행 쪽일 때).
    /// </summary>
    public void Bind(BattleController controller, bool mirrorDamage)
    {
        Unbind();
        bound = controller;
        this.mirrorDamage = mirrorDamage;
        bound.EnemyDamaged += OnEnemyDamaged;
        bound.EnemyDied += OnEnemyDied;
        bound.Changed += OnChanged;
    }

    /// <summary>전투 진행 구독을 푼다.</summary>
    public void Unbind()
    {
        if (bound == null) return;
        bound.EnemyDamaged -= OnEnemyDamaged;
        bound.EnemyDied -= OnEnemyDied;
        bound.Changed -= OnChanged;
        bound = null;
    }

    /// <summary>무대의 몬스터 오브젝트와 체력바를 모두 지운다 (전투를 마치고 다른 화면으로 넘어갈 때).</summary>
    public void Clear()
    {
        unitsBySlot.Clear();
        if (spawner != null) spawner.Clear();
    }

    // 생성된 몬스터를 slot 순서대로 EnemySpec 으로 바꾼다. HP·공격력은 스포너가 데이터로 초기화한 값.
    internal List<EnemySpec> BuildFormation(MonsterFormationSet.Member[] members)
    {
        if (!spawner) throw new System.InvalidOperationException("몬스터 스포너 누락");
        spawner.SpawnFormation(members);
        var result = CollectSpecs();
        if (result.Count != members.Length) throw new System.InvalidOperationException("몬스터 배치가 완전하지 않습니다.");
        return result;
    }

    internal List<EnemySpec> CollectSpecs()
    {
        unitsBySlot.Clear();
        var specs = new List<EnemySpec>();
        foreach (var monster in spawner.Spawned)
        {
            if (monster.Unit == null) continue;

            int slot = specs.Count;
            unitsBySlot[slot] = monster.Unit;
            string name = monster.Instance != null ? monster.Instance.name : $"Enemy {slot + 1}";
            specs.Add(new EnemySpec(slot, monster.MonsterId, name, monster.Unit.MaxHp, monster.Unit.AttackDamage));
        }
        return specs;
    }

    // 피격: (복사 모드면) MonsterUnit 에 같은 피해를 반영하고 체력바를 다시 그린다.
    private void OnEnemyDamaged(int slot, int damage, int hp)
    {
        if (spawner == null) return;
        MonsterUnit unit = GetUnit(slot);
        if (mirrorDamage && unit != null && damage > 0) unit.TakeDamage(damage);
        spawner.RefreshHealthBars();
    }

    // 상태 변화 (적 턴의 회복 등): 체력바를 다시 그린다.
    private void OnChanged()
    {
        if (spawner != null) spawner.RefreshHealthBars();
    }

    // 사망: 스포너가 쓰러진 몬스터와 체력바를 숨긴다.
    private void OnEnemyDied(int slot)
    {
        if (spawner != null) spawner.RefreshHealthBars();
    }
}
