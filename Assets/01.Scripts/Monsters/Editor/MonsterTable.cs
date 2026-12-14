using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

/// <summary>
/// Monster 탭(또는 CSV)의 행을 읽고 검사해서 MonsterRecord 로 바꾸는 표.
/// ItemTable 과 같은 방식이다. 1행은 헤더, 2행부터 몬스터 하나당 한 행.
/// </summary>
internal sealed class MonsterTable
{
    // 시트 A:N 열의 헤더. 철자와 순서가 정확히 같아야 한다.
    public static readonly string[] Header =
        "id,displayName,grade,type,hp,attack,defense,physicalTaken,magicTaken,chaosTaken,actions,specialKey,specialValue,description".Split(',');

    public readonly Dictionary<int, MonsterRecord> Monsters = new Dictionary<int, MonsterRecord>();
    public readonly Dictionary<int, int> Rows = new Dictionary<int, int>(); // id → 시트 행 번호
    public int LastRow { get; private set; }

    /// <summary>레코드를 시트 한 행의 셀 값으로 바꾼다. 숫자는 숫자로, 나머지는 문자열로.</summary>
    public static object[] Cells(MonsterRecord r) => new object[] {
        r.id, r.displayName ?? "", r.grade.ToString(), r.type.ToString(),
        r.hp, r.attack, r.defense, r.physicalTaken, r.magicTaken, r.chaosTaken,
        r.ActionsText, r.specialKey.ToString(), r.specialValue, r.description ?? ""
    };

    /// <summary>두 레코드가 시트 기준으로 같은 값인지 비교할 때 쓰는 문자열.</summary>
    public static string Key(MonsterRecord r) =>
        string.Join("\u001f", Cells(r).Select(x => Convert.ToString(x, CultureInfo.InvariantCulture)));

    /// <summary>
    /// 문자열 행들을 읽어 표를 만든다. 잘못된 값이 있으면 몇 행 어느 열인지 알려 주는 예외를 던진다.
    /// allowEmpty 가 true 면 헤더조차 없는 빈 탭도 허용한다(처음 업로드할 때).
    /// </summary>
    public static MonsterTable Read(IEnumerable<string[]> rows, bool allowEmpty = false)
    {
        var table = new MonsterTable();
        foreach (var row in rows)
        {
            int n = ++table.LastRow;

            // 1행: 헤더 검사
            if (n == 1)
            {
                if (!row.Take(Header.Length).SequenceEqual(Header) || row.Skip(Header.Length).Any(x => !string.IsNullOrWhiteSpace(x)))
                    throw new InvalidDataException("Monster 탭 첫 행의 열 이름과 순서를 확인하세요.\n" + string.Join(",", Header));
                continue;
            }

            // 빈 행은 건너뛴다.
            if (row.All(string.IsNullOrWhiteSpace)) continue;
            if (row.Length > Header.Length || row.Any(x => x.TrimStart().StartsWith("=")))
                throw new InvalidDataException($"{n}행의 열 개수 또는 수식을 확인하세요. 값만 입력하세요.");

            // 셀 읽기 도우미들
            string Cell(int i) => i < row.Length ? row[i].Trim() : "";
            InvalidDataException Invalid(int i, string hint = "") =>
                new InvalidDataException($"{n}행 {Header[i]} 값 오류 [{Cell(i)}] {hint}".TrimEnd());
            int Number(int i, int min = 0) =>
                int.TryParse(Cell(i), NumberStyles.Integer, CultureInfo.InvariantCulture, out int x) && x >= min ? x : throw Invalid(i);
            string Required(int i) => string.IsNullOrWhiteSpace(Cell(i)) ? throw Invalid(i) : Cell(i);
            T Choice<T>(int i) where T : struct, Enum =>
                Enum.GetNames(typeof(T)).Contains(Cell(i)) ? (T)Enum.Parse(typeof(T), Cell(i))
                    : throw Invalid(i, "허용: " + string.Join(", ", Enum.GetNames(typeof(T))));

            var r = new MonsterRecord {
                id = Number(0, 1), displayName = Required(1),
                grade = Choice<MonsterGrade>(2), type = Choice<MonsterType>(3),
                hp = Number(4, 1), attack = Number(5), defense = Number(6),
                physicalTaken = Number(7), magicTaken = Number(8), chaosTaken = Number(9),
                actions = ParseActions(Cell(10), () => Invalid(10, "형식 예: 31001:45/31002:55 (행동ID:확률), 합계 100")),
                specialKey = Choice<MonsterSpecialKey>(11), specialValue = Number(12),
                // 설명은 앞뒤 공백까지 그대로 보존한다.
                description = row.Length > 13 ? row[13] : ""
            };

            // 보스 등급과 Boss 유형은 반드시 짝이 맞아야 한다.
            bool boss = r.grade == MonsterGrade.MidBoss || r.grade == MonsterGrade.FinalBoss;
            if (boss != (r.type == MonsterType.Boss))
                throw new InvalidDataException($"{n}행 보스(MidBoss, FinalBoss)는 type 을 Boss 로, 일반·엘리트는 Physical, Magic, Buffer 중 하나로 적으세요.");

            // 특수 패턴: None 이면 값 0, 그 외에는 1 이상.
            if ((r.specialKey == MonsterSpecialKey.None) != (r.specialValue == 0))
                throw new InvalidDataException($"{n}행 specialKey 가 None 이면 specialValue 는 0, 그 외에는 1 이상이어야 합니다.");

            if (table.Monsters.ContainsKey(r.id)) throw new InvalidDataException($"{n}행 중복 ID {r.id}");
            table.Monsters.Add(r.id, r);
            table.Rows.Add(r.id, n);
        }
        if (!allowEmpty && table.LastRow == 0) throw new InvalidDataException("빈 파일입니다.");
        return table;
    }

