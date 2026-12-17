using System.Collections.Generic;
using GameLab.UI;
using OZGL4.BattleCore;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 전투 진행(BattleDemo / BattleController)과 UI 담당의 전투 HUD(PF_BattleHUD)를 잇는 연결 컴포넌트.
/// HUD 코드는 건드리지 않고, 전투 이벤트를 듣고 HUD 의 공개 함수만 부른다.
///
/// 보여 주는 것
/// - 몬스터 이름표 (이름, HP, 다음 행동 예고). 이름표를 누르면 그 몬스터를 공격
/// - 플레이어 상태 (HP, 방어도, HP 감소 잔상)
/// - 층 표시, 턴 표시, 피격 후 체력 예고
/// - 피해·방어·회복 숫자 연출
/// - 가방 (PlayerBag 의 아이템). 아이템을 누르면 사용, 공격 아이템은 대상 이름표를 눌러 사용
///   가방 아래 버튼(Space) = 턴 종료, 아이템을 고른 중에는 선택 취소(Esc)
///
/// 아직 연결하지 않은 것: 사운드·일시정지 버튼 (전투 레이아웃에서 빼고 그린다), 가방 안 아이템 옮기기
/// </summary>
public sealed class BattleHudBridge : MonoBehaviour, IItemTarget
{
    [Header("전투 쪽")]
    [SerializeField] private BattleDemo battleDemo;
    [SerializeField] private PlayerStatus playerStatus;
    [Tooltip("이름표 위치 계산에 쓸 카메라. 비우면 Main Camera")]
    [SerializeField] private Camera worldCamera;
    [Tooltip("플레이어 머리 위치 (선택). 넣으면 플레이어 피해 숫자가 여기서 뜬다")]
    [SerializeField] private Transform playerHead;

    [Header("UI 쪽 (UI 담당 프리팹·데이터)")]
    [Tooltip("하이어라키에 미리 놓은 전투 HUD (PF_BattleHUD 를 UIRoot > Screens 아래에 놓은 것). 넣으면 실행 중에 아무것도 생성하지 않는다")]
    [SerializeField] private UiPanel hudPanel;
    [Tooltip("하이어라키에 미리 놓은 UIRoot (선택). Hud Panel 을 넣었으면 비워도 된다")]
    [SerializeField] private UiRoot uiRoot;
    [Tooltip("Hud Panel 이 비었을 때만 사용: 02.Prefabs/UI/00_Core/PF_UIRoot 를 실행 중에 생성")]
    [SerializeField] private UiRoot uiRootPrefab;
    [Tooltip("Hud Panel 이 비었을 때만 사용: 02.Prefabs/UI/03_Battle/PF_BattleHUD 를 실행 중에 생성")]
    [SerializeField] private UiPanel hudPrefab;
    [Tooltip("03.Data/UI/Showcase/UiExamples (전투 화면 배치 데이터)")]
    [SerializeField] private UiExamples layouts;
    [Tooltip("UiExamples 에서 꺼낼 화면 이름")]
    [SerializeField] private string route = "battle";
    [Tooltip("아이템 그림 모음 (InventoryLibrary). 비우면 ItemData 의 아이콘을 쓴다")]
    [SerializeField] private InventoryLibrary itemLibrary;

    [Header("표시 옵션")]
    [SerializeField] private string playerName = "모험가";
    [Tooltip("전투 중에는 HUD 만 보이도록 씬의 머리 위 체력바(OverheadHealthBar: 몬스터·플레이어·공용 적 체력바)를 모두 숨긴다")]
    [SerializeField] private bool hideOverheadBars = true;
    [Tooltip("몬스터에 체력바 기준점(HPPoint)이 없을 때 이름표를 띄울 높이")]
    [SerializeField, Min(0f)] private float headHeight = 2f;

    private UiPanel panel;               // 생성한 전투 HUD 화면
    private BattleHud hud;               // 그 화면의 전투 HUD 컴포넌트
    private bool ownsRoot;               // UIRoot 를 이 컴포넌트가 만들었는지 (만들었으면 전투 중에만 켠다)
    private BattleController bound;      // 지금 구독 중인 전투
    private BattleHud.Anchor[] anchors;  // 이름표 i 번 ↔ 몬스터 위치. HUD 가 같은 배열을 참조한다
    private EnemyState[] shownEnemies;   // 이름표 i 번에 보여 주는 적
    private int lastHp = -1;             // HP 감소 잔상용 직전 HP

