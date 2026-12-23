using System.Collections;
using GameLab.UI;
using UnityEngine;

namespace OZGL4.Growth
{
    /// <summary>
    /// 영구 강화를 게임에 연결한다. 씬의 빈 오브젝트에 직접 붙인 씬에서만 영구 강화와 아이템 잠금이 동작한다.
    /// 이 컴포넌트가 없는 씬은 강화가 없는 상태로 진행된다.
    /// 실게임 UI(UiShowcase + RunSession)가 있는 씬에 하나만 둔다.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("OZGL4/Growth Bootstrap")]
    public sealed class GrowthBootstrap : MonoBehaviour
    {
        // UI 준비를 기다리는 최대 프레임 수
        const int MaxWaitFrames = 120;

        GrowthCatalog catalog;
        GrowthLedger ledger;
        PlayerStatus player;

        // UI 와 플레이어가 준비되면 한 번 연결한다
        IEnumerator Start()
        {
            catalog = Resources.Load<GrowthCatalog>(GrowthCatalog.ResourceName);
            if (!catalog)
            {
                Debug.LogError("[Growth] GrowthCatalog 에셋을 찾지 못해 영구 강화를 연결하지 않습니다.", this);
                yield break;
            }

            for (int frame = 0; frame < MaxWaitFrames; frame++)
            {
                yield return null;
                var ui = FindFirstObjectByType<UiShowcase>(FindObjectsInactive.Include);
                if (!ui || !ui.root || !ui.root.popupLayer || !ui.Run || !ui.Run.player) continue;
                Connect(ui, ui.Run);
                yield break;
            }
            Debug.LogWarning("[Growth] 이 씬에서 게임 UI 를 찾지 못해 영구 강화를 연결하지 않습니다.", this);
        }

        // 씬을 떠나면 이번 판의 강화와 잠금이 다른 씬에 남지 않게 한다
        void OnDestroy()
        {
            if (ledger == null) return;
            if (player) player.StatusReset -= BeginRun;
            RunGrowth.Clear();
        }

        void Connect(UiShowcase ui, RunSession session)
        {
            // 두 개가 놓여 있으면 효과가 두 번 적용되므로 처음 것만 쓴다
            if (session.Unlocks is RunItemFilter)
            {
                Debug.LogWarning("[Growth] GrowthBootstrap 이 두 개 이상 있어 하나만 사용합니다.", this);
                return;
            }
#if UNITY_EDITOR
            // 예시 데이터로 강화 화면을 확인하는 씬은 그대로 둔다
            var sample = ui.root.popupLayer.GetComponentInChildren<MemoryLoom>(true);
            if (sample && sample.IsExample) return;
#endif
            // F1 연습 중에는 연습용 재봉실을 쓰므로 지갑을 매번 다시 확인한다
            ledger = new GrowthLedger(catalog, () => session && session.Threads != null
                ? session.Threads : ThreadWallet.Shared);

            // 강화 화면에는 구매할 수 있는 목록을, 상점과 전리품에는 이번 판의 해금 상태를 연결
            MemoryLoom.Bind(ui, catalog.screen, ledger);
            session.Unlocks = new RunItemFilter();
            session.ReadPreparation = ledger.ReadPreparation;

            // 새 판은 플레이어 상태 초기화로 시작하므로 그때 강화 효과를 적용
            player = session.player;
            player.StatusReset += BeginRun;
        }

        void BeginRun() => RunGrowth.Begin(ledger, catalog, player);
    }
}