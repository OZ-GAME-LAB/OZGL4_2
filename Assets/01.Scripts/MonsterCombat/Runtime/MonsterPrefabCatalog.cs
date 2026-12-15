using System;
using UnityEngine;

namespace OZGL4.Monsters
{
    [CreateAssetMenu(menuName = "Monster/Prefab Catalog")]
    public sealed class MonsterPrefabCatalog : ScriptableObject
    {
        [Serializable]
        private struct Entry
        {
            [Min(1)] public int monsterId;
            public GameObject prefab;
        }

        [SerializeField] private MonsterDatabase database;
        [SerializeField] private Entry[] entries = Array.Empty<Entry>();

        // 같은 ID를 여러 번 조회해도 원본만 반환한다. 생성과 스탯 초기화는 호출자가 맡는다.
        public bool TryGetPrefab(int monsterId, out GameObject prefab)
        {
            prefab = null;
            if (monsterId <= 0 || !database || entries == null) return false;

            GameObject match = null;
            foreach (var entry in entries)
            {
                if (entry.monsterId != monsterId) continue;
                if (match || !entry.prefab) return false;
                match = entry.prefab;
            }

            if (!match || match.transform.parent || match.scene.IsValid() ||
                !match.TryGetComponent<MonsterUnit>(out var unit)) return false;

            MonsterData source = null;
            foreach (var monster in database.Monsters)
            {
                if (!monster || monster.Data.id != monsterId) continue;
                if (source) return false;
                source = monster;
            }

            if (!source || source.Data.grade != (unit.IsElite ? MonsterGrade.Elite : MonsterGrade.Normal) ||
                !Enum.IsDefined(typeof(MonsterType), unit.Type) ||
                source.Data.type != MonsterActionSource.DbType(unit.Type)) return false;

            prefab = match;
            return true;
        }
    }
}
