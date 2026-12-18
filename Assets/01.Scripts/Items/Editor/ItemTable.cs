using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

internal sealed class ItemTable
{
    public static readonly string[] Header = "id,displayName,category,tier,manaCost,effectKey,value,duration,width,height,description,shape".Split(',');
    public bool HasShapeColumn { get; private set; }
    public readonly Dictionary<int, ItemRecord> Items = new Dictionary<int, ItemRecord>();
    public readonly Dictionary<int, int> Rows = new Dictionary<int, int>();
    public int LastRow { get; private set; }

    public static object[] Cells(ItemRecord r) => new object[] {
        r.id, r.displayName, r.category.ToString(), r.tier.ToString(), r.manaCost,
        r.effectKey, r.value, r.duration, r.width, r.height, r.description ?? "", r.ShapeText ?? ""
    };

    public static ItemTable Read(IEnumerable<string[]> rows, bool allowEmpty = false)
    {
        var table = new ItemTable();
        foreach (var row in rows)
        {
            int n = ++table.LastRow;
            if (n == 1)
            {
                table.HasShapeColumn = row.SequenceEqual(Header);
                if (!table.HasShapeColumn && !row.SequenceEqual(Header.Take(Header.Length - 1))) throw new InvalidDataException("첫 행의 열 이름과 순서를 확인하세요.\n" + string.Join(",", Header));
                continue;
            }
            if (row.All(string.IsNullOrWhiteSpace)) continue;
            if (row.Length > Header.Length || row.Any(x => x.TrimStart().StartsWith("=")))
                throw new InvalidDataException($"{n}행의 열 개수 또는 수식을 확인하세요. 값만 입력하세요.");
            string Cell(int i) => i < row.Length ? row[i] : "";
            InvalidDataException Invalid(int i) => new InvalidDataException($"{n}행 {Header[i]} 값 오류 [{Cell(i)}]");
            int Number(int i, int min = 0) =>
                int.TryParse(Cell(i), NumberStyles.Integer, CultureInfo.InvariantCulture, out int x) && x >= min ? x : throw Invalid(i);
            string Required(int i) => string.IsNullOrWhiteSpace(Cell(i)) ? throw Invalid(i) : Cell(i);
            T Choice<T>(int i) where T : struct, Enum =>
                Enum.GetNames(typeof(T)).Contains(Cell(i)) ? (T)Enum.Parse(typeof(T), Cell(i)) : throw Invalid(i);
            // effectKey: EffectKey enum 에 있는 이름만 받는다 (대소문자 무시, 저장은 enum 의 정확한 이름으로)
            string Effect(int i) => EffectKeys.TryParse(Cell(i), out EffectKey key) ? key.ToString()
                : throw new InvalidDataException($"{n}행 effectKey 값 오류 [{Cell(i)}]. 쓸 수 있는 값: {string.Join(", ", EffectKeys.Names())}");

            var r = new ItemRecord {
                id = Number(0, 1), displayName = Required(1), category = Choice<ItemCategory>(2),
                tier = Choice<ItemTier>(3), manaCost = Number(4), effectKey = Effect(5),
                value = Number(6, int.MinValue), duration = Number(7), width = Number(8, 1),
                height = Number(9, 1), description = Cell(10), shape = Cell(11)
            };
            if (r.shape.Length > 0)
            {
                var lines = r.shape.Split('/');
                if (!table.HasShapeColumn || !r.shape.Contains("1") || lines.Length != r.height ||
                    lines.Any(line => line.Length != r.width || line.Any(c => c != '1' && c != '0')))
                    throw new InvalidDataException($"{n}행 shape와 width, height를 확인하세요. 1은 점유, 0은 빈칸, /는 다음 줄입니다.");
            }
            if (r.category == ItemCategory.Gem || r.category == ItemCategory.Consumable)
            {
                if (r.manaCost != 0 || r.width != 1 || r.height != 1)
                    throw new InvalidDataException($"{n}행 보석과 소모품은 마나 0, 크기 1×1입니다.");
            }
            if (table.Items.ContainsKey(r.id)) throw new InvalidDataException($"{n}행 중복 ID {r.id}");
            table.Items.Add(r.id, r);
            table.Rows.Add(r.id, n);
        }
        if (!allowEmpty && table.LastRow == 0) throw new InvalidDataException("빈 파일입니다.");
        return table;
    }

    public string Csv()
    {
        string Quote(string s) => "\"" + s.Replace("\"", "\"\"") + "\"";
        var lines = Items.Values.Select(r => string.Join(",", Cells(r).Select(x => Quote(x.ToString()))));
        return string.Join(",", Header) + "\r\n" + string.Concat(lines.Select(line => line + "\r\n"));
    }

    public static IEnumerable<string[]> ParseCsv(string text)
    {
        text = text.TrimStart('\uFEFF');
        var row = new List<string>();
        var field = new StringBuilder();
        bool quoted = false, closed = false;
        for (int i = 0; i <= text.Length; i++)
        {
            char c = i == text.Length ? '\n' : text[i];
            if (quoted)
            {
                if (c != '"') field.Append(c);
                else if (i + 1 < text.Length && text[i + 1] == '"') { field.Append('"'); i++; }
                else { quoted = false; closed = true; }
                continue;
            }
            if (c == ',' || c == '\n' || c == '\r')
            {
                row.Add(field.ToString());
                field.Clear();
                closed = false;
                if (c == ',') continue;
                if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
                yield return row.ToArray();
                row.Clear();
            }
            else if (closed || (c == '"' && field.Length != 0))
                throw new InvalidDataException("CSV 따옴표 형식 오류");
            else if (c == '"') quoted = true;
            else field.Append(c);
        }
        if (quoted) throw new InvalidDataException("닫히지 않은 CSV 따옴표");
    }
}
