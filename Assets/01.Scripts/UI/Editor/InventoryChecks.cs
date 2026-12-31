using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using Object=UnityEngine.Object;

namespace GameLab.UI
{
    // The interactive runner only operates on an idle, saved UI test scene. It never opens or saves scenes.
    public static partial class InventoryChecks
    {
        const string Key="GameLab.Inventory.Test";
        static string Output=>Application.isBatchMode?Environment.GetEnvironmentVariable("GAMELAB_INVENTORY_OUTPUT"):
            SessionState.GetString(Key+".path","");
        static void Record(string line)
        {
            if(Application.isBatchMode)Debug.Log(line);
            else File.AppendAllText(Output+".log",line+Environment.NewLine);
        }
        static void Failed(Exception ex){
            if(!Application.isBatchMode)Record(ex.ToString());
            Debug.LogException(ex);
        }
        static double start;
        const float ExpectedItemInset=2.4f;
        const float ExpectedSlotGap=2.4f;
        static int step;
        static bool? previousBackground;
        static void Check(bool ok,string message){
            if(!ok)throw new InvalidOperationException("Inventory: "+message);
            Record("BAG_CHECK "+message);
        }
        static void CheckExpansionFit(BagGrid grid)
        {
            CheckSlotArt(grid.content);
            var viewport=grid.scroll.viewport;
            var min=new Vector2(float.PositiveInfinity,float.PositiveInfinity);
            var max=-min;
            foreach(RectTransform cell in grid.content){
                if(!cell.gameObject.activeSelf || !cell.TryGetComponent<UnityEngine.UI.Button>(out _) ||
                   cell.GetComponent<BagItemView>())continue;
                min=Vector2.Min(min,viewport.InverseTransformPoint(cell.TransformPoint(cell.rect.min)));
                max=Vector2.Max(max,viewport.InverseTransformPoint(cell.TransformPoint(cell.rect.max)));
            }
            var gap=viewport.rect.size-(max-min);
            Check(((min+max)*.5f-viewport.rect.center).sqrMagnitude<.01f && gap.x>=0 && gap.y>=0 &&
                Mathf.Min(gap.x,gap.y)<=ExpectedSlotGap+.1f,"growth cells centred and fitted to visible bounds");
        }

        public static void Run()
        {
            if(!Application.isBatchMode || string.IsNullOrEmpty(Output))throw new InvalidOperationException();
            EditorSceneManager.OpenScene(UiValidation.Path);
            Begin();
        }
        [MenuItem("GameLab/UI/인벤토리 입력 검사")]
        static void RunHere()=>RunChecks(false);
        [MenuItem("GameLab/UI/전리품 동작 캡처")]
        static void CaptureMotion()=>RunChecks(true);
        [MenuItem("GameLab/UI/아이템 강화 캡처")]
        static void CaptureEnhancement()=>RunChecks(false,true);
        static void RunChecks(bool frames,bool enhancement=false)
        {
            if(Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isPlaying ||
                EditorApplication.isPaused || EditorApplication.isCompiling || EditorApplication.isUpdating ||
                SessionState.GetInt(Key,0)!=0 || PrefabStageUtility.GetCurrentPrefabStage()!=null ||
                SceneManager.sceneCount!=1 || SceneManager.GetActiveScene().path!=UiValidation.Path ||
                SceneManager.GetActiveScene().isDirty || EditorSceneManager.playModeStartScene){
                Debug.LogWarning("INVENTORY_SKIPPED — save and open DEV_UIManagement alone in idle Edit Mode.");
                return;
            }
            var folder=Directory.CreateDirectory("Library/GameLabUI/InventoryChecks");
            SessionState.SetBool(Key+".frames",frames);
            SessionState.SetBool(Key+".enhancement",enhancement);
            SessionState.SetString(Key+".path",Path.Combine(folder.FullName,DateTime.Now.ToString("yyyyMMdd-HHmmssfff")));
            Record("INVENTORY_BEGIN "+System.Diagnostics.Process.GetCurrentProcess().Id+" "+SceneManager.GetActiveScene().path);
            Begin();
        }
        static void CheckSlotArt(Transform parent)
        {
            // Seven source pixels on each side of the sliced slot are shadow, not the rim.
            var groups=parent.GetComponentsInChildren<UnityEngine.UI.Image>()
                .Where(i=>i.name=="tile" && i.type==UnityEngine.UI.Image.Type.Sliced)
                .GroupBy(i=>i.transform.parent.parent);
            int count=0;
            foreach(var group in groups){
                var first=(RectTransform)group.First().transform.parent;
                var pitch=first.rect.size+Vector2.one*ExpectedSlotGap;
                var used=new HashSet<Vector2Int>();
                foreach(var image in group){
                    var tile=image.rectTransform;
                    var cell=(RectTransform)tile.parent;
                    var offset=(Vector2)(cell.localPosition-first.localPosition);
                    var index=Vector2Int.RoundToInt(offset/pitch);
                    if(!used.Add(index) || (offset-(Vector2)index*pitch).sqrMagnitude>.001f ||
                        (cell.rect.size-(pitch-Vector2.one*ExpectedSlotGap)).sqrMagnitude>.001f)
                        throw new InvalidOperationException($"Uneven slot spacing in {group.Key.name} at {offset}, pitch {pitch}");
                    float padding=7f/(image.pixelsPerUnit*image.pixelsPerUnitMultiplier);
                    var min=cell.InverseTransformPoint(tile.TransformPoint(tile.rect.min+Vector2.one*padding));
                    var max=cell.InverseTransformPoint(tile.TransformPoint(tile.rect.max-Vector2.one*padding));
                    if(((Vector2)min-cell.rect.min).sqrMagnitude>.001f || ((Vector2)max-cell.rect.max).sqrMagnitude>.001f)
                        throw new InvalidOperationException($"Slot art does not match {cell.name} at {cell.anchoredPosition}, scale {tile.localScale}, padding {padding}");
                    count++;
                }
            }
            Check(count>0,"slot art matches cells "+parent.name+" "+count);
        }

        static void CheckGallery(UiShowcase show)
        {
            var gallery=show.display;
            var scaler=gallery.GetComponent<UnityEngine.UI.CanvasScaler>();
            var game=show.root.GetComponent<UnityEngine.UI.CanvasScaler>();
            Check(scaler && scaler.referencePixelsPerUnit==game.referencePixelsPerUnit &&
                scaler.referenceResolution==game.referenceResolution,"gallery and game sprite density");
            int tested=0;
            foreach(var shape in gallery.GetComponentsInChildren<BagFootprint>()){
                if(!shape.HasShape)continue;
                var rect=shape.item.frame.rectTransform.rect;
                using var mesh=new UnityEngine.UI.VertexHelper();
                shape.ModifyMesh(mesh);
                var lo=Vector2.positiveInfinity;
                var hi=Vector2.negativeInfinity;
                UIVertex vertex=default;
                for(int i=0;i<mesh.currentVertCount;i++){
                    mesh.PopulateUIVertex(ref vertex,i);
                    lo=Vector2.Min(lo,vertex.position);
                    hi=Vector2.Max(hi,vertex.position);
                }
                Check((lo-rect.min).sqrMagnitude<.001f && (hi-rect.max).sqrMagnitude<.001f,
                    "gallery footprint bounds "+shape.name);
                tested++;
            }
            Check(tested>0,"gallery includes shaped items");
            CheckSlotArt(gallery.transform);
        }

