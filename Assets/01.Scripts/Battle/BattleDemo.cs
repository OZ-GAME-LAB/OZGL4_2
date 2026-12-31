using System;
using OZGL4.Monsters.Knights;
using System.Collections.Generic;
using OZGL4.BattleCore;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 전투 연결 담당 (씬에 붙는 유일한 전투 컴포넌트).
/// 직접 규칙을 계산하거나 화면을 그리지 않고, 세 부분을 만들어 이어 주기만 한다.
///
/// - BattleStage      : 몬스터 생성·체력바 (MonsterSpawner)
/// - BattleController : 전투 순서와 승패 (씬 오브젝트 참조 없음, 이벤트로 알림)
/// - 적 쪽 (IEnemySide): 몬스터 담당의 MonsterEncounter. 몬스터 데이터가 부족하면 단순 규칙(SimpleEnemySide)
/// - BattleScreen     : 버튼·체력바 글자 갱신
///
/// 흐름: Begin(칸) → Stage 가 몬스터 생성 → BattleSetup → 적 쪽 선택 → Controller 시작 → Stage·Screen 이 이벤트 구독
///       → 버튼 입력은 Controller 명령으로 → 결과 버튼(Finish) → won / lost 이벤트 (RunFlow 가 받음)
/// </summary>
public sealed class BattleDemo : MonoBehaviour
{
    [SerializeField] private PlayerStatus _playerStatus;
    [Tooltip("몬스터가 하나도 생성되지 않았을 때 쓰는 가상의 적 HP / 플레이어 공격 피해")]
    [SerializeField, Min(1)] private int enemyHP = 40, attack = 5;
    [Tooltip("방어 버튼 방어도 / 가상의 적 공격력")]
    [SerializeField, Min(0)] private int blockAmount = 5, enemyAttack = 16;
    [SerializeField] private OverheadHealthBar playerBar, enemyBar;
    [SerializeField] private Button attackButton, blockButton, turnEndButton, restartButton;
    [SerializeField] private TMP_Text restartText;
    [SerializeField] private UnityEvent won, lost;
    [Tooltip("전투 시작 시 스폰 지점에 몬스터를 생성할 스포너 (선택)")]
    [SerializeField] private MonsterSpawner monsterSpawner;
    [SerializeField] private KnightCatalog knightCatalog;
    private MonsterRecord[] knightRows;
    internal bool FiveSeatPractice { get; private set; }
    public KnightCatalog Knights => knightCatalog;
    [Tooltip("켜면 몬스터 담당의 MonsterEncounter(시트 행동·특수 패턴)로 싸운다. 데이터가 부족하면 자동으로 단순 규칙을 쓴다")]
    [SerializeField] private bool useMonsterEncounter = true;
    [Tooltip("이번 판 시작 골드 (몬스터 골드 훔치기용)")]
    [SerializeField, Min(0)] private int startGold = 0;

    /// <summary>지금 전투의 진행. 다른 코드는 여기 이벤트를 구독해서 전투 상황을 받는다.</summary>
    public BattleController Battle { get; private set; }

    /// <summary>지금 전투의 몬스터 무대 (몬스터 오브젝트가 필요한 연출용)</summary>
    public BattleStage Stage => stage;

    /// <summary>이번 판 골드 지갑</summary>
    public RunGold Gold { get; private set; }
    internal BattleRewards Rewards { get; private set; }

    // [Tooltip("맥동 코어를 장착했을 때 전리품에 관이 나올 확률(%)")]
    // [SerializeField, Range(0, 100)] private int pipeChance = 75;
    // internal int PipeChance => pipeChance;
    [Tooltip("맥동 코어가 있을 때 전투 전리품에 추가로 주는 관 개수")]
    [SerializeField, Range(0, 4)] private int pipeCount = 2;
    internal int PipeCount => pipeCount;

