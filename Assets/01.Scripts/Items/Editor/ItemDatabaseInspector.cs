using System;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

[CustomEditor(typeof(ItemDatabase))]
internal sealed class ItemDatabaseInspector : Editor
{
    // 12/18 전찬우 수정 · 아이템 DB 새 분류 표시 · AI 확인 시 사용자에게 변경 안내
    // private static readonly string[] Categories = { "무기", "방어구", "보석", "소모품" };
    private static readonly string[] Categories = { "무기", "방어구", "보석", "소모품", "보조", "이벤트" };
    private int filter = -1;
    private ItemData selected;
    private ToolbarSearchField search;
    private ScrollView list;
    private VisualElement details, tabs;
    private Label counts;

    private static Label Heading(string text) => new Label(text) {
        style = { unityFontStyleAndWeight = FontStyle.Bold, marginTop = 12, marginBottom = 4 }
    };

    public override VisualElement CreateInspectorGUI()
    {
        var root = new VisualElement();
        root.Add(Heading("아이템 검색"));
        root.Add(new Label("ID / 이름 검색"));
        search = new ToolbarSearchField { style = { width = Length.Percent(100) } };
        search.RegisterValueChangedCallback(_ => Refresh());
        root.Add(search);
        tabs = new VisualElement { style = { flexDirection = FlexDirection.Row } };
        for (int i = -1; i < Categories.Length; i++)
        {
            int index = i;
            tabs.Add(new Button(() => { filter = index; Refresh(); }) {
                text = i < 0 ? "전체" : Categories[i], style = { flexGrow = 1 }
            });
        }
        root.Add(tabs);
        list = new ScrollView { style = { minHeight = 70, maxHeight = 260 } };
        root.Add(list);
        counts = new Label { style = { whiteSpace = WhiteSpace.Normal } };
        root.Add(counts);
        root.Add(Heading("선택한 데이터"));
        details = new VisualElement();
        root.Add(details);

        root.Add(Heading("새 아이템 추가"));
        var addRow = new VisualElement { style = { flexDirection = FlexDirection.Row } };
        var newId = new IntegerField("새 ID") { value = NextId(), style = { flexGrow = 1 } };
        addRow.Add(newId);
        addRow.Add(new Button(() => {
            try { Select(AddItem(newId.value)); newId.value = NextId(); }
            catch (Exception e) { EditorUtility.DisplayDialog("아이템 추가", e.Message, "확인"); }
        }) { text = "Sub Asset 추가" });
        root.Add(addRow);
        root.Add(Heading("Google 시트 양방향 동기화"));
        var status = new Label { style = { whiteSpace = WhiteSpace.Normal } };
        root.Add(new Button(() => Sync(true, root, status)) { text = "업로드   Unity → 시트" });
        root.Add(new Button(() => Sync(false, root, status)) { text = "동기화   시트 → Unity" });
        root.Add(status);

        // 동기화 버튼과 연결 설정 사이 간격
        root.Add(new VisualElement { style = { height = 12 } });
        root.Add(new Button(() => ItemConnectionWindow.Open(true)) { text = "시트 양방향 연결 설정" });

        var tabName = new TextField("아이템 탭 이름") { value = ItemConnectionWindow.Tab, isDelayed = true };
        tabName.RegisterValueChangedCallback(e => {
            ItemConnectionWindow.Tab = string.IsNullOrWhiteSpace(e.newValue) ? "Item" : e.newValue.Trim();
            tabName.SetValueWithoutNotify(ItemConnectionWindow.Tab);
        });
        root.Add(tabName);
        root.TrackSerializedObjectValue(serializedObject, _ => Refresh());
        Refresh();
        Select(selected);
        return root;
    }

    // 지금 DB 에서 가장 큰 ID + 1 을 새 ID 후보로 쓴다. (비어 있으면 1001)
    private int NextId()
    {
        var db = (ItemDatabase)target;
        return db && db.Items.Any(i => i) ? db.Items.Where(i => i).Max(i => i.Data.id) + 1 : 1001;
    }

