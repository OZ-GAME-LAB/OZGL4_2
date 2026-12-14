using System;
using System.Collections.Generic;
using OZGL4.Monsters;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace OZGL4.MonsterTest.Editor
{
    public static class MonsterPrefabCatalogTests
    {
        private const string Path = "Assets/03.Data/Monster/MonsterPrefabCatalog.asset";

        [MenuItem("Tools/Monster/Verify Prefab Catalog")]
        public static void Run()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<MonsterPrefabCatalog>(Path);
            var db = AssetDatabase.LoadAssetAtPath<MonsterDatabase>("Assets/03.Data/MonsterDatabase.asset");
            Check(catalog, "Catalog missing");
            Check(db, "MonsterDatabase missing");
            var root = new GameObject("Catalog checks") { hideFlags = HideFlags.HideAndDontSave };
            root.SetActive(false);
            try
            {
                var unique = new HashSet<GameObject>();
                foreach (var data in db.Monsters)
                {
                    var record = data.Data;
                    if (record.grade != MonsterGrade.Normal && record.grade != MonsterGrade.Elite) continue;
                    Check(catalog.TryGetPrefab(record.id, out var prefab), $"Missing ID {record.id}");
                    Check(PrefabUtility.IsPartOfPrefabAsset(prefab) && unique.Add(prefab), prefab.name);
                    Check(catalog.TryGetPrefab(record.id, out var again) && again == prefab, "Repeated ID");
                    MonsterUnit Spawn(GameObject asset)
                    {
                        var unit = Object.Instantiate(asset, root.transform).GetComponent<MonsterUnit>();
                        Check(unit.TryInitialize(record.hp, record.attack), "Initialization");
                        Check(unit.MaxHp == record.hp && unit.AttackDamage == record.attack, "DB stats");
                        return unit;
                    }
                    var first = Spawn(prefab);
                    var second = Spawn(again);
                    Check(first.TakeDamage(1) == 1 && first.CurrentHp == record.hp - 1 &&
                          second.CurrentHp == record.hp, "Shared health");
                    Debug.Log($"[Catalog] {record.id} {prefab.name} HP {first.CurrentHp}/{second.CurrentHp}");
                }
                Check(unique.Count >= 6, "Expected all six monsters");
                Reject(catalog, int.MaxValue);
                CheckInvalidEntries(catalog);
                Debug.Log($"[Catalog] PASS {unique.Count} prefabs, repeated spawns and invalid entries");
            }
            finally { Object.DestroyImmediate(root); }
        }

        private static void CheckInvalidEntries(MonsterPrefabCatalog original)
        {
            var copy = Object.Instantiate(original);
            try
            {
                using var serialized = new SerializedObject(copy);
                var entries = serialized.FindProperty("entries");
                var first = entries.GetArrayElementAtIndex(0);
                int id = first.FindPropertyRelative("monsterId").intValue;
                var reference = first.FindPropertyRelative("prefab");
                var asset = (GameObject)reference.objectReferenceValue;
                var unit = asset.GetComponent<MonsterUnit>();
                bool wrongType = false, wrongGrade = false;
                for (int i = 1; i < entries.arraySize; i++)
                {
                    var other = (GameObject)entries.GetArrayElementAtIndex(i).FindPropertyRelative("prefab").objectReferenceValue;
                    var candidate = other.GetComponent<MonsterUnit>();
                    bool type = candidate.Type != unit.Type;
                    bool grade = candidate.IsElite != unit.IsElite;
                    if (type == grade) continue;
                    wrongType |= type;
                    wrongGrade |= grade;
                    reference.objectReferenceValue = other;
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                    Reject(copy, id);
                }
                Check(wrongType && wrongGrade, "Missing mismatch fixtures");
                reference.objectReferenceValue = null;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                Reject(copy, id);
                reference.objectReferenceValue = asset;
                first.FindPropertyRelative("monsterId").intValue = int.MaxValue;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                Reject(copy, id);
                Reject(copy, int.MaxValue);
                first.FindPropertyRelative("monsterId").intValue = id;
                entries.InsertArrayElementAtIndex(0);
                entries.GetArrayElementAtIndex(0).FindPropertyRelative("monsterId").intValue = id;
                entries.GetArrayElementAtIndex(0).FindPropertyRelative("prefab").objectReferenceValue = asset;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                Reject(copy, id);
            }
            finally { Object.DestroyImmediate(copy); }
        }

        private static void Reject(MonsterPrefabCatalog catalog, int id) =>
            Check(!catalog.TryGetPrefab(id, out var prefab) && prefab == null, $"Unexpected match {id}");

        private static void Check(bool success, string message)
        {
            if (!success) throw new InvalidOperationException("[Catalog] " + message);
        }
    }
}
