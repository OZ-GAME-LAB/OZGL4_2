using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEditor;

/// <summary>
/// 몬스터 DB 와 시트 Monster 탭을 한 방향으로 바로 맞춘다. (ItemDirectSync 와 같은 규칙)
/// - 업로드: Unity 값이 시트를 덮어쓴다. 가져오기: 시트 값이 Unity 를 덮어쓴다.
/// - 새 ID 는 추가, 값이 다른 ID 는 행 전체를 덮어쓴다.
/// - 시트가 주 데이터라서, 가져올 때 시트에 없는 ID 는 Unity 에서 지운다. 업로드할 때 시트 행은 지우지 않는다.
/// - 적용 직전 대상 쪽 데이터를 Library/MonsterSyncBackups 에 CSV 로 백업한다.
/// </summary>
internal static class MonsterDirectSync
{
    private static bool running; // 버튼을 연타해도 한 번만 실행되게 막는다.

    internal static async Task<string> Apply(bool upload)
    {
        if (running) throw new InvalidOperationException("이미 동기화 중입니다.");
        running = true;
        try
        {
            var web = new MonsterWeb(ItemConnectionWindow.Endpoint, ItemConnectionWindow.Token, MonsterWeb.Tab);

            // 1) Unity 쪽에서 아직 저장 안 된 수정을 먼저 저장하고 현재 값을 읽는다.
            var db = AssetDatabase.LoadAssetAtPath<MonsterDatabase>(MonsterAssets.Path);
            if (db)
            {
                foreach (var monster in db.Monsters)
                    if (monster && EditorUtility.IsDirty(monster)) AssetDatabase.SaveAssetIfDirty(monster);
                AssetDatabase.SaveAssetIfDirty(db);
            }
            var local = MonsterAssets.Read();

            // 2) 시트를 읽는다. 기다리는 동안 Unity 값이 바뀌었으면 중단한다.
            var remote = await web.Read();
            if (local.Csv() != MonsterAssets.Read().Csv())
                throw new InvalidOperationException("연결 중 Unity 데이터가 바뀌었습니다. 다시 눌러 주세요.");

            // 3) 원본(source)에서 대상(destination)과 다른 행만 고른다.
            var source = upload ? local : remote;
            var destination = upload ? remote : local;
            var changes = source.Monsters.Values.Where(m =>
                !destination.Monsters.TryGetValue(m.id, out var old) || MonsterTable.Key(old) != MonsterTable.Key(m))
                .OrderBy(m => m.id).ToList();
            // 시트 → Unity 일 때만: 시트가 주 데이터이므로 시트에 없는 ID 는 Unity 에서 지운다.
            var removed = upload ? new int[0] : local.Monsters.Keys.Except(remote.Monsters.Keys).ToArray();
            if (!upload && remote.Monsters.Count == 0 && removed.Length > 0)
                throw new InvalidOperationException("시트에 몬스터가 0개입니다. 실수로 전부 지워지는 것을 막기 위해 중단합니다. 탭 이름과 시트를 확인하세요.");
            if (changes.Count == 0 && removed.Length == 0) return "반영할 변경이 없습니다.";

            // 4) 덮어쓰기 전에 대상 쪽을 백업한다.
            Directory.CreateDirectory(MonsterAssets.BackupFolder);
            string side = upload ? "Sheet" : "Unity";
            string path = Path.Combine(MonsterAssets.BackupFolder, $"{DateTime.Now:yyyyMMdd-HHmmss-fff}-{side}.csv");
            File.WriteAllText(path, destination.Csv(), new UTF8Encoding(true));

            // 5) 적용
            if (upload) await web.Write(changes);
            else
            {
                // 삭제 먼저, 그다음 추가·수정
                MonsterAssets.RemoveMissing(new HashSet<int>(remote.Monsters.Keys));
                if (changes.Count > 0) MonsterAssets.Apply(changes);
            }

            int added = changes.Count(m => !destination.Monsters.ContainsKey(m.id));
            return $"{(upload ? "업로드" : "가져오기")} 완료 · 추가 {added}개 · 수정 {changes.Count - added}개"
                + (upload ? "" : $" · 삭제 {removed.Length}개");
        }
        finally
        {
            running = false;
        }
    }
}
