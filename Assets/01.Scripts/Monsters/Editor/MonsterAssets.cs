using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// 몬스터 서브에셋 하나를 선택했을 때 보이는 Inspector.
/// ID 는 시트와 연결하는 열쇠라서 읽기 전용으로 막는다.
/// </summary>
[CustomEditor(typeof(MonsterData))]
internal sealed class MonsterDataInspector : Editor
{
    public override VisualElement CreateInspectorGUI()
    {
        var root = new VisualElement();
        var record = serializedObject.FindProperty("data");
        var child = record.Copy();
        var end = record.GetEndProperty();
        if (!child.NextVisible(true)) return root;

        // data 안의 필드를 하나씩 PropertyField 로 그린다.
        do
        {
            if (SerializedProperty.EqualContents(child, end)) break;
            var field = new PropertyField(child.Copy());
            field.SetEnabled(child.name != nameof(MonsterRecord.id));
            root.Add(field);
        } while (child.NextVisible(false));

        // 행동 ID 가 가리키는 행동 이름·수치와 확률 합계를 바로 보여 줘서 실수를 막는다.
        var total = new HelpBox("", HelpBoxMessageType.Info);
        void UpdateTotal()
        {
            if (!target) return;
            var data = ((MonsterData)target).Data;
            var db = AssetDatabase.LoadAssetAtPath<MonsterDatabase>(MonsterAssets.Path);
            bool missing = false;
            var lines = (data.actions ?? new MonsterActionWeight[0]).Select(a =>
            {
                var action = db ? db.FindAction(a.actionId) : null;
                if (!action) { missing = true; return $"{a.actionId}  (없는 행동 ID)  {a.weight}%"; }
                var r = action.Data;
                return $"{r.id}  {r.displayName} [{r.key}] value {r.value}" + (r.turns > 0 ? $" · {r.turns}턴" : "") + $"  ·  {a.weight}%";
            });
            int sum = data.TotalWeight;
            total.text = string.Join("\n", lines) + $"\n행동 확률 합계 {sum}%"
                + (sum == 100 ? "" : "  ·  100% 가 되도록 맞춰 주세요. (시트 업로드가 거부됩니다)")
                + (missing ? "\nMonsterAction 탭에 없는 행동 ID 가 있습니다." : "");
            total.messageType = sum == 100 && !missing ? HelpBoxMessageType.Info : HelpBoxMessageType.Warning;
        }
        root.Add(total);
        root.TrackSerializedObjectValue(serializedObject, _ => UpdateTotal());
        UpdateTotal();
        return root;
    }
}

/// <summary>
/// MonsterDatabase.asset 과 그 안의 서브에셋을 읽고 쓰는 에디터 전용 도구.
/// ItemAssets 와 같은 규칙: 같은 ID 는 같은 서브에셋을 수정해 다른 에셋의 참조를 지킨다.
/// </summary>
/// <summary>
/// 에디터가 켜질 때 MonsterDatabase.asset 이 없으면 빈 DB 를 만들어 둔다.
/// DB 가 항상 있어야 Inspector 의 동기화 버튼을 쓸 수 있기 때문이다.
/// </summary>
[InitializeOnLoad]
internal static class MonsterDatabaseBootstrap
{
    static MonsterDatabaseBootstrap()
    {
        // 임포트가 끝난 뒤에 확인해야 하므로 한 프레임 미룬다.
        EditorApplication.delayCall += () =>
        {
            if (File.Exists(MonsterAssets.Path)) return;
            var db = ScriptableObject.CreateInstance<MonsterDatabase>();
            AssetDatabase.CreateAsset(db, MonsterAssets.Path);
            AssetDatabase.SaveAssets();
            Debug.Log($"[MonsterAssets] 빈 {MonsterAssets.Path} 를 만들었습니다. Inspector 에서 시트를 가져오세요.");
        };
    }
}

internal static class MonsterAssets
{
    public const string Path = "Assets/03.Data/MonsterDatabase.asset";
    internal const string BackupFolder = "Library/MonsterSyncBackups";

