using System.Collections.Generic;
using Dungeon;
using UnityEngine;

namespace OZGL4.Monsters
{
    // 실제 편성, 개체 ID, 프리팹은 기존 EncounterSet 한 곳에서 관리한다.
    internal sealed class FishmanRoutes : ScriptableObject
    {
        internal const int Version = 1;
        [SerializeField] EncounterSet encounters;
        static FishmanRoutes routes;

        internal static EncounterSet Catalog
        {
            get
            {
                if (!routes) routes = Resources.Load<FishmanRoutes>(nameof(FishmanRoutes));
                return routes ? routes.encounters : null;
            }
        }

        static bool BattleRoom(MapNode node) =>
            node.Type is NodeType.Fight or NodeType.Elite or NodeType.Random;

        internal static void Prepare(MapData map, IReadOnlyList<MapNode> choices, int capacity = 3)
        {
            if (map.FishmanVersion != Version || choices.Count == 0) return;
            var catalog = Catalog;
            if (!catalog) return;

            // 방문하지 않은 갈림길과 전투가 아닌 무작위 사건은 이력을 소비하지 않는다.
            int normal = 0, elite = 0;
            foreach (var row in map.Floors)
            foreach (var prior in row)
            {
                if (!prior.Visited || !prior.FishmanStarted) continue;
                if (prior.Type == NodeType.Elite) elite = prior.FishmanKey;
                else normal = prior.FishmanKey;
            }

            foreach (var node in choices)
            {
                if (node.KnightKey != 0 || node.FishmanKey != 0 || !BattleRoom(node)) continue;
                bool isElite = node.Type == NodeType.Elite;
                var grade = isElite ? MonsterGrade.Elite : MonsterGrade.Normal;
                int previous = isElite ? elite : normal;
                var keys = catalog.CandidateKeys(node.Floor, grade, capacity, previous, previous == 0);
                if (keys.Length == 0) continue;
                int seed = unchecked((((map.Seed * 397 ^ RunMode.Loop) * 397 ^ node.Floor) * 397
                    ^ node.Lane) * 397 ^ (int)grade ^ Version);
                node.FishmanKey = keys[new System.Random(seed).Next(keys.Length)];
            }
        }

        internal static bool CanStart(MapNode node, MonsterGrade grade, int capacity, out EncounterSet catalog)
        {
            catalog = null;
            if (node.FishmanKey == 0 || !BattleRoom(node)) return false;
            catalog = Catalog;
            return catalog && catalog.TryGetFormation(node.FishmanKey, out var group)
                && catalog.CanSpawn(group, node.Floor, grade, capacity);
        }
    }
}
