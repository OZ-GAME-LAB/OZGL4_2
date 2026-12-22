using System;
using System.Linq;

namespace Dungeon
{
    // 기존 길과 고정 방을 먼저 만든 뒤 무한 모드에서만 전투 종류를 배치한다.
    internal static class ChallengePaths
    {
        internal static void PlaceElites(MapData data, DataManager db)
        {
            if (!db) return;
            var groups = db.GetMonsterGroupsByGrade(MonsterGrade.Elite);
            var random = new Random(data.Seed ^ 0x451B);
            // 편성표의 중반·후반 구간마다 최대 한 번. 강제로 통과하는 외길은 제외한다.
            foreach (var range in groups.Select(g => (g.minRound, g.maxRound)).Distinct().OrderBy(g => g.minRound).ThenBy(g=>g.maxRound))
            {
                var choices = data.Floors.SelectMany(row => row).Where(n =>
                    n.Floor >= range.minRound && n.Floor <= range.maxRound &&
                    n.Floor > 1 && n.Floor < data.FloorCount && n.Type == NodeType.Fight &&
                    !data.Floors[n.Floor-1].Any(v=>v.Type==NodeType.Elite) &&
                    data.Floors[n.Floor-2].Where(parent => parent.Next.Contains(n)).All(parent =>
                        parent.Type != NodeType.MidBoss && parent.Next.Count > 1 &&
                        parent.Type != NodeType.Elite && !parent.Next.Any(o=>o.Type==NodeType.Elite)) &&
                    !n.Next.Any(next=>next.Type==NodeType.Elite)).ToList();
                if (choices.Count>0) choices[random.Next(choices.Count)].Type=NodeType.Elite;
            }
        }

        internal static void OfferArena(MapData data, MapNode boss)
        {
            if (boss?.Type != NodeType.MidBoss || boss.Next.Count == 0 ||
                boss.Next.Any(n=>n.Type == NodeType.Arena)) return;
            var choices = boss.Next.Where(n=>n.Type==NodeType.Fight).OrderBy(n=>n.Lane).ToArray();
            if (choices.Length==0) return;
            if (boss.Next.Count==1)
            {
                // 1갈래 시드에서도 원래 전투와 그 뒤의 목적지는 그대로 둔다.
                var original = choices[0];
                var branch = new MapNode { Type=NodeType.Arena, Floor=original.Floor,
                    Lane=original.Lane==0 ? 1 : original.Lane-1 };
                var shared = branch.Lane < original.Lane ? original.Next.OrderBy(n=>n.Lane).First() :
                    original.Next.OrderByDescending(n=>n.Lane).First();
                if (Math.Abs(shared.Lane-branch.Lane)>1) branch.Lane=shared.Lane;
                branch.Next.Add(shared);
                var row = data.Floors[original.Floor-1];
                row.Add(branch);
                row.Sort((a,b)=>a.Lane.CompareTo(b.Lane));
                boss.Next.Add(branch);
            }
            else choices[choices.Length/2].Type=NodeType.Arena;
        }
    }
}
