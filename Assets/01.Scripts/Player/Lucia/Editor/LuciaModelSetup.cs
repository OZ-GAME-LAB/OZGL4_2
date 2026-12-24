using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// 선택한 모델의 아바타와 물리 설정은 유지하고 전투용 프리팹과 검수 씬을 따로 만든다.
public static class LuciaModelSetup
{
    const string Template = "Assets/ThirdParty/Characters/Ready/Lucia/Lucia.prefab";
    const string Battle = "Assets/00.Scenes/Test/jeonchanwoo/LuciaBattle.unity";
    const string Menu = "Tools/Lucia/Create Battle Variant";

    [MenuItem(Menu, true)]
    static bool Available() => Selection.activeGameObject && EditorUtility.IsPersistent(Selection.activeGameObject)
        && !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling && !EditorApplication.isUpdating;

    [MenuItem(Menu)]
    static void CreateSelected()
    {
        var result = Prepare(Selection.activeGameObject, true);
        Debug.Log("Lucia • " + result);
    }

    static void Check(GameObject model)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isPlaying ||
            EditorApplication.isCompiling || EditorApplication.isUpdating || AnimationMode.InAnimationMode())
            throw new InvalidOperationException("Wait for the editor to finish playback or import.");
        if (!model || model.transform.parent || !EditorUtility.IsPersistent(model) ||
            !PrefabUtility.IsPartOfPrefabAsset(model) || model.GetComponent<LuciaMagic>() ||
            model.GetComponent<PlayerAnimation>() || model.GetComponent<PlayerAttackMotion>() || model.GetComponent<PlayerStatus>())
            throw new ArgumentException("Select the original Humanoid model prefab in the Project window.");
        var animator = model.GetComponent<Animator>();
        if (!animator || !animator.avatar || !animator.avatar.isValid || !animator.avatar.isHuman)
            throw new ArgumentException("A valid Humanoid Animator is required on the model root.");
        foreach (var t in model.GetComponentsInChildren<Transform>(true))
            if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject) != 0)
                throw new ArgumentException("Missing component on " + t.name + ". Check the model physics package.");
        foreach (var r in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            if (!r.sharedMesh || r.sharedMaterials.Any(m => !m || !m.shader || !m.shader.isSupported ||
                m.shader.name == "Hidden/InternalErrorShader" || ShaderUtil.ShaderHasError(m.shader)))
                throw new ArgumentException("Check mesh and URP materials on " + r.name);
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            var loaded = SceneManager.GetSceneAt(i);
            if (loaded.isDirty || loaded.path == Battle)
                throw new InvalidOperationException("Save open scenes and close LuciaBattle before creating a variant.");
        }
    }

    static T CopyChild<T>(T source, Transform root) where T : Component
    {
        if (!source) throw new InvalidOperationException("Missing equipment on Lucia.prefab");
        var child = Object.Instantiate(source.gameObject, root, false);
        child.name = source.name;
        return child.GetComponent<T>();
    }

    static void Link(Component component, params (string key, Object value)[] references)
    {
        using var fields = new SerializedObject(component);
        foreach (var (key, value) in references)
            fields.FindProperty(key).objectReferenceValue = value;
        fields.ApplyModifiedPropertiesWithoutUndo();
    }

    public static string Prepare(GameObject model, bool save)
    {
        Check(model);
        var template = AssetDatabase.LoadAssetAtPath<GameObject>(Template);
        var source = template ? template.GetComponent<LuciaMagic>() : null;
        if (!source || source.casts == null || source.casts.Length!=6 || !AssetDatabase.LoadAssetAtPath<SceneAsset>(Battle))
            throw new InvalidOperationException("Restore Lucia.prefab, LuciaBattle and the local FX assets first.");
        var old = SceneManager.GetActiveScene();
        var stage = EditorSceneManager.OpenScene(Battle, OpenSceneMode.Additive);
        try
        {
            SceneManager.SetActiveScene(stage);
            var test = stage.GetRootGameObjects().Select(o => o.GetComponent<LuciaMotionTest>()).Single(t => t);
            var previous = test.lucia;
            var hero = (GameObject)PrefabUtility.InstantiatePrefab(model, stage);
            hero.SetActive(true);
            hero.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var actor = hero.GetComponent<Animator>();
            actor.enabled = true;
            actor.applyRootMotion = false;
            actor.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            actor.runtimeAnimatorController = template.GetComponent<Animator>().runtimeAnimatorController;
            PrefabUtility.RecordPrefabInstancePropertyModifications(actor);
            actor.Rebind();
            Transform Bone(HumanBodyBones bone) => actor.GetBoneTransform(bone)
                ? actor.GetBoneTransform(bone) : throw new InvalidOperationException("Missing " + bone);
            var upper = Bone(HumanBodyBones.LeftUpperArm);
            var fore = Bone(HumanBodyBones.LeftLowerArm);
            var hand = Bone(HumanBodyBones.LeftHand);
            var reach = Vector3.Distance(upper.position, fore.position) + Vector3.Distance(fore.position, hand.position);
            if (!Bone(HumanBodyBones.RightHand) || reach < .25f || reach > .95f)
                throw new ArgumentException("Check the model unit scale and arm mapping.");
            var hp = hero.AddComponent<PlayerStatus>();
            var player = hero.AddComponent<PlayerAnimation>();
            var move = hero.AddComponent<PlayerAttackMotion>();
            EditorUtility.CopySerialized(template.GetComponent<PlayerStatus>(), hp);
            EditorUtility.CopySerialized(template.GetComponent<PlayerAnimation>(), player);
            EditorUtility.CopySerialized(template.GetComponent<PlayerAttackMotion>(), move);
            Link(player, ("_playerStatus", hp));
            Link(move, ("_moveRoot", hero.transform), ("_playerAnimation", player), ("_playerStatus", hp));
            var magic = hero.AddComponent<LuciaMagic>();
            magic.swordOffset=source.swordOffset;
            magic.arrowOffset=source.arrowOffset;
            magic.swordAngles=source.swordAngles;
            magic.bowAngles=source.bowAngles;
            magic.casts = source.casts.Select(fx=>CopyChild(fx,hero.transform)).ToArray();
            magic.hits = source.hits.Select(fx=>CopyChild(fx,hero.transform)).ToArray();
            magic.missiles = source.missiles.Select(fx=>CopyChild(fx,hero.transform)).ToArray();
            var travel=hero.AddComponent<LuciaMovement>();
            EditorUtility.CopySerialized(template.GetComponent<LuciaMovement>(),travel);
            magic.weaponScale = Mathf.Clamp(reach / .471f, .82f, 1.12f);
            using (var so = new SerializedObject(move))
            {
                so.FindProperty("_stopDistance").floatValue = 1.72f * magic.weaponScale;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            foreach (var light in previous.GetComponentsInChildren<Light>())
                if (light.name.StartsWith("Lucia |", StringComparison.Ordinal))
                    CopyChild(light, hero.transform);

            string details = $"reach={reach:F3} scale={magic.weaponScale:F3} avatar={actor.avatar.name}";
            string prefabPath = null, scenePath = null;
            if (save)
            {
                string stem = Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(model));
                prefabPath = AssetDatabase.GenerateUniqueAssetPath(Path.GetDirectoryName(Template).Replace('\\','/') + "/" + stem + "_Battle.prefab");
                scenePath = AssetDatabase.GenerateUniqueAssetPath(Path.GetDirectoryName(Battle).Replace('\\','/') + "/" + stem + "_Battle.unity");
                if (File.Exists(prefabPath) || File.Exists(scenePath) || File.Exists(prefabPath+".meta") || File.Exists(scenePath+".meta"))
                    throw new IOException("Variant path in use.");
                PrefabUtility.SaveAsPrefabAssetAndConnect(hero, prefabPath, InteractionMode.AutomatedAction, out bool ok);
                if (!ok) throw new IOException(prefabPath);
            }
            hero.transform.SetPositionAndRotation(previous.transform.position, previous.transform.rotation);
            travel.ground = test.floor;
            PrefabUtility.RecordPrefabInstancePropertyModifications(travel);
            magic.target = test.mark;
            test.lucia = magic;
            PrefabUtility.RecordPrefabInstancePropertyModifications(hero.transform);
            PrefabUtility.RecordPrefabInstancePropertyModifications(magic);
            Object.DestroyImmediate(previous.gameObject);
            if (save && !EditorSceneManager.SaveScene(stage, scenePath, true))
                throw new IOException(scenePath);
            actor.fireEvents = false;
            actor.Rebind();
            var clips = new[] { "Claw", "Moonbow", "Allure", "Sweep", "Volley", "Charm" };
            for (int i = 0; i < clips.Length; i++)
            {
                var ctrl = i < 3 ? actor.runtimeAnimatorController : test.second;
                var clip = ctrl.animationClips.First(c => c.name == clips[i]);
                clip.SampleAnimation(hero, clip.length * .38f);
                magic.Draw(i, .38f);
                if ((i==0 || i==1 || i==3) && !magic.casts[i].gameObject.activeSelf)
                    throw new InvalidOperationException("Binding failed for " + clips[i]);
            }
            return details + " • " + (save ? prefabPath + " • " + scenePath : "preview OK");
        }
        finally
        {
            foreach (var g in stage.GetRootGameObjects()) if (g.TryGetComponent<LuciaMovement>(out var movement))movement.ReleaseMaterials();
            SceneManager.SetActiveScene(old);
            EditorSceneManager.CloseScene(stage, true);
        }
    }
}
