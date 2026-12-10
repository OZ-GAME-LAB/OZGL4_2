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
        root.Add(Heading("Google 시트 업로드"));
        root.Add(new Button(() => ItemSyncWindow.Remote(true)) { text = "변경 내용 시트로 업로드" });
        root.Add(new Button(() => ItemConnectionWindow.Open(true)) { text = "시트 업로드 연결 열기" });
        root.Add(Heading("원격 CSV 다운로드"));
        root.Add(new Button(() => ItemConnectionWindow.Open(false)) { text = "시트 연결 설정 열기" });
        root.Add(new Button(() => ItemSyncWindow.Remote(false)) { text = "원격 시트에서 다시 동기화" });
        root.TrackSerializedObjectValue(serializedObject, _ => Refresh());
        Refresh();
        Select(selected);
        return root;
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
            details.Add(new Button(() => AssetDatabase.SaveAssetIfDirty(item)) { text = "아이템 저장" });
        }
        Refresh();
    }
}
