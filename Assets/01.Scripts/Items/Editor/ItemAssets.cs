using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

[CustomEditor(typeof(ItemData))]
internal sealed class ItemDataInspector : Editor
{
    public override VisualElement CreateInspectorGUI()
    {
        var root = new VisualElement();
        var record = serializedObject.FindProperty("data");
        var child = record.Copy();
        var end = record.GetEndProperty();
        if (!child.NextVisible(true)) return root;
        do
        {
            if (SerializedProperty.EqualContents(child, end)) break;
            if (child.name == "width" || child.name == "height" || child.name == "shape") continue;
            var field = new PropertyField(child.Copy());
            field.SetEnabled(child.name != nameof(ItemRecord.id));
            root.Add(field);
        } while (child.NextVisible(false));
        root.Add(new PropertyField(serializedObject.FindProperty("_attackStyle"))); // 11.22 신영준 수정 무기 분류
        root.Add(new ItemShapeEditor((ItemData)target, serializedObject));
        return root;
    }
}

internal static class ItemAssets
{
    public const string Path = "Assets/03.Data/ItemDatabase.asset";

    public static void Delete(ItemDatabase db, ItemData item)
    {
        if (!db || !item || !db.Items.Contains(item) || !AssetDatabase.IsSubAsset(item) ||
            AssetDatabase.GetAssetPath(db) != Path || AssetDatabase.GetAssetPath(item) != Path)
            throw new InvalidOperationException("이 DB에 속한 아이템만 삭제할 수 있습니다.");

        AssetDatabase.SaveAssetIfDirty(item);
        AssetDatabase.SaveAssetIfDirty(db);
        Directory.CreateDirectory(ItemDirectSync.BackupFolder);
        string backup = $"{ItemDirectSync.BackupFolder}/{DateTime.Now:yyyyMMdd-HHmmss-fff}-before-delete-{item.Data.id}.asset.bak";
        File.Copy(Path, backup);

        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Delete item " + item.Data.id);
        Undo.RegisterCompleteObjectUndo(db, "Remove item reference");
        db.Remove(item);
        Undo.DestroyObjectImmediate(item);
        Undo.CollapseUndoOperations(group);
        EditorUtility.SetDirty(db);
        AssetDatabase.SaveAssetIfDirty(db);
        Debug.Log($"삭제 전 DB 백업  {backup}");
    }

    /// <summary>
    /// 시트가 주 데이터이므로, 시트(keepIds)에 없는 ID 의 서브에셋을 Unity DB 에서 지운다.
    /// 지우기 전에 DB 파일을 Library/ItemSyncBackups 에 백업하고, Undo 한 번으로 되돌릴 수 있게 묶는다.
    /// 지운 개수를 돌려준다.
    /// </summary>
    public static int RemoveMissing(ICollection<int> keepIds)
    {
        var db = AssetDatabase.LoadAssetAtPath<ItemDatabase>(Path);
        if (!db) return 0;
        var targets = db.Items.Where(i => i && !keepIds.Contains(i.Data.id)).ToList();
        if (targets.Count == 0) return 0;

        // 1) 백업
        AssetDatabase.SaveAssetIfDirty(db);
        Directory.CreateDirectory(ItemDirectSync.BackupFolder);
        string backup = $"{ItemDirectSync.BackupFolder}/{DateTime.Now:yyyyMMdd-HHmmss-fff}-before-sync-delete.asset.bak";
        File.Copy(Path, backup);

        // 2) 목록에서 빼고 서브에셋 삭제 (Undo 한 묶음)
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Remove items missing from sheet");
        Undo.RegisterCompleteObjectUndo(db, "Remove item references");
        foreach (var item in targets)
        {
            Debug.Log($"시트에 없는 아이템 삭제  {item.Data.id} {item.Data.displayName}");
            db.Remove(item);
            Undo.DestroyObjectImmediate(item);
        }
        Undo.CollapseUndoOperations(group);
        EditorUtility.SetDirty(db);
        AssetDatabase.SaveAssetIfDirty(db);
        Debug.Log($"삭제 전 DB 백업  {backup}");
        return targets.Count;
    }

    public static ItemTable Read()
    {
        var db = AssetDatabase.LoadAssetAtPath<ItemDatabase>(Path);
        if (!db && File.Exists(Path)) throw new InvalidDataException(Path + " 파일 형식을 확인하세요.");
        if (!db) return ItemTable.Read(new[] { ItemTable.Header });
        var items = AssetDatabase.LoadAllAssetsAtPath(Path).OfType<ItemData>().ToArray();
        if (db && (db.Items.Count != items.Length || !new HashSet<ItemData>(db.Items).SetEquals(items)))
            throw new InvalidDataException("DB 목록과 Sub Asset이 일치하지 않습니다. 누락 또는 중복 참조를 확인하세요.");
        return ItemTable.Read(new[] { ItemTable.Header }.Concat(items.OrderBy(i => i.Data.id)
            .Select(i => ItemTable.Cells(i.Data, i.AttackStyle).Select(x => x?.ToString() ?? "").ToArray())));
    }

    public static void Apply(IEnumerable<ItemRecord> changes, ItemTable source = null)
    {
        var records = changes.ToArray();
        var db = AssetDatabase.LoadAssetAtPath<ItemDatabase>(Path);
        if (!db)
        {
            db = ScriptableObject.CreateInstance<ItemDatabase>();
            AssetDatabase.CreateAsset(db, Path);
        }
        foreach (var record in records)
        {
            var item = db.Find(record.id);
            if (!item)
            {
                item = ScriptableObject.CreateInstance<ItemData>();
                item.name = "Item_" + record.id;
                AssetDatabase.AddObjectToAsset(item, db);
                db.Add(item);
            }
            else Undo.RecordObject(item, "Update item");
            item.SetData(record, source?.Style(record.id));
            EditorUtility.SetDirty(item);
        }
        EditorUtility.SetDirty(db);
        AssetDatabase.SaveAssetIfDirty(db);
        AssetDatabase.ImportAsset(Path);
        var saved = Read();
        if (records.Any(r => !saved.Items.TryGetValue(r.id, out var actual) ||
            !saved.Cells(actual).SequenceEqual((source ?? saved).Cells(r))))
            throw new InvalidDataException("저장한 아이템을 다시 읽은 결과가 다릅니다. DB를 확인하세요.");
        Selection.activeObject = AssetDatabase.LoadAssetAtPath<ItemDatabase>(Path);
    }
}