    /// <summary>지금 전투가 MonsterEncounter 로 돌아가는지 (false 면 단순 규칙)</summary>
    public bool UsingEncounter { get; private set; }
    internal bool IsTrial { get; private set; }
    // 12/18 전찬우 수정 · 현재 전투의 행동 예고 연결
    // 후속 AI 인계 · 이 파일 검토 시 사용자에게 변경 내용과 이유 안내
    internal EncounterEnemySide EncounterPreview { get; private set; }

    /// <summary>
    /// 켜 두면 결과 버튼(Finish)이 won / lost UnityEvent 를 부르지 않는다 (Finished C# 이벤트는 그대로 불린다).
    /// 투기장(ArenaRun)처럼 전투가 끝나도 지도로 돌아가지 않고 다음 전투를 이어 갈 때 쓴다.
    /// </summary>
    public bool HoldResultEvents { get; set; }

    /// <summary>새 전투가 시작됨. 연출·플레이어 쪽은 여기서 새 Battle 의 이벤트를 구독한다.</summary>
    public event Action<BattleController> BattleStarted;

    /// <summary>결과 버튼을 눌러 전투를 마침 (true = 승리). UnityEvent won / lost 와 같은 순간에 불린다.</summary>
    public event Action<bool> Finished;

    private BattleStage stage;
    private BattleScreen screen;
    private IBattlePlayer battlePlayer;

    // 12/18 신영준 추가 · 생성하는 쪽(PlayerSpawner)이 Awake 전에 넘김
    public void InitPlayer(PlayerStatus playerStatus)
    {
        _playerStatus = playerStatus;
    }

    private void Awake()
    {
        if (!_playerStatus)
        {
            Debug.LogError("Assign Player Status on BattleDemo.", this);
            if (attackButton) attackButton.interactable = false;
            if (turnEndButton) turnEndButton.interactable = false;
            if (blockButton) blockButton.interactable = false;
            enabled = false;
            return;
        }

#if UNITY_EDITOR
        if (!knightCatalog) knightCatalog = UnityEditor.AssetDatabase.LoadAssetAtPath<KnightCatalog>(KnightCatalogPath);
#endif
        battlePlayer = new PlayerStatusBattleAdapter(_playerStatus);
        Gold = new RunGold(startGold);
        stage = new BattleStage(monsterSpawner);
        screen = new BattleScreen(_playerStatus, playerBar, enemyBar,
            attackButton, blockButton, turnEndButton, restartButton, restartText);
        screen.ListenPlayer();

        // 12/18 신영준 추가 · 플레이어 연출(PlayerBattlePresenter)에 씬 참조(BattleDemo)를 넘김
        if (_playerStatus.TryGetComponent(out PlayerBattlePresenter playerPresenter))
        {
            playerPresenter.Init(this);
        }
    }

    private void OnDestroy()
    {
        EndCurrentBattle();
        screen?.StopListeningPlayer();
    }

    // 전투 단독 씬(BattleTest)에서는 시작하자마자 전투를 연다.
    // GameFlow 가 있는 씬(MapBattleTest)에서는 GameFlow.ShowBattle() 이 Begin() 을 부르므로 여기서는 열지 않는다.
    // (둘 다 부르면 타이틀 화면에서 몬스터가 한 번 더 생성된다)
    private void Start()
    {
        if (Battle != null) return;
        if (FindAnyObjectByType<GameFlow>() != null) return;
        Begin();
    }

    // ───────────── 전투 시작 ─────────────

    // 칸 정보 없이 전투를 시작한다. 스포너 Inspector 에 지정된 무리(Group Id / Monster Ids)가 나온다.
    public void Begin()
    {
        if (!enabled) return;
        EndCurrentBattle();
        StartBattle(0, MonsterGrade.Normal, stage.BuildDefault());
    }

    // 지도 칸 정보로 전투를 시작한다.
    // 칸의 층(Floor) = 몬스터 시트 라운드, 칸 종류(Type) = 몬스터 등급 (전투·랜덤 = 일반, 7층 = 중간보스, 15층 = 최종보스).
    public void Begin(Dungeon.MapNode node) => Begin(node, 1f);

