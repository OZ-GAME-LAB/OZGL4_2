using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;

internal sealed class ItemWeb
{
    private static readonly HttpClient Client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
        { Timeout = TimeSpan.FromSeconds(45) };
    private readonly string endpoint, token, tab;
    private string revision;

    internal ItemWeb(string endpoint, string token, string tab)
    {
        ValidateUpload(endpoint, token, tab);
        this.endpoint = endpoint;
        this.token = token;
        this.tab = tab;
    }

    private static bool Secure(string address, out Uri uri) =>
        Uri.TryCreate(address, UriKind.Absolute, out uri) && uri.Scheme == "https" && uri.IsDefaultPort && uri.UserInfo.Length == 0;

    internal static void ValidateUpload(string address, string token, string tab)
    {
        if (!Secure(address, out var uri) || uri.Host != "script.google.com" || !uri.AbsolutePath.EndsWith("/exec")
            || token.Length < 32 || string.IsNullOrWhiteSpace(tab))
            throw new ArgumentException("웹 앱 /exec 주소, 32자 이상의 공유 토큰, 탭 이름을 확인하세요.");
    }

    internal static void ValidateCsv(string address)
    {
        if (!Secure(address, out var uri) || uri.Host != "docs.google.com" || !uri.AbsolutePath.StartsWith("/spreadsheets/"))
            throw new ArgumentException("Google Sheets CSV 다운로드 URL을 입력하세요.");
    }

    // MonsterWeb 도 같은 요청 함수를 쓰도록 internal 로 연다.
    internal static async Task<string> Request(string address, JObject body = null)
    {
        var uri = new Uri(address);
        for (int i = 0; i < 5; i++)
        {
            using var request = new HttpRequestMessage(body == null ? HttpMethod.Get : HttpMethod.Post, uri);
            if (body != null) request.Content = new StringContent(body.ToString(), Encoding.UTF8, "application/json");
            using var response = await Client.SendAsync(request);
            if ((int)response.StatusCode >= 300 && (int)response.StatusCode < 400 && response.Headers.Location != null)
            {
                uri = new Uri(uri, response.Headers.Location);
                if (uri.Scheme != "https" || !(uri.Host == "docs.google.com" || uri.Host == "script.google.com" ||
                    uri.Host.EndsWith(".googleusercontent.com", StringComparison.Ordinal)))
                    throw new IOException("Google 로그인 또는 접근 권한을 확인하세요.");
                body = null;
                continue;
            }
            response.EnsureSuccessStatusCode();
            string text = await response.Content.ReadAsStringAsync();
            if (text.TrimStart().StartsWith("<")) throw new IOException("HTML이 반환됐습니다. CSV 게시 또는 웹 앱 배포 권한을 확인하세요.");
            return text;
        }
        throw new IOException("Google 리디렉션 횟수를 초과했습니다.");
    }

    public static async Task<ItemTable> Download(string address)
    {
        ValidateCsv(address);
        return ItemTable.Read(ItemTable.ParseCsv(await Request(address)));
    }

    private async Task<ItemTable> Call(List<ItemRecord> changes)
    {
        // header: 웹 앱은 이 열 이름 목록으로 시트 1행을 확인하고 그 열 개수만큼 읽고 쓴다.
        // 열 구성은 ItemTable.Header 에만 있으므로, 열을 바꿔도 Apps Script 는 그대로 둔다.
        var payload = new JObject {
            ["token"] = token, ["tab"] = tab, ["action"] = changes == null ? "read" : "write",
            ["header"] = new JArray(ItemTable.Header)
        };
        if (changes != null)
        {
            payload["revision"] = revision;
            payload["rows"] = JArray.FromObject(changes.Select(ItemTable.Cells).ToArray());
        }
        var result = JObject.Parse(await Request(endpoint, payload));
        if ((bool?)result["ok"] != true) throw new IOException((string)result["error"] ?? "웹 앱 응답 오류");
        revision = (string)result["revision"];
        var table = ItemTable.Read(result["rows"].ToObject<string[][]>(), true);
        if (table.LastRow > 0 && !table.HasShapeColumn)
            throw new IOException("웹 앱이 shape 열을 반환하지 않습니다. Item 탭의 L1 헤더를 확인하세요.");
        return table;
    }

    public Task<ItemTable> Read() => Call(null);

    public async Task Write(ItemTable previous, List<ItemRecord> changes)
    {
        var saved = await Call(changes);
        if (changes.Any(r => !saved.Items.TryGetValue(r.id, out var actual) || !actual.Equals(r)))
            throw new IOException("저장 결과가 다릅니다. 다시 비교하세요.");
    }
}
