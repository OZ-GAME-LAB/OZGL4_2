using System;
using System.Collections;
using System.Collections.Generic;
using OZGL4.BattleCore;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// 투기장 규칙. BattleDemo 하나로 전투를 연속으로 이어 간다. 화면은 그리지 않고, UI 는 아래 API·이벤트에 연결만 한다.
///
/// 규칙 (수치는 Inspector 에서 조정)
/// - 해금: 일반 진행(투기장 밖)에서 중간보스 전투를 이기면 열린다 (IsUnlocked / Unlocked 이벤트). 잠겨 있으면 StartArena 가 거절한다.
/// - 상대: 1전 일반 → 2전 엘리트 → 3전 중간보스 (기본값). 전투마다 몬스터 무리 시트에서 그 등급(grade)의 무리를
///   라운드와 상관없이 무작위로 하나 고른다.
/// - 최대 3연승. 3전을 모두 이기면 Cleared 로 끝난다.
/// - 연속 전투: 이기면 바로 다음 전투가 열린다 (결과 버튼 BattleDemo.Finish 다음 프레임).
/// - 전투 사이에 HP 를 회복하지 않는다. MP 채우기·방어도 초기화는 평소처럼 전투 턴 규칙이 한다.
/// - 한 번이라도 지면 그 자리에서 끝난다 (Failed). Retreat() 로 중간에 그만두면 그때까지의 승리로 끝난다 (Retreated).
/// - 기록: 이번 도전 승리(Wins), 최고 기록(BestWins), 누적 승리(TotalWins). 최고·누적은 PlayerPrefs 에 저장.
/// - 보상: 투기장 전투 중에는 전투마다 나오는 상자(BattleChestDropper)를 막고, 도전이 끝난 뒤 승리 수만큼 한 번에 준다.
///   누적 지급: 1승 이상 골드, 2승 이상 아이템 1개 추가, 3승 무기 1개 추가 (수치·등급은 Inspector).
///   완주(Cleared)·그만두기(Retreated)는 보상을 주고, 패배(Failed, 쓰러짐)는 주지 않는다.
///   결과는 RewardsGranted 이벤트로 알려 UI 가 보상 창을 띄울 수 있게 한다.
///
/// 연결
/// - 같은 씬의 BattleDemo 를 넣는다 (BattleChestDropper 는 비우면 씬에서 찾는다).
/// - UI 의 투기장 버튼: Unlocked 이벤트(또는 IsUnlocked)로 버튼을 켜고, OnClick 에 StartArenaButton() 을 연결한다.
/// - 투기장 중에는 BattleDemo 의 won / lost UnityEvent(지도 쪽)를 막고, 끝나면 Ended 와 cleared / failed 를 부른다.
/// - 지도 투기장 이벤트(RunFlow, 한승범)는 StartArena() · Running · StopArena() · Ended(bool, int) 를 쓴다. 이 이름들은 유지한다.
/// </summary>
public sealed class ArenaRun : MonoBehaviour
{
    /// <summary>투기장 한 판의 상대 등급. 이 등급의 몬스터 무리 중 하나가 무작위로 나온다</summary>
    [Serializable]
    public struct Fight
    {
        [Tooltip("몬스터 무리 등급 (일반 / 엘리트 / 중간보스 / 최종보스). 이 등급 무리 중 하나가 무작위로 나온다")]
        public MonsterGrade grade;
    }

    /// <summary>투기장 진행 상태 (UI 가 화면 전환에 쓴다)</summary>
    public enum ArenaState
    {
        /// <summary>도전 전 또는 중단됨</summary>
        Idle,
        /// <summary>전투 중</summary>
        Fighting,
        /// <summary>모든 전투를 이기고 끝남</summary>
        Cleared,
        /// <summary>전투에서 지고 끝남</summary>
        Failed,
        /// <summary>Retreat() 로 중간에 그만두고 끝남</summary>
        Retreated,
    }