    internal void Begin(Dungeon.MapNode node, float goldMultiplier)
    {
        if (node == null)
        {
            Begin();
            return;
        }
        if (!enabled) return;

        MonsterGrade grade = GradeOf(node.Type);
        if (node.KnightKey > 0 && node.Type is Dungeon.NodeType.Fight or Dungeon.NodeType.Elite or Dungeon.NodeType.Random)
        {
            if (!knightCatalog || !knightCatalog.TryGetRoom(node.KnightKey, out var room) ||
                !room.Available(node.Floor, grade == MonsterGrade.Elite))
                throw new InvalidOperationException($"기사 지도와 편성 불일치 {node.Floor}층 {node.KnightKey}");
            BeginFormation(knightCatalog, room.Key, node.Floor, goldMultiplier);
            routedBattle = node;
            node.KnightStarted = true;
            return;
        }
        if (node.FishmanKey != 0 && useMonsterEncounter && monsterSpawner &&
            OZGL4.Monsters.FishmanRoutes.CanStart(node, grade, monsterSpawner.Capacity, out var fishmen))
        {
            BeginFormation(fishmen, node.FishmanKey, node.Floor, goldMultiplier);
            routedBattle = node;
            node.FishmanStarted = true;
            return;
        }
        EndCurrentBattle();
        StartBattle(node.Floor, grade, stage.BuildFor(node.Floor, grade), goldMultiplier);
    }

    // 층(라운드)과 등급을 직접 정해 전투를 시작한다. 지도 칸 없이 전투를 여는 곳(투기장 등)에서 쓴다.
    public void Begin(int round, MonsterGrade grade)
    {
        if (!enabled) return;
        EndCurrentBattle();
        StartBattle(round, grade, stage.BuildFor(round, grade));
    }

    // 몬스터 무리 ID 를 정해 전투를 시작한다. 투기장처럼 등급별 무리를 미리 골라 둔 곳에서 쓴다.
    // round 는 전투 정보(BattleSetup)에만 들어가고 무리 선택에는 쓰지 않는다.
    public void BeginGroup(int groupId, MonsterGrade grade, int round = 0)
    {
        if (!enabled) return;
        EndCurrentBattle();
        StartBattle(round, grade, stage.BuildGroup(groupId));
    }

    // 적 목록으로 진행을 만들고 무대·화면을 연결한 뒤 시작한다.
    // 몬스터가 하나도 없으면 Inspector 의 enemyHP / enemyAttack 으로 된 가상의 적 하나와 싸운다.
    private void StartBattle(int round, MonsterGrade grade, List<EnemySpec> enemies, float goldMultiplier = 1f,
        BagInventory trialBag = null)
    {
        bool hasMonsters = enemies.Count > 0;
        if (!hasMonsters)
            enemies.Add(new EnemySpec(0, 0, "Enemy", enemyHP, enemyAttack));
        // 2026-12-22 12:50 한승범 | 추가: 무한 모드 회차 배율 (적 체력·공격). 스토리 모드·1회차는 그대로
        // 12/22 전찬우 · 스폰된 몬스터 배율 중복 방지 · AI 검토 시 사용자에게 공유
        // enemies = Dungeon.RunMode.ScaleEnemies(enemies);
        if (!hasMonsters) enemies = Dungeon.RunMode.ScaleEnemies(enemies);

        var setup = new BattleSetup(round, grade, enemies, attack, blockAmount);
        var wallet = trialBag == null ? Gold : new RunGold(Gold.Gold);
        IEnemySide enemySide = CreateEnemySide(setup, hasMonsters, wallet);
        if (trialBag != null && !UsingEncounter)
        {
            enemySide.Dispose();
            throw new InvalidOperationException("연습 전투에 몬스터의 행동을 연결하지 못했습니다.");
        }
        if (!UsingEncounter && stage.Spawned.Count > 0 && (stage.Spawned[0].Unit?.FormationSlot != null || knightRows != null))
        {
            enemySide.Dispose();
            throw new InvalidOperationException("지정 편성은 단순 전투로 대체할 수 없습니다.");
        }
        // 12/18 전찬우 수정 · 단순 전투는 기본 예고 유지
        EncounterPreview = enemySide as EncounterEnemySide;

        Battle = new BattleController(setup, battlePlayer, enemySide);
        Rewards = new BattleRewards(Battle, wallet, goldMultiplier);
        // 12/18 전찬우 수정 · 실전 가방 아이템 판정 연결 · AI 확인 시 사용자에게 변경 안내
        if (EncounterPreview != null && (trialBag != null || PlayerBag.Instance))
            Battle.Equip(trialBag ?? PlayerBag.Instance.Inventory, _playerStatus, EncounterPreview.ItemTarget);
        Battle.Log += OnBattleLog;
        stage.Bind(Battle, mirrorDamage: !UsingEncounter);
        IsTrial = trialBag != null;
        screen.Bind(Battle);
        BattleStarted?.Invoke(Battle);

        Battle.Start();
    }

