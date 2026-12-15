using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace OZGL4.MonsterTest.Editor
{
    public static class MonsterSheetAudit
    {
        [MenuItem("Tools/Monster/Compare Sheet XLSX")]
        static void Open()
        {
            string file = EditorUtility.OpenFilePanel("구글 시트에서 내려받은 Excel 파일", "", "xlsx");
            if (string.IsNullOrEmpty(file)) return;
            try
            {
                var changes = Compare(file);
                if (changes.Count == 0) Debug.Log("[SHEET] 일반 및 엘리트 스탯, 연결 행동, 편성 일치");
                else Debug.LogWarning($"[SHEET] 차이 {changes.Count}건 (Unity → 시트)\n" + string.Join("\n", changes));
            }
            catch (Exception e) { Debug.LogError("[SHEET] 비교 중단 / " + e.Message); }
        }

        static bool Included(MonsterGrade grade) => grade is MonsterGrade.Normal or MonsterGrade.Elite;

        public static List<string> Compare(string file)
        {
            var book = new MonsterSheetReader(file);
            var monsters = MonsterTable.Read(book.Rows("Monster")).Monsters.Values.Where(x => Included(x.grade)).ToDictionary(x => x.id);
            var actions = MonsterActionTable.Read(book.Rows("MonsterAction")).Actions;
            var db = AssetDatabase.LoadAssetAtPath<MonsterDatabase>("Assets/03.Data/MonsterDatabase.asset");
            if (!db) throw new InvalidDataException("MonsterDatabase 누락");
            var local = db.Monsters.Select(x => x.Data).Where(x => Included(x.grade)).ToDictionary(x => x.id);
            var localActions = db.Actions.ToDictionary(x => x.Data.id, x => x.Data);
            var changes = new List<string>();
            var affected = new HashSet<int>();
            var owners = local.Values.Concat(monsters.Values)
                .SelectMany(m => m.actions.Select(a => (a.actionId, m.id))).ToLookup(x => x.actionId, x => x.id);
            foreach (var m in monsters.Values)
            {
                var keys = new HashSet<MonsterActionKey>();
                foreach (var link in m.actions)
                {
                    if (!actions.TryGetValue(link.actionId, out var a) || !keys.Add(a.key))
                        throw new InvalidDataException($"Monster {m.id} 행동 {link.actionId} 누락 또는 중복");
                    ValidateAction(a);
                }
                if (!keys.Contains(MonsterActionKey.Attack)) throw new InvalidDataException($"{m.id} 기본 공격 누락");
            }
            void Diff<T>(string tab, string[] header, Dictionary<int,T> old, Dictionary<int,T> next,
                Func<T,object[]> cells, Func<int,IEnumerable<int>> impacted)
            {
                foreach (int id in old.Keys.Union(next.Keys).OrderBy(i => i))
                {
                    int before = changes.Count;
                    if (!old.TryGetValue(id, out var a)) changes.Add($"{tab} {id} 추가");
                    else if (!next.TryGetValue(id, out var b)) changes.Add($"{tab} {id} 삭제");
                    else
                    {
                        var left = cells(a);
                        var right = cells(b);
                        for (int i = 0; i < header.Length; i++)
                            if (!Equals(left[i], right[i])) changes.Add($"{tab} {id} {header[i]} {left[i]} → {right[i]}");
                    }
                    if (changes.Count > before) affected.UnionWith(impacted(id));
                }
            }
            Diff("Monster", MonsterTable.Header, local, monsters, MonsterTable.Cells, id => new[] { id });
            Dictionary<int,MonsterActionRecord> Used(Dictionary<int,MonsterActionRecord> rows) =>
                rows.Where(x => owners.Contains(x.Key)).ToDictionary(x => x.Key, x => x.Value);
            Diff("MonsterAction", MonsterActionTable.Header, Used(localActions), Used(actions), MonsterActionTable.Cells, id => owners[id]);
            var groups = MonsterGroupFixture.Read().ToDictionary(x => x.id);
            var nextGroups = ReadGroups(book.Rows("MonsterGroup"), monsters);
            int[] Members(Dictionary<int,MonsterGroupFixture> map, int id) =>
                map.TryGetValue(id, out var g) ? g.ids : Array.Empty<int>();
            Diff("MonsterGroup", new[] { "grade", "minRound", "maxRound", "slots" }, groups, nextGroups,
                g => new object[] { g.grade, g.minRound, g.maxRound, string.Join("/",g.ids) },
                id => Members(groups,id).Concat(Members(nextGroups,id)));
            Debug.Log($"[SHEET] {monsters.Count} monsters / {owners.Count} actions / {nextGroups.Count} groups / 영향 ID " +
                string.Join(", ", affected.OrderBy(i => i)));
            return changes;
        }

        static void ValidateAction(MonsterActionRecord a)
        {
            var expected = a.key switch {
                MonsterActionKey.Defend or MonsterActionKey.Taunt => MonsterActionTarget.Self,
                MonsterActionKey.Heal => MonsterActionTarget.OneAlly,
                MonsterActionKey.AllyDamageUp => MonsterActionTarget.AllAllies,
                MonsterActionKey.Attack or MonsterActionKey.ManaBurn or MonsterActionKey.ChargeHeavyAttack
                    or MonsterActionKey.DamageTakenUp or MonsterActionKey.StealGold => MonsterActionTarget.Player,
                _ => throw new InvalidDataException($"{a.id} 미지원 행동 {a.key}")
            };
            bool timed = a.key is MonsterActionKey.Defend or MonsterActionKey.Taunt or MonsterActionKey.AllyDamageUp
                or MonsterActionKey.DamageTakenUp or MonsterActionKey.ChargeHeavyAttack;
            if (a.target != expected || (timed ? a.turns <= 0 : a.turns != 0) ||
                (a.key == MonsterActionKey.Defend && a.value > 100))
                throw new InvalidDataException($"{a.id} 대상, 수치 또는 지속 턴 오류");
            if (a.key == MonsterActionKey.ChargeHeavyAttack && a.turns != 1)
                throw new InvalidDataException($"{a.id} 강공격 준비 {a.turns}턴 미지원");
        }

        static Dictionary<int,MonsterGroupFixture> ReadGroups(IEnumerable<string[]> rows, Dictionary<int,MonsterRecord> monsters)
        {
            string[] header = "id,displayName,grade,minRound,maxRound,slot1,slot2,slot3,description".Split(',');
            if (!rows.First().SequenceEqual(header)) throw new InvalidDataException("MonsterGroup 헤더 변경");
            var result = new Dictionary<int,MonsterGroupFixture>();
            var seen = new HashSet<int>();
            int line = 1;
            foreach (var row in rows.Skip(1))
            {
                line++;
                if (row.All(string.IsNullOrWhiteSpace)) continue;
                InvalidDataException Invalid(string reason) => new($"MonsterGroup {line}행 {reason}");
                string Cell(int c) => row.ElementAtOrDefault(c)?.Trim() ?? "";
                int Value(int c) => c >= 5 && Cell(c) == "" ? 0 :
                    int.TryParse(Cell(c), out var n) && n >= 0 ? n : throw Invalid(header[c]);
                int id = Value(0);
                if (id <= 0 || !seen.Add(id) || Cell(1) == "" || row.Length > header.Length) throw Invalid("ID, 이름 또는 열 오류");
                if (!Enum.TryParse<MonsterGrade>(Cell(2), out var grade) || grade.ToString() != Cell(2) ||
                    !Enum.IsDefined(typeof(MonsterGrade), grade)) throw Invalid("grade");
                if (!Included(grade)) continue;
                int[] ids;
                try { ids = MonsterGroupFixture.ReadSlots(new[] { Value(5), Value(6), Value(7) }); }
                catch (InvalidOperationException error) { throw Invalid(error.Message); }
                if (ids.Length == 0 || Value(3) < 1 || Value(4) < Value(3)) throw Invalid("라운드 또는 슬롯 오류");
                foreach (var key in ids) if (!monsters.ContainsKey(key)) throw Invalid("몬스터 ID " + key);
                result.Add(id, new MonsterGroupFixture { id = id, grade = Cell(2), minRound = Value(3), maxRound = Value(4), ids = ids });
            }
            if (result.Count == 0) throw new InvalidDataException("MonsterGroup 일반/엘리트 편성 없음");
            return result;
        }
    }
}
