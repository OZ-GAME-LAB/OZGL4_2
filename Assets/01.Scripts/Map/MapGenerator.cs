using System;
using System.Collections.Generic;
using UnityEngine;

namespace Dungeon
{
    /// <summary>지도 생성 규칙 (슬레이 더 스파이어 방식). 인스펙터에서 조정한다.</summary>
    [Serializable]
    public class MapRules
    {
        [Header("층")]
        [Tooltip("전체 층 수. 마지막 층은 최종 보스")]
        [Min(2)] public int floorCount = 15;

        [Tooltip("몬스터 편성표에서 중간 보스 층을 정할 수 없을 때 쓸 층")]
        [Min(2)] public int midBossFloorNumber = 7;

        [Header("격자 (슬더슬: 7열, 길 6개)")]
        [Tooltip("가로 칸 수. 슬롯의 Lane 은 0 ~ (columns-1)")]
        [Range(3, 9)] public int columns = 7;

        [Tooltip("구간마다 아래에서 위로 그리는 길 수. 길끼리 겹치고 합쳐지면서 갈림길이 생긴다")]
        [Range(1, 8)] public int pathCount = 6;

        [Tooltip("보스 칸의 Lane (가운데). 보스 슬롯을 이 Lane 에 두어야 한다")]
        [Min(0)] public int bossLane = 3;

        [Header("칸 종류 비율 (고정 층 제외)")]
        [Tooltip("슬더슬 1막: 일반 전투 53% + 엘리트 8%. 엘리트가 생기기 전까지는 전투에 합쳐 둠")]
        [Min(0)] public float fightWeight = 61f;
        [Min(0)] public float randomWeight = 22f;
        [Min(0)] public float restWeight = 12f;
        [Min(0)] public float shopWeight = 5f;

        [Header("슬더슬 배치 규칙")]
        [Tooltip("휴식 칸이 나올 수 있는 가장 낮은 층 (슬더슬: 6층부터). 보스 직전 고정 휴식은 예외")]
        [Min(1)] public int minRestFloor = 6;
    }

