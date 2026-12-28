using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GameLab.UI
{
    public sealed partial class UiWorkbench
    {
        const string LiveSave = "GameLab.RunSave.TestDirectory";
        const string Owner = "GameLab.UI.Management.Live";
        const string Examples = "GameLab.UI.Management.Examples";
        const string Game = "Assets/00.Scenes/Main/BuildScene.unity";

        static bool InGallery => SceneManager.sceneCount == 1 &&
            SceneManager.GetActiveScene().path == UiValidation.Path && !PrefabStageUtility.GetCurrentPrefabStage();
        static bool IsLive => !string.IsNullOrEmpty(SessionState.GetString(Owner, "")) &&
            SessionState.GetString(Owner, "") == SessionState.GetString(LiveSave, "");
        static bool Reserved => EditorSceneManager.playModeStartScene ||
            !string.IsNullOrEmpty(SessionState.GetString(LiveSave, "")) ||
            SessionState.GetInt("GameLab.Inventory.Test", 0) != 0;

        [InitializeOnLoadMethod]
        static void InstallManagement()
        {
            EditorApplication.playModeStateChanged -= ManagementMode;
            EditorApplication.playModeStateChanged += ManagementMode;
            if (SessionState.GetString(Owner, "") != "" || SessionState.GetBool(Examples, false))
                EditorApplication.update += CheckReturn;
        }

        static void ManagementMode(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredEditMode)
            {
                CheckReturn();
                return;
            }
            if (state != PlayModeStateChange.ExitingEditMode || Application.isBatchMode ||
                !InGallery || Reserved || SessionState.GetBool(Examples, false)) return;

            // 관리 씬에서 재생할 때만 본편으로 진입한다. 다른 시작 씬과 자동 검사는 그대로 둔다.
            var main = AssetDatabase.LoadAssetAtPath<SceneAsset>(Game);
            if (!main || !Array.Exists(EditorBuildSettings.scenes, s => s.enabled && s.path == Game))
            {
                EditorApplication.isPlaying = false;
                Debug.LogError("빌드 목록에서 본편 시작 씬을 확인하세요.");
                return;
            }
            string folder = Path.GetFullPath(Path.Combine("Library", "GameLabUI", "Management", Guid.NewGuid().ToString("N")));
            SessionState.SetString(Owner, folder);
            EditorApplication.update -= CheckReturn;
            EditorApplication.update += CheckReturn;
            SessionState.SetString(LiveSave, folder);
            EditorSceneManager.playModeStartScene = main;
        }

        // 컴파일 취소 등으로 재생에 들어가지 못한 경우에도 이 창이 설정한 값만 돌려놓는다.
        static void CheckReturn()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isPlaying) return;
            EditorApplication.update -= CheckReturn;
            SessionState.EraseBool(Examples);
            if (SessionState.GetString(Owner, "") == "") return;
            if (IsLive) SessionState.EraseString(LiveSave);
            if (AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene) == Game)
                EditorSceneManager.playModeStartScene = null;
            SessionState.EraseString(Owner);
        }

        static void PlayManagement(bool samples)
        {
            if (!InGallery || Reserved || EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (samples)
            {
                SessionState.SetBool(Examples, true);
                EditorApplication.update -= CheckReturn;
                EditorApplication.update += CheckReturn;
            }
            EditorApplication.EnterPlaymode();
        }

        void LiveControls()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField("본편 UI  ·  별도 저장", EditorStyles.boldLabel);
                if (GUILayout.Button("재생 종료")) EditorApplication.ExitPlaymode();
            }
            if (!show || !show.Run || show.gameObject.scene.path != Game || !show.root)
            {
                EditorGUILayout.HelpBox("게임 화면을 준비하고 있습니다.", MessageType.Info);
                return;
            }
            EditorGUILayout.LabelField(show.active != null ? show.active.title + "   /   " + show.Run.Route :
                show.Run.Route == "battle" ? "전투" : "본편 진행 중");
            EditorGUILayout.HelpBox("게임 화면에서 직접 조작하세요. 타이틀에서는 가방 꾸미기와 영구 강화, 지도에서는 상점과 휴식처를 확인할 수 있습니다. F1로 전투와 보상을 시험할 수 있습니다.", MessageType.Info);
            using (new EditorGUI.DisabledScope(show.root.CapturesGameInput))
            {
                var run = show.Run;
                if (run.Route == "title")
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        if (GUILayout.Button("연습용 재봉실 +100")) run.PreviewUi(RunSession.UiTest.Threads);
                        if (GUILayout.Button("무한 모드 지도 · 650 G")) run.PreviewUi(RunSession.UiTest.Map);
                    }
                    EditorGUILayout.Space();
                    EditorGUILayout.LabelField("미지의 길  ·  새 연습 모험", EditorStyles.boldLabel);
                    for (int i = 1; i <= 6; i++)
                        if (GUILayout.Button(RunSession.RoadLabel(i))) run.PreviewUi(RunSession.UiTest.Road, i);
                }
                else if (run.Route == "map" && run.Endless)
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        if (GUILayout.Button("상점")) run.PreviewUi(RunSession.UiTest.Shop);
                        if (GUILayout.Button("휴식처")) run.PreviewUi(RunSession.UiTest.Rest);
                        if (GUILayout.Button("모험 일지")) run.PreviewUi(RunSession.UiTest.Journal);
                    }
                }
            }
            if (GUILayout.Button("현재 게임 화면 저장"))
            {
                string file = Path.Combine(Folder(), "GameView.png");
                ScreenCapture.CaptureScreenshot(file);
                Debug.Log("게임 화면 저장 요청  " + file);
            }
        }
    }
}
