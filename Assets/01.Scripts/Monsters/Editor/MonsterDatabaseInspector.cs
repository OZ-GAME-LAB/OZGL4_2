using System;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// MonsterDatabase.asset 을 선택했을 때 보이는 Inspector.
/// 검색 · 등급 필터 · 몬스터·행동·무리 목록 · 선택한 데이터 편집 · 추가/삭제 · 시트 양방향 동기화를 한 화면에서 한다.
/// (ItemDatabaseInspector 와 같은 구성)
/// </summary>
[CustomEditor(typeof(MonsterDatabase))]
internal sealed class MonsterDatabaseInspector : Editor
{
    // 등급 필터 버튼 이름. MonsterGrade 순서와 같아야 한다.
    private static readonly string[] Grades = { "일반", "엘리트", "중간보스", "최종보스" };
    private static readonly string[] Types = { "물리", "마법", "버퍼", "보스" };

    private int filter = -1; // -1 = 전체
    private MonsterData selected;
    private MonsterActionData selectedAction;
    private MonsterGroupData selectedGroup;
    private ToolbarSearchField search;
    private ScrollView list, actionList, groupList;
    private VisualElement details, tabs;
    private Label counts;

    private static Label Heading(string text) => new Label(text) {
        style = { unityFontStyleAndWeight = FontStyle.Bold, marginTop = 12, marginBottom = 4 }
    };

    public override VisualElement CreateInspectorGUI()
    {
        var root = new VisualElement();

        // ── 검색과 등급 필터 ──
        root.Add(Heading("몬스터 검색"));
        root.Add(new Label("ID / 이름 검색"));
        search = new ToolbarSearchField { style = { width = Length.Percent(100) } };
        search.RegisterValueChangedCallback(_ => Refresh());
        root.Add(search);
        tabs = new VisualElement { style = { flexDirection = FlexDirection.Row } };
        for (int i = -1; i < Grades.Length; i++)
        {
            int index = i;
            tabs.Add(new Button(() => { filter = index; Refresh(); }) {
                text = i < 0 ? "전체" : Grades[i], style = { flexGrow = 1 }
            });
        }
        root.Add(tabs);
        list = new ScrollView { style = { minHeight = 70, maxHeight = 260 } };
        root.Add(list);
        counts = new Label { style = { whiteSpace = WhiteSpace.Normal } };
        root.Add(counts);

        // ── 행동 목록 (MonsterAction 탭) ──
        // 검색어는 몬스터 목록과 같이 적용된다. 행동 추가·삭제는 시트에서 하고 동기화한다.
        root.Add(Heading("몬스터 행동 수치"));
        actionList = new ScrollView { style = { minHeight = 50, maxHeight = 200 } };
        root.Add(actionList);

        // ── 무리 목록 (MonsterGroup 탭) ──
        // 전투 한 번에 나오는 적 편성. 무리 추가·삭제는 시트에서 하고 동기화한다.
        root.Add(Heading("몬스터 무리"));
        groupList = new ScrollView { style = { minHeight = 50, maxHeight = 200 } };
        root.Add(groupList);

        // ── 선택한 몬스터 편집 ──
        root.Add(Heading("선택한 데이터"));
        details = new VisualElement();
        root.Add(details);

        // ── 새 몬스터 추가 ──
        root.Add(Heading("새 몬스터 추가"));
        var addRow = new VisualElement { style = { flexDirection = FlexDirection.Row } };
        var newId = new IntegerField("새 ID") { value = NextId(), style = { flexGrow = 1 } };
        addRow.Add(newId);
        addRow.Add(new Button(() => {
            try { Select(MonsterAssets.AddNew(newId.value)); newId.value = NextId(); }
            catch (Exception e) { EditorUtility.DisplayDialog("몬스터 추가", e.Message, "확인"); }
        }) { text = "Sub Asset 추가" });
        root.Add(addRow);

        // ── 시트 동기화 ──
        root.Add(Heading("Google 시트 양방향 동기화"));
        var status = new Label { style = { whiteSpace = WhiteSpace.Normal } };
        root.Add(new Button(() => Sync(true, root, status)) { text = "업로드   Unity → 시트" });
        root.Add(new Button(() => Sync(false, root, status)) { text = "동기화   시트 → Unity" });
        root.Add(status);

        // 동기화 버튼과 연결 설정 사이 간격
        root.Add(new VisualElement { style = { height = 12 } });
        root.Add(new Button(() => ItemConnectionWindow.Open(true)) { text = "시트 양방향 연결 설정" });
        var tabName = new TextField("몬스터 탭 이름") { value = MonsterWeb.Tab, isDelayed = true };
        tabName.RegisterValueChangedCallback(e => MonsterWeb.Tab = string.IsNullOrWhiteSpace(e.newValue) ? "Monster" : e.newValue.Trim());
        root.Add(tabName);
        var actionTabName = new TextField("행동 탭 이름") { value = MonsterWeb.ActionTab, isDelayed = true };
        actionTabName.RegisterValueChangedCallback(e => MonsterWeb.ActionTab = string.IsNullOrWhiteSpace(e.newValue) ? "MonsterAction" : e.newValue.Trim());
        root.Add(actionTabName);
        var groupTabName = new TextField("무리 탭 이름") { value = MonsterWeb.GroupTab, isDelayed = true };
        groupTabName.RegisterValueChangedCallback(e => MonsterWeb.GroupTab = string.IsNullOrWhiteSpace(e.newValue) ? "MonsterGroup" : e.newValue.Trim());
        root.Add(groupTabName);

        root.TrackSerializedObjectValue(serializedObject, _ => Refresh());
        Refresh();
        if (selectedAction) SelectAction(selectedAction);
        else if (selectedGroup) SelectGroup(selectedGroup);
        else Select(selected);
        return root;
    }

