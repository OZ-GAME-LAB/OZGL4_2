using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using UnityEditor;

/// <summary>
/// Apps Script 웹 앱(OZGL4_2_AGENTS/Tools/ItemSync/Code.gs)으로 Monster 탭을 읽고 쓴다.
/// 웹 앱 주소와 공유 토큰은 아이템 연결 설정(ItemConnectionWindow)과 같은 값을 쓴다.
/// 탭 이름만 몬스터용으로 따로 저장한다.
/// </summary>
internal sealed class MonsterWeb
{
    private const string TabKey = "OZGL4.Monsters.Tab";

    /// <summary>시트의 몬스터 탭 이름. 기본값 Monster. 이 PC 의 EditorPrefs 에 저장된다.</summary>
    internal static string Tab
    {
        get => EditorPrefs.GetString(TabKey, "Monster");
        set => EditorPrefs.SetString(TabKey, value);
    }

    private readonly string endpoint, token, tab;
    private string revision; // 마지막으로 읽은 시트 상태. 쓰기 직전에 시트가 바뀌었는지 확인하는 용도.

    internal MonsterWeb(string endpoint, string token, string tab)
    {
        // 주소·토큰·탭 형식 검사는 아이템과 같다.
        ItemWeb.ValidateUpload(endpoint, token, tab);
        this.endpoint = endpoint;
        this.token = token;
        this.tab = tab;
    }

    // read 또는 write 요청을 보내고, 응답의 시트 전체 행을 MonsterTable 로 읽는다.
    private async Task<MonsterTable> Call(List<MonsterRecord> changes)
    {
        // header: 웹 앱은 이 열 이름 목록으로 시트 1행을 확인하고 그 열 개수만큼 읽고 쓴다.
        // 열 구성과 값 검사는 MonsterTable 에만 있으므로, 열을 바꿔도 Apps Script 는 그대로 둔다.
        var payload = new JObject {
            ["token"] = token, ["tab"] = tab, ["action"] = changes == null ? "read" : "write",
            ["header"] = new JArray(MonsterTable.Header)
        };
        if (changes != null)
        {
            payload["revision"] = revision;
            payload["rows"] = JArray.FromObject(changes.Select(MonsterTable.Cells).ToArray());
        }
        var result = JObject.Parse(await ItemWeb.Request(endpoint, payload));
        if ((bool?)result["ok"] != true)
            throw new IOException((string)result["error"] ?? "웹 앱 응답 오류");
        revision = (string)result["revision"];
        return MonsterTable.Read(result["rows"].ToObject<string[][]>(), true);
    }

    public Task<MonsterTable> Read() => Call(null);

    /// <summary>바뀐 몬스터만 시트에 쓰고, 다시 읽어서 값이 같은지 확인한다.</summary>
    public async Task Write(List<MonsterRecord> changes)
    {
        var saved = await Call(changes);
        if (changes.Any(r => !saved.Monsters.TryGetValue(r.id, out var actual) || MonsterTable.Key(actual) != MonsterTable.Key(r)))
            throw new IOException("저장 결과가 다릅니다. 다시 비교하세요.");
    }
}
