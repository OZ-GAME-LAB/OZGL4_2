using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 플레이어의 가방. 씬에 하나 두고 어디서든 PlayerBag.Instance 로 접근한다.
///
/// 하는 일
/// - 가방 데이터 모델(BagInventory)을 만들고 시작 크기·시작 아이템을 채운다.
/// - PlayerLevel 의 레벨업을 받아 확장 칸(레벨당 3칸)을 지급한다.
/// - 가방 화면 열기/닫기 상태를 관리한다. 실제 화면은 이벤트(Opened/Closed)를 듣는 UI 가 그린다.
///
/// 팀원용 사용 예
///   PlayerBag.Instance.Open();                         // 가방 화면 열기
///   PlayerBag.Instance.TryAddItem(11001);               // 아이템 ID 로 빈자리에 넣기
///   PlayerBag.Instance.Inventory.ItemAdded += ...;      // 세부 변화 구독
///   PlayerBag.Instance.Inventory.PlacementRules.Add(..) // 배치 규칙 추가
/// </summary>
[DisallowMultipleComponent]
public class PlayerBag : MonoBehaviour
{
    public static PlayerBag Instance { get; private set; }

    [Header("시작 가방 (기획 초안: 1레벨 12칸)")]
    [SerializeField, Min(1)] private int startWidth = 4;
    [SerializeField, Min(1)] private int startHeight = 3;

    [Header("확장")]
    [Tooltip("레벨이 1 오를 때 늘어나는 칸 수")]
    [SerializeField, Min(1)] private int cellsPerLevel = 3;
    [Tooltip("가방 최대 폭/높이 (0 이면 제한 없음). 화면을 넘지 않게 막는 용도")]
    [SerializeField] private int maxWidth = 8;
    [SerializeField] private int maxHeight = 6;
    [Tooltip("레벨업 이벤트를 받을 플레이어 레벨 (비워 두면 같은 오브젝트에서 찾음)")]
    [SerializeField] private PlayerLevel playerLevel;

    [Header("시작 아이템 (ItemDatabase 의 아이템 ID)")]
    [SerializeField] private List<int> startingItemIds = new List<int>();

    [Header("기타")]
    [Tooltip("씬이 바뀌어도 가방을 유지할지")]
    [SerializeField] private bool keepBetweenScenes;

    /// <summary>가방 데이터. 칸·아이템·확장에 관한 모든 기능은 여기서 부른다.</summary>
    public BagInventory Inventory { get; } = new BagInventory();

    /// <summary>가방 화면이 열려 있는지</summary>
    public bool IsOpen { get; private set; }

    public event Action Opened;
    public event Action Closed;

    private void Awake()
    {
        if (Instance && Instance != this)
        {
            Debug.LogWarning("[PlayerBag] 씬에 PlayerBag 이 두 개 있습니다. 나중 것은 제거합니다.", this);
            Destroy(gameObject);
            return;
        }
        Instance = this;
        if (keepBetweenScenes) DontDestroyOnLoad(gameObject);

        Inventory.ExpansionBatch = cellsPerLevel;
        Inventory.MaxWidth = maxWidth;
        Inventory.MaxHeight = maxHeight;
        Inventory.ResetGrid(startWidth, startHeight);

        if (!playerLevel) playerLevel = GetComponent<PlayerLevel>();
    }

    private void OnEnable()
    {
        if (playerLevel) playerLevel.LeveledUp += OnLeveledUp;
    }

    private void OnDisable()
    {
        if (playerLevel) playerLevel.LeveledUp -= OnLeveledUp;
    }

    private void Start()
    {
        // DataManager 가 Awake 에서 아이템 사전을 만든 뒤에 시작 아이템을 넣는다.
        foreach (var id in startingItemIds) TryAddItem(id);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    // 레벨이 오른 만큼 확장 칸을 지급하고, 고를 수 있도록 가방을 연다.
    private void OnLeveledUp(int newLevel, int gained)
    {
        Inventory.GrantExpansion(cellsPerLevel * gained);
        Open();
    }

    // ─────────────────────────────── 열기 / 닫기 ───────────────────────────────

    public void Open()
    {
        if (IsOpen) return;
        IsOpen = true;
        Opened?.Invoke();
    }

    /// <summary>가방을 닫는다. 확장 칸을 고르는 중이면 선택만 취소되고 확장 권리는 남는다.</summary>
    public void Close()
    {
        if (!IsOpen) return;
        Inventory.ClearExpansionSelection();
        IsOpen = false;
        Closed?.Invoke();
    }

    public void Toggle()
    {
        if (IsOpen) Close();
        else Open();
    }

    // ─────────────────────────────── 아이템 편의 함수 ───────────────────────────────

    /// <summary>아이템 ID 로 DataManager 에서 찾아 빈자리에 넣는다. 자리가 없거나 ID 가 없으면 false.</summary>
    public bool TryAddItem(int itemId)
    {
        var dm = DataManager.Instance;
        if (!dm)
        {
            Debug.LogWarning("[PlayerBag] DataManager 가 씬에 없어 아이템을 넣을 수 없습니다.", this);
            return false;
        }
        var data = dm.GetItem(itemId);
        if (!data)
        {
            Debug.LogWarning($"[PlayerBag] 아이템 ID {itemId} 를 찾지 못했습니다.", this);
            return false;
        }
        if (!Inventory.TryAdd(data, out _))
        {
            Debug.Log($"[PlayerBag] 가방에 '{data.Data.displayName}' 을(를) 놓을 자리가 없습니다.", this);
            return false;
        }
        return true;
    }

    /// <summary>ItemData 를 바로 넣는다 (상점·보상 화면에서 에셋을 이미 들고 있을 때).</summary>
    public bool TryAddItem(ItemData data) => Inventory.TryAdd(data, out _);

    // ─────────────────────────────── 테스트 메뉴 ───────────────────────────────

    // 인스펙터 우클릭 메뉴: PlayerLevel 없이 확장만 시험
    [ContextMenu("테스트/확장 3칸 지급")]
    private void DebugGrantExpansion()
    {
        Inventory.GrantExpansion(cellsPerLevel);
        Open();
    }

    // 인스펙터 우클릭 메뉴: DB 의 모든 아이템을 하나씩 넣어 보기
    [ContextMenu("테스트/DB 아이템 전부 넣기")]
    private void DebugAddAllItems()
    {
        if (!DataManager.Instance) return;
        foreach (var item in DataManager.Instance.AllItems) Inventory.TryAdd(item, out _);
    }
}
