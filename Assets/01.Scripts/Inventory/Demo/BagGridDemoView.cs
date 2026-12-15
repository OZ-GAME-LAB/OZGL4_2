using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// 가방 그리드 데모 화면. 프리팹 없이 코드로 UI 를 만들어 PlayerBag 을 바로 시험할 수 있게 한다.
///
/// - Canvas 아래 아무 오브젝트에 붙이면 실행 시 창·칸·아이템·버튼을 스스로 만든다.
/// - PlayerBag / BagInventory 의 공개 함수와 이벤트만 사용한다.
///   그래서 나중에 정식 UI 로 바꿀 때는 이 컴포넌트를 빼고, 정식 UI 가 같은 API 를 부르면 된다.
///
/// 조작
/// - I 키(또는 PlayerBag.Open)로 열기/닫기
/// - 아이템 드래그: 원하는 칸으로 옮기기 (놓을 수 없으면 제자리)
/// - 아이템 클릭 → 빈칸 클릭: 클릭으로 옮기기
/// - 레벨업 후: 주황 칸을 눌러 고르고(초록) 확인 버튼으로 확장
/// </summary>
public sealed class BagGridDemoView : MonoBehaviour
{
    [Header("연결")]
    [Tooltip("비워 두면 PlayerBag.Instance 를 사용")]
    [SerializeField] private PlayerBag bag;
    [Tooltip("한글이 나오는 TMP 폰트. 비워 두면 TMP 기본 폰트 (한글이 네모로 보일 수 있음)")]
    [SerializeField] private TMP_FontAsset font;

    [Header("모양")]
    [SerializeField, Min(16)] private float cellSize = 64;
    [SerializeField, Min(0)] private float cellGap = 4;
    [Tooltip("가방 열기/닫기 키 (None 이면 사용 안 함)")]
    [SerializeField] private Key toggleKey = Key.I;

    [Header("색")]
    [SerializeField] private Color windowColor = new Color(.10f, .09f, .08f, .94f);
    [SerializeField] private Color openCellColor = new Color(.28f, .25f, .22f, 1);
    [SerializeField] private Color candidateColor = new Color(.95f, .62f, .2f, .45f);
    [SerializeField] private Color pickedColor = new Color(.35f, .85f, .45f, .85f);
    [Tooltip("ItemCategory 순서(무기, 방어, 보석, 소모품)대로 아이템 칸 색")]
    [SerializeField] private Color[] categoryColors =
    {
        new Color(.80f, .32f, .28f), new Color(.30f, .52f, .85f),
        new Color(.62f, .38f, .85f), new Color(.35f, .72f, .40f),
    };

    /// <summary>가방 안 아이템을 클릭했을 때 (전투에서 아이템 사용 등에 연결)</summary>
    public event Action<BagItem> ItemClicked;

    /// <summary>false 이면 아이템을 옮길 수 없다. 전투 중에는 false 로 두면 된다.</summary>
    public bool AllowRearrange { get; set; } = true;

    /// <summary>클릭 이동용으로 골라 둔 아이템</summary>
    public BagItem SelectedItem { get; private set; }

    public float Pitch => cellSize + cellGap;
    public BagInventory Inventory => bag ? bag.Inventory : null;

    // 실행 중에 만드는 UI 조각들
    RectTransform window, gridArea, cellLayer, itemLayer;
    TMP_Text title, info;
    Button confirmButton, clearButton, closeButton;
    Vector2Int gridOrigin;   // 화면 왼쪽 위 칸이 가리키는 가방 좌표
    Vector2Int gridSpan;     // 화면에 그리는 칸 범위
    readonly List<GameObject> spawned = new List<GameObject>();
    readonly List<Vector2Int> choices = new List<Vector2Int>();

