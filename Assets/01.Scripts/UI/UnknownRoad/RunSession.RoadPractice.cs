#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Linq;
using Dungeon;

namespace GameLab.UI
{
    public sealed partial class RunSession
    {
        OZGL4.Save.RunSaveData roadReturn;

        void ReturnFromRoad()
        {
            if (roadReturn == null) return;
            ToTitle();
            Root.ResetView();
            if (ContinueRun(roadReturn)) roadReturn = null;
        }

        void TestRoad(UnknownRoad road, RoadKind choice)
        {
            if (!road.Ready) return;
            if (Route == "map" && !PracticeRun)
            {
                var saved = CaptureRun();
                if (!CanRestore(saved))
                {
                    notice = "지금은 원래 모험을 보관할 수 없어요.";
                    ShowTools();
                    return;
                }
                roadReturn = saved;
            }
            else if (Route == "title") roadReturn = null;
            Practice();
            if (!BeginAdventure(true, default))
            {
                notice = "연습 지도를 열 수 없어요.";
                if (roadReturn != null) ReturnFromRoad();
                return;
            }
            Wallet.Deposit(30);
            MapNode candidate = null;
            int seed = System.Environment.TickCount;
            // 실제 생성·정예 배치를 거친 칸에서만 연습한다. 매번 새 판이므로 이전 사건이나 지갑을 물려받지 않는다.
            for (int i = 0; i < 48 && candidate == null; i++)
            {
                map.Generate(unchecked(seed+i));
                foreach (var row in map.Data.Floors)
                foreach (var node in row)
                {
                    if (node.Type != NodeType.Random) continue;
                    if (choice == RoadKind.Bern && !KnightRoad(node)) continue;
                    if (choice == RoadKind.Sign && RoadMap.StampTarget(map.Data, node) == null) continue;
                    if (candidate == null || choice == RoadKind.Sign && node.Next.Count == 1) candidate = node;
                }
            }
            if (candidate == null)
            {
                notice = "연습할 갈림길을 찾지 못했어요. 다시 시도해 주세요.";
                return;
            }
            var data = map.Data;
            MapNode start = candidate;
            while (start.Floor > 1)
            {
                start = data.Floors[start.Floor - 2].First(parent => parent.Next.Contains(start));
                start.Visited = true;
            }
            var from = data.Floors[candidate.Floor - 2].First(n => n.Visited);
            // 이어하기와 같이 이미 배치한 정예와 경로를 유지한다.
            Progress.Active = false;
            try { map.RestoreRun(data, from); }
            finally { Progress.Active = true; }
            road.practiceChoice = choice;
            try { map.Select(candidate); }
            finally { road.practiceChoice = default; }
        }
    }
}
#endif
