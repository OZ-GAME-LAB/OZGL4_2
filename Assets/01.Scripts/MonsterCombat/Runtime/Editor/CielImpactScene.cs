using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class CielImpactScene
{
    const string Folder = "Assets/00.Scenes/Test/HanSeungBeom/";
    const string Source = Folder+"MidBossQuarterViewTest_HSB.unity";
    static AnimationClip Clip(string name)
    {
        foreach (var item in AssetDatabase.LoadAllAssetsAtPath("Assets/05.Animations/Player/Animations/Normal/"+name+".fbx"))
            if (item is AnimationClip c && !c.name.StartsWith("__preview__") && c.humanMotion) return c;
        return null;
    }

    [MenuItem("Tools/Ciel/Create Impact Test")]
    static void Create()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        var player = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02.Prefabs/Player/Player.prefab");
        var idle = Clip("SS_Idle");
        var hit = Clip("SS_Hit_R");
        if (!player || !idle || !hit || !AssetDatabase.LoadAssetAtPath<SceneAsset>(Source))
        {
            Debug.LogError("Check Player.prefab, SS_Idle, SS_Hit_R and "+Source);
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        string path = AssetDatabase.GenerateUniqueAssetPath(Folder+"CielImpactTest.unity");
        if (!AssetDatabase.CopyAsset(Source,path)) { Debug.LogError("Scene copy failed."); return; }
        var scene = EditorSceneManager.OpenScene(path);
        var first = Object.FindFirstObjectByType<CielFirstStitch>();
        var cam = Camera.main;
        if (!first || !cam || !first.GetComponent<CielPhaseTwo>() || !first.GetComponent<CielNeedleRain>()
            || !first.GetComponent<CielVerticalStitch>() || !first.GetComponent<CielFinalCut>())
        {
            Debug.LogError("Missing Ciel patterns or MainCamera in "+path);
            return;
        }
        foreach (var script in first.GetComponents<MonoBehaviour>())
        {
            if (!script || !script.GetType().Name.StartsWith("Ciel")) continue;
            var so = new SerializedObject(script);
            var prop = so.FindProperty("previewOnEnable");
            if (prop == null) continue;
            if (prop.propertyType==SerializedPropertyType.Boolean) prop.boolValue = false;
            if (prop.propertyType==SerializedPropertyType.Enum) prop.enumValueIndex = 0;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        var demo = first.GetComponent<CielQuarterViewDemo>();
        if (!demo) demo = first.gameObject.AddComponent<CielQuarterViewDemo>();
        demo.playerPrefab = player;
        demo.idle = idle;
        demo.hit = hit;
        demo.shot = cam;
        EditorUtility.SetDirty(demo);
        PrefabUtility.RecordPrefabInstancePropertyModifications(demo);
        EditorSceneManager.MarkSceneDirty(scene);
        if (EditorSceneManager.SaveScene(scene))
        {
            Selection.activeGameObject = first.gameObject;
            Debug.Log("Press Play in "+path);
        }
    }
}
