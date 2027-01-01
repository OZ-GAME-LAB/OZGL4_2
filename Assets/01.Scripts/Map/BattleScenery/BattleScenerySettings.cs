using GameLab.UI;
using OZGL4.Monsters;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GameLab.Scenery
{
    public sealed class BattleScenerySettings : ScriptableObject
    {
        public const string Folder = "BattleScenery/";
        public const string Resource = Folder + "Settings";
        public bool useScenery;
        internal static bool Enabled { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register()
        {
            // 도메인 재로드를 끈 에디터에서도 한 번만 구독한다.
            SceneManager.sceneLoaded -= Bind;
            var settings = Resources.Load<BattleScenerySettings>(Resource);
            Enabled = settings && settings.useScenery;
            if (Enabled) SceneManager.sceneLoaded += Bind;
        }

#if UNITY_EDITOR
        // 같은 전투를 원본 배경에서 재현할 때만 사용한다. 저장된 스위치는 바꾸지 않는다.
        public static void UseOriginalForCurrentPlay()
        {
            if (!Application.isPlaying) return;
            Enabled = false;
            SceneManager.sceneLoaded -= Bind;
            foreach (var binding in FindObjectsByType<BattleSceneryBinding>(
                         FindObjectsInactive.Include, FindObjectsSortMode.None))
                binding.RestoreOriginal();
        }
#endif

        static void Bind(Scene scene, LoadSceneMode mode)
        {
            var sessions = FindObjectsByType<RunSession>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var director in FindObjectsByType<BattleStageDirector>(
                         FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (director.gameObject.scene != scene || director.TryGetComponent<BattleSceneryBinding>(out _))
                    continue;
                if (!director.TryGetComponent<ChaTierView>(out var actors)) continue;
                var binding = director.gameObject.AddComponent<BattleSceneryBinding>();
                binding.actors = actors;
                binding.map.director = director;
                foreach (var session in sessions)
                {
                    if (!session.combat || session.combat.gameObject != director.gameObject) continue;
                    binding.map.route = session.map;
                    break;
                }
            }
        }
    }
}
