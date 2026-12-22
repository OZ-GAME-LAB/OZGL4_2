using System.Collections.Generic;
using UnityEngine;

namespace Dungeon
{
    // 2026-12-21 한승범 | 추가: 지도 규칙 검사기 + 통계. 자동 테스트와 맵 미리보기 창이 같이 쓴다.
    /// <summary>
    /// MapGenerator 가 만든 지도가 규칙을 지키는지 검사한다.
    /// 문제가 없으면 빈 목록을 돌려준다. 게임 실행 중에는 쓰지 않는다 (에디터 툴·테스트용).
    ///
    /// 검사 항목
    /// - 층 수, 층마다 칸이 있는지, Lane 범위·중복
    /// - 보스: 최종 보스 1칸(마지막 층), 중간 보스 0~1칸, 보스 층은 칸이 1개, 가운데 Lane
    /// - 선: 바로 위층으로만, 일반 칸끼리는 한 칸 옆까지만, X자로 엇갈리지 않음
    /// - 막다른 칸(다음 칸 없음), 갈 수 없는 칸(들어오는 선 없음)
    /// - 고정 층: 보스 바로 아래층 = 전부 휴식, 1층·중간 보스 바로 위층 = 전부 전투
    /// - 휴식은 minRestFloor 층부터 (고정 휴식 층 제외)
    /// - 휴식·상점이 선으로 이어진 앞뒤 칸에 연속으로 나오지 않음
    /// - 한 칸에서 갈라지는 칸들끼리 같은 특수 칸(랜덤·휴식·상점)이 겹치지 않음 (고정 층 제외)
    /// </summary>
    public static class MapValidator
    {
        public static List<string> Validate(MapData map, MapRules rules) => Validate(map, rules, null);

