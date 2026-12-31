using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using System.IO;

public static class CielBossPrefabBuilder
{
    const string PathName = "Assets/02.Prefabs/Monster/Boss/Boss_Ciel.prefab";

    [MenuItem("Tools/Ciel/Create Boss Prefab")]
    static void Build()
    {
        var source = Selection.activeGameObject;
        if (EditorApplication.isPlayingOrWillChangePlaymode || !source ||
            EditorUtility.IsPersistent(source) || !source.scene.IsValid() ||
            !source.GetComponent<CielQuarterViewDemo>() || !source.GetComponent<CielCombatBridge>())
        {
            EditorUtility.DisplayDialog("Ciel", "Play 종료 후 CielImpactTest의 Hierarchy에서 Ciel 루트를 선택하세요.", "확인");
            return;
        }
        if (File.Exists(PathName) || AssetDatabase.LoadMainAssetAtPath(PathName))
        {
            Selection.activeObject = AssetDatabase.LoadMainAssetAtPath(PathName);
            EditorUtility.DisplayDialog("Ciel","Boss_Ciel.prefab이 이미 있어 덮어쓰지 않았습니다.","확인");
            return;
        }
        var preview = EditorSceneManager.NewPreviewScene();
        try
        {
            var copy = (GameObject)Object.Instantiate(source,preview);
            copy.name = "Boss_Ciel";
            copy.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
            foreach (var demo in copy.GetComponentsInChildren<CielQuarterViewDemo>(true))
                Object.DestroyImmediate(demo);
            foreach (var script in copy.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (!script) throw new System.Exception("Missing Script");
                if (!script.GetType().Name.StartsWith("Ciel")) continue;
                var so = new SerializedObject(script);
                var auto = so.FindProperty("previewOnEnable");
                if (auto != null)
                {
                    if (auto.propertyType == SerializedPropertyType.Boolean) auto.boolValue=false;
                    else if (auto.propertyType == SerializedPropertyType.Enum) auto.enumValueIndex=0;
                }
                if (script is CielEntrance) so.FindProperty("playOnEnable").boolValue=false;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            Check(copy);
            var asset = PrefabUtility.SaveAsPrefabAsset(copy,PathName,out bool ok);
            if (!ok || !asset) throw new System.Exception("프리팹 저장 실패");
            Check(asset);
            Selection.activeObject=asset;
            EditorGUIUtility.PingObject(asset);
            Debug.Log("Ciel prefab verified | "+PathName,asset);
        }
        catch (System.Exception e) { Debug.LogError("Ciel prefab | "+e.Message,source); }
        finally { EditorSceneManager.ClosePreviewScene(preview); }
    }

    static void Check(GameObject root)
    {
        if (!root.activeSelf || root.GetComponentInChildren<CielQuarterViewDemo>(true))
            throw new System.Exception("비활성 루트 또는 남아 있는 Demo");
        foreach (var type in new System.Type[] {
            typeof(CielEntrance), typeof(CielPhaseTwo), typeof(CielCastGesture),
            typeof(CielFirstStitch), typeof(CielNeedleRain), typeof(CielVerticalStitch),
            typeof(CielFinalCut), typeof(CielReactions), typeof(CielCombatBridge), typeof(CielImpactFeedback) })
            if (!(root.GetComponent(type) is MonoBehaviour component) || !component.enabled)
                throw new System.Exception(type.Name+" 확인 필요");
        if (!root.GetComponentInChildren<CielWeaveMotion>(true) ||
            !root.GetComponentInChildren<CielMagicThread>(true) ||
            !root.GetComponentInChildren<CielWingMotion>(true) ||
            !root.GetComponentInChildren<CielNeedleHover>(true))
            throw new System.Exception("시엘 자식 오브젝트 확인 필요");
        Verify(root.GetComponent<CielImpactFeedback>(), "unspool silk curse sweep gust voidCast shroud dagger arrowHit chainHit heavyHit blade");
        Verify(root.GetComponent<CielReactions>(), "hit down rise death");
        Verify(root.GetComponent<CielCastGesture>(), "attackClip");
        Verify(root.GetComponent<CielNeedleRain>(), "areaClip");
        Verify(root.GetComponent<CielVerticalStitch>(), "castClip");
        Verify(root.GetComponent<CielFinalCut>(), "castClip");
        Verify(root.GetComponentInChildren<CielWeaveMotion>(true), "oneHand twoHands");
    }

    static void Verify(MonoBehaviour component,string fields)
    {
        var so=new SerializedObject(component);
        foreach(var field in fields.Split(' '))
            if (!so.FindProperty(field).objectReferenceValue)
                throw new System.Exception(component.GetType().Name+" / "+field+" 연결 필요");
    }
}

