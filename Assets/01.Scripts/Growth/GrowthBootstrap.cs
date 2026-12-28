using System.Collections;
using GameLab.UI;
using UnityEngine;

namespace OZGL4.Growth
{
    /// <summary>
    /// 영구 강화를 게임에 연결한다. 씬의 빈 오브젝트에 직접 붙인 씬에서만 영구 강화와 아이템 잠금이 동작한다.
    /// 이 컴포넌트가 없는 씬은 강화가 없는 상태로 진행된다.
    /// 실게임 UI(UiShowcase + RunSession)가 있는 씬에 하나만 두고, Catalog 와 Ui 칸을 인스펙터에서 직접 할당한다.
    /// </summary>
    // 전찬우 · 모험 준비(100) 후 자동 복원(200) 전에 강화와 아이템 필터를 연결한다.
    [DefaultExecutionOrder(150)]
    [DisallowMultipleComponent]
    [AddComponentMenu("OZGL4/Growth Bootstrap")]
    public sealed class GrowthBootstrap : MonoBehaviour
    {
        // 플레이어 생성을 기다리는 최대 프레임 수
        const int MaxWaitFrames = 120;

        [Tooltip("강화 비용·효과와 해금 가격 데이터 (GrowthCatalog 에셋)")]
        [SerializeField] GrowthCatalog catalog;

        [Tooltip("이 씬의 게임 UI (UiShowcase 와 RunSession 이 붙은 Run UI 오브젝트)")]
        [SerializeField] UiShowcase ui;

        GrowthLedger ledger;
        PlayerStatus player;

        // 할당된 칸을 확인하고, 플레이어가 준비되면 한 번 연결한다
        IEnumerator Start()
        {
            if (!HasAllSlots()) yield break;

            // 플레이어는 플레이를 시작한 뒤 생성되어 RunSession 에 들어오므로 그때까지 기다린다
            for (int frame = 0; frame < MaxWaitFrames; frame++)
            {
                if (ui.root && ui.root.popupLayer && ui.Run && ui.Run.player)
                {
                    Connect(ui.Run);
                    yield break;
                }
                yield return null;
            }
            Debug.LogWarning("[Growth] Ui 칸의 게임 UI 에 RunSession 이나 플레이어가 준비되지 않아 영구 강화를 연결하지 않습니다.", this);
        }

        // 비어 있는 칸을 모두 콘솔에 알린다. 하나라도 비어 있으면 연결하지 않는다
        bool HasAllSlots()
        {
            if (!catalog) Debug.LogError("[Growth] Growth Bootstrap 의 Catalog 칸이 비어 있습니다. GrowthCatalog 에셋을 넣어 주세요.", this);
            else if (!catalog.screen) Debug.LogError("[Growth] GrowthCatalog 에셋의 Screen 칸이 비어 있습니다. PF_MemoryLoom 프리팹을 넣어 주세요.", catalog);
            if (!ui) Debug.LogError("[Growth] Growth Bootstrap 의 Ui 칸이 비어 있습니다. 씬의 Run UI 오브젝트를 넣어 주세요.", this);
            return catalog && catalog.screen && ui;
        }

        // 씬을 떠나면 이번 판의 강화와 잠금이 다른 씬에 남지 않게 한다
        void OnDestroy()
        {
            if (ledger == null) return;
            if (player) player.StatusReset -= BeginRun;
            RunGrowth.Clear();
        }

        void Connect(RunSession session)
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
            if(!session.IsPracticeRun)
                (session.Threads ?? ThreadWallet.Shared).PrepareItems(Dungeon.RunMode.StoryCleared,Dungeon.RunMode.BestLoop>0);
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
