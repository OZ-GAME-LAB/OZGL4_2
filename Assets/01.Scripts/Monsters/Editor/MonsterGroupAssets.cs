using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// 무리 서브에셋 하나를 선택했을 때 보이는 Inspector.
/// ID 는 스포너가 참조하는 열쇠라서 읽기 전용으로 막고, 슬롯 몬스터 이름을 함께 보여 준다.
/// </summary>
[CustomEditor(typeof(MonsterGroupData))]
internal sealed class MonsterGroupDataInspector : Editor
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
            field.SetEnabled(child.name != nameof(MonsterGroupRecord.id));
            root.Add(field);
        } while (child.NextVisible(false));

        // 슬롯에 적힌 몬스터 ID 가 어떤 몬스터인지 보여 준다.
        var help = new HelpBox("", HelpBoxMessageType.Info);
        void UpdateHelp()
        {
            if (!target) return;
            var db = AssetDatabase.LoadAssetAtPath<MonsterDatabase>(MonsterAssets.Path);
            bool missing = false;
            var lines = ((MonsterGroupData)target).Data.MonsterIds.Select((id, i) =>
            {
                var monster = db ? db.Find(id) : null;
                if (!monster) { missing = true; return $"Point{i + 1}  {id}  (없는 몬스터 ID)"; }
                return $"Point{i + 1}  {id}  {monster.Data.displayName}";
            }).ToArray();
            help.text = lines.Length == 0 ? "slot1 에 몬스터 ID 를 넣으세요." : string.Join("\n", lines);
            help.messageType = missing || lines.Length == 0 ? HelpBoxMessageType.Warning : HelpBoxMessageType.Info;
        }
        root.Add(help);
        root.TrackSerializedObjectValue(serializedObject, _ => UpdateHelp());
        UpdateHelp();
        return root;
    }
}

/// <summary>
/// MonsterDatabase.asset 안의 무리 서브에셋(MonsterGroupData)을 읽고 쓰는 에디터 전용 도구.
/// MonsterAssets 와 같은 규칙: 같은 ID 는 같은 서브에셋을 수정해 참조를 지킨다.
/// </summary>
internal static class MonsterGroupAssets
{
    /// <summary>현재 DB 의 무리들을 표로 읽는다. DB 가 없으면 빈 표.</summary>
    public static MonsterGroupTable Read()
    {
        var db = AssetDatabase.LoadAssetAtPath<MonsterDatabase>(MonsterAssets.Path);
        if (!db && File.Exists(MonsterAssets.Path)) throw new InvalidDataException(MonsterAssets.Path + " 파일 형식을 확인하세요.");
        if (!db) return MonsterGroupTable.Read(new[] { MonsterGroupTable.Header });

        // DB 목록과 실제 서브에셋이 일치하는지 확인한다. (누락·중복 참조 방지)
        var groups = AssetDatabase.LoadAllAssetsAtPath(MonsterAssets.Path).OfType<MonsterGroupData>().ToArray();
        if (db.Groups.Count != groups.Length || !new HashSet<MonsterGroupData>(db.Groups).SetEquals(groups))
            throw new InvalidDataException("DB 의 무리 목록과 무리 Sub Asset 이 일치하지 않습니다. 누락 또는 중복 참조를 확인하세요.");

        // 서브에셋 값을 시트와 같은 문자열 형태로 바꿔 다시 검사한다.
        return MonsterGroupTable.Read(new[] { MonsterGroupTable.Header }.Concat(groups.OrderBy(g => g.Data.id)
            .Select(g => MonsterGroupTable.Cells(g.Data).Select(x => Convert.ToString(x, System.Globalization.CultureInfo.InvariantCulture) ?? "").ToArray())));
    }

