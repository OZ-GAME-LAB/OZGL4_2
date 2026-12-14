using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEditor;

/// <summary>
/// 몬스터 DB 와 시트의 MonsterAction · Monster · MonsterGroup 탭을 한 방향으로 바로 맞춘다. (ItemDirectSync 와 같은 규칙)
/// - 버튼 한 번에 세 탭을 함께 처리한다. 몬스터는 행동 ID 를, 무리는 몬스터 ID 를 참조하므로 항상 행동 → 몬스터 → 무리 순서다.
/// - 업로드: Unity 값이 시트를 덮어쓴다. 동기화: 시트 값이 Unity 를 덮어쓴다.
/// - 새 ID 는 추가, 값이 다른 ID 는 행 전체를 덮어쓴다.
/// - 시트가 주 데이터라서, 동기화할 때 시트에 없는 ID 는 Unity 에서 지운다. 업로드할 때 시트 행은 지우지 않는다.
/// - 몬스터 actions 의 행동 ID, 무리 slot 의 몬스터 ID 가 원본 쪽 목록에 모두 있어야 진행한다.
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
            string endpoint = ItemConnectionWindow.Endpoint, token = ItemConnectionWindow.Token;
            var actionWeb = new MonsterWeb(endpoint, token, MonsterWeb.ActionTab, MonsterActionTable.Header);
            var monsterWeb = new MonsterWeb(endpoint, token, MonsterWeb.Tab, MonsterTable.Header);
            var groupWeb = new MonsterWeb(endpoint, token, MonsterWeb.GroupTab, MonsterGroupTable.Header);

            // 1) Unity 쪽에서 아직 저장 안 된 수정을 먼저 저장하고 현재 값을 읽는다.
            var db = AssetDatabase.LoadAssetAtPath<MonsterDatabase>(MonsterAssets.Path);
            if (db)
            {
                foreach (var monster in db.Monsters)
                    if (monster && EditorUtility.IsDirty(monster)) AssetDatabase.SaveAssetIfDirty(monster);
                foreach (var action in db.Actions)
                    if (action && EditorUtility.IsDirty(action)) AssetDatabase.SaveAssetIfDirty(action);
                foreach (var group in db.Groups)
                    if (group && EditorUtility.IsDirty(group)) AssetDatabase.SaveAssetIfDirty(group);
                AssetDatabase.SaveAssetIfDirty(db);
            }
            // 업로드는 Unity 값이 원본이라 엄격하게 검사하고,
            // 동기화(시트 → Unity)는 Unity 값을 덮어쓸 대상이라 검사 없이 읽는다. (열이 늘거나 형식이 바뀐 옛 데이터 대응)
            Func<MonsterActionTable> readLocalActions = upload ? (Func<MonsterActionTable>)MonsterActionAssets.Read : MonsterActionAssets.ReadUnchecked;
            Func<MonsterTable> readLocalMonsters = upload ? (Func<MonsterTable>)MonsterAssets.Read : MonsterAssets.ReadUnchecked;
            Func<MonsterGroupTable> readLocalGroups = upload ? (Func<MonsterGroupTable>)MonsterGroupAssets.Read : MonsterGroupAssets.ReadUnchecked;
            var localActions = readLocalActions();
            var localMonsters = readLocalMonsters();
            var localGroups = readLocalGroups();

            // 2) 시트 두 탭을 읽는다. 기다리는 동안 Unity 값이 바뀌었으면 중단한다.
            var remoteActions = MonsterActionTable.Read(await actionWeb.Read(), true);
            var remoteMonsters = MonsterTable.Read(await monsterWeb.Read(), true);
            var remoteGroups = MonsterGroupTable.Read(await groupWeb.Read(), true);
            if (localActions.Csv() != readLocalActions().Csv() || localMonsters.Csv() != readLocalMonsters().Csv()
                || localGroups.Csv() != readLocalGroups().Csv())
                throw new InvalidOperationException("연결 중 Unity 데이터가 바뀌었습니다. 다시 눌러 주세요.");

            // 3) 원본(source)과 대상(destination)을 정한다.
            var sourceActions = upload ? localActions : remoteActions;
            var destActions = upload ? remoteActions : localActions;
            var sourceMonsters = upload ? localMonsters : remoteMonsters;
            var destMonsters = upload ? remoteMonsters : localMonsters;
            var sourceGroups = upload ? localGroups : remoteGroups;
            var destGroups = upload ? remoteGroups : localGroups;

            // 4) 원본 몬스터가 참조하는 행동 ID 가 원본 행동 목록에 모두 있는지 확인한다.
            var unknown = sourceMonsters.Monsters.Values
                .SelectMany(m => (m.actions ?? new MonsterActionWeight[0]).Where(a => !sourceActions.Actions.ContainsKey(a.actionId))
                    .Select(a => $"{m.id}({m.displayName}) → {a.actionId}"))
                .ToArray();
            if (unknown.Length > 0)
                throw new InvalidDataException($"{(upload ? "Unity" : "시트")} 몬스터 actions 에 행동 목록에 없는 ID 가 있습니다.\n" + string.Join("\n", unknown));

            // 원본 무리가 참조하는 몬스터 ID 가 원본 몬스터 목록에 모두 있는지 확인한다.
            var unknownMonsters = sourceGroups.Groups.Values
                .SelectMany(g => g.MonsterIds.Where(id => !sourceMonsters.Monsters.ContainsKey(id)).Select(id => $"{g.id}({g.displayName}) → {id}"))
                .ToArray();
            if (unknownMonsters.Length > 0)
                throw new InvalidDataException($"{(upload ? "Unity" : "시트")} 무리 slot 에 몬스터 목록에 없는 ID 가 있습니다.\n" + string.Join("\n", unknownMonsters));

            // 5) 원본에서 대상과 다른 행만 고른다.
            var actionChanges = sourceActions.Actions.Values.Where(a =>
                !destActions.Actions.TryGetValue(a.id, out var old) || MonsterActionTable.Key(old) != MonsterActionTable.Key(a))
                .OrderBy(a => a.id).ToList();
            var monsterChanges = sourceMonsters.Monsters.Values.Where(m =>
                !destMonsters.Monsters.TryGetValue(m.id, out var old) || MonsterTable.Key(old) != MonsterTable.Key(m))
                .OrderBy(m => m.id).ToList();
            var groupChanges = sourceGroups.Groups.Values.Where(g =>
                !destGroups.Groups.TryGetValue(g.id, out var old) || MonsterGroupTable.Key(old) != MonsterGroupTable.Key(g))
                .OrderBy(g => g.id).ToList();

            // 시트 → Unity 일 때만: 시트가 주 데이터이므로 시트에 없는 ID 는 Unity 에서 지운다.
            var removedActions = upload ? new int[0] : localActions.Actions.Keys.Except(remoteActions.Actions.Keys).ToArray();
            var removedMonsters = upload ? new int[0] : localMonsters.Monsters.Keys.Except(remoteMonsters.Monsters.Keys).ToArray();
            var removedGroups = upload ? new int[0] : localGroups.Groups.Keys.Except(remoteGroups.Groups.Keys).ToArray();
            if (!upload && remoteGroups.Groups.Count == 0 && removedGroups.Length > 0)
                throw new InvalidOperationException("시트 MonsterGroup 탭에 무리가 0개입니다. 실수로 전부 지워지는 것을 막기 위해 중단합니다. 탭 이름과 시트를 확인하세요.");
            if (!upload && remoteActions.Actions.Count == 0 && removedActions.Length > 0)
                throw new InvalidOperationException("시트 MonsterAction 탭에 행동이 0개입니다. 실수로 전부 지워지는 것을 막기 위해 중단합니다. 탭 이름과 시트를 확인하세요.");
            if (!upload && remoteMonsters.Monsters.Count == 0 && removedMonsters.Length > 0)
                throw new InvalidOperationException("시트에 몬스터가 0개입니다. 실수로 전부 지워지는 것을 막기 위해 중단합니다. 탭 이름과 시트를 확인하세요.");
            if (actionChanges.Count + monsterChanges.Count + groupChanges.Count
                + removedActions.Length + removedMonsters.Length + removedGroups.Length == 0)
                return "반영할 변경이 없습니다.";

            // 6) 덮어쓰기 전에 대상 쪽을 백업한다.
            Directory.CreateDirectory(MonsterAssets.BackupFolder);
            string side = upload ? "Sheet" : "Unity";
            string stamp = $"{DateTime.Now:yyyyMMdd-HHmmss-fff}-{side}";
            File.WriteAllText(Path.Combine(MonsterAssets.BackupFolder, stamp + "-actions.csv"), destActions.Csv(), new UTF8Encoding(true));
            File.WriteAllText(Path.Combine(MonsterAssets.BackupFolder, stamp + ".csv"), destMonsters.Csv(), new UTF8Encoding(true));
            File.WriteAllText(Path.Combine(MonsterAssets.BackupFolder, stamp + "-groups.csv"), destGroups.Csv(), new UTF8Encoding(true));

            // 7) 적용. 행동 → 몬스터 → 무리 순서.
            if (upload)
            {
                if (actionChanges.Count > 0)
                {
                    var saved = MonsterActionTable.Read(await actionWeb.Write(actionChanges.Select(MonsterActionTable.Cells)), true);
                    if (actionChanges.Any(a => !saved.Actions.TryGetValue(a.id, out var actual) || MonsterActionTable.Key(actual) != MonsterActionTable.Key(a)))
                        throw new IOException("행동 저장 결과가 다릅니다. 다시 비교하세요.");
                }
                if (monsterChanges.Count > 0)
                {
                    var saved = MonsterTable.Read(await monsterWeb.Write(monsterChanges.Select(MonsterTable.Cells)), true);
                    if (monsterChanges.Any(m => !saved.Monsters.TryGetValue(m.id, out var actual) || MonsterTable.Key(actual) != MonsterTable.Key(m)))
                        throw new IOException("몬스터 저장 결과가 다릅니다. 다시 비교하세요.");
                }
                if (groupChanges.Count > 0)
                {
                    var saved = MonsterGroupTable.Read(await groupWeb.Write(groupChanges.Select(MonsterGroupTable.Cells)), true);
                    if (groupChanges.Any(g => !saved.Groups.TryGetValue(g.id, out var actual) || MonsterGroupTable.Key(actual) != MonsterGroupTable.Key(g)))
                        throw new IOException("무리 저장 결과가 다릅니다. 다시 비교하세요.");
                }
            }
            else
            {
                // 각 탭마다 삭제 먼저, 그다음 추가·수정
                MonsterActionAssets.RemoveMissing(new HashSet<int>(remoteActions.Actions.Keys));
                if (actionChanges.Count > 0) MonsterActionAssets.Apply(actionChanges);
                MonsterAssets.RemoveMissing(new HashSet<int>(remoteMonsters.Monsters.Keys));
                if (monsterChanges.Count > 0) MonsterAssets.Apply(monsterChanges);
                MonsterGroupAssets.RemoveMissing(new HashSet<int>(remoteGroups.Groups.Keys));
                if (groupChanges.Count > 0) MonsterGroupAssets.Apply(groupChanges);
            }

            int actionsAdded = actionChanges.Count(a => !destActions.Actions.ContainsKey(a.id));
            int monstersAdded = monsterChanges.Count(m => !destMonsters.Monsters.ContainsKey(m.id));
            int groupsAdded = groupChanges.Count(g => !destGroups.Groups.ContainsKey(g.id));
            string Summary(string name, int added, int changed, int removed) =>
                $"{name} 추가 {added} · 수정 {changed - added}" + (upload ? "" : $" · 삭제 {removed}");
            return $"{(upload ? "업로드" : "동기화")} 완료\n"
                + Summary("행동", actionsAdded, actionChanges.Count, removedActions.Length) + "\n"
                + Summary("몬스터", monstersAdded, monsterChanges.Count, removedMonsters.Length) + "\n"
                + Summary("무리", groupsAdded, groupChanges.Count, removedGroups.Length);
        }
        finally
        {
            running = false;
        }
    }
}
