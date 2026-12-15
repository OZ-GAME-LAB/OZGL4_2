using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

internal sealed class ItemConnectionWindow : EditorWindow
{
    private const string Prefix = "OZGL4.Items.";
    internal static string Csv => EditorPrefs.GetString(Prefix + "Csv");
    internal static string Endpoint => EditorPrefs.GetString(Prefix + "Endpoint");
    internal static string Token => EditorPrefs.GetString(Prefix + "Token");
    // 아이템 탭 이름. 팝업이 아니라 ItemDatabase Inspector 에서 바로 고친다. (몬스터 탭 이름과 같은 방식)
    internal static string Tab
    {
        get => EditorPrefs.GetString(Prefix + "Tab", "Item");
        set => EditorPrefs.SetString(Prefix + "Tab", value);
    }
    [SerializeField] private bool upload;

    public static void Open(bool upload)
    {
        var window = CreateInstance<ItemConnectionWindow>();
        window.upload = upload;
        window.titleContent = new GUIContent(upload ? "시트 양방향 연결" : "공개 CSV 연결 설정");
        window.minSize = new Vector2(450, upload ? 225 : 145);
        window.ShowUtility();
    }

    public void CreateGUI()
    {
        var root = rootVisualElement;
        root.Clear();
        root.style.paddingLeft = root.style.paddingRight = root.style.paddingTop = 10;
        root.Add(new HelpBox(upload
            ? "주소와 토큰은 이 PC의 EditorPrefs에 저장됩니다. 토큰은 암호화되지 않습니다. Google OAuth 토큰 대신 앱 전용 공유 토큰을 사용하세요."
            : "Items 탭의 CSV 다운로드 주소를 입력하세요. 웹에 게시한 데이터는 공개됩니다. 주소는 이 PC에만 저장됩니다.", HelpBoxMessageType.Info));
        var url = new TextField(upload ? "Apps Script 웹 앱 URL" : "아이템 CSV") { value = upload ? Endpoint : Csv };
        var secret = new TextField("업로드 토큰") { isPasswordField = true, value = Token };
        root.Add(url);
        if (upload)
        {
            root.Add(secret);
            root.Add(new Button(() => {
                // Apps Script 원본은 게임 레포 옆의 문서 레포(OZGL4_2_AGENTS)에 보관한다.
                string path = Path.GetFullPath("../OZGL4_2_AGENTS/Tools/ItemSync/Code.gs");
                if (File.Exists(path)) EditorUtility.RevealInFinder(path);
                else EditorUtility.DisplayDialog("템플릿 누락", path, "확인");
            }) { text = "Google Apps Script 템플릿 표시" });
            root.Add(new Button(() => { secret.value = Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N");
                EditorGUIUtility.systemCopyBuffer = secret.value;
                EditorUtility.DisplayDialog("새 토큰 복사 완료", "클립보드 값을 Apps Script의 UPLOAD_TOKEN 속성에 붙여 넣고 양쪽 설정을 저장하세요.", "확인");
            }) { text = "새 공유 토큰 생성 및 복사" });
        }
        var actions = new VisualElement { style = { flexDirection = FlexDirection.Row } };
        actions.Add(new Button(() => {
            try
            {
                string address = url.value.Trim();
                if (upload)
                {
                    if (address != "" || secret.value != "") ItemWeb.ValidateUpload(address, secret.value.Trim(), Tab); // 탭 이름은 Inspector 에서 저장된 값을 쓴다.
                    EditorPrefs.SetString(Prefix + "Endpoint", address);
                    EditorPrefs.SetString(Prefix + "Token", secret.value.Trim());
                }
                else
                {
                    if (address != "") ItemWeb.ValidateCsv(address);
                    EditorPrefs.SetString(Prefix + "Csv", address);
                }
                Close();
            }
            catch (ArgumentException e) { EditorUtility.DisplayDialog("연결 설정", e.Message, "확인"); }
        }) { text = "저장", style = { flexGrow = 1 } });
        actions.Add(new Button(Close) { text = "취소", style = { flexGrow = 1 } });
        root.Add(actions);
    }
}