    /// <summary>
    /// 시드로 지도를 만든다. 같은 시드 + 같은 규칙이면 항상 같은 지도.
    ///
    /// 구조 (슬레이 더 스파이어 방식)
    /// - 중간 보스 층, 마지막 층: 보스 1칸. 아래층 모든 칸이 보스로, 보스에서 위층 모든 칸으로 이어진다
    /// - 보스 사이 구간: columns 열 격자에 길 pathCount 개를 아래에서 위로 그린다.
    ///   한 층 올라갈 때마다 왼쪽 위 / 위 / 오른쪽 위 중 하나로 가고, 이미 있는 선과 X자로 엇갈리지 않는다.
    ///   길이 지나간 자리만 칸이 된다 (그래서 층마다 칸 수가 다르다)
    ///
    /// 칸 종류 규칙
    /// - 1층, 중간 보스 바로 위층: 전부 전투 (슬더슬의 막 시작)
    /// - 보스 바로 아래층: 전부 휴식 (슬더슬의 보스 직전 휴식)
    /// - 나머지는 비율대로 뽑되
    ///   · 휴식은 minRestFloor 층부터, 고정 휴식 층 바로 아래층에는 안 나옴
    ///   · 휴식·상점은 선으로 이어진 앞뒤 칸에 연속으로 안 나옴
    ///   · 한 칸에서 갈라지는 칸들끼리는 같은 특수 칸(랜덤·휴식·상점)이 겹치지 않음
    /// </summary>
    public static class MapGenerator
    {
        public static MapData Generate(int seed, MapRules rules, int? midBossFloor = null, bool storyStart = false)
        {
            // UnityEngine.Random은 전역 상태라 다른 코드가 호출하면 결과가 바뀐다 → System.Random 사용
            var rng = new System.Random(seed);
            var map = new MapData { Seed = seed };

            int floorCount = rules.floorCount;
            int columns = Mathf.Max(1, rules.columns);
            int bossLane = Mathf.Clamp(rules.bossLane, 0, columns - 1);

            // 층별 칸 (Lane → 칸)
            var floors = new Dictionary<int, MapNode>[floorCount + 1];
            for (int f = 1; f <= floorCount; f++) floors[f] = new Dictionary<int, MapNode>();

            MapNode GetOrCreate(int floor, int lane)
            {
                if (!floors[floor].TryGetValue(lane, out var node))
                {
                    node = new MapNode { Floor = floor, Lane = lane, Type = NodeType.Fight };
                    floors[floor][lane] = node;
                }
                return node;
            }

            // 1) 보스 층
            var bossFloors = new List<int>();
            int mid = midBossFloor ?? rules.midBossFloorNumber;
            if (mid > 1 && mid < floorCount)
                bossFloors.Add(mid);
            bossFloors.Add(floorCount);

            foreach (int b in bossFloors)
                GetOrCreate(b, bossLane).Type = b == floorCount ? NodeType.FinalBoss : NodeType.MidBoss;

            // 2) 보스 사이 구간마다 길 그리기
            int segmentStart = 1;
            foreach (int b in bossFloors)
            {
                int segmentEnd = b - 1;
                if (segmentEnd >= segmentStart)
                    DrawPaths(segmentStart, segmentEnd, columns, rules.pathCount, rng, floors, GetOrCreate, storyStart && segmentStart == 1);
                segmentStart = b + 1;
            }

            // 3) 보스 연결: 아래층 전부 → 보스 → 위층 전부
            foreach (int b in bossFloors)
            {
                MapNode boss = floors[b][bossLane];
                if (b - 1 >= 1)
                    foreach (var node in floors[b - 1].Values) AddEdge(node, boss);
                if (b + 1 <= floorCount)
                    foreach (var node in floors[b + 1].Values) AddEdge(boss, node);
            }

            // 4) 칸 종류 정하기
            AssignTypes(rules, bossFloors, floors, rng);

            // 5) MapData 로 옮기기 (층마다 Lane 순서)
            for (int f = 1; f <= floorCount; f++)
            {
                var list = new List<MapNode>(floors[f].Values);
                list.Sort((a, b) => a.Lane.CompareTo(b.Lane));
                map.Floors.Add(list);
            }

            return map;
        }

        // ───────────── 길 그리기 ─────────────

        private static void DrawPaths(int fromFloor, int toFloor, int columns, int pathCount, System.Random rng,
            Dictionary<int, MapNode>[] floors, Func<int, int, MapNode> getOrCreate, bool storyStart)
        {
            int firstStart = -1;
            var steps = new List<int>(3);

            for (int p = 0; p < pathCount; p++)
            {
                // 스토리만 중앙의 한 전투에서 출발해 2층에서 갈라진다.
                int lane = storyStart ? columns / 2 : rng.Next(columns);
                if (!storyStart && p == 1 && columns > 1)
                    while (lane == firstStart) lane = rng.Next(columns);
                if (p == 0) firstStart = lane;

                MapNode current = getOrCreate(fromFloor, lane);

                for (int f = fromFloor; f < toFloor; f++)
                {
                    steps.Clear();
                    for (int d = -1; d <= 1; d++)
                        if (lane + d >= 0 && lane + d < columns) steps.Add(d);
                    if (storyStart && f == 1)
                    {
                        int direction = steps[p % steps.Count];
                        steps.Clear();
                        steps.Add(direction);
                    }
                    else Shuffle(steps, rng);

                    int nextLane = lane;   // 직진은 절대 엇갈리지 않으므로 마지막 대안
                    foreach (int d in steps)
                    {
                        if (d != 0 && Crosses(floors, f, lane, lane + d)) continue;
                        nextLane = lane + d;
                        break;
                    }

                    MapNode next = getOrCreate(f + 1, nextLane);
                    AddEdge(current, next);
                    current = next;
                    lane = nextLane;
                }
            }
        }

        /// <summary>(f, lane) → (f+1, nextLane) 대각선이 이미 있는 반대 방향 대각선과 X자로 엇갈리는지</summary>
        private static bool Crosses(Dictionary<int, MapNode>[] floors, int f, int lane, int nextLane)
        {
            // 반대 대각선: (f, nextLane) → (f+1, lane)
            if (!floors[f].TryGetValue(nextLane, out var other)) return false;
            if (!floors[f + 1].TryGetValue(lane, out var target)) return false;
            return other.Next.Contains(target);
        }