    private void Start()
    {
        if (!bag) bag = PlayerBag.Instance;
        if (!bag)
        {
            Debug.LogError("[BagGridDemoView] PlayerBag 을 찾지 못했습니다. 씬에 PlayerBag 을 두세요.", this);
            enabled = false;
            return;
        }
        if (!font) font = TMP_Settings.defaultFontAsset;
        if (!GetComponentInParent<Canvas>())
            Debug.LogError("[BagGridDemoView] Canvas 아래에 있어야 화면에 보입니다.", this);

        BuildWindow();
        Inventory.Changed += Redraw;
        bag.Opened += Show;
        bag.Closed += Hide;
        if (bag.IsOpen) Show(); else Hide();
    }

    private void OnDestroy()
    {
        if (!bag) return;
        bag.Inventory.Changed -= Redraw;
        bag.Opened -= Show;
        bag.Closed -= Hide;
    }

    private void Update()
    {
        var keyboard = Keyboard.current;
        if (keyboard == null || toggleKey == Key.None || !bag) return;
        if (keyboard[toggleKey].wasPressedThisFrame) bag.Toggle();
    }

    // ─────────────────────────────── 열기 / 닫기 ───────────────────────────────

    void Show()
    {
        window.gameObject.SetActive(true);
        Redraw();
    }

    void Hide()
    {
        SelectedItem = null;
        window.gameObject.SetActive(false);
    }

    // ─────────────────────────────── 창 만들기 (한 번) ───────────────────────────────

    // 창 배경, 제목, 그리드 영역, 하단 안내 문구와 버튼을 만든다.
    void BuildWindow()
    {
        window = NewRect("BagWindow", (RectTransform)transform);
        window.anchorMin = window.anchorMax = window.pivot = new Vector2(.5f, .5f);
        window.gameObject.AddComponent<Image>().color = windowColor;

        title = NewText("Title", window, 24, TextAlignmentOptions.Left);
        Anchor(title.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(.5f, 1));
        title.rectTransform.sizeDelta = new Vector2(-40, 36);
        title.rectTransform.anchoredPosition = new Vector2(0, -12);

        closeButton = NewButton("CloseButton", window, "닫기", new Color(.35f, .3f, .27f));
        Anchor((RectTransform)closeButton.transform, Vector2.one, Vector2.one, Vector2.one);
        ((RectTransform)closeButton.transform).sizeDelta = new Vector2(72, 32);
        ((RectTransform)closeButton.transform).anchoredPosition = new Vector2(-12, -12);
        closeButton.onClick.AddListener(() => bag.Close());

        // 그리드 영역: 왼쪽 위 기준으로 칸을 배치한다.
        gridArea = NewRect("Grid", window);
        Anchor(gridArea, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(.5f, 1));
        gridArea.anchoredPosition = new Vector2(0, -60);
        cellLayer = NewRect("Cells", gridArea);
        itemLayer = NewRect("Items", gridArea);
        foreach (var layer in new[] { cellLayer, itemLayer })
        {
            Anchor(layer, Vector2.zero, Vector2.one, new Vector2(0, 1));
            layer.sizeDelta = Vector2.zero;
        }

        info = NewText("Info", window, 18, TextAlignmentOptions.Left);
        Anchor(info.rectTransform, Vector2.zero, new Vector2(1, 0), new Vector2(.5f, 0));
        info.rectTransform.sizeDelta = new Vector2(-300, 70);
        info.rectTransform.anchoredPosition = new Vector2(-130, 12);
        info.textWrappingMode = TextWrappingModes.Normal;

        clearButton = NewButton("ClearButton", window, "선택 취소", new Color(.35f, .3f, .27f));
        confirmButton = NewButton("ConfirmButton", window, "확인", new Color(.85f, .6f, .25f));
        PlaceFooterButton(clearButton, -150);
        PlaceFooterButton(confirmButton, -16);
        clearButton.onClick.AddListener(() => Inventory.ClearExpansionSelection());
        confirmButton.onClick.AddListener(() => Inventory.ConfirmExpansion());
    }

