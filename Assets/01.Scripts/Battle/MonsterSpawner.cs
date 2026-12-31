using System.Collections.Generic;
using OZGL4.Monsters;
using OZGL4.Monsters.Knights;
using UnityEngine;

/// <summary>
/// 전투가 시작될 때 씬에 미리 놓아 둔 스폰 지점(Point1~3 등)에 몬스터 프리팹을 생성한다.
/// 몬스터마다 체력바 프리팹도 하나씩 생성해서 머리 위에 붙인다.
/// MonsterSpawn 오브젝트에 붙이고, BattleDemo 의 Monster Spawner 칸에 연결하면
/// BattleDemo.Begin() 이 불릴 때마다 이전 몬스터를 지우고 새로 생성한다.
/// Group Id 를 넣으면 시트 MonsterGroup 탭의 그 무리(slot1~3 → Point1~3)대로 몬스터 ID 를 정한다.
/// 진행 라운드에 맞춰 고를 때는 SpawnForRound(라운드) 를 부른다.
/// </summary>
[DisallowMultipleComponent]
public sealed class MonsterSpawner : MonoBehaviour
{
    /// <summary>프리팹 목록에서 지점마다 몬스터를 고르는 방식.</summary>
    public enum PickOrder
    {
        InOrder, // 목록 순서대로. 전투를 다시 시작하면 이어서 다음 프리팹부터 고른다.
        Random   // 지점마다 목록에서 무작위로 고른다.
    }

    /// <summary>생성된 몬스터 한 마리의 정보.</summary>
    public readonly struct SpawnedMonster
    {
        public readonly GameObject Instance;        // 씬에 생성된 몬스터 오브젝트
        public readonly MonsterUnit Unit;           // 전투 HP를 가진 컴포넌트. 프리팹에 없으면 생성 시 자동으로 붙인다
        public readonly int MonsterId;              // 데이터 몬스터 ID. 지정하지 않았으면 0
        public readonly OverheadHealthBar HealthBar; // 이 몬스터를 따라가는 체력바. 프리팹이 없으면 null

        internal readonly MonsterRecord? Record;

        public SpawnedMonster(GameObject instance, MonsterUnit unit, int monsterId, OverheadHealthBar healthBar)
            : this(instance, unit, monsterId, healthBar, null) { }

        internal SpawnedMonster(GameObject instance, MonsterUnit unit, int monsterId, OverheadHealthBar healthBar, MonsterRecord? record)
        {
            Record = record;
            Instance = instance;
            Unit = unit;
            MonsterId = monsterId;
            HealthBar = healthBar;
        }
    }

    [Header("스폰 지점")]
    [Tooltip("몬스터를 놓을 위치. 비워 두면 이 오브젝트의 자식(Point1, Point2 ...)을 순서대로 쓴다")]
    [SerializeField] private Transform[] points;
    // 12/18 전찬우 수정 · 1~2인 대형 전용 지점, 미지정 시 기존 순서
    // 후속 AI 인계 · 이 파일 검토 시 사용자에게 변경 내용과 이유 안내
    [SerializeField] private Transform singlePoint;
    [SerializeField] private Transform[] pairPoints;

    [Header("생성할 프리팹")]
    [Tooltip("테스트용 몬스터 프리팹 목록 (02.Prefabs/Monster, 02.Prefabs/MonsterTest)")]
    [SerializeField] private List<GameObject> prefabs = new List<GameObject>();
    [SerializeField] private PickOrder pickOrder = PickOrder.InOrder;
    [Tooltip("몬스터 ID → 프리팹 표 (04.Material/Monster/MonsterPrefabCatalog). 몬스터 ID 가 있으면 이 표의 프리팹을 먼저 쓰고, 표에 없을 때만 위 목록에서 고른다")]
    [SerializeField] private MonsterPrefabCatalog prefabCatalog;

    [Header("데이터 연결 (선택)")]
    [Tooltip("생성할 몬스터 무리 ID (시트 MonsterGroup 탭). 0 이 아니면 아래 Monster Ids 대신 이 무리를 쓰고, 무리에 있는 수만큼만 생성한다")]
    [SerializeField, Min(0)] private int groupId;
    [Tooltip("지점 순서대로 적용할 몬스터 ID. Group Id 가 0 일 때만 쓴다. 0 이거나 비어 있으면 프리팹에 적힌 HP/공격력을 그대로 쓴다")]
    [SerializeField] private int[] monsterIds;