        static void Begin()
        {
            var show=Object.FindFirstObjectByType<UiShowcase>();
            Check(show && show.inventory && show.testBag && show.testLevel,"scene references");
            var lib=show.inventory.library;
            var errors=new List<string>();
            int prefabs=UiValidation.Inspect(errors);
            Check(errors.Count==0,"UI references "+prefabs+" "+string.Join(", ",errors.Take(3)));
            CheckGallery(show);
            var tooltip=show.tooltip.GetComponentInChildren<BattleItemTip>(true);
            var battleTip=show.panels.Where(p=>p.battle).Select(p=>p.battle.GetComponentInChildren<BattleItemTip>(true)).FirstOrDefault(t=>t);
            Check(tooltip && tooltip.mainTexture && !tooltip.raycastTarget && battleTip &&
                PrefabUtility.GetCorrespondingObjectFromOriginalSource(tooltip)==PrefabUtility.GetCorrespondingObjectFromOriginalSource(battleTip),
                "one item card prefab in combat and inventory");
            var exit = show.panels.Single(p => p.screenId == "title").Find("panel_vellum_0");
            var cover = exit.graphic;
            var crescent = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/05.Art/UI/Leather/ExitPanel.asset");
            Check(exit.usePrefabLayout && crescent && cover.sprite == crescent &&
                cover.type == UnityEngine.UI.Image.Type.Sliced &&
                crescent.border == new Vector4(353,300,353,300) &&
                cover.TryGetComponent<OrnamentedFrame>(out var trim) && trim.enabled &&
                trim.centerPixels == new Vector2(206,0),"exit keeps the crescent and corner trim at native scale");
            Check(show.inventory.ground && show.inventory.mat.sprite && show.inventory.picks.Length==6 &&
                show.inventory.picks.All(p=>p && p.icon && p.surface),"ground and pickup references");
            var database=AssetDatabase.LoadAssetAtPath<ItemDatabase>("Assets/03.Data/ItemDatabase.asset");
            Check(database && lib.entries.Count(a=>!a.item.Data.IsTierWeapon)==78 && lib.daggerFaces && lib.diceFaces && lib.entries.Count(a=>a.item.Data.IsTierWeapon)==24 && database.Items.Count==lib.entries.Length && lib.entries.Select(a=>a.item).Distinct().Count()==lib.entries.Length &&
                lib.entries.All(a=>!a.preview && a.item && a.sprite && a.item.Icon==a.sprite &&
                    a.model && a.modelMaterial && database.Find(a.item.Data.id)==a.item)
                && lib.backgrounds.Length==3 && lib.backgrounds.All(s=>s) && lib.enhancement.All(m=>m && !ShaderUtil.ShaderHasError(m.shader)),"library");
            Check(lib.entries.Take(24).GroupBy(x=>x.item.Data.tier).Count(g=>g.Count()==8)==3,"tier counts");
            var pocket=show.panels.Single(p=>p.screenId=="bag").bag.grid.itemPrefab.frame;
            var frames=show.inventory.samples.Select(s=>s.frame).Append(show.inventory.backing).Append(pocket);
            Check(frames.All(f=>f.sprite==lib.neutral && f.GetComponent<InventoryLining>() && f.material==pocket.material)
                && pocket.material.HasProperty("_Support") && pocket.material.HasProperty("_Event") && !ShaderUtil.ShaderHasError(pocket.material.shader),
                "bag, shelf and detail share one trim and lining material");
            var links=show.inventory.links;
            Check(links && links.GetComponent<CanvasRenderer>() && !links.raycastTarget &&
                links.material.shader.name=="GameLab/UI/InventoryLinks" && !ShaderUtil.ShaderHasError(links.material.shader),
                "link overlay has renderer, material and no pointer target");
            Check(!EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling,"editor idle");
            SessionState.SetInt(Key,1);
            Listen();
            EditorApplication.EnterPlaymode();
        }
        [InitializeOnLoadMethod]
        static void Listen()
        {
            if(SessionState.GetInt(Key,0)==0)return;
            EditorApplication.playModeStateChanged-=OnState;
            EditorApplication.playModeStateChanged+=OnState;
        }
        static void OnState(PlayModeStateChange state)
        {
            if(state==PlayModeStateChange.ExitingPlayMode){
                if(previousBackground.HasValue){
                    Application.runInBackground=previousBackground.Value;
                    previousBackground=null;
                }
                EditorApplication.update-=Tick;
                EditorApplication.update-=DriveInputs;
                EndInputs();
            }
            if(state==PlayModeStateChange.EnteredPlayMode){
                // Editor updates keep running when an unfocused Game View stops advancing frames.
                previousBackground=Application.runInBackground;
                Application.runInBackground=true;
                step=0;
                start=EditorApplication.timeSinceStartup;
                EditorApplication.update+=Tick;
            }
            if(state==PlayModeStateChange.EnteredEditMode){
                EditorApplication.playModeStateChanged-=OnState;
                EditorApplication.update+=Finish;
            }
        }
        static void Finish()
        {
            EditorApplication.update-=Finish;
            bool ok=SessionState.GetInt(Key,0)==2 && !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isPlaying;
            SessionState.EraseInt(Key);
            SessionState.EraseBool(Key+".frames");
            SessionState.EraseBool(Key+".enhancement");
            ok &= SceneManager.GetActiveScene().path==UiValidation.Path && !SceneManager.GetActiveScene().isDirty;
            Record("INVENTORY_RETURN "+ok+" playing="+EditorApplication.isPlaying+" changing="+EditorApplication.isPlayingOrWillChangePlaymode+
                " compiling="+EditorApplication.isCompiling+" updating="+EditorApplication.isUpdating+" dirty="+SceneManager.GetActiveScene().isDirty);
            if(Application.isBatchMode)EditorApplication.Exit(ok?0:1);
            else {
                Debug.Log("INVENTORY_RETURN "+ok+" "+Output+".log");
                SessionState.EraseString(Key+".path");
            }
        }
        static Vector2 FreePoint(InventoryDesk desk,InventoryPickButton moving)
        {
            var floor=desk.floor;
            var best=Vector2.zero;
            float max=float.NegativeInfinity;
            for(int y=105;y<floor.rect.height-100;y+=40)
            for(int x=111;x<floor.rect.width-100;x+=40){
                var pos=new Vector2(x,-y);
                var score=desk.picks.Where(p=>p.gameObject.activeSelf).Min(p=>
                    (pos-((RectTransform)p.transform).anchoredPosition).magnitude-
                    (p==moving?170:p.Extent.magnitude*.5f));
                if(score>max){max=score;best=pos;}
            }
            return RectTransformUtility.WorldToScreenPoint(null,floor.TransformPoint(best+new Vector2(floor.rect.xMin,floor.rect.yMax)));
        }