    private TalkingBag bag;              // HUD 안의 가방 화면
    private BagInventory inventory;      // 플레이어 가방 데이터 (PlayerBag)
    private InventoryActions actions;    // 아이템 사용 판정 (보석 보너스, 소모품 제거)
    private string selectedId;           // 대상을 고르는 중인 공격 아이템 (없으면 null)
    private int pendingSlot = -1;        // 아이템을 쓸 대상 slot

    // ───────────── 연결 / 해제 ─────────────

    private void OnEnable()
    {
        if (battleDemo == null)
        {
            Debug.LogError("[BattleHudBridge] Battle Demo 를 넣어 주세요.", this);
            return;
        }
        battleDemo.BattleStarted += Show;
        battleDemo.Finished += OnFinished;
        if (playerStatus != null)
        {
            playerStatus.HpChanged += OnPlayerHpChanged;
            playerStatus.BlockChanged += OnPlayerBlockChanged;
            playerStatus.Damaged += OnPlayerDamaged;
            playerStatus.MpChanged += OnPlayerMpChanged;
        }

        // 이미 시작된 전투가 있으면 바로 붙는다 (이 컴포넌트가 늦게 켜진 경우)
        if (battleDemo.Battle != null && !battleDemo.Battle.Finished) Show(battleDemo.Battle);
    }

    private void OnDisable()
    {
        if (battleDemo != null)
        {
            battleDemo.BattleStarted -= Show;
            battleDemo.Finished -= OnFinished;
        }
        if (playerStatus != null)
        {
            playerStatus.HpChanged -= OnPlayerHpChanged;
            playerStatus.BlockChanged -= OnPlayerBlockChanged;
            playerStatus.Damaged -= OnPlayerDamaged;
            playerStatus.MpChanged -= OnPlayerMpChanged;
        }
        Hide();
    }

    // 하이어라키에 미리 놓은 HUD 는 전투 전까지 숨긴다
    private void Start()
    {
        EnsureHud();
    }

    private void OnDestroy()
    {
        if (hud != null) hud.TargetChosen -= OnTargetChosen;
    }

    // HUD 화면을 준비한다 (한 번만).
    // 하이어라키에 놓은 Hud Panel 이 있으면 그것을 쓰고, 없으면 프리팹으로 생성한다.
    // UIRoot 아래에 있어야 HUD 버튼·사운드가 UIRoot 를 찾는다.
    private bool EnsureHud()
    {
        if (panel != null) return true;
        if (layouts == null)
        {
            Debug.LogError("[BattleHudBridge] Layouts(UiExamples) 를 넣어 주세요.", this);
            return false;
        }

        // Hud Prefab 칸에 하이어라키의 HUD 를 넣은 경우도 하이어라키 HUD 로 본다
        if (hudPanel == null && hudPrefab != null && hudPrefab.gameObject.scene.IsValid()) hudPanel = hudPrefab;

        // Hud Panel 이 비어 있어도 하이어라키에 전투 HUD 가 이미 있으면 그것을 쓴다 (HUD 가 두 개 생기지 않도록)
        if (hudPanel == null) hudPanel = FindSceneHud();

        // 하이어라키에 미리 놓은 HUD 사용
        if (hudPanel != null && hudPanel.gameObject.scene.IsValid())
        {
            panel = hudPanel;
            CenterOnScreen(panel);
            if (uiRoot == null) uiRoot = panel.GetComponentInParent<UiRoot>(true);
            if (uiRoot == null)
                Debug.LogWarning("[BattleHudBridge] Hud Panel 이 UIRoot 아래에 있지 않습니다. PF_UIRoot > Screens 아래로 옮겨 주세요.", this);
            hud = panel.battle;
            if (hud != null) hud.TargetChosen += OnTargetChosen;
            panel.gameObject.SetActive(false);
            return true;
        }

        if (hudPrefab == null)
        {
            Debug.LogError("[BattleHudBridge] Hud Panel(하이어라키의 BattleHUD) 또는 Hud Prefab(PF_BattleHUD) 을 넣어 주세요.", this);
            return false;
        }

        // Ui Root 칸에 씬 오브젝트가 아닌 프리팹이 들어 있으면 프리팹으로 보고 생성한다
        if (uiRoot != null && !uiRoot.gameObject.scene.IsValid())
        {
            if (uiRootPrefab == null) uiRootPrefab = uiRoot;
            uiRoot = null;
        }

        if (uiRoot == null)
        {
            if (uiRootPrefab == null)
            {
                Debug.LogError("[BattleHudBridge] Ui Root 또는 Ui Root Prefab(PF_UIRoot) 을 넣어 주세요.", this);
                return false;
            }
            uiRoot = Instantiate(uiRootPrefab);
            uiRoot.name = "BattleHUD Root";
            ownsRoot = true;
        }

        panel = Instantiate(hudPrefab, uiRoot.screens, false);
        panel.name = "BattleHUD";
        CenterOnScreen(panel);

        hud = panel.battle;
        if (hud != null) hud.TargetChosen += OnTargetChosen;

        panel.gameObject.SetActive(false);
        if (ownsRoot) uiRoot.gameObject.SetActive(false);
        return true;
    }

