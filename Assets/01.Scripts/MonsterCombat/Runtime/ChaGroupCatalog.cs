using UnityEngine;

namespace OZGL4.Monsters
{
    // 복제 씬에 내장해 해당 스포너의 현재 편성만 읽는다.
    public sealed class ChaGroupCatalog : MonsterPrefabCatalog
    {
        public MonsterSpawner source;
        public MonsterPrefabCatalog first, second, third, bosses;
        public int tierTwoStart, tierThreeStart;

        MonsterPrefabCatalog Tier(int round) =>
            round >= tierThreeStart ? third : round >= tierTwoStart ? second : first;

        public override bool TryGetPrefab(int monsterId, out GameObject prefab)
        {
            prefab = null;
            if (bosses && bosses.TryGetPrefab(monsterId, out prefab)) return true;
            if (!source) return false;
            if (source.CurrentGroupId == 0)
                return first && first.TryGetPrefab(monsterId, out prefab);
            if (!DataManager.Instance ||
                !DataManager.Instance.TryGetMonsterGroup(source.CurrentGroupId, out var group)) return false;
            var catalog = Tier(group.minRound);
            if (!catalog || catalog != Tier(group.maxRound))
            {
                Debug.LogError($"그룹 {group.id}의 티어 범위를 확인하세요.", source);
                return false;
            }
            return catalog.TryGetPrefab(monsterId, out prefab);
        }
    }
}