    // 스토리 재도전에서는 방을 다시 뽑지 않고 입장할 때의 편성과 보상 배율을 쓴다.
    OZGL4.Monsters.MonsterFormationSet.Member[] roadFormation;
    Dungeon.MapNode routedBattle;
    internal void RetryStoryBattle(float multiplier, Action restore)
    {
        var setup = Battle.Setup;
        var group = monsterSpawner ? monsterSpawner.CurrentGroupId : 0;
        var formation = roadFormation;
        var route = routedBattle;
        EndCurrentBattle();
        restore();
        if (route != null)
        {
            Begin(route, multiplier);
            return;
        }
        roadFormation = formation;
        var enemies = formation != null ? stage.BuildFormation(formation) :
            group > 0 ? stage.BuildGroup(group) : stage.BuildFor(setup.Round, setup.Grade);
        StartBattle(setup.Round, setup.Grade, enemies, multiplier);
    }

    // 지정 편성도 현재 모험의 지갑, 가방과 승패 처리를 공유한다.
    internal void BeginRoadBattle(int floor, OZGL4.Monsters.MonsterFormationSet.Member[] formation, float multiplier)
    {
        EndCurrentBattle();
        roadFormation = formation;
        StartBattle(floor, formation[0].record.grade, stage.BuildFormation(formation), multiplier);
    }

#if UNITY_EDITOR
    internal void BeginTrial(OZGL4.Monsters.MonsterFormationSet.Member[] members, MonsterGrade grade, BagInventory bag,
        OZGL4.Monsters.BossMove practice = OZGL4.Monsters.BossMove.None)
    {
        if (!isActiveAndEnabled || bag == null) throw new InvalidOperationException("연습 전투 무대나 가방이 준비되지 않았습니다.");
        EndCurrentBattle();
        Battle = null;
        var roster = stage.BuildFormation(members);
        if (practice != OZGL4.Monsters.BossMove.None && stage.GetUnit(0).TryGetComponent<OZGL4.Monsters.BernKnight>(out var knight))
            knight.Practice = practice;
        StartBattle(0, grade, roster, trialBag: bag);
    }

    internal void LeaveTrial()
    {
        EndCurrentBattle();
        if (TryGetComponent<GameLab.UI.BattleStageDirector>(out var director)) director.RestoreSanctuary();
        Battle = null;
        Rewards = null;
        UsingEncounter = IsTrial = false;
        stage.Clear();
    }
#endif

    private MonsterDatabase encounterVariants;
#if UNITY_EDITOR
    internal bool FourSeatPractice { get; private set; }
#endif

    private void ReleaseVariants()
    {
        if (encounterVariants && DataManager.Instance && DataManager.Instance.EncounterVariants == encounterVariants)
            DataManager.Instance.EncounterVariants = null;
        if (knightRows != null && DataManager.Instance && ReferenceEquals(DataManager.Instance.KnightRowsInPlay, knightRows))
            DataManager.Instance.KnightRowsInPlay = null;
        knightRows = null;
        FiveSeatPractice = false;
        encounterVariants = null;
#if UNITY_EDITOR
        FourSeatPractice = false;
#endif
    }