    void PlaceFooterButton(Button button, float x)
    {
        var r = (RectTransform)button.transform;
        Anchor(r, new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0));
        r.sizeDelta = new Vector2(124, 40);
        r.anchoredPosition = new Vector2(x, 20);
    }

    // ─────────────────────────────── 다시 그리기 ───────────────────────────────

    /// <summary>가방 데이터를 보고 칸과 아이템을 전부 다시 만든다. (데모라 단순하게 매번 새로 만든다)</summary>
    public void Redraw()
    {
        if (!window || !window.gameObject.activeSelf) return;
        var inv = Inventory;
        if (SelectedItem != null && inv.Find(SelectedItem.Uid) == null) SelectedItem = null;

        foreach (var go in spawned) Destroy(go);
        spawned.Clear();

        // 확장 중이면 고른 칸 + 후보 칸도 함께 보여 준다.
        choices.Clear();
        if (inv.IsExpanding)
        {
            choices.AddRange(inv.ExpansionSelection);
            choices.AddRange(inv.ExpansionCandidates());
        }

        // 화면에 그릴 범위 계산 (열린 칸 + 확장 표시 칸)
        var all = new List<Vector2Int>(inv.OpenCells);
        all.AddRange(choices);
        BagInventory.GetBounds(all, out var lo, out var hi);
        gridOrigin = lo;
        gridSpan = hi - lo + Vector2Int.one;

        var gridSize = new Vector2(gridSpan.x * Pitch - cellGap, gridSpan.y * Pitch - cellGap);
        gridArea.sizeDelta = gridSize;
        window.sizeDelta = new Vector2(Mathf.Max(gridSize.x + 60, 560), gridSize.y + 60 + 110);

        foreach (var c in inv.OpenCells) SpawnCell(c, openCellColor, false);
        foreach (var c in inv.ExpansionSelection) SpawnCell(c, pickedColor, true);
        foreach (var c in inv.ExpansionCandidates()) SpawnCell(c, candidateColor, true);
        foreach (var item in inv.Items) SpawnItem(item);

        title.text = $"가방   {inv.UsedCount} / {inv.OpenCount}칸";
        RefreshFooter();
    }

    // 하단 안내 문구와 확장 버튼 상태
    void RefreshFooter()
    {
        var inv = Inventory;
        confirmButton.gameObject.SetActive(inv.IsExpanding);
        clearButton.gameObject.SetActive(inv.IsExpanding);
        if (inv.IsExpanding)
        {
            confirmButton.interactable = inv.CanConfirmExpansion;
            clearButton.interactable = inv.ExpansionSelection.Count > 0;
            info.text = $"레벨업! 넓힐 칸을 고르세요  {inv.ExpansionSelection.Count} / {inv.SelectionTarget}" +
                        (inv.PendingCells > inv.SelectionTarget ? $"   (남은 확장 {inv.PendingCells}칸)" : "");
        }
        else
        {
            info.text = SelectedItem != null
                ? $"'{SelectedItem.Record.displayName}' 을(를) 옮길 칸을 누르세요."
                : "아이템을 끌어서 옮기거나, 누른 뒤 빈칸을 누르세요.";
        }
    }

    /// <summary>아이템에 마우스를 올렸을 때 하단에 설명을 보여 준다. null 이면 원래 안내로 돌아간다.</summary>
    public void ShowDetail(BagItem item)
    {
        if (item == null || Inventory.IsExpanding) { RefreshFooter(); return; }
        var r = item.Record;
        string cost = r.manaCost > 0 ? $"   마나 {r.manaCost}" : "";
        info.text = $"<b>{r.displayName}</b>{cost}\n{r.description}";
    }

    // 칸 하나 만들기. expansion 이면 확장 칸이라 "+" 표시를 붙인다. 누르면 OnCellClicked 로 간다.
    void SpawnCell(Vector2Int cell, Color color, bool expansion)
    {
        var rect = NewRect($"Cell {cell.x},{cell.y}", cellLayer);
        PlaceCell(rect, cell);
        var image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        var button = rect.gameObject.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
        if (expansion)
        {
            var plus = NewText("+", rect, 28, TextAlignmentOptions.Center);
            plus.text = Inventory.IsSelectedForExpansion(cell) ? "" : "+"; // 고른 칸은 색으로만 표시
            Anchor(plus.rectTransform, Vector2.zero, Vector2.one, new Vector2(.5f, .5f));
            plus.rectTransform.sizeDelta = Vector2.zero;
        }
        button.onClick.AddListener(() => OnCellClicked(cell));
        spawned.Add(rect.gameObject);
    }

    // 아이템 하나 만들기: 모양의 칸마다 색 사각형 + 이름 글자
    void SpawnItem(BagItem item)
    {
        var r = item.Record;
        var root = NewRect($"Item {r.displayName}", itemLayer);
        root.anchorMin = root.anchorMax = root.pivot = new Vector2(0, 1);
        root.sizeDelta = new Vector2(r.width * Pitch - cellGap, r.height * Pitch - cellGap);
        root.anchoredPosition = CellToLocal(item.Position);
        root.gameObject.AddComponent<CanvasGroup>();

        var color = ColorOf(r.category);
        bool selected = SelectedItem == item;
        Vector2Int first = new Vector2Int(-1, -1);
        foreach (var local in LocalCells(item))
        {
            if (first.x < 0) first = local;
            var piece = NewRect("Piece", root);
            piece.anchorMin = piece.anchorMax = piece.pivot = new Vector2(0, 1);
            piece.sizeDelta = new Vector2(cellSize, cellSize);
            piece.anchoredPosition = new Vector2(local.x * Pitch, -local.y * Pitch);
            var img = piece.gameObject.AddComponent<Image>();
            img.color = selected ? Color.Lerp(color, Color.white, .45f) : color;
        }

        // 이름은 첫 칸 위에 작게 표시
        var label = NewText("Label", root, 13, TextAlignmentOptions.Center);
        label.rectTransform.anchorMin = label.rectTransform.anchorMax = label.rectTransform.pivot = new Vector2(0, 1);
        label.rectTransform.sizeDelta = new Vector2(cellSize, cellSize);
        label.rectTransform.anchoredPosition = new Vector2(first.x * Pitch, -first.y * Pitch);
        label.text = r.manaCost > 0 && r.category != ItemCategory.Gem ? $"{r.displayName}\n<size=11>마나 {r.manaCost}</size>" : r.displayName;
        label.textWrappingMode = TextWrappingModes.Normal;

        var handle = root.gameObject.AddComponent<BagGridDemoItem>();
        handle.Init(this, item);
        spawned.Add(root.gameObject);
    }

    // ─────────────────────────────── 입력 처리 ───────────────────────────────

    // 칸 클릭: 확장 칸이면 선택/해제, 열린 칸이면 골라 둔 아이템을 옮긴다.
    void OnCellClicked(Vector2Int cell)
    {
        var inv = Inventory;
        if (inv.IsExpanding && !inv.IsOpen(cell))
        {
            inv.ToggleExpansionCell(cell);
            return;
        }
        if (SelectedItem != null && AllowRearrange)
        {
            var item = SelectedItem;
            SelectedItem = null;
            if (!inv.TryMove(item, cell - selectedGrab)) Redraw();
        }
    }

    Vector2Int selectedGrab; // 클릭 이동 때 아이템의 어느 칸을 잡았는지

    /// <summary>아이템 클릭 (BagGridDemoItem 이 부름). 같은 아이템을 다시 누르면 선택 해제.</summary>
    internal void OnItemClicked(BagItem item, Vector2Int grabbedLocal)
    {
        ItemClicked?.Invoke(item);
        if (!AllowRearrange) return;
        SelectedItem = SelectedItem == item ? null : item;
        selectedGrab = grabbedLocal;
        Redraw();
    }

    /// <summary>드래그를 놓았을 때 (BagGridDemoItem 이 부름). 잡은 칸이 포인터 칸에 오도록 옮긴다.</summary>
    internal void OnItemDropped(BagItem item, Vector2Int grabbedLocal, Vector2 screenPoint, Camera cam)
    {
        SelectedItem = null;
        if (AllowRearrange && ScreenToCell(screenPoint, cam, out var cell) && Inventory.TryMove(item, cell - grabbedLocal))
            return;
        Redraw(); // 놓을 수 없으면 제자리로 돌려 그린다
    }

    // ─────────────────────────────── 좌표 변환 ───────────────────────────────

    /// <summary>가방 좌표 → 그리드 영역 안 위치(왼쪽 위 기준)</summary>
    Vector2 CellToLocal(Vector2Int cell)
    {
        var d = cell - gridOrigin;
        return new Vector2(d.x * Pitch, -d.y * Pitch);
    }

    void PlaceCell(RectTransform rect, Vector2Int cell)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
        rect.sizeDelta = new Vector2(cellSize, cellSize);
        rect.anchoredPosition = CellToLocal(cell);
    }

    /// <summary>화면 좌표 → 가방 좌표. 그리드 영역 밖이면 false.</summary>
    public bool ScreenToCell(Vector2 screenPoint, Camera cam, out Vector2Int cell)
    {
        cell = default;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(gridArea, screenPoint, cam, out var p)) return false;
        // gridArea 의 pivot 이 위쪽 가운데라 왼쪽 위 기준으로 옮긴다.
        p.x += gridArea.rect.width * gridArea.pivot.x;
        p.y -= gridArea.rect.height * (1 - gridArea.pivot.y);
        int x = Mathf.FloorToInt(p.x / Pitch), y = Mathf.FloorToInt(-p.y / Pitch);
        if (x < 0 || y < 0 || x >= gridSpan.x || y >= gridSpan.y) return false;
        cell = gridOrigin + new Vector2Int(x, y);
        return true;
    }

    /// <summary>아이템 위 화면 좌표 → 아이템 모양 기준 칸 (드래그 시작 때 어느 칸을 잡았는지)</summary>
    internal Vector2Int GrabbedLocal(RectTransform itemRoot, Vector2 screenPoint, Camera cam)
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(itemRoot, screenPoint, cam, out var p);
        return new Vector2Int(Mathf.FloorToInt(p.x / Pitch), Mathf.FloorToInt(-p.y / Pitch));
    }

    static IEnumerable<Vector2Int> LocalCells(BagItem item)
    {
        for (int y = 0; y < item.Size.y; y++)
            for (int x = 0; x < item.Size.x; x++)
                if (item.OccupiesLocal(new Vector2Int(x, y))) yield return new Vector2Int(x, y);
    }

    Color ColorOf(ItemCategory c)
    {
        int i = (int)c;
        return categoryColors != null && i < categoryColors.Length ? categoryColors[i] : Color.gray;
    }

    // ─────────────────────────────── UI 생성 도우미 ───────────────────────────────

    static RectTransform NewRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = parent.gameObject.layer;
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    static void Anchor(RectTransform r, Vector2 min, Vector2 max, Vector2 pivot)
    {
        r.anchorMin = min;
        r.anchorMax = max;
        r.pivot = pivot;
    }

    TMP_Text NewText(string name, Transform parent, float size, TextAlignmentOptions align)
    {
        var t = NewRect(name, parent).gameObject.AddComponent<TextMeshProUGUI>();
        if (font) t.font = font;
        t.fontSize = size;
        t.alignment = align;
        t.color = Color.white;
        t.raycastTarget = false;
        t.richText = true;
        return t;
    }

    Button NewButton(string name, Transform parent, string label, Color color)
    {
        var rect = NewRect(name, parent);
        var image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        var text = NewText("Label", rect, 18, TextAlignmentOptions.Center);
        text.text = label;
        Anchor(text.rectTransform, Vector2.zero, Vector2.one, new Vector2(.5f, .5f));
        text.rectTransform.sizeDelta = Vector2.zero;
        return button;
    }
}