    [Header("체력바")]
    [Tooltip("몬스터마다 생성할 체력바 프리팹 (02.Prefabs/HealthBar/HealthBar)")]
    [SerializeField] private OverheadHealthBar healthBarPrefab;
    [Tooltip("체력바를 넣을 World Space 캔버스 (씬의 WorldCanvas)")]
    [SerializeField] private Transform healthBarParent;
    [Tooltip("체력바가 바라볼 카메라. 비우면 Main Camera")]
    [SerializeField] private Camera healthBarCamera;
    [Tooltip("몬스터 발밑에서 체력바까지의 높이")]
    [SerializeField, Min(0f)] private float healthBarHeight = 1.3f;

    private readonly List<SpawnedMonster> spawned = new List<SpawnedMonster>();
    private int nextIndex; // InOrder 방식에서 다음에 고를 프리팹 위치

    /// <summary>마지막으로 생성한 무리 ID. 무리 없이 생성했으면 0.</summary>
    public int CurrentGroupId { get; private set; }

    /// <summary>지금 씬에 생성되어 있는 몬스터 목록.</summary>
    public IReadOnlyList<SpawnedMonster> Spawned => spawned;

    /// <summary>생성된 몬스터 중 MonsterUnit 이 있는 것만 모은 목록. 전투 계산(TurnBattle)에 넘긴다.</summary>
    public List<MonsterUnit> GetUnits()
    {
        var units = new List<MonsterUnit>();
        foreach (var monster in spawned)
            if (monster.Unit != null) units.Add(monster.Unit);
        return units;
    }

    /// <summary>
    /// 이전 몬스터를 지우고 새로 생성한다.
    /// Group Id 가 있으면 그 무리대로, 없으면 Monster Ids 로 모든 스폰 지점에 하나씩 생성한다.
    /// </summary>
    public void Spawn()
    {
        if (groupId > 0)
        {
            SpawnGroup(groupId);
            return;
        }
        CurrentGroupId = 0;
        SpawnIds(monsterIds, false);
    }

    /// <summary>
    /// 무리 ID 로 생성한다. slot1~3 의 몬스터가 Point1~3 에 순서대로 나오고, 무리에 있는 수만큼만 생성한다.
    /// 무리를 찾지 못하면 아무것도 생성하지 않고 false.
    /// </summary>
    public bool SpawnGroup(int id)
    {
        if (DataManager.Instance == null || !DataManager.Instance.TryGetMonsterGroup(id, out MonsterGroupRecord group))
        {
            Clear();
            Debug.LogWarning($"[MonsterSpawner] 몬스터 무리 ID {id} 를 찾지 못했습니다. DataManager 와 시트 MonsterGroup 탭을 확인하세요.", this);
            return false;
        }
        CurrentGroupId = id;
        SpawnIds(group.MonsterIds, true);
        return true;
    }

    /// <summary>
    /// 등급(일반/엘리트/중간보스/최종보스)에 맞는 무리 중 하나를 같은 확률로 골라 생성한다.
    /// 맵에서 전투 칸 종류에 맞춰 부를 때 쓴다. 해당 등급 무리가 없으면 false.
    /// </summary>
    public bool SpawnRandomGroup(MonsterGrade grade)
    {
        if (DataManager.Instance == null || !DataManager.Instance.TryPickMonsterGroup(grade, out MonsterGroupRecord group))
        {
            Clear();
            Debug.LogWarning($"[MonsterSpawner] {grade} 등급 몬스터 무리가 없습니다. 시트 MonsterGroup 탭을 확인하세요.", this);
            return false;
        }
        return SpawnGroup(group.id);
    }

    /// <summary>
    /// round 라운드에 맞는 무리를 시트 MonsterGroup 탭의 minRound ~ maxRound 에 맞는 무리 중 같은 확률로 하나 골라 생성한다.
    /// 그 라운드에 보스 무리가 있으면 보스 무리가 나온다 (7 중간보스, 15 최종보스). 맞는 무리가 없으면 false.
    /// </summary>
    public bool SpawnForRound(int round)
    {
        if (DataManager.Instance == null || !DataManager.Instance.TryPickMonsterGroupForRound(round, out MonsterGroupRecord group))
        {
            Clear();
            Debug.LogWarning($"[MonsterSpawner] {round}라운드에 나올 몬스터 무리가 없습니다. 시트 MonsterGroup 탭의 minRound, maxRound 를 확인하세요.", this);
            return false;
        }
        return SpawnGroup(group.id);
    }

