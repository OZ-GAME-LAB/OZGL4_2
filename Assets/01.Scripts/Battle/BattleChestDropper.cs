using System;
using System.Collections.Generic;
using OZGL4.BattleCore;
using UnityEngine;

/// <summary>처치한 몬스터의 등급을 모아 승리한 전투의 보상에 한 번 넘긴다.</summary>
public sealed class BattleChestDropper : MonoBehaviour
{
    // 상자 등급 범위 (1 나무, 2 은빛, 3 황금)
    private const int MinGrade = 1;
    private const int MaxGrade = 3;

    [Header("연결 (비우면 씬에서 찾음)")]
    [SerializeField] private BattleDemo combat;

    [Header("몬스터 등급별 상자 등급 (0 = 상자 없음, 1 나무, 2 은빛, 3 황금)")]
    [SerializeField, Range(0, MaxGrade)] private int normalChest = 1;
    [SerializeField, Range(0, MaxGrade)] private int eliteChest = 2;
    [SerializeField, Range(0, MaxGrade)] private int midBossChest = 3;
    [SerializeField, Range(0, MaxGrade)] private int finalBossChest = 0;

    [Header("한 전투 최대 상자 수")]
    [Tooltip("넘치면 높은 등급 상자부터 남긴다. 최대 5개까지 지급한다")]
    [SerializeField, Min(0)] private int maxChests = 4;

    [Header("상자 등급별 골드 (0 = 등급 기본값)")]
    [Tooltip("x 나무, y 은빛, z 황금. 0 이면 각각 10, 22, 36골드를 지급한다")]
    [SerializeField] private Vector3Int goldByGrade = Vector3Int.zero;

    [Header("전투 종류별 경험치 (첫 상자에 담는다)")]
    [SerializeField, Min(0)] private int normalExperience = 6;
    [SerializeField, Min(0)] private int eliteExperience = 10;
    [SerializeField, Min(0)] private int midBossExperience = 15;
    [SerializeField, Min(0)] private int finalBossExperience = 0;

    /// <summary>
    /// 켜져 있으면 상자를 만들지 않고, 이긴 전투에도 빈 목록(보상 없음)만 넘긴다.
    /// 투기장(ArenaRun)처럼 전투가 끝난 뒤 따로 보상을 주는 동안 켠다.
    /// </summary>
    public bool Suppressed { get; set; }

    // 지금 지켜보는 전투
    private BattleController battle;

    // 이번 전투에서 쓰러진 몬스터마다 쌓인 상자 등급
    private readonly List<int> droppedGrades = new List<int>();

    private void Awake()
    {
        // 연결이 비어 있으면 씬에서 찾는다
        if (!combat) combat = FindAnyObjectByType<BattleDemo>();
        if (!combat) Debug.LogWarning("[BattleChestDropper] BattleDemo를 찾지 못했습니다.", this);
    }

    private void OnEnable()
    {
        if (combat) combat.BattleStarted += OnBattleStarted;
    }

    private void OnDisable()
    {
        if (combat) combat.BattleStarted -= OnBattleStarted;
        Unwatch();
    }

    // 새 전투가 시작되면 그 전투의 몬스터 사망과 승패를 지켜본다
    private void OnBattleStarted(BattleController next)
    {
        Unwatch();
        if (next == null || combat.IsTrial) return;
        battle = next;
        droppedGrades.Clear();
        battle.EnemyDied += OnEnemyDied;
        battle.BattleEnded += OnBattleEnded;
    }

    // 지켜보던 전투의 구독을 끊는다
    private void Unwatch()
    {
        if (battle != null)
        {
            battle.EnemyDied -= OnEnemyDied;
            battle.BattleEnded -= OnBattleEnded;
        }
        battle = null;
    }

    // 몬스터가 쓰러지면 그 몬스터 등급에 맞는 상자를 하나 쌓는다
    private void OnEnemyDied(int slot)
    {
        if (battle == null) return;
        int grade = ChestGradeFor(GradeOf(battle.GetEnemy(slot), battle.Setup));
        if (grade >= MinGrade) droppedGrades.Add(grade);
    }

