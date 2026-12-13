using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 몬스터 목록 에셋 (Assets/03.Data/MonsterDatabase.asset).
/// 몬스터 하나하나는 이 에셋 안의 MonsterData 서브에셋이다.
/// 아이템은 ItemDatabase 에 따로 있고, 드랍 등은 아이템 ID 로만 참조한다.
/// </summary>
public sealed class MonsterDatabase : ScriptableObject
{
    [SerializeField] private List<MonsterData> monsters = new List<MonsterData>();
    public IReadOnlyList<MonsterData> Monsters => monsters;

    /// <summary>ID로 몬스터를 찾는다. 없으면 null. (자주 찾을 때는 DataManager 를 쓴다)</summary>
    public MonsterData Find(int id) => monsters.Find(m => m && m.Data.id == id);

#if UNITY_EDITOR
    // 에디터 도구에서만 목록을 바꾼다.
    public void Add(MonsterData monster) => monsters.Add(monster);
    public bool Remove(MonsterData monster) => monsters.Remove(monster);
#endif
}