    /// <summary>
    /// round 라운드에 맞는 무리 중 grade 등급만 골라 생성한다. (예: 맵의 엘리트 칸)
    /// 맞는 무리가 없으면 false.
    /// </summary>
    public bool SpawnForRound(int round, MonsterGrade grade)
    {
        if (DataManager.Instance == null || !DataManager.Instance.TryPickMonsterGroupForRound(round, grade, out MonsterGroupRecord group))
        {
            Clear();
            Debug.LogWarning($"[MonsterSpawner] {round}라운드에 나올 {grade} 등급 몬스터 무리가 없습니다. 시트 MonsterGroup 탭을 확인하세요.", this);
            return false;
        }
        return SpawnGroup(group.id);
    }

    // 이전 몬스터를 지우고 지점 순서대로 몬스터를 생성한다.
    // onlyListed 가 true 면 ids 에 있는 수만큼만, false 면 모든 지점에 생성한다(ID 가 없는 지점은 프리팹 값 그대로).
    internal void SpawnFormation(MonsterFormationSet.Member[] members)
    {
        if (members == null || members.Length == 0 || members.Length > GetPoints().Length)
            throw new System.InvalidOperationException("선택한 편성의 배치 지점이 부족합니다.");
        CurrentGroupId = 0;
        SpawnIds(System.Array.ConvertAll(members, m => m.record.id), true, formation: members);
    }

#if UNITY_EDITOR
    private Transform practicePoint;
#endif
    private void OnDestroy()
    {
#if UNITY_EDITOR
        if (practicePoint) Destroy(practicePoint.gameObject);
#endif
        foreach (var seat in knightSeats) if (seat) Destroy(seat.gameObject);
    }

    internal void SpawnFormation(int[] ids, EncounterSet.Spawn[] members, bool practice = false)
    {
        var targets = GetPoints();
#if UNITY_EDITOR
        if (practice && targets.Length == 3 && ids.Length == 4)
        {
            // 무대가 각 지점의 월드 위치를 잡는다. 원본 지점 배열과 자식 수는 그대로 둔다.
            if (!practicePoint)
            {
                practicePoint = new GameObject("M06 연습 지점").transform;
                practicePoint.SetParent(transform.parent, false);
            }
            practicePoint.SetPositionAndRotation(targets[2].position, targets[2].rotation);
            System.Array.Resize(ref targets, 4);
            targets[3] = practicePoint;
        }
#endif
        if (members.Length != ids.Length || targets.Length < ids.Length)
            throw new System.InvalidOperationException("멀록 편성 생성 지점 부족");
        CurrentGroupId = 0;
        SpawnIds(ids, true, members, targets);
        if (spawned.Count != ids.Length)
            throw new System.InvalidOperationException("편성 일부 누락");
    }

    // onlyListed가 true면 지정한 수만큼, false면 모든 지점에 생성한다.
    private void SpawnIds(int[] ids, bool onlyListed, EncounterSet.Spawn[] members = null, Transform[] formationPoints = null,
        MonsterFormationSet.Member[] formation = null)
    {
        Clear();

        if (formation == null && members == null && prefabs.Count == 0 && prefabCatalog == null)
        {
            Debug.LogWarning("[MonsterSpawner] 생성할 프리팹이 없습니다. Prefabs 목록이나 Prefab Catalog 를 채워 주세요.", this);
            return;
        }

        Transform[] targets = formationPoints ?? GetPoints();
        int count = targets.Length;
        if (onlyListed)
        {
            int listed = ids != null ? ids.Length : 0;
            if (listed > targets.Length)
                Debug.LogWarning($"[MonsterSpawner] 무리 몬스터 {listed}마리보다 스폰 지점({targets.Length}개)이 적어 앞에서부터 {targets.Length}마리만 생성합니다.", this);
            count = Mathf.Min(listed, targets.Length);
        }

        for (int i = 0; i < count; i++)
        {
            int monsterId = ids != null && i < ids.Length ? ids[i] : 0;
            var member = formation?[i];
            var fish = members?[i];
            GameObject prefab = fish != null ? fish.Prefab : member != null ? member.prefab.gameObject : PrefabFor(monsterId);
            if (prefab == null) continue;

            // 지점의 자식으로 생성해서 지점을 옮기거나 회전하면 몬스터도 같이 따라가게 한다.
            Transform point = targets[i];
            if (count == 1 && singlePoint) point = singlePoint;
            else if (count == 2 && pairPoints is { Length: 2 } && pairPoints[0] && pairPoints[1]) point = pairPoints[i];
            GameObject instance = Instantiate(prefab, point.position, point.rotation, point);
            instance.name = member?.record.displayName ?? $"{prefab.name} ({point.name})";

            // MonsterUnit 이 없는 테스트 프리팹(MonsterCube 등)은 기본 HP/공격력으로 하나 붙여서
            // 다른 몬스터와 똑같이 공격받고 체력바에 HP가 표시되게 한다.
            MonsterUnit unit = instance.GetComponent<MonsterUnit>();
            if (unit == null) unit = instance.AddComponent<MonsterUnit>();
            if (fish != null)
            {
                var row = Dungeon.RunMode.ForEncounter(fish.Record);
                unit.FormationSlot = fish;
                instance.name = row.displayName;
                if (row.id != monsterId || !unit.TryInitialize(row.hp, row.attack))
                {
                    Destroy(instance);
                    throw new System.InvalidOperationException($"편성 {monsterId} 초기화 실패");
                }
            }
            else if (member == null) ApplyData(unit, monsterId);
            else if (!unit.TryInitialize(member.record.hp, member.record.attack))
            {
                Destroy(instance);
                throw new System.InvalidOperationException($"{monsterId} 체력과 공격력을 설정할 수 없습니다.");
            }

            var monster = new SpawnedMonster(instance, unit, monsterId, CreateHealthBar(instance.transform), member?.record);
            spawned.Add(monster);
            RefreshHealthBar(monster);
        }
    }

