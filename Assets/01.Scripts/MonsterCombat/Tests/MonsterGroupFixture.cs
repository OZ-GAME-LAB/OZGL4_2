#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using OZGL4.Monsters;
using UnityEditor;
using UnityEngine;

namespace OZGL4.MonsterTest
{
    // 팀 DB가 없는 버전에서만 테스트용 편성 사본을 읽는다.
    [Serializable]
    public sealed class MonsterGroupFixture
    {
        public int id;
        public int[] ids;
        public int minRound, maxRound;
        public string grade;
        public bool Includes(int round) => round >= minRound && round <= maxRound;
        public string Label => id > 0 ? $"무리 {id}" : id == 0 ? "일반 3종" : "엘리트 3종";
        const string Folder = "Assets/01.Scripts/MonsterCombat/Tests/";
        [Serializable] sealed class Snapshot { public string source = null; public MonsterGroupFixture[] groups = null; }

        public static MonsterPrefabCatalog Catalog =>
            AssetDatabase.LoadAssetAtPath<MonsterPrefabCatalog>("Assets/03.Data/Monster/MonsterPrefabCatalog.asset");

        public static MonsterGroupFixture[] Read()
        {
            var db = AssetDatabase.LoadAssetAtPath<MonsterDatabase>("Assets/03.Data/MonsterDatabase.asset");
            if (!db) throw new InvalidOperationException("MonsterDatabase 누락");
            using var serialized = new SerializedObject(db);
            var list = serialized.FindProperty("groups");
            if (list == null)
            {
                var file = AssetDatabase.LoadAssetAtPath<TextAsset>(Folder + "MonsterGroups.json");
                if (!file) throw new InvalidOperationException("독립 편성 파일 누락");
                var snapshot = JsonUtility.FromJson<Snapshot>(file.text);
                return Validate(snapshot?.groups, "독립 JSON " + snapshot?.source);
            }
            var result = new List<MonsterGroupFixture>();
            for (int i = 0; i < list.arraySize; i++)
            {
                var asset = list.GetArrayElementAtIndex(i).objectReferenceValue;
                if (!asset) throw new InvalidOperationException($"무리 {i} 데이터 누락");
                using var group = new SerializedObject(asset);
                var row = group.FindProperty("data");
                int Value(string field) => row.FindPropertyRelative(field).intValue;
                var grade = (MonsterGrade)Value("grade");
                if (grade is MonsterGrade.MidBoss or MonsterGrade.FinalBoss) continue;
                var slots = new[] { Value("slot1"), Value("slot2"), Value("slot3") };
                result.Add(new MonsterGroupFixture {
                    id = Value("id"), ids = ReadSlots(slots), grade = grade.ToString(),
                    minRound = Value("minRound"), maxRound = Value("maxRound")
                });
            }
            return Validate(result.ToArray(), "MonsterDatabase.groups");
        }

        public static int[] ReadSlots(int[] slots)
        {
            if (slots.Any(x => x < 0) || slots.SkipWhile(x => x > 0).Any(x => x != 0))
                throw new InvalidOperationException("음수 ID 또는 중간에 빈 슬롯이 있습니다.");
            return slots.TakeWhile(x => x > 0).ToArray();
        }

        static MonsterGroupFixture[] Validate(MonsterGroupFixture[] result, string source)
        {
            if (result == null || result.Length == 0) throw new InvalidOperationException(source + " 편성 누락");
            var seen = new HashSet<int>();
            foreach (var g in result)
            {
                if (g == null || g.id <= 0 || !seen.Add(g.id))
                    throw new InvalidOperationException(source + " 무리 ID 누락 또는 중복 " + g?.id);
                if (g.minRound < 1 || g.maxRound < g.minRound ||
                    (g.grade != nameof(MonsterGrade.Normal) && g.grade != nameof(MonsterGrade.Elite)))
                    throw new InvalidOperationException(g.Label + " 라운드 또는 등급 오류");
                g.Resolve(3);
            }
            Debug.Log($"[GROUP] {source} / {result.Length} groups");
            return result.OrderBy(g => g.id).ToArray();
        }

        public static MonsterGroupFixture Trio(bool elite)
        {
            var grade = elite ? MonsterGrade.Elite : MonsterGrade.Normal;
            var rows = DataManager.Instance.GetMonstersByGrade(grade);
            return new MonsterGroupFixture {
                id = elite ? -1 : 0,
                ids = rows.OrderBy(m => m.Data.type).Select(m => m.Data.id).ToArray()
            };
        }

        public GameObject[] Resolve(int capacity)
        {
            var catalog = Catalog;
            if (!catalog || ids == null || ids.Length == 0 || ids.Length > capacity)
                throw new InvalidOperationException($"{Label} 카탈로그 또는 편성 오류");
            return ids.Select(key => catalog.TryGetPrefab(key, out var prefab)
                ? prefab : throw new InvalidOperationException($"{Label} ID {key} 프리팹 불일치")).ToArray();
        }
    }
}
#endif