    // 지금 DB 에서 가장 큰 ID + 1 을 새 ID 후보로 쓴다.
    private int NextId()
    {
        var db = (MonsterDatabase)target;
        return db && db.Monsters.Any(m => m) ? db.Monsters.Where(m => m).Max(m => m.Data.id) + 1 : 101;
    }

    private async void Sync(bool upload, VisualElement root, Label status)
    {
        // 연결 설정이 없으면 설정 창부터 연다.
        if (string.IsNullOrEmpty(ItemConnectionWindow.Endpoint))
        {
            ItemConnectionWindow.Open(true);
            return;
        }
        int selectedId = selected ? selected.Data.id : 0;
        int selectedActionId = selectedAction ? selectedAction.Data.id : 0;
        int selectedGroupId = selectedGroup ? selectedGroup.Data.id : 0;
        root.SetEnabled(false);
        status.text = "동기화 중…";
        try
        {
            status.text = await MonsterDirectSync.Apply(upload);
            if (this && target)
            {
                var db = (MonsterDatabase)target;
                if (selectedActionId != 0) SelectAction(db.FindAction(selectedActionId));
                else if (selectedGroupId != 0) SelectGroup(db.FindGroup(selectedGroupId));
                else Select(db.Find(selectedId));
            }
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

    // 검색어와 등급 필터에 맞게 목록을 다시 그린다.
    private void Refresh()
    {
        if (!target || list == null) return;
        var monsters = ((MonsterDatabase)target).Monsters.Where(x => x).OrderBy(x => x.Data.id).ToArray();
        for (int i = 0; i < tabs.childCount; i++) tabs[i].SetEnabled(i != filter + 1);
        list.Clear();
        string query = (search.value ?? "").Trim();
        foreach (var monster in monsters)
        {
            var r = monster.Data;
            if (filter >= 0 && (int)r.grade != filter) continue;
            if (!r.id.ToString().Contains(query) && (r.displayName ?? "").IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0) continue;
            var row = new Button(() => Select(monster)) {
                text = $"{r.id}   {r.displayName}   [{Grades[(int)r.grade]} · {Types[(int)r.type]}]",
                style = { unityTextAlign = TextAnchor.MiddleLeft }
            };
            if (monster == selected) row.style.unityFontStyleAndWeight = FontStyle.Bold;
            list.Add(row);
        }
        int shown = list.contentContainer.childCount;
        if (shown == 0) list.Add(new Label(monsters.Length == 0 ? "동기화로 시트에서 가져오거나 몬스터를 추가하세요." : "검색 결과가 없습니다."));
        counts.text = $"표시 {shown} / 전체 {monsters.Length}    " + string.Join("   ", Grades.Select((name, i) =>
            $"{name} {monsters.Count(x => (int)x.Data.grade == i)}"));

        // 행동 목록: ID, 이름, 종류, 수치
        actionList.Clear();
        var actions = ((MonsterDatabase)target).Actions.Where(x => x).OrderBy(x => x.Data.id).ToArray();
        foreach (var action in actions)
        {
            var r = action.Data;
            if (!r.id.ToString().Contains(query) && (r.displayName ?? "").IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0) continue;
            var row = new Button(() => SelectAction(action)) {
                text = $"{r.id}   {r.displayName}   [{MonsterActionInfo.Label(r.key)}]   value {r.value}" + (r.turns > 0 ? $" · {r.turns}턴" : ""),
                style = { unityTextAlign = TextAnchor.MiddleLeft }
            };
            if (action == selectedAction) row.style.unityFontStyleAndWeight = FontStyle.Bold;
            actionList.Add(row);
        }
        if (actionList.contentContainer.childCount == 0)
            actionList.Add(new Label(actions.Length == 0 ? "동기화로 시트 MonsterAction 탭을 가져오세요." : "검색 결과가 없습니다."));

        // 무리 목록: ID, 이름, 등급, 라운드 범위, 슬롯 몬스터 ID. 등급 필터도 같이 적용된다.
        groupList.Clear();
        var groups = ((MonsterDatabase)target).Groups.Where(x => x).OrderBy(x => x.Data.id).ToArray();
        foreach (var group in groups)
        {
            var r = group.Data;
            if (filter >= 0 && (int)r.grade != filter) continue;
            if (!r.id.ToString().Contains(query) && (r.displayName ?? "").IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0) continue;
            var row = new Button(() => SelectGroup(group)) {
                text = $"{r.id}   {r.displayName}   [{Grades[(int)r.grade]} · {r.minRound}~{r.maxRound}R]   {string.Join(" / ", r.MonsterIds)}",
                style = { unityTextAlign = TextAnchor.MiddleLeft }
            };
            if (group == selectedGroup) row.style.unityFontStyleAndWeight = FontStyle.Bold;
            groupList.Add(row);
        }
        if (groupList.contentContainer.childCount == 0)
            groupList.Add(new Label(groups.Length == 0 ? "동기화로 시트 MonsterGroup 탭을 가져오세요." : "검색 결과가 없습니다."));
    }

    // 목록에서 고른 몬스터의 Inspector 를 아래에 붙인다.
    private void Select(MonsterData monster)
    {
        selected = monster;
        selectedAction = null;
        selectedGroup = null;
        details.Clear();
        if (!monster) details.Add(new Label("목록에서 편집할 몬스터를 선택하세요."));
        else
        {
            var editor = new InspectorElement(monster);
            editor.RegisterCallback<SerializedPropertyChangeEvent>(_ => Refresh());
            details.Add(editor);
            details.Add(new Button(() => Delete(monster)) { text = "선택한 몬스터 삭제" });
        }
        Refresh();
    }

    // 행동 목록에서 고른 행동의 Inspector 를 아래에 붙인다. 행동 삭제는 시트에서 한다.
    private void SelectAction(MonsterActionData action)
    {
        selected = null;
        selectedAction = action;
        selectedGroup = null;
        details.Clear();
        if (!action) details.Add(new Label("목록에서 편집할 몬스터나 행동을 선택하세요."));
        else
        {
            var editor = new InspectorElement(action);
            editor.RegisterCallback<SerializedPropertyChangeEvent>(_ => Refresh());
            details.Add(editor);
        }
        Refresh();
    }

    // 무리 목록에서 고른 무리의 Inspector 를 아래에 붙인다. 무리 삭제는 시트에서 한다.
    private void SelectGroup(MonsterGroupData group)
    {
        selected = null;
        selectedAction = null;
        selectedGroup = group;
        details.Clear();
        if (!group) details.Add(new Label("목록에서 편집할 몬스터, 행동, 무리를 선택하세요."));
        else
        {
            var editor = new InspectorElement(group);
            editor.RegisterCallback<SerializedPropertyChangeEvent>(_ => Refresh());
            details.Add(editor);
        }
        Refresh();
    }

    private void Delete(MonsterData monster)
    {
        if (!monster || !EditorUtility.DisplayDialog("몬스터 삭제",
            $"[{monster.Data.id}] {monster.Data.displayName}을 Unity DB에서 삭제할까요?\n\n시트에 같은 ID가 남아 있으면 가져올 때 다시 생성됩니다.",
            "삭제", "취소")) return;

        Select(null);
        try
        {
            MonsterAssets.Delete((MonsterDatabase)target, monster);
        }
        catch (Exception e)
        {
            EditorUtility.DisplayDialog("몬스터 삭제 실패", e.Message, "확인");
        }
        Refresh();
    }
}
