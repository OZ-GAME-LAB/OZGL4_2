using System;
using System.Collections.Generic;
using UnityEngine;

// ─────────────────────────────────────────────────────────────
// 몬스터 무리(전투 한 번에 나오는 적 편성) 원본 데이터 (읽기 전용)
// 구글 시트 InventoryGame 의 MonsterGroup 탭 한 행 = MonsterGroupRecord 하나.
// MonsterDatabase.asset 안에 MonsterGroupData 서브에셋으로 저장된다.
// 슬롯 순서는 MonsterSpawner 의 스폰 지점 순서(Point1, Point2, Point3)와 같다.
// minRound ~ maxRound 는 이 무리가 나올 수 있는 라운드 범위다. (총 15라운드: 7 중간보스, 15 최종보스)
// ─────────────────────────────────────────────────────────────

/// <summary>무리 하나의 원본 값. 시트의 한 행과 1:1로 대응한다.</summary>
[Serializable]
public struct MonsterGroupRecord
{
    /// <summary>한 무리에 넣을 수 있는 최대 몬스터 수. 전투 규모 결정(최대 3마리)과 같다.</summary>
    public const int MaxSlots = 3;

    [Min(1)] public int id;
    public string displayName;
    public MonsterGrade grade;   // 어떤 전투에서 나오는 무리인지 (일반 / 엘리트 / 중간보스 / 최종보스)

    [Header("나오는 라운드 범위 (양 끝 포함)")]
    [Min(1)] public int minRound;
    [Min(1)] public int maxRound;

    [Header("슬롯별 몬스터 ID · 0 = 비어 있음 · 앞에서부터 채운다")]
    [Min(0)] public int slot1;
    [Min(0)] public int slot2;
    [Min(0)] public int slot3;

    [TextArea] public string description;

    /// <summary>이 무리가 round 라운드에 나올 수 있으면 true.</summary>
    public bool ContainsRound(int round) => minRound <= round && round <= maxRound;

    /// <summary>보스 무리(중간보스·최종보스)인지. 같은 라운드에 일반 무리와 겹치면 보스 무리를 먼저 고른다.</summary>
    public bool IsBoss => grade == MonsterGrade.MidBoss || grade == MonsterGrade.FinalBoss;

    /// <summary>비어 있지 않은 슬롯의 몬스터 ID 를 슬롯 순서대로 돌려준다.</summary>
    public int[] MonsterIds
    {
        get
        {
            var ids = new List<int>(MaxSlots);
            foreach (int id in new[] { slot1, slot2, slot3 })
                if (id > 0) ids.Add(id);
            return ids.ToArray();
        }
    }
}

/// <summary>
/// 무리 하나 서브에셋. MonsterDatabase.asset 안에 몬스터·행동과 함께 들어 있다.
/// 게임 코드는 Data 로 값을 읽기만 한다.
/// </summary>
public sealed class MonsterGroupData : ScriptableObject
{
    [SerializeField] private MonsterGroupRecord data;
    public MonsterGroupRecord Data => data;

#if UNITY_EDITOR
    // 에디터 동기화 도구(MonsterGroupAssets)만 값을 바꾼다.
    public void SetData(MonsterGroupRecord record) => data = record;
#endif
}