    // 하이어라키(현재 씬)에서 전투 HUD(BattleHud 가 연결된 UiPanel)를 찾는다. 꺼져 있는 것도 찾는다
    private UiPanel FindSceneHud()
    {
        foreach (var candidate in FindObjectsByType<UiPanel>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (candidate.battle != null && candidate.gameObject.scene == gameObject.scene) return candidate;
        return null;
    }

    // HUD 를 화면 가운데 기준으로 맞춘다 (UI 담당 쇼케이스와 같은 배치). HUD 안 위치는 모두 이 기준으로 계산된다
    private static void CenterOnScreen(UiPanel target)
    {
        var rect = (RectTransform)target.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one * 0.5f;
        rect.localScale = Vector3.one;
        rect.anchoredPosition = Vector2.zero;
    }

    // ───────────── 전투 시작 / 끝 ─────────────

    // 새 전투: HUD 를 켜고, 몬스터 위치를 이름표에 묶고, 전투 이벤트를 구독한다.
    private void Show(BattleController battle)
    {
        Unbind();
        if (battle == null || !EnsureHud()) return;

        UiExample screen = layouts.Resolve(route);
        if (screen == null)
        {
            Debug.LogError($"[BattleHudBridge] UiExamples 에 '{route}' 화면이 없습니다.", this);
            return;
        }

        if (ownsRoot) uiRoot.gameObject.SetActive(true);
        panel.gameObject.SetActive(true);
        bool useBag = panel.bag != null && PlayerBag.Instance != null;
        panel.Render(BattleLayout(screen.layout, useBag));

        bound = battle;
        bound.Changed += Refresh;
        bound.TurnStarted += OnTurnStarted;
        bound.EnemyDamaged += OnEnemyDamaged;
        bound.EnemyDied += OnEnemyDied;
        bound.PlayerGuarded += OnPlayerGuarded;
        bound.BattleEnded += OnBattleEnded;
        bound.PlayerHealed += OnPlayerHealed;

        lastHp = playerStatus != null ? playerStatus.CurrentHp : -1;
        if (hud != null)
        {
            BuildAnchors(battle);
            hud.Attach(worldCamera != null ? worldCamera : Camera.main, anchors);
        }
        if (useBag) ShowBag(screen);
        Refresh();
    }

    // 결과 버튼으로 전투를 마치면 HUD 를 내린다.
    private void OnFinished(bool victory) => Hide();

    private void Hide()
    {
        HideBag();
        Unbind();
        if (panel != null) panel.gameObject.SetActive(false);
        if (ownsRoot && uiRoot != null) uiRoot.gameObject.SetActive(false);
    }

    private void Unbind()
    {
        if (bound == null) return;
        bound.Changed -= Refresh;
        bound.TurnStarted -= OnTurnStarted;
        bound.EnemyDamaged -= OnEnemyDamaged;
        bound.EnemyDied -= OnEnemyDied;
        bound.PlayerGuarded -= OnPlayerGuarded;
        bound.BattleEnded -= OnBattleEnded;
        bound.PlayerHealed -= OnPlayerHealed;
        bound = null;
    }

    // 전투 화면 배치에서 연결하지 않은 사운드·일시정지 버튼을 뺀다. 가방이 없으면(PlayerBag 없음) 가방도 뺀다.
    private static UiWidgetState[] BattleLayout(UiWidgetState[] layout, bool useBag)
    {
        var list = new List<UiWidgetState>(layout.Length);
        foreach (var widget in layout)
        {
            if (widget.role == "bag" && !useBag) continue;
            if (widget.key != null && widget.key.StartsWith("control_")) continue;
            list.Add(widget);
        }
        return list.ToArray();
    }

    // 적 slot 순서대로 이름표 위치(머리·발)를 만든다. 이름표는 최대 HUD 의 plates 수만큼.
    private void BuildAnchors(BattleController battle)
    {
        int count = Mathf.Min(battle.Enemies.Count, hud.plates.Length);
        anchors = new BattleHud.Anchor[count];
        shownEnemies = new EnemyState[count];
        for (int i = 0; i < count; i++)
        {
            EnemyState enemy = battle.Enemies[i];
            OZGL4.Monsters.MonsterUnit unit = battleDemo.Stage != null ? battleDemo.Stage.GetUnit(enemy.Slot) : null;
            shownEnemies[i] = enemy;
            anchors[i] = new BattleHud.Anchor
            {
                id = enemy.Slot,
                head = unit != null ? HeadOf(unit.transform) : null,
                feet = unit != null ? unit.transform : null,
                isTargetable = !enemy.IsDead,
            };
        }
    }

    // 몬스터 머리 위치: 스포너가 만든 체력바 기준점(HPPoint)을 쓰고, 없으면 headHeight 높이에 새로 만든다.
    private Transform HeadOf(Transform monster)
    {
        Transform head = monster.Find("HPPoint");
        if (head != null) return head;
        head = monster.Find("HudHead");
        if (head != null) return head;

        head = new GameObject("HudHead").transform;
        head.SetParent(monster, false);
        head.localPosition = Vector3.up * headHeight;
        return head;
    }

    // ───────────── 화면 갱신 ─────────────

    // 지금 전투 상태 전체를 HUD 글자에 옮긴다. 전투의 Changed 마다 불린다.
    private void Refresh()
    {
        if (bound == null || panel == null) return;

        RefreshEnemies();
        RefreshPlace();
        RefreshTurn();
        RefreshPlayer();
        if (hideOverheadBars) HideOverheadBars();
    }

    // 몬스터 이름표: [0] 행동 이름, [2] 행동 수치, [3] 이름, [4] "HP / 최대"
    private void RefreshEnemies()
    {
        if (shownEnemies == null) return;
        for (int i = 0; i < shownEnemies.Length; i++)
        {
            EnemyState enemy = shownEnemies[i];

            // 쓰러진 몬스터는 이름표를 숨기고 대상에서 뺀다 (머리 위치가 없으면 HUD 가 이름표를 끈다)
            if (enemy.IsDead)
            {
                anchors[i].head = null;
                anchors[i].isTargetable = false;
            }

            UiWidget plate = panel.Find("enemy_nameplate_" + i);
            if (plate == null) continue;
            SplitIntent(bound.GetIntent(enemy.Slot), out string action, out string amount);
            SetText(plate, 0, action);
            SetText(plate, 2, amount);
            SetText(plate, 3, DisplayName(enemy));
            SetText(plate, 4, $"{enemy.Hp} / {enemy.MaxHp}");
        }
        if (hud != null) hud.ShowCount(shownEnemies.Length);
    }

    // 층 표시: [0] "제N층", [2] 전투 종류
    private void RefreshPlace()
    {
        UiWidget place = panel.Find("hud_place_0");
        if (place == null) return;
        int round = bound.Setup.Round;
        SetText(place, 0, round > 0 ? $"제{round}층" : "전투");
        SetText(place, 2, bound.Setup.Grade switch
        {
            MonsterGrade.MidBoss => "· 중간 보스",
            MonsterGrade.FinalBoss => "· 최종 보스",
            _ => "· 일반 전투",
        });
    }

    // 턴 표시: [0] "TURN 01", [1] 누구 차례인지
    private void RefreshTurn()
    {
        UiWidget stamp = panel.Find("hud_turn-stamp_0");
        if (stamp == null) return;
        SetText(stamp, 0, $"TURN {Mathf.Max(1, bound.Turn):00}");
        SetText(stamp, 1, bound.Phase switch
        {
            BattlePhase.PlayerTurn => "나의 턴",
            BattlePhase.EnemyTurn => "적의 턴",
            BattlePhase.Won => "승리",
            BattlePhase.Lost => "패배",
            _ => "",
        });
    }

    // 플레이어 상태와 "피격 후 체력" 예고 (이번 턴을 끝내면 받을 피해 = 전투의 PendingDamage, 방어도 반영됨)
    private void RefreshPlayer()
    {
        if (playerStatus == null || panel == null || bound == null) return;

        int hp = playerStatus.CurrentHp;
        int maxHp = playerStatus.MaxHp;
        int block = playerStatus.CurrentBlock;

        UiWidget traveller = panel.Find("hud_traveller_0");
        if (traveller != null) SetText(traveller, 0, playerName);
        if (hud != null) hud.ShowStatus(hp, maxHp, block, lastHp >= 0 ? Mathf.Max(lastHp, hp) : hp);
        lastHp = hp;

        UiWidget readout = panel.Find("hud_readout_0");
        if (readout == null) return;
        int pending = bound.PendingDamage;
        SetText(readout, 1, hp.ToString());
        SetText(readout, 3, Mathf.Max(0, hp - pending).ToString());
        SetText(readout, 4, pending > 0 ? $"적 공격 · 받을 피해 {pending}" : "받을 피해 없음");
    }

    // 씬에 켜져 있는 머리 위 체력바를 모두 끈다.
    // 몬스터마다 스포너가 만든 체력바, BattleDemo 의 플레이어 체력바·공용 적 체력바가 모두 여기에 해당한다.
    // 새 전투에서 스포너가 체력바를 새로 만들기 때문에 갱신 때마다 부른다.
    private void HideOverheadBars()
    {
        foreach (var bar in FindObjectsByType<OverheadHealthBar>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            bar.gameObject.SetActive(false);
    }

    // 이름표에 쓸 몬스터 이름: 몬스터 데이터의 표시 이름, 없으면 전투에 등록된 이름(오브젝트 이름)
    private static string DisplayName(EnemyState enemy)
    {
        var data = DataManager.Instance;
        if (data != null && enemy.MonsterId > 0 && data.TryGetMonsterRecord(enemy.MonsterId, out var record)
            && !string.IsNullOrWhiteSpace(record.displayName))
            return record.displayName.Trim();
        return enemy.Name.Replace("(Clone)", "").Trim();
    }

    // ───────────── 전투 이벤트 → 연출 ─────────────

    private void OnTurnStarted(int turn) => Refresh();

    // 몬스터 피격: 그 몬스터 이름표 위에 피해 숫자
    private void OnEnemyDamaged(int slot, int damage, int hp)
    {
        if (hud == null || damage <= 0) return;
        int index = IndexOf(slot);
        if (index < 0) return;
        RectTransform plate = hud.plates[index];
        Vector2 origin = plate.anchoredPosition + Vector2.up * (plate.rect.height * 0.5f + 32f);
        hud.ShowValue(BattleValue.Damage, damage, origin, Minimal);
    }

    // 몬스터 사망: 이름표 숨김·대상 제외는 Refresh 에서 처리
    private void OnEnemyDied(int slot) => Refresh();

    // 방어: 플레이어 쪽에 방어도 숫자
    private void OnPlayerGuarded(int amount)
    {
        if (hud != null) hud.ShowValue(BattleValue.Block, amount, PlayerValueOrigin(), Minimal);
    }

    // 플레이어 피격 (PlayerStatus 이벤트): HP 가 깎인 만큼 피해 숫자
    private void OnPlayerDamaged(int blocked, int hpDamage)
    {
        if (bound == null || hud == null) return;
        hud.ShowValue(BattleValue.Hurt, hpDamage, PlayerValueOrigin(), Minimal);
        if (bag != null && hpDamage > 0) bag.React(BagReaction.Hurt);
    }

    // 회복: 플레이어 쪽에 회복 숫자
    private void OnPlayerHealed(int amount)
    {
        if (hud != null) hud.ShowValue(BattleValue.Heal, amount, PlayerValueOrigin(), Minimal);
    }

    private void OnPlayerMpChanged(int current, int max) => RefreshMana();

    private void OnPlayerHpChanged(int current, int max) => RefreshPlayer();
    private void OnPlayerBlockChanged(int block) => RefreshPlayer();

    // 승패가 나면 턴 표시를 승리/패배로 바꾸고 가방 입력을 막는다. HUD 는 결과 버튼을 누를 때까지 남긴다.
    private void OnBattleEnded(bool victory)
    {
        CancelSelection();
        if (bag != null)
        {
            bag.action.button.interactable = false;
            bag.action.Refresh();
        }
        Refresh();
    }

    // 이름표를 누름: 공격 아이템을 고른 중이면 그 대상에게 아이템 사용, 아니면 기본 공격
    private void OnTargetChosen(int slot)
    {
        if (bound == null || bound.Phase != BattlePhase.PlayerTurn) return;
        if (selectedId != null)
        {
            BagItem item = FindItem(selectedId);
            if (item != null) Use(item, slot);
            return;
        }
        // 12/17 전찬우 | 기본 공격 마나 부족 안내
        if (hud != null && hud.InspectCost != null && !bound.CanAct && bag != null)
            bag.Say("마나가 부족해.");
        battleDemo.AttackSlot(slot);
    }

    // 키보드: Space = 가방 아래 버튼 (턴 종료 / 선택 취소), Esc = 선택 취소
    private void Update()
    {
        if (bag == null || bound == null) return;
        // 2026-12-16 전찬우 | 메뉴·전투 입력 중복 방지
        if (panel != null && !panel.gameObject.activeInHierarchy) return;
        if (uiRoot != null && (uiRoot.HasModal || uiRoot.IsBlocked)) return;
        var keys = Keyboard.current;
        if (keys == null) return;
        // 12/17 전찬우 | 선택 취소 후에만 설정 진입
        // if (keys.escapeKey.wasPressedThisFrame) CancelSelection();
        if (keys.escapeKey.wasPressedThisFrame)
        {
            if (selectedId != null) CancelSelection();
            else if (hud != null) hud.OpenSettings?.Invoke();
        }
        else if (keys.spaceKey.wasPressedThisFrame && bag.action.button.IsInteractable()) OnBagRequested("action");
    }

    // ───────────── 가방 ─────────────

    // 가방을 켠다: 말풍선·버튼 설정, 아이템 그리기, 입력 구독
    private void ShowBag(UiExample screen)
    {
        HideBag();
        bag = panel.bag;
        inventory = PlayerBag.Instance.Inventory;
        actions = new InventoryActions(inventory, this);

        bag.grid.FitAllCells = true;
        bag.grid.CanDrag = false;
        bag.Configure(false, screen.bubble, "", EndTurnLabel, "Space", true);
        bag.action.button.interactable = true;
        bag.action.Refresh();

        bag.Requested += OnBagRequested;
        bag.grid.Chosen += OnItemChosen;
        bag.grid.Inspected += OnItemInspected;
        inventory.Changed += RefreshBag;

        RefreshBag();
        RefreshMana();
    }

    private void HideBag()
    {
        if (bag == null) return;
        CancelSelection();
        bag.Requested -= OnBagRequested;
        bag.grid.Chosen -= OnItemChosen;
        bag.grid.Inspected -= OnItemInspected;
        if (inventory != null) inventory.Changed -= RefreshBag;
        bag = null;
        inventory = null;
        actions = null;
    }

    private const string EndTurnLabel = "턴 종료";

    // 가방 칸과 아이템을 다시 그린다 (아이템을 써서 없어지는 등 가방이 바뀔 때마다)
    private void RefreshBag()
    {
        if (bag == null || inventory == null) return;
        var entries = new List<BagEntry>(inventory.Items.Count);
        foreach (var item in inventory.Items) entries.Add(MakeEntry(item));
        bag.grid.Present(inventory.OpenCells, null, entries, inventory.UsedCount);
        if (selectedId != null && FindItem(selectedId) == null) CancelSelection();
        else bag.grid.Highlight(selectedId);
    }

    // 마나 표시. 공격 아이템을 고른 중이면 쓸 마나를 미리 표시
    private void RefreshMana()
    {
        if (bag == null || playerStatus == null) return;
        BagItem selected = selectedId != null ? FindItem(selectedId) : null;
        bag.mana.Display(playerStatus.CurrentMp, playerStatus.MaxMp, selected != null ? selected.Record.manaCost : 0);
        // 12/17 전찬우 | 선택·마나 변경 시 비용 갱신
        if(hud != null) hud.CostChanged?.Invoke();
    }

    // 가방 아래 버튼: 고른 아이템이 있으면 선택 취소, 없으면 턴 종료. ("talk" 는 말 걸기 버튼)
    private void OnBagRequested(string command)
    {
        if (bag == null) return;
        if (command == "talk")
        {
            bag.Say("다음엔 뭘 꺼낼까?");
            return;
        }
        if (command != "action") return;
        if (selectedId != null) CancelSelection();
        else battleDemo.EndTurn();
    }

    // 아이템을 누름: 공격 아이템은 대상 고르기로, 나머지는 바로 사용
    private void OnItemChosen(string id)
    {
        if (bound == null || bound.Phase != BattlePhase.PlayerTurn) return;
        if (id == selectedId)
        {
            CancelSelection();
            return;
        }

        BagItem item = FindItem(id);
        if (item == null) return;
        ItemRecord data = item.Record;

        if (data.category == ItemCategory.Gem)
        {
            bag.Say("보석은 놓아 두기만 하면 효과가 나.");
            return;
        }
        if (!IsSupported(data.effectKey))
        {
            bag.Say("이건 아직 전투에서 못 써.");
            return;
        }
        if (playerStatus != null && !playerStatus.CanUseMp(data.manaCost))
        {
            bag.Say("마나가 부족해.");
            return;
        }

        if (IsAttack(data.effectKey))
        {
            // 대상 고르기: 기본 대상 이름표에 표시, 이름표를 누르면 사용
            CancelSelection();
            selectedId = id;
            bag.grid.Highlight(id);
            bag.SetAction("선택 취소", "Esc");
            int index = IndexOf(bound.DefaultTargetSlot);
            if (hud != null && index >= 0)
            {
                hud.Focus(index, true);
                bag.face.target = hud.plates[index];
            }
            RefreshMana();
            bag.Say("누굴 칠까?");
            return;
        }

        Use(item, -1);
    }

    // 아이템 위에 마우스: 피격 후 체력 칸에 아이템 설명을 보여 준다 (벗어나면 원래 예고로)
    private void OnItemInspected(BagItemView view)
    {
        // 12/17 전찬우 | 통합 HUD의 피해 예고와 비용 분리
        if (hud != null && hud.InspectCost != null)
        {
            hud.InspectCost(view != null ? view.entry : null);
            return;
        }
        UiWidget readout = panel != null ? panel.Find("hud_readout_0") : null;
        if (readout == null) return;
        if (view == null || view.entry == null)
        {
            RefreshPlayer();
            return;
        }
        BagEntry entry = view.entry;
        string cost = entry.cost >= 0 ? $" · 마나 {entry.cost}" : "";
        SetText(readout, 4, $"{entry.title}{cost} · {entry.detail}");
    }

    // 아이템 사용: InventoryActions 가 보석 보너스를 더한 수치로 TryApply 를 부르고, 소모품이면 가방에서 뺀다
    private void Use(BagItem item, int slot)
    {
        if (actions == null || item == null) return;
        pendingSlot = slot;
        bool used = actions.TryUse(item, out string message);
        pendingSlot = -1;
        CancelSelection();
        if (bag == null) return;
        if (used) bag.React(item.Record.effectKey == "Block" ? BagReaction.Guard : BagReaction.Attack);
        else if (!string.IsNullOrEmpty(message)) bag.Say(message);
    }

    // 대상 고르기를 취소하고 가방 버튼·마나 표시를 되돌린다
    private void CancelSelection()
    {
        if (selectedId == null) return;
        selectedId = null;
        if (hud != null) hud.Focus(0, false);
        if (bag == null) return;
        bag.face.target = null;
        bag.grid.Highlight(null);
        bag.SetAction(EndTurnLabel, "Space");
        bag.Say("");
        RefreshMana();
    }

    // IItemTarget: 아이템 효과(effectKey, 수치)를 전투 효과로 바꿔 전투에 적용한다
    public bool TryApply(ItemRecord data, int amount, out string result)
    {
        if (bound == null)
        {
            result = "전투 중이 아닙니다.";
            return false;
        }
        int cost = data.manaCost;
        BattleItemEffect effect;
        switch (data.effectKey)
        {
            case "PhysicalDamage":
            case "Pierce":
                effect = new BattleItemEffect(cost, damage: amount);
                break;
            case "Block":
                effect = new BattleItemEffect(cost, block: amount);
                break;
            case "Heal":
                effect = new BattleItemEffect(cost, heal: amount);
                break;
            case "Mana":
                effect = new BattleItemEffect(cost, mana: amount);
                break;
            default:
                result = "아직 전투에서 쓸 수 없는 효과입니다.";
                return false;
        }
        return bound.UseItem(effect, pendingSlot, out result);
    }

    // 전투에서 처리하는 아이템 효과
    private static bool IsSupported(string effectKey) =>
        effectKey is "PhysicalDamage" or "Pierce" or "Block" or "Heal" or "Mana";

    // 대상을 골라야 하는 효과 (피해)
    private static bool IsAttack(string effectKey) => effectKey is "PhysicalDamage" or "Pierce";

    // 가방 아이템 → 가방 화면에 그릴 정보 (그림, 마나, 수치, 설명)
    private BagEntry MakeEntry(BagItem item)
    {
        ItemRecord data = item.Record;
        BagEntry entry = itemLibrary != null ? itemLibrary.Present(item, Minimal) : BasicEntry(item);
        entry.definition = item.Data;
        entry.kind = KindOf(data);
        entry.cost = data.category == ItemCategory.Gem ? -1 : data.manaCost;
        entry.magnitude = data.value + item.Enhancement + (actions != null ? actions.Bonus(item) : 0);
        entry.detail = Describe(data, entry.magnitude);
        return entry;
    }

    // 그림 모음(InventoryLibrary)이 없을 때 ItemData 아이콘으로 만드는 기본 정보
    private static BagEntry BasicEntry(BagItem item)
    {
        ItemRecord data = item.Record;
        var cells = new List<Vector2Int>();
        foreach (var p in item.OccupiedCells()) cells.Add(p - item.Position);
        return new BagEntry
        {
            source = item,
            id = item.Uid.ToString(),
            title = data.displayName,
            cost = -1,
            position = item.Position,
            size = item.Size,
            cells = cells.Count == data.width * data.height ? null : cells.ToArray(),
            icon = item.Data.Icon,
            tilt = -90 * item.QuarterTurns,
            rank = item.Enhancement,
        };
    }

    // 가방 화면이 아이템 모양을 고르는 종류 이름
    private static string KindOf(ItemRecord data) => data.category switch
    {
        ItemCategory.Gem => "gem",
        ItemCategory.Armor when data.effectKey == "Block" => "shield",
        ItemCategory.Consumable when data.effectKey == "Mana" => "tonic",
        ItemCategory.Consumable when data.effectKey != "Pierce" && data.effectKey != "Weaken" => "potion",
        ItemCategory.Weapon => "blade",
        _ => "focus",
    };

    // 아이템 효과 한 줄 설명
    private static string Describe(ItemRecord data, int amount) => data.effectKey switch
    {
        "PhysicalDamage" => $"피해 {amount}",
        "Pierce" => $"관통 피해 {amount}",
        "Block" => $"방어도 {amount}",
        "Heal" => $"체력 {amount} 회복",
        "Mana" => $"마나 {amount} 회복",
        _ => data.description,
    };

    // 가방 아이템 id(Uid 글자) → 가방 아이템
    private BagItem FindItem(string id)
    {
        if (inventory == null || !int.TryParse(id, out int uid)) return null;
        return inventory.Find(uid);
    }

    // ───────────── 보조 ─────────────

    // UIRoot 의 "움직임 줄이기" 설정을 숫자 연출에도 따른다
    private bool Minimal => uiRoot != null && uiRoot.reduceMotion;

    // 플레이어 숫자 연출 위치: playerHead 가 화면에 보이면 그 위, 아니면 플레이어 상태 칸 위
    private Vector2 PlayerValueOrigin()
    {
        if (playerHead != null && hud.Project(playerHead.position, out Vector2 projected))
            return projected;
        RectTransform box = hud.traveller;
        return box != null ? box.anchoredPosition + Vector2.up * (box.rect.height * 0.5f + 24f) : Vector2.zero;
    }

    // 적 slot → 이름표 번호
    private int IndexOf(int slot)
    {
        if (shownEnemies == null) return -1;
        for (int i = 0; i < shownEnemies.Length; i++)
            if (shownEnemies[i].Slot == slot) return i;
        return -1;
    }

    // "베기 8" 처럼 끝이 숫자인 예고 글자를 행동 이름과 수치로 나눈다
    private static void SplitIntent(string intent, out string action, out string amount)
    {
        action = intent ?? "";
        amount = "";
        int space = action.LastIndexOf(' ');
        if (space > 0 && int.TryParse(action.Substring(space + 1), out _))
        {
            amount = action.Substring(space + 1);
            action = action.Substring(0, space);
        }
    }

    // 위젯의 index 번째 글자를 바꾼다 (배치 데이터에 그 글자가 없으면 무시)
    private static void SetText(UiWidget widget, int index, string text)
    {
        if (widget.texts == null || index >= widget.texts.Length) return;
        var label = widget.texts[index];
        if (label != null && label.gameObject.activeSelf) label.text = text;
    }
}
