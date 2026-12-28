using System;
using System.Collections;
using System.Collections.Generic;
using OZGL4.BattleCore;
using UnityEngine;
#if UNITY_EDITOR
using PlayerPrefs = OZGL4.Save.EditorGamePrefs;
#endif
using UnityEngine.Events;

/// <summary>
/// 투기장 규칙. BattleDemo 하나로 전투를 연속으로 이어 간다. 화면은 그리지 않고, UI 는 아래 API·이벤트에 연결만 한다.
///
/// 규칙 (수치는 Inspector 에서 조정)
/// - 해금: 일반 진행(투기장 밖)에서 중간보스 전투를 이기면 열린다 (IsUnlocked / Unlocked 이벤트). 잠겨 있으면 StartArena 가 거절한다.
///   기본은 그 런에서만 열린다 (persistUnlock 끔). 새 런이 시작되면 다시 잠긴다.
/// - 입장: 한 런에 한 번 (oncePerRun). 완주·그만두기·패배 어느 쪽으로 끝나도 그 런에서는 다시 못 들어간다.
///   새 런 시작(PlayerStatus.StatusReset, GameFlow.NewGame 에서 불림) 또는 ResetForNewRun() 으로 다시 들어갈 수 있다.
///   UI 버튼은 CanEnter / AvailabilityChanged 로 켜고 끈다.
/// - 상대: 1전 일반 → 2전 엘리트 → 3전 중간보스 (기본값). 전투마다 몬스터 무리 시트에서 그 등급(grade)의 무리를
///   라운드와 상관없이 무작위로 하나 고른다.
/// - 최대 3연승. 3전을 모두 이기면 Cleared 로 끝난다.
/// - 연속 전투: 이기면 바로 다음 전투가 열린다 (결과 버튼 BattleDemo.Finish 다음 프레임).
/// - 전투 사이에 HP 를 회복하지 않는다. MP 채우기·방어도 초기화는 평소처럼 전투 턴 규칙이 한다.
/// - 한 번이라도 지면 그 자리에서 끝난다 (Failed). Retreat() 로 중간에 그만두면 그때까지의 승리로 끝난다 (Retreated).
/// - 기록: 이번 도전 승리(Wins), 최고 기록(BestWins), 누적 승리(TotalWins). 최고·누적은 PlayerPrefs 에 저장.
/// - 보상: 투기장 전투 중에는 전투마다 나오는 상자(BattleChestDropper)를 막고, 도전이 끝난 뒤 승리 수만큼 한 번에 준다.
///   승리 수별 보상 목록(winRewards): Element 0 = 1승, 1 = 2승, 2 = 3승. 이긴 수까지의 보상을 모두 더해서 준다.
///   기본값: 1승 골드 30 / 2승 Tier2 무작위 아이템 / 3승 Tier3 무작위 무기 (Inspector 에서 골드·아이템 종류·등급·ID·개수 조정).
///   완주(Cleared)·그만두기(Retreated)는 보상을 주고, 패배(Failed, 쓰러짐)는 주지 않는다.
///   결과는 RewardsGranted 이벤트로 알려 UI 가 보상 창을 띄울 수 있게 한다.
///
/// 연결
/// - 같은 씬의 BattleDemo 를 넣는다 (BattleChestDropper 는 비우면 씬에서 찾는다).
/// - UI 의 투기장 버튼: AvailabilityChanged 이벤트(또는 CanEnter)로 버튼을 켜고 끄고, OnClick 에 StartArenaButton() 을 연결한다.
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
        // 12/22 전찬우 · 다음 전투 전 정산 선택 대기. AI 검토 시 사용자에게 공유
        Intermission,
    }

    /// <summary>끝 보상 내용 (UI 보상 창 표시용)</summary>
    public sealed class Rewards
    {
        // 12/22 전찬우 · 지도 입장은 승리별 상자만 만들고 전리품 확정 전에는 직접 지급하지 않음. AI 검토 시 사용자에게 공유
        public sealed class Prize
        {
            public int Gold;
            public readonly List<ItemData> Drops = new();
        }
        public readonly List<Prize> Boxes = new();
        internal bool Pack(ItemData item)
        {
            if (Boxes.Count==0) return false;
            Boxes[Boxes.Count-1].Drops.Add(item);
            return true;
        }

        /// <summary>이긴 횟수</summary>
        public int Wins;
        /// <summary>실제로 들어간 골드</summary>
        public int Gold;
        /// <summary>가방에 들어간 아이템</summary>
        public readonly List<ItemData> Items = new List<ItemData>();
        /// <summary>가방에 자리가 없어 받지 못한 아이템</summary>
        public readonly List<ItemData> Failed = new List<ItemData>();
    }

    /// <summary>끝 보상 아이템 종류</summary>
    public enum RewardItemKind
    {
        /// <summary>그 등급의 아이템 중 무작위 1개 (소모품·이벤트 아이템 제외)</summary>
        RandomItem,
        /// <summary>그 등급의 무기 중 무작위 1개</summary>
        RandomWeapon,
        /// <summary>아이템 ID 로 정한 아이템</summary>
        SpecificItem,
    }

    /// <summary>끝 보상 아이템 한 줄 (종류, 등급 또는 ID, 개수)</summary>
    [Serializable]
    public struct RewardItem
    {
        [Tooltip("RandomItem = 등급 무작위 아이템(소모품·이벤트 제외) / RandomWeapon = 등급 무작위 무기 / SpecificItem = 아이템 ID 지정")]
        public RewardItemKind kind;
        [Tooltip("RandomItem · RandomWeapon 일 때 고를 등급")]
        public ItemTier tier;
        [Tooltip("SpecificItem 일 때 줄 아이템 ID (아이템 시트 id)")]
        public int itemId;
        [Tooltip("몇 개 줄지 (무작위 종류는 개수만큼 따로 뽑는다)")]
        [Min(1)] public int count;
    }

    /// <summary>승리 수 한 단계의 보상 (골드 + 아이템 목록)</summary>
    [Serializable]
    public sealed class WinReward
    {
        [Tooltip("이 승리 수에 도달하면 주는 골드")]
        [Min(0)] public int gold;
        [Tooltip("이 승리 수에 도달하면 주는 아이템 목록")]
        public List<RewardItem> items = new List<RewardItem>();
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
    [Tooltip("켜면 해금 상태를 PlayerPrefs 에 저장해 새 런·게임 재시작 후에도 유지한다. 끄면 그 런에서만 열리고 새 런이 시작되면 다시 잠긴다")]
    [SerializeField] private bool persistUnlock = false;
    [SerializeField] private string unlockedKey = "Arena.Unlocked";

    [Header("입장 제한")]
    [Tooltip("켜면 한 런에 한 번만 들어갈 수 있다 (완주·그만두기·패배 모두 1회 사용). 끄면 해금돼 있는 동안 몇 번이든 들어간다 (테스트용)")]
    [SerializeField] private bool oncePerRun = true;

    [Header("끝 보상 (Element 0 = 1승, 1 = 2승, 2 = 3승)")]
    [Tooltip("끄면 ArenaRun 은 보상을 주지 않는다 (지도 이벤트 RunFlow 가 따로 보상을 줄 때 끈다)")]
    [SerializeField] private bool grantEndRewards = true;
    [Tooltip("승리 수별 보상. Element 0 = 1번 이겼을 때, 1 = 2번, 2 = 3번. 끝날 때 이긴 수까지의 보상을 모두 더해서 준다 (예: 2승이면 0 + 1)")]
    [SerializeField] private List<WinReward> winRewards = DefaultWinRewards();

    [Header("기록 (PlayerPrefs 키)")]
    [SerializeField] private string bestWinsKey = "Arena.BestWins";
    [SerializeField] private string totalWinsKey = "Arena.TotalWins";

    [Header("UI 연결용 UnityEvent")]
    [Tooltip("투기장이 해금됨 (UI 의 투기장 버튼 켜기)")]
    [SerializeField] private UnityEvent unlocked;
    [Tooltip("지금 들어갈 수 있는지가 바뀜 (true = 입장 가능). 투기장 버튼의 interactable / SetActive 에 연결")]
    [SerializeField] private UnityEvent<bool> availabilityChanged;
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

    /// <summary>이번 런에서 투기장에 이미 들어갔는지 (새 런이 시작되면 false 로 돌아간다. 저장하지 않음)</summary>
    public bool UsedThisRun { get; private set; }

    /// <summary>지금 투기장에 들어갈 수 있는지 (해금됨 + 이번 런에 아직 안 들어감 + 도전 중 아님). 투기장 버튼 켜기용</summary>
    public bool CanEnter => IsUnlocked && !(oncePerRun && UsedThisRun) && !Running;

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

    /// <summary>지금 들어갈 수 있는지(CanEnter)가 바뀜</summary>
    public event Action<bool> AvailabilityChanged;

    /// <summary>전투가 시작됨 (몇 번째 전투 1부터, 상대 등급)</summary>
    public event Action<int, MonsterGrade> FightStarted;

    /// <summary>한 판 이김 (이긴 횟수)</summary>
    public event Action<int> FightWon;

    // 12/22 전찬우 · 화면에서 같은 인스펙터 보상표를 읽고 선택할 때만 다음 경기 진행. AI 검토 시 사용자에게 공유
    public event Action RoundBreak;
    public WinReward RewardAt(int index) =>
        winRewards != null && index >= 0 && index < winRewards.Count ? winRewards[index] : null;

    public bool ContinueArena()
    {
        if (!Running || State != ArenaState.Intermission || !HasNextFight) return false;
        SetState(ArenaState.Fighting);
        StartCoroutine(BeginNextFightLater());
        return true;
    }

    /// <summary>도전이 끝나고 끝 보상을 줌 (보상 내용). Ended 보다 먼저 불린다</summary>
    public event Action<Rewards> RewardsGranted;

    /// <summary>마지막으로 준 끝 보상 (UnityEvent 로 연결한 UI 가 읽는다). 아직 없으면 null</summary>
    public Rewards LastRewards { get; private set; }
    internal bool PackForLoot { get; set; }

    /// <summary>도전이 끝남 (true = 전부 이김, 이긴 횟수)</summary>
    public event Action<bool, int> Ended;

    // 저장하지 않는 해금 상태 (persistUnlock 을 끈 경우)
    private bool unlockedNow;

    // 해금 판정을 위해 지켜보는 일반 전투
    private BattleController watchedBattle;

    // 새 런 시작을 알아채려고 StatusReset 을 구독 중인 플레이어
    private PlayerStatus hookedPlayer;

    // 도전 시작 때 ArenaRun 이 직접 부른 ResetStatus 는 새 런으로 치지 않기 위한 표시
    private bool resettingPlayerForArena;

    // 마지막으로 UI 에 알린 입장 가능 여부 (같은 값이면 다시 알리지 않는다)
    private bool? lastAvailable;

    private void Awake()
    {
        if (!chestDropper) chestDropper = FindAnyObjectByType<BattleChestDropper>();
    }

    private void OnEnable()
    {
        if (battleDemo != null) battleDemo.BattleStarted += OnAnyBattleStarted;
        HookPlayer();
    }

    private void Start()
    {
        // 플레이어는 실행 중에 생성되므로 모든 Awake 가 끝난 뒤 한 번 더 찾는다
        HookPlayer();
        NotifyAvailability();
    }

    private void OnDisable()
    {
        // 도전 중에 꺼지면 BattleDemo 와 상자 막기를 원래대로 돌려 놓는다
        if (Running) StopArena();
        if (battleDemo != null) battleDemo.BattleStarted -= OnAnyBattleStarted;
        UnwatchBattle();
        UnhookPlayer();
    }

    // ───────────── 새 런 감지 ─────────────

    // 플레이어의 StatusReset(새 게임 시작 때 GameFlow.NewGame → ResetStatus 에서 불림)을 구독한다
    private void HookPlayer()
    {
        PlayerStatus target = playerStatus != null ? playerStatus : FindAnyObjectByType<PlayerStatus>();
        if (target == hookedPlayer) return;
        UnhookPlayer();
        hookedPlayer = target;
        if (hookedPlayer != null) hookedPlayer.StatusReset += OnPlayerStatusReset;
    }

    private void UnhookPlayer()
    {
        if (hookedPlayer != null) hookedPlayer.StatusReset -= OnPlayerStatusReset;
        hookedPlayer = null;
    }

    // 플레이어 상태가 처음으로 돌아감 = 새 런 시작. 투기장이 직접 부른 초기화는 무시한다
    private void OnPlayerStatusReset()
    {
        if (resettingPlayerForArena) return;
        ResetForNewRun();
    }

    /// <summary>
    /// 새 런 시작 처리: 이번 런 입장 기록을 지우고, 해금을 저장하지 않는 설정이면 해금도 다시 잠근다.
    /// 플레이어 StatusReset 으로 자동으로 불린다. 다른 새 게임 코드에서 직접 불러도 된다.
    /// </summary>
    public void ResetForNewRun()
    {
        if (Running) StopArena();
        UsedThisRun = false;
        if (!persistUnlock) unlockedNow = false;
        Wins = 0;
        CurrentFight = 0;
        SetState(ArenaState.Idle);
        NotifyAvailability();
    }

    /// <summary>이번 런에서 해금했는지 (판 저장용)</summary>
    internal bool UnlockedThisRun => unlockedNow;

    /// <summary>저장된 판의 해금과 입장 기록으로 맞춘다. 해금 이벤트는 다시 부르지 않는다</summary>
    internal void RestoreRun(bool wasUnlocked, bool used)
    {
        unlockedNow = wasUnlocked;
        UsedThisRun = used;
        NotifyAvailability();
    }

    /// <summary>이번 런 입장 기록만 지운다 (테스트용. 해금 상태는 그대로)</summary>
    [ContextMenu("투기장 재입장 초기화")]
    public void ResetEntry()
    {
        UsedThisRun = false;
        NotifyAvailability();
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
        NotifyAvailability();
    }

    /// <summary>해금을 되돌린다 (테스트용). 저장된 해금 기록도 지운다.</summary>
    [ContextMenu("투기장 해금 초기화")]
    public void ResetUnlock()
    {
        unlockedNow = false;
        PlayerPrefs.DeleteKey(unlockedKey);
        PlayerPrefs.Save();
        NotifyAvailability();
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

    /// <summary>투기장 도전을 시작한다. 첫 전투를 바로 연다. 잠겨 있거나, 이번 런에 이미 들어갔거나, 설정이 비어 있으면 false.</summary>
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
        if (oncePerRun && UsedThisRun)
        {
            Debug.LogWarning("[ArenaRun] 이번 런에서는 이미 투기장에 들어갔습니다. 새 런에서 다시 들어갈 수 있습니다.", this);
            return false;
        }
        // 12/22 전찬우 · 중복 입력이 진행 중인 도전을 다시 시작하지 않도록 차단. AI 검토 시 사용자에게 공유
        // if (Running) StopArena();
        if (Running || !battleDemo.isActiveAndEnabled) return false;

        // 이번 런 입장 1회 사용 (완주·그만두기·패배 모두 여기서 소모된다)
        UsedThisRun = true;
        HookPlayer();

        PlayerStatus player = playerStatus != null ? playerStatus : hookedPlayer;
        if (resetPlayerOnStart && player != null)
        {
            // 투기장이 부른 초기화는 새 런 감지에 걸리지 않게 막아 둔다
            resettingPlayerForArena = true;
            try { player.ResetStatus(); }
            finally { resettingPlayerForArena = false; }
        }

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
        // 12/22 전찬우 · 정산 대기 중에도 종료 상태 정리. AI 검토 시 사용자에게 공유
        // if (State == ArenaState.Fighting) SetState(ArenaState.Idle);
        if (State is ArenaState.Fighting or ArenaState.Intermission) SetState(ArenaState.Idle);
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
    // 12/22 전찬우 · F1 연습 승수 저장 차단 · AI 검토 시 사용자에게 공유
    internal Func<bool> CanRecordWins { get; set; }

    private void OnBattleFinished(bool victory)
    {
        if (!Running) return;

        if (!victory)
        {
            Finish(false, ArenaState.Failed);
            return;
        }

        Wins++;
        // 12/22 전찬우 · 연습 시 이번 도전 승수만 반영 · AI 검토 시 사용자에게 공유
        // PlayerPrefs.SetInt(totalWinsKey, TotalWins + 1);
        // SaveBest();
        if (CanRecordWins?.Invoke() ?? true)
        {
            PlayerPrefs.SetInt(totalWinsKey, TotalWins + 1);
            SaveBest();
        }
        FightWon?.Invoke(Wins);
        fightWon?.Invoke(Wins);

        if (!HasNextFight)
        {
            Finish(true, ArenaState.Cleared);
            return;
        }

        // 12/22 전찬우 · 전용 화면이 없는 테스트 씬은 기존 자동 연전 유지. AI 검토 시 사용자에게 공유
        if (RoundBreak != null)
        {
            SetState(ArenaState.Intermission);
            RoundBreak.Invoke();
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

    // 기본 승리 수별 보상: 1승 골드 30 / 2승 Tier2 무작위 아이템 / 3승 Tier3 무작위 무기
    private static List<WinReward> DefaultWinRewards()
    {
        return new List<WinReward>
        {
            new WinReward { gold = 30 },
            new WinReward { gold = 80, items = { new RewardItem { kind = RewardItemKind.RandomItem, tier = ItemTier.Tier2, count = 1 } } },
            new WinReward { gold = 150, items = { new RewardItem { kind = RewardItemKind.RandomWeapon, tier = ItemTier.Tier3, count = 1 } } },
        };
    }

    // 컴포넌트를 처음 붙이거나 Reset 할 때 기본 보상을 채운다
    private void Reset()
    {
        winRewards = DefaultWinRewards();
    }

    // Inspector 값 확인: 보상 목록이 비면 기본값으로 채우고, 최대 연승보다 짧으면 경고한다
    private void OnValidate()
    {
        if (winRewards == null || winRewards.Count == 0) winRewards = DefaultWinRewards();
        if (winRewards.Count < FightCount)
            Debug.LogWarning($"[ArenaRun] 끝 보상 목록({winRewards.Count}개)이 최대 연승({FightCount})보다 짧습니다. 없는 승리 수는 보상이 없습니다.", this);
    }

    // 승리 수만큼 누적으로 보상을 준다: Element 0 ~ (wins - 1) 의 골드·아이템을 모두 더해서 지급
    private Rewards GrantRewards(int wins)
    {
        var result = new Rewards { Wins = wins };
        int count = Mathf.Min(wins, winRewards != null ? winRewards.Count : 0);

        // 12/22 전찬우 · 같은 보상표를 한 번만 추첨. 독립 테스트의 직접 지급 경로 보존. AI 검토 시 사용자에게 공유
        if (PackForLoot)
        {
            for (int i = 0; i < count; ++i)
            {
                var row = winRewards[i];
                if (row == null) continue;
                result.Boxes.Add(new Rewards.Prize { Gold = Mathf.Max(0, row.gold) });
                if (row.items != null) foreach (var entry in row.items) GiveRewardItem(entry, result);
            }
            return result;
        }

        // 골드: 도달한 승리 수까지의 골드를 합쳐 한 번에 넣는다
        int gold = 0;
        for (int i = 0; i < count; i++)
            if (winRewards[i] != null) gold += winRewards[i].gold;
        if (gold > 0 && battleDemo != null && battleDemo.Gold != null)
        {
            // BattleDemo 의 이번 판 지갑 (RunSession 과 같은 지갑)
            battleDemo.Gold.Deposit(gold);
            result.Gold = gold;
        }
        else if (gold > 0)
            Debug.LogWarning("[ArenaRun] 골드 지갑(BattleDemo.Gold)이 없어 골드 보상을 건너뜁니다.", this);

        // 아이템: 도달한 승리 수까지의 아이템 줄을 차례로 지급
        for (int i = 0; i < count; i++)
        {
            if (winRewards[i] == null || winRewards[i].items == null) continue;
            foreach (var entry in winRewards[i].items)
                GiveRewardItem(entry, result);
        }

        Debug.Log($"[ArenaRun] 끝 보상 ({wins}승) · 골드 {result.Gold}, 아이템 {result.Items.Count}개, 자리 없음 {result.Failed.Count}개", this);
        return result;
    }

    // 보상 아이템 한 줄을 개수만큼 지급한다
    private void GiveRewardItem(RewardItem entry, Rewards result)
    {
        int times = Mathf.Max(1, entry.count);
        for (int n = 0; n < times; n++)
        {
            switch (entry.kind)
            {
                case RewardItemKind.RandomItem:
                    GiveRandomItem(entry.tier, weaponOnly: false, result);
                    break;
                case RewardItemKind.RandomWeapon:
                    GiveRandomItem(entry.tier, weaponOnly: true, result);
                    break;
                case RewardItemKind.SpecificItem:
                    GiveSpecificItem(entry.itemId, result);
                    break;
            }
        }
    }

    // 아이템 ID 로 정한 아이템을 가방에 넣는다
    private void GiveSpecificItem(int itemId, Rewards result)
    {
        var dm = DataManager.Instance;
        var bag = PlayerBag.Instance;
        if (dm == null || bag == null)
        {
            Debug.LogWarning("[ArenaRun] DataManager 또는 PlayerBag 이 없어 아이템 보상을 건너뜁니다.", this);
            return;
        }
        if (!dm.TryGetItem(itemId, out ItemData item) || item == null)
        {
            Debug.LogWarning($"[ArenaRun] 아이템 ID {itemId} 가 아이템 시트에 없습니다.", this);
            return;
        }
        // 12/22 전찬우 · 지정 아이템도 상자와 가방에 이중 지급하지 않도록 분기. AI 검토 시 사용자에게 공유
        if (result.Pack(item)) return;
        if (bag.TryAddItem(item)) result.Items.Add(item);
        else result.Failed.Add(item);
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
        // 해금하지 않은 아이템은 후보에서 제외
        pool.RemoveAll(i => !WeaponTiers.InSupply(i.Data) || !OZGL4.Growth.RunGrowth.CanAppear(i.Data.id));
        // 이미 가진 맥동 코어는 후보에서 제외
        pool.RemoveAll(i => ItemSupplyTable.CoreOwned(i.Data, bag.Inventory));
        if (pool.Count == 0)
        {
            Debug.LogWarning($"[ArenaRun] {tier} 등급에 줄 수 있는 {(weaponOnly ? "무기" : "아이템")}가 없습니다.", this);
            return;
        }

        ItemData item = pool[UnityEngine.Random.Range(0, pool.Count)];
        // 12/22 전찬우 · 무작위 아이템은 정산 시 상자에 담고 가방 배치는 전리품 화면에서 처리. AI 검토 시 사용자에게 공유
        if (result.Pack(item)) return;
        if (bag.TryAddItem(item)) result.Items.Add(item);
        else result.Failed.Add(item);
    }

    // 상태를 바꾸고 알린다
    private void SetState(ArenaState next)
    {
        if (State == next) return;
        State = next;
        StateChanged?.Invoke(next);
        NotifyAvailability();
    }

    // 입장 가능 여부(CanEnter)가 지난번 알림과 달라졌을 때만 UI 에 알린다
    private void NotifyAvailability()
    {
        bool now = CanEnter;
        if (lastAvailable.HasValue && lastAvailable.Value == now) return;
        lastAvailable = now;
        AvailabilityChanged?.Invoke(now);
        availabilityChanged?.Invoke(now);
    }

    // 이번 도전 승리 수가 최고 기록보다 크면 저장한다
    private void SaveBest()
    {
        if (Wins > BestWins) PlayerPrefs.SetInt(bestWinsKey, Wins);
    }
}