    /// <summary>끝 보상 내용 (UI 보상 창 표시용)</summary>
    public sealed class Rewards
    {
        /// <summary>이긴 횟수</summary>
        public int Wins;
        /// <summary>실제로 들어간 골드</summary>
        public int Gold;
        /// <summary>가방에 들어간 아이템</summary>
        public readonly List<ItemData> Items = new List<ItemData>();
        /// <summary>가방에 자리가 없어 받지 못한 아이템</summary>
        public readonly List<ItemData> Failed = new List<ItemData>();
    }

    /// <summary>투기장에서 이길 수 있는 최대 연승 수</summary>
    public const int MaxWinsLimit = 3;

    [Header("연결")]
    [SerializeField] private BattleDemo battleDemo;
    [Tooltip("도전 시작 시 HP·MP 를 가득 채울 플레이어 (비우거나 Reset Player On Start 를 끄면 지금 상태 그대로 시작)")]
    [SerializeField] private PlayerStatus playerStatus;
    [Tooltip("전투마다 상자를 만드는 쪽. 투기장 중에는 상자를 막는다. 비우면 씬에서 찾는다")]
    [SerializeField] private BattleChestDropper chestDropper;

    [Header("규칙")]
    [Tooltip("연속으로 치를 전투 상대 등급. 위에서부터 차례로 싸운다 (기본: 일반 → 엘리트 → 중간보스)")]
    [SerializeField] private List<Fight> fights = new List<Fight>
    {
        new Fight { grade = MonsterGrade.Normal },
        new Fight { grade = MonsterGrade.Elite },
        new Fight { grade = MonsterGrade.MidBoss },
    };
    [Tooltip("최대 연승 수. 전투 목록이 더 길어도 이 수만큼만 싸운다")]
    [SerializeField, Range(1, MaxWinsLimit)] private int maxWins = MaxWinsLimit;
    [Tooltip("켜면 도전을 시작할 때 플레이어 HP·MP 를 가득 채운다. 전투 사이에는 어느 쪽이든 회복하지 않는다")]
    [SerializeField] private bool resetPlayerOnStart = false;

    [Header("해금 (중간보스 클리어)")]
    [Tooltip("켜면 중간보스를 이기기 전에는 StartArena 가 거절한다")]
    [SerializeField] private bool requireUnlock = true;
    [Tooltip("켜면 해금 상태를 PlayerPrefs 에 저장해 게임을 다시 켜도 유지한다. 끄면 이번 실행 동안만 유지")]
    [SerializeField] private bool persistUnlock = true;
    [SerializeField] private string unlockedKey = "Arena.Unlocked";

    [Header("끝 보상 (승리 수만큼 누적 지급)")]
    [Tooltip("끄면 ArenaRun 은 보상을 주지 않는다 (지도 이벤트 RunFlow 가 따로 보상을 줄 때 끈다)")]
    [SerializeField] private bool grantEndRewards = true;
    [Tooltip("1승 이상이면 주는 골드")]
    [SerializeField, Min(0)] private int rewardGold = 30;
    [Tooltip("2승 이상이면 주는 아이템 등급 (소모품·이벤트 아이템 제외)")]
    [SerializeField] private ItemTier rewardItemTier = ItemTier.Tier2;
    [Tooltip("3승이면 주는 무기 등급")]
    [SerializeField] private ItemTier rewardWeaponTier = ItemTier.Tier3;

    [Header("기록 (PlayerPrefs 키)")]
    [SerializeField] private string bestWinsKey = "Arena.BestWins";
    [SerializeField] private string totalWinsKey = "Arena.TotalWins";

    [Header("UI 연결용 UnityEvent")]
    [Tooltip("투기장이 해금됨 (UI 의 투기장 버튼 켜기)")]
    [SerializeField] private UnityEvent unlocked;
    [Tooltip("전투가 시작됨 (몇 번째 전투, 1부터)")]
    [SerializeField] private UnityEvent<int> fightStarted;
    [Tooltip("한 판 이길 때마다 (지금까지 이긴 횟수)")]
    [SerializeField] private UnityEvent<int> fightWon;
    [Tooltip("모든 전투를 이김 (이긴 횟수)")]
    [SerializeField] private UnityEvent<int> cleared;
    [Tooltip("지거나 그만둬서 끝남 (그때까지 이긴 횟수)")]
    [SerializeField] private UnityEvent<int> failed;
    [Tooltip("끝 보상을 줌 (이긴 횟수). 내용은 LastRewards 에서 읽는다")]
    [SerializeField] private UnityEvent<int> rewardsGranted;

