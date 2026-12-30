using UnityEngine;
using UnityEditor;
using System.IO;
using UnityEditor.SceneManagement;
namespace GameLab.UI
{
    public sealed partial class UiWorkbench : EditorWindow
    {
        readonly string[] sizes={"1280 × 720","1600 × 900","1920 × 1080","2560 × 1440","2560 × 1080"};
        readonly int[] widths={1280,1600,1920,2560,2560}, heights={720,900,1080,1440,1080};
        int resolution=2,index=-1,section;
        static string Caption(UiExample row)=>row.route switch{
            "result"=>"스토리 클리어", "result/loss"=>"사망", "settings"=>"게임 설정", "battle/menu"=>"전투 중 설정", _=>row.caption
        };
        string selectedRoute=UiShowcase.StartRoute;
        UiExample[] batchRows;
        int titleBookIndex;
        bool previousFromTitle;
        bool TitleBook => show.active.screen=="codex" && show.currentPanel.TryGetComponent<CodexUnlocks>(out var unlocks) && unlocks.account.activeSelf;
        static bool Development(UiExample row) =>
            row.screen is "village" or "dialogue" or "loading" or "explore" or "expand" or "enemy" or "event" or "result" ||
            row.route is "title/en" or "title/again" or "opening/only" || row.screen=="bag" && row.route!="bag";
        bool ShowingDevelopment => section==sections.Length-1;
        void ShowExample(UiExample row,bool development=false,bool fromTitle=false)
        {
            if(row==null)return;
            if(row.route=="bag" && !development){
                show.StopTour();
                show.Show("map");
                show.root.ResetView();
                show.Handle("organize");
            }else if(row.screen=="codex" && !show.Run){
                if(show.active.screen!="codex" || TitleBook!=fromTitle || !show.CanReturn)
                    show.Show(fromTitle?"title":"map");
                show.Show(row.route,true);
            }else show.Show(row.route);
        }
        readonly string[] sections={"프리팹 예시","01 디자인 기준","02 공용 부품","03 가방 정리","04 전투 HUD","05 탐험과 지도","06 보상과 성장","07 상점과 마력 부여","08 설정과 팝업","09 타이틀","10 효과 갤러리","이전 화면과 테스트 자료"};
        static bool Matches(int n,string screen)=>n switch{
            1 or 2 or 10=>false,3=>screen=="bag"||screen=="dialogue",
            4=>screen=="battle"||screen=="enemy",5=>screen=="map"||screen=="explore"||screen=="event"||screen=="rest",
            6=>screen=="reward"||screen=="expand",7=>screen=="village"||screen=="shop"||screen=="forge"||screen=="codex",
            8=>screen=="settings"||screen=="battle",9=>screen=="title"||screen=="opening"||screen=="loading",
            _=>true
        };
        string[] sourceIds;
        string previousFolder;
        void OnProjectChange()=>previousFolder=null;
        void SpecialSection(){
            if(section!=1&&section!=2&&section!=10)return;
            if(!Application.isPlaying&&GUILayout.Button("Scene에서 부품 비교")){
                var cell=show.display.transform.Find("00  기준과 공용 부품");
                if(!cell)return;
                if(SceneView.lastActiveSceneView)SceneView.lastActiveSceneView.Frame(new Bounds(cell.position,new Vector3(16,9,0)),false);
            }
            if(section==10&&Application.isPlaying){
                if(GUILayout.Button("보상과 빛"))show.Show("reward/level");
                if(GUILayout.Button("마나 예약과 조준")){show.Show("battle");show.root.ResetView();show.Pick("blade1");}
                if(GUILayout.Button("휴식과 회복"))show.Show("rest/full");
                if(GUILayout.Button("피격 반동")){show.Show("battle");React(BagReaction.Hurt);}
            }
            if(section==1){
                foreach(var asset in new Object[]{show.root.style,show.root.style.typography,show.root.style.theme,show.root.style.bag,show.root.style.motion,show.root.style.feedback,show.root.style.sounds})
                    if(asset&&GUILayout.Button(asset.name))Selection.activeObject=asset;
                return;
            }
            var path="Assets/02.Prefabs/UI/"+(section==2?"01_Common":"09_Effects");
            if(path!=previousFolder){previousFolder=path;sourceIds=AssetDatabase.FindAssets("t:Prefab",new[]{path});}
            foreach(string id in sourceIds){
                var asset=AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(id));
                if(asset&&asset.name.IndexOf(query,System.StringComparison.OrdinalIgnoreCase)>=0&&GUILayout.Button(asset.name))
                    AssetDatabase.OpenAsset(asset);
            }
        }
        string query="",folder,previous;
        double ready;
        UiShowcase show;
        Vector2 scroll;
        Texture2D preview;
        partial void DemoControls();
        [MenuItem("GameLab/UI/쇼케이스")]
        static void Open()=>GetWindow<UiWorkbench>("UI 관리");
        void OnEnable(){minSize=new Vector2(465,570);controls=false;}
        void OnDisable(){if(preview)DestroyImmediate(preview);Finish();}
        void OnHierarchyChange(){if(!show)Repaint();}
        void OnGUI()
        {
            if(!show)show=FindFirstObjectByType<UiShowcase>();
            if (IsLive && EditorApplication.isPlaying) { LiveControls(); return; }
            if(!show || !show.display){
                EditorGUILayout.HelpBox("UI 관리 씬에서 본편을 재생하거나 프리팹을 개별 검사할 수 있습니다.",MessageType.Info);
                using(new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode)){
                    if(GUILayout.Button("DEV_UIManagement 열기")&&EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                        EditorSceneManager.OpenScene(UiValidation.Path);
                }
                return;
            }
            var sample=show.samples;
            if(!sample||sample.entries==null){EditorGUILayout.HelpBox("화면 예시를 연결해 주세요.",MessageType.Warning);return;}
            bool playing=Application.isPlaying&&show.active!=null;
            using(new EditorGUILayout.HorizontalScope()){
                if (EditorApplication.isPlaying)
                {
                    if (GUILayout.Button("예시 재생 종료")) EditorApplication.ExitPlaymode();
                }
                else using (new EditorGUI.DisabledScope(!InGallery || Reserved || EditorApplication.isPlayingOrWillChangePlaymode))
                {
                    if (GUILayout.Button("본편 UI 재생")) PlayManagement(false);
                    if (GUILayout.Button("개발용 예시 재생")) PlayManagement(true);
                }
                if(GUILayout.Button("전시 전체")&&SceneView.lastActiveSceneView){
                    var canvas=(RectTransform)show.display.transform;
                    var size=Vector2.Scale(canvas.rect.size,canvas.lossyScale);
                    SceneView.lastActiveSceneView.Frame(new Bounds(canvas.TransformPoint(canvas.rect.center),size),false);
                }
                if(GUILayout.Button("참조 검사"))UiValidation.Run();
            }
            EditorGUILayout.HelpBox(playing ? "개발용 예시입니다. 본편의 저장 정보와 세부 연출은 포함하지 않습니다." : "본편 UI 재생은 빌드 씬을 별도 저장 경로로 엽니다. 아래 목록은 배치와 입력을 확인하는 프리팹 예시입니다.", MessageType.Info);
            if(playing){
                EditorGUILayout.LabelField(show.active.title+"  /  "+Caption(show.active),EditorStyles.boldLabel);
                using(new EditorGUILayout.HorizontalScope()){
                    if(GUILayout.Button("초기 상태"))ShowExample(show.samples.Resolve(show.active.screen),ShowingDevelopment,TitleBook);
                    if(GUILayout.Button("다시 보기"))ShowExample(show.active,ShowingDevelopment,TitleBook);
                    show.repeat=GUILayout.Toggle(show.repeat,"대사 반복");
                    show.root.reduceMotion=GUILayout.Toggle(show.root.reduceMotion,"동작 줄이기");
                    show.root.muted=GUILayout.Toggle(show.root.muted,"음소거");
                }
                if(GUILayout.Button(show.Touring?"자동 진행 멈춤   F5":"처음부터 자동 진행   F5")){
                    if(show.Touring)show.StopTour();else show.StartTour();
                }
                show.speed=EditorGUILayout.Slider("재생 속도",show.speed,.25f,2);
                if(!show.hideControls)DemoControls();
                if (!show.Run && show.TryGetComponent<UiRehearsal>(out var samples))
                {
                    void Choice(string label,string key)
                    {
                        if(GUILayout.Button(label)) samples.PreviewChallenge(show,key);
                    }
                    using(new EditorGUI.DisabledScope(show.root.CapturesGameInput))
                    {
                        using(new EditorGUILayout.HorizontalScope()){
                            Choice("타이틀 도감","titleCodex");Choice("모험 중 도감","runCodex");
                            Choice("영구 강화","growth");
                            using(new EditorGUI.DisabledScope(!TitleBook && show.Current!="title"))
                                Choice("연습용 재봉실 +20","codexCredit");
                        }
                        using(new EditorGUILayout.HorizontalScope()){
                            Choice("스토리 첫 지도","story");Choice("무한 첫 지도","endless");Choice("무한 전투","infiniteFight");
                            Choice("소리 설정","audio");
                            using(new EditorGUI.DisabledScope(show.active.screen is not ("village" or "shop" or "forge" or "map")))
                                Choice("모험 일지","journal");
                        }
                        using(new EditorGUILayout.HorizontalScope()){
                            Choice("무한 최고 기록","record");Choice("회차 전환","loop");Choice("엘리트","elite");
                            Choice("투기장","arena");Choice("2승 정산","round");
                        }
                        using(new EditorGUILayout.HorizontalScope()){
                            EditorGUILayout.LabelField("엔딩",GUILayout.Width(48));
                            Choice("우정","bread");Choice("해방","release");Choice("포식","hunger");Choice("생환","survivor");
                        }
                    }
                }
                using(new EditorGUILayout.HorizontalScope()){
                    resolution=EditorGUILayout.Popup(resolution,sizes);
                    if(index<0){
                        if(GUILayout.Button("크기 확인"))Capture(false);
                        using(new EditorGUI.DisabledScope(ShowingDevelopment || show.root.CapturesGameInput)){
                            if(GUILayout.Button("개발 예시 캡처")){
                                var rows=new System.Collections.Generic.List<UiExample>(sample.entries);
                                rows.RemoveAll(Development);
                                titleBookIndex=rows.FindIndex(r=>r.route=="codex");
                                if(titleBookIndex>=0)rows.Insert(titleBookIndex,rows[titleBookIndex]);
                                batchRows=rows.ToArray();previousFromTitle=TitleBook;
                                show.StopTour();previous=show.Current;folder=Folder();index=0;Next();
                            }
                        }
                    }else if(GUILayout.Button($"중지  {index+1} / {batchRows.Length}"))Finish();
                }
                if(preview){
                    var rect=GUILayoutUtility.GetRect(120,158,GUILayout.ExpandWidth(true));
                    GUI.DrawTexture(rect,preview,ScaleMode.ScaleToFit);
                    if(GUILayout.Button("미리보기 닫기"))DestroyImmediate(preview);
                }
            }else EditorGUILayout.HelpBox((show.loopOnPlay?"타이틀부터 자동으로 반복합니다. F5를 누르면 멈춥니다.":(show.startInInventory?"가방":"타이틀")+"에서 시작합니다.")+" 목록에서 화면을 고르면 Scene 뷰에서 해당 위치로 이동합니다.",MessageType.None);
            EditorGUILayout.Space(5);
            using(new EditorGUILayout.HorizontalScope()){
                section=EditorGUILayout.Popup(section,sections);
                if(GUILayout.Button("예시 목록",GUILayout.Width(76))){section=0;query="";scroll=Vector2.zero;}
            }
            query=EditorGUILayout.TextField(query,EditorStyles.toolbarSearchField);
            scroll=EditorGUILayout.BeginScrollView(scroll);SpecialSection();
            string id="";
            foreach(var row in sample.entries){
                bool sorting=!ShowingDevelopment && row.route=="bag";
                if(ShowingDevelopment){
                    if(!Development(row) && row.route!="bag")continue;
                }else if(Development(row) || !Matches(section,row.screen))continue;
                string title=sorting?"가방 정리":row.title;
                if((row.route+" "+title+" "+Caption(row)).IndexOf(query,System.StringComparison.OrdinalIgnoreCase)<0)continue;
                var panel=System.Array.Find(show.panels,p=>p.screenId==row.screen);
                if(!panel)continue;
                if(id!=row.screen){
                    id=row.screen;
                    EditorGUILayout.Space(5);
                    using(new EditorGUILayout.HorizontalScope()){
                        EditorGUILayout.LabelField(title,EditorStyles.boldLabel);
                        if(!sorting && GUILayout.Button("원본 열기",GUILayout.Width(90)))AssetDatabase.OpenAsset(PrefabUtility.GetCorrespondingObjectFromSource(panel.gameObject));
                    }
                }
                if(sorting){
                    var desk=show.display.transform.Find("07B 가방 정리");
                    if(!desk || !GUILayout.Button("임시 보관대 보기",EditorStyles.miniButton))continue;
                    if(playing)ShowExample(row);
                    else{
                        Selection.activeGameObject=desk.gameObject;
                        if(SceneView.lastActiveSceneView)SceneView.lastActiveSceneView.Frame(new Bounds(desk.position,new Vector3(16,9,0)),false);
                    }
                    continue;
                }
                if(!playing && row.route=="reward" && show.display.transform.Find("14B 전리품") is Transform loot &&
                    GUILayout.Button("전리품 정리 보기",EditorStyles.miniButton)){
                    Selection.activeGameObject=loot.gameObject;
                    if(SceneView.lastActiveSceneView)SceneView.lastActiveSceneView.Frame(new Bounds(loot.position,new Vector3(16,9,0)),false);
                }
                bool selected=(playing?show.Current:selectedRoute)==row.route;
                if(GUILayout.Button((selected?"●  ":"     ")+Caption(row)+"    "+row.route,EditorStyles.miniButton)){
                    if(playing)ShowExample(row,ShowingDevelopment,TitleBook);
                    else{
                        selectedRoute=row.route;
                        Selection.activeGameObject=panel.gameObject;
                        if(SceneView.lastActiveSceneView)SceneView.lastActiveSceneView.Frame(new Bounds(panel.transform.position,new Vector3(16,9,0)),false);
                    }
                }
            }
            EditorGUILayout.EndScrollView();
        }
        static string Folder(){
            var dir=Path.Combine(Path.GetFullPath("Library"),"GameLabUI",System.DateTime.Now.ToString("yyyyMMdd-HHmmss-fff"));
            Directory.CreateDirectory(dir);return dir;
        }
        void Capture(bool batch){
            var route=(batch?batchRows[index].route:show.Current).Replace('/','-');
            var file=Path.Combine(batch?folder:Folder(),"sample-"+(TitleBook?"title-":"")+route+".png");
            UiCapture.Capture(show.root,widths[resolution],heights[resolution],file);
            if(batch)return;
            if(!preview)preview=new Texture2D(2,2){hideFlags=HideFlags.HideAndDontSave};
            preview.LoadImage(File.ReadAllBytes(file));Repaint();
        }
        void Next(){
            ShowExample(batchRows[index],fromTitle:index==titleBookIndex);ready=EditorApplication.timeSinceStartup+1.15;
        }
        void Finish(){
            if(index<0)return;
            index=-1;
            if(show&&Application.isPlaying&&show.active!=null)ShowExample(show.samples.Resolve(previous),fromTitle:previousFromTitle);
            Debug.Log("UI 캡처 폴더 "+folder);
        }
        double nextRefresh;
        void Update(){
            if (IsLive && Application.isPlaying) { if(EditorApplication.timeSinceStartup>=nextRefresh){Repaint();nextRefresh=EditorApplication.timeSinceStartup+.2;} return; }
            if(!show||!show.display||!Application.isPlaying){Finish();return;}
            if(index>=0&&EditorApplication.timeSinceStartup>ready&&!show.root.IsBlocked){
                Capture(true);
                if(++index>=batchRows.Length)Finish();else Next();
            }
            if(EditorApplication.timeSinceStartup>=nextRefresh){Repaint();nextRefresh=EditorApplication.timeSinceStartup+.14;}
        }
    }
}