    /// <summary>
    /// 시트가 주 데이터이므로, 시트(keepIds)에 없는 ID 의 서브에셋을 Unity DB 에서 지운다.
    /// 지우기 전에 DB 파일을 Library/MonsterSyncBackups 에 백업하고, Undo 한 번으로 되돌릴 수 있게 묶는다.
    /// 지운 개수를 돌려준다.
    /// </summary>
    public static int RemoveMissing(ICollection<int> keepIds)
    {
        var db = AssetDatabase.LoadAssetAtPath<MonsterDatabase>(Path);
        if (!db) return 0;
        var targets = db.Monsters.Where(m => m && !keepIds.Contains(m.Data.id)).ToList();
        if (targets.Count == 0) return 0;

        // 1) 백업
        AssetDatabase.SaveAssetIfDirty(db);
        Directory.CreateDirectory(BackupFolder);
        string backup = $"{BackupFolder}/{DateTime.Now:yyyyMMdd-HHmmss-fff}-before-sync-delete.asset.bak";
        File.Copy(Path, backup);

        // 2) 목록에서 빼고 서브에셋 삭제 (Undo 한 묶음)
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Remove monsters missing from sheet");
        Undo.RegisterCompleteObjectUndo(db, "Remove monster references");
        foreach (var monster in targets)
        {
            Debug.Log($"시트에 없는 몬스터 삭제  {monster.Data.id} {monster.Data.displayName}");
            db.Remove(monster);
            Undo.DestroyObjectImmediate(monster);
        }
        Undo.CollapseUndoOperations(group);
        EditorUtility.SetDirty(db);
        AssetDatabase.SaveAssetIfDirty(db);
        Debug.Log($"삭제 전 몬스터 DB 백업  {backup}");
        return targets.Count;
    }

    /// <summary>현재 DB 를 표로 읽는다. DB 가 없으면 빈 표.</summary>
    public static MonsterTable Read()
    {
        var db = AssetDatabase.LoadAssetAtPath<MonsterDatabase>(Path);
        if (!db && File.Exists(Path)) throw new InvalidDataException(Path + " 파일 형식을 확인하세요.");
        if (!db) return MonsterTable.Read(new[] { MonsterTable.Header });

        // DB 목록과 실제 서브에셋이 일치하는지 확인한다. (누락·중복 참조 방지)
        var monsters = AssetDatabase.LoadAllAssetsAtPath(Path).OfType<MonsterData>().ToArray();
        if (db.Monsters.Count != monsters.Length || !new HashSet<MonsterData>(db.Monsters).SetEquals(monsters))
            throw new InvalidDataException("DB 목록과 Sub Asset 이 일치하지 않습니다. 누락 또는 중복 참조를 확인하세요.");

        // 서브에셋 값을 시트와 같은 문자열 형태로 바꿔 다시 검사한다.
        return MonsterTable.Read(new[] { MonsterTable.Header }.Concat(monsters.OrderBy(m => m.Data.id)
            .Select(m => MonsterTable.Cells(m.Data).Select(x => Convert.ToString(x, System.Globalization.CultureInfo.InvariantCulture) ?? "").ToArray())));
    }

    /// <summary>
    /// 현재 DB 를 값 검사 없이 표로 읽는다. 시트 → Unity 동기화에서 Unity 쪽을 읽을 때 쓴다.
    /// 옛 형식이나 잘못된 값이 남아 있어도 시트 값으로 덮어쓸 수 있게 하기 위해서다.
    /// </summary>
    public static MonsterTable ReadUnchecked()
    {
        var db = AssetDatabase.LoadAssetAtPath<MonsterDatabase>(Path);
        if (!db) return MonsterTable.FromRecords(new MonsterRecord[0]);
        return MonsterTable.FromRecords(db.Monsters.Where(m => m).Select(m => m.Data));
    }

