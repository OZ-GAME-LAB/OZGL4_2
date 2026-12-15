using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

/// <summary>
/// MonsterAction 탭의 행을 읽고 검사해서 MonsterActionRecord 로 바꾸는 표.
/// MonsterTable 과 같은 방식이다. 1행은 헤더, 2행부터 행동 하나당 한 행.
/// </summary>
internal sealed class MonsterActionTable
{
    // 시트 A:G 열의 헤더. 철자와 순서가 정확히 같아야 한다.
    public static readonly string[] Header = "id,key,displayName,target,value,turns,description".Split(',');

    public readonly Dictionary<int, MonsterActionRecord> Actions = new Dictionary<int, MonsterActionRecord>();
    public int LastRow { get; private set; }

    /// <summary>레코드를 시트 한 행의 셀 값으로 바꾼다. 숫자는 숫자로, 나머지는 문자열로.</summary>
    public static object[] Cells(MonsterActionRecord r) => new object[] {
        r.id, r.key.ToString(), r.displayName ?? "", r.target.ToString(), r.value, r.turns, r.description ?? ""
    };

    /// <summary>두 레코드가 시트 기준으로 같은 값인지 비교할 때 쓰는 문자열.</summary>
    public static string Key(MonsterActionRecord r) =>
        string.Join("\u001f", Cells(r).Select(x => Convert.ToString(x, CultureInfo.InvariantCulture)));

    /// <summary>
    /// 문자열 행들을 읽어 표를 만든다. 잘못된 값이 있으면 몇 행 어느 열인지 알려 주는 예외를 던진다.
    /// allowEmpty 가 true 면 헤더조차 없는 빈 탭도 허용한다(처음 업로드할 때).
    /// </summary>
    public static MonsterActionTable Read(IEnumerable<string[]> rows, bool allowEmpty = false)
    {
        var table = new MonsterActionTable();
        foreach (var row in rows)
        {
            int n = ++table.LastRow;

            // 1행: 헤더 검사
            if (n == 1)
            {
                if (!row.Take(Header.Length).SequenceEqual(Header) || row.Skip(Header.Length).Any(x => !string.IsNullOrWhiteSpace(x)))
                    throw new InvalidDataException("MonsterAction 탭 첫 행의 열 이름과 순서를 확인하세요.\n" + string.Join(",", Header));
                continue;
            }

            // 빈 행은 건너뛴다.
            if (row.All(string.IsNullOrWhiteSpace)) continue;
            if (row.Length > Header.Length || row.Any(x => x.TrimStart().StartsWith("=")))
                throw new InvalidDataException($"MonsterAction {n}행의 열 개수 또는 수식을 확인하세요. 값만 입력하세요.");

            // 셀 읽기 도우미들
            string Cell(int i) => i < row.Length ? row[i].Trim() : "";
            InvalidDataException Invalid(int i, string hint = "") =>
                new InvalidDataException($"MonsterAction {n}행 {Header[i]} 값 오류 [{Cell(i)}] {hint}".TrimEnd());
            int Number(int i, int min = 0) =>
                int.TryParse(Cell(i), NumberStyles.Integer, CultureInfo.InvariantCulture, out int x) && x >= min ? x : throw Invalid(i);
            string Required(int i) => string.IsNullOrWhiteSpace(Cell(i)) ? throw Invalid(i) : Cell(i);
            T Choice<T>(int i) where T : struct, Enum =>
                Enum.GetNames(typeof(T)).Contains(Cell(i)) ? (T)Enum.Parse(typeof(T), Cell(i))
                    : throw Invalid(i, "허용: " + string.Join(", ", Enum.GetNames(typeof(T))));

            var r = new MonsterActionRecord {
                id = Number(0, 1), key = Choice<MonsterActionKey>(1), displayName = Required(2),
                target = Choice<MonsterActionTarget>(3), value = Number(4), turns = Number(5),
                // 설명은 앞뒤 공백까지 그대로 보존한다.
                description = row.Length > 6 ? row[6] : ""
            };

            // 피해를 주는 행동은 value 가 1 이상이어야 한다. (0 이면 아무 피해도 없음)
            bool attack = r.key == MonsterActionKey.Attack || r.key == MonsterActionKey.HeavyAttack || r.key == MonsterActionKey.ChargeHeavyAttack;
            if (attack && r.value < 1) throw Invalid(4, "공격 행동은 공격력 대비 % 를 1 이상으로 적으세요.");

            if (table.Actions.ContainsKey(r.id)) throw new InvalidDataException($"MonsterAction {n}행 중복 ID {r.id}");
            table.Actions.Add(r.id, r);
        }
        if (!allowEmpty && table.LastRow == 0) throw new InvalidDataException("빈 파일입니다.");
        return table;
    }

    /// <summary>
    /// 값 검사 없이 레코드를 그대로 담은 표를 만든다.
    /// 시트 → Unity 동기화 때 Unity 쪽 값이 옛 형식이라 검사를 통과하지 못해도
    /// 비교·백업은 할 수 있게 하는 용도다. (어차피 시트 값으로 덮어쓴다)
    /// </summary>
    public static MonsterActionTable FromRecords(IEnumerable<MonsterActionRecord> records)
    {
        var table = new MonsterActionTable();
        foreach (var r in records)
            if (!table.Actions.ContainsKey(r.id)) table.Actions.Add(r.id, r);
        return table;
    }

    /// <summary>표 전체를 UTF-8 CSV 문자열로 만든다. (백업용)</summary>
    public string Csv()
    {
        string Quote(string s) => "\"" + s.Replace("\"", "\"\"") + "\"";
        var lines = Actions.Values.OrderBy(r => r.id).Select(r => string.Join(",",
            Cells(r).Select(x => Quote(Convert.ToString(x, CultureInfo.InvariantCulture)))));
        return string.Join(",", Header) + "\r\n" + string.Concat(lines.Select(line => line + "\r\n"));
    }
}
