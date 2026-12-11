using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

internal sealed class ItemSyncWindow : EditorWindow
{
    private const string Key = "OZGL4.ItemSync.";
    private TextField address, tab, token;
    private Label status;
    private ScrollView preview;
    private Button apply;
    private Func<Task> pending;
    private readonly List<Toggle> choices = new List<Toggle>();
    [SerializeField] private bool remoteOnly;

    [MenuItem("Tools/OZGL/Item Sync")]
    public static void Open()
    {
        var window = Resources.FindObjectsOfTypeAll<ItemSyncWindow>().FirstOrDefault(w => !w.remoteOnly);
        if (!window) window = CreateInstance<ItemSyncWindow>();
        window.titleContent = new GUIContent("Item Sync");
        window.Show();
        window.Focus();
    }

    internal static void DownloadFromWebApp() => Remote(false, true);

    internal static void Remote(bool upload, bool readWebApp = false)
    {
        bool useWebApp = upload || readWebApp;
        if (string.IsNullOrEmpty(useWebApp ? ItemConnectionWindow.Endpoint : ItemConnectionWindow.Csv))
        {
            ItemConnectionWindow.Open(useWebApp);
            return;
        }
        var window = CreateInstance<ItemSyncWindow>();
        window.remoteOnly = true;
        window.titleContent = new GUIContent(upload ? "시트 업로드 비교" : readWebApp ? "시트 다운로드 비교" : "원격 CSV 비교");
        window.uploadRemote = upload;
        window.downloadWebApp = readWebApp;
        window.ShowUtility();
    }

    [SerializeField] private bool uploadRemote;
    [SerializeField] private bool downloadWebApp;

    private void CompareRemote()
    {
        Run(() => {
            if (!uploadRemote && !downloadWebApp)
            {
                string csv = ItemConnectionWindow.Csv;
                return Show(() => ItemWeb.Download(csv), null, "원격 CSV → Unity");
            }
            var web = new ItemWeb(ItemConnectionWindow.Endpoint, ItemConnectionWindow.Token, ItemConnectionWindow.Tab);
            if (downloadWebApp) return Show(web.Read, null, ItemConnectionWindow.Tab + " → Unity");
            return Show(web.Read, web.Write, "Unity → " + ItemConnectionWindow.Tab);
        });
    }

    public void CreateGUI()
    {
        minSize = new Vector2(490, 430);
        var root = rootVisualElement;
        root.Clear();
        root.style.paddingLeft = root.style.paddingRight = 12;
        root.style.paddingTop = 10;
        root.Add(new Label(ItemAssets.Path));
        if (!remoteOnly) AddLocalControls(root);
        else
        {
            root.Add(new Label("변경할 ID를 확인하세요. 기존 행은 직접 선택해야 적용됩니다."));
            root.Add(new Button(CompareRemote) { text = "다시 비교" });
        }
        status = new Label { style = { whiteSpace = WhiteSpace.Normal } };
        preview = new ScrollView { style = { flexGrow = 1 } };
        apply = new Button(() => Run(pending)) { text = "선택한 항목 적용" };
        root.Add(status);
        root.Add(preview);
        root.Add(apply);
        Clear();
        if (remoteOnly) CompareRemote();
    }

    private void AddLocalControls(VisualElement root)
    {
        var create = Row();
        var id = new IntegerField("새 아이템 ID");
        create.Add(id);
        create.Add(new Button(() => AddItem(id.value)) { text = "Sub Asset 추가" });
        root.Add(create);
        var local = Row();
        local.Add(new Button(ImportCsv) { text = "CSV 가져오기" });
        local.Add(new Button(ExportCsv) { text = "CSV 내보내기" });
        root.Add(local);
        address = new TextField("시트 URL 또는 ID") { value = EditorPrefs.GetString(Key + "Url") };
        tab = new TextField("탭 이름") { value = EditorPrefs.GetString(Key + "Tab", "Item") };
        token = new TextField("Access token") { isPasswordField = true };
        foreach (var field in new[] { address, tab, token })
        {
            root.Add(field);
            field.RegisterValueChangedCallback(_ => Clear());
        }
        var online = Row();
        online.Add(new Button(() => Compare(false)) { text = "시트 → Unity 비교" });
        online.Add(new Button(() => Compare(true)) { text = "Unity → 시트 비교" });
        online.Add(new Button(DownloadCsv) { text = "시트 CSV 저장" });
        root.Add(online);
    }

    private static VisualElement Row() => new VisualElement { style = { flexDirection = FlexDirection.Row } };

    private void Clear()
    {
        pending = null;
        choices.Clear();
        preview.Clear();
        apply.SetEnabled(false);
        status.text = "비교 후 적용할 ID를 선택하세요. 기존 항목은 기본 해제됩니다. 자동 삭제는 없습니다.";
    }

    private async void Run(Func<Task> operation)
    {
        if (operation == null) return;
        rootVisualElement.SetEnabled(false);
        try
        {
            status.text = "처리 중…";
            await operation();
        }
        catch (Exception e)
        {
            Clear();
            status.text = e.Message + "\n다시 비교한 뒤 적용하세요.";
        }
        finally { rootVisualElement.SetEnabled(true); }
    }