        /// <param name="badNodes">문제가 있는 칸을 모을 목록 (미리보기 창에서 빨간 테두리로 표시). 필요 없으면 null</param>
        public static List<string> Validate(MapData map, MapRules rules, HashSet<MapNode> badNodes)
        {
            var problems = new List<string>();
            if (map == null) { problems.Add("지도가 없음"); return problems; }
            if (rules == null) { problems.Add("규칙이 없음"); return problems; }

            int floorCount = rules.floorCount;
            int columns = Mathf.Max(1, rules.columns);
            int bossLane = Mathf.Clamp(rules.bossLane, 0, columns - 1);

            void Bad(string message, MapNode node = null)
            {
                problems.Add(message);
                if (node != null && badNodes != null) badNodes.Add(node);
            }

            if (map.FloorCount != floorCount)
            {
                Bad($"층 수가 다름: 지도 {map.FloorCount}층, 규칙 {floorCount}층");
                return problems;   // 층 수가 다르면 아래 검사는 의미가 없다
            }

            // ── 1) 층·칸·보스 모양 ──
            var bossFloors = new HashSet<int>();
            int finalCount = 0, midCount = 0;

            for (int f = 1; f <= floorCount; f++)
            {
                var floor = map.Floors[f - 1];
                if (floor.Count == 0) Bad($"{f}층에 칸이 없음");

                var lanes = new HashSet<int>();
                foreach (var node in floor)
                {
                    if (node.Floor != f) Bad($"{Describe(node)}: {f}층 목록에 들어 있음", node);
                    if (node.Lane < 0 || node.Lane >= columns) Bad($"{Describe(node)}: Lane 범위(0~{columns - 1}) 밖", node);
                    if (!lanes.Add(node.Lane)) Bad($"{Describe(node)}: 같은 층에 같은 Lane 칸이 둘", node);

                    if (!IsBoss(node)) continue;
                    bossFloors.Add(f);
                    if (node.Type == NodeType.FinalBoss)
                    {
                        finalCount++;
                        if (f != floorCount) Bad($"{Describe(node)}: 최종 보스가 마지막 층이 아님", node);
                    }
                    else midCount++;

                    if (node.Lane != bossLane) Bad($"{Describe(node)}: 보스 Lane 이 {bossLane} 이 아님", node);
                    if (floor.Count != 1) Bad($"{f}층: 보스 층인데 칸이 {floor.Count}개", node);
                }
            }
            if (finalCount != 1) Bad($"최종 보스가 {finalCount}칸 (1칸이어야 함)");
            if (midCount > 1) Bad($"중간 보스가 {midCount}칸 (0~1칸이어야 함)");

            // ── 2) 선 ──
            var parents = new Dictionary<MapNode, List<MapNode>>();
            for (int f = 1; f <= floorCount; f++)
            {
                var plain = new List<(MapNode from, MapNode to)>();   // 보스와 상관없는 선 (엇갈림 검사용)

                foreach (var node in map.Floors[f - 1])
                {
                    foreach (var child in node.Next)
                    {
                        if (!parents.TryGetValue(child, out var list)) parents[child] = list = new List<MapNode>();
                        list.Add(node);

                        if (child.Floor != node.Floor + 1)
                            Bad($"{Describe(node)} → {Describe(child)}: 바로 위층이 아닌 칸으로 이어짐", node);

                        if (IsBoss(node) || IsBoss(child)) continue;
                        if (Mathf.Abs(child.Lane - node.Lane) > 1)
                            Bad($"{Describe(node)} → {Describe(child)}: 두 칸 이상 옆으로 이어짐", node);
                        plain.Add((node, child));
                    }

                    if (f < floorCount && node.Next.Count == 0) Bad($"{Describe(node)}: 다음 칸이 없음 (막다른 길)", node);
                }

                // X자 엇갈림: 아래는 a가 왼쪽인데 위는 a가 오른쪽
                for (int i = 0; i < plain.Count; i++)
                    for (int j = 0; j < plain.Count; j++)
                    {
                        var a = plain[i];
                        var b = plain[j];
                        if (a.from.Lane < b.from.Lane && a.to.Lane > b.to.Lane)
                            Bad($"{Describe(a.from)} → {Describe(a.to)} 선과 {Describe(b.from)} → {Describe(b.to)} 선이 엇갈림", a.from);
                    }
            }

            for (int f = 2; f <= floorCount; f++)
                foreach (var node in map.Floors[f - 1])
                    if (!parents.ContainsKey(node)) Bad($"{Describe(node)}: 들어오는 선이 없음 (갈 수 없는 칸)", node);

            // ── 3) 칸 종류 ──
            // MapGenerator 와 같은 우선순위: 보스 바로 아래층(휴식)이 1층·보스 바로 위층(전투)보다 먼저
            var fixedRest = new HashSet<int>();
            var fixedFight = new HashSet<int> { 1 };
            foreach (int b in bossFloors)
            {
                if (b - 1 >= 1) fixedRest.Add(b - 1);
                if (b + 1 <= floorCount) fixedFight.Add(b + 1);
            }
            bool IsFixed(int f) => bossFloors.Contains(f) || fixedRest.Contains(f) || fixedFight.Contains(f);

            for (int f = 1; f <= floorCount; f++)
            {
                if (bossFloors.Contains(f)) continue;
                foreach (var node in map.Floors[f - 1])
                {
                    if (fixedRest.Contains(f))
                    {
                        if (node.Type != NodeType.Rest) Bad($"{Describe(node)}: 보스 바로 아래층은 전부 휴식이어야 함", node);
                    }
                    else if (fixedFight.Contains(f))
                    {
                        // 12/22 전찬우 · 중간 보스 다음 갈림길의 연속 전투도 전투 칸. AI 검토 시 사용자에게 공유
                        // if (node.Type != NodeType.Fight) Bad($"{Describe(node)}: 이 층은 전부 전투여야 함", node);
                        if (node.Type != NodeType.Fight && !(node.Type == NodeType.Arena && bossFloors.Contains(f-1)))
                            Bad($"{Describe(node)}: 이 층은 전부 전투여야 함", node);
                    }
                    else if (node.Type == NodeType.Rest && f < rules.minRestFloor)
                        Bad($"{Describe(node)}: 휴식은 {rules.minRestFloor}층부터", node);
                }
            }

            for (int f = 1; f <= floorCount; f++)
                foreach (var node in map.Floors[f - 1])
                {
                    // 휴식·상점 연속
                    foreach (var child in node.Next)
                        if (child.Type == node.Type && (node.Type == NodeType.Rest || node.Type == NodeType.Shop))
                            Bad($"{Describe(node)} → {Describe(child)}: {TypeName(node.Type)} 연속", child);

                    // 갈라지는 칸끼리 같은 특수 칸
                    var seen = new Dictionary<NodeType, MapNode>();
                    foreach (var child in node.Next)
                    {
                        if (IsFixed(child.Floor) || child.Type == NodeType.Fight) continue;
                        if (seen.TryGetValue(child.Type, out var other))
                            Bad($"{Describe(node)} 에서 갈라지는 {Describe(other)}, {Describe(child)}: 같은 특수 칸", child);
                        else seen[child.Type] = child;
                    }
                }

            return problems;
        }

