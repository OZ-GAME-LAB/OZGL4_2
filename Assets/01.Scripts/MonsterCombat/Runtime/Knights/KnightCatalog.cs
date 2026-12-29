using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OZGL4.Monsters.Knights
{
    public sealed class KnightCatalog : MonsterPrefabCatalog
    {
        [SerializeField] GameObject[] roles = Array.Empty<GameObject>();
        public int Count => roles?.Length ?? 0;

        public override bool TryGetPrefab(int monsterId, out GameObject prefab)
        {
            prefab = null;
            if (Count != KnightRoster.All.Count) return false;
            var spec = KnightRoster.All.FirstOrDefault(x => x.Id == monsterId);
            if (spec == null) return false;
            GameObject match = null;
            foreach (var go in roles)
            {
                if (!go || go.transform.parent || go.scene.IsValid() ||
                    !go.TryGetComponent<KnightRole>(out var role)) return false;
                if (role.MonsterId != monsterId) continue;
                if (match || role.ProfileId != monsterId % 100 || !role.Bank ||
                    !go.TryGetComponent<MonsterUnit>(out var unit) || unit.IsElite != spec.Elite ||
                    MonsterActionSource.DbType(unit.Type).ToString() != spec.Kind.ToString()) return false;
                match = go;
            }
            prefab = match;
            return match != null;
        }

        // Filter by floor and physical slot capacity. Map selection and randomness stay with the host.
        public static int[] MapKeys(int floor, MonsterGrade grade, int capacity)
        {
            if (grade != MonsterGrade.Elite && grade != MonsterGrade.Normal) return Array.Empty<int>();
            return KnightRoster.Rooms.Where(r => r.Available(floor,grade == MonsterGrade.Elite)
                && r.Members.Count <= capacity).Select(r => r.Key).ToArray();
        }

        public int[] CandidateKeys(int floor, MonsterGrade grade, int capacity,
            int previousKey = 0, bool firstVisit = false)
        {
            var keys=MapKeys(floor,grade,capacity).Where(key =>
                KnightRoster.Room(key).Members.All(m=>TryGetPrefab(m.Id,out _))).ToList();
            if(keys.Count>1) keys.Remove(previousKey);
            if(firstVisit && grade==MonsterGrade.Normal && keys.Contains(61203))
                return new[]{61203};
            return keys.ToArray();
        }

        public bool TryGetRoom(int key, out KnightRoom room)
        {
            room = KnightRoster.Rooms.FirstOrDefault(r => r.Key == key);
            return room != null;
        }

        // Reads original rows only. No mutation of the team's database or catalog.
        public MonsterRecord[] Prepare(MonsterDatabase source, int key, int capacity, bool training = false)
        {
            var room = KnightRoster.Room(key);
            if (!room.Map && !training) throw new ArgumentException(room.Code+" 연습 전용");
            var rows = new List<MonsterRecord>();
            foreach (var spec in room.Members)
            {
                if (!TryGetPrefab(spec.Id, out _)) throw new InvalidOperationException(spec.Code+" 프리팹 오류");
                rows.Add(KnightRows.Create(source,spec));
            }
            KnightRows.ValidateSpawn(room,rows,capacity);
            return rows.ToArray();
        }
    }
}
