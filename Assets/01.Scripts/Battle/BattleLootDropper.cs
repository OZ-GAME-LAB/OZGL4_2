using System;
using System.Collections.Generic;
using GameLab.UI;
using OZGL4.BattleCore;
using UnityEngine;

/// <summary>
/// 전투 승리 시 기획표대로 전리품을 만들어 전리품 화면(RunSession)에 넘긴다.
///
/// - 진행 구간(라운드 = 지도 층)별 티어 확률로 아이템마다 티어를 정한다.
///     1~5   : 1티어 75%  2티어 20%  3티어 5%
///     6~10  : 1티어 20%  2티어 65%  3티어 15%
///     11~15 : 1티어 5%   2티어 25%  3티어 70%
/// - 전리품 개수: 일반 3개, 엘리트 3~4개, 중간보스 5개, 최종보스 없음.
/// - 같은 티어끼리 한 상자에 담는다 (1티어 나무, 2티어 은빛, 3티어 황금 상자).
/// - 상자 목록은 RunSession.SupplyChests 로 넘긴다. 받은 RunSession 은 테스트 보상 대신 이 상자를 연다.
///
/// 배치: 씬 아무 오브젝트에 붙인다. combat(BattleDemo)·session(RunSession)을 비워 두면 씬에서 찾는다.
///       RunSession 의 Use Test Rewards 는 끈다 (켜 두면 최종보스처럼 드롭이 없는 전투에서 테스트 상자가 나온다).
/// </summary>
public sealed class BattleLootDropper : MonoBehaviour
{
    /// <summary>진행 구간 하나: 마지막 라운드와 티어별 확률(%)</summary>
    [Serializable]
    public struct RoundBand
    {
        [Tooltip("이 구간의 마지막 라운드(층). 예: 5 → 이전 구간 다음부터 5층까지")]
        [Min(1)] public int lastRound;

        [Tooltip("1티어 / 2티어 / 3티어 확률(%). 합이 100이 아니어도 비율로 계산한다")]
        public Vector3 tierWeights;

        public RoundBand(int lastRound, float tier1, float tier2, float tier3)
        {
            this.lastRound = lastRound;
            tierWeights = new Vector3(tier1, tier2, tier3);
        }
    }

    [Header("연결")]
    [SerializeField] private BattleDemo combat;
    [SerializeField] private RunSession session;

    [Header("진행 구간별 티어 확률 (라운드 = 지도 층)")]
    [Tooltip("위에서부터 차례로 본다. 마지막 구간을 넘는 라운드는 마지막 구간 확률을 쓴다")]
    [SerializeField] private RoundBand[] bands =
    {
        new RoundBand(5, 75f, 20f, 5f),
        new RoundBand(10, 20f, 65f, 15f),
        new RoundBand(15, 5f, 25f, 70f),
    };

    [Header("전리품 개수")]
    [SerializeField, Min(0)] private int normalCount = 3;
    [SerializeField, Min(0)] private int eliteMinCount = 3;
    [SerializeField, Min(0)] private int eliteMaxCount = 4;
    [SerializeField, Min(0)] private int midBossCount = 5;
    [Tooltip("최종보스는 기획상 전리품 없음 (0)")]
    [SerializeField, Min(0)] private int finalBossCount = 0;

    [Header("경험치 (첫 상자에 담는다)")]
    [SerializeField, Min(0)] private int normalExperience = 6;
    [SerializeField, Min(0)] private int eliteExperience = 10;
    [SerializeField, Min(0)] private int midBossExperience = 15;

    [Header("후보 제외")]
    [Tooltip("이 효과 키를 가진 아이템은 드롭하지 않는다 (아직 효과가 연결되지 않은 아이템 등)")]
    [SerializeField] private string[] excludedEffectKeys = { "Burn", "Boost", "Weaken" };

    // 상자 등급별 이름 (1티어, 2티어, 3티어)
    private static readonly string[] ChestTitles = { "나무 상자", "은빛 상자", "황금 상자" };

