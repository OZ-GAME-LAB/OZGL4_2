using System;
using System.Linq;
using UnityEngine;

namespace OZGL4.Monsters
{
    // 연결된 편성만 결정된 순환을 쓴다. 기존 층별 카탈로그와 시트는 건드리지 않는다.
    public sealed class EncounterSet : MonsterPrefabCatalog
    {
        public enum Move { Hit, Double, Stone, Taunt, Spike, Drain, Heal6, Spear }

        [Serializable]
        public sealed class Member
        {
            public int id;
            public GameObject prefab;
            public Move[] cycle;
        }

        [Serializable]
        public sealed class Formation
        {
            public string code;
            public int key;
            public MonsterGrade grade;
            public int[] slots, offsets, floors;
            public bool enabled;
        }

        [SerializeField] MonsterDatabase variants;
        [SerializeField] Member[] members;
        [SerializeField] Formation[] formations;
        [SerializeField] int thornDamage;

        internal MonsterDatabase Variants => variants;

        // 멀록 종족 안에서만 후보를 반환한다. 실제 지도 추첨과 난수는 호출 측이 관리한다.
        internal bool CanSpawn(Formation group, int floor, MonsterGrade grade, int capacity) =>
            group.enabled && group.grade == grade && group.floors.Contains(floor) &&
            group.slots.Length > 0 && group.slots.Length <= capacity &&
            group.slots.Length == group.offsets.Length && group.slots.All(id => TryGetPrefab(id, out _));

        public int[] CandidateKeys(int floor, MonsterGrade grade, int capacity,
            int previousKey = 0, bool firstVisit = false)
        {
            var pool = formations.Where(f => CanSpawn(f, floor, grade, capacity)).ToList();
            if (pool.Count > 1) pool.RemoveAll(f => f.key == previousKey);
            if (firstVisit && grade == MonsterGrade.Normal && pool.Find(f => f.code == "M02") is { } intro)
                return new[] { intro.key };
            return pool.Select(f => f.key).OrderBy(id => id).ToArray();
        }

        public bool TryGetFormation(int key, out Formation formation)
        {
            formation = Array.Find(formations, x => x.key == key);
            return formation != null;
        }

        public override bool TryGetPrefab(int monsterId, out GameObject prefab)
        {
            prefab = Array.Find(members, m => m.id == monsterId)?.prefab;
            var row = variants.Find(monsterId);
            return row && prefab && prefab.TryGetComponent<MonsterUnit>(out var unit)
                && row.Data.grade == unit.Grade && row.Data.type == MonsterActionSource.DbType(unit.Type);
        }

        internal sealed class Spawn
        {
            internal readonly GameObject Prefab;
            internal readonly MonsterRecord Record;
            internal readonly Move[] Cycle;
            internal readonly int Offset, Thorns;
            internal Spawn(Member member, MonsterRecord record, int offset, int thorns)
            {
                Prefab = member.prefab;
                Record = record;
                Cycle = member.cycle;
                Offset = offset;
                Thorns = thorns;
            }
        }

        internal Spawn[] Prepare(Formation group, DataManager data)
        {
            if (group.slots.Length is < 1 or > 4 || group.offsets.Length != group.slots.Length)
                throw new InvalidOperationException("잘못된 멀록 편성 " + group.code);
            return group.slots.Select((id, index) =>
            {
                var member = Array.Find(members, m => m.id == id);
                int offset = group.offsets[index];
                if (!TryGetPrefab(id, out var prefab) || member.cycle.Length == 0 ||
                    offset < 0 || offset >= member.cycle.Length || data.AllMonsters.Any(m => m && m.Data.id == id))
                    throw new InvalidOperationException($"편성 {group.code} 슬롯 {index} ID {id} 연결 오류");
                var row = variants.Find(id).Data;
                // 생성 전에 일반 DB의 행동 참조, 가중치와 프리팹을 검사한다.
                _ = new MonsterActionSource(row, prefab.GetComponent<MonsterUnit>(), data.TryGetMonsterAction);
                return new Spawn(member, row, offset, thornDamage);
            }).ToArray();
        }

#if UNITY_EDITOR
        public void Configure(MonsterDatabase db, Member[] roster, Formation[] groups, int thorns)
        {
            variants = db;
            members = roster;
            formations = groups;
            thornDamage = thorns;
        }
#endif
    }
}
