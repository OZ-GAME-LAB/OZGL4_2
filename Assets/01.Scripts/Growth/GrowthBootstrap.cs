using System.Collections;
using GameLab.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace OZGL4.Growth
{
    /// <summary>
    /// 영구 강화를 게임에 연결한다. 씬에 배치하지 않아도 게임을 시작하면 자동으로 만들어진다.
    /// 실게임 UI(UiShowcase + RunSession)가 있는 씬에서만 동작한다.
    /// </summary>
    internal sealed class GrowthBootstrap : MonoBehaviour
    {
        // UI 준비를 기다리는 최대 프레임 수
        const int MaxWaitFrames = 120;

        GrowthCatalog catalog;
        RunSession connected;
        Coroutine waiting;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Create()
        {
            var data = Resources.Load<GrowthCatalog>(GrowthCatalog.ResourceName);
            if (!data)
            {
                Debug.LogError("[Growth] GrowthCatalog 에셋을 찾지 못해 영구 강화를 연결하지 않습니다.");
                return;
            }
            var host = new GameObject("[Growth]");
            DontDestroyOnLoad(host);
            var bootstrap = host.AddComponent<GrowthBootstrap>();
            bootstrap.catalog = data;
            bootstrap.Restart();
            SceneManager.sceneLoaded += bootstrap.SceneLoaded;
        }

        void OnDestroy() => SceneManager.sceneLoaded -= SceneLoaded;

        void SceneLoaded(Scene scene, LoadSceneMode mode) => Restart();

        void Restart()
        {
            if (waiting != null) StopCoroutine(waiting);
            waiting = StartCoroutine(Connect());
        }

        // UI 와 플레이어가 준비되면 한 번 연결한다
        IEnumerator Connect()
        {
            for (int frame = 0; frame < MaxWaitFrames; frame++)
            {
                yield return null;
                var ui = FindFirstObjectByType<UiShowcase>(FindObjectsInactive.Include);
                if (!ui) yield break;
                if (!ui.root || !ui.root.popupLayer || !ui.Run || !ui.Run.player) continue;
                if (connected != ui.Run) Connect(ui, ui.Run);
                yield break;
            }
        }

        void Connect(UiShowcase ui, RunSession session)
        {
            connected = session;
#if UNITY_EDITOR
            // 예시 데이터로 강화 화면을 확인하는 씬은 그대로 둔다
            var sample = ui.root.popupLayer.GetComponentInChildren<MemoryLoom>(true);
            if (sample && sample.IsExample) return;
#endif
            // F1 연습 중에는 연습용 재봉실을 쓰므로 지갑을 매번 다시 확인한다
            var ledger = new GrowthLedger(catalog, () => session && session.Threads != null
                ? session.Threads : ThreadWallet.Shared);

            // 강화 화면에는 구매할 수 있는 목록을, 상점과 전리품에는 이번 판의 해금 상태를 연결
            MemoryLoom.Bind(ui, catalog.screen, ledger);
            session.Unlocks = new RunItemFilter();
            session.ReadPreparation = ledger.ReadPreparation;

            // 새 판은 플레이어 상태 초기화로 시작하므로 그때 강화 효과를 적용
            PlayerStatus player = session.player;
            player.StatusReset += () => RunGrowth.Begin(ledger, catalog, player);
        }
    }
}