using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;

internal sealed class ItemSheets
{
    private static readonly HttpClient Client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
    {
        Timeout = TimeSpan.FromSeconds(30)
    };

    private readonly string url, token, tab;

    public ItemSheets(string id, string sheet, string accessToken)
    {
        var match = Regex.Match(id.Trim(), @"^(?:https://docs\.google\.com/spreadsheets/d/)?([\w-]+)(?:/.*)?$");
        if (!match.Success || string.IsNullOrWhiteSpace(sheet) || string.IsNullOrWhiteSpace(accessToken))
            throw new ArgumentException("시트 URL 또는 ID, 탭 이름, Access token을 입력하세요.");
        url = "https://sheets.googleapis.com/v4/spreadsheets/" + match.Groups[1].Value + "/values";
        token = accessToken.Trim();
        tab = "'" + sheet.Replace("'", "''") + "'!";
    }

    private async Task<JObject> Send(string suffix, JObject body = null)
    {
        using var request = new HttpRequestMessage(body == null ? HttpMethod.Get : HttpMethod.Post, url + suffix);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (body != null) request.Content = new StringContent(body.ToString(), Encoding.UTF8, "application/json");
        using var response = await Client.SendAsync(request);
        var json = JObject.Parse(await response.Content.ReadAsStringAsync());
        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException($"Google {(int)response.StatusCode} {json["error"]?["message"]}");
        return json;
    }

    public async Task<ItemTable> Read()
    {
        var json = await Send("/" + Uri.EscapeDataString(tab + "A:L") + "?valueRenderOption=FORMULA");
        var rows = json["values"] as JArray ?? new JArray();
        return ItemTable.Read(rows.Select(row => row.Select(cell =>
            Convert.ToString(((JValue)cell).Value, CultureInfo.InvariantCulture) ?? "").ToArray()), true);
    }

    public JObject BuildUpdate(ItemTable sheet, IEnumerable<ItemRecord> changes)
    {
        var ranges = new JArray();
        void Put(int row, object[] cells) => ranges.Add(new JObject {
            ["range"] = tab + "A" + row + ":L" + row,
            ["values"] = new JArray { JArray.FromObject(cells) }
        });

        if (!sheet.HasShapeColumn) Put(1, ItemTable.Header);
        int last = Math.Max(1, sheet.LastRow);
        foreach (var record in changes)
            Put(sheet.Rows.TryGetValue(record.id, out int row) ? row : ++last, ItemTable.Cells(record));

        return new JObject { ["valueInputOption"] = "RAW", ["data"] = ranges };
    }

    public async Task Write(ItemTable sheet, List<ItemRecord> changes)
    {
        await Send(":batchUpdate", BuildUpdate(sheet, changes));
        var saved = await Read();
        if (changes.Any(r => !saved.Items.TryGetValue(r.id, out var actual) || !actual.Equals(r)))
            throw new InvalidOperationException("업로드 후 값이 일치하지 않습니다. 시트를 다시 확인하세요.");
    }
}
