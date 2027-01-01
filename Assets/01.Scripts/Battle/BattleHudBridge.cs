using System.Collections.Generic;
using GameLab.UI;
using OZGL4.BattleCore;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

/// <summary>
/// 전투 진행(BattleDemo / BattleController)과 UI 담당의 전투 HUD(PF_BattleHUD)를 잇는 연결 컴포넌트.
/// HUD 코드는 건드리지 않고, 전투 이벤트를 듣고 HUD 의 공개 함수만 부른다.
///
/// 보여 주는 것
/// - 몬스터 이름표 (이름, HP, 다음 행동 예고)
/// - 공격 대상: 이름표나 몬스터 몸을 누르면 그 몬스터가 대상으로 선택된다 (발밑 표시 + 효과음).
///   전투 시작·대상 사망 시에는 살아 있는 첫 몬스터(도발 중이면 도발한 몬스터)가 자동으로 선택된다
/// - 플레이어 상태 (HP, 방어도, HP 감소 잔상)
/// - 층 표시, 턴 표시, 피격 후 체력 예고
/// - 피해·방어·회복 숫자 연출
/// - 가방 (PlayerBag 의 아이템). 아이템을 누르면 바로 사용, 공격 아이템은 선택된 대상을 공격
///   가방 아래 버튼(Space) = 턴 종료
///
/// 아직 연결하지 않은 것: 사운드·일시정지 버튼 (전투 레이아웃에서 빼고 그린다), 가방 안 아이템 옮기기
/// </summary>
// 12/19 전찬우 수정 · 가방 연계별 피격 시점 분리 · AI 확인 시 사용자에게 변경 안내
// public sealed class BattleHudBridge : MonoBehaviour, IItemTarget
public sealed partial class BattleHudBridge : MonoBehaviour, IItemTarget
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

    // 12/20 전찬우 · 분노는 BattlePack에서 불사조의 도끼(11007)에만 적용 · AI 검토 시 사용자에게 공유
    // [Header("무기 분노")]
    // [Tooltip("무기 분노 수치 설정 (Create → OZGL4 → Battle → Weapon Rage Settings). 비우면 기본값: 피격당 +1, 최대 5, 분노 1당 피해 +2")]
    // [SerializeField] private WeaponRageSettings rageSettings;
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
    // 12/18 전찬우 수정 · 적 공격은 모션이 닿을 때 HUD 갱신
    private OZGL4.Monsters.ChaTierView hitSource;
    private bool DelayPlayerHit => hitSource && hitSource.Tracks(bound) &&
        (bound.Phase == BattlePhase.EnemyTurn || hitSource.PendingHits);
    // 12/18 신영준 추가 · 내 공격 이동 연출 중에는 아이템·턴 종료 입력을 막음
    private PlayerBattlePresenter playerPresenter;
    private bool IsPlayerActing => playerPresenter && playerPresenter.IsPlayingAction;
    // 12/22 전찬우 · 공격 중 입력 예약 제거 · AI 검토 시 사용자에게 공유
    // 12/18 신영준 추가 (대기열 테스트판) · 연출 중 누른 아이템·턴 종료를 순서대로 보관했다가 연출이 끝나면 실행
    // private const int MaxQueuedInputCount = 3;
    // private const string EndTurnInput = "@endturn";
    // private readonly Queue<string> queuedInputQueue = new Queue<string>();

    private bool CanAct() => !IsPlayerActing && CombatOpen();

    private bool CombatOpen() =>
        isActiveAndEnabled && bound != null && bound.Phase == BattlePhase.PlayerTurn &&
        !bound.KnightBusy && (!hitSource || !hitSource.FishBusy) && !StrikesPending() && (!hud || hud.BossEffects?.Resolving != true) &&
        pendingImpacts.Count == 0 && (!hud || !hud.turnBanner || !hud.turnBanner.ShowingEnemy) &&
        (!uiRoot || (!uiRoot.HasModal && !uiRoot.IsBlocked));

    private TalkingBag bag;              // HUD 안의 가방 화면
    private BagInventory inventory;      // 플레이어 가방 데이터 (PlayerBag)
    private InventoryActions actions;    // 아이템 사용 판정 (보석 보너스, 소모품 제거)
    private int targetSlot = -1;         // 지금 선택된 공격 대상 적 slot (없으면 -1)
    private int pendingSlot = -1;        // 아이템을 쓸 대상 slot (TryApply 로 넘길 값)
    // 12/20 전찬우 · 무기별 분노는 BattlePack 한 곳에서 관리 · AI 검토 시 사용자에게 공유
    // private BagItem pendingItem;         // 지금 쓰는 가방 아이템 (TryApply 에서 무기 분노를 찾을 때 사용)
    // private WeaponRage rage;             // 가방 무기마다 쌓인 분노
    // /// <summary>가방 무기별 분노 (분노 표시 UI 용)</summary>
    // public WeaponRage Rage => rage ??= CreateRage();

    // 12/18 신영준 추가 · 플레이어를 실행 중에 생성하므로 생성하는 쪽(PlayerSpawner)이 Awake 전에 넘김
    public void InitPlayer(PlayerStatus status, Transform head)
    {
        playerStatus = status;
        playerHead = head;
    }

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
            // 12/18 신영준 추가 · 플레이어 연출 담당 찾기 (없으면 막지 않음)
            playerStatus.TryGetComponent(out playerPresenter);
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
        // 12/20 전찬우 · BattlePack 생성 시 분노 초기화, HUD 재연결 시 유지 · AI 검토 시 사용자에게 공유
        // // 무기 분노: 설정에 따라 전투마다 0 으로 되돌린다
        // Rage.Settings = rageSettings;
        // if (Rage.ResetEachBattle) Rage.Clear();

        bound = battle;
        // 12/19 전찬우 · 달샘 등불의 실제 마나 회복량만 표시 · AI 검토 시 사용자에게 공유
        lastMp = playerStatus ? playerStatus.CurrentMp : 0;
        refillTurn = 0;
        // 12/18 전찬우 수정 · 실제 발동 아이템만 연출 · AI 확인 시 사용자에게 변경 안내
        if (bound.Pack!=null) bound.Pack.Triggered+=OnTriggered;
        bound.Changed += Refresh;
        bound.TurnStarted += OnTurnStarted;
        bound.EnemyDamaged += OnEnemyDamaged;
        bound.EnemyDied += OnEnemyDied;
        bound.PlayerGuarded += OnPlayerGuarded;
        bound.BattleEnded += OnBattleEnded;
        bound.PlayerHealed += OnPlayerHealed;

        lastHp = playerStatus != null ? playerStatus.CurrentHp : -1;
        targetSlot = -1; // 새 전투는 대상 없음에서 시작 → Refresh 에서 기본 대상 자동 선택
        if (hud != null)
        {
            BuildAnchors(battle);
            var presentation = battleDemo.GetComponent<OZGL4.Monsters.ChaTierView>();
            if (playerPresenter && uiRoot && hud.itemCue && bound.Pack != null)
            {
                impacts = new BattleImpact(transform, worldCamera ? worldCamera : Camera.main, uiRoot,
                    playerPresenter, presentation);
                hud.itemCue.Impacts = impacts;
                hud.itemCue.BindStrikes(playerPresenter, StartStrike);
                playerPresenter.StrikesPending = StrikesPending;
                if (presentation)
                {
                    presentation.HoldActions = StrikesPending;
                    presentation.HoldLastFall = StrikeWaits;
                }
                playerPresenter.Struck += ShowBlockedStrike;
            }
            hud.Attach(worldCamera != null ? worldCamera : Camera.main, anchors, presentation);
            // 12/18 전찬우 수정 · 통합 씬의 명패와 행동 정보 연결
            // 후속 AI 인계 · 이 파일 검토 시 사용자에게 변경 내용과 이유 안내
            hud.BindGuide(battle, playerStatus, battleDemo.EncounterPreview);
            // 12/18 전찬우 수정 · 적 모션 종료 후 다음 행동 표시
            if (hud.turnBanner) hud.turnBanner.PlayerReady += ShowPlayerTurn;
            // 12/18 전찬우 수정 · 통합 전투의 적중 신호 구독
            if (hud.turnBanner && presentation)
            {
                hitSource = presentation;
                hitSource.CombatAudio = uiRoot;
                hitSource.EquipmentArt = itemLibrary;
                hitSource.MonsterHealthPresented += ShowMonsterHealth;
                hitSource.StrikeStarting += FaceAttacker;
                hitSource.HitPresented += PresentHit;
                hitSource.StanceShown += ShowFishStance;
                // 12/26 전찬우 · 반격 숫자와 명패는 단검이 닿을 때 함께 표시. AI 검토 시 사용자에게 공유.
                hitSource.RipostePresented += PresentRiposte;
            }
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
        // 12/22 전찬우 · 예약 데이터 제거 · AI 검토 시 사용자에게 공유
        // 12/18 신영준 추가 (대기열 테스트판) · 이전 전투의 입력은 버림
        // queuedInputQueue.Clear();
        if (bound == null) return;
        // 12/19 전찬우 · 이전 전투의 타격 연출과 발동 구독이 다음 전투에 남지 않도록 정리 · AI 검토 시 사용자에게 공유
        if (hud && hud.itemCue)
        {
            hud.itemCue.Impacts = null;
            hud.itemCue.FinishSequence();
            hud.itemCue.BindStrikes(null, null);
        }
        if (playerPresenter) playerPresenter.StrikesPending = null;
        if (battleDemo && battleDemo.TryGetComponent<OZGL4.Monsters.ChaTierView>(out var actors))
            actors.HoldActions = actors.HoldLastFall = null;
        if (playerPresenter) playerPresenter.Struck -= ShowBlockedStrike;
        impacts?.Dispose();
        impacts = null;
        struckSlots.Clear();
        pendingImpacts.Clear();
        falling.Clear();
        if (bound.Pack!=null) bound.Pack.Triggered-=OnTriggered;
        bound.Changed -= Refresh;
        bound.TurnStarted -= OnTurnStarted;
        bound.EnemyDamaged -= OnEnemyDamaged;
        bound.EnemyDied -= OnEnemyDied;
        bound.PlayerGuarded -= OnPlayerGuarded;
        bound.BattleEnded -= OnBattleEnded;
        bound.PlayerHealed -= OnPlayerHealed;
        // 12/18 전찬우 수정 · 전투별 명패 해제
        if (hud && hud.turnBanner) hud.turnBanner.PlayerReady -= ShowPlayerTurn;
        // 12/18 전찬우 수정 · 이전 전투 적중 신호 해제
        if (hitSource)
        {
            hitSource.StrikeStarting -= FaceAttacker;
            hitSource.HitPresented -= PresentHit;
            hitSource.StanceShown -= ShowFishStance;
            hitSource.MonsterHealthPresented -= ShowMonsterHealth;
            hitSource.RipostePresented -= PresentRiposte;
        }
        if (hitSource)
        {
            hitSource.CombatAudio = null;
            hitSource.EquipmentArt = null;
        }
        hitSource = null;
        if (hud != null) hud.ReleaseGuide();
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
#if UNITY_EDITOR
        hud.SetPracticePlate(battleDemo.FiveSeatPractice ? 5 : battleDemo.FourSeatPractice ? 4 : 3);
#endif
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
                knight = battle.Knights != null,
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
        // RefreshTarget();
        // 노리던 적이 화면에서 쓰러진 뒤에 다음 적으로 선택 표시를 옮긴다.
        if (bound.Finished || !falling.Contains(targetSlot)) RefreshTarget();
        RefreshPlace();
        RefreshTurn();
        RefreshPlayer();
        if (hideOverheadBars) HideOverheadBars();
    }

    // 몬스터 이름표: [0] 행동 이름, [2] 행동 수치, [3] 이름, [4] "HP / 최대"
    // 12/18 전찬우 수정 · 적의 비공개 행동을 피해 0으로 표시하는 문제
    // 12/21 전찬우 · 피격 예고 카드 정리 · AI 검토 시 사용자에게 공유
    // private bool hiddenIntent;


    private bool RefreshCompanions()
    {
        if (bound.Encounter?.Boss == null || hud == null || shownEnemies == null) return false;
        int count = Mathf.Min(bound.Enemies.Count, hud.plates.Length);
        bool changed = count != shownEnemies.Length;
        for (int i = 1; i < count && !changed; i++)
            changed = shownEnemies[i] != bound.Enemies[i];
        if (!changed) return false;
        if (targetSlot > 0 && targetSlot < shownEnemies.Length &&
            bound.GetEnemy(targetSlot) != shownEnemies[targetSlot])
        {
            var previous = shownEnemies[targetSlot];
            if (previous != null && bag && bag.speech && bag.speech.text == TargetLine(previous))
                bag.Say("", true);
            targetSlot = 0;
        }
        BuildAnchors(bound);
        hud.Companions(anchors);
        return true;
    }

    private void RefreshEnemies()
    {
        // The resolver can finish the battle before the queued boss attack makes contact.
        if (bound.Phase == BattlePhase.Lost && bound.Encounter?.Boss != null &&
            hitSource && hitSource.Tracks(bound) && hitSource.PlayingActions) return;
        // 12/18 전찬우 수정 · 돌진 중 다음 턴 예고가 먼저 뜨는 문제
        if (hud && hud.turnBanner && hud.turnBanner.ShowingEnemy && !bound.Finished) return;
        // 12/21 전찬우 · 피격 예고 카드 정리 · AI 검토 시 사용자에게 공유
        // hiddenIntent = false;

        bool rebound = RefreshCompanions();
        if (shownEnemies == null) return;
        for (int i = 0; i < shownEnemies.Length; i++)
        {
            EnemyState enemy = shownEnemies[i];
            if (hud && hud.BossEffects?.Holding(enemy.Slot) == true) continue;
            if (enemy.IsDead && bound.Encounter?.Trees != null && battleDemo.Stage.GetUnit(enemy.Slot) is { } held &&
                held.TryGetComponent<OZGL4.Monsters.TreantGrowth>(out var tree) && tree.AwaitingContact)
                continue;
            // 12/19 전찬우 · 타격 전에 적 명패 체력이 먼저 줄어드는 현상 방지 · AI 검토 시 사용자에게 공유
            if (!enemy.IsDead && bound.Phase==BattlePhase.PlayerTurn && pendingImpacts.ContainsKey(enemy.Slot)) continue;
            if (!enemy.IsDead && hitSource && hitSource.WaitingForRiposte(enemy.Slot)) continue;

            // 마지막 타격이 화면에 닿기 전에는 이름표를 그대로 둔다.
            if (falling.Contains(enemy.Slot)) continue;

            // 쓰러진 몬스터는 이름표를 숨기고 대상에서 뺀다 (머리 위치가 없으면 HUD 가 이름표를 끈다)
            if (bound.Knights != null)
            {
                if (!bound.Knights.Visible(i)) anchors[i].head = null;
                anchors[i].isTargetable = bound.CanTarget(i);
            }
            else if (enemy.IsDead)
            {
                anchors[i].head = null;
                anchors[i].isTargetable = false;
            }

            UiWidget plate = panel.Find("enemy_nameplate_" + i);
#if UNITY_EDITOR
            if (i >= 3 && hud && (battleDemo.FourSeatPractice || battleDemo.FiveSeatPractice)) plate = hud.PracticeSlot(i);
#endif
            if (plate == null) continue;
            SplitIntent(bound.GetIntent(enemy.Slot), out string action, out string amount);
            // 12/21 전찬우 · 피격 예고 카드 정리 · AI 검토 시 사용자에게 공유
            // hiddenIntent |= !enemy.IsDead && action == "?";

            SetText(plate, 0, action);
            SetText(plate, 2, amount);
            // 작은 이름표에서는 베른의 칭호를 덜어 세 자리 체력과 간격을 둔다.
            string plateName = enemy.MonsterId == OZGL4.Monsters.BernPattern.Id ? "베른" : DisplayName(enemy);
            SetText(plate, 3, plateName);
            SetText(plate, 4, $"{enemy.Hp} / {enemy.MaxHp}");
            // 12/18 전찬우 수정 · 행동과 남은 체력 반영
            if (hud != null) hud.Guide?.Enemy(i, enemy, amount);
        }
        if (hud != null)
        {
            hud.ShowCount(shownEnemies.Length);
            // 새 소환물의 실제 글자와 게이지 폭이 정해진 뒤 첫 프레임부터 머리 위에 놓는다.
            if (rebound) hud.ProjectAll();
        }
    }

    // 층 표시: [0] "제N층", [2] 전투 종류
    private void RefreshPlace()
    {
        UiWidget place = panel.Find("hud_place_0");
        if (place == null) return;
        // 12/22 전찬우 수정 · 투기장 편성의 최소 층 대신 현재 지도 층을 표시. AI 검토 시 사용자에게 변경 사항 공유.
        // int round = bound.Setup.Round;
        var owner = panel.bag ? panel.bag.Owner : null;
        var run = owner ? owner.Run : null;
        int round = run && run.Floor > 0 ? run.Floor : bound.Setup.Round;
        SetText(place, 0, round > 0 ? $"제{round}층" : "전투");
        if (bound.Setup.Grade == MonsterGrade.FinalBoss && battleDemo.EncounterPreview?.ItemTarget.ActionsLeft is int left)
        {
            var counter = place.texts[2];
            counter.richText = true;
            string color = left <= 1 ? "#FF9374" : left <= 3 ? "#FFB46A" : "#FFDA84";
            counter.text = left == 0 ? "턴 강제 종료" :
                $"<color={color}><b><size=110%>{left}회</size></b></color> 행동 후 턴 종료";
            return;
        }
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
        // 12/18 전찬우 수정 · 마지막 타격 전에 패배 문구 숨김
        if (DelayPlayerHit) return;
        // 12/18 전찬우 수정 · 턴 배너와 우측 표시 동기화
        if (hud && hud.turnBanner && hud.turnBanner.ShowingEnemy && !bound.Finished) return;
        UiWidget stamp = panel.Find("hud_turn-stamp_0");
        if (stamp == null) return;
        int number = Mathf.Max(1, bound.Turn);
        string phase = bound.Phase switch
        {
            BattlePhase.PlayerTurn => "나의 턴",
            BattlePhase.EnemyTurn => "적의 턴",
            BattlePhase.Won => "승리",
            BattlePhase.Lost => "패배",
            _ => "",
        };
        if (hud) hud.ShowTurn(stamp.texts, number, phase);
        else
        {
            SetText(stamp, 0, $"TURN {number:00}");
            SetText(stamp, 1, phase);
        }
    }

    // 플레이어 상태와 "피격 후 체력" 예고 (이번 턴을 끝내면 받을 피해 = 전투의 PendingDamage, 방어도 반영됨)
    private void RefreshPlayer()
    {
        if (playerStatus == null || panel == null || bound == null) return;
        // 12/18 전찬우 수정 · 다음 타격의 체력·방어도 선반영 방지
        if (DelayPlayerHit || hud && hud.BossEffects?.HoldingPlayer == true) return;

        int hp = playerStatus.CurrentHp;
        int maxHp = playerStatus.MaxHp;
        int block = playerStatus.CurrentBlock;

        UiWidget traveller = panel.Find("hud_traveller_0");
        if (traveller != null) SetText(traveller, 0, hud ? hud.ShowAdventurer(playerStatus, playerName) : playerName);
        if (hud != null) hud.ShowStatus(hp, maxHp, block, lastHp >= 0 ? Mathf.Max(lastHp, hp) : hp);
        lastHp = hp;

        // 12/18 전찬우 수정 · 행동 카드와 기존 피격 예고의 중복 갱신 방지
        // 12/21 전찬우 · 현재 체력과 적 명패만 갱신 · AI 검토 시 사용자에게 공유
        // if (hud != null && hud.Guide != null)
        // {
        //     hud.Guide.Incoming(hiddenIntent);
        //     return;
        // }
        // UiWidget readout = panel.Find("hud_readout_0");
        // if (readout == null) return;
        // int pending = bound.PendingDamage;
        // SetText(readout, 1, hp.ToString());
        // if (hiddenIntent)
        // {
        //     SetText(readout, 3, "?");
        //     SetText(readout, 4, "적 행동 미공개");
        //     return;
        // }
        // SetText(readout, 3, Mathf.Max(0, hp - pending).ToString());
        // SetText(readout, 4, pending > 0 ? $"적 공격 · 받을 피해 {pending}" : "받을 피해 없음");
        if (hud != null) hud.Guide?.Refresh();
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

    // 12/19 전찬우 · 턴 시작 시 실제 마나 회복량을 HUD에 표시 · AI 검토 시 사용자에게 공유
    // private void OnTurnStarted(int turn) => Refresh();
    private void OnTurnStarted(int turn)
    {
        Refresh();
        if (!hud || !hud.turnBanner || !hud.turnBanner.ShowingEnemy) ShowRefill(turn);
    }

    private void ShowPlayerTurn()
    {
        Refresh();
        RefreshMana();
        if (bound != null) ShowRefill(bound.Turn);
    }

    // 몬스터 피격: 그 몬스터 이름표 위에 피해 숫자
    private void OnEnemyDamaged(int slot, int damage, int hp)
    {
        if (hud == null || damage <= 0) return;
        // 12/19 전찬우 · 사망 처리는 지연 없이 유지하고 아이템 피격만 연출에 맞춰 대기 · AI 검토 시 사용자에게 공유
        if (hitSource && hitSource.WaitingForRiposte(slot)) return;
        if (hud.BossEffects?.Relay(slot, damage, hp, Refresh) == true) return;
        if (Recording && impacts != null && !struckSlots.Contains(slot)) struckSlots.Add(slot);
        if (Recording && hp>0) QueueDamage(slot,damage,hp);
        // 연쇄 중 쓰러진 적은 쓰러뜨린 장비가 닿을 때 숫자와 명패를 함께 정리한다.
        else if (Recording && hitSource && hitSource.HoldsFall(slot)) QueueFall(slot,damage);
        else PresentDamage(slot,damage);
    }

    private void ShowMonsterHealth(int slot, int change, int hp)
    {
        if (!hud || !hud.isActiveAndEnabled || bound?.Encounter is not { } encounter ||
            (encounter.Trees == null && encounter.Fish == null)) return;
        int i = IndexOf(slot);
        if (i < 0) return;
        hud.Guide?.ShowHealth(i, hp);
        var origin = change > 0 && encounter.Fish != null ? FishStatusOrigin(i) : hud.DamageOrigin(i);
        if (change > 0) hud.ShowValue(BattleValue.Heal, change, origin, Minimal);
        else hud.Impact("반동 " + change, origin, new Color32(255, 211, 149, 255), Minimal);
    }

    private static Color32 StanceTint(bool shield) =>
        shield ? new Color32(255, 220, 148, 255) : new Color32(151, 235, 224, 255);

    private Vector2 FishStatusOrigin(int index)
    {
        var plate = hud.plates[index];
        var p = plate.anchoredPosition + Vector2.up * (BattleHud.PlateSize(plate).y * .5f + 32f);
        // 명패 위에 시전 이름을 놓는다. 두 줄로 배치된 명패나 화면 위쪽과 만날 때만 빈칸을 찾는다.
        if (p.y > -68f) return hud.DamageOrigin(index);
        var area = new Rect(p.x - 85, p.y - 17, 170, 68);
        for (int i = 0; i < shownEnemies.Length; i++)
        {
            var other = hud.plates[i];
            if (i == index || !other || !other.gameObject.activeInHierarchy) continue;
            var size = BattleHud.PlateSize(other);
            if (area.Overlaps(new Rect(other.anchoredPosition - size * .5f, size))) return hud.DamageOrigin(index);
        }
        return p;
    }

    private void ShowFishStance(int slot)
    {
        if (!hud || !hud.isActiveAndEnabled || bound?.Encounter?.Fish is not { } fish || bound.Finished) return;
        int index = IndexOf(slot);
        if (index < 0 || (!fish.CanDodge(slot) && !fish.CanParry(slot))) return;
        if (hud.TryGetComponent<BattleIntentView>(out var details)) details.ShowStance(index, slot);
        hud.Impact(fish.StanceName(slot), FishStatusOrigin(index), StanceTint(fish.ShieldBearer(slot)), Minimal, hold: .86f);
    }

    private void PresentRiposte(int slot,int damage)
    {
        if (bound==null || !hud || !hud.isActiveAndEnabled) return;
        // 12/26 전찬우 · 다음 행동은 숨긴 채 반격이 닿은 적의 체력만 바꾼다. AI 검토 시 사용자에게 공유.
        int index=IndexOf(slot);
        if (index<0 || bound.GetEnemy(slot) is not EnemyState target) return;
        hud.Guide?.ShowHealth(index,target.Hp);
        // 12/26 전찬우 · 체력이 이미 1인 적은 실제 피해가 없어 피격 신음을 내지 않는다. AI 검토 시 사용자에게 공유.
        // if (battleDemo && battleDemo.Stage!=null) impacts?.Riposte(battleDemo.Stage.GetUnit(slot));
        if (battleDemo && battleDemo.Stage!=null) impacts?.Riposte(battleDemo.Stage.GetUnit(slot), damage);
        if (damage>0) PresentDamage(slot,damage);
    }

    private void PresentDamage(int slot, int damage)
    {
        int index = IndexOf(slot);
        if (index < 0) return;
        // RectTransform plate = hud.plates[index];
        // 12/18 전찬우 수정 · 축소한 명패 위에 피해 숫자 정렬
        // Vector2 origin = plate.anchoredPosition + Vector2.up * (plate.rect.height * 0.5f + 32f);
        // 12/20 전찬우 · 그로기 배지와 피격 숫자 분리 · AI 검토 시 사용자에게 공유
        // Vector2 origin = plate.anchoredPosition + Vector2.up * (BattleHud.PlateSize(plate).y * 0.5f + 32f);
        Vector2 origin = hud.DamageOrigin(index);
        hud.ShowValue(BattleValue.Damage, damage, origin, Minimal);
    }

    // 몬스터 사망: 이름표 숨김·대상 제외는 Refresh 에서 처리
    private void OnEnemyDied(int slot) => Refresh();

    // 방어: 플레이어 쪽에 방어도 숫자
    private void OnPlayerGuarded(int amount)
    {
        if (hud && hud.BossEffects?.RelayPlayer(BattleValue.Block, amount, RefreshPlayer) == true) return;
        // 12/19 전찬우 · 방어도 숫자가 아이템 발동보다 먼저 뜨는 현상 방지 · AI 검토 시 사용자에게 공유
        if (Recording)
        {
            recording.OnImpact(() => {
                if (hud && hud.isActiveAndEnabled) hud.ShowValue(BattleValue.Block, amount, PlayerValueOrigin(), Minimal);
            });
            return;
        }
        if (hud != null) hud.ShowValue(BattleValue.Block, amount, PlayerValueOrigin(), Minimal);
    }

    // 전부 흡수한 타격만 짧게 알린다. 일부 피해를 받았을 때는 HP 손실 한 줄만 표시한다.
    private const float BlockTextLift = 66f; // 방어막이 가장 커지는 순간에도 글자 아래 여백을 둔다.

    private void ShowBlockedStrike(OZGL4.Monsters.MonsterUnit attacker, int blocked, int hpDamage)
    {
        if (blocked > 0 && hpDamage == 0 && hud && hud.isActiveAndEnabled)
            hud.Impact("막기", PlayerValueOrigin() + Vector2.up * BlockTextLift, new Color32(170, 218, 255, 255), Minimal);
    }

    // 플레이어 피격 (PlayerStatus 이벤트): HP 가 깎인 만큼 피해 숫자
    private void OnPlayerDamaged(int blocked, int hpDamage)
    {
        // 12/20 전찬우 · BattlePack.Damaged와 피격당 분노 중복 적립 방지 · AI 검토 시 사용자에게 공유
        // // 무기 분노: 전투 중 피해를 받으면 가방 무기마다 분노를 쌓는다 (연출 지연과 상관없이 바로)
        // if (bound != null && !bound.Finished && (hpDamage > 0 || Rage.CountBlockedHits && blocked > 0))
        // {
            // BagInventory bagItems = inventory ?? (PlayerBag.Instance != null ? PlayerBag.Instance.Inventory : null);
            // if (bagItems != null) Rage.AddHit(bagItems.Items);
        // }
        if (bound == null || hud == null) return;
        // 12/18 전찬우 수정 · 반사 피해는 즉시, 적 공격은 접촉 시 표시
        if (DelayPlayerHit) return;
        if (hud.BossEffects?.RelayReflection(blocked, hpDamage, RefreshPlayer) != true)
        {
            ShowBlockedStrike(null, blocked, hpDamage);
            hud.ShowValue(BattleValue.Hurt, hpDamage, PlayerValueOrigin(), Minimal);
        }
        if (!bag || hpDamage <= 0) return;
        // 반사 피해는 공격이 맞는 프레임에 한 번 들려준다. 두 번째 충격은 클립 안에 있다.
        if (Recording && impacts != null && impacts.Sound("DragonRebound") is { } rebound &&
            battleDemo && battleDemo.Stage != null && battleDemo.Stage.GetUnit(0) is { } boss &&
            boss.Grade == MonsterGrade.FinalBoss)
        {
            var cue = recording;
            recording.OnImpact(() => {
                if (!bag || !cue || cue.Flushing || !uiRoot) return;
                bag.React(BagReaction.Hurt, false);
                uiRoot.PlayContact(rebound, 1.85f, .12f);
            });
        }
        // 가시복은 접촉 순간 전용음을 낸다. 가방 표정과 반동만 유지하고 금속음은 겹치지 않는다.
        else if (bound.Encounter?.Fish?.ReflectingThorns == true && hitSource && hitSource.CombatAudio && hitSource.Tracks(bound))
            bag.React(BagReaction.Hurt, false);
        else bag.React(BagReaction.Hurt);
    }

    // 12/18 전찬우 수정 · 타격별 숫자·게이지·가방 반응 동기화
    private void PresentHit(OZGL4.Monsters.ChaTierView.PlayerHit hit)
    {
        if (bound == null || !hud || !playerStatus) return;
        hud.ShowStatus(hit.hp, playerStatus.MaxHp, hit.block, lastHp);
        lastHp = hit.hp;
        // 12/26 전찬우 · 체력과 분노 표시 동기화. AI 검토 시 사용자에게 공유.
        hud.bagStatus.ShowFury(hit.fury);
        hud.Guide?.EnemyResult(true, hit.damage);
        if (hit.damage <= 0) return;
        hud.ShowValue(BattleValue.Hurt, hit.damage, PlayerValueOrigin(), Minimal);
        // 피격음은 접촉 시점에 한 번만 낸다. 가방의 표정과 반동은 유지한다.
        if (bag) bag.React(BagReaction.Hurt, impacts == null);
    }

    // 회복: 플레이어 쪽에 회복 숫자
    private void OnPlayerHealed(int amount)
    {
        if (hud && hud.BossEffects?.RelayPlayer(BattleValue.Heal, amount, RefreshPlayer) == true) return;
        // 12/19 전찬우 · 회복 숫자가 아이템 발동보다 먼저 뜨는 현상 방지 · AI 검토 시 사용자에게 공유
        if (Recording)
        {
            recording.OnImpact(() => {
                if (hud && hud.isActiveAndEnabled) hud.ShowValue(BattleValue.Heal, amount, PlayerValueOrigin(), Minimal);
            });
            return;
        }
        if (hud != null) hud.ShowValue(BattleValue.Heal, amount, PlayerValueOrigin(), Minimal);
    }

    // 12/19 전찬우 · 기본 회복과 등불 추가 충전 구분 · AI 검토 시 사용자에게 공유
    // private void OnPlayerMpChanged(int current, int max) => RefreshMana();
    private void OnPlayerMpChanged(int current, int max)
    {
        TrackRefill(current);
        RefreshMana();
    }

    private void OnPlayerHpChanged(int current, int max) => RefreshPlayer();
    private void OnPlayerBlockChanged(int block) => RefreshPlayer();

    // 승패가 나면 턴 표시를 승리/패배로 바꾸고 가방 입력을 막는다. HUD 는 결과 버튼을 누를 때까지 남긴다.
    private void OnBattleEnded(bool victory)
    {
        ClearTarget();
        if (bag != null)
        {
            bag.action.button.interactable = false;
            bag.action.Refresh();
        }
        Refresh();
    }

    // 이름표를 누름: 그 몬스터를 공격 대상으로 선택 (공격은 하지 않는다)
    private void OnTargetChosen(int slot) => SelectTarget(slot);

    // 입력 처리
    // - 마우스 왼쪽 클릭: UI 위가 아니면 몬스터 몸을 눌렀는지 확인해 대상으로 선택
    // - Space: 가방 아래 버튼 (턴 종료)
    private void Update()
    {
        CheckPress();
        if (bound == null) return;
        // 메뉴·전투 입력 중복 방지: HUD 가 꺼져 있거나 팝업·입력 차단 중이면 전투 입력을 받지 않는다
        if (panel != null && !panel.gameObject.activeInHierarchy) return;
        if (uiRoot != null && (uiRoot.HasModal || uiRoot.IsBlocked)) return;
        // 12/22 전찬우 · 후속 입력 자동 실행 제거 · AI 검토 시 사용자에게 공유
        // 12/18 신영준 추가 (대기열 테스트판) · 연출이 끝났으면 기다리던 입력 하나 실행
        // RunQueuedInput();

        var mouse = Mouse.current;
        // 12/18 전찬우 수정 · 모델 외곽선이 없는 씬만 기존 콜라이더 판정
        // if (mouse != null && mouse.leftButton.wasPressedThisFrame && !IsPointerOverUi())
        if ((hud == null || hud.MonsterFocus == null) && mouse != null && mouse.leftButton.wasPressedThisFrame && !IsPointerOverUi())
        {
            int slot = PickEnemyUnderMouse(mouse.position.ReadValue());
            if (slot >= 0) SelectTarget(slot);
        }

        var keys = Keyboard.current;
        if (keys == null || bag == null) return;
        // Esc: 통합 HUD 의 설정 화면 열기
        if (keys.escapeKey.wasPressedThisFrame)
        {
            if (hud != null) hud.OpenSettings?.Invoke();
        }
        else if (keys.spaceKey.wasPressedThisFrame && bag.action.button.IsInteractable()) OnBagRequested("action");
    }

    // 12/18 전찬우 수정 · UI 이벤트 처리 후 호버와 클릭에 같은 모델 판정 사용
    private void LateUpdate()
    {
        if (!hud || hud.MonsterFocus == null) return;
        var focus = hud.MonsterFocus;
        var mouse = Mouse.current;
        if (bound == null || bound.Phase != BattlePhase.PlayerTurn || !hud.isActiveAndEnabled ||
            (uiRoot && uiRoot.CapturesGameInput) || mouse == null || IsPointerOverUi())
        {
            focus.Clear();
            return;
        }
        int slot = focus.Point(mouse.position.ReadValue());
        if (slot >= 0 && mouse.leftButton.wasPressedThisFrame) SelectTarget(slot);
    }

    // ───────────── 공격 대상 선택 ─────────────

    // 적 하나를 공격 대상으로 고른다. 효과음을 내고 발밑 표시를 옮긴다.
    // 도발 중인 적이 있으면 다른 적은 고를 수 없고, 가방이 그 이유를 말한다.
    private void SelectTarget(int slot)
    {
        if (bound == null || bound.Phase != BattlePhase.PlayerTurn) return;
        EnemyState enemy = bound.GetEnemy(slot);
        if (enemy == null || enemy.IsDead && !bound.CanTarget(slot)) return;

        // 12/21 전찬우 · 금지된 대상을 눌러도 현재 도발자 선택 유지 · AI 검토 시 사용자에게 공유
        // int forced = bound.ForcedTargetSlot;
        // if (forced >= 0 && forced != slot)
        // {
        //     targetSlot = forced;
        //     ApplyTargetFocus();
        //     if (bag != null) bag.Say($"{DisplayName(bound.GetEnemy(forced))}이 도발 중이라 그쪽만 노릴 수 있어.");
        //     return;
        // }
        if (!bound.CanTarget(slot))
        {
            RefreshTarget();
            if (bag) bag.Say("도발 중인 적을 먼저 노려야 해.");
            return;
        }

        bool changed = targetSlot != slot;
        targetSlot = slot;
        ApplyTargetFocus();
        PlaySelectSound();
        // The boss plate already names the target. Don't talk over a bind or drain.
        if (changed && bag != null && bound.Encounter?.Boss == null) bag.Say(TargetLine(enemy));
    }

    private static string TargetLine(EnemyState enemy) => $"{DisplayName(enemy)}부터 치자.";

    // 대상이 없거나 쓰러졌으면 기본 대상(도발한 적 → 살아 있는 첫 적)으로 바꾸고 표시를 갱신한다
    private void RefreshTarget()
    {
        if (bound == null) return;
        if (bound.Finished)
        {
            ClearTarget();
            return;
        }

        // 12/21 전찬우 · 사망과 도발 만료 때만 대상 교체 · AI 검토 시 사용자에게 공유
        // int forced = bound.ForcedTargetSlot;
        // EnemyState current = targetSlot >= 0 ? bound.GetEnemy(targetSlot) : null;
        // if (forced >= 0) targetSlot = forced;
        // else if (current == null || current.IsDead) targetSlot = bound.DefaultTargetSlot;
        targetSlot = bound.ResolveTarget(targetSlot);
        ApplyTargetFocus();
    }

    // 선택된 대상의 이름표 번호로 HUD 의 대상 표시(발밑 링)를 켜고, 가방 얼굴이 그 이름표를 보게 한다
    private void ApplyTargetFocus()
    {
        int index = IndexOf(targetSlot);
        FocusPlayer(targetSlot);
        if (hud != null) hud.Focus(index, index >= 0);
        if (bag != null) bag.face.target = hud != null && index >= 0 ? hud.plates[index] : null;
    }

    // 클릭, 도발, 사망에 따른 자동 선택을 같은 방향 전환 경로로 보낸다.
    private void FocusPlayer(int slot)
    {
        // 12/26 전찬우 · 추가 모험가의 대상 전환과 기계기사 코어의 첫 타격 연결. AI 검토 시 사용자에게 공유.
        // (!pose.Spellblade && !pose.Lucia)) return;
        // 피해 계산은 적 동작보다 먼저 끝난다. 나의 턴을 표시할 때 PlayerReady가 선택을 다시 반영한다.
        if (slot >= 0 && hud && hud.turnBanner && hud.turnBanner.ShowingEnemy) return;
        var enemy = slot >= 0 && battleDemo && battleDemo.Stage != null ? battleDemo.Stage.GetUnit(slot) : null;
        FacePlayerToward(enemy ? enemy.transform : null);
    }

    private void FaceAttacker()
    {
        if (!hitSource || !hitSource.Tracks(bound)) return;
        var attacker = hitSource.IncomingAttacker;
        if (attacker) FacePlayerToward(attacker.transform);
    }

    private void FacePlayerToward(Transform target)
    {
        if (!playerStatus || !playerStatus.TryGetComponent<PlayerAnimation>(out var pose)) return;
        if (pose.Spellblade) pose.Spellblade.Focus(target);
        else if (pose.Clockwork) pose.Clockwork.Focus(target, hud ? hud.GroundMarker : null);
        else if (pose.Assassin) pose.Assassin.Focus(target);
        else if (pose.Berserker) pose.Berserker.Focus(target);
        else if (pose.Lucia) pose.Lucia.Focus(target);
        else pose.FocusAdventurer(target);
    }

    // 대상 선택을 비우고 표시를 끈다 (전투 끝·HUD 내릴 때)
    private void ClearTarget()
    {
        targetSlot = -1;
        FocusPlayer(-1);
        if (hud != null) hud.Focus(0, false);
        if (bag != null) bag.face.target = null;
    }

    // 12/22 전찬우 · 입력 즉시 판정으로 변경 · AI 검토 시 사용자에게 공유
    // 12/18 신영준 추가 (대기열 테스트판) · 연출 중 입력 보관. 턴 종료가 들어온 뒤의 입력은 받지 않음
    // private void QueueInput(string input)
    // {
    //     if (queuedInputQueue.Count >= MaxQueuedInputCount || queuedInputQueue.Contains(EndTurnInput))
    //     {
    //         return;
    //     }
    //     queuedInputQueue.Enqueue(input);
    // }
    // 12/18 신영준 추가 (대기열 테스트판) · 플레이어 연출이 끝났으면 보관한 입력을 하나씩 실행
    // 다음 입력은 그 입력의 연출이 끝난 뒤 프레임에 실행됨
    // private void RunQueuedInput()
    // {
    //     if (queuedInputQueue.Count == 0 || IsPlayerActing)
    //     {
    //         return;
    //     }
        // 적 턴이나 전투 끝이면 남은 입력은 의미가 없으므로 버림
    //     if (bound.Phase != BattlePhase.PlayerTurn)
    //     {
    //         queuedInputQueue.Clear();
    //         return;
    //     }
    //     string input = queuedInputQueue.Dequeue();
    //     if (input == EndTurnInput)
    //     {
    //         queuedInputQueue.Clear();
    //         OnBagRequested("action");
    //         return;
    //     }
    //     OnItemChosen(input);
    // }

    // 대상 선택 효과음 (UI 담당 사운드 설정의 select 소리)
    private void PlaySelectSound()
    {
        if (uiRoot == null || uiRoot.style == null || uiRoot.style.sounds == null) return;
        uiRoot.Play(uiRoot.style.sounds.select);
    }

    // 마우스가 UI(가방·이름표·버튼 등) 위에 있는지. UI 위 클릭은 몬스터 선택으로 보지 않는다
    private static bool IsPointerOverUi() =>
        EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

    // 화면 좌표 아래에 있는 살아 있는 몬스터의 slot. 몬스터 몸의 Collider 로 판정하고, 여럿이면 가장 가까운 것. 없으면 -1
    private int PickEnemyUnderMouse(Vector2 screenPoint)
    {
        if (shownEnemies == null || battleDemo.Stage == null) return -1;
        Camera cam = worldCamera != null ? worldCamera : Camera.main;
        if (cam == null) return -1;

        Ray ray = cam.ScreenPointToRay(screenPoint);
        int best = -1;
        float bestDistance = float.MaxValue;
        foreach (EnemyState enemy in shownEnemies)
        {
            if (enemy.IsDead && !bound.CanTarget(enemy.Slot)) continue;
            OZGL4.Monsters.MonsterUnit unit = battleDemo.Stage.GetUnit(enemy.Slot);
            if (unit == null) continue;
            foreach (Collider body in unit.GetComponentsInChildren<Collider>())
            {
                if (!body.enabled || !body.Raycast(ray, out RaycastHit hit, 500f)) continue;
                if (hit.distance >= bestDistance) continue;
                bestDistance = hit.distance;
                best = enemy.Slot;
            }
        }
        return best;
    }

    // ───────────── 가방 ─────────────

    // 가방을 켠다: 말풍선·버튼 설정, 아이템 그리기, 입력 구독
    private void ShowBag(UiExample screen)
    {
        HideBag();
        bag = panel.bag;
        inventory = bound.Pack?.Inventory ?? PlayerBag.Instance.Inventory;
        if (hud && hud.itemCue) hud.itemCue.BattleInventory = inventory;
        actions = new InventoryActions(inventory, this);

        bag.grid.FitAllCells = true;
        bag.grid.CanDrag = false;
        // 12/21 전찬우 · 전투 마나 표시 · AI 검토 시 사용자에게 공유
        // bag.Configure(false, screen.bubble, "", EndTurnLabel, "Space", true);
        bag.Configure(false, screen.bubble, "", EndTurnLabel, "Space", true, showMana:true);
        bag.action.button.interactable = true;
        bag.action.Refresh();

        // 12/22 전찬우 · 공격 중 눌렀다가 복귀 후 뗀 입력도 무시 · AI 검토 시 사용자에게 공유
        bag.action.CanPress = bag.grid.CanPress = CanAct;
        bag.grid.WeaponDown = PressWeapon;
        bag.grid.WeaponUp = ReleaseWeapon;
        bag.Requested += OnBagRequested;
        bag.grid.Chosen += OnItemChosen;
        bag.grid.Inspected += OnItemInspected;
        inventory.Changed += RefreshBag;
        // 12/20 전찬우 · 가방 변경과 별도 분노 이벤트의 중복 갱신 방지 · AI 검토 시 사용자에게 공유
        // Rage.Changed += RefreshBag; // 분노가 바뀌면 무기 설명(분노 수치)을 다시 그린다

        RefreshBag();
        RefreshMana();
    }

    private void HideBag()
    {
        if (bag == null) return;
        ClearTarget();
        ClearPress();
        bag.grid.WeaponDown = null;
        bag.grid.WeaponUp = null;
        bag.action.CanPress = bag.grid.CanPress = null;
        bag.Requested -= OnBagRequested;
        bag.grid.Chosen -= OnItemChosen;
        bag.grid.Inspected -= OnItemInspected;
        if (inventory != null) inventory.Changed -= RefreshBag;
        // 12/20 전찬우 · 별도 분노 구독 중단에 맞춰 해제도 제외 · AI 검토 시 사용자에게 공유
        // if (rage != null) rage.Changed -= RefreshBag;
        bag = null;
        if (hud && hud.itemCue) hud.itemCue.BattleInventory = null;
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
    }

    // 마나 표시 (현재 / 최대)
    private void RefreshMana()
    {
        if (bag == null || playerStatus == null) return;
        if (bag.mana.PendingTurn) return;
        int visibleMana = hud != null && hud.BossEffects != null
            ? hud.BossEffects.ShownMana(playerStatus) : playerStatus.CurrentMp;
        bag.mana.Display(visibleMana, playerStatus.MaxMp, 0);
        // 마나가 바뀌면 통합 HUD 의 비용 표시도 갱신
        if (hud != null) hud.CostChanged?.Invoke();
    }

    // 가방 아래 버튼: 턴 종료. ("talk" 는 말 걸기 버튼)
    private void OnBagRequested(string command)
    {
        if (bag == null) return;
        if (command == "talk")
        {
            bag.AnswerInBattle();
            return;
        }
        if (command != "action") return;
        // 12/22 전찬우 · 공격 중 턴 종료 무시 · AI 검토 시 사용자에게 공유
        // 12/18 신영준 추가 · 내 공격 연출 중 턴 종료 방지 (이동 중에 몬스터가 때리러 오는 것 방지)
        // if (IsPlayerActing)
        // {
            // 12/18 신영준 수정 (대기열 테스트판) · 버리지 않고 대기열에 넣음
            // return;
        //     QueueInput(EndTurnInput);
        //     return;
        // }
        if (!CanAct()) return;
        if (playerPresenter) playerPresenter.FinishRecovery();
        // 12/19 전찬우 수정 · 턴 전환 전 남은 타격 마감
        if (hud && hud.itemCue) hud.itemCue.FinishSequence();
        if (uiRoot && uiRoot.Sounds && uiRoot.Sounds.enemyTurn) uiRoot.SuppressClick();
        battleDemo.EndTurn();
    }

    // 아이템을 누름: 공격 아이템은 선택된 대상에게, 나머지는 플레이어에게 바로 사용
    // 12/18 전찬우 수정 · 실전 아이템 판정과 가방 연출 연결 · AI 확인 시 사용자에게 변경 안내
    private void OnTriggered(BagItem item, IReadOnlyList<BagItem> links, ItemLinks.ProjectilePath path)
    {
        // 12/19 전찬우 · 연쇄 타격마다 실제 대상과 모션 연결 · AI 검토 시 사용자에게 공유
        // if (hud && hud.itemCue) hud.itemCue.PlayItem(item,links,path);
        if (hud && hud.itemCue) PlayStep(item,links,path);
    }

    private void OnItemChosen(string id)
    {
        // 12/22 전찬우 · 공격 중 아이템 사용 무시 · AI 검토 시 사용자에게 공유
        // 12/18 신영준 추가 · 내 공격 연출이 끝난 뒤에 다음 아이템 사용
        // if (IsPlayerActing)
        // {
            // 12/18 신영준 수정 (대기열 테스트판) · 버리지 않고 대기열에 넣음. 검사(MP 등)는 실행할 때 다시 함
            // return;
        //     QueueInput(id);
        //     return;
        // }
        if (!CanAct()) return;
        BagItem item = FindItem(id);
        if (item == null) return;
        if (playerPresenter) playerPresenter.FinishRecovery();
        ItemRecord data = item.Record;
        // 12/17 전찬우 · 전투 가방 거절 연출 연결
        var cue = hud ? hud.itemCue : null;

        // 12/18 전찬우 수정 · 실전 가방 조합 우선, 데모 경로 유지 · AI 확인 시 사용자에게 변경 안내
        if (bound.Pack != null)
        {
            // 밸브관을 누르면 열린 갈래를 바꾸고 바뀐 경로와 예상 피해를 다시 그린다.
            if (data.Effect == EffectKey.ValvePipe)
            {
                if (cue) cue.FinishSequence();
                if (!bound.Pack.TurnValve(item)) return;
                PlaySelectSound();
                RefreshBag();
                if (hud != null) hud.CostChanged?.Invoke();
                return;
            }
            RefreshTarget();
            var panelGuide = hud ? hud.Guide : null;
            int slot = targetSlot;
            // 12/20 전찬우 · 클릭한 적 고정, 마나와 피해는 타격 시 한 번만 반영 · AI 검토 시 사용자에게 공유
            var match = bound;
            int turn = match.Turn;
            // 12/21 전찬우 · 검격 중 표적이 사라지면 다른 적으로 타격 전이 방지 · AI 검토 시 사용자에게 공유
            // var committed = ItemLinks.Direct(item) ? match.GetEnemy(slot) : null;
            // if (playerPresenter && ItemLinks.Direct(item) && match.Pack.Preview(item,slot).Valid &&
            //     playerPresenter.TryPlayItemAttack(match,slot,UseNow))
            // 12/22 전찬우 · 원거리·마법도 타격 전까지 선택 대상 고정 · AI 검토 시 사용자에게 공유
            var committed = data.category == ItemCategory.Weapon ? match.GetEnemy(slot) : null;
            // 코어 전용 장비는 공격 모션 없이 거절 연출과 안내만 보여 준다.
            if (match.Pack.CoreOnly(item))
            {
                UseNow();
                return;
            }
            // 기계기사의 코어는 경로부터 보여 주고 첫 무기가 닿을 때 전체 사용을 한 번 확정한다.
            if (data.Effect == EffectKey.PulseCore && playerPresenter &&
                playerPresenter.TryGetComponent<PlayerAnimation>(out var pose) && pose.Clockwork)
            {
                var core = match.Pack.Preview(item, slot);
                if (core.Valid && core.steps.Count > 0 && ItemLinks.Direct(core.steps[0]))
                {
                    var first = core.steps[0];
                    if (playerPresenter.TryPlayItemAttack(match, slot, UseNow, first.Data.AttackStyle))
                    {
                        committed = match.GetEnemy(slot);
                        impacts?.PrepareAttack(first);
                        PrimeTreeGuard(match, item, slot);
                        PrimeInterception(match, first, slot);
                        // if (cue) cue.BeginPulse(item, core.pipes, first, playerPresenter);
                        if (cue) cue.BeginPulse(item, core, playerPresenter);
                        return;
                    }
                }
            }
            // 12/22 신영준 수정· 무기 공격방식 전달
            bool paid = false;
            if (playerPresenter && data.category == ItemCategory.Weapon && match.Pack.Preview(item, slot).Valid &&
                playerPresenter.TryPlayItemAttack(match, slot, UseNow, item.Data.AttackStyle,
                    follow: item == pressedWeapon ? new PlayerCombo.Input(Waiting, ContinueAttack, PrepareSwing) : null))
            {
                PrepareSwing();
                return;
            }
            UseNow();

            bool Waiting() => this && pressedWeapon == item && WantsNext();

            bool ContinueAttack()
            {
                if (!paid || !this || !playerPresenter || !playerPresenter.CanCombo ||
                    bound != match || turn != match.Turn || !TakeNext(item)) return false;
                paid = false;
                return true;
            }

            void PrepareSwing()
            {
                impacts?.PrepareAttack(item);
                PrimeInterception(match, item, slot);
                PrimeTreeGuard(match, item, slot);
                if (cue && ItemLinks.Direct(item))
                {
                    cue.BeginSwing(item, match.Pack.Predict(item, slot), playerPresenter, item.Awakened ? playerStatus.CurrentMp : 0);
                    if (data.id == 11034 && hud.ContactPoint(IndexOf(slot)) is Vector3 mark)
                    {
                        var field = (RectTransform)hud.transform;
                        var from = PlayerValueOrigin() - Vector2.up * 24;
                        var rig = playerPresenter.GetComponentInChildren<Animator>();
                        if (rig && rig.isHuman && rig.avatar && rig.avatar.isValid &&
                            rig.GetBoneTransform(HumanBodyBones.RightHand) is Transform hand &&
                            hud.Project(hand.position, out var palm))
                            from = palm;
                        var start = field.TransformPoint(from + new Vector2(field.rect.xMin, field.rect.yMax));
                        cue.AimDice(itemLibrary, mark, start);
                    }
                }
            }

            void UseNow()
            {
                if (!this || !isActiveAndEnabled || bound != match || match.Turn != turn ||
                    match.Phase != BattlePhase.PlayerTurn || match.Pack == null) return;
                if (committed != null && (!match.CanTarget(slot) || match.GetEnemy(slot) != committed))
                {
                    RefreshTarget();
                    return;
                }
                // 12/21 전찬우 · 하단 카드 대신 명패와 툴팁 갱신 · AI 검토 시 사용자에게 공유
                // int before = panelGuide?.Value(data.Effect,slot) ?? 0;

                // 12/19 전찬우 · 아이템 판정 중 받은 피격 신호를 해당 타격 모션에 맞춰 표시 · AI 검토 시 사용자에게 공유
                // if (!bound.Pack.TryUse(item,slot,out var feedback))
                // 12/21 전찬우 · 사용 판정의 마나 부족량 전달 · AI 검토 시 사용자에게 공유
                // if (!UseWithPresentation(item,slot,out var feedback))
                if (!UseWithPresentation(item,slot,out var feedback,out int missingMana))
                {
                    // 12/21 전찬우 · 문구 변경과 무관한 마나 판정 · AI 검토 시 사용자에게 공유
                    // if (cue && ItemLinks.CanUse(data)) cue.Deny(item,feedback?.StartsWith("마나")==true);
                    if (cue && ItemLinks.CanUse(data)) cue.Deny(item,missingMana>0);
                    if (bag && !string.IsNullOrEmpty(feedback)) bag.Say(feedback switch
                    {
                        "덩굴목을 직접 치면 아이템을 되찾습니다." => "덩굴목을 치면 돌려받을 수 있어.",
                        "가시 덩굴목을 직접 치면 아이템을 되찾습니다." => "가시 덩굴목을 치면 돌려받을 수 있어.",
                        BattlePack.VineHint => "가시묘목을 쓰러뜨리면 덩굴이 풀려.",
                        _ => feedback
                    });
                    return;
                }
                paid = !match.Pack.BrokeMelee;
                if (!paid && pressedWeapon == item) ClearPress();
                if (bag && !string.IsNullOrEmpty(feedback)) bag.Say(feedback);
                // 12/21 전찬우 · 하단 카드 대신 명패와 툴팁 갱신 · AI 검토 시 사용자에게 공유
                // if (hud && hud.Guide==panelGuide) panelGuide?.Used(item,slot,before);
                if (hud && hud.Guide==panelGuide) panelGuide?.Used(item);
            }
            return;
        }

        if (data.category == ItemCategory.Gem)
        {
            bag.Say("보석은 놓아 두기만 하면 효과가 나.");
            return;
        }
        if (!IsSupported(data.Effect))
        {
            if (cue) cue.Deny(item);
            bag.Say("이건 아직 전투에서 못 써.");
            return;
        }
        if (playerStatus != null && !playerStatus.CanUseMp(data.manaCost))
        {
            if (cue) cue.Deny(item, true);
            bag.Say("마나가 부족해.");
            return;
        }

        if (IsAttack(data.Effect))
        {
            // 선택된 대상이 없거나 쓰러졌으면 기본 대상으로 맞춘 뒤 공격
            RefreshTarget();
            if (targetSlot < 0)
            {
                if (cue) cue.Deny(item);
                bag.Say("공격할 대상이 없어.");
                return;
            }
            Use(item, targetSlot);
            return;
        }

        Use(item, -1);
    }

    // 아이템 위에 마우스: 피격 후 체력 칸에 아이템 설명을 보여 준다 (벗어나면 원래 예고로)
    private void OnItemInspected(BagItemView view)
    {
        // 통합 HUD 가 있으면 피해 예고와 마나 비용 표시를 HUD 에 맡긴다
        if (hud != null && hud.InspectCost != null)
        {
            hud.InspectCost(view != null ? view.entry : null);
            return;
        }
        // 12/21 전찬우 · 말풍선과 포인터 툴팁으로 통일 · AI 검토 시 사용자에게 공유
        // UiWidget readout = panel != null ? panel.Find("hud_readout_0") : null;
        // if (readout == null) return;
        // if (view == null || view.entry == null)
        // {
        //     RefreshPlayer();
        //     return;
        // }
        // BagEntry entry = view.entry;
        // string cost = entry.cost >= 0 ? $" · 마나 {entry.cost}" : "";
        // SetText(readout, 4, $"{entry.title}{cost} · {entry.detail}");

    }

    // 아이템 사용: InventoryActions 가 보석 보너스를 더한 수치로 TryApply 를 부르고, 소모품이면 가방에서 뺀다
    private void Use(BagItem item, int slot)
    {
        if (actions == null || item == null) return;
        pendingSlot = slot;
        // 12/20 전찬우 · 분노 판정을 가방에 맡겨 HUD의 임시 무기 저장과 해제 생략 · AI 검토 시 사용자에게 공유
        // pendingItem = item;
        // 12/17 전찬우 · 소모 전 아이콘 위치 보관
        var cue = hud ? hud.itemCue : null;
        if (cue) cue.Prepare(item);
        // 12/18 전찬우 수정 · 아이템 사용 전후 실제 수치
        var guide = hud ? hud.Guide : null;
        // 12/21 전찬우 · 하단 카드 대신 명패와 툴팁 갱신 · AI 검토 시 사용자에게 공유
        // int before = guide?.Value(item.Record.Effect, slot) ?? 0;

        bool used = actions.TryUse(item, out string message);
        // 12/21 전찬우 · 하단 카드 대신 명패와 툴팁 갱신 · AI 검토 시 사용자에게 공유
        // if (used && hud && hud.Guide == guide) guide?.Used(item, slot, before);
        if (used && hud && hud.Guide == guide) guide?.Used(item);
        pendingSlot = -1;
        // pendingItem = null;
        if (bag == null) return;
        // 12/17 전찬우 · 사용 결과와 장비별 연출 동기화
        // if (used) bag.React(item.Record.Effect == EffectKey.Block ? BagReaction.Guard : BagReaction.Attack);
        // else if (!string.IsNullOrEmpty(message)) bag.Say(message);
        if (cue) cue.Resolve(used);
        else if (used) bag.React(item.Record.Effect == EffectKey.Block ? BagReaction.Guard : BagReaction.Attack);
        if (!used && !string.IsNullOrEmpty(message))
        {
            // 12/17 전찬우 · 미연결 상태 키 대신 전투용 안내
            bool pending = BattleStatus.TryCreate(item.Record.Effect, item.Record.value, item.Record.duration, out var status)
                && bound != null && !bound.Statuses.CanApply(status, out _);
            bag.Say(pending ? "이 효과는 아직 쓸 수 없어." : message);
        }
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
        EffectKey key = data.Effect;
        switch (key)
        {
            case EffectKey.PhysicalDamage:
            case EffectKey.Pierce:
                // 12/20 전찬우 · 분노 피해 중복 적용과 이중 소모 방지 · AI 검토 시 사용자에게 공유
                // // 무기 분노: 이 무기에 쌓인 분노만큼 피해를 더하고, 공격이 들어가면 분노를 비운다
                // int rageBonus = Rage.BonusOf(pendingItem);
                // effect = new BattleItemEffect(cost, damage: amount + rageBonus);
                // if (!bound.UseItem(effect, pendingSlot, out result)) return false;
                // if (rageBonus > 0) result = $"{result} (분노 +{rageBonus})";
                // Rage.Consume(pendingItem);
                // return true;
                effect = new BattleItemEffect(cost, damage: amount);
                break;
            case EffectKey.Block:
                effect = new BattleItemEffect(cost, block: amount);
                break;
            case EffectKey.Heal:
                effect = new BattleItemEffect(cost, heal: amount);
                break;
            case EffectKey.Mana:
                effect = new BattleItemEffect(cost, mana: amount);
                break;
            default:
                // 상태 효과 아이템: EffectKey 에 [Status] 가 붙어 있으면 그 받는 쪽에 상태를 건다
                // (수치 = value, 지속 턴 = duration). 새 상태는 enum 한 줄 + 받는 쪽 구현만 있으면 된다
                if (BattleStatus.TryCreate(key, amount, data.duration, out BattleStatus status))
                {
                    effect = new BattleItemEffect(cost, statuses: new[] { status });
                    break;
                }
                result = "아직 전투에서 쓸 수 없는 효과입니다.";
                return false;
        }
        return bound.UseItem(effect, pendingSlot, out result);
    }

    // 전투에서 처리하는 아이템 효과 (즉시 효과 + [Status] 가 붙은 상태 효과)
    private static bool IsSupported(EffectKey key) =>
        key is EffectKey.PhysicalDamage or EffectKey.Pierce or EffectKey.Block or EffectKey.Heal or EffectKey.Mana
        || key.IsStatus(out _);

    // 대상을 골라야 하는 효과 (피해, 몬스터에게 거는 상태)
    private static bool IsAttack(EffectKey key) =>
        key is EffectKey.PhysicalDamage or EffectKey.Pierce
        || key.IsStatus(out StatusTarget target) && target == StatusTarget.Enemy;

    // 가방 아이템 → 가방 화면에 그릴 정보 (그림, 마나, 수치, 설명)
    private BagEntry MakeEntry(BagItem item)
    {
        ItemRecord data = item.Record;
        BagEntry entry = itemLibrary != null ? itemLibrary.Present(item, Minimal) : BasicEntry(item);
        entry.definition = item.Data;
        entry.kind = KindOf(data);
        entry.cost = data.category == ItemCategory.Gem ? -1 : data.manaCost;
        // 12/21 전찬우 · 마력 부여 기본값과 실제 마나 기준 통일 · AI 검토 시 사용자에게 공유
        // entry.magnitude = data.value + item.Enhancement + (actions != null ? actions.Bonus(item) : 0);
        entry.magnitude = InventoryActions.AttackPower(item, playerStatus ? playerStatus.CurrentMp : 0);
        if (bound?.Pack == null && actions != null) entry.magnitude += actions.Bonus(item);
        entry.detail = Describe(data, entry.magnitude);
        // 12/18 전찬우 수정 · 보조 장비 가변 비용과 주머니 안내 · AI 확인 시 사용자에게 변경 안내
        if (bound?.Pack!=null)
        {
            entry.cost=ItemLinks.CanUse(data) ? bound.Pack.ManaCost(item) : -1;
            if (data.Effect is EffectKey.BladeWheel or EffectKey.PulseCore)
                entry.cost=bound.Pack.Preview(item,targetSlot).cost;
            entry.detail=data.description;
        }
        // 12/20 전찬우 · 전투 미리보기에 반영한 분노 피해의 중복 표기 방지 · AI 검토 시 사용자에게 공유
        // // 무기 분노: 쌓인 분노와 다음 공격에 더해질 피해를 설명 뒤에 붙인다
        // if (Rage.Uses(item) && Rage.Get(item) > 0)
        // {
            // int bonus = Rage.BonusOf(item);
            // entry.magnitude += bonus;
            // entry.detail = $"{entry.detail} · 분노 {Rage.Get(item)} (피해 +{bonus})";
        // }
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
        ItemCategory.Armor when data.Effect == EffectKey.Block => "shield",
        // 12/20 전찬우 · 마나 충전 물약도 즉시 회복 물약과 같은 아이콘 사용 · AI 검토 시 사용자에게 공유
        // ItemCategory.Consumable when data.Effect == EffectKey.Mana => "tonic",
        ItemCategory.Consumable when data.Effect is EffectKey.Mana or EffectKey.ManaCharge => "tonic",
        ItemCategory.Consumable when data.Effect != EffectKey.Pierce && data.Effect != EffectKey.Weaken => "potion",
        ItemCategory.Weapon => "blade",
        _ => "focus",
    };

    // 아이템 효과 한 줄 설명
    private static string Describe(ItemRecord data, int amount) => data.Effect switch
    {
        EffectKey.PhysicalDamage => $"피해 {amount}",
        EffectKey.Pierce => $"관통 피해 {amount}",
        EffectKey.Block => $"보호막 {amount}",
        EffectKey.Heal => $"체력 {amount} 회복",
        EffectKey.Mana => $"마나 {amount} 회복",
        EffectKey.Burn => $"화상 {amount}{TurnsText(data.duration)}",
        EffectKey.Weaken => $"적 공격력 -{amount}{TurnsText(data.duration)}",
        EffectKey.Boost => $"공격 피해 +{amount}{TurnsText(data.duration)}",
        EffectKey.ManaCharge => data.duration > 1
            ? $"마나 {amount} 회복 (이후 {data.duration - 1}턴 동안 턴마다 +{amount})"
            : $"마나 {amount} 회복",
        _ => data.description,
    };

    // 지속 턴 설명 (0 이하면 전투 끝까지)
    private static string TurnsText(int turns) => turns > 0 ? $" ({turns}턴)" : " (전투 끝까지)";
    // 12/20 전찬우 · HUD에서 두 번째 분노 저장소를 만드는 경로 차단 · AI 검토 시 사용자에게 공유
    // // 무기 분노 보관을 만든다 (처음 쓸 때 한 번)
    // private WeaponRage CreateRage() => new WeaponRage(rageSettings);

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