    /// <summary>레코드들을 DB 에 반영한다. 없는 ID 는 서브에셋을 새로 만들고, 있는 ID 는 값만 바꾼다.</summary>
    public static void Apply(IEnumerable<MonsterRecord> changes)
    {
        var records = changes.ToArray();
        var db = AssetDatabase.LoadAssetAtPath<MonsterDatabase>(Path);
        if (!db)
        {
            // 처음이면 DB 에셋부터 만든다.
            db = ScriptableObject.CreateInstance<MonsterDatabase>();
            AssetDatabase.CreateAsset(db, Path);
        }
        foreach (var record in records)
        {
            var monster = db.Find(record.id);
            if (!monster)
            {
                monster = ScriptableObject.CreateInstance<MonsterData>();
                monster.name = "Monster_" + record.id;
                AssetDatabase.AddObjectToAsset(monster, db);
                db.Add(monster);
            }
            else Undo.RecordObject(monster, "Update monster");
            monster.SetData(record);
            EditorUtility.SetDirty(monster);
        }
        EditorUtility.SetDirty(db);
        AssetDatabase.SaveAssetIfDirty(db);
        AssetDatabase.ImportAsset(Path);

        // 저장 후 다시 읽어서 값이 그대로 들어갔는지 확인한다.
        var saved = Read();
        if (records.Any(r => !saved.Monsters.TryGetValue(r.id, out var actual) || MonsterTable.Key(actual) != MonsterTable.Key(r)))
            throw new InvalidDataException("저장한 몬스터를 다시 읽은 결과가 다릅니다. DB 를 확인하세요.");
        Selection.activeObject = AssetDatabase.LoadAssetAtPath<MonsterDatabase>(Path);
    }

    /// <summary>새 ID 로 기본값 몬스터 하나를 추가한다. 이미 있는 ID 면 예외.</summary>
    public static MonsterData AddNew(int id)
    {
        if (id < 1) throw new ArgumentException("ID 는 1 이상이어야 합니다.");
        var db = AssetDatabase.LoadAssetAtPath<MonsterDatabase>(Path);
        if (db && db.Find(id)) throw new ArgumentException($"ID {id} 는 이미 있습니다.");
        // 새 몬스터는 가장 작은 ID 의 행동 하나를 100% 로 갖고 시작한다.
        var firstAction = db ? db.Actions.Where(a => a).OrderBy(a => a.Data.id).FirstOrDefault() : null;
        if (!firstAction) throw new InvalidOperationException("행동이 없습니다. 먼저 시트에서 MonsterAction 탭을 동기화하세요.");
        Apply(new[] { new MonsterRecord {
            id = id, displayName = "새 몬스터", grade = MonsterGrade.Normal, type = MonsterType.Physical,
            hp = 1, physicalTaken = 100, magicTaken = 100, chaosTaken = 100,
            actions = new[] { new MonsterActionWeight(firstAction.Data.id, 100) },
            description = ""
        } });
        return AssetDatabase.LoadAssetAtPath<MonsterDatabase>(Path).Find(id);
    }

    /// <summary>서브에셋 하나를 지운다. 지우기 전에 DB 파일을 Library 에 백업한다.</summary>
    public static void Delete(MonsterDatabase db, MonsterData monster)
    {
        if (!db || !monster || !db.Monsters.Contains(monster) || !AssetDatabase.IsSubAsset(monster) ||
            AssetDatabase.GetAssetPath(db) != Path || AssetDatabase.GetAssetPath(monster) != Path)
            throw new InvalidOperationException("이 DB 에 속한 몬스터만 삭제할 수 있습니다.");

        AssetDatabase.SaveAssetIfDirty(monster);
        AssetDatabase.SaveAssetIfDirty(db);
        Directory.CreateDirectory(BackupFolder);
        string backup = $"{BackupFolder}/{DateTime.Now:yyyyMMdd-HHmmss-fff}-before-delete-{monster.Data.id}.asset.bak";
        File.Copy(Path, backup);

        // Undo 한 번으로 되돌릴 수 있게 묶는다.
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Delete monster " + monster.Data.id);
        Undo.RegisterCompleteObjectUndo(db, "Remove monster reference");
        db.Remove(monster);
        Undo.DestroyObjectImmediate(monster);
        Undo.CollapseUndoOperations(group);
        EditorUtility.SetDirty(db);
        AssetDatabase.SaveAssetIfDirty(db);
        Debug.Log($"삭제 전 몬스터 DB 백업  {backup}");
    }
}