    /// <summary>생성했던 몬스터와 체력바를 모두 지운다.</summary>
    public void Clear()
    {
        foreach (var monster in spawned)
        {
            if (monster.HealthBar != null) Destroy(monster.HealthBar.gameObject);
            if (monster.Unit && monster.Unit.KnightFight != null)
            {
                monster.Unit.GetComponent<KnightRole>().ReleaseVisual();
                continue; // 기사 개체는 전용 위치 부모와 같이 제거한다.
            }
            if (monster.Instance != null) Destroy(monster.Instance);
        }
        spawned.Clear();
        foreach (var seat in knightSeats) if (seat) Destroy(seat.gameObject);
        knightSeats.Clear();
    }

    /// <summary>모든 몬스터의 체력바를 현재 HP 로 다시 그린다. 몬스터가 피해를 받은 뒤 호출한다.</summary>
    public void RefreshHealthBars()
    {
        foreach (var monster in spawned)
            RefreshHealthBar(monster);
    }

    // 몬스터 하나의 체력바를 현재 HP와 이름으로 갱신한다.
    private static void RefreshHealthBar(SpawnedMonster monster)
    {
        if (monster.HealthBar == null || monster.Unit == null) return;

        // 쓰러진 몬스터는 몬스터와 체력바를 함께 숨긴다.
        if (monster.Unit != null && monster.Unit.IsDead)
        {
            if (monster.Instance != null && !monster.Unit.HoldingImpact) monster.Instance.SetActive(false);
            monster.HealthBar.gameObject.SetActive(false);
            return;
        }

        monster.HealthBar.SetHealth(monster.Unit.CurrentHp, monster.Unit.MaxHp);
        monster.HealthBar.SetStatus(monster.Instance != null ? monster.Instance.name : "");
    }

    // 지정된 지점이 있으면 그것을, 없으면 자식 오브젝트를 스폰 지점으로 쓴다.
    internal int Capacity => Mathf.Min(3, GetPoints().Length);
    private readonly List<Transform> knightSeats = new();

