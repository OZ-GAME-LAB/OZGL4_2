using System;
using System.Collections.Generic;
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

            if (!remote.HasAttackStyle && !(upload && remote.LastRow == 0))
                throw new InvalidDataException("Item 탭의 M~O열에 weaponType, weaponFamilyId, attackStyle이 필요합니다. 열 이름과 순서를 확인하세요.");
            if (!upload && local.Items.Values.Any(r => r.IsTierWeapon &&
                (!remote.Items.TryGetValue(r.id, out var row) || row.FamilyId != r.FamilyId)))
                throw new InvalidDataException("시트에 무기 티어가 빠졌습니다. weaponType과 weaponFamilyId, 티어별 행을 확인하세요.");

            var source = upload ? local : remote;
            var destination = upload ? remote : local;
            var changes = source.Items.Values.Where(item => !source.Matches(destination, item.id)).ToList();
            // 시트 → Unity 일 때만: 시트가 주 데이터이므로 시트에 없는 ID 는 Unity 에서 지운다.
            var removed = upload ? new int[0] : local.Items.Keys.Except(remote.Items.Keys).ToArray();
            if (!upload && remote.Items.Count == 0 && removed.Length > 0)
                throw new InvalidOperationException("시트에 아이템이 0개입니다. 실수로 전부 지워지는 것을 막기 위해 중단합니다. 탭 이름과 시트를 확인하세요.");
            if (changes.Count == 0 && removed.Length == 0) return "반영할 변경이 없습니다.";

            Directory.CreateDirectory(BackupFolder);
            string side = upload ? "Sheet" : "Unity";
            string path = Path.Combine(BackupFolder, $"{DateTime.Now:yyyyMMdd-HHmmss-fff}-{side}.csv");
            File.WriteAllText(path, destination.Csv(), new UTF8Encoding(true));

            if (upload) await web.Write(source, changes);
            else
            {
                // 삭제 먼저, 그다음 추가·수정
                ItemAssets.RemoveMissing(new HashSet<int>(remote.Items.Keys));
                if (changes.Count > 0) ItemAssets.Apply(changes, source);
            }

            int added = changes.Count(item => !destination.Items.ContainsKey(item.id));
            return $"{(upload ? "업로드" : "가져오기")} 완료 · 추가 {added}개 · 수정 {changes.Count - added}개"
                + (upload ? "" : $" · 삭제 {removed.Length}개");
        }
        finally
        {
            running = false;
        }
    }
}
