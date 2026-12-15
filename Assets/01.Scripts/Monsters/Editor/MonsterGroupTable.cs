using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

/// <summary>
/// MonsterGroup 탭의 행을 읽고 검사해서 MonsterGroupRecord 로 바꾸는 표.
/// MonsterTable 과 같은 방식이다. 1행은 헤더, 2행부터 무리 하나당 한 행.
/// </summary>
internal sealed class MonsterGroupTable
{
    // 시트 A:I 열의 헤더. 철자와 순서가 정확히 같아야 한다.
    public static readonly string[] Header = "id,displayName,grade,minRound,maxRound,slot1,slot2,slot3,description".Split(',');

    public readonly Dictionary<int, MonsterGroupRecord> Groups = new Dictionary<int, MonsterGroupRecord>();
    public int LastRow { get; private set; }

    /// <summary>
    /// 레코드를 시트 한 행의 셀 값으로 바꾼다. 숫자는 숫자로, 나머지는 문자열로.
    /// 빈 슬롯(0)은 시트에서 빈칸으로 보이도록 빈 문자열로 쓴다.
    /// </summary>
    public static object[] Cells(MonsterGroupRecord r)
    {
        object Slot(int id) => id > 0 ? (object)id : "";
        return new object[] {
            r.id, r.displayName ?? "", r.grade.ToString(), r.minRound, r.maxRound,
            Slot(r.slot1), Slot(r.slot2), Slot(r.slot3), r.description ?? ""
        };
    }

    /// <summary>두 레코드가 시트 기준으로 같은 값인지 비교할 때 쓰는 문자열.</summary>
    public static string Key(MonsterGroupRecord r) =>
        string.Join("\u001f", Cells(r).Select(x => Convert.ToString(x, CultureInfo.InvariantCulture)));

    /// <summary>
    /// 문자열 행들을 읽어 표를 만든다. 잘못된 값이 있으면 몇 행 어느 열인지 알려 주는 예외를 던진다.
    /// allowEmpty 가 true 면 헤더조차 없는 빈 탭도 허용한다(처음 업로드할 때).
    /// 몬스터 ID 가 실제로 있는지는 MonsterDirectSync 에서 확인한다.
    /// </summary>
    public static MonsterGroupTable Read(IEnumerable<string[]> rows, bool allowEmpty = false)
    {
        var table = new MonsterGroupTable();
        foreach (var row in rows)
        {
            int n = ++table.LastRow;

            // 1행: 헤더 검사
            if (n == 1)
            {
                if (!row.Take(Header.Length).SequenceEqual(Header) || row.Skip(Header.Length).Any(x => !string.IsNullOrWhiteSpace(x)))
                    throw new InvalidDataException("MonsterGroup 탭 첫 행의 열 이름과 순서를 확인하세요.\n" + string.Join(",", Header));
                continue;
            }

            // 빈 행은 건너뛴다.
            if (row.All(string.IsNullOrWhiteSpace)) continue;
            // 헤더 뒤의 빈칸(열을 지운 뒤 남은 칸 등)은 무시하고, 값이 있으면 오류로 본다.
            if (row.Skip(Header.Length).Any(x => !string.IsNullOrWhiteSpace(x)) || row.Any(x => x.TrimStart().StartsWith("=")))
                throw new InvalidDataException($"MonsterGroup {n}행의 열 개수 또는 수식을 확인하세요. 값만 입력하세요.");

            // 셀 읽기 도우미들
            string Cell(int i) => i < row.Length ? row[i].Trim() : "";
            InvalidDataException Invalid(int i, string hint = "") =>
                new InvalidDataException($"MonsterGroup {n}행 {Header[i]} 값 오류 [{Cell(i)}] {hint}".TrimEnd());
            int Number(int i, int min = 0) =>
                int.TryParse(Cell(i), NumberStyles.Integer, CultureInfo.InvariantCulture, out int x) && x >= min ? x : throw Invalid(i);
            // 슬롯은 빈칸이면 0(비어 있음)
            int Slot(int i) => Cell(i).Length == 0 ? 0 : Number(i);
            string Required(int i) => string.IsNullOrWhiteSpace(Cell(i)) ? throw Invalid(i) : Cell(i);
            T Choice<T>(int i) where T : struct, Enum =>
                Enum.GetNames(typeof(T)).Contains(Cell(i)) ? (T)Enum.Parse(typeof(T), Cell(i))
                    : throw Invalid(i, "허용: " + string.Join(", ", Enum.GetNames(typeof(T))));

            var r = new MonsterGroupRecord {
                id = Number(0, 1), displayName = Required(1), grade = Choice<MonsterGrade>(2),
                minRound = Number(3, 1), maxRound = Number(4, 1),
                slot1 = Slot(5), slot2 = Slot(6), slot3 = Slot(7),
                // 설명은 앞뒤 공백까지 그대로 보존한다.
                description = row.Length > 8 ? row[8] : ""
            };

            // 라운드 범위: maxRound 는 minRound 이상 (한 라운드만이면 둘이 같다)
            if (r.maxRound < r.minRound) throw Invalid(4, "maxRound 는 minRound 이상이어야 합니다.");

            // 슬롯은 앞에서부터 채운다. slot1 은 반드시 있고, 중간이 비면 안 된다.
            if (r.slot1 == 0) throw Invalid(5, "slot1 에는 몬스터 ID 가 있어야 합니다.");
            if (r.slot2 == 0 && r.slot3 != 0) throw Invalid(6, "slot2 를 비우고 slot3 만 채울 수 없습니다.");

            if (table.Groups.ContainsKey(r.id)) throw new InvalidDataException($"MonsterGroup {n}행 중복 ID {r.id}");
            table.Groups.Add(r.id, r);
        }
        if (!allowEmpty && table.LastRow == 0) throw new InvalidDataException("빈 파일입니다.");
        return table;
    }

    /// <summary>
    /// 값 검사 없이 레코드를 그대로 담은 표를 만든다.
    /// 시트 → Unity 동기화 때 Unity 쪽 값이 옛 형식이라 검사를 통과하지 못해도
    /// 비교·백업은 할 수 있게 하는 용도다. (어차피 시트 값으로 덮어쓴다)
    /// </summary>
    public static MonsterGroupTable FromRecords(IEnumerable<MonsterGroupRecord> records)
    {
        var table = new MonsterGroupTable();
        foreach (var r in records)
            if (!table.Groups.ContainsKey(r.id)) table.Groups.Add(r.id, r);
        return table;
    }

    /// <summary>표 전체를 UTF-8 CSV 문자열로 만든다. (백업용)</summary>
    public string Csv()
    {
        string Quote(string s) => "\"" + s.Replace("\"", "\"\"") + "\"";
        var lines = Groups.Values.OrderBy(r => r.id).Select(r => string.Join(",",
            Cells(r).Select(x => Quote(Convert.ToString(x, CultureInfo.InvariantCulture)))));
        return string.Join(",", Header) + "\r\n" + string.Concat(lines.Select(line => line + "\r\n"));
    }
}
