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
            var field = new PropertyField(child.Copy());
            field.SetEnabled(child.name != nameof(ItemRecord.id));
            root.Add(field);
        } while (child.NextVisible(false));
        return root;
    }
}

internal static class ItemAssets
{
    public const string Path = "Assets/03.Data/ItemDatabase.asset";

    public static ItemTable Read()
    {
        var db = AssetDatabase.LoadAssetAtPath<ItemDatabase>(Path);
        if (!db && File.Exists(Path)) throw new InvalidDataException(Path + " 파일 형식을 확인하세요.");
        if (!db) return ItemTable.Read(new[] { ItemTable.Header });
        var items = AssetDatabase.LoadAllAssetsAtPath(Path).OfType<ItemData>().ToArray();
        if (db && (db.Items.Count != items.Length || !new HashSet<ItemData>(db.Items).SetEquals(items)))
            throw new InvalidDataException("DB 목록과 Sub Asset이 일치하지 않습니다. 누락 또는 중복 참조를 확인하세요.");
        return ItemTable.Read(new[] { ItemTable.Header }.Concat(items.OrderBy(i => i.Data.id)
            .Select(i => ItemTable.Cells(i.Data).Select(x => x?.ToString() ?? "").ToArray())));
    }

    public static void Apply(IEnumerable<ItemRecord> changes)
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
            item.SetData(record);
            EditorUtility.SetDirty(item);
        }
        EditorUtility.SetDirty(db);
        AssetDatabase.SaveAssetIfDirty(db);
        AssetDatabase.ImportAsset(Path);
        var saved = Read();
        if (records.Any(r => !saved.Items.TryGetValue(r.id, out var actual) || !actual.Equals(r)))
            throw new InvalidDataException("저장한 아이템을 다시 읽은 결과가 다릅니다. DB를 확인하세요.");
        Selection.activeObject = AssetDatabase.LoadAssetAtPath<ItemDatabase>(Path);
    }
}
