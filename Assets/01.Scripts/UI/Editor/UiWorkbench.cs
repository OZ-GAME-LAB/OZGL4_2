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
        string selectedRoute=UiShowcase.StartRoute;
        readonly string[] sections={"전체 화면","01 디자인 기준","02 공용 부품","03 말하는 가방","04 전투 HUD","05 탐험과 지도","06 보상과 성장","07 마을과 상점","08 설정과 팝업","09 타이틀과 오프닝","10 효과 갤러리"};
        static bool Matches(int n,string screen)=>n switch{
            1 or 2 or 10=>false,3=>screen=="bag"||screen=="dialogue",
            4=>screen=="battle"||screen=="enemy",5=>screen=="map"||screen=="explore"||screen=="event"||screen=="rest",
            6=>screen=="reward"||screen=="expand"||screen=="result",7=>screen=="village"||screen=="shop"||screen=="forge"||screen=="codex",
            8=>screen=="settings"||screen=="battle",9=>screen=="title"||screen=="opening"||screen=="loading",
            _=>true
        };
        string[] sourceIds;
        string previousFolder;
        void OnProjectChange()=>previousFolder=null;
        void SpecialSection(){
            if(section!=1&&section!=2&&section!=10)return;
            if(!Application.isPlaying&&GUILayout.Button("Scene에서 부품 비교")){
                var cell=show.display.transform.GetChild(show.display.transform.childCount-1);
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
        void OnEnable(){minSize=new Vector2(465,570);}
        void OnDisable(){if(preview)DestroyImmediate(preview);Finish();}
        void OnHierarchyChange(){if(!show)Repaint();}
        void OnGUI()
        {
            if(!show)show=FindFirstObjectByType<UiShowcase>();
            if(!show || !show.display){
                EditorGUILayout.HelpBox("UI 관리 씬을 열면 19개 화면과 세부 상태를 확인할 수 있습니다.",MessageType.Info);
                using(new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode)){
                    if(GUILayout.Button("DEV_UIManagement 열기")&&EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                        EditorSceneManager.OpenScene(UiValidation.Path);
                }
                return;
            }
            var sample=show.samples;
            bool playing=Application.isPlaying&&show.active!=null;
            using(new EditorGUILayout.HorizontalScope()){
                if(GUILayout.Button(playing?"재생 종료":"재생"))EditorApplication.isPlaying=!playing;
                if(GUILayout.Button("전시 전체")&&SceneView.lastActiveSceneView){
                    var canvas=(RectTransform)show.display.transform;
                    var size=Vector2.Scale(canvas.rect.size,canvas.lossyScale);
                    SceneView.lastActiveSceneView.Frame(new Bounds(canvas.TransformPoint(canvas.rect.center),size),false);
                }
                if(GUILayout.Button("참조 검사"))UiValidation.Run();
            }
            if(playing){
                EditorGUILayout.LabelField(show.active.title+"  /  "+show.active.caption,EditorStyles.boldLabel);
                using(new EditorGUILayout.HorizontalScope()){
                    if(GUILayout.Button("초기 상태"))show.Show(show.active.screen);
                    if(GUILayout.Button("다시 보기"))show.Show(show.Current);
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
                            Choice("최고 기록","record");Choice("회차 전환","loop");Choice("엘리트","elite");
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
                        if(GUILayout.Button("62개 캡처")){previous=show.Current;folder=Folder();index=0;Next();}
                    }else if(GUILayout.Button($"중지  {index+1} / 62"))Finish();
                }
                if(preview){
                    var rect=GUILayoutUtility.GetRect(120,158,GUILayout.ExpandWidth(true));
                    GUI.DrawTexture(rect,preview,ScaleMode.ScaleToFit);
                    if(GUILayout.Button("미리보기 닫기"))DestroyImmediate(preview);
                }
            }else EditorGUILayout.HelpBox((show.loopOnPlay?"타이틀부터 자동으로 반복합니다. F5를 누르면 멈춥니다.":(show.startInInventory?"가방":"타이틀")+"에서 시작합니다.")+" 목록에서 화면을 고르면 Scene 뷰에서 해당 위치로 이동합니다.",MessageType.None);
            section=EditorGUILayout.Popup(section,sections);
            query=EditorGUILayout.TextField(query,EditorStyles.toolbarSearchField);
            scroll=EditorGUILayout.BeginScrollView(scroll);SpecialSection();
            string id="";
            foreach(var row in sample.entries){
                if(!Matches(section,row.screen))continue;
                if((row.route+" "+row.title+" "+row.caption).IndexOf(query,System.StringComparison.OrdinalIgnoreCase)<0)continue;
                var panel=System.Array.Find(show.panels,p=>p.screenId==row.screen);
                if(!panel)continue;
                if(id!=row.screen){
                    id=row.screen;
                    using(new EditorGUILayout.HorizontalScope()){
                        EditorGUILayout.LabelField(row.title,EditorStyles.boldLabel);
                        if(GUILayout.Button("원본 열기",GUILayout.Width(90)))AssetDatabase.OpenAsset(PrefabUtility.GetCorrespondingObjectFromSource(panel.gameObject));
                    }
                }
                if(row.route=="bag" && show.display.transform.Find("07B 가방 정리") is Transform desk &&
                    GUILayout.Button("가방 정리 보기",EditorStyles.miniButton)){
                    if(playing)show.Handle("organize");
                    else{
                        Selection.activeGameObject=desk.gameObject;
                        if(SceneView.lastActiveSceneView)SceneView.lastActiveSceneView.Frame(new Bounds(desk.position,new Vector3(16,9,0)),false);
                    }
                }
                if(!playing && row.route=="reward" && show.display.transform.Find("14B 전리품") is Transform loot &&
                    GUILayout.Button("전리품 정리 보기",EditorStyles.miniButton)){
                    Selection.activeGameObject=loot.gameObject;
                    if(SceneView.lastActiveSceneView)SceneView.lastActiveSceneView.Frame(new Bounds(loot.position,new Vector3(16,9,0)),false);
                }
                bool selected=(playing?show.Current:selectedRoute)==row.route;
                if(GUILayout.Button((selected?"●  ":"     ")+row.caption+"    "+row.route,EditorStyles.miniButton)){
                    if(playing)show.Show(row.route);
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
            var file=Path.Combine(batch?folder:Folder(),show.Current.Replace('/','-')+".png");
            UiCapture.Capture(show.root,widths[resolution],heights[resolution],file);
            if(batch)return;
            if(!preview)preview=new Texture2D(2,2){hideFlags=HideFlags.HideAndDontSave};
            preview.LoadImage(File.ReadAllBytes(file));Repaint();
        }
        void Next(){
            show.Show(show.samples.entries[index].route);ready=EditorApplication.timeSinceStartup+1.15;
        }
        void Finish(){
            if(index<0)return;
            index=-1;
            if(show&&Application.isPlaying&&show.active!=null)show.Show(previous);
            Debug.Log("UI 캡처 폴더 "+folder);
        }
        double nextRefresh;
        void Update(){
            if(!show||!show.display||!Application.isPlaying){Finish();return;}
            if(index>=0&&EditorApplication.timeSinceStartup>ready&&!show.root.IsBlocked){
                Capture(true);
                if(++index>=show.samples.entries.Length)Finish();else Next();
            }
            if(EditorApplication.timeSinceStartup>=nextRefresh){Repaint();nextRefresh=EditorApplication.timeSinceStartup+.14;}
        }
    }
}
