using UnityEditor;
using UnityEngine.SceneManagement;
using UnityEditor.SceneManagement;

namespace OZGL4.MonsterTest.Editor
{
    [InitializeOnLoad]
    public static class MonsterDbPlay
    {
        static MonsterDbPlay()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredEditMode)
                    SessionState.EraseString(MonsterDbArena.Request);
            };
        }

        [MenuItem("Tools/Monster/DB Play/Normal")]
        public static void Normal() => Open("MonsterQuarterViewTest");

        [MenuItem("Tools/Monster/DB Play/Elite")]
        public static void Elite() => Open("EliteQuarterViewTest");

        [MenuItem("Tools/Monster/DB Play/Mid Boss")]
        public static void MidBoss() => Open("MidBossQuarterViewTest");

        [MenuItem("Tools/Monster/DB Play/Final Boss")]
        public static void FinalBoss() => Open("FinalBossQuarterViewTest");

        static void Open(string scene)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            string path = $"Assets/00.Scenes/Test/CHA/MonsterTestScene/{scene}.unity";
            if (SceneManager.GetActiveScene().path != path || SceneManager.sceneCount != 1)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                EditorSceneManager.OpenScene(path);
            }
            SessionState.SetString(MonsterDbArena.Request, path);
            EditorApplication.EnterPlaymode();
        }
    }
}
