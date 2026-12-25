using Dungeon;
using UnityEngine;

namespace GameLab.UI
{
    // 이 컴포넌트를 끄고 Play하면 기존 지도 생성과 임시 사건으로 복귀한다.
    [DisallowMultipleComponent, DefaultExecutionOrder(-150)]
    public sealed class UnknownRoad : MonoBehaviour
    {
        public const string ScenePath = "Assets/00.Scenes/Test/jeonchanwoo/DEV_UIIntegration.unity";
        public RoadView prefab;
        RunSession run;
        RoadView view;
        internal bool Ready => isActiveAndEnabled && run && prefab;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        internal RoadKind practiceChoice;
#endif

        void OnEnable()
        {
            // 씬에 연결한 컴포넌트와 프리팹으로 본편과 검수 씬 모두 같은 사건을 사용한다.
            if (!prefab || !TryGetComponent(out run)) return;
            run.map.MapCreated += RoadMap.Place;
            run.rooms.TryRoadEvent = Enter;
        }

        void OnDisable()
        {
            if (!run) return;
            run.map.MapCreated -= RoadMap.Place;
            if (run.rooms.TryRoadEvent == Enter) run.rooms.TryRoadEvent = null;
        }

        bool Enter(MapNode node)
        {
            if (!run.isActiveAndEnabled) return false;
            if (!view) view = Instantiate(prefab, run.ui.root.screens, false);
            RoadKind choice = default;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (run.IsPracticeRun) choice = practiceChoice;
            practiceChoice = default;
#endif
            return run.BeginRoad(node, view, choice);
        }
    }

    public sealed partial class RunSession
    {
        internal bool BeginRoad(MapNode node, RoadView view, RoadKind choice)
        {
            var encounter = new RoadEncounter(map.Data, node, Bag, Endless && journal != null && Threads.Available, FindGear, choice);
            if (encounter.kind == 0) return false;
            // 보상 정리와 확장이 끝나기 전에는 경로와 자동 저장 모두 잠겨 있다.
            finishRoom = map.CompleteCurrent;
            ui.Park();
            view.Open(this, encounter, () => CollectRoad(encounter));
            return true;
        }

        internal Sprite RoadSymbol(NodeType kind)
        {
            var style = Root.style;
            if (kind == NodeType.Arena && style.arenaSeal) return style.arenaSeal;
            if (kind == NodeType.Elite && style.eliteSeal) return style.eliteSeal;
            return routes.symbols[(int)kind < routes.symbols.Length ? (int)kind : 0];
        }

        void CollectRoad(RoadEncounter encounter)
        {
            if (!encounter.done || encounter.node != map.Current || finishRoom == null || resolving) return;
            resolving = true;
            if (encounter.kind == RoadKind.Sign && encounter.newBranch) routes.RoadChanged();
            encounter.node.RoadEvent = (int)encounter.kind;
            Wallet.Deposit(encounter.gold);
            Level.AddExp(6);
            lootAudio.Play(Root, RunLootAudio.Cue.Purse);
            if (encounter.kind == RoadKind.Thread && CurrentJournal() &&
                journal.Floor(Floor, () => new ThreadGrant(ThreadSource.Event, 0, encounter.threads)))
                SaveThreads();

            if (!Bag.IsExpanding && encounter.drops.Count == 0) { Complete(); return; }
            ui.Show("bag");
            ui.inventory.OpenEncounter(false, () =>
            {
                if (encounter.drops.Count == 0) { Complete(); return; }
                if (!ui.inventory.OpenRewards(encounter.drops, encounter.drops.Count, _ => Complete()))
                    throw new System.InvalidOperationException("미지의 길 보상 아이콘과 아이템 연결을 확인하세요.");
            });

            void Complete()
            {
                if (!resolving || finishRoom == null) return;
                resolving = false;
                var leave = finishRoom;
                finishRoom = null;
                CheckBagAwards();
                AfterBagAwards(() => { leave(); ui.Show("map"); });
            }
        }
    }

    public sealed partial class RunMap
    {
        // 새 길이 기존 최외곽 열을 넘어가면 모든 경로의 간격을 다시 계산한다.
        internal void RoadChanged() => laidOut = null;
    }
}