    internal void SpawnKnights(KnightCatalog catalog, MonsterRecord[] rows, KnightBattle fight, bool practice)
    {
        var points = GetPoints();
        if (rows.Length != fight.Room.Members.Count || (!practice && rows.Length > Capacity) ||
            practice && (points.Length < 3 || rows.Length != 5 || fight.Room.Map))
            throw new System.InvalidOperationException("기사 편성 정원 불일치");
        var staging = new GameObject("기사 생성 대기");
        staging.SetActive(false);
        var ready = new List<SpawnedMonster>();
        var seats = new List<Transform>();
        try
        {
            for (int i = 0; i < rows.Length; ++i)
            {
                var row = rows[i];
                var slot = fight.Slot(i);
                if (!catalog.TryGetPrefab(row.id, out var prefab) || slot.Id != row.id)
                    throw new System.InvalidOperationException("기사 슬롯 검증 실패");
                var template = prefab.GetComponent<MonsterUnit>();
                if (!MonsterUnit.TrySpawnExternal(template, staging.transform, row.id, template.Type, template.IsElite,
                    slot.MaxHp, slot.Attack, out var unit, out string error)) throw new System.InvalidOperationException(error);
                unit.name = row.displayName;
                unit.KnightFight = fight;
                row.hp = slot.MaxHp;
                row.attack = slot.Attack;
                unit.KnightRow = row;
                var point = rows.Length == 2 && pairPoints is { Length: 2 } && pairPoints[i]
                    ? pairPoints[i] : points[Mathf.Min(i, points.Length - 1)];
                var seat = new GameObject("기사 위치 " + i).transform;
                seat.SetParent(staging.transform, false);
                seats.Add(seat);
                seat.SetPositionAndRotation(point.position, point.rotation);
                unit.transform.SetParent(seat, false);
                ready.Add(new SpawnedMonster(unit.gameObject, unit, row.id, null));
            }
            Clear();
            CurrentGroupId = 0;
            knightSeats.AddRange(seats);
            spawned.AddRange(ready);
            foreach (var seat in seats) seat.SetParent(null, true);
        }
        catch
        {
            foreach (var seat in seats) if (seat) Destroy(seat.gameObject);
            throw;
        }
        finally { Destroy(staging); }
    }

    private Transform[] GetPoints()
    {
        if (points != null && points.Length > 0)
            return System.Array.FindAll(points, p => p != null);

        var children = new Transform[transform.childCount];
        for (int i = 0; i < children.Length; i++)
            children[i] = transform.GetChild(i);
        return children;
    }

    // 몬스터 ID 에 맞는 프리팹을 표(Prefab Catalog)에서 찾는다. 표에 없으면 목록에서 고른다.
    // 데이터의 타입·등급과 프리팹이 맞아야 MonsterEncounter 가 몬스터 행동을 쓸 수 있다.
    private GameObject PrefabFor(int monsterId)
    {
        if (monsterId > 0 && prefabCatalog != null)
        {
            if (prefabCatalog.TryGetPrefab(monsterId, out GameObject prefab)) return prefab;
            Debug.LogWarning($"[MonsterSpawner] Prefab Catalog 에 몬스터 {monsterId} 프리팹이 없어 Prefabs 목록에서 고릅니다.", this);
        }
        return PickPrefab();
    }

    // 고르는 방식에 따라 목록에서 프리팹 하나를 꺼낸다. 목록이 비어 있으면 null.
    private GameObject PickPrefab()
    {
        if (prefabs.Count == 0) return null;

        if (pickOrder == PickOrder.Random)
            return prefabs[UnityEngine.Random.Range(0, prefabs.Count)];

        GameObject prefab = prefabs[nextIndex % prefabs.Count];
        nextIndex = (nextIndex + 1) % prefabs.Count;
        return prefab;
    }

    // 몬스터 ID 가 있으면 DataManager 의 HP/공격력으로 MonsterUnit 을 초기화한다.
    private void ApplyData(MonsterUnit unit, int monsterId)
    {
        if (unit == null || monsterId <= 0) return;

        if (DataManager.Instance == null ||
            !DataManager.Instance.TryGetMonsterRecord(monsterId, out MonsterRecord record))
        {
            Debug.LogWarning($"[MonsterSpawner] 몬스터 ID {monsterId} 를 찾지 못해 프리팹 값을 그대로 씁니다.", this);
            return;
        }

        // 12/22 전찬우 · 적 생성 시 회차 배율 적용 · AI 검토 시 사용자에게 공유
        record = Dungeon.RunMode.ForEncounter(record);
        if (!unit.TryInitialize(record.hp, record.attack))
            Debug.LogWarning($"[MonsterSpawner] 몬스터 ID {monsterId} 의 값으로 {unit.name} 을 초기화하지 못했습니다.", unit);
    }

    // 몬스터 머리 위에 기준점을 만들고 그 위치를 따라가는 체력바를 생성한다.
    private OverheadHealthBar CreateHealthBar(Transform monster)
    {
        if (healthBarPrefab == null) return null;

        if (healthBarParent == null)
        {
            Debug.LogWarning("[MonsterSpawner] Health Bar Parent 가 비어 있어 체력바를 만들지 않습니다. WorldCanvas 를 넣어 주세요.", this);
            return null;
        }

        var anchor = new GameObject("HPPoint").transform;
        anchor.SetParent(monster, false);
        anchor.localPosition = Vector3.up * healthBarHeight;

        return OverheadHealthBar.Create(healthBarPrefab, healthBarParent, anchor, healthBarCamera);
    }
}
