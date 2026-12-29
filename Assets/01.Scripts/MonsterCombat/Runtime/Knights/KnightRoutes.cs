using System;
using System.Collections.Generic;
using System.Linq;
using Dungeon;

namespace OZGL4.Monsters.Knights
{
    // 지도에 진입 가능한 칸만 확정한다. 지도와 전투의 난수 스트림은 소비하지 않는다.
    internal static class KnightRoutes
    {
        internal const int Version = 1;
        internal static void Prepare(MapData map, IReadOnlyList<MapNode> choices)
        {
            if (map.KnightVersion != Version || choices.Count == 0) return;
            var history = map.Floors.SelectMany(row => row).Where(n => n.Visited && n.KnightStarted).ToArray();
            foreach (var node in choices)
            {
                if (node.KnightKey != 0 || node.Type is not (NodeType.Fight or NodeType.Elite or NodeType.Random)) continue;
                bool elite = node.Type == NodeType.Elite;
                var keys = KnightCatalog.MapKeys(node.Floor, elite ? MonsterGrade.Elite : MonsterGrade.Normal, 3);
                if (keys.Length == 0) continue;
                var last = history.LastOrDefault(n => (n.Type == NodeType.Elite) == elite);
                if (last == null && !elite && keys.Contains(61203)) { node.KnightKey = 61203; continue; }
                if (last != null && keys.Length > 1) keys = keys.Where(k => k != last.KnightKey).ToArray();
                Array.Sort(keys);
                int seed = unchecked((((map.Seed * 397 ^ RunMode.Loop) * 397 ^ node.Floor) * 397 ^ node.Lane) * 397
                    ^ (elite ? 37 : 0) ^ Version);
                node.KnightKey = keys[new Random(seed).Next(keys.Length)];
            }
        }
    }
}