    /// <summary>
    /// 현재 DB 의 무리들을 값 검사 없이 표로 읽는다. 시트 → Unity 동기화에서 Unity 쪽을 읽을 때 쓴다.
    /// 옛 형식이나 잘못된 값이 남아 있어도 시트 값으로 덮어쓸 수 있게 하기 위해서다.
    /// </summary>
    public static MonsterGroupTable ReadUnchecked()
    {
        var db = AssetDatabase.LoadAssetAtPath<MonsterDatabase>(MonsterAssets.Path);
        if (!db) return MonsterGroupTable.FromRecords(new MonsterGroupRecord[0]);
        return MonsterGroupTable.FromRecords(db.Groups.Where(x => x).Select(x => x.Data));
    }

    /// <summary>레코드들을 DB 에 반영한다. 없는 ID 는 서브에셋을 새로 만들고, 있는 ID 는 값만 바꾼다.</summary>
    public static void Apply(IEnumerable<MonsterGroupRecord> changes)
    {
        var records = changes.ToArray();
        var db = AssetDatabase.LoadAssetAtPath<MonsterDatabase>(MonsterAssets.Path);
        if (!db)
        {
            // 처음이면 DB 에셋부터 만든다.
            db = ScriptableObject.CreateInstance<MonsterDatabase>();
            AssetDatabase.CreateAsset(db, MonsterAssets.Path);
        }
        foreach (var record in records)
        {
            var group = db.FindGroup(record.id);
            if (!group)
            {
                group = ScriptableObject.CreateInstance<MonsterGroupData>();
                group.name = "Group_" + record.id;
                AssetDatabase.AddObjectToAsset(group, db);
                db.AddGroup(group);
            }
            else Undo.RecordObject(group, "Update monster group");
            group.SetData(record);
            EditorUtility.SetDirty(group);
        }
        EditorUtility.SetDirty(db);
        AssetDatabase.SaveAssetIfDirty(db);
        AssetDatabase.ImportAsset(MonsterAssets.Path);

        // 저장 후 다시 읽어서 값이 그대로 들어갔는지 확인한다.
        var saved = Read();
        if (records.Any(r => !saved.Groups.TryGetValue(r.id, out var actual) || MonsterGroupTable.Key(actual) != MonsterGroupTable.Key(r)))
            throw new InvalidDataException("저장한 무리를 다시 읽은 결과가 다릅니다. DB 를 확인하세요.");
    }

    /// <summary>
    /// 시트가 주 데이터이므로, 시트(keepIds)에 없는 ID 의 무리 서브에셋을 Unity DB 에서 지운다.
    /// 지우기 전에 DB 파일을 Library/MonsterSyncBackups 에 백업하고, Undo 한 번으로 되돌릴 수 있게 묶는다.
    /// 지운 개수를 돌려준다.
    /// </summary>
    public static int RemoveMissing(ICollection<int> keepIds)
    {
        var db = AssetDatabase.LoadAssetAtPath<MonsterDatabase>(MonsterAssets.Path);
        if (!db) return 0;
        var targets = db.Groups.Where(g => g && !keepIds.Contains(g.Data.id)).ToList();
        if (targets.Count == 0) return 0;

        // 1) 백업
        AssetDatabase.SaveAssetIfDirty(db);
        Directory.CreateDirectory(MonsterAssets.BackupFolder);
        string backup = $"{MonsterAssets.BackupFolder}/{DateTime.Now:yyyyMMdd-HHmmss-fff}-before-group-delete.asset.bak";
        File.Copy(MonsterAssets.Path, backup);

        // 2) 목록에서 빼고 서브에셋 삭제 (Undo 한 묶음)
        Undo.IncrementCurrentGroup();
        int undoGroup = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Remove monster groups missing from sheet");
        Undo.RegisterCompleteObjectUndo(db, "Remove monster group references");
        foreach (var group in targets)
        {
            Debug.Log($"시트에 없는 몬스터 무리 삭제  {group.Data.id} {group.Data.displayName}");
            db.RemoveGroup(group);
            Undo.DestroyObjectImmediate(group);
        }
        Undo.CollapseUndoOperations(undoGroup);
        EditorUtility.SetDirty(db);
        AssetDatabase.SaveAssetIfDirty(db);
        Debug.Log($"삭제 전 몬스터 DB 백업  {backup}");
        return targets.Count;
    }
}