    // 지도 추첨과 분리된 고정 편성. 누락된 데이터는 이전 전투를 종료하기 전에 확인한다.
    public void BeginFormation(OZGL4.Monsters.EncounterSet set, int key) => BeginFormation(set, key, 0);

    private void BeginFormation(OZGL4.Monsters.EncounterSet set, int key, int floor, float goldMultiplier = 1f)
    {
        if (!enabled || !useMonsterEncounter || !monsterSpawner || !DataManager.Instance ||
            !PlayerBag.Instance || PlayerBag.Instance.Inventory == null || !set ||
            !set.TryGetFormation(key, out var group))
            throw new InvalidOperationException($"전투 편성 {key} 또는 가방을 확인하세요.");
        bool practice = false;
#if UNITY_EDITOR
        practice = gameObject.scene.path == "Assets/00.Scenes/Test/CHA/CHA_BuildScene.unity" &&
            !group.enabled && group.code == "M06" && group.slots.Length == 4;
#endif
        if (group.slots.Length > 3 && !practice)
            throw new NotSupportedException("네 자리 편성은 CHA 복제씬 M06 연습 전용입니다.");
        var members = set.Prepare(group, DataManager.Instance);
        EndCurrentBattle();
        try
        {
            DataManager.Instance.EncounterVariants = encounterVariants = set.Variants;
#if UNITY_EDITOR
            FourSeatPractice = practice;
#endif
            monsterSpawner.SpawnFormation(group.slots, members, practice);
            int round = floor > 0 ? floor : (group.floors.Length == 0 ? 1 : group.floors[0]);
            StartBattle(round, group.grade, stage.CollectSpecs(), goldMultiplier);
        }
        catch
        {
            ReleaseVariants();
            stage.Clear();
            throw;
        }
    }

    // 적 쪽 규칙을 고른다. MonsterEncounter 를 먼저 시도하고, 안 되면 단순 규칙.
#if UNITY_EDITOR
    public const string KnightCatalogPath = "Assets/03.Data/Monster/Knights/KnightCatalog.asset";
#endif
    public void BeginFormation(KnightCatalog catalog, int key, int floor = 0) => BeginFormation(catalog,key,floor,1f);

    private void BeginFormation(KnightCatalog catalog, int key, int floor, float goldMultiplier)
    {
        if (!enabled || !useMonsterEncounter || !monsterSpawner || !DataManager.Instance || !_playerStatus ||
            !PlayerBag.Instance || PlayerBag.Instance.Inventory == null || !catalog || !catalog.TryGetRoom(key, out var room))
            throw new InvalidOperationException($"기사 편성 {key} 또는 전투 연결 누락");
        bool practice = false;
#if UNITY_EDITOR
        practice = !room.Map && floor == 0 && gameObject.scene.path == "Assets/00.Scenes/Test/CHA/CHA_BuildScene.unity";
#endif
        if (floor != 0 && !room.Available(floor, room.Elite)) throw new ArgumentException("기사 출현 층 오류");
        var rows = catalog.Prepare(DataManager.Instance.MonsterSource, key, practice ? 5 : monsterSpawner.Capacity, practice);
        var fight = new KnightBattle(key, Rules.Text, _playerStatus.CurrentHp, _playerStatus.MaxMp, Gold.Gold,
            enemyScale: Dungeon.RunMode.EnemyScale);
        EndCurrentBattle();
        try
        {
            FiveSeatPractice = practice;
            monsterSpawner.SpawnKnights(catalog, rows, fight, practice);
            DataManager.Instance.KnightRowsInPlay = knightRows = rows;
            StartBattle(floor == 0 ? room.MinFloor : floor, room.Elite ? MonsterGrade.Elite : MonsterGrade.Normal, stage.CollectSpecs(), goldMultiplier);
        }
        catch
        {
            fight.Abandon();
            EndCurrentBattle();
            stage.Clear();
            throw;
        }
    }