        // ───────────── 칸 종류 ─────────────

        private static void AssignTypes(MapRules rules, List<int> bossFloors,
            Dictionary<int, MapNode>[] floors, System.Random rng)
        {
            int floorCount = rules.floorCount;

            var fixedRest = new HashSet<int>();
            var fixedFight = new HashSet<int> { 1 };
            foreach (int b in bossFloors)
            {
                if (b - 1 >= 1) fixedRest.Add(b - 1);
                if (b + 1 <= floorCount) fixedFight.Add(b + 1);
            }

            // 부모(나에게 들어오는 칸) 목록
            var parents = new Dictionary<MapNode, List<MapNode>>();
            for (int f = 1; f <= floorCount; f++)
                foreach (var node in floors[f].Values)
                    foreach (var child in node.Next)
                    {
                        if (!parents.TryGetValue(child, out var list))
                            parents[child] = list = new List<MapNode>();
                        list.Add(node);
                    }

            var assigned = new HashSet<MapNode>();
            var candidates = new List<(NodeType type, float weight)>(4);

            for (int f = 1; f <= floorCount; f++)
            {
                if (bossFloors.Contains(f)) continue;

                var lanes = new List<int>(floors[f].Keys);
                lanes.Sort();

                foreach (int lane in lanes)
                {
                    MapNode node = floors[f][lane];

                    if (fixedRest.Contains(f)) node.Type = NodeType.Rest;
                    else if (fixedFight.Contains(f)) node.Type = NodeType.Fight;
                    else
                    {
                        parents.TryGetValue(node, out var myParents);
                        candidates.Clear();
                        TryAdd(NodeType.Fight, rules.fightWeight);
                        TryAdd(NodeType.Random, rules.randomWeight);
                        TryAdd(NodeType.Rest, rules.restWeight);
                        TryAdd(NodeType.Shop, rules.shopWeight);
                        node.Type = candidates.Count > 0 ? PickWeighted(candidates, rng) : NodeType.Fight;

                        void TryAdd(NodeType type, float weight)
                        {
                            if (weight <= 0f) return;
                            if (type == NodeType.Rest && (f < rules.minRestFloor || fixedRest.Contains(f + 1))) return;
                            if ((type == NodeType.Rest || type == NodeType.Shop) && ParentHas(myParents, type)) return;
                            if (type != NodeType.Fight && SiblingHas(myParents, node, type, assigned)) return;
                            candidates.Add((type, weight));
                        }
                    }

                    assigned.Add(node);
                }
            }
        }

        private static bool ParentHas(List<MapNode> parents, NodeType type)
        {
            if (parents == null) return false;
            foreach (var p in parents) if (p.Type == type) return true;
            return false;
        }

        /// <summary>같은 부모에서 갈라진 다른 칸 중에 이미 같은 종류로 정해진 칸이 있는지</summary>
        private static bool SiblingHas(List<MapNode> parents, MapNode self, NodeType type, HashSet<MapNode> assigned)
        {
            if (parents == null) return false;
            foreach (var p in parents)
                foreach (var sibling in p.Next)
                    if (sibling != self && assigned.Contains(sibling) && sibling.Type == type) return true;
            return false;
        }

        private static NodeType PickWeighted(List<(NodeType type, float weight)> candidates, System.Random rng)
        {
            float total = 0f;
            foreach (var c in candidates) total += c.weight;

            double roll = rng.NextDouble() * total;
            foreach (var c in candidates)
            {
                if (roll < c.weight) return c.type;
                roll -= c.weight;
            }
            return candidates[candidates.Count - 1].type;
        }

        // ───────────── 도우미 ─────────────

        private static void AddEdge(MapNode from, MapNode to)
        {
            if (!from.Next.Contains(to)) from.Next.Add(to);
        }

        private static void Shuffle<T>(IList<T> list, System.Random rng)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }
    }
}