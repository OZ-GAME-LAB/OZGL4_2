using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using OZGL4.Monsters;

public static class ConnectMonsterCatalog
{
    [MenuItem("Tools/Monster/Connect Active BuildScene")]
    public static void Connect()
    {
        var scene = SceneManager.GetActiveScene();
        if (EditorApplication.isPlayingOrWillChangePlaymode || scene.isDirty ||
            SceneManager.sceneCount != 1 || !scene.name.Contains("BuildScene"))
            throw new InvalidOperationException("저장된 BuildScene 하나만 편집 모드로 열어 주세요.");

        var roots = scene.GetRootGameObjects();
        T Only<T>() where T : Component =>
            roots.SelectMany(r => r.GetComponentsInChildren<T>(true)).Single();

        var demo = Only<BattleDemo>();
        var source = Only<MonsterSpawner>();
        var player = Only<PlayerStatus>().transform;
        var ground = roots.Single(r => r.name == "Plane").transform;
        var serialized = new SerializedObject(source);
        var catalog = serialized.FindProperty("prefabCatalog");
        if (catalog == null || catalog.objectReferenceValue is ChaGroupCatalog ||
            demo.GetComponent<ChaTierView>() || !player.GetComponentInChildren<Collider>(true))
            throw new InvalidOperationException("기존 연결 또는 Player Collider를 확인해 주세요.");

        MonsterPrefabCatalog Load(string key)
        {
            string path = "Assets/02.Prefabs/Monster/Catalog/" + key + ".asset";
            var asset = AssetDatabase.LoadAssetAtPath<MonsterPrefabCatalog>(path);
            if (!asset) throw new InvalidOperationException(path);
            return asset;
        }

        var first = Load("Tier1");
        var second = Load("Tier2");
        var third = Load("Tier3");
        var bosses = Load("Boss");
        if (!first.TryGetPrefab(21001, out var physical) ||
            !first.TryGetPrefab(21002, out var magic))
            throw new InvalidOperationException("Tier1 카탈로그를 확인해 주세요.");

        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        var map = ScriptableObject.CreateInstance<ChaGroupCatalog>();
        map.name = "CHA Group Catalog";
        Undo.RegisterCreatedObjectUndo(map, "Monster catalog");
        map.source = source;
        map.first = first;
        map.second = second;
        map.third = third;
        map.bosses = bosses;
        map.tierTwoStart = 5;
        map.tierThreeStart = 11;
        EditorUtility.SetDirty(map);
        catalog.objectReferenceValue = map;
        var fallback = serialized.FindProperty("prefabs");
        fallback.arraySize = 2;
        fallback.GetArrayElementAtIndex(0).objectReferenceValue = physical;
        fallback.GetArrayElementAtIndex(1).objectReferenceValue = magic;
        serialized.ApplyModifiedProperties();
        var view = Undo.AddComponent<ChaTierView>(demo.gameObject);
        Undo.RecordObject(view, "Monster view");
        view.player = player;
        view.ground = ground;
        EditorUtility.SetDirty(view);
        EditorSceneManager.MarkSceneDirty(scene);
        Undo.CollapseUndoOperations(group);
        Debug.Log("연결 완료. MonsterSpawn과 BattleDemo 확인 후 씬을 저장해 주세요.");
    }
}