    // ───────────── UI 가 읽는 상태 ─────────────

    /// <summary>도전 중인지</summary>
    public bool Running { get; private set; }

    /// <summary>지금 진행 상태</summary>
    public ArenaState State { get; private set; } = ArenaState.Idle;

    /// <summary>투기장이 해금됐는지 (requireUnlock 을 끄면 항상 true)</summary>
    public bool IsUnlocked => !requireUnlock || unlockedNow || (persistUnlock && PlayerPrefs.GetInt(unlockedKey, 0) == 1);

    /// <summary>이번 도전에서 이긴 횟수</summary>
    public int Wins { get; private set; }

    /// <summary>최대 연승 수 (기본 3)</summary>
    public int MaxWins => FightCount;

    /// <summary>지금 몇 번째 전투인지 (1부터. 도전 전이면 0)</summary>
    public int CurrentFight { get; private set; }

    /// <summary>지금 전투에 나온 몬스터 무리 ID (시트 MonsterGroup. 무리를 못 골랐으면 0)</summary>
    public int CurrentGroupId { get; private set; }

    /// <summary>지금 전투에 나온 몬스터 무리 이름 (UI 의 상대 이름 표시용)</summary>
    public string CurrentGroupName { get; private set; } = string.Empty;

    /// <summary>이번 도전의 전체 전투 수 (전투 목록과 최대 연승 수 중 작은 값)</summary>
    public int FightCount => Mathf.Min(fights.Count, maxWins);

    /// <summary>다음에 싸울 상대가 남았는지</summary>
    public bool HasNextFight => CurrentFight < FightCount;

    /// <summary>다음에 싸울 상대 (UI 의 상대 미리보기). 남은 상대가 없으면 false</summary>
    public bool TryGetNextFight(out Fight fight)
    {
        fight = HasNextFight ? fights[CurrentFight] : default;
        return HasNextFight;
    }

    /// <summary>index 번째(0부터) 상대 (UI 의 대진표 표시용)</summary>
    public Fight GetFight(int index) => fights[index];

    /// <summary>지금까지의 최고 연승 기록 (저장됨)</summary>
    public int BestWins => PlayerPrefs.GetInt(bestWinsKey, 0);

    /// <summary>투기장에서 이긴 전투 누적 수 (저장됨)</summary>
    public int TotalWins => PlayerPrefs.GetInt(totalWinsKey, 0);

    // ───────────── UI 가 구독하는 C# 이벤트 ─────────────

    /// <summary>투기장이 해금됨</summary>
    public event Action Unlocked;

    /// <summary>진행 상태가 바뀜</summary>
    public event Action<ArenaState> StateChanged;

    /// <summary>전투가 시작됨 (몇 번째 전투 1부터, 상대 등급)</summary>
    public event Action<int, MonsterGrade> FightStarted;

    /// <summary>한 판 이김 (이긴 횟수)</summary>
    public event Action<int> FightWon;

    /// <summary>도전이 끝나고 끝 보상을 줌 (보상 내용). Ended 보다 먼저 불린다</summary>
    public event Action<Rewards> RewardsGranted;

    /// <summary>마지막으로 준 끝 보상 (UnityEvent 로 연결한 UI 가 읽는다). 아직 없으면 null</summary>
    public Rewards LastRewards { get; private set; }

    /// <summary>도전이 끝남 (true = 전부 이김, 이긴 횟수)</summary>
    public event Action<bool, int> Ended;

    // 저장하지 않는 해금 상태 (persistUnlock 을 끈 경우)
    private bool unlockedNow;