    // 전투가 끝나면 이긴 경우에만 모은 상자를 전투 보상에 넘긴다.
    // 상자 막기(Suppressed) 중이면 빈 목록을 넘겨 "보상 없음"으로 처리한다.
    private void OnBattleEnded(bool victory)
    {
        var ended = battle;
        Unwatch();
        if (!victory || ended == null || !combat) return;

        var chests = Suppressed ? Array.Empty<BattleRewards.Chest>() : BuildChests(ended.Setup);
        if (combat.Rewards == null || !combat.Rewards.Supply(ended, chests))
            Debug.LogWarning("[BattleChestDropper] 전투 보상에 상자를 등록하지 못했습니다. 등급(1~3)·개수·골드 값을 확인하세요.", this);
    }

    // ───────────── 상자 목록 만들기 ─────────────

    /// <summary>이번 전투에서 모은 상자 등급으로 전투 보상에 넘길 상자 목록을 만든다. 상자가 없으면 빈 배열.</summary>
    public BattleRewards.Chest[] BuildChests(BattleSetup setup)
    {
        // 높은 등급부터 정렬해서 최대 개수만 남긴다
        var grades = new List<int>(droppedGrades);
        grades.Sort((a, b) => b.CompareTo(a));
        int limit = Mathf.Clamp(maxChests, 0, BattleRewards.MaxChests);
        if (grades.Count > limit) grades.RemoveRange(limit, grades.Count - limit);

        if (grades.Count == 0) return Array.Empty<BattleRewards.Chest>();

        int experience = ExperienceFor(KindOf(setup));
        var result = new BattleRewards.Chest[grades.Count];
        for (int i = 0; i < grades.Count; i++)
        {
            int grade = grades[i];
            result[i] = new BattleRewards.Chest
            {
                grade = grade,
                gold = Mathf.Max(0, goldByGrade[grade - 1]),
                experience = i == 0 ? experience : 0,
                // items 는 비워 둔다. 개봉할 때 전투 보상에서 뽑는다
            };
        }
        return result;
    }

    // 몬스터 등급 → 상자 등급. 0 이면 상자 없음
    private int ChestGradeFor(MonsterGrade grade)
    {
        int chest = grade switch
        {
            MonsterGrade.FinalBoss => finalBossChest,
            MonsterGrade.MidBoss => midBossChest,
            MonsterGrade.Elite => eliteChest,
            _ => normalChest,
        };
        return Mathf.Clamp(chest, 0, MaxGrade);
    }

    // 쓰러진 몬스터의 등급. 몬스터 데이터가 없으면 이번 전투 등급을 쓴다
    private static MonsterGrade GradeOf(EnemyState enemy, BattleSetup setup)
    {
        var dm = DataManager.Instance;
        if (enemy != null && enemy.MonsterId != 0 && dm && dm.TryGetMonsterRecord(enemy.MonsterId, out var record))
            return record.grade;
        return setup != null ? setup.Grade : MonsterGrade.Normal;
    }

    // 경험치를 정하기 위한 전투 종류. 일반 전투라도 엘리트 몬스터가 섞여 있으면 엘리트 전투
    private static MonsterGrade KindOf(BattleSetup setup)
    {
        if (setup == null) return MonsterGrade.Normal;
        if (setup.Grade != MonsterGrade.Normal) return setup.Grade;

        var dm = DataManager.Instance;
        if (dm && setup.Enemies != null)
        {
            foreach (var enemy in setup.Enemies)
            {
                if (enemy.MonsterId != 0 && dm.TryGetMonsterRecord(enemy.MonsterId, out var record)
                    && record.grade == MonsterGrade.Elite)
                    return MonsterGrade.Elite;
            }
        }
        return MonsterGrade.Normal;
    }

    // 전투 종류별 경험치
    private int ExperienceFor(MonsterGrade kind) => kind switch
    {
        MonsterGrade.FinalBoss => finalBossExperience,
        MonsterGrade.MidBoss => midBossExperience,
        MonsterGrade.Elite => eliteExperience,
        _ => normalExperience,
    };
}
