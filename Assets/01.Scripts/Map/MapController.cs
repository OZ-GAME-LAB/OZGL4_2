using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Dungeon
{
    /// <summary>
    /// 지도 진행 관리: 생성, 현재 위치, 지금 고를 수 있는 칸, 칸 선택.
    /// 화면은 이벤트만 구독해서 그린다 (MapView는 임시 화면).
    /// </summary>
    public class MapController : MonoBehaviour
    {
        [SerializeField] private MapRules rules = new MapRules();
        internal MapRules Rules => rules;

        [Tooltip("0이면 실행할 때마다 랜덤 시드")]
        [SerializeField] private int seed = 0;

        [SerializeField] private bool generateOnStart = true;
        [SerializeField] private bool logMap = true;

        public MapData Data { get; private set; }
        public MapNode Current { get; private set; }   // null = 아직 1층을 고르기 전
        public IReadOnlyList<MapNode> Available => available;
        // 2026-12-22 13:10 한승범 | 변경: "판이 끝났는지"로 쓰이므로, 무한 모드에서는 최종 보스를 이겨도 false (다음 회차로 이어짐)
        //                      UI(RunSession)가 이 값으로 결과 화면을 띄우기 때문에 UI 코드를 고치지 않아도 된다
        public bool IsFinalBossCleared => IsOnFinalBoss && !RunMode.Endless;

        /// <summary>2026-12-21 한승범 | 지금 칸이 최종 보스 칸인지 (무한 모드 상관없이)</summary>
        public bool IsOnFinalBoss => Current != null && Current.Type == NodeType.FinalBoss;

        // <summary>새 지도가 만들어짐 → 화면을 새로 그린다
        public event Action<MapData> MapGenerated;
        // 12/25 전찬우 · 첫 칸 진입 전 저장한 지도도 이어할 때 사건 위치를 유지. AI 검토 시 사용자에게 공유
        internal event Action<MapData> MapCreated;
        // <summary>고를 수 있는 칸이 바뀜 → 버튼 활성/비활성
        public event Action<IReadOnlyList<MapNode>> AvailableChanged;
        // 칸에 들어감 → RunFlow가 전투·휴식·이벤트를 연다
        public event Action<MapNode> NodeEntered;
        internal event Action<MapNode> NodeCompleted;

        private readonly List<MapNode> available = new List<MapNode>();

        private void Start()
        {
            if (generateOnStart) Generate(seed);
        }

        private int ResolveMidBossFloor()
        {
            // 편성표에 중간 보스가 한 층으로 고정돼 있을 때만 지도에 반영한다.
            var data = DataManager.Instance;
            if (data == null) return rules.midBossFloorNumber;

            var groups = data.GetMonsterGroupsByGrade(MonsterGrade.MidBoss);
            if (groups.Count == 0) return rules.midBossFloorNumber;

            int floor = groups[0].minRound;
            if (floor <= 1 || floor >= rules.floorCount) return rules.midBossFloorNumber;
            return groups.TrueForAll(g => g.minRound == floor && g.maxRound == floor)
                ? floor : rules.midBossFloorNumber;
        }

        public void Generate(int newSeed) => Generate(newSeed, false);

        internal void Generate(int newSeed, bool storyStart)
        {
            int useSeed = newSeed != 0 ? newSeed : Environment.TickCount;
            var previous = Data;
            bool nextLoop = RunMode.Endless && RunMode.Loop > 1 && IsOnFinalBoss && previous != null;
            Data = MapGenerator.Generate(useSeed, rules, ResolveMidBossFloor(), storyStart);
            Data.BackdropSeed = nextLoop ? previous.BackdropSeed : Data.Seed;
            if (nextLoop)
            {
                Data.BackdropCount = previous.BackdropCount;
                previous.BackdropVisits.CopyTo(Data.BackdropVisits, 0);
            }
            Current = null;

            Data.FishmanVersion = OZGL4.Monsters.FishmanRoutes.Version;
            Data.KnightVersion = OZGL4.Monsters.Knights.KnightRoutes.Version;
            MapCreated?.Invoke(Data);
            if (logMap) Debug.Log(ToText(Data));

            MapGenerated?.Invoke(Data);
            RefreshAvailable();
        }

        /// <summary>저장된 지도와 위치로 되돌리고, 이어진 다음 칸을 고를 수 있게 한다</summary>
        internal void RestoreRun(MapData data, MapNode current)
        {
            Data = data;
            Current = current;
            MapGenerated?.Invoke(Data);
            RefreshAvailable();
        }

        public bool CanSelect(MapNode node) => available.Contains(node);

        public bool Select(MapNode node)
        {
            if (!CanSelect(node)) return false;

            Current = node;
            node.Visited = true;

            // 칸 처리 중에는 다른 칸을 못 고르게 비워 둔다
            available.Clear();
            AvailableChanged?.Invoke(available);

            NodeEntered?.Invoke(node);
            return true;
        }

        //현재 칸(전투·휴식·이벤트)이 끝났을 때 호출 → 다음 층 칸을 고를 수 있게 됨
        public void CompleteCurrent()
        {
            if (Current != null && available.Count == 0) NodeCompleted?.Invoke(Current);
            RefreshAvailable();
        }

        private void RefreshAvailable()
        {
            available.Clear();
            if (Data == null) return;

            if (Current == null) available.AddRange(Data.Floors[0]);
            else available.AddRange(Current.Next);
            OZGL4.Monsters.Knights.KnightRoutes.Prepare(Data, available);
            OZGL4.Monsters.FishmanRoutes.Prepare(Data, available);

            AvailableChanged?.Invoke(available);
        }

        //콘솔 확인용: 위층부터 아래로 출력
        public static string ToText(MapData data)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"[지도] seed = {data.Seed}");
            for (int i = data.FloorCount - 1; i >= 0; i--)
            {
                sb.Append($"{i + 1,2}층 : ");
                foreach (var node in data.Floors[i])
                {
                    sb.Append($"[{node.Lane}:{node.Type}");
                    if (node.Next.Count > 0)
                    {
                        sb.Append(" →");
                        foreach (var n in node.Next) sb.Append($" {n.Lane}");
                    }
                    sb.Append("] ");
                }
                sb.AppendLine();
            }
            return sb.ToString();
        }
    }
}
