using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using OZGL4.Monsters;

public static class CielUnitTrialMenu
{
    const string Folder="Assets/00.Scenes/Test/HanSeungBeom/";
    const string Source=Folder+"CielImpactTest.unity";
    [MenuItem("Tools/Ciel/Create Unit Trial")]
    static void Create()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode) return;
        var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02.Prefabs/Monster/Boss/Ciel_MidBoss.prefab");
        if(!prefab || !prefab.GetComponent<MonsterUnit>() || !prefab.GetComponent<MonsterSpeedProfile>() ||
           !prefab.GetComponent<MonsterAppearance>() || !prefab.GetComponentInChildren<CielCombatBridge>(true))
        { Debug.LogError("Check Ciel_MidBoss prefab"); return; }
        if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        string path=AssetDatabase.GenerateUniqueAssetPath(Folder+"CielUnitTrial.unity");
        if(!AssetDatabase.CopyAsset(Source,path)) { Debug.LogError("Check "+Source); return; }
        var scene=EditorSceneManager.OpenScene(path);
        var demo=Object.FindFirstObjectByType<CielQuarterViewDemo>();
        if(!demo || !demo.shot || !demo.idle || !demo.hit || !demo.playerPrefab || demo.shot.transform.IsChildOf(demo.transform))
        { Debug.LogError("Check CielQuarterViewDemo references"); return; }
        var camera=demo.shot;
        var trial=camera.gameObject.AddComponent<CielUnitTrial>();
        trial.playerPrefab=demo.playerPrefab;
        trial.idle=demo.idle;
        trial.hit=demo.hit;
        trial.bossPosition=demo.bossPosition;
        trial.playerPosition=demo.playerPosition;
        var actor=(GameObject)PrefabUtility.InstantiatePrefab(prefab,scene);
        actor.transform.SetPositionAndRotation(trial.bossPosition,Quaternion.LookRotation(trial.playerPosition-trial.bossPosition));
        PrefabUtility.RecordPrefabInstancePropertyModifications(actor.transform);
        trial.unit=actor.GetComponent<MonsterUnit>();
        demo.gameObject.SetActive(false);
        PrefabUtility.RecordPrefabInstancePropertyModifications(demo.gameObject);
        if(!Object.FindFirstObjectByType<AudioListener>()) camera.gameObject.AddComponent<AudioListener>();
        EditorUtility.SetDirty(trial);
        EditorSceneManager.MarkSceneDirty(scene);
        if(EditorSceneManager.SaveScene(scene))
        {
            Selection.activeGameObject=actor;
            Debug.Log("Ciel unit trial ready | "+path);
        }
    }
}
