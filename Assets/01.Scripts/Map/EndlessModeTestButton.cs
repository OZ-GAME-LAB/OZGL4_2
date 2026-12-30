using UnityEngine;

namespace Dungeon
{
    // 2026-12-22 13:25 한승범 | 추가: 무한 모드 임시 버튼 (찬우 님 모드 선택 창이 병합되기 전 테스트용)
    /// <summary>
    /// 화면 왼쪽 위에 작은 버튼을 띄워 스토리 / 무한 모드를 바꾼다.
    /// 타이틀에서 모드를 고른 뒤, 원래 [시작] 버튼으로 새 게임을 시작하면 된다.
    ///
    /// 쓰는 법
    /// - 테스트 씬의 아무 오브젝트에 붙인다 (예: RunFlow 오브젝트)
    /// - uGUI 버튼으로 쓰고 싶으면 Show Overlay 를 끄고, 버튼 OnClick 에 BeginEndless / BeginStory 를 연결
    ///
    /// 모드 선택 창(RunModePicker)이 병합되면 이 스크립트와 붙인 컴포넌트는 지운다.
    /// 에디터·개발 빌드에서만 화면에 보인다.
    /// </summary>
    public class EndlessModeTestButton : MonoBehaviour
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        [Tooltip("화면 왼쪽 위에 임시 버튼 띄우기")]
        [SerializeField] private bool showOverlay = true;
#endif

        [Tooltip("켜면 플레이 시작부터 무한 모드")]
        [SerializeField] private bool startInEndless;

        private void Start()
        {
            if (startInEndless) BeginEndless();
        }

        // ───────────── uGUI 버튼 OnClick 에 연결할 수 있는 함수 ─────────────

        public void BeginEndless()
        {
            RunMode.BeginEndless();
            Debug.Log($"[임시 버튼] 무한 모드 선택 (최고 기록 {RunMode.BestText}). [시작]을 눌러 새 게임");
        }

        public void BeginStory()
        {
            RunMode.BeginStory();
            Debug.Log("[임시 버튼] 스토리 모드 선택. [시작]을 눌러 새 게임");
        }

        public void ClearRecord()
        {
            RunMode.ClearRecord();
            Debug.Log("[임시 버튼] 무한 모드 최고 기록 삭제");
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private GUIStyle box;

        // 테스트용 화면 버튼 (IMGUI). 이벤트가 있을 때만 그려져서 Update 를 쓰지 않는다
        private void OnGUI()
        {
            if (!showOverlay) return;
            box ??= new GUIStyle(GUI.skin.box) { alignment = TextAnchor.UpperLeft, fontSize = 13 };

            GUILayout.BeginArea(new Rect(10, 10, 230, 150), box);
            GUILayout.Label(RunMode.Endless
                ? $"무한 모드 · {RunMode.Loop}회차 · 적 체력 x{RunMode.EnemyScale:0.00}"
                : "스토리 모드");
            GUILayout.Label($"최고 기록: {RunMode.BestText}");

            GUILayout.BeginHorizontal();
            GUI.enabled = !RunMode.Endless;
            if (GUILayout.Button("무한 모드")) BeginEndless();
            GUI.enabled = RunMode.Endless;
            if (GUILayout.Button("스토리 모드")) BeginStory();
            GUI.enabled = true;
            GUILayout.EndHorizontal();

            if (GUILayout.Button("기록 지우기")) ClearRecord();
            GUILayout.Label("타이틀에서 고른 뒤 [시작]", GUI.skin.label);
            GUILayout.EndArea();
        }
#endif
    }
}
