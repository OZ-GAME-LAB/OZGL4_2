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

        [Tooltip("층 사이 두 길마다 대각선 연결이 생길 확률. 0이면 직진만 (고정 연결)")]
        [Range(0f, 1f)] public float crossChance = 0.3f;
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

            for (int i = 0; i < map.FloorCount - 1; i++)
                Connect(map.Floors[i], map.Floors[i + 1], rules, rng);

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

        private static void Connect(List<MapNode> from, List<MapNode> to, MapRules rules, System.Random rng)
        {
            // 보스 층으로 들어가거나 보스 층에서 나올 때는 전부 연결
            if (from.Count == 1 || to.Count == 1)
            {
                foreach (var a in from)
                    foreach (var b in to)
                        a.Next.Add(b);
                return;
            }

            // 직진은 항상 → 모든 칸에 들어오는 길과 나가는 길이 최소 1개씩 보장
            for (int lane = 0; lane < LaneCount; lane++)
                from[lane].Next.Add(to[lane]);

            // 이웃한 두 길 사이마다 대각선을 최대 1개만, 방향은 랜덤 → 선이 X자로 엇갈리지 않음
            for (int gap = 0; gap < LaneCount - 1; gap++)
            {
                if (rng.NextDouble() >= rules.crossChance) continue;

                if (rng.Next(2) == 0) from[gap].Next.Add(to[gap + 1]);
                else from[gap + 1].Next.Add(to[gap]);
            }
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