        // ───────────── 통계 ─────────────

        public struct Stats
        {
            public int NodeCount;
            /// <summary>NodeType 순서대로 칸 수</summary>
            public int[] TypeCounts;
            /// <summary>갈림길 후보: 보스 칸·보스 바로 아래층 칸을 뺀 칸 (이 칸들은 갈림길이 정해져 있다)</summary>
            public int BranchCandidates;
            /// <summary>갈림길 후보 중 다음 칸이 2개 이상인 칸</summary>
            public int BranchNodes;
            /// <summary>1층에서 최종 보스까지 서로 다른 경로 수</summary>
            public long PathCount;

            public float BranchRate => BranchCandidates == 0 ? 0f : (float)BranchNodes / BranchCandidates;
        }

        public static Stats Collect(MapData map)
        {
            var stats = new Stats { TypeCounts = new int[System.Enum.GetValues(typeof(NodeType)).Length] };
            if (map == null || map.FloorCount == 0) return stats;

            var ways = new Dictionary<MapNode, long>();
            foreach (var node in map.Floors[0]) ways[node] = 1;

            for (int f = 1; f <= map.FloorCount; f++)
            {
                foreach (var node in map.Floors[f - 1])
                {
                    stats.NodeCount++;
                    int t = (int)node.Type;
                    if (t >= 0 && t < stats.TypeCounts.Length) stats.TypeCounts[t]++;

                    bool fixedBranch = IsBoss(node) || node.Next.Exists(IsBoss);
                    if (!fixedBranch)
                    {
                        stats.BranchCandidates++;
                        if (node.Next.Count >= 2) stats.BranchNodes++;
                    }

                    ways.TryGetValue(node, out long w);
                    foreach (var child in node.Next)
                    {
                        ways.TryGetValue(child, out long c);
                        ways[child] = c + w;
                    }
                    if (f == map.FloorCount) stats.PathCount += w;
                }
            }
            return stats;
        }

        // ───────────── 도우미 ─────────────

        public static bool IsBoss(MapNode node) => node.Type == NodeType.MidBoss || node.Type == NodeType.FinalBoss;

        public static string Describe(MapNode node) => $"{node.Floor}층 {node.Lane}열({TypeName(node.Type)})";

        public static string TypeName(NodeType type)
        {
            switch (type)
            {
                case NodeType.Fight: return "전투";
                case NodeType.Random: return "랜덤";
                case NodeType.Rest: return "휴식";
                case NodeType.Shop: return "상점";
                case NodeType.MidBoss: return "중간 보스";
                // 12/22 전찬우 · 새 전투 칸을 지도 검사 결과에 표기. AI 검토 시 사용자에게 공유
                case NodeType.Arena: return "투기장";
                case NodeType.Elite: return "엘리트 전투";
                case NodeType.FinalBoss: return "최종 보스";
                default: return type.ToString();
            }
        }
    }
}
