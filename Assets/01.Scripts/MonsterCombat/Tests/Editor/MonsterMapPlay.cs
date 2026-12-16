using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace OZGL4.MonsterTest.Editor
{
    [InitializeOnLoad]
    public static class MonsterMapPlay
    {
        const string Key = "OZGL4.MonsterTest.MapMotion";
        const string Path = "Assets/00.Scenes/Test/etc/TestScene/MapBattleTest.unity";

        static MonsterMapPlay()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredEditMode) SessionState.EraseBool(Key);
                if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Key, false)) return;
                SessionState.EraseBool(Key);
                if (SceneManager.GetActiveScene().path == Path)
                    new GameObject("Monster Motion Test").AddComponent<MonsterMapMotionTest>();
                else Debug.LogError("MapBattleTest 씬을 확인하세요.");
            };
        }

        [MenuItem("Tools/Monster/Map Battle Motion")]
        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (SceneManager.GetActiveScene().path != Path || SceneManager.sceneCount != 1)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                EditorSceneManager.OpenScene(Path);
            }
            SessionState.SetBool(Key, true);
            EditorApplication.EnterPlaymode();
        }
    }
}
