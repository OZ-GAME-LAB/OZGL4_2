using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 몬스터 목록 에셋 (Assets/03.Data/MonsterDatabase.asset).
/// 몬스터 하나하나는 이 에셋 안의 MonsterData 서브에셋이고,
/// 몬스터 행동 수치(MonsterAction 탭)는 같은 에셋 안의 MonsterActionData 서브에셋,
/// 전투에 나오는 몬스터 무리(MonsterGroup 탭)는 MonsterGroupData 서브에셋이다.
/// 아이템은 ItemDatabase 에 따로 있다.
/// </summary>
public sealed class MonsterDatabase : ScriptableObject
{
    [SerializeField] private List<MonsterData> monsters = new List<MonsterData>();
    public IReadOnlyList<MonsterData> Monsters => monsters;

    [SerializeField] private List<MonsterActionData> actions = new List<MonsterActionData>();
    public IReadOnlyList<MonsterActionData> Actions => actions;

    [SerializeField] private List<MonsterGroupData> groups = new List<MonsterGroupData>();
    public IReadOnlyList<MonsterGroupData> Groups => groups;

    /// <summary>ID로 몬스터를 찾는다. 없으면 null. (자주 찾을 때는 DataManager 를 쓴다)</summary>
    public MonsterData Find(int id) => monsters.Find(m => m && m.Data.id == id);

    /// <summary>ID로 행동을 찾는다. 없으면 null.</summary>
    public MonsterActionData FindAction(int id) => actions.Find(a => a && a.Data.id == id);

    /// <summary>ID로 무리를 찾는다. 없으면 null.</summary>
    public MonsterGroupData FindGroup(int id) => groups.Find(g => g && g.Data.id == id);

#if UNITY_EDITOR
    // 에디터 도구에서만 목록을 바꾼다.
    public void Add(MonsterData monster) => monsters.Add(monster);
    public bool Remove(MonsterData monster) => monsters.Remove(monster);
    public void AddAction(MonsterActionData action) => actions.Add(action);
    public bool RemoveAction(MonsterActionData action) => actions.Remove(action);
    public void AddGroup(MonsterGroupData group) => groups.Add(group);
    public bool RemoveGroup(MonsterGroupData group) => groups.Remove(group);
#endif
}
