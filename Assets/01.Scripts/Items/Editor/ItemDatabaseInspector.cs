using System;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

[CustomEditor(typeof(ItemDatabase))]
internal sealed class ItemDatabaseInspector : Editor
{
    private static readonly string[] Categories = { "무기", "방어구", "보석", "소모품" };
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
        root.Add(new Button(ItemSyncWindow.Open) { text = "아이템 추가 / 로컬 CSV / OAuth" });
        root.Add(Heading("Google 시트 양방향 동기화"));
        root.Add(new Button(() => ItemConnectionWindow.Open(true)) { text = "시트 양방향 연결 설정" });
        root.Add(new Label("검색과 선택에 관계없이 같은 ID의 다른 값을 덮어씁니다. 삭제는 하지 않습니다.")
            { style = { whiteSpace = WhiteSpace.Normal } });
        var status = new Label { style = { whiteSpace = WhiteSpace.Normal } };
        root.Add(new Button(() => Sync(true, root, status)) { text = "바로 업로드   Unity → 시트" });
        root.Add(new Button(() => Sync(false, root, status)) { text = "바로 가져오기   시트 → Unity" });
        root.Add(status);
        root.Add(Heading("공개 CSV 다운로드"));
        root.Add(new Button(() => ItemConnectionWindow.Open(false)) { text = "공개 CSV 연결 설정" });
        root.Add(new Button(() => ItemSyncWindow.Remote(false)) { text = "공개 CSV에서 가져오기" });
        root.TrackSerializedObjectValue(serializedObject, _ => Refresh());
        Refresh();
        Select(selected);
        return root;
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
        if (shown == 0) list.Add(new Label(items.Length == 0 ? "CSV를 가져오거나 아이템을 추가하세요." : "검색 결과가 없습니다."));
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
