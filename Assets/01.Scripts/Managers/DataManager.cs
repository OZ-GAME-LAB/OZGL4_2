using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 게임 데이터(읽기 전용)를 어디서든 꺼내 쓸 수 있게 해 주는 싱글톤.
/// 사용법: DataManager.Instance.GetItem(1001), DataManager.Instance.GetMonster(101)
///
/// - Hierarchy에 빈 오브젝트를 만들고 이 스크립트를 붙인 뒤
///   Inspector의 Item Database 칸에 Assets/03.Data/ItemDatabase 를,
///   Monster Database 칸에 Assets/03.Data/MonsterDatabase 를 끌어다 놓는다.
/// - 아이템과 몬스터는 서로 다른 에셋이다.
/// - 데이터는 "원본" 그대로라 읽기만 한다. 게임 중에 바뀌는 값(개수, 남은 턴 등)은
///   각자 스크립트(인벤토리, 전투 등)에 따로 저장한다.
/// </summary>
// 다른 스크립트의 Awake/Start 보다 먼저 실행되게 순서를 앞당긴다.
// 그래야 다른 스크립트가 Awake 에서 Instance 를 써도 null 이 아니다.
[DefaultExecutionOrder(-100)]
public sealed class DataManager : MonoBehaviour
{
    // 어디서든 DataManager.Instance 로 접근한다. 바깥에서는 읽기만 가능.
    public static DataManager Instance { get; private set; }

    [Header("데이터 에셋 연결")]
    [SerializeField] private ItemDatabase itemDatabase;
    [SerializeField] private MonsterDatabase monsterDatabase;

    // ID로 바로 찾기 위한 사전(Dictionary). Awake 에서 한 번만 만든다.
    // ItemDatabase.Find 는 목록을 처음부터 훑지만, 사전은 바로 찾아서 빠르다.
    private readonly Dictionary<int, ItemData> itemsById = new Dictionary<int, ItemData>();
    private readonly Dictionary<int, MonsterData> monstersById = new Dictionary<int, MonsterData>();
    private readonly Dictionary<int, MonsterActionData> monsterActionsById = new Dictionary<int, MonsterActionData>();
    private readonly Dictionary<int, MonsterGroupData> monsterGroupsById = new Dictionary<int, MonsterGroupData>();

    private void Awake()
    {
        // 이미 다른 DataManager 가 있으면(씬을 다시 불러왔을 때 등) 새로 생긴 쪽을 지운다.
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        // 씬이 바뀌어도 사라지지 않게 한다.
        // 주의: 이 기능은 Hierarchy 맨 위(부모가 없는) 오브젝트에서만 동작한다.
        DontDestroyOnLoad(gameObject);

        BuildCache();
        BuildMonsterCache();
    }

    private void OnDestroy()
    {
        // 내가 지워질 때만 Instance 를 비운다. (중복으로 지워진 쪽은 건드리지 않음)
        if (Instance == this) Instance = null;
    }

    // ItemDatabase 안의 아이템들을 ID 사전에 옮겨 담는다.
    private void BuildCache()
    {
        itemsById.Clear();

        if (itemDatabase == null)
        {
            Debug.LogError("[DataManager] Item Database 가 연결되지 않았습니다. Inspector 에서 ItemDatabase 에셋을 넣어 주세요.", this);
            return;
        }

        foreach (var item in itemDatabase.Items)
        {
            if (item == null) continue; // 비어 있는 칸은 건너뛴다.

            int id = item.Data.id;
            if (itemsById.ContainsKey(id))
            {
                // 같은 ID가 두 번 있으면 먼저 들어온 것을 쓰고 경고만 남긴다.
                Debug.LogWarning($"[DataManager] 중복된 아이템 ID {id} 가 있습니다. 첫 번째 것만 사용합니다.", this);
                continue;
            }
            itemsById.Add(id, item);
        }
    }

    // ───────────── 아이템 조회 API ─────────────

    /// <summary>ID로 아이템 하나를 찾는다. 없으면 null 을 돌려준다.</summary>
    public ItemData GetItem(int id)
    {
        itemsById.TryGetValue(id, out var item);
        return item;
    }

    /// <summary>ID로 아이템을 찾는다. 찾으면 true. (if 문에서 쓰기 편한 형태)</summary>
    public bool TryGetItem(int id, out ItemData item) => itemsById.TryGetValue(id, out item);

    /// <summary>ID로 아이템의 실제 값(이름, 마나, 효과 등)을 바로 꺼낸다. 없으면 false.</summary>
    public bool TryGetRecord(int id, out ItemRecord record)
    {
        if (itemsById.TryGetValue(id, out var item))
        {
            record = item.Data;
            return true;
        }
        record = default;
        return false;
    }

    /// <summary>모든 아이템 목록. (상점, 보상 후보 등에 사용)</summary>
    public IReadOnlyCollection<ItemData> AllItems => itemsById.Values;