    // 해금 판정을 위해 지켜보는 일반 전투
    private BattleController watchedBattle;

    private void Awake()
    {
        if (!chestDropper) chestDropper = FindAnyObjectByType<BattleChestDropper>();
    }

    private void OnEnable()
    {
        if (battleDemo != null) battleDemo.BattleStarted += OnAnyBattleStarted;
    }

    private void OnDisable()
    {
        // 도전 중에 꺼지면 BattleDemo 와 상자 막기를 원래대로 돌려 놓는다
        if (Running) StopArena();
        if (battleDemo != null) battleDemo.BattleStarted -= OnAnyBattleStarted;
        UnwatchBattle();
    }

    // ───────────── 해금 ─────────────

    /// <summary>투기장을 해금한다. 이미 해금돼 있으면 이벤트를 다시 부르지 않는다.</summary>
    [ContextMenu("투기장 해금")]
    public void Unlock()
    {
        bool wasUnlocked = IsUnlocked;
        unlockedNow = true;
        if (persistUnlock)
        {
            PlayerPrefs.SetInt(unlockedKey, 1);
            PlayerPrefs.Save();
        }
        if (wasUnlocked) return;
        Debug.Log("[ArenaRun] 중간보스 클리어 → 투기장 해금", this);
        Unlocked?.Invoke();
        unlocked?.Invoke();
    }

    /// <summary>해금을 되돌린다 (테스트용). 저장된 해금 기록도 지운다.</summary>
    [ContextMenu("투기장 해금 초기화")]
    public void ResetUnlock()
    {
        unlockedNow = false;
        PlayerPrefs.DeleteKey(unlockedKey);
        PlayerPrefs.Save();
    }

    // 새 전투가 열릴 때마다 불림: 투기장 밖의 전투면 승패를 지켜본다
    private void OnAnyBattleStarted(BattleController battle)
    {
        UnwatchBattle();
        if (Running || battle == null) return;
        watchedBattle = battle;
        watchedBattle.BattleEnded += OnWatchedBattleEnded;
    }

    // 지켜보던 일반 전투가 끝남: 중간보스 전투를 이겼으면 해금
    private void OnWatchedBattleEnded(bool victory)
    {
        var ended = watchedBattle;
        UnwatchBattle();
        if (victory && ended != null && ended.Setup != null && ended.Setup.Grade == MonsterGrade.MidBoss)
            Unlock();
    }

    private void UnwatchBattle()
    {
        if (watchedBattle != null) watchedBattle.BattleEnded -= OnWatchedBattleEnded;
        watchedBattle = null;
    }

    // ───────────── 도전 시작 / 중단 ─────────────

    /// <summary>UI 버튼 OnClick 연결용 (반환값 없는 StartArena)</summary>
    public void StartArenaButton() => StartArena();

    /// <summary>투기장 도전을 시작한다. 첫 전투를 바로 연다. 잠겨 있거나 설정이 비어 있으면 false.</summary>
    public bool StartArena()
    {
        if (battleDemo == null)
        {
            Debug.LogError("[ArenaRun] Battle Demo 를 넣어 주세요.", this);
            return false;
        }
        if (FightCount == 0)
        {
            Debug.LogError("[ArenaRun] 전투 상대(fights)가 비어 있습니다.", this);
            return false;
        }
        if (!IsUnlocked)
        {
            Debug.LogWarning("[ArenaRun] 아직 투기장이 잠겨 있습니다. 중간보스를 먼저 이기세요.", this);
            return false;
        }
        if (Running) StopArena();

        if (resetPlayerOnStart && playerStatus != null) playerStatus.ResetStatus();

        // 투기장 전투는 해금 판정 대상이 아니다
        UnwatchBattle();

        Running = true;
        Wins = 0;
        CurrentFight = 0;
        battleDemo.HoldResultEvents = true;
        battleDemo.Finished += OnBattleFinished;
        // 투기장 전투에서는 전투마다 나오는 상자를 막는다 (보상은 끝날 때 한 번에)
        if (chestDropper != null) chestDropper.Suppressed = true;
        LastRewards = null;
        SetState(ArenaState.Fighting);
        BeginNextFight();
        return true;
    }

