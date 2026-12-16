using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Xml.Linq;

// 구글 시트에서 내보낸 XLSX만 읽는다. 수식 실행이나 외부 링크 접근은 하지 않는다.
namespace OZGL4.MonsterTest.Editor
{
    internal sealed class MonsterSheetReader
    {
        readonly Dictionary<string, List<string[]>> sheets = new();
        public IEnumerable<string[]> Rows(string name) => sheets.TryGetValue(name, out var rows)
            ? rows : throw new InvalidDataException(name + " 탭 누락");

        public MonsterSheetReader(string file)
        {
            using var zip = ZipFile.OpenRead(file);
            XElement Load(string path)
            {
                var entry = zip.GetEntry(path) ?? throw new InvalidDataException(path + " 누락");
                if (entry.Length > 16000000) throw new InvalidDataException(path + " 용량 초과");
                using var stream = entry.Open();
                using var reader = System.Xml.XmlReader.Create(stream, new System.Xml.XmlReaderSettings {
                    DtdProcessing = System.Xml.DtdProcessing.Prohibit, XmlResolver = null
                });
                return XElement.Load(reader);
            }
            var book = Load("xl/workbook.xml");
            var ns = book.Name.Namespace;
            var links = Load("xl/_rels/workbook.xml.rels").Elements()
                .ToDictionary(x => (string)x.Attribute("Id"), x => (string)x.Attribute("Target"));
            string Text(XElement cell) => string.Concat(cell.Descendants(ns + "t").Select(t => t.Value));
            var shared = zip.GetEntry("xl/sharedStrings.xml") == null ? Array.Empty<string>() :
                Load("xl/sharedStrings.xml").Elements(ns + "si").Select(Text).ToArray();
            foreach (var tab in book.Descendants(ns + "sheet"))
            {
                string name = (string)tab.Attribute("name");
                if (name != "Monster" && name != "MonsterAction" && name != "MonsterGroup") continue;
                string target = links[tab.Attributes().Single(a => a.Name.LocalName == "id").Value];
                var xml = Load(target.StartsWith("/") ? target.Substring(1) : "xl/" + target);
                var rows = new List<string[]>();
                sheets.Add(name, rows);
                foreach (var row in xml.Element(ns + "sheetData").Elements(ns + "row"))
                {
                    var values = new List<string>();
                    foreach (var c in row.Elements(ns + "c"))
                    {
                        string address = (string)c.Attribute("r"), kind = (string)c.Attribute("t");
                        if (kind == "e" || c.Element(ns + "f") != null)
                            throw new InvalidDataException($"{name} {address} 오류 또는 수식. 값만 사용하세요.");
                        string value = (string)c.Element(ns + "v") ?? "";
                        if (kind == "inlineStr") value = Text(c);
                        else if (value == "") continue;
                        else if (kind == "s") value = shared[int.Parse(value)];
                        else if ((kind == null || kind == "n") && decimal.TryParse(value, NumberStyles.Float,
                            CultureInfo.InvariantCulture, out decimal number))
                            value = number.ToString("G29", CultureInfo.InvariantCulture);
                        int col = address.TakeWhile(char.IsLetter).Aggregate(0, (n, a) => checked(n * 26 + a - 'A' + 1));
                        if (col < 1 || col > 256) throw new InvalidDataException(name + " " + address);
                        while (values.Count < col) values.Add("");
                        values[col - 1] = value;
                    }
                    if (values.Count == 0) continue;
                    int index = (int)row.Attribute("r");
                    if (index > 50000) throw new InvalidDataException(name + " 행 수 초과");
                    while (rows.Count < index - 1) rows.Add(Array.Empty<string>());
                    rows.Add(values.ToArray());
                }
            }
        }
    }
}