    /// <summary>특정 종류(무기/방어구/보석/소모품)의 아이템만 골라서 돌려준다.</summary>
    public List<ItemData> GetItemsByCategory(ItemCategory category)
    {
        var result = new List<ItemData>();
        foreach (var item in itemsById.Values)
            if (item.Data.category == category) result.Add(item);
        return result;
    }

    /// <summary>특정 등급(Tier1~3)의 아이템만 골라서 돌려준다.</summary>
    public List<ItemData> GetItemsByTier(ItemTier tier)
    {
        var result = new List<ItemData>();
        foreach (var item in itemsById.Values)
            if (item.Data.tier == tier) result.Add(item);
        return result;
    }

    // ───────────── 몬스터 ─────────────

    // MonsterDatabase 안의 몬스터들을 ID 사전에 옮겨 담는다.
    private void BuildMonsterCache()
    {
        monstersById.Clear();
        monsterActionsById.Clear();
        monsterGroupsById.Clear();

        if (monsterDatabase == null)
        {
            Debug.LogError("[DataManager] Monster Database 가 연결되지 않았습니다. Inspector 에서 MonsterDatabase 에셋을 넣어 주세요.", this);
            return;
        }

        foreach (var monster in monsterDatabase.Monsters)
        {
            if (monster == null) continue; // 비어 있는 칸은 건너뛴다.

            int id = monster.Data.id;
            if (monstersById.ContainsKey(id))
            {
                Debug.LogWarning($"[DataManager] 중복된 몬스터 ID {id} 가 있습니다. 첫 번째 것만 사용합니다.", this);
                continue;
            }
            monstersById.Add(id, monster);
        }

        // 같은 DB 안의 행동 수치도 ID 사전에 담는다.
        foreach (var action in monsterDatabase.Actions)
        {
            if (action == null) continue;

            int id = action.Data.id;
            if (monsterActionsById.ContainsKey(id))
            {
                Debug.LogWarning($"[DataManager] 중복된 몬스터 행동 ID {id} 가 있습니다. 첫 번째 것만 사용합니다.", this);
                continue;
            }
            monsterActionsById.Add(id, action);
        }

        // 같은 DB 안의 몬스터 무리도 ID 사전에 담는다.
        foreach (var group in monsterDatabase.Groups)
        {
            if (group == null) continue;

            int id = group.Data.id;
            if (monsterGroupsById.ContainsKey(id))
            {
                Debug.LogWarning($"[DataManager] 중복된 몬스터 무리 ID {id} 가 있습니다. 첫 번째 것만 사용합니다.", this);
                continue;
            }
            monsterGroupsById.Add(id, group);
        }
    }

    // 편성 전투 동안만 ID 조회에 사용한다. 일반 목록 및 추첨 후보에는 섞지 않는다.
    internal MonsterDatabase MonsterSource => monsterDatabase;
    internal MonsterRecord[] KnightRowsInPlay { get; set; }
    internal MonsterDatabase EncounterVariants { get; set; }

    // ───────────── 몬스터 조회 API ─────────────

    /// <summary>ID로 몬스터 하나를 찾는다. 없으면 null 을 돌려준다.</summary>
    public MonsterData GetMonster(int id)
    {
        if (monstersById.TryGetValue(id, out var monster)) return monster;
        return EncounterVariants ? EncounterVariants.Find(id) : null;
    }

    /// <summary>ID로 몬스터를 찾는다. 찾으면 true.</summary>
    public bool TryGetMonster(int id, out MonsterData monster)
    {
        monster = GetMonster(id);
        return monster != null;
    }

    /// <summary>ID로 몬스터의 실제 값(HP, 행동 확률 등)을 바로 꺼낸다. 없으면 false.</summary>
    public bool TryGetMonsterRecord(int id, out MonsterRecord record)
    {
        if (KnightRowsInPlay != null)
            foreach (var row in KnightRowsInPlay)
                if (row.id == id) { record = row; return true; }
        if (TryGetMonster(id, out var monster))
        {
            record = monster.Data;
            return true;
        }
        record = default;
        return false;
    }

    /// <summary>모든 몬스터 목록. (전투 편성 후보 등에 사용)</summary>
    public IReadOnlyCollection<MonsterData> AllMonsters => monstersById.Values;

    /// <summary>특정 등급(일반/엘리트/중간보스/최종보스)의 몬스터만 골라서 돌려준다.</summary>
    public List<MonsterData> GetMonstersByGrade(MonsterGrade grade)
    {
        var result = new List<MonsterData>();
        foreach (var monster in monstersById.Values)
            if (monster.Data.grade == grade) result.Add(monster);
        return result;
    }