    /// <summary>도전을 조용히 중단한다 (Ended 를 부르지 않고 기록도 남기지 않는다). 지도 쪽 이벤트 막기를 푼다.</summary>
    public void StopArena()
    {
        StopAllCoroutines();
        if (battleDemo != null)
        {
            battleDemo.Finished -= OnBattleFinished;
            battleDemo.HoldResultEvents = false;
        }
        if (chestDropper != null) chestDropper.Suppressed = false;
        Running = false;
        if (State == ArenaState.Fighting) SetState(ArenaState.Idle);
    }

    /// <summary>
    /// 도전을 그만두고 지금까지 이긴 횟수로 끝낸다 (Ended(false, 승리 수)).
    /// 전투 화면은 UI 가 닫는다. 진행 중인 전투는 결과 없이 버려진다.
    /// </summary>
    public void Retreat()
    {
        if (!Running) return;
        Finish(false, ArenaState.Retreated);
    }

    // ───────────── 진행 ─────────────

    // 다음 상대와 전투를 연다. HP 는 이전 전투가 끝난 상태 그대로다.
    private void BeginNextFight()
    {
        Fight fight = fights[CurrentFight];
        CurrentFight++;

        // 그 등급의 무리 중 하나를 라운드와 상관없이 무작위로 고른다
        var dm = DataManager.Instance;
        if (dm != null && dm.TryPickMonsterGroup(fight.grade, out MonsterGroupRecord group))
        {
            CurrentGroupId = group.id;
            CurrentGroupName = group.displayName;
            Debug.Log($"[ArenaRun] {CurrentFight}/{FightCount} 번째 전투 ({fight.grade} · 무리 {group.id} {group.displayName})", this);
            battleDemo.BeginGroup(group.id, fight.grade, group.minRound);
        }
        else
        {
            // 그 등급 무리가 시트에 없으면 스포너 기본 무리로 대신 싸운다
            CurrentGroupId = 0;
            CurrentGroupName = string.Empty;
            Debug.LogWarning($"[ArenaRun] {fight.grade} 등급 몬스터 무리가 없어 스포너 기본 무리로 전투합니다. 시트 MonsterGroup 탭을 확인하세요.", this);
            battleDemo.Begin(0, fight.grade);
        }

        FightStarted?.Invoke(CurrentFight, fight.grade);
        fightStarted?.Invoke(CurrentFight);
    }

    // 결과 버튼을 눌러 전투가 끝남: 이기면 기록 후 바로 다음 전투, 지면 도전 끝
    private void OnBattleFinished(bool victory)
    {
        if (!Running) return;

        if (!victory)
        {
            Finish(false, ArenaState.Failed);
            return;
        }

        Wins++;
        PlayerPrefs.SetInt(totalWinsKey, TotalWins + 1);
        SaveBest();
        FightWon?.Invoke(Wins);
        fightWon?.Invoke(Wins);

        if (!HasNextFight)
        {
            Finish(true, ArenaState.Cleared);
            return;
        }

        // BattleDemo.Finish 가 이 이벤트 뒤에 무대의 몬스터를 지우므로, 한 프레임 뒤에 다음 전투를 연다
        StartCoroutine(BeginNextFightLater());
    }

    private IEnumerator BeginNextFightLater()
    {
        yield return null;
        if (Running) BeginNextFight();
    }

