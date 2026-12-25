using System;
using System.Collections.Generic;
using Dungeon;

namespace GameLab.UI
{
    internal static class RoadMap
    {
        // 앞·뒤 구간은 각각 하나의 고정 전투에서 시작한다. 갈림길을 고르게 택하는 경로의 확률로 가중한다.
        internal static void Place(MapData map)
        {
            if (map.FloorCount != 15 || !map.Floors[6].TrueForAll(n => n.Type == NodeType.MidBoss)) return;
            foreach (var row in map.Floors)
                if (row.Exists(n => n.Visited)) return; // 이어하기
            var rng = new Random(map.Seed ^ 0x66d53);
            int chance = map.Floors[0].Count == 1 ? 80 : 67;
            Balance(map, 2, 5, rng.Next(100) < chance ? 2 : 1, rng);
            Balance(map, 9, 13, 2, rng);
        }

        internal static MapNode StampTarget(MapData data, MapNode here)
        {
            if (here.Floor < 9 || here.Floor > 11 || data.FloorCount < here.Floor + 2 ||
                here.Next.Count is < 1 or > 2 || !here.Next.TrueForAll(n => n.Type == NodeType.Fight && !n.Visited)) return null;
            var left = here.Next.Count == 1 || here.Next[0].Lane < here.Next[1].Lane ? here.Next[0] : here.Next[1];
            bool Service(MapNode n) => n.Type == NodeType.Rest || n.Type == NodeType.Shop;

            // 빈 왼쪽 칸에 길을 낼 수 있으면 기존 전투와 출구를 모두 살린다. 확정 전까지 지도에는 붙이지 않는다.
            var row = data.Floors[here.Floor];
            int lane = left.Lane - 1;
            if (lane >= 0 && Math.Abs(lane - here.Lane) <= 1 && !row.Exists(n => n.Lane == lane) &&
                !Crosses(data.Floors[here.Floor - 1], here.Lane, lane))
            {
                MapNode exit = null;
                foreach (var next in data.Floors[here.Floor + 1])
                {
                    if (Math.Abs(next.Lane - lane) > 1 || next.Visited || Service(next) ||
                        Crosses(row, lane, next.Lane)) continue;
                    if (exit == null || next.Lane == lane) exit = next;
                }
                if (exit != null)
                {
                    var branch = new MapNode { Floor = here.Floor + 1, Lane = lane, Type = NodeType.Fight };
                    branch.Next.Add(exit);
                    return branch;
                }
            }
            if (here.Next.Count != 2 || left.Next.Exists(Service)) return null;
            foreach (var parent in data.Floors[here.Floor - 1])
                if (parent.Next.Contains(left) && (Service(parent) || parent.Next.Exists(Service))) return null;
            return left;
        }

        static bool Crosses(List<MapNode> row, int from, int to)
        {
            foreach (var a in row)
                foreach (var b in a.Next)
                    if ((a.Lane - from) * (b.Lane - to) < 0) return true;
            return false;
        }

        internal static void Stamp(MapData map, MapNode here, MapNode target, NodeType kind)
        {
            if (!here.Next.Contains(target))
            {
                var row = map.Floors[here.Floor];
                row.Add(target);
                row.Sort((a, b) => a.Lane.CompareTo(b.Lane));
                here.Next.Insert(0, target);
            }
            target.Type = kind;
        }

        static int Count(int bits)
        {
            int n = 0;
            for (; bits != 0; bits &= bits - 1) n++;
            return n;
        }

        // 한 구간에서 두 번까지. 한 갈림길의 모든 선택지가 사건이 되는 배치를 피하고 연속 사건을 줄인다.
        static void Balance(MapData data, int from, int to, int target, Random rng)
        {
            var nodes = new List<MapNode>();
            for (int f = from; f <= to; f++)
                foreach (var node in data.Floors[f - 1])
                    if (node.Type is NodeType.Fight or NodeType.Random) nodes.Add(node);
            int n = nodes.Count;
            if (n == 0 || n > 30) return;
            int[] siblings = new int[n], adjacent = new int[n];
            for (int f = from - 1; f < to; f++)
            foreach (var parent in data.Floors[f - 1])
            {
                int mask = 0, p = nodes.IndexOf(parent);
                foreach (var child in parent.Next)
                {
                    int i = nodes.IndexOf(child);
                    if (i >= 0) mask |= 1 << i;
                }
                for (int i = 0; i < n; i++)
                {
                    if ((mask & (1 << i)) == 0) continue;
                    siblings[i] |= mask;
                    if (p < 0) continue;
                    adjacent[p] |= 1 << i;
                    adjacent[i] |= 1 << p;
                }
            }
            var paths = new List<(int bits, double weight)>();
            void Walk(List<MapNode> choices, int mask, double weight)
            {
                foreach (var node in choices)
                {
                    int i = nodes.IndexOf(node);
                    int bits = i < 0 ? mask : mask | (1 << i);
                    if (node.Floor < to) Walk(node.Next, bits, weight / choices.Count);
                    else paths.Add((bits, weight / choices.Count));
                }
            }
            Walk(data.Floors[from - 2], 0, 1);
            double best = double.MaxValue;
            int plan = 0;
            for (int trial = 0; trial < 5; trial++)
            {
                int mask = 0;
                for (int k = 0; k < n; k++)
                {
                    int pick = -1;
                    double peak = 0;
                    for (int i = 0; i < n; i++)
                    {
                        if (((siblings[i] | (1 << i)) & mask) != 0) continue;
                        double gain = 0;
                        foreach (var path in paths)
                        {
                            if ((path.bits & (1 << i)) == 0) continue;
                            int seen = Count(path.bits & mask);
                            if (seen >= 2) { gain = 0; break; }
                            double penalty = (adjacent[i] & mask & path.bits) != 0 ? .42 : 0;
                            gain += path.weight * (2 * (target - seen) - 1 - penalty);
                        }
                        gain *= .55 + rng.NextDouble();
                        if (gain > peak) { peak = gain; pick = i; }
                    }
                    if (pick < 0) break;
                    mask |= 1 << pick;
                }
                double score = 0;
                foreach (var path in paths)
                {
                    int bits = path.bits & mask, diff = target - Count(bits);
                    score += path.weight * diff * diff;
                    for (int i = 0; i < n; i++)
                        if ((bits & (1 << i)) != 0 && (adjacent[i] & bits) != 0)
                        { score += path.weight * .42; break; }
                }
                if (score < best) { best = score; plan = mask; }
            }
            for (int i = 0; i < n; i++)
                nodes[i].Type = (plan & (1 << i)) != 0 ? NodeType.Random : NodeType.Fight;
        }
    }
}
