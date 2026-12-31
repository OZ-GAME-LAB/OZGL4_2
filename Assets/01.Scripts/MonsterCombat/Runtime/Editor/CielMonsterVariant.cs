using System;
using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using OZGL4.Monsters;

public static class CielMonsterVariant
{
    const string Folder = "Assets/02.Prefabs/Monster/";
    const string Base = Folder+"Base/MonsterBase.prefab";
    const string Visual = Folder+"Boss/Boss_Ciel.prefab";
    const string Output = Folder+"Boss/Ciel_MidBoss.prefab";

    [MenuItem("Tools/Ciel/Create MidBoss Variant")]
    static void Create()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (File.Exists(Output) || AssetDatabase.LoadMainAssetAtPath(Output))
        {
            Selection.activeObject = AssetDatabase.LoadMainAssetAtPath(Output);
            Debug.LogWarning("Ciel_MidBoss already exists. No changes made.");
            return;
        }
        var scene=EditorSceneManager.NewPreviewScene();
        try
        {
            var original=AssetDatabase.LoadAssetAtPath<GameObject>(Base);
            var visual=AssetDatabase.LoadAssetAtPath<GameObject>(Visual);
            if (!original || !visual) throw new Exception("Check MonsterBase and Boss_Ciel paths.");
            var root=(GameObject)PrefabUtility.InstantiatePrefab(original,scene);
            var pivot=root.transform.Find("Visual/Model Pivot");
            if (!pivot) throw new Exception("Missing Visual/Model Pivot");
            root.name="Ciel_MidBoss";
            PrefabUtility.RecordPrefabInstancePropertyModifications(root);
            var actor=(GameObject)PrefabUtility.InstantiatePrefab(visual,scene);
            actor.transform.SetParent(pivot,false);
            actor.transform.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
            PrefabUtility.RecordPrefabInstancePropertyModifications(actor.transform);
            if (actor.GetComponentInChildren<CielQuarterViewDemo>(true) || !actor.GetComponent<CielCombatBridge>())
                throw new Exception("Use the combat visual prefab without QuarterViewDemo.");
            var anim=actor.GetComponentInChildren<Animator>(true);
            if (!anim || !anim.avatar || !anim.avatar.isHuman) throw new Exception("Missing Humanoid Animator");
            var unit = new SerializedObject(root.GetComponent<MonsterUnit>());
            unit.FindProperty("type").intValue=(int)OZGL4.Monsters.MonsterType.MidBoss;
            unit.FindProperty("isElite").boolValue=false;
            unit.FindProperty("maxHp").intValue=150;
            unit.FindProperty("attackDamage").intValue=12;
            unit.ApplyModifiedPropertiesWithoutUndo();

            var view = new SerializedObject(root.GetComponent<MonsterAppearance>());
            view.FindProperty("animator").objectReferenceValue=anim;
            view.FindProperty("facing").objectReferenceValue=pivot;
            view.FindProperty("directModel").boolValue=true;
            void SetClip(string key, AnimationClip clip)
            {
                if (!clip || !clip.humanMotion) throw new Exception("Missing Humanoid clip for "+key);
                view.FindProperty(key).objectReferenceValue=clip;
            }
            var reaction=new SerializedObject(actor.GetComponent<CielReactions>());
            var cast=new SerializedObject(actor.GetComponent<CielCastGesture>());
            SetClip("idle",LoadClip("Ciel/Animations/standing idle"));
            SetClip("move",LoadClip("DarkSorcerer_AnimSet/Animations/Humanoid/Inplace/walk_front_inplace"));
            SetClip("attack",cast.FindProperty("attackClip").objectReferenceValue as AnimationClip);
            SetClip("hit",reaction.FindProperty("hit").objectReferenceValue as AnimationClip);
            SetClip("death",reaction.FindProperty("death").objectReferenceValue as AnimationClip);
            view.ApplyModifiedPropertiesWithoutUndo();

            // Empty tables select the existing generic playback until Ciel timings are authored.
            var speed=root.GetComponent<MonsterSpeedProfile>();
            if (!speed) speed=root.AddComponent<MonsterSpeedProfile>();
            speed.attacks=Array.Empty<MonsterSpeedProfile.Motion>();
            speed.support=Array.Empty<MonsterSpeedProfile.Motion>();
            EditorUtility.SetDirty(speed);
            var asset=PrefabUtility.SaveAsPrefabAsset(root,Output,out bool ok);
            if (!ok || !asset || PrefabUtility.GetPrefabAssetType(asset)!=PrefabAssetType.Variant ||
                PrefabUtility.GetCorrespondingObjectFromSource(asset)!=original ||
                !asset.GetComponent<MonsterUnit>() || !asset.GetComponent<MonsterSpeedProfile>() ||
                !asset.GetComponent<MonsterAppearance>() || !asset.GetComponentInChildren<CielCombatBridge>(true))
                throw new Exception("Check saved variant at "+Output);
            var saved=new SerializedObject(asset.GetComponent<MonsterAppearance>());
            foreach(var key in new[]{"animator","facing","idle","move","attack","hit","death"})
                if(!saved.FindProperty(key).objectReferenceValue) throw new Exception("Check saved "+key);
            Selection.activeObject=asset;
            EditorGUIUtility.PingObject(asset);
            Debug.Log("Ciel_MidBoss verified | MonsterBase variant | "+Output,asset);
        }
        catch(Exception ex) { Debug.LogError("Ciel_MidBoss | "+ex.Message); }
        finally { EditorSceneManager.ClosePreviewScene(scene); }
    }

    static AnimationClip LoadClip(string relative)
    {
        foreach(var item in AssetDatabase.LoadAllAssetsAtPath("Assets/ThirdParty/Characters/"+relative+".fbx"))
            if(item is AnimationClip c && c.humanMotion && !c.name.StartsWith("__preview__")) return c;
        return null;
    }
}

