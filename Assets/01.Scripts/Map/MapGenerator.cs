using System;
using System.Collections.Generic;
using UnityEngine;

namespace Dungeon
{
    /// <summary>지도 생성 규칙. 인스펙터에서 조정한다.</summary>
    [Serializable]
    public class MapRules
    {
        [Tooltip("전체 층 수. 마지막 층은 최종 보스")]
        public int floorCount = 15;

        [Tooltip("중간 보스 층")]
        public int midBossFloor = 7;

        [Tooltip("휴식 · 상점 · 휴식으로 고정되는 층")]
        public int[] restShopFloors = { 6, 14 };

        // 2026-12-18 한승범 | 선이 적어 한 길로 쭉 가게 된다는 피드백 → 갈림길 보장 규칙 추가
        // (예전 crossChance 0.3 은 이름을 바꿔서 프리팹·씬에 남은 옛 값이 쓰이지 않게 함)
        [Tooltip("층 사이 이웃한 두 길마다 대각선(갈림길)이 생길 확률")]
        [Range(0f, 1f)] public float branchChance = 0.5f;

        [Tooltip("층 사이마다 최소 대각선 수 (0~2). 1이면 어느 층 사이든 갈림길이 하나는 있다")]
        [Range(0, 2)] public int minBranchesPerFloor = 1;

        [Tooltip("한 길이 갈림길 없이 직진만 할 수 있는 최대 층 수. 넘으면 그 길에서 갈라지는 선을 강제로 만든다. 0이면 끔")]
        [Min(0)] public int maxStraightFloors = 2;
    }

    /// <summary>
    /// 시드로 지도를 만든다. 같은 시드 + 같은 규칙이면 항상 같은 지도.
    /// - 일반 층 규칙: 전투 2 + 랜덤 1, 순서는 섞음
    /// - restShopFloors: 휴식 · 상점 · 휴식
    /// - midBossFloor, 마지막 층: 보스 1칸 (모든 길이 합쳐짐)
    /// </summary>
    public static class MapGenerator
    {
        public const int LaneCount = 3;
        public const int BossLane = 1;

        public static MapData Generate(int seed, MapRules rules)
        {
            // UnityEngine.Random은 전역 상태라 다른 코드가 호출하면 결과가 바뀐다 → System.Random 사용
            var rng = new System.Random(seed);
            var map = new MapData { Seed = seed };

            for (int floor = 1; floor <= rules.floorCount; floor++)
                map.Floors.Add(CreateFloor(floor, rules, rng));

            // 길마다 "갈림길 없이 직진한 층 수"를 센다 (보스 층에서 초기화)
            var straightCount = new int[LaneCount];
            for (int i = 0; i < map.FloorCount - 1; i++)
                Connect(map.Floors[i], map.Floors[i + 1], rules, rng, straightCount);

            return map;
        }

        private static List<MapNode> CreateFloor(int floor, MapRules rules, System.Random rng)
        {
            var nodes = new List<MapNode>();

            if (floor == rules.floorCount)
            {
                nodes.Add(new MapNode { Floor = floor, Lane = BossLane, Type = NodeType.FinalBoss });
                return nodes;
            }
            if (floor == rules.midBossFloor)
            {
                nodes.Add(new MapNode { Floor = floor, Lane = BossLane, Type = NodeType.MidBoss });
                return nodes;
            }

            NodeType[] types;
            if (Array.IndexOf(rules.restShopFloors, floor) >= 0)
            {
                types = new[] { NodeType.Rest, NodeType.Shop, NodeType.Rest };
            }
            else
            {
                types = new[] { NodeType.Fight, NodeType.Fight, NodeType.Random };
                Shuffle(types, rng);
            }

            // 리스트 인덱스 = 길 번호 (Connect에서 이 순서에 의존)
            for (int lane = 0; lane < LaneCount; lane++)
                nodes.Add(new MapNode { Floor = floor, Lane = lane, Type = types[lane] });

            return nodes;
        }