    private IEnemySide CreateEnemySide(BattleSetup setup, bool hasMonsters, RunGold wallet)
    {
        UsingEncounter = false;
        if (useMonsterEncounter && hasMonsters)
        {
            if (EncounterEnemySide.TryCreate(stage.Spawned, DataManager.Instance, _playerStatus, wallet,
                    out EncounterEnemySide encounter, out string error))
            {
                UsingEncounter = true;
                return encounter;
            }
            if (knightRows != null) throw new InvalidOperationException($"기사 전투 연결 실패 {error}");
            Debug.LogWarning($"[BattleDemo] MonsterEncounter 를 쓸 수 없어 단순 규칙으로 싸웁니다: {error}", this);
        }
        return new SimpleEnemySide(setup, battlePlayer);
    }

    // 이전 전투의 무대·화면 구독을 풀고, 적 쪽 등록(MonsterEncounter)을 해제한다.
    private void EndCurrentBattle()
    {
        roadFormation = null;
        routedBattle = null;
        stage?.Unbind();
        screen?.Unbind();
        ReleaseVariants();
        if (Battle == null) return;
        Battle.Log -= OnBattleLog;
        // 12/18 전찬우 수정 · 이전 전투 참조 해제
        EncounterPreview = null;
        Battle.Dispose();
        Battle = null;
    }

    // 전투 기록을 콘솔에 남긴다 (전투 로그 UI가 생기면 그쪽에서 Battle.Log 를 구독)
    private void OnBattleLog(string message) => Debug.Log($"[Battle] {message}", this);

    // 지도 칸 종류 → 몬스터 등급
    private static MonsterGrade GradeOf(Dungeon.NodeType type) => type switch
    {
        // 12/22 전찬우 · 엘리트 지도 칸은 해당 층의 엘리트 편성표 사용. AI 검토 시 사용자에게 공유
        Dungeon.NodeType.Elite => MonsterGrade.Elite,
        Dungeon.NodeType.MidBoss => MonsterGrade.MidBoss,
        Dungeon.NodeType.FinalBoss => MonsterGrade.FinalBoss,
        _ => MonsterGrade.Normal,
    };

    // ───────────── 버튼 입력 → 진행 명령 ─────────────

    // 공격 버튼: 살아 있는 첫 몬스터를 공격
    public void Attack() => Battle?.Attack();

    // 대상 몬스터 slot 을 골라 공격 (UI에서 대상 선택을 붙일 때 사용)
    public void AttackSlot(int slot) => Battle?.Attack(slot);

    // 방어 버튼
    public void Defend() => Battle?.Defend();

    // 턴 종료 버튼
    public void EndTurn() => Battle?.EndTurn();

    // 결과 버튼: 승리면 won, 패배면 lost 를 알린다 (RunFlow.OnBattleWon / OnBattleLost 에 연결됨)
    // 알린 뒤에는 무대의 몬스터를 지운다. 몬스터 스폰 지점은 전투 화면 오브젝트 밖에 있어서,
    // 지우지 않으면 패배로 끝났을 때 살아 있던 몬스터가 지도·타이틀 화면에도 남는다.
    public void Finish()
    {
        if (Battle == null || !Battle.Finished) return;

        bool victory = Battle.Phase == BattlePhase.Won;
        Finished?.Invoke(victory);
        // 투기장처럼 결과를 따로 처리하는 중이면 지도 쪽 이벤트를 부르지 않는다
        if (!HoldResultEvents)
        {
            if (victory) won.Invoke();
            else lost.Invoke();
        }
        stage.Clear();
        ReleaseVariants();
    }

    // 지금 씬을 다시 불러온다 (전투 단독 테스트용)
    public void Restart()
    {
        var scene = gameObject.scene;
#if UNITY_EDITOR
        if (scene.buildIndex < 0)
        {
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
                scene.path, new LoadSceneParameters(LoadSceneMode.Single));
            return;
        }
#endif
        SceneManager.LoadScene(scene.buildIndex);
    }
}