    private static ItemTable FileTable(string path) =>
        ItemTable.Read(ItemTable.ParseCsv(File.ReadAllText(path, new UTF8Encoding(false, true))));

    private void AddItem(int id)
    {
        Run(() => {
            if (id <= 0 || ItemAssets.Read().Items.ContainsKey(id))
                throw new ArgumentException("사용하지 않은 양의 정수 ID를 입력하세요.");
            ItemAssets.Apply(new[] { new ItemRecord {
                id = id, displayName = "새 아이템", effectKey = "None", width = 1, height = 1
            } });
            Selection.activeObject = AssetDatabase.LoadAssetAtPath<ItemDatabase>(ItemAssets.Path).Find(id);
            Clear();
            status.text = "Inspector에서 이름과 효과 등 아이템 정보를 입력하세요.";
            return Task.CompletedTask;
        });
    }

    private void ImportCsv()
    {
        var path = EditorUtility.OpenFilePanel("Items CSV", Path.GetFullPath("Tools/ItemSync"), "csv");
        if (path.Length == 0) return;
        Run(() => Show(() => Task.FromResult(FileTable(path)), null, "CSV → Unity"));
    }

    private void ExportCsv()
    {
        var path = EditorUtility.SaveFilePanel("Items CSV", "", "Items", "csv");
        if (path.Length == 0) return;
        Run(() => {
            File.WriteAllText(path, ItemAssets.Read().Csv(), new UTF8Encoding(true));
            Clear();
            status.text = path;
            return Task.CompletedTask;
        });
    }

    private ItemSheets Connect()
    {
        var sheets = new ItemSheets(address.value, tab.value, token.value);
        EditorPrefs.SetString(Key + "Url", address.value);
        EditorPrefs.SetString(Key + "Tab", tab.value);
        return sheets;
    }

    private void DownloadCsv()
    {
        var path = EditorUtility.SaveFilePanel("시트 CSV 저장", "", "Items", "csv");
        if (path.Length == 0) return;
        Run(async () => {
            var table = await Connect().Read();
            File.WriteAllText(path, table.Csv(), new UTF8Encoding(true));
            Clear();
            status.text = path;
        });
    }

    private void Compare(bool upload)
    {
        Run(() => {
            var sheets = Connect();
            return Show(sheets.Read, upload ? sheets.Write : null, upload ? "Unity → 시트" : "시트 → Unity");
        });
    }

    private static bool Same(ItemTable a, ItemTable b) =>
        a.LastRow == b.LastRow && a.Csv() == b.Csv() && a.Rows.SequenceEqual(b.Rows);

    private async Task Show(Func<Task<ItemTable>> read, Func<ItemTable, List<ItemRecord>, Task> upload, string direction)
    {
        Clear();
        var remote = await read();
        var local = ItemAssets.Read();
        var source = upload == null ? remote : local;
        var target = upload == null ? local : remote;
        var changes = new List<ItemRecord>();
        foreach (var item in source.Items.Values)
        {
            bool exists = target.Items.TryGetValue(item.id, out var old);
            if (exists && old.Equals(item)) continue;
            changes.Add(item);
            var toggle = new Toggle { text = $"{(exists ? "수정" : "추가")}   {item.id}   {item.displayName}", value = !exists };
            choices.Add(toggle);
            preview.Add(toggle);
            var before = ItemTable.Cells(old);
            var after = ItemTable.Cells(item);
            for (int i = 1; i < after.Length; i++)
            {
                if (exists && Equals(before[i], after[i])) continue;
                var line = ItemTable.Header[i] + "   " + (exists ? before[i] + " → " : "") + after[i];
                preview.Add(new Label(line) { enableRichText = false, style = { marginLeft = 24, whiteSpace = WhiteSpace.Normal } });
            }
        }
        int kept = target.Items.Keys.Except(source.Items.Keys).Count();
        status.text = $"{direction}   변경 후보 {changes.Count}개 · 대상에만 있는 {kept}개 유지\n선택한 ID는 행 전체를 갱신합니다.";
        apply.SetEnabled(changes.Count > 0);
        pending = async () => {
            var selected = changes.Where((_, i) => choices[i].value).ToList();
            if (selected.Count == 0) { status.text = "적용할 항목을 선택하세요."; return; }
            if (!EditorUtility.DisplayDialog(direction, $"선택한 {selected.Count}개를 적용할까요?", "적용", "취소"))
            {
                status.text = direction + " 적용을 취소했습니다.";
                return;
            }
            var latest = await read();
            if (!Same(remote, latest) || !Same(local, ItemAssets.Read()))
                throw new InvalidOperationException("비교 후 데이터가 변경됐습니다.");
            if (upload != null) await upload(latest, selected);
            else ItemAssets.Apply(selected);
            Clear();
            status.text = $"{direction} 완료 · {selected.Count}개";
        };
    }
}