    /// <summary>특정 유형(물리/마법/버퍼/보스)의 몬스터만 골라서 돌려준다.</summary>
    public List<MonsterData> GetMonstersByType(MonsterType type)
    {
        var result = new List<MonsterData>();
        foreach (var monster in monstersById.Values)
            if (monster.Data.type == type) result.Add(monster);
        return result;
    }

    // ───────────── 몬스터 행동 조회 API ─────────────

    /// <summary>
    /// 행동 ID 로 행동 수치(종류, 대상, value, turns)를 찾는다. 없으면 false.
    /// 사용 예: int id = record.PickActionId(); TryGetMonsterAction(id, out var action);
    /// </summary>
    public bool TryGetMonsterAction(int id, out MonsterActionRecord action)
    {
        if (monsterActionsById.TryGetValue(id, out var data))
        {
            action = data.Data;
            return true;
        }
        action = default;
        return false;
    }

    /// <summary>행동 ID 로 행동 서브에셋을 찾는다. 없으면 null.</summary>
    public MonsterActionData GetMonsterAction(int id)
    {
        monsterActionsById.TryGetValue(id, out var action);
        return action;
    }

    /// <summary>몬스터가 이번 턴에 할 행동을 확률대로 골라 수치까지 돌려준다. 몬스터나 행동이 없으면 false.</summary>
    public bool TryPickMonsterAction(int monsterId, out MonsterActionRecord action)
    {
        action = default;
        return monstersById.TryGetValue(monsterId, out var monster)
            && TryGetMonsterAction(monster.Data.PickActionId(), out action);
    }

    // ───────────── 몬스터 무리 조회 API ─────────────

    /// <summary>무리 ID 로 무리(슬롯별 몬스터 ID, 등급, 라운드 범위)를 찾는다. 없으면 false.</summary>
    public bool TryGetMonsterGroup(int id, out MonsterGroupRecord group)
    {
        if (monsterGroupsById.TryGetValue(id, out var data))
        {
            group = data.Data;
            return true;
        }
        group = default;
        return false;
    }

    /// <summary>특정 등급(일반/엘리트/중간보스/최종보스) 전투에 나오는 무리만 골라서 돌려준다.</summary>
    public List<MonsterGroupRecord> GetMonsterGroupsByGrade(MonsterGrade grade)
    {
        var result = new List<MonsterGroupRecord>();
        foreach (var group in monsterGroupsById.Values)
            if (group.Data.grade == grade) result.Add(group.Data);
        return result;
    }

    /// <summary>
    /// 등급에 맞는 무리 중 하나를 같은 확률로 무작위로 고른다. 해당 등급 무리가 없으면 false.
    /// </summary>
    public bool TryPickMonsterGroup(MonsterGrade grade, out MonsterGroupRecord group) =>
        TryPickRandom(GetMonsterGroupsByGrade(grade), out group);

    /// <summary>round 라운드에 나올 수 있는(minRound ~ maxRound 안의) 무리만 골라서 돌려준다.</summary>
    public List<MonsterGroupRecord> GetMonsterGroupsForRound(int round)
    {
        var result = new List<MonsterGroupRecord>();
        foreach (var group in monsterGroupsById.Values)
            if (group.Data.ContainsRound(round)) result.Add(group.Data);
        return result;
    }

    /// <summary>
    /// round 라운드에 나올 무리를 같은 확률로 하나 고른다. (구간 무리가 4개면 각각 25%) 맞는 무리가 없으면 false.
    /// 그 라운드에 보스 무리(중간보스·최종보스)가 있으면 보스 무리 중에서만 고른다.
    /// 그래서 일반 무리를 5~10 처럼 넓게 잡아도 7라운드에는 중간보스가 나온다.
    /// </summary>
    public bool TryPickMonsterGroupForRound(int round, out MonsterGroupRecord group)
    {
        var candidates = GetMonsterGroupsForRound(round);
        var bosses = candidates.FindAll(g => g.IsBoss);
        return TryPickRandom(bosses.Count > 0 ? bosses : candidates, out group);
    }

    /// <summary>
    /// round 라운드에 나올 수 있는 무리 중 grade 등급만 골라 같은 확률로 하나 고른다. 없으면 false.
    /// 맵에서 엘리트 칸처럼 전투 종류가 정해져 있을 때 쓴다.
    /// </summary>
    public bool TryPickMonsterGroupForRound(int round, MonsterGrade grade, out MonsterGroupRecord group) =>
        TryPickRandom(GetMonsterGroupsForRound(round).FindAll(g => g.grade == grade), out group);

    // 후보 중 하나를 같은 확률로 무작위로 고른다. 후보가 없으면 false.
    private static bool TryPickRandom(List<MonsterGroupRecord> candidates, out MonsterGroupRecord group)
    {
        group = default;
        if (candidates.Count == 0) return false;
        group = candidates[UnityEngine.Random.Range(0, candidates.Count)];
        return true;
    }
}