    // 도전 끝: 지도 쪽 이벤트 막기를 풀고, 쓰러지지 않았으면 끝 보상을 준 뒤 결과를 알린다
    private void Finish(bool allWon, ArenaState endState)
    {
        int wins = Wins;
        StopArena();
        // 완주는 BattleDemo.Finish 안에서 끝나므로, 이번 결과 버튼이 지도 쪽 won 이벤트(칸 완료)를 부르지 않게
        // 한 프레임 더 막아 둔다. 패배는 평소 패배 흐름(lost → 런 종료)을 그대로 타도록 바로 푼다.
        if (endState == ArenaState.Cleared && battleDemo != null)
        {
            battleDemo.HoldResultEvents = true;
            StartCoroutine(ReleaseResultEventsLater());
        }
        PlayerPrefs.Save();
        SetState(endState);
        Debug.Log($"[ArenaRun] 투기장 {endState} · {wins}승 (최고 {BestWins}승)", this);

        if (grantEndRewards && endState != ArenaState.Failed && wins > 0)
        {
            LastRewards = GrantRewards(wins);
            RewardsGranted?.Invoke(LastRewards);
            rewardsGranted?.Invoke(wins);
        }

        Ended?.Invoke(allWon, wins);
        if (allWon) cleared?.Invoke(wins);
        else failed?.Invoke(wins);
    }

    // 완주 뒤 한 프레임 막아 둔 지도 쪽 이벤트를 푼다 (그 사이 새 도전이 시작됐으면 그대로 둔다)
    private IEnumerator ReleaseResultEventsLater()
    {
        yield return null;
        if (!Running && battleDemo != null) battleDemo.HoldResultEvents = false;
    }

    // ───────────── 끝 보상 ─────────────

    // 승리 수만큼 누적으로 보상을 준다: 1승 이상 골드, 2승 이상 아이템, 3승 무기
    private Rewards GrantRewards(int wins)
    {
        var result = new Rewards { Wins = wins };

        // 골드: BattleDemo 의 이번 판 지갑에 넣는다
        if (rewardGold > 0 && battleDemo != null && battleDemo.Gold != null)
        {
            battleDemo.Gold.Deposit(rewardGold);
            result.Gold = rewardGold;
        }
        else if (rewardGold > 0)
            Debug.LogWarning("[ArenaRun] 골드 지갑(BattleDemo.Gold)이 없어 골드 보상을 건너뜁니다.", this);

        if (wins >= 2) GiveRandomItem(rewardItemTier, weaponOnly: false, result);
        if (wins >= 3) GiveRandomItem(rewardWeaponTier, weaponOnly: true, result);

        Debug.Log($"[ArenaRun] 끝 보상 · 골드 {result.Gold}, 아이템 {result.Items.Count}개, 자리 없음 {result.Failed.Count}개", this);
        return result;
    }

    // tier 등급에서 아이템 하나를 무작위로 골라 가방에 넣는다 (weaponOnly = 무기만, 아니면 소모품·이벤트 아이템 제외)
    private void GiveRandomItem(ItemTier tier, bool weaponOnly, Rewards result)
    {
        var dm = DataManager.Instance;
        var bag = PlayerBag.Instance;
        if (dm == null || bag == null)
        {
            Debug.LogWarning("[ArenaRun] DataManager 또는 PlayerBag 이 없어 아이템 보상을 건너뜁니다.", this);
            return;
        }

        var pool = dm.GetItemsByTier(tier).FindAll(i => i != null && (weaponOnly
            ? i.Data.category == ItemCategory.Weapon
            : i.Data.category != ItemCategory.Consumable && i.Data.category != ItemCategory.Event));
        if (pool.Count == 0)
        {
            Debug.LogWarning($"[ArenaRun] {tier} 등급에 줄 수 있는 {(weaponOnly ? "무기" : "아이템")}가 없습니다.", this);
            return;
        }

        ItemData item = pool[UnityEngine.Random.Range(0, pool.Count)];
        if (bag.TryAddItem(item)) result.Items.Add(item);
        else result.Failed.Add(item);
    }

    // 상태를 바꾸고 알린다
    private void SetState(ArenaState next)
    {
        if (State == next) return;
        State = next;
        StateChanged?.Invoke(next);
    }

    // 이번 도전 승리 수가 최고 기록보다 크면 저장한다
    private void SaveBest()
    {
        if (Wins > BestWins) PlayerPrefs.SetInt(bestWinsKey, Wins);
    }
}
