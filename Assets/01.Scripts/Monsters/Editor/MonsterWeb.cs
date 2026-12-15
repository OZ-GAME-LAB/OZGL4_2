using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using UnityEditor;

/// <summary>
/// Apps Script 웹 앱(OZGL4_2_AGENTS/Tools/ItemSync/Code.gs)으로 시트 탭 하나를 읽고 쓴다.
/// Monster, MonsterAction, MonsterGroup 탭이 같은 방식으로 이 클래스를 쓴다.
/// 웹 앱 주소와 공유 토큰은 아이템 연결 설정(ItemConnectionWindow)과 같은 값을 쓰고,
/// 탭 이름만 몬스터용으로 따로 저장한다.
/// </summary>
internal sealed class MonsterWeb
{
    private const string TabKey = "OZGL4.Monsters.Tab";
    private const string ActionTabKey = "OZGL4.MonsterActions.Tab";
    private const string GroupTabKey = "OZGL4.MonsterGroups.Tab";

    /// <summary>시트의 몬스터 탭 이름. 기본값 Monster. 이 PC 의 EditorPrefs 에 저장된다.</summary>
    internal static string Tab
    {
        get => EditorPrefs.GetString(TabKey, "Monster");
        set => EditorPrefs.SetString(TabKey, value);
    }

    /// <summary>시트의 몬스터 행동 탭 이름. 기본값 MonsterAction. 이 PC 의 EditorPrefs 에 저장된다.</summary>
    internal static string ActionTab
    {
        get => EditorPrefs.GetString(ActionTabKey, "MonsterAction");
        set => EditorPrefs.SetString(ActionTabKey, value);
    }

    /// <summary>시트의 몬스터 무리 탭 이름. 기본값 MonsterGroup. 이 PC 의 EditorPrefs 에 저장된다.</summary>
    internal static string GroupTab
    {
        get => EditorPrefs.GetString(GroupTabKey, "MonsterGroup");
        set => EditorPrefs.SetString(GroupTabKey, value);
    }

    private readonly string endpoint, token, tab;
    private readonly string[] header;
    private string revision; // 마지막으로 읽은 시트 상태. 쓰기 직전에 시트가 바뀌었는지 확인하는 용도.

    /// <param name="header">탭 1행 헤더. 웹 앱은 이 열 이름 목록으로 1행을 확인하고 그 열 개수만큼 읽고 쓴다.</param>
    internal MonsterWeb(string endpoint, string token, string tab, string[] header)
    {
        // 주소·토큰·탭 형식 검사는 아이템과 같다.
        ItemWeb.ValidateUpload(endpoint, token, tab);
        this.endpoint = endpoint;
        this.token = token;
        this.tab = tab;
        this.header = header;
    }

    /// <summary>
    /// read(rows == null) 또는 write 요청을 보내고, 응답으로 받은 탭 전체 행(헤더 포함)을 돌려준다.
    /// 값 검사는 호출한 쪽에서 MonsterTable / MonsterActionTable / MonsterGroupTable 로 한다.
    /// </summary>
    private async Task<string[][]> Call(IEnumerable<object[]> rows)
    {
        var payload = new JObject {
            ["token"] = token, ["tab"] = tab, ["action"] = rows == null ? "read" : "write",
            ["header"] = new JArray(header)
        };
        if (rows != null)
        {
            payload["revision"] = revision;
            payload["rows"] = JArray.FromObject(rows.ToArray());
        }
        var result = JObject.Parse(await ItemWeb.Request(endpoint, payload));
        if ((bool?)result["ok"] != true)
            throw new IOException(tab + " 탭 · " + ((string)result["error"] ?? "웹 앱 응답 오류"));
        revision = (string)result["revision"];
        return result["rows"].ToObject<string[][]>();
    }

    /// <summary>탭 전체를 읽는다.</summary>
    public Task<string[][]> Read() => Call(null);

    /// <summary>바뀐 행만 시트에 쓰고, 쓴 뒤의 탭 전체 행을 돌려준다.</summary>
    public Task<string[][]> Write(IEnumerable<object[]> rows) => Call(rows);
}