        static void Tick()
        {
            if(EditorApplication.timeSinceStartup-start < (step==0?1.1:.37))return;
            try {
                var ui=Object.FindFirstObjectByType<UiShowcase>();
                if(ui.root.transition && ui.root.transition.alpha>0 && EditorApplication.timeSinceStartup-start<3)return;
                start=EditorApplication.timeSinceStartup;
                if(step==0 && ui.Current!="bag"){
                    Check(ui.Touring && ui.Current=="title","automatic tour starts on title");
                    ui.Show("bag");
                    Check(!ui.Touring,"manual navigation stops tour");
                    return;
                }
                var d=ui.inventory;
                var grid=ui.Bag.grid;
                var bag=d.Model;
                var first=grid.Items[0];
                var sword=bag.Items[0];
                var evt=new PointerEventData(EventSystem.current){button=PointerEventData.InputButton.Left};
                Vector2 At(BagItemView v,Vector2 off){
                    var t=(RectTransform)v.transform;
                    var canvas=ui.root.GetComponent<Canvas>();
                    return RectTransformUtility.WorldToScreenPoint(canvas.renderMode==RenderMode.ScreenSpaceOverlay?null:canvas.worldCamera,t.TransformPoint(t.rect.center+off*grid.CellStep));
                }
                void Capture(string name,int w=1920,int h=1080)=>UiCapture.Capture(ui.root,w,h,Output+"-"+name+".png");
                BagItemView Ray(Vector2 point){
                    var results=new List<RaycastResult>();
                    EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current){position=point},results);
                    return results.Count==0?null:results[0].gameObject.GetComponentInParent<BagItemView>();
                }
                switch(step++){
                    case 0:
                        Check(SceneManager.GetActiveScene().path==UiValidation.Path && ui.Current=="bag" && d.gameObject.activeInHierarchy && ui.Bag.gameObject.activeInHierarchy,"active desk");
                        var screen=(RectTransform)ui.currentPanel.transform;
                        Check(screen.rect.size==ui.root.screens.rect.size && screen.anchoredPosition==Vector2.zero &&
                            screen.localScale==Vector3.one,"active panel fills screen without extra scaling");
                        Check(bag.OpenCount==12 && bag.UsedCount==8 && d.Actions.Bonus(sword)==2,"initial placement and adjacency");
                        Check(Ray(At(first,Vector2.zero))==first,"bag pointer target");
                        Check(first.highlight.GetComponent<InventorySelection>(),"selection variant");
                        Check(d.Selected==null && !first.highlight.enabled,"initially unselected");
                        Capture("Start");
                        CheckLining(first.frame,1);
                        CheckLining(grid.Items[1].frame,3);
                        CheckLining(grid.Items[3].frame,4);
                        for(int page=0;page<4;page++){
                            d.Page(page);
                            Canvas.ForceUpdateCanvases();
                            foreach(var slot in d.samples.Where(s=>s.button.gameObject.activeSelf))
                                CheckLining(slot.frame,1+(int)d.library.entries[page*8+Array.IndexOf(d.samples,slot)].item.Data.category);
                        }
                        d.Page(0);
                        Check(true,"shelf and bag gradients by item category");
                        CheckFrameScale(d.use.image);
                        CheckFrameScale(d.enhance.image);
                        Check(true,"side studs keep their source ratio");
                        grid.Items[1].button.onClick.Invoke();
                        Check(first.Linked && !grid.Items[2].Linked && d.status.text.Contains("1개"),"gem links and count");
                        d.links.Advance(.28f);
                        Capture("Linked");
                        CheckLinkPaths(d.links,2);
                        Check(d.links.MarkerCount==1 && d.links.canvasRenderer.GetMesh().vertexCount>4 &&
                            Ray(At(first,Vector2.zero))==first,"one contact without blocking the linked weapon");
                        CheckLining(d.backing,3);
                        var linkedCorners=first.highlight.canvasRenderer.GetMesh().colors32;
                        var selectedCorners=grid.Items[1].highlight.canvasRenderer.GetMesh().colors32;
                        Check(linkedCorners.Any(c=>c.g>c.r && c.a>0) && selectedCorners.Any(c=>c.r>c.g && c.a>0),
                            "linked and selected corners retain distinct accents");
                        d.links.Advance(.6f);
                        grid.Items[1].OnPointerEnter(evt);
                        grid.Items[1].OnPointerExit(evt);
                        Canvas.ForceUpdateCanvases();
                        Check(!d.links.Sweeping && d.links.canvasRenderer.GetMesh().vertexCount==4,
                            "one pass leaves a single stationary contact after repeat hover");
                        first.button.onClick.Invoke();
                        first.OnPointerEnter(evt);
                        Check(ui.tooltip.panel.gameObject.activeSelf,"hover");
                        CheckPointerTip(ui,(RectTransform)first.transform);
                        Capture("Hover");
                        first.OnPointerExit(evt);
                        var sample=d.samples[7].button;
                        sample.OnPointerEnter(evt);
                        Check(ui.tooltip.panel.gameObject.activeSelf && ui.tooltip.title.text.Contains("녹옥"),"shelf hover");
                        sample.OnPointerExit(evt);
                        Check(!ui.tooltip.panel.gameObject.activeSelf,"shelf exit");
                        first.button.onClick.Invoke();
                        Check(d.Selected==null && !first.highlight.enabled,"click again clears selection");
                        Check(!d.links.enabled && d.links.MarkerCount==0,"selection clears link light");
                        bool motion=ui.root.reduceMotion;
                        try{
                            ui.root.reduceMotion=true;
                            grid.Items[1].OnPointerEnter(evt);
                            Check(d.links.MarkerCount==1 && !d.links.Sweeping,"reduced motion keeps only the contact");
                            grid.Items[1].OnPointerExit(evt);
                        }finally{ui.root.reduceMotion=motion;}
                        first.button.onClick.Invoke();
                        d.use.onClick.Invoke();
                        Check(d.Target.Mana==4 && d.Target.Enemy==75,"use with adjacent bonus");
                        evt.position=At(first,Vector2.down*.5f);
                        evt.scrollDelta=Vector2.up;
                        ExecuteEvents.Execute(first.gameObject,evt,ExecuteEvents.scrollHandler);
                        Check(sword.Size==new Vector2Int(2,1) && sword.Data.Data.width==1,"wheel rotation");
                        break;
                    case 1:
                        evt.pressPosition=At(first,Vector2.right*.5f);
                        evt.position=evt.pressPosition;
                        first.OnBeginDrag(evt);
                        Check(ui.root.Dragging,"begin drag");
                        Check(!d.links.enabled,"drag clears link light");
                        evt.position=At(first,new Vector2(0,-1));
                        first.OnDrag(evt);first.OnEndDrag(evt);
                        Check(!ui.root.Dragging && sword.Position==new Vector2Int(0,2),"center snap drop");
                        Check(!bag.TryMove(sword,Vector2Int.zero) && sword.Position.y==2,"reject overlap");
                        evt.pressPosition=evt.position=At(first,Vector2.zero);
                        first.OnBeginDrag(evt);
                        Check(ui.root.Cancel() && !ui.root.Dragging,"cancel drag");
                        first.button.onClick.Invoke();
                        Capture("Rank0");
                        for(int rank=1;rank<=3;rank++){
                            d.enhance.onClick.Invoke();
                            var fx=d.library.enhancement[rank-1];
                            Check(sword.Enhancement==rank && first.icon.material==fx && d.portrait.material==fx &&
                                fx.GetFloat("_Rank")==rank && !ShaderUtil.ShaderHasError(fx.shader),"rank effect "+rank);
                            foreach(var image in new[]{first.icon,d.portrait}){
                                var light=image.GetComponentInChildren<InventoryRadiance>();
                                Check(light && !light.raycastTarget,"enhancement layer "+image.name+" "+rank);
                                light.Advance(.31f);
                            }
                            Capture("Rank"+rank);
                        }
                        first.OnPointerEnter(evt);
                        Check(ui.tooltip.icon.material==d.library.enhancement[2],"tooltip shows enhancement");
                        Capture("RankHover");
                        first.OnPointerExit(evt);
                        evt.position=evt.pressPosition=At(first,Vector2.zero);
                        first.OnBeginDrag(evt);
                        d.AdvancePresentation(.28f);
                        Check(d.Lifted.model.GetComponent<UnityEngine.UI.RawImage>().material==d.library.enhancement[2],
                            "enhanced grip uses same effect");
                        Check(SourceVisible(first,false) && first.badge.canvasRenderer.GetInheritedAlpha()==0 &&
                            !first.icon.GetComponentInChildren<InventoryRadiance>() &&
                            !grid.PreviewImage.GetComponentInChildren<InventoryRadiance>() && d.library.Effect(3,true)==null,
                            "no underlay on drag or reduced effects");
                        Capture("RankGrip");
                        ui.root.Cancel();
                        Check(SourceVisible(first,true) && first.badge.isActiveAndEnabled &&
                            first.badge.canvasRenderer.GetInheritedAlpha()>0 && first.icon.GetComponentInChildren<InventoryRadiance>(),
                            "cancel restores trim, rank and glow");
                        first.button.onClick.Invoke();
                        Check(sword.Enhancement==3 && first.icon.material==d.library.enhancement[2],"enhance");
                        d.tabs[2].onClick.Invoke();
                        Capture("Enhanced");
                        d.expand.onClick.Invoke();
                        Check(d.Expanding && bag.PendingCells==3,"level up");
                        Capture("Choices");
                        break;
                    case 2:
                        foreach(var p in new[]{new Vector2Int(0,3),new Vector2Int(1,3),new Vector2Int(2,3)}){
                            int index=bag.ExpansionCandidates().IndexOf(p);
                            Check(index>=0,"expansion candidate");
                            grid.content.GetChild(bag.OpenCount+bag.ExpansionSelection.Count+index).GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                        }
                        Capture("Expand");
                        ui.Handle("action");
                        Check(!d.Expanding && bag.OpenCount==15,"confirm expansion");
                        grid.Items[3].button.onClick.Invoke();d.use.onClick.Invoke();
                        Check(bag.Items.Count==3 && d.Target.Health==40,"consume one");
                        d.reset.onClick.Invoke();
                        // Check the hollow corner and the link sweep with unequal horizontal and vertical steps.
                        bag.ResetGrid(4,4);
                        Check(grid.CellStep.x>grid.CellStep.y && grid.capacity.fontSize==15f,"compact storage heading on wide cells");
                        d.tabs[2].onClick.Invoke();
                        d.samples[2].button.onClick.Invoke();
                        var scythe=bag.Items[0];
                        var scytheModel=d.library.Find(scythe.Data).model;
                        var center=scytheModel.bounds.center;
                        Check(scytheModel.vertices.Where(v=>v.y<center.y).Average(v=>v.x)<center.x,
                            "model stem aligns with occupied column");
                        Check(bag.UsedCount==4 && bag.ItemAt(Vector2Int.one)==null,"shape gap");
                        Check(bag.TryAddAt(d.library.entries[13].item,Vector2Int.one,out var gem),"nest gem");
                        Check(d.Actions.Bonus(scythe)==2,"one bonus per gem");
                        d.Choose(scythe.Uid.ToString());
                        d.Enhance();d.Enhance();
                        d.samples[1].button.onClick.Invoke();
                        d.samples[4].button.onClick.Invoke();
                        d.Choose(scythe.Uid.ToString());
                        // Inspect the moving path before the editor waits for the next tick.
                        d.links.Advance(.63f);
                        Capture("Tier3");
                        CheckLinkPaths(d.links,2);
                        break;
                    case 3:
                        Check(Ray(At(first,new Vector2(.5f,0)))==grid.Items[1],"gem in gap is clickable");
                        Check(Ray(At(first,new Vector2(.5f,-1)))==null,"empty gap passes through");
                        Check(d.links.MarkerCount==1,"a two-sided contact still shows a single link");
                        var bounds=first.frame.rectTransform.rect;
                        var innerEdge=grid.CellStep-Vector2.one*(2*ExpectedItemInset);
                        var joint=new Vector2(bounds.xMin+innerEdge.x,bounds.yMax-innerEdge.y);
                        Check(first.frame.canvasRenderer.GetMesh().vertices.Count(v=>
                            ((Vector2)v-joint).sqrMagnitude<.001f)==2 &&
                            first.highlight.canvasRenderer.GetMesh().vertexCount==6*8,
                            "both trim strips meet and the inside corner is highlighted");
                        CheckLining(first.frame,1);
                        CheckLining(d.backing,1);
                        Check(true,"L-shaped lining follows occupied cells and the detail stays radial");
                        evt.pressPosition=evt.position=At(first,new Vector2(-.5f,-1));
                        first.OnBeginDrag(evt);
                        evt.position=At(first,new Vector2(-.5f,1));
                        first.OnDrag(evt);
                        Check(grid.PreviewValid && grid.Preview.Position==Vector2Int.zero &&
                            !grid.Preview.OccupiesLocal(Vector2Int.one),"snap fits around nested gem");
                        d.AdvancePresentation(.24f);
                        Capture("GapSnap");
                        evt.position=At(first,new Vector2(.5f,0));
                        first.OnDrag(evt);
                        Check(!grid.PreviewValid,"snap cannot jump away from occupied pointer cell");
                        first.OnEndDrag(evt);
                        Check(bag.ItemAt(Vector2Int.one)==bag.Items[1] && SourceVisible(first,true),"nested item survives invalid drop");
                        Capture("Small",1280,720);
                        Capture("Wide",1920,810);
                        ModelChecks(d.library);
                        ui.Show("title");
                        Check(!d.gameObject.activeInHierarchy,"exit");
                        ui.Show("bag");
                        break;
                    case 4:
                        Check(ui.Current=="bag" && bag.UsedCount==9 && d.gameObject.activeInHierarchy,"reenter");
                        d.ResetBag();
                        d.Page(3);Capture("Potions");
                        d.Page(1);Capture("Tier2");
                        d.ResetBag();
                        Check(bag.MaxWidth==7 && bag.MaxHeight==6,"scene caps columns at seven and rows at six");
                        for(int batch=0;batch<10;batch++){
                            d.Expand();
                            for(int n=0;n<3;n++){
                                int k=batch*3+n;
                                var cell=k>=24?new Vector2Int(5,k-25):
                                    k<6?new Vector2Int(k<3?-1:4,k%3):new Vector2Int(k%6-1,k>=18?-1:k/6+2);
                                Check(bag.ToggleExpansionCell(cell),"select within seven by six "+cell);
                                if(k>=24)Check(!bag.ToggleExpansionCell(new Vector2Int(6,-1)) &&
                                    !bag.ToggleExpansionCell(new Vector2Int(-2,0)),"reject eighth column");
                                if(k>=18)Check(!bag.ToggleExpansionCell(new Vector2Int(0,-2)) &&
                                    !bag.ToggleExpansionCell(new Vector2Int(0,5)),"reject seventh row");
                            }
                            d.ConfirmExpansion();
                            if(batch==7){
                                d.AdvancePresentation(.5f);
                                Check(bag.OpenCount==36 && !ui.testLevel.IsMaxLevel && d.expand.interactable,"six by six still grows");
                                Check((grid.CellStep*6-new Vector2(313.2f,291.6f)).sqrMagnitude<.001f,"wide square grid");
                                CheckSlotArt(grid.content);
                            }
                        }
                        Check(bag.OpenCount==42 && ui.testLevel.IsMaxLevel && !d.expand.interactable,"42 cells");
                        Check(!grid.scroll.horizontal && !grid.scroll.vertical &&
                            grid.CellStep.y*6<=grid.scroll.viewport.rect.height+.01f &&
                            grid.CellStep.x*7<=grid.scroll.viewport.rect.width+.01f,"entire 7x6 grid visible");
                        d.Expand();
                        Check(!d.Expanding && bag.PendingCells==0,"no pending growth at maximum");
                        grid.Items[1].button.onClick.Invoke();
                        d.links.Advance(.34f);
                        Capture("CompactLinks");
                        Check(d.links.PulseCount==3,"three opening cells can overlap a link sweep");
                        CheckLinkPaths(d.links,2);
                        // Wait out the staggered scale reveal of the three new tiles.
                        d.AdvancePresentation(.5f);
                        CheckSlotArt(grid.content);
                        d.ClearSelection();
                        d.Page(2);
                        d.Add(0);d.Enhance();d.Add(1);d.Enhance();d.Enhance();d.Add(2);d.Enhance();d.Enhance();d.Enhance();
                        Capture("Full");
                        ui.Show("bag/range");ui.Show("bag");
                        Check(d.gameObject.activeInHierarchy && bag.OpenCount==42,"restore after sample route");
                        d.ResetBag();
                        var scytheData=d.library.entries.Single(a=>a.item.Data.id==11009).item;
                        Check(d.OpenRewards(new[]{d.library.entries[24].item,scytheData},2,null),"open potion and scythe");
                        break;
                    case 5:
                        CheckFloorPicking(ui);
                        CheckPlacement(ui);
                        d.OpenSample();
                        break;
                    case 6:
                        var source=ui.testBag.Inventory;
                        Check(d.Sorting && source!=bag && source.Items.Count==4 && bag.Items.Count==4,"independent arrangement");
                        Check(d.Stage && d.Stage.Isolated && d.Stage.Falling && d.Stage.Height(5)>.2f,"live isolated rigidbody drop");
                        Capture("Falling");
                        d.Stage.Settle(d.picks);
                        Check(d.Stage.Contacts==6 && !d.Stage.Falling,"six contacts with stone floor");
                        Capture("Loot");
                        var pick=d.picks[4];
                        var results=new List<RaycastResult>();
                        var point=RectTransformUtility.WorldToScreenPoint(null,pick.transform.position);
                        EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current){position=point},results);
                        Check(results.Count>0 && results[0].gameObject.GetComponentInParent<InventoryPickButton>()==pick,"floor pointer hit");
                        pick.Project(((RectTransform)pick.transform).anchoredPosition,Quaternion.Euler(0,90,0),1,0);
                        var edgePoint=RectTransformUtility.WorldToScreenPoint(null,pick.icon.transform.TransformPoint(Vector3.right*12));
                        var outside=RectTransformUtility.WorldToScreenPoint(null,pick.icon.transform.TransformPoint(Vector3.right*20));
                        results.Clear();
                        EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current){position=edgePoint},results);
                        Check(results.Count>0 && results[0].gameObject.GetComponentInParent<InventoryPickButton>()==pick &&
                            !pick.IsRaycastLocationValid(outside,null),"edge-on gem hit area and outside rejection");
                        d.Stage.Settle(d.picks);
                        pick.OnPointerEnter(evt);
                        Check(ui.tooltip.panel.gameObject.activeSelf && ui.tooltip.title.text.Contains("붉은 보석"),"floor tooltip");
                        CheckFloorTip(ui,pick);
                        Check(true,"floor tooltip keeps active item and header clear");
                        Capture("LootHover");
                        pick.OnPointerExit(evt);
                        var blade=d.picks[0];
                        evt.position=evt.pressPosition=RectTransformUtility.WorldToScreenPoint(null,blade.transform.position);
                        blade.OnPointerEnter(evt);Capture("BladeHover");blade.OnPointerExit(evt);
                        blade.OnBeginDrag(evt);
                        evt.position=At(first,new Vector2(5,0));
                        blade.OnDrag(evt);
                        Check(!blade.icon.enabled && d.heldIcon.gameObject.activeSelf && Quaternion.Angle(d.heldIcon.rectTransform.localRotation,Quaternion.identity)<.01f,"front view on grab");
                        Capture("Front");
                        Check(ui.root.Cancel() && blade.icon.enabled,"floor pose restored");
                        d.picks[0].onClick.Invoke();
                        Check(d.confirm.interactable && bag.Items[4].Size==new Vector2Int(3,1),"click finds horizontal space");
                        grid.Items[4].button.onClick.Invoke();
                        Check(blade.gameObject.activeSelf,"floor item restored after auto fit");
                        d.picks[2].onClick.Invoke();
                        Check(bag.Items.Count==4 && !d.confirm.interactable,"no space consumes no pick");
                        pick.OnPointerClick(evt);
                        Check(!pick.gameObject.activeSelf && bag.Items.Count==5 && source.Items.Count==4,"click places and hides pickup");
                        grid.Items[4].button.onClick.Invoke();
                        Check(pick.gameObject.activeSelf && bag.Items.Count==4,"unpick restores floor slot");
                        evt.pressPosition=evt.position=point;
                        pick.OnBeginDrag(evt);
                        Check(ui.root.Dragging,"floor drag started");
                        evt.position=At(first,new Vector2(1,-.5f));
                        pick.OnDrag(evt);pick.OnEndDrag(evt);
                        Check(!ui.root.Dragging && bag.ItemAt(Vector2Int.one)?.Data==d.sampleRewards[4],"manual pickup at cell");
                        d.picks[1].onClick.Invoke();d.picks[3].onClick.Invoke();
                        Check(d.confirm.interactable && bag.Items.Count==7 && source.Items.Count==4,"three staged");
                        Capture("Picked");
                        ui.Back();
                        Check(!d.Sorting && source.Items.Count==4 && source.UsedCount==8,"cancel restores all");
                        d.ResetBag();
                        grid.Items[0].button.onClick.Invoke();
                        d.enhance.onClick.Invoke();
                        d.remove.onClick.Invoke();
                        break;
                    case 7:
                        var actual=ui.testBag.Inventory;
                        var kept=actual.Items[0];
                        Check(d.Sorting && !d.confirm.interactable && kept.Enhancement==1 && bag.Items.Count==3,"owned item protected");
                        Check(d.OnGround && !d.mat.gameObject.activeInHierarchy && !d.switchTray.gameObject.activeSelf,"ordinary sorting uses the same stone without a mat or tab");
                        CheckFrameScale(d.confirm.image);
                        Check(d.mat.sprite.border.x>=144 && d.mat.sprite.border.y>=144 &&
                            d.mat.GetComponent<OrnamentedFrame>().centerPixels.y>=132,"sorting mat corners and clasps");
                        Capture("Sort");
                        evt.scrollDelta=Vector2.up;
                        d.picks[0].OnScroll(evt);
                        d.picks[0].onClick.Invoke();
                        d.confirm.onClick.Invoke();
                        Check(!d.Sorting && actual.Items[0]==kept && kept.QuarterTurns==1 && kept.Enhancement==1,"preserve identity pose and enhancement");
                        int calls=0;
                        int[] selected=null;
                        var duplicate=d.library.entries[24].item;
                        var list=Enumerable.Repeat(duplicate,7).ToArray();
                        Check(d.OpenRewards(list,1,ids=>{calls++;selected=ids;}),"custom drops");
                        d.following.onClick.Invoke();
                        d.picks[0].onClick.Invoke();
                        d.previous.onClick.Invoke();
                        d.picks[2].onClick.Invoke();
                        Check(d.Model.Items.Count==5,"pick limit with duplicate IDs");
                        d.confirm.onClick.Invoke();d.confirm.onClick.Invoke();
                        Check(d.LeavingLoot && calls==0,"original reward index waits for acceptance");
                        d.discardAccept.onClick.Invoke();
                        Check(calls==1 && selected.SequenceEqual(new[]{6}) && actual.Items.Count==5,"commit once by original index");
                        d.OpenRewards(list,2,ids=>selected=ids);
                        d.skip.onClick.Invoke();
                        Check(d.LeavingLoot,"skip asks before loss");
                        d.discardAccept.onClick.Invoke();
                        Check(selected.Length==0 && actual.Items.Count==5,"explicit skip");
                        d.OpenSample();
                        actual.TryAdd(duplicate,out _);
                        Check(!d.Sorting && d.Model==actual && actual.Items.Count==6,"stale arrangement canceled");
                        d.ResetBag();
                        ui.Show("reward/level",true);
                        Check(ui.Current=="reward/level" && !d.Sorting,"victory precedes expansion");
                        ui.ContinueVictory();
                        var growth=ui.currentPanel.GetComponentInChildren<LevelUpView>();
                        Check(growth && ui.testLevel.Level==2 && actual.PendingCells==3 && !d.Sorting,
                            "level up announces three cells before opening the bag");
                        ui.ContinueVictory();
                        Check(d.Expanding && !d.Sorting,"level before loot");
                        // This part runs in one editor tick. The timed input suite tests the real fade.
                        Check(ui.root.reduceMotion || ui.root.IsBlocked,"cover expansion during scene change");
                        ui.root.ResetView();
                        CheckExpansionFit(ui.Bag.grid);
                        for(int i=0;i<3;i++)actual.ToggleExpansionCell(new Vector2Int(i,-1));
                        CheckExpansionFit(ui.Bag.grid);
                        d.ConfirmExpansion();
                        Check(d.Sorting && actual.OpenCount==15,"loot after expansion");
                        if(!ui.root.reduceMotion)Check(ui.root.Cancel() && !ui.root.CapturesGameInput,
                            "skip chest opening releases floor input");
                        d.CancelTray();
                        ui.Show("bag");
                        d.OpenSample();
                        Capture("LootWide",1920,810);
                        Capture("LootSmall",1280,720);
                        d.CancelTray();
                        d.OpenRewards(d.library.entries.Select(a=>a.item).ToArray(),5,null);
                        int tooltipPages=(d.library.entries.Length+d.picks.Length-1)/d.picks.Length;
                        for(int n=0;n<tooltipPages;n++){
                            foreach(var button in d.picks.Where(p=>p.gameObject.activeSelf)){
                                button.OnPointerEnter(evt);
                                CheckFloorTip(ui,button);
                                CheckTooltipSizes(ui,button,n==0 && button==d.picks[1]);
                                button.OnPointerExit(evt);
                            }
                            if(n+1<tooltipPages)d.following.onClick.Invoke();
                        }
                        Check(true,"all card icons, body heights, text and bounds");
                        d.CancelTray();
                        var mixed=new[]{16,18,19,17,9,11}.Select(i=>d.library.entries[i].item).ToArray();
                        d.OpenRewards(mixed,3,null);
                        Check(!d.randomDrop.gameObject.activeSelf,"no reroll on supplied rewards");
                        void CheckSpace()
                        {
                            d.Stage.Settle(d.picks);
                            var seen=new List<Rect>();
                            foreach(var pickView in d.picks){
                                if(!pickView.gameObject.activeSelf)continue;
                                var pos=((RectTransform)pickView.transform).anchoredPosition;
                                var size=pickView.Extent*pickView.transform.localScale.x;
                                var r=new Rect(pos-size*.5f,size);
                                if(seen.Any(o=>o.Overlaps(r)) || r.xMin<0 || r.xMax>d.floor.rect.width ||
                                    r.yMax>0 || r.yMin< -d.floor.rect.height)throw new Exception("Overlapping items");
                                seen.Add(r);
                            }
                        }
                        CheckSpace();
                        Capture("LargeDrops");
                        for(int i=0;i<4;i++){
                            foreach(var view in d.picks){d.TurnOffer(view.Item,1);CheckSpace();}
                        }
                        Check(true,"six large drops each pose");
                        d.CancelTray();
                        for(int n=1;n<=6;n++){
                            d.OpenRewards(Enumerable.Repeat(mixed[0],n).ToArray(),n,null);
                            CheckSpace();
                            d.CancelTray();
                        }
                        Check(true,"one to six large copies");
                        d.lootButton.onClick.Invoke();
                        var models=d.modelRewards.Select(x=>d.library.Find(x)).ToArray();
                        int[] forged={11018,11019,11020,11021,11023,11024,11025,11026,11027,11029,11030,11031,11034,
                            12008,12010,13015,13016,13017,13019,13020,13021,13024,ItemLinks.PrismId};
                        var added=models.Where(a=>forged.Contains(a.item.Data.id)).ToArray();
                        Check(added.Length==23 && added.All(a=>!a.item.Data.IsTierWeapon && a.model &&
                            a.model.triangles.Length is >=6300 and <=12600 && a.sprite && a.item.Icon==a.sprite) &&
                            added.Select(a=>a.model).Distinct().Count()==23,"single rank equipment, gems and prism");
                        Check(added.Count(a=>a.item.Data.WeaponTier==3)==2 && added.Count(a=>a.item.Data.WeaponTier==2)==1 &&
                            added.Single(a=>a.item.Data.id==11034).item.Data.ShapeText=="11","selected ranks and chained dice");
                        var charge=models.Single(a=>a.item.Data.id==15101);
                        var straight=models.Single(a=>a.item.Data.id==15002);
                        Check(charge.item.Data.Effect==EffectKey.ChargePipe && charge.model==straight.model &&
                            charge.modelMaterial!=straight.modelMaterial && charge.sprite!=straight.sprite &&
                            charge.item.Icon==charge.sprite,"charge pipe model and art");
                        // 밸브관은 갈림관, 복제관은 직선관 모형에 색이 다른 재질을 쓴다.
                        var valve=models.Single(a=>a.item.Data.id==15102);
                        var copier=models.Single(a=>a.item.Data.id==15103);
                        Check(valve.item.Data.Effect==EffectKey.ValvePipe && copier.item.Data.Effect==EffectKey.CopyPipe &&
                            valve.model==models.Single(a=>a.item.Data.id==15004).model && copier.model==straight.model && valve.item.Icon==valve.sprite &&
                            copier.item.Icon==copier.sprite && d.library.valveDown.item==valve.item &&
                            d.library.valveDown.sprite && d.library.valveDown.sprite!=valve.sprite,"valve and copy pipe art");
                        // 초기화관도 직선관 모형에 색이 다른 재질을 쓴다.
                        var reset=models.Single(a=>a.item.Data.id==15104);
                        Check(reset.item.Data.Effect==EffectKey.ResetPipe && reset.model==straight.model && reset.item.Icon==reset.sprite &&
                            reset.modelMaterial!=copier.modelMaterial && reset.sprite!=copier.sprite,"reset pipe art");
                        // 공명관은 색이 다른 직선관이고, 교차관은 직선관 두 개를 겹친 모형을 쓴다.
                        var cross=models.Single(a=>a.item.Data.id==15105);
                        var resonance=models.Single(a=>a.item.Data.id==15106);
                        Check(cross.item.Data.Effect==EffectKey.CrossPipe && resonance.item.Data.Effect==EffectKey.ResonancePipe &&
                            cross.model!=straight.model && resonance.model==straight.model && cross.item.Icon==cross.sprite &&
                            resonance.item.Icon==resonance.sprite && resonance.modelMaterial!=copier.modelMaterial &&
                            resonance.sprite!=copier.sprite,"cross and resonance pipe art");
                        // 과열관도 직선관 모형에 색이 다른 재질을 쓴다.
                        var overheat=models.Single(a=>a.item.Data.id==15107);
                        Check(overheat.item.Data.Effect==EffectKey.OverheatPipe && overheat.model==straight.model && overheat.item.Icon==overheat.sprite &&
                            overheat.modelMaterial!=resonance.modelMaterial && overheat.sprite!=resonance.sprite,"overheat pipe art");
                        // var original=models.Where(a=>a!=charge && !a.item.Data.IsTierWeapon && !forged.Contains(a.item.Data.id)).ToArray();
                        // var original=models.Where(a=>a!=charge && a!=valve && a!=copier && !a.item.Data.IsTierWeapon && !forged.Contains(a.item.Data.id)).ToArray();
                        var original=models.Where(a=>a!=charge && a!=valve && a!=copier && a!=reset && a!=cross && a!=resonance && a!=overheat && !a.item.Data.IsTierWeapon && !forged.Contains(a.item.Data.id)).ToArray();
                        var tiers=models.Where(a=>a.item.Data.IsTierWeapon).ToArray();
                        Check(original.Length==55 && original.Select(a=>a.model).Distinct().Count()==55 &&
                            original.All(a=>a.model && a.model.triangles.Length is >=8700 and <=9000),"original item models");
                        Check(tiers.Length==24 && tiers.Select(a=>a.model).Distinct().Count()==24 &&
                            tiers.Count(a=>!original.Any(o=>o.model==a.model))==13 &&
                            tiers.All(a=>a.model && a.model.triangles.Length is >=7800 and <=9000 &&
                                original.All(o=>o.model!=a.model || o.item.Data.id==a.item.Data.FamilyId)),"tier models and shared art");
                        Check(models.Length==d.library.entries.Length && models.All(a=>a.model && a.modelMaterial && a.sprite &&
                                a.floorLength>0 && a.modelMaterial.mainTexture && a.modelMaterial.GetTexture("_NormalTex") &&
                                a.modelMaterial.GetTexture("_SurfaceTex")),"item materials and front sprites");
                        Check(d.picks[0].Bounds.y>d.picks[1].Bounds.y && d.picks[1].Bounds.y>d.picks[2].Bounds.y &&
                            d.picks[3].Bounds.y>d.picks[5].Bounds.y,"relative scale on floor");
                        Capture("A-Drop");
                        bool frames=SessionState.GetBool(Key+".frames",false);
                        if(frames){
                            var resting=new HashSet<int>();
                            for(int f=0;f<30;f++){
                                Capture("A"+f.ToString("D2"));
                                d.AdvancePresentation(.04f);
                                for(int k=0;k<d.picks.Length;k++){
                                    if(d.Stage.boxes[k].bounds.min.y<.012f && resting.Add(k))
                                        Record($"CONTACT {f+1} {d.picks[k].Item.Record.category} {d.picks[k].Item.Data.Data.id}");
                                }
                            }
                        }
                        d.Stage.Settle(d.picks);
                        var settled=d.Stage.bodies.Select(b=>b.position).ToArray();
                        Capture("A");
                        d.picks[1].OnPointerEnter(evt);
                        Capture("A-Hover");
                        d.picks[1].OnPointerExit(evt);
                        Check(!d.Stage.InWorld && !d.viewport.enabled && d.Stage.bodies.Select(b=>b.position).SequenceEqual(settled),
                            "illustrated floor and stable poses");
                        Capture("Floor-Wide",1920,810);
                        Capture("Floor-Small",1280,720);
                        d.picks[1].OnPointerEnter(evt);
                        CheckTooltipSizes(ui,d.picks[1],false);
                        Capture("TooltipLarge");
                        d.picks[1].OnPointerExit(evt);
                        // Move a real model to a free point, then let physics settle it.
                        var prop=d.picks[1];
                        var origin=prop.transform.position;
                        var destination=FreePoint(d,prop);
                        evt.position=evt.pressPosition=RectTransformUtility.WorldToScreenPoint(null,origin);
                        prop.OnBeginDrag(evt);
                        for(int f=0;f<28;f++){
                            float travel=Mathf.SmoothStep(0,1,Mathf.InverseLerp(4,22,f));
                            evt.position=Vector2.Lerp(evt.pressPosition,destination,travel);
                            prop.OnDrag(evt);
                            d.AdvancePresentation(.04f);
                            if(f==12){
                                Check(ui.root.Dragging && !prop.icon.enabled,"floor item stays in hand");
                                Check(d.Lifted.model.Visible,"persistent hand mesh off grid");
                                Check(!grid.OverGrid && d.heldIcon.color.a==0,$"no slot preview on stone {evt.position} {grid.OverGrid} {d.heldIcon.color.a}");
                                Capture("Held");
                            }
                            if(frames)Capture("Carry"+f.ToString("D2"));
                        }
                        float heldLength=d.Lifted.Length;
                        prop.OnEndDrag(evt);
                        Check(Mathf.Abs(heldLength-prop.surface.Length)<.1f,"continuous model scale at release");
                        Check(!ui.root.Dragging && d.Stage.Falling && prop.icon.enabled && !d.Lifted.model.Visible,"handoff to physical fall");
                        bool landed=false;
                        for(int f=28;f<52;f++){
                            d.AdvancePresentation(.04f);
                            if(f==28)Check(d.Stage.Falling && d.Stage.boxes[1].bounds.min.y>.012f,
                                "release remains airborne after first physics frame");
                            if(!landed && d.Stage.boxes[1].bounds.min.y<.012f){
                                landed=true;
                                Record($"RELEASE {f} {prop.Item.Record.category}");
                            }
                            if(frames)Capture("Carry"+f.ToString("D2"));
                        }
                        Check(landed,"shield settles after release");
                        d.Stage.Settle(d.picks);
                        Check(Vector2.Distance(RectTransformUtility.WorldToScreenPoint(null,prop.transform.position),destination)<55*ui.root.GetComponent<Canvas>().scaleFactor,
                            "land near floor release point");
                        Capture("Landed");
                        var intoBag=d.picks[0];
                        evt.position=evt.pressPosition=RectTransformUtility.WorldToScreenPoint(null,intoBag.transform.position);
                        intoBag.OnBeginDrag(evt);
                        var topRow=At(first,new Vector2(.42f,1.5f));
                        for(int f=0;f<49;f++){
                            evt.position=Vector2.Lerp(evt.pressPosition,topRow,Mathf.SmoothStep(0,1,Mathf.InverseLerp(5,32,f)));
                            intoBag.OnDrag(evt);
                            if(f==14)grid.RotatePreview(1);
                            d.AdvancePresentation(.04f);
                            if(frames)Capture("Grip"+f.ToString("D2"));
                        }
                        Check(grid.PreviewValid && grid.Preview.QuarterTurns==1 && d.Lifted.model.Visible &&
                            grid.PreviewImage.color.a<.5f,"live hand over expanded top row");
                        Capture("TopRow");
                        var movedTo=grid.Preview.Position;
                        intoBag.OnEndDrag(evt);
                        Check(d.Lifting && d.Lifted.model.Visible,"model retained during manual placement");
                        for(int f=0;f<5;f++){
                            if(frames)Capture("SetDown"+f.ToString("D2"));
                            d.AdvancePresentation(.04f);
                        }
                        Check(d.Model.ItemAt(movedTo)==intoBag.Item && !ui.root.Dragging && !d.Lifted.model.Visible,
                            "exact preview placement on expanded row");
                        Capture("InBag");
                        d.picks[5].onClick.Invoke();
                        Check(d.Lifting && d.Lifted.model.Visible,"click lifts live mesh");
                        for(int f=0;f<13;f++){
                            if(frames)Capture("Pickup"+f.ToString("D2"));
                            d.AdvancePresentation(.04f);
                        }
                        // Releasing at the edge, then immediately grabbing another item, must not skip either fall.
                        void ReleaseAt(InventoryPickButton item,Vector2 normalized)
                        {
                            evt.position=evt.pressPosition=RectTransformUtility.WorldToScreenPoint(null,item.transform.position);
                            item.OnBeginDrag(evt);
                            var p=Rect.NormalizedToPoint(d.floor.rect,normalized);
                            evt.position=RectTransformUtility.WorldToScreenPoint(null,d.floor.TransformPoint(p));
                            item.OnDrag(evt);
                            item.OnEndDrag(evt);
                        }
                        ReleaseAt(d.picks[2],new Vector2(.012f,.98f));
                        var height=d.Stage.Height(2);
                        ReleaseAt(d.picks[4],new Vector2(.98f,.025f));
                        Check(d.Stage.Falling && d.Stage.Height(2)==height && height>.3f,"rapid release keeps independent fall times");
                        d.Stage.Settle(d.picks);
                        foreach(int k in new[]{2,4}){
                            var edge=d.picks[k];
                            var pos=d.floor.InverseTransformPoint(edge.transform.position);
                            Check(d.floor.rect.Contains(pos),"edge drop remains on stone "+k);
                            edge.OnPointerEnter(evt);
                            CheckFloorTip(ui,edge);
                            edge.OnPointerExit(evt);
                        }
                        d.CancelTray();
                        CheckRepeatedDrops(d,evt,frames);
                        d.OpenModels();
                        Vector3[] firstPage=null;
                        int pages=(d.modelRewards.Length+d.picks.Length-1)/d.picks.Length;
                        for(int page=0;page<pages;page++){
                            CheckSpace();
                            Check(d.picks.Where(p=>p.gameObject.activeSelf).Select(p=>p.Item.Data)
                                .SequenceEqual(d.modelRewards.Skip(page*d.picks.Length).Take(d.picks.Length)) &&
                                d.previous.interactable==(page>0) && d.following.interactable==(page+1<pages),
                                "models and navigation on page "+(page+1));
                            if(page==0)firstPage=d.Stage.bodies.Select(b=>b.position).ToArray();
                            Capture("Models"+page);
                            if(page+1<pages)d.following.onClick.Invoke();
                        }
                        for(int page=pages-1;page>0;page--)d.previous.onClick.Invoke();
                        Check(!d.Stage.Falling && d.Stage.bodies.Select(b=>b.position).SequenceEqual(firstPage),"return to same resting positions");
                        d.CancelTray();
                        d.OpenSample();
                        var shieldPick=d.picks[2];
                        var shieldScreen=RectTransformUtility.WorldToScreenPoint(null,shieldPick.transform.position);
                        evt.pressPosition=evt.position=At(first,Vector2.up*.5f);
                        first.OnBeginDrag(evt);
                        evt.position=shieldScreen;first.OnDrag(evt);first.OnEndDrag(evt);
                        Check(d.OnGround && !d.mat.enabled && d.Model.Items.Count==3 && !d.confirm.interactable,"drag owned item to stone");
                        d.picks.Single(p=>p.isActiveAndEnabled && p.Item.Uid==ui.testBag.Inventory.Items[0].Uid).onClick.Invoke();
                        Check(d.OnGround && d.Model.Items.Count==4,"repack owned item");
                        d.picks[4].onClick.Invoke();
                        ConfirmReset(ui);
                        Check(d.Sorting && !d.confirm.interactable && d.Model.Items.Count==4,"reset selection");
                        d.CancelTray();
                        BeginInputs(ui);
                        break;
                }
            }catch(Exception e){Failed(e);Stop();}
        }
        static void Stop(){EditorApplication.update-=Tick;EditorApplication.ExitPlaymode();}
        static bool SourceVisible(BagItemView item,bool visible)
        {
            Canvas.ForceUpdateCanvases();
            var group=item.GetComponent<CanvasGroup>();
            return item.isActiveAndEnabled && group && group.blocksRaycasts==visible &&
                (item.frame.canvasRenderer.GetInheritedAlpha()>0)==visible &&
                (item.icon.canvasRenderer.GetInheritedAlpha()>0)==visible;
        }

        static void CheckLinkPaths(InventoryLinks links,int expected)
        {
            var mesh=links.canvasRenderer.GetMesh();
            var points=mesh.vertices;
            var uv=new List<Vector4>();
            mesh.GetUVs(0,uv);
            int start=0,loops=0;
            // The three opening glints precede the edge strips, arrows follow them.
            while(start<points.Length && (uv[start].w==5 || uv[start].w==6)){
                if(uv[start].z<0 || uv[start].z>=1 || uv[start+2].x!=1 || uv[start].x!=-1)
                    throw new Exception("Invalid inventory glint");
                start+=4;
            }
            Check(start==4*links.PulseCount,"all active slot glints have a quad");
            for(int i=start;i<points.Length && (uv[i].w==2 || uv[i].w==3);i+=4){
                if(uv[i+2].x<=uv[i].x)throw new Exception("Link sweep reverses direction");
                bool last=Mathf.Abs(uv[i+2].x-uv[start].x-1)<.0001f;
                int next=last?start:i+4;
                if(next+1>=points.Length || points[i+3]!=points[next] || points[i+2]!=points[next+1])
                    throw new Exception("Gap between link sweep segments");
                if(last){loops++;start=i+4;}
            }
            for(int i=0;i<links.RisingCount;i++,start+=4)
                if(uv[start].w!=4)throw new Exception("Missing gear arrow");
            Check(loops==expected && start+4*links.MarkerCount==points.Length,
                "closed link paths with continuous joins on "+expected+" items");
        }

        static void CheckLining(UnityEngine.UI.Image frame,int tier)
        {
            var mesh=frame.canvasRenderer.GetMesh();
            var uv=new List<Vector4>();
            if(!mesh || mesh.vertexCount==0)throw new Exception("Missing pocket mesh "+frame.name);
            mesh.GetUVs(0,uv);
            var points=mesh.vertices;
            var rect=frame.rectTransform.rect;
            var footprint=frame.GetComponent<BagFootprint>();
            bool shaped=footprint && footprint.HasShape;
            for(int i=0;i<points.Length;i++){
                var point=Rect.PointToNormalized(rect,points[i]);
                float cell=Mathf.Floor(uv[i].z*.5f+.01f);
                if(shaped){
                    var pitch=footprint.item.owner.CellStep;
                    float x=(points[i].x-rect.xMin+ExpectedItemInset)/pitch.x, y=(rect.yMax-points[i].y+ExpectedItemInset)/pitch.y;
                    point=new Vector2((uv[i].w-tier)*2,uv[i].z-2*cell);
                    var origin=new Vector2(x-point.x,y+point.y-1);
                    var pos=Vector2Int.RoundToInt(origin);
                    if((origin-pos).sqrMagnitude>.00001f || !footprint.Occupied(pos) || cell<1 ||
                        !new Rect(-.001f,-.001f,1.002f,1.002f).Contains(point))
                        throw new Exception("Lining spills across an empty cell");
                    int mask=(int)cell-1;
                    if(((mask&1)!=0)!=footprint.Occupied(pos+Vector2Int.left) ||
                        ((mask&2)!=0)!=footprint.Occupied(pos+Vector2Int.right) ||
                        ((mask&4)!=0)!=footprint.Occupied(pos+Vector2Int.up) ||
                        ((mask&8)!=0)!=footprint.Occupied(pos+Vector2Int.down))
                        throw new Exception("Lining connection mismatch at "+pos);
                }
                else if(Mathf.Abs(uv[i].z-point.y)>.001f || Mathf.Abs((uv[i].w-tier)*2-point.x)>.001f)
                    throw new Exception($"Wrong lining on {frame.name} vertex {i}: {uv[i]} expected {point} tier {tier}");
            }
        }

        static void CheckFrameScale(UnityEngine.UI.Image frame)
        {
            Canvas.ForceUpdateCanvases();
            var mesh=frame.canvasRenderer.GetMesh();
            var band=frame.GetComponent<OrnamentedFrame>().centerPixels;
            int stride=band.x>0?6:4,rows=band.y>0?6:4;
            if(!mesh || mesh.vertexCount!=stride*rows)throw new Exception("Missing ornament split "+frame.name);
            var points=mesh.vertices;
            var uv=mesh.uv;
            float scale=1/(frame.pixelsPerUnit*frame.pixelsPerUnitMultiplier);
            void Verify(int i,int j){
                float drawn=Vector3.Distance(points[i],points[j]);
                float original=Vector2.Scale(uv[i]-uv[j],new Vector2(frame.mainTexture.width,frame.mainTexture.height)).magnitude;
                if(original<1 || Mathf.Abs(drawn-original*scale)>.08f)
                    throw new Exception($"Stretched ornament {frame.name} {drawn:F1} vs {original*scale:F1}");
            }
            int last=(rows-1)*stride;
            foreach(int y in new[]{0,last}){
                Verify(y,y+1);
                Verify(y+stride-2,y+stride-1);
                if(band.x>0)Verify(y+2,y+3);
            }
            foreach(int x in new[]{0,stride-1}){
                Verify(x,x+stride);
                Verify(x+last-stride,x+last);
                if(band.y>0)Verify(x+2*stride,x+3*stride);
            }
        }

        static void CheckFloorTip(UiShowcase ui,InventoryPickButton current)
        {
            Check(ui.tooltip.title.text.Contains(current.Item.Record.displayName),"floor tooltip identity");
            CheckPointerTip(ui,(RectTransform)current.transform);
        }

        static void CheckPointerTip(UiShowcase ui, RectTransform anchor)
        {
            var panel=ui.tooltip.panel;
            var layer=(RectTransform)panel.parent;
            var pointer=UnityEngine.InputSystem.Pointer.current;
            Vector2 screen=pointer?.position.ReadValue()??Vector2.zero;
            if(pointer==null || !RectTransformUtility.RectangleContainsScreenPoint(anchor,screen,null) ||
               !RectTransformUtility.ScreenPointToLocalPointInRectangle(layer,screen,null,out var point))
                point=layer.InverseTransformPoint(anchor.TransformPoint(anchor.rect.center));
            Vector2 half=panel.rect.size*.5f, center=panel.localPosition;
            Check(panel.gameObject.activeInHierarchy && layer.rect.Contains(center-half) &&
                layer.rect.Contains(center+half) && !new Rect(center-half,panel.rect.size).Contains(point),
                "tooltip stays inside canvas and clear of cursor");
            if(point.x+20+panel.rect.width<=layer.rect.xMax-12 && point.y+16+panel.rect.height<=layer.rect.yMax-12)
                Check(Vector2.Distance(center-half,point+new Vector2(20,16))<.5f,"upper right tooltip");
        }

        static void CheckTooltipSizes(UiShowcase ui,InventoryPickButton item,bool capture)
        {
            var tip=ui.tooltip;
            var shared=tip.GetComponentInChildren<BattleItemTip>(true);
            ui.inventory.InspectOffer(item);
            Canvas.ForceUpdateCanvases();
            if(!shared || !shared.isActiveAndEnabled || (tip.panel.rect.size-shared.rectTransform.rect.size).sqrMagnitude>.01f)
                throw new Exception("Tooltip bounds "+tip.title.text);
            var b=tip.icon.canvasRenderer.GetMesh().bounds.size;
            var source=tip.icon.sprite.rect.size;
            if(b.y<=0 || Mathf.Abs(b.x/b.y-source.x/source.y)>.005f)
                throw new Exception("Tooltip icon distortion "+tip.title.text);
            foreach(var label in shared.GetComponentsInChildren<TMPro.TMP_Text>().Where(t=>t.enabled && !string.IsNullOrEmpty(t.text))){
                label.ForceMeshUpdate();
                if(label.renderedWidth>label.rectTransform.rect.width+1 || label.renderedHeight>label.rectTransform.rect.height+1 || label.isTextTruncated)
                    throw new Exception($"Tooltip overflow: {label.text}");
            }
            if(capture)UiCapture.Capture(ui.root,1920,1080,Output+"-Tip"+item.Item.Record.id+".png");
        }
        static void CheckRepeatedDrops(InventoryDesk desk,PointerEventData evt,bool frames)
        {
            desk.OpenRewards(new[]{desk.modelRewards[0]},1,null);
            var root=desk.Show.root;
            var stage=desk.Stage;
            stage.Settle(desk.picks);
            var item=desk.picks[0];
            var destination=RectTransformUtility.WorldToScreenPoint(null,desk.floor.TransformPoint(desk.floor.rect.center));
            float last=0;
            Vector3 Axis()=>Vector3.ProjectOnPlane(stage.bodies[0].rotation*Vector3.up,Vector3.up);
            for(int n=0;n<4;n++){
                evt.position=evt.pressPosition=RectTransformUtility.WorldToScreenPoint(null,item.transform.position);
                item.OnBeginDrag(evt);
                bool hit=false;
                Vector3 start=default;
                for(int f=0;f<42;f++){
                    if(f<18){
                        evt.position=Vector2.Lerp(evt.pressPosition,destination,Mathf.SmoothStep(0,1,f/8f));
                        item.OnDrag(evt);
                        if(n==3 && f==5)desk.Show.Bag.grid.RotatePreview(1);
                    }else if(f==18){
                        item.OnEndDrag(evt);
                        start=Axis();
                    }
                    desk.AdvancePresentation(.04f);
                    int index=n*42+f;
                    if(f>=18 && !hit && stage.boxes[0].bounds.min.y<.012f){
                        Record($"TOUCH {index} {item.Item.Record.category}");
                        hit=true;
                    }
                    if(f==21)Check(stage.boxes[0].bounds.min.y>0 && Mathf.Abs(Vector3.SignedAngle(start,Axis(),Vector3.up))>1,
                        "twist begins during fall "+n);
                    if(frames)UiCapture.Capture(root,1920,1080,Output+"-Twist"+index.ToString("D3")+".png");
                }
                stage.Settle(desk.picks);
                float drift=Vector3.SignedAngle(start,Axis(),Vector3.up);
                float distance=(RectTransformUtility.WorldToScreenPoint(null,item.transform.position)-destination).magnitude/root.GetComponent<Canvas>().scaleFactor;
                Record($"TWIST {n} drift={drift:F2} offset={distance:F2}");
                Check(hit && Mathf.Abs(drift)>2 && Mathf.Abs(drift)<30 && distance<55,"subtle turn at same release point "+n);
                if(n>0 && n<3)Check(Mathf.Abs(drift-last)>1,"distinct resting angles "+n);
                if(n==3)Check(Mathf.Abs(Vector3.Dot(Axis().normalized,Vector3.right))>.85f,"quarter turn retained on floor");
                last=drift;
            }
            desk.CancelTray();
        }
        static void GrowthChecks(InventoryLibrary library)
        {
            ItemData Data(int id)=>library.entries.Single(a=>a.item.Data.id==id).item;
            var bag=new BagInventory();
            bag.ResetGrid(4,3);
            Check(bag.TryAddAt(Data(11016),Vector2Int.zero,out var pick) && bag.UsedCount==5,"T pick occupies five cells");
            var blade=Data(11017);
            Check(library.iron?.item==blade && library.oath?.item==blade && library.iron.sprite && library.oath.sprite &&
                library.iron.sprite!=library.oath.sprite && blade.Data.value==3,"gauntlet stages share base item");
            var levels=new[]{3,4,6,7,8,9,18};
            for(int k=0;k<levels.Length;k++)
            {
                var view=library.Find(blade,k);
                Check(Gauntlet.Power(k)==levels[k] && view==(k<2 ? library.Find(blade) : k<6 ? library.iron : library.oath)
                    && Mathf.Approximately(view.scale,.88f),"gauntlet stage "+k);
            }
            for(int i=0;i<4;i++)
            {
                var side=i%2==0?new Vector2Int(0,1):new Vector2Int(1,0);
                Check(pick.OccupiesLocal(Vector2Int.one) && !pick.OccupiesLocal(side) &&
                    !pick.OccupiesLocal(2*Vector2Int.one-side),"mining spaces "+i);
                Check(bag.TryRotate(pick,1,Vector2Int.one) && bag.UsedCount==5,"rotate around handle "+i);
            }
            Check(bag.TryAddAt(Data(13013),new Vector2Int(0,1),out var amber) && ItemLinks.Contact(amber,pick),
                "amber touches pick");
            Check(bag.TryAddAt(blade,new Vector2Int(3,0),out var sword) && !ItemLinks.CanStagger(sword),
                "gauntlet has no base stagger");
            Check(library.infinity?.item==blade && library.infinity.sprite && library.infinity.model &&
                Mathf.Approximately(library.infinity.scale,.88f),"infinity art");
            var chargeDamage=new[]{0,10,20,28,36,44};
            for(int mp=0;mp<chargeDamage.Length;mp++)
                Check(Gauntlet.ChargedPower(mp)==chargeDamage[mp],"gauntlet mana "+mp);
            const string folder="GameLab/Gauntlet/";
            var atlas=Resources.Load<Texture2D>(folder+"Snap");
            Check(atlas && atlas.width*5==atlas.height*4 && Resources.Load<Shader>(folder+"SnapLight") &&
                Resources.Load<TextAsset>(folder+"Sockets")?.bytes.Length==60*12*sizeof(float),"gauntlet motion");
            foreach(var sound in new[]{"Click","Impact","Surge"})
                Check(Resources.Load<AudioClip>(folder+sound),"snap sound "+sound);
            var faded=Data(Gauntlet.FadedShard);
            Check(faded.Data.Effect==EffectKey.None && faded.Data.value==0 && faded.Data.tier==ItemTier.Tier1 &&
                bag.TryAddAt(faded,new Vector2Int(2,1),out var dull) && !ItemLinks.Contact(dull,pick),"inert shard");
        }

        static void PouchChecks(InventoryLibrary library)
        {
            ItemData Data(int id)=>library.entries.Single(a=>a.item.Data.id==id).item;
            var bag=new BagInventory();
            bag.ResetGrid(4,3);
            bag.TryAdd(Data(15008),out var pouch);
            Check(pouch!=null && pouch.Bottles==0 && pouch.Record.value==4,"empty remedy pouch");
            bag.TryAdd(Data(14002),out var mana);
            Check(!bag.Fill(mana,pouch) && bag.Items.Contains(mana),"keep non-healing potion");
            for(int i=1;i<=4;i++)
            {
                bag.TryAdd(Data(14001),out var potion);
                Check(bag.Fill(potion,pouch) && !bag.Fill(potion,pouch) && pouch.Bottles==i &&
                    pouch.HealPerBottle==potion.Record.value,"store one bottle "+i);
            }
            bag.TryAdd(Data(14001),out var extra);
            Check(!bag.Fill(extra,pouch) && bag.Items.Contains(extra) && !bag.Remove(pouch),"full pouch protected");
            using var draft=new BagInventory.Arrangement(bag,Array.Empty<ItemData>(),0);
            var copy=draft.Grid.Items.Single(it=>it.Uid==pouch.Uid);
            Check(copy.Bottles==4 && copy.HealPerBottle==pouch.HealPerBottle && !draft.Unpack(copy),"pouch in loot");
        }

        static void ModelChecks(InventoryLibrary library)
        {
            GrowthChecks(library);
            PouchChecks(library);
            var bag=new BagInventory();
            int count=0;
            foreach(var a in library.entries){
                bag.ResetGrid(7,7);
                if(!bag.TryAddAt(a.item,new Vector2Int(2,2),out var it))throw new Exception("placement");
                int used=bag.UsedCount;
                if(it.Locked){
                    Check(!bag.TryRotate(it,1,Vector2Int.zero) && !bag.Remove(it),"pact remains sealed");
                    count++;
                    continue;
                }
                for(int i=0;i<4;i++){
                    var pivot=it.OccupiedCells().First()-it.Position;
                    if(!bag.TryRotate(it,1,pivot)||bag.UsedCount!=used)throw new Exception(a.item.name+" turn "+i);
                    if(!bag.TryMove(it,new Vector2Int(2,2)))throw new Exception("recenter");
                }
                if(it.QuarterTurns!=0 || it.Record.ShapeText!=a.item.Data.ShapeText)throw new Exception("rotation");
                var target=new PracticeTarget();
                var actions=new InventoryActions(bag,target);
                if(it.Record.effectKey=="Mana")target.TryApply(library.entries[0].item.Data,5,out _);
                bool usedItem=actions.TryUse(it,out _);
                if(usedItem!=PracticeTarget.Supports(it.Record))throw new Exception(a.item.name+" practice");
                if((bag.Items.Count==0)!=(it.Record.category==ItemCategory.Consumable))throw new Exception("consumption");
                target.NextTurn();
                count++;
            }
            Check(count==library.entries.Length,"all items placement, rotation and practice compatibility");
            bag.ResetGrid(1,2);
            bag.TryAdd(library.entries[0].item,out var sword);
            Check(!bag.TryRotate(sword,1,Vector2Int.zero) && sword.QuarterTurns==0,"wall rotation rejected");
            bag.ResetGrid(4,3);
            bag.TryAdd(library.entries[0].item,out var left);
            bag.TryAdd(library.entries[0].item,out var right);
            Check(bag.TryEnhance(left,3) && right.Enhancement==0,"instance isolation");
            var dummy=new PracticeTarget();
            var use=new InventoryActions(bag,dummy);
            bag.TryAdd(library.entries[25].item,out var flask);
            Check(!use.TryUse(flask,out _) && bag.Find(flask.Uid)==flask,"full mana keeps flask");
            for(int i=0;i<5;i++)use.TryUse(right,out _);
            int hp=dummy.Enemy;
            Check(!use.TryUse(right,out _) && dummy.Mana==0 && hp==dummy.Enemy,"insufficient mana");
            Check(use.TryUse(flask,out _) && dummy.Mana==2 && !use.TryUse(flask,out _),"single use");
            dummy.NextTurn();
            Check(dummy.Mana==5 && dummy.Health==24,"turn");
            foreach(var dir in new[]{Vector2Int.left,Vector2Int.right,Vector2Int.up,Vector2Int.down}){
                var grid=new BagInventory{MaxWidth=7,MaxHeight=6};
                grid.ResetGrid(3,3);
                grid.GrantExpansion(6);
                var edge=Vector2Int.one+2*dir;
                var side=new Vector2Int(dir.y,dir.x);
                Check(grid.ToggleExpansionCell(edge) && !grid.ToggleExpansionCell(edge+dir),"block thin extension "+dir);
                Check(grid.ToggleExpansionCell(edge+side) && !grid.ExpansionCandidates().Contains(edge+dir),
                    "one gap still blocks extension "+dir);
                Check(grid.ToggleExpansionCell(edge-side) && grid.ConfirmExpansion() &&
                    grid.ToggleExpansionCell(edge+dir),"complete edge opens next line "+dir);
            }
            bag.GrantExpansion(1);
            Check(bag.ToggleExpansionCell(new Vector2Int(-1,0)) && bag.ConfirmExpansion(),"partial column");
            bag.GrantExpansion(3);
            Check(!bag.ToggleExpansionCell(new Vector2Int(-2,0)) && bag.ToggleExpansionCell(new Vector2Int(-1,1)) &&
                bag.ToggleExpansionCell(new Vector2Int(-1,2)) && bag.ToggleExpansionCell(new Vector2Int(-2,1)),
                "selected cells complete previous column");
            Check(bag.ToggleExpansionCell(new Vector2Int(-1,2)) && bag.ExpansionSelection.Count==1 &&
                bag.IsSelectedForExpansion(new Vector2Int(-1,1)) && !bag.ConfirmExpansion(),"undo dependent column");
            var source=new BagInventory();
            source.ResetGrid(4,3);
            source.TryAdd(library.entries[13].item,out var old);
            int added=0,moved=0,changed=0;
            source.ItemAdded+=_=>added++;
            source.ItemMoved+=(_,_)=>moved++;
            source.Changed+=()=>changed++;
            using var draft=new BagInventory.Arrangement(source,new[]{library.entries[18].item},1);
            var shape=draft.Offers[0];
            Check(!draft.Pack(shape,Vector2Int.zero) && draft.Grid.TryMove(draft.Owned[0],Vector2Int.one)
                && draft.Pack(shape,Vector2Int.zero) && added+moved+changed==0,"draft ignores gaps without events");
            Check(draft.Commit(out var pick) && pick.SequenceEqual(new[]{0}) && old.Position==Vector2Int.one &&
                added==1 && moved==1 && changed==1 && !draft.Commit(out _),"atomic event and repeat protection");
        }
    }
}