    /// <summary>
    /// "31003:20/31001:45/31002:35" → 배열. 앞은 MonsterAction 탭의 행동 ID, 뒤는 확률(%).
    /// 같은 행동 중복 금지, 확률 합계 100. 행동 ID 가 실제로 있는지는 MonsterDirectSync 에서 확인한다.
    /// </summary>
    public static MonsterActionWeight[] ParseActions(string text, Func<Exception> invalid)
    {
        if (string.IsNullOrWhiteSpace(text)) throw invalid();
        var list = new List<MonsterActionWeight>();
        foreach (var part in text.Split('/'))
        {
            var pair = part.Split(':');
            if (pair.Length != 2) throw invalid();
            if (!int.TryParse(pair[0].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int actionId) || actionId <= 0)
                throw invalid();
            if (!int.TryParse(pair[1].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int weight) || weight <= 0)
                throw invalid();
            if (list.Any(a => a.actionId == actionId)) throw invalid();
            list.Add(new MonsterActionWeight(actionId, weight));
        }
        if (list.Sum(a => a.weight) != 100) throw invalid();
        return list.ToArray();
    }

    /// <summary>
    /// 값 검사 없이 레코드를 그대로 담은 표를 만든다.
    /// 시트 → Unity 동기화 때 Unity 쪽 값이 옛 형식이라 검사를 통과하지 못해도
    /// 비교·백업은 할 수 있게 하는 용도다. (어차피 시트 값으로 덮어쓴다)
    /// </summary>
    public static MonsterTable FromRecords(IEnumerable<MonsterRecord> records)
    {
        var table = new MonsterTable();
        foreach (var r in records)
            if (!table.Monsters.ContainsKey(r.id)) table.Monsters.Add(r.id, r);
        return table;
    }

    /// <summary>표 전체를 UTF-8 CSV 문자열로 만든다. (백업용)</summary>
    public string Csv()
    {
        string Quote(string s) => "\"" + s.Replace("\"", "\"\"") + "\"";
        var lines = Monsters.Values.OrderBy(r => r.id).Select(r => string.Join(",",
            Cells(r).Select(x => Quote(Convert.ToString(x, CultureInfo.InvariantCulture)))));
        return string.Join(",", Header) + "\r\n" + string.Concat(lines.Select(line => line + "\r\n"));
    }
}