    // 기본값 아이템을 서브에셋으로 추가하고, 추가된 아이템을 돌려준다.
    // 이름과 효과는 추가한 뒤 Inspector 에서 고친다.
    private ItemData AddItem(int id)
    {
        if (id <= 0 || ItemAssets.Read().Items.ContainsKey(id))
            throw new ArgumentException("사용하지 않은 양의 정수 ID를 입력하세요.");
        ItemAssets.Apply(new[] { new ItemRecord {
            id = id, displayName = "새 아이템", effectKey = "None", width = 1, height = 1
        } });
        return ((ItemDatabase)target).Find(id);
    }

    private async void Sync(bool upload, VisualElement root, Label status)
    {
        if (string.IsNullOrEmpty(ItemConnectionWindow.Endpoint))
        {
            ItemConnectionWindow.Open(true);
            return;
        }
        int selectedId = selected ? selected.Data.id : 0;
        root.SetEnabled(false);
        status.text = "동기화 중…";
        try
        {
            status.text = await ItemDirectSync.Apply(upload);
            if (this && target) Select(((ItemDatabase)target).Find(selectedId));
        }
        catch (Exception e)
        {
            status.text = "동기화 실패 · " + e.Message;
            Debug.LogError(status.text);
        }
        finally
        {
            root.SetEnabled(true);
        }
    }

    private void Refresh()
    {
        if (!target || list == null) return;
        var items = ((ItemDatabase)target).Items.Where(x => x).OrderBy(x => x.Data.id).ToArray();
        for (int i = 0; i < tabs.childCount; i++) tabs[i].SetEnabled(i != filter + 1);
        list.Clear();
        string query = (search.value ?? "").Trim();
        foreach (var item in items)
        {
            var r = item.Data;
            if (filter >= 0 && (int)r.category != filter) continue;
            if (!r.id.ToString().Contains(query) && (r.displayName ?? "").IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0) continue;
            var row = new Button(() => Select(item)) {
                text = $"{r.id}   {r.displayName}   [{Categories[(int)r.category]}]",
                style = { unityTextAlign = TextAnchor.MiddleLeft }
            };
            if (item == selected) row.style.unityFontStyleAndWeight = FontStyle.Bold;
            list.Add(row);
        }
        int shown = list.contentContainer.childCount;
        if (shown == 0) list.Add(new Label(items.Length == 0 ? "시트에서 가져오거나 아이템을 추가하세요." : "검색 결과가 없습니다."));
        counts.text = $"표시 {shown} / 전체 {items.Length}    " + string.Join("   ", Categories.Select((name, i) =>
            $"{name} {items.Count(x => (int)x.Data.category == i)}"));
    }

    private void Select(ItemData item)
    {
        selected = item;
        details.Clear();
        if (!item) details.Add(new Label("목록에서 편집할 아이템을 선택하세요."));
        else
        {
            var editor = new InspectorElement(item);
            editor.RegisterCallback<SerializedPropertyChangeEvent>(_ => Refresh());
            details.Add(editor);
            details.Add(new Button(() => Delete(item)) { text = "선택한 아이템 삭제" });
        }
        Refresh();
    }

    private void Delete(ItemData item)
    {
        if (!item || !EditorUtility.DisplayDialog("아이템 삭제",
            $"[{item.Data.id}] {item.Data.displayName}을 Unity DB에서 삭제할까요?\n\n다른 에셋의 참조가 끊길 수 있습니다. 시트에 같은 ID가 남아 있으면 가져올 때 다시 생성됩니다.",
            "삭제", "취소")) return;

        Select(null);
        try
        {
            ItemAssets.Delete((ItemDatabase)target, item);
        }
        catch (Exception e)
        {
            EditorUtility.DisplayDialog("아이템 삭제 실패", e.Message, "확인");
        }
        Refresh();
    }
}
