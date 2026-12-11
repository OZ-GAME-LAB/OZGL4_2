using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEditor;

internal static class ItemDirectSync
{
    internal const string BackupFolder = "Library/ItemSyncBackups";
    private static bool running;

    internal static async Task<string> Apply(bool upload)
    {
        if (running) throw new InvalidOperationException("이미 동기화 중입니다.");
        running = true;
        try
        {
            var web = new ItemWeb(ItemConnectionWindow.Endpoint, ItemConnectionWindow.Token, ItemConnectionWindow.Tab);
            var db = AssetDatabase.LoadAssetAtPath<ItemDatabase>(ItemAssets.Path);
            var local = ItemAssets.Read();
            foreach (var item in db.Items)
                if (EditorUtility.IsDirty(item)) AssetDatabase.SaveAssetIfDirty(item);
            AssetDatabase.SaveAssetIfDirty(db);

            var remote = await web.Read();
            if (local.Csv() != ItemAssets.Read().Csv())
                throw new InvalidOperationException("연결 중 Unity 데이터가 바뀌었습니다. 다시 눌러 주세요.");

            var source = upload ? local : remote;
            var destination = upload ? remote : local;
            var changes = source.Items.Values.Where(item =>
                !destination.Items.TryGetValue(item.id, out var old) || !old.Equals(item)).ToList();
            if (changes.Count == 0) return "반영할 변경이 없습니다.";

            Directory.CreateDirectory(BackupFolder);
            string side = upload ? "Sheet" : "Unity";
            string path = Path.Combine(BackupFolder, $"{DateTime.Now:yyyyMMdd-HHmmss-fff}-{side}.csv");
            File.WriteAllText(path, destination.Csv(), new UTF8Encoding(true));

            if (upload) await web.Write(remote, changes);
            else ItemAssets.Apply(changes);

            int added = changes.Count(item => !destination.Items.ContainsKey(item.id));
            return $"{(upload ? "업로드" : "가져오기")} 완료 · 추가 {added}개 · 수정 {changes.Count - added}개";
        }
        finally
        {
            running = false;
        }
    }
}