    private BattleController battle;

    private void Awake()
    {
        // 연결이 비어 있으면 씬에서 찾는다
        if (!combat) combat = FindAnyObjectByType<BattleDemo>();
        if (!session) session = FindAnyObjectByType<RunSession>();
        if (!combat || !session)
            Debug.LogWarning("[BattleLootDropper] BattleDemo 또는 RunSession 을 찾지 못해 전리품을 만들지 않습니다.", this);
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

    // 새 전투가 시작되면 그 전투의 승패를 지켜본다
    private void OnBattleStarted(BattleController next)
    {
        Unwatch();
        battle = next;
        battle.BattleEnded += OnBattleEnded;
    }

    private void Unwatch()
    {
        if (battle != null) battle.BattleEnded -= OnBattleEnded;
        battle = null;
    }

    // 이기면 전리품 상자를 만들어 RunSession 에 넘긴다
    private void OnBattleEnded(bool victory)
    {
        var ended = battle;
        Unwatch();
        if (!victory || ended == null || !session) return;

        var chests = BuildChests(ended.Setup);
        if (chests.Count == 0) return;   // 드롭 없는 전투 (최종보스 등)

        if (!session.SupplyChests(ended, chests))
            Debug.LogWarning("[BattleLootDropper] RunSession 이 전리품 상자를 받지 않았습니다. 아이템 아이콘·크기 데이터를 확인하세요.", this);
    }

    // ───────────── 전리품 만들기 ─────────────

    /// <summary>전투 정보(라운드·등급)로 전리품 상자 목록을 만든다. 드롭이 없으면 빈 목록.</summary>
    public List<RunSession.Chest> BuildChests(BattleSetup setup)
    {
        var result = new List<RunSession.Chest>();
        var kind = KindOf(setup);
        int count = CountFor(kind);
        if (count <= 0) return result;

        // 티어별 후보 풀 (같은 전투에서 같은 아이템이 겹치지 않도록 뽑을 때마다 뺀다)
        var pools = BuildPools();
        Vector3 weights = WeightsFor(setup.Round);

        // 티어별로 뽑힌 아이템 모음 (0 = 1티어)
        var byTier = new List<ItemData>[3];
        for (int t = 0; t < 3; t++) byTier[t] = new List<ItemData>();

        for (int i = 0; i < count; i++)
        {
            int tier = PickTier(weights, pools);
            if (tier < 0) break;   // 남은 후보 없음
            var pool = pools[tier];
            int index = UnityEngine.Random.Range(0, pool.Count);
            byTier[tier].Add(pool[index]);
            pool.RemoveAt(index);
        }

        // 같은 티어끼리 상자 하나에 담는다. 골드는 0 으로 두어 RunSession 의 등급별 기본 골드를 쓴다
        int experience = ExperienceFor(kind);
        for (int t = 0; t < 3; t++)
        {
            if (byTier[t].Count == 0) continue;
            result.Add(new RunSession.Chest
            {
                grade = t + 1,
                title = ChestTitles[t],
                gold = 0,
                experience = result.Count == 0 ? experience : 0,
                items = byTier[t].ToArray(),
            });
        }
        return result;
    }

    // 전리품 개수를 정하기 위한 전투 종류
    private enum BattleKind { Normal, Elite, MidBoss, FinalBoss }

    // 전투 등급과 몬스터 데이터로 종류를 정한다. 일반 칸이라도 엘리트 몬스터가 있으면 엘리트 전투
    private static BattleKind KindOf(BattleSetup setup)
    {
        switch (setup.Grade)
        {
            case MonsterGrade.FinalBoss: return BattleKind.FinalBoss;
            case MonsterGrade.MidBoss: return BattleKind.MidBoss;
            case MonsterGrade.Elite: return BattleKind.Elite;
        }

        var dm = DataManager.Instance;
        if (dm && setup.Enemies != null)
        {
            foreach (var enemy in setup.Enemies)
            {
                if (enemy.MonsterId != 0 && dm.TryGetMonsterRecord(enemy.MonsterId, out var record)
                    && record.grade == MonsterGrade.Elite)
                    return BattleKind.Elite;
            }
        }
        return BattleKind.Normal;
    }

    private int CountFor(BattleKind kind) => kind switch
    {
        BattleKind.FinalBoss => finalBossCount,
        BattleKind.MidBoss => midBossCount,
        BattleKind.Elite => UnityEngine.Random.Range(Mathf.Min(eliteMinCount, eliteMaxCount), Mathf.Max(eliteMinCount, eliteMaxCount) + 1),
        _ => normalCount,
    };

    private int ExperienceFor(BattleKind kind) => kind switch
    {
        BattleKind.MidBoss => midBossExperience,
        BattleKind.Elite => eliteExperience,
        BattleKind.FinalBoss => 0,
        _ => normalExperience,
    };

    // 라운드가 속한 진행 구간의 티어 확률. 라운드 0(칸 정보 없음)은 첫 구간
    private Vector3 WeightsFor(int round)
    {
        if (bands == null || bands.Length == 0) return new Vector3(1f, 1f, 1f);
        foreach (var band in bands)
            if (round <= band.lastRound) return band.tierWeights;
        return bands[bands.Length - 1].tierWeights;
    }

    // 확률대로 티어를 고른다. 후보가 없는 티어는 빼고 계산하고, 모두 비었으면 -1
    private static int PickTier(Vector3 weights, List<ItemData>[] pools)
    {
        float total = 0f;
        for (int t = 0; t < 3; t++)
            if (pools[t].Count > 0) total += Mathf.Max(0f, weights[t]);

        if (total <= 0f)
        {
            for (int t = 0; t < 3; t++)
                if (pools[t].Count > 0) return t;
            return -1;
        }

        float roll = UnityEngine.Random.value * total;
        for (int t = 0; t < 3; t++)
        {
            if (pools[t].Count == 0) continue;
            roll -= Mathf.Max(0f, weights[t]);
            if (roll < 0f) return t;
        }
        for (int t = 2; t >= 0; t--)
            if (pools[t].Count > 0) return t;
        return -1;
    }

    // DataManager 의 아이템을 티어별로 나눈다. 전리품 화면에 보일 수 없는 아이템은 뺀다
    private List<ItemData>[] BuildPools()
    {
        var pools = new List<ItemData>[3];
        for (int t = 0; t < 3; t++) pools[t] = new List<ItemData>();

        var dm = DataManager.Instance;
        if (!dm)
        {
            Debug.LogWarning("[BattleLootDropper] DataManager 가 없어 전리품을 만들 수 없습니다.", this);
            return pools;
        }

        foreach (var item in dm.AllItems)
        {
            if (!CanDrop(item)) continue;
            pools[Mathf.Clamp((int)item.Data.tier, 0, 2)].Add(item);
        }
        return pools;
    }

    // 드롭 가능한 아이템인지: 크기가 있고, 제외 효과가 아니고, 전리품 화면에 쓸 그림이 있어야 한다
    private bool CanDrop(ItemData item)
    {
        if (!item || item.Data.width < 1 || item.Data.height < 1) return false;
        if (excludedEffectKeys != null && Array.IndexOf(excludedEffectKeys, item.Data.effectKey) >= 0) return false;
        if (item.Icon) return true;

        // RunSession 이 받는 조건과 같게, 아이콘이 없으면 인벤토리 라이브러리의 그림이 있어야 한다
        var library = session && session.ui && session.ui.inventory ? session.ui.inventory.library : null;
        if (!library || library.entries == null) return false;
        foreach (var entry in library.entries)
            if (entry != null && entry.item && entry.item.Data.id == item.Data.id && entry.sprite) return true;
        return false;
    }
}
