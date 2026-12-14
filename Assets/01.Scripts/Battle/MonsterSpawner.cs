using System.Collections.Generic;
using OZGL4.Monsters;
using UnityEngine;

/// <summary>
/// 전투가 시작될 때 씬에 미리 놓아 둔 스폰 지점(Point1~3 등)에 몬스터 프리팹을 생성한다.
/// 몬스터마다 체력바 프리팹도 하나씩 생성해서 머리 위에 붙인다.
/// MonsterSpawn 오브젝트에 붙이고, BattleDemo 의 Monster Spawner 칸에 연결하면
/// BattleDemo.Begin() 이 불릴 때마다 이전 몬스터를 지우고 새로 생성한다.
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

        public SpawnedMonster(GameObject instance, MonsterUnit unit, int monsterId, OverheadHealthBar healthBar)
        {
            Instance = instance;
            Unit = unit;
            MonsterId = monsterId;
            HealthBar = healthBar;
        }
    }

    [Header("스폰 지점")]
    [Tooltip("몬스터를 놓을 위치. 비워 두면 이 오브젝트의 자식(Point1, Point2 ...)을 순서대로 쓴다")]
    [SerializeField] private Transform[] points;

    [Header("생성할 프리팹")]
    [Tooltip("테스트용 몬스터 프리팹 목록 (02.Prefabs/Monster, 02.Prefabs/MonsterTest)")]
    [SerializeField] private List<GameObject> prefabs = new List<GameObject>();
    [SerializeField] private PickOrder pickOrder = PickOrder.InOrder;

    [Header("데이터 연결 (선택)")]
    [Tooltip("지점 순서대로 적용할 몬스터 ID. 0 이거나 비어 있으면 프리팹에 적힌 HP/공격력을 그대로 쓴다")]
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

    /// <summary>이전 몬스터를 지우고 모든 스폰 지점에 몬스터를 하나씩 생성한다.</summary>
    public void Spawn()
    {
        Clear();

        if (prefabs.Count == 0)
        {
            Debug.LogWarning("[MonsterSpawner] 생성할 프리팹이 없습니다. Prefabs 목록을 채워 주세요.", this);
            return;
        }

        Transform[] targets = GetPoints();
        for (int i = 0; i < targets.Length; i++)
        {
            GameObject prefab = PickPrefab();
            if (prefab == null) continue;

            // 지점의 자식으로 생성해서 지점을 옮기거나 회전하면 몬스터도 같이 따라가게 한다.
            Transform point = targets[i];
            GameObject instance = Instantiate(prefab, point.position, point.rotation, point);
            instance.name = $"{prefab.name} ({point.name})";

            int monsterId = monsterIds != null && i < monsterIds.Length ? monsterIds[i] : 0;
            // MonsterUnit 이 없는 테스트 프리팹(MonsterCube 등)은 기본 HP/공격력으로 하나 붙여서
            // 다른 몬스터와 똑같이 공격받고 체력바에 HP가 표시되게 한다.
            MonsterUnit unit = instance.GetComponent<MonsterUnit>();
            if (unit == null) unit = instance.AddComponent<MonsterUnit>();
            ApplyData(unit, monsterId);

            var monster = new SpawnedMonster(instance, unit, monsterId, CreateHealthBar(instance.transform));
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
            if (monster.Instance != null) Destroy(monster.Instance);
        }
        spawned.Clear();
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
            if (monster.Instance != null) monster.Instance.SetActive(false);
            monster.HealthBar.gameObject.SetActive(false);
            return;
        }

        monster.HealthBar.SetHealth(monster.Unit.CurrentHp, monster.Unit.MaxHp);
        monster.HealthBar.SetStatus(monster.Instance != null ? monster.Instance.name : "");
    }

    // 지정된 지점이 있으면 그것을, 없으면 자식 오브젝트를 스폰 지점으로 쓴다.
    private Transform[] GetPoints()
    {
        if (points != null && points.Length > 0)
            return System.Array.FindAll(points, p => p != null);

        var children = new Transform[transform.childCount];
        for (int i = 0; i < children.Length; i++)
            children[i] = transform.GetChild(i);
        return children;
    }

    // 고르는 방식에 따라 프리팹 하나를 꺼낸다.
    private GameObject PickPrefab()
    {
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