        // 이웃한 두 길(gap) 사이의 대각선 방향
        private enum Diagonal { None, Up, Down }   // Up: gap → gap+1, Down: gap+1 → gap

        private static void Connect(List<MapNode> from, List<MapNode> to, MapRules rules,
            System.Random rng, int[] straightCount)
        {
            // 보스 층으로 들어가거나 보스 층에서 나올 때는 전부 연결 (어느 길로든 갈 수 있으니 직진 횟수 초기화)
            if (from.Count == 1 || to.Count == 1)
            {
                foreach (var a in from)
                    foreach (var b in to)
                        a.Next.Add(b);
                Array.Clear(straightCount, 0, straightCount.Length);
                return;
            }

            // 직진은 항상 → 모든 칸에 들어오는 길과 나가는 길이 최소 1개씩 보장
            for (int lane = 0; lane < LaneCount; lane++)
                from[lane].Next.Add(to[lane]);

            // 이웃한 두 길 사이마다 대각선은 최대 1개 → 선이 X자로 엇갈리지 않음
            var gaps = new Diagonal[LaneCount - 1];

            // 1) 너무 오래 직진한 길은 갈라지는 선을 강제로 만든다
            if (rules.maxStraightFloors > 0)
            {
                bool Needs(int lane) => straightCount[lane] >= rules.maxStraightFloors;

                if (Needs(0)) gaps[0] = Diagonal.Up;                    // 왼쪽 길은 오른쪽으로만 갈라질 수 있다
                if (Needs(LaneCount - 1)) gaps[LaneCount - 2] = Diagonal.Down; // 오른쪽 길은 왼쪽으로만

                for (int lane = 1; lane < LaneCount - 1; lane++)       // 가운데 길: 비어 있는 쪽으로
                {
                    if (!Needs(lane)) continue;
                    bool leftFree = gaps[lane - 1] == Diagonal.None;
                    bool rightFree = gaps[lane] == Diagonal.None;
                    if (leftFree && (!rightFree || rng.Next(2) == 0)) gaps[lane - 1] = Diagonal.Down;
                    else if (rightFree) gaps[lane] = Diagonal.Up;
                }
            }

            // 2) 나머지 빈 자리는 확률로
            for (int gap = 0; gap < gaps.Length; gap++)
            {
                if (gaps[gap] != Diagonal.None) continue;
                if (rng.NextDouble() >= rules.branchChance) continue;
                gaps[gap] = rng.Next(2) == 0 ? Diagonal.Up : Diagonal.Down;
            }

            // 3) 최소 개수 보장
            int count = 0;
            foreach (var d in gaps) if (d != Diagonal.None) count++;
            while (count < Mathf.Min(rules.minBranchesPerFloor, gaps.Length))
            {
                int gap = rng.Next(gaps.Length);
                if (gaps[gap] != Diagonal.None) continue;
                gaps[gap] = rng.Next(2) == 0 ? Diagonal.Up : Diagonal.Down;
                count++;
            }

            // 4) 선 연결 + 길마다 직진 횟수 갱신
            var branched = new bool[LaneCount];
            for (int gap = 0; gap < gaps.Length; gap++)
            {
                if (gaps[gap] == Diagonal.Up)
                {
                    from[gap].Next.Add(to[gap + 1]);
                    branched[gap] = true;
                }
                else if (gaps[gap] == Diagonal.Down)
                {
                    from[gap + 1].Next.Add(to[gap]);
                    branched[gap + 1] = true;
                }
            }
            for (int lane = 0; lane < LaneCount; lane++)
                straightCount[lane] = branched[lane] ? 0 : straightCount[lane] + 1;
        }

        private static void Shuffle<T>(T[] array, System.Random rng)
        {
            for (int i = array.Length - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (array[i], array[j]) = (array[j], array[i]);
            }
        }
    }
}