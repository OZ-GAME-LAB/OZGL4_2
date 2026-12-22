using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.UI;

namespace GameLab.UI
{
    // Isolated virtual devices feed Unity's normal input module, never the OS.
    public static partial class InventoryChecks
    {
        static IEnumerator<int> inputs;
        static double deadline;
        static int nextFrame;
        static bool background;
        static void BeginInputs(UiShowcase ui)
        {
            EditorApplication.update-=Tick;
            background=Application.runInBackground;
            Application.runInBackground=true;
            Record($"INVENTORY_FRAMES start={Time.frameCount} background={background} paused={EditorApplication.isPaused}");
            nextFrame=Time.frameCount+2;
            deadline=EditorApplication.timeSinceStartup+55;
            inputs=RunInputs(ui).GetEnumerator();
            EditorApplication.update+=DriveInputs;
        }
        static void DriveInputs()
        {
            try {
                if(EditorApplication.timeSinceStartup>deadline)throw new TimeoutException("Input suite timed out");
                EditorApplication.QueuePlayerLoopUpdate();
                if(Time.frameCount<nextFrame)return;
                if(inputs.MoveNext()){nextFrame=Time.frameCount+inputs.Current;return;}
                SessionState.SetInt(Key,2);
            }catch(Exception e){Failed(e);}
            EditorApplication.update-=DriveInputs;
            EndInputs();
            Stop();
        }
        static void EndInputs()
        {
            if(inputs==null)return;
            inputs.Dispose();
            inputs=null;
            Application.runInBackground=background;
            Record($"INVENTORY_FRAMES end={Time.frameCount} background={Application.runInBackground}");
        }

        static IEnumerable<int> RunInputs(UiShowcase ui)
        {
            var d=ui.inventory;
            var root=ui.root;
            var grid=ui.Bag.grid;
            var bag=ui.testBag.Inventory;
            var canvas=root.GetComponent<Canvas>();
            var module=EventSystem.current.currentInputModule as InputSystemUIInputModule;
            Check(module && module.point.action.enabled && module.leftClick.action.enabled && module.scrollWheel.action.enabled,
                "UI input module and enabled actions");
            var settings=InputSystem.settings;
            var editorMode=settings.editorInputBehaviorInPlayMode;
            var focusMode=settings.backgroundBehavior;
            // InputSystem destroys the default HideAndDontSave object when replaced. Clone only saved assets.
            var isolated=EditorUtility.IsPersistent(settings)?UnityEngine.Object.Instantiate(settings):settings;
            var actions=module.actionsAsset;
            var devices=actions.devices;
            Mouse mouse=null;
            Keyboard keyboard=null;
            Vector2 Point(Component c,float x=0,float y=0){
                var t=(RectTransform)c.transform;
                return RectTransformUtility.WorldToScreenPoint(canvas.renderMode==RenderMode.ScreenSpaceOverlay?null:canvas.worldCamera,
                    t.TransformPoint(t.rect.center+new Vector2(x,y)*grid.CellStep));
            }
            int Pointer(Vector2 p,bool pressed=false,float scroll=0){
                var state=new MouseState {position=p,scroll=Vector2.up*scroll}.WithButton(MouseButton.Left,pressed);
                InputSystem.QueueStateEvent(mouse,state);
                return 3;
            }
            int KeyInput(UnityEngine.InputSystem.Key code){
                InputSystem.QueueStateEvent(keyboard,code==UnityEngine.InputSystem.Key.None?new KeyboardState():new KeyboardState(code));
                return 3;
            }
            IEnumerable<int> Click(Component component){
                Vector2 p=Point(component);
                yield return Pointer(p);
                yield return Pointer(p,true);
                yield return Pointer(p);
            }

            try {
                isolated.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                isolated.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
                InputSystem.settings=isolated;
                mouse=InputSystem.AddDevice<Mouse>();
                keyboard=InputSystem.AddDevice<Keyboard>();
                actions.devices=new InputDevice[]{mouse,keyboard};
                d.ResetBag();
                yield return 4;
                Check(SessionState.GetInt(Key,0)==1 && !root.CapturesGameInput,"isolated input start");
                var first=grid.Items[0];
                var startPoint=Point(first,0,-.5f);
                yield return Pointer(startPoint);
                Record($"INVENTORY_POINTER {Screen.width}x{Screen.height} focused={EventSystem.current.isFocused} sent={startPoint}");
                Check(ui.tooltip.panel.gameObject.activeSelf && ui.tooltip.title.text.Contains("연습용 검"),"pointer hover");
                yield return Pointer(startPoint,false,120);
                Check(bag.Items[0].Size==new Vector2Int(2,1),"mouse scroll rotates once");
                var press=Point(first,.5f,0);
                var release=Point(first,0,-1);
                int cues=d.BagSoundCount;
                bool enabled=!root.muted && root.volume>0 && root.voice && root.style.sounds.volume>0;
                Check(!enabled || !d.sounds || !d.sounds.turn.weapon || d.LastBagSound==d.sounds.turn.weapon,"wheel uses metal turn");
                yield return Pointer(press);
                yield return Pointer(press,true);
                yield return Pointer(release,true);
                Check(root.Dragging && !ui.tooltip.panel.gameObject.activeSelf,"pointer drag hides tooltip");
                Check(d.BagSoundCount==cues+(enabled?1:0) && (!enabled || !d.sounds || d.sounds.lift.Contains(d.LastBagSound)),
                    "one lift on drag threshold");
                var liftCue=d.LastBagSound;
                bool liftActive=root.voice && root.voice.isPlaying;
                yield return Pointer(release);
                Check(!root.Dragging && bag.Items[0].Position==new Vector2Int(0,2),"real grid release");
                while(d.Lifting)yield return 1;
                Check(d.BagSoundCount==cues+(enabled?2:0) && (!enabled || !d.sounds || d.LastBagSound==d.sounds.bag.weapon),
                    "one placement at bag contact");
                Record($"BAG_AUDIO {liftCue?.name} playing={liftActive} {d.LastBagSound?.name} playing={root.voice && root.voice.isPlaying}");
                Check(d.Selected==null,"moving does not leave selection");
                foreach(var step in Click(first))yield return step;
                if(SessionState.GetBool(Key+".enhancement",false)){
                    deadline+=95;
                    float previousStep=Time.captureDeltaTime;
                    yield return Pointer(Point(d.enhance));
                    bool done=false;
                    Exception captureFailure=null;
                    System.Collections.IEnumerator Film(){
                        int startFrame=Time.frameCount;
                        for(int frame=0;frame<180;frame++){
                            yield return null;
                            try{
                                if(Time.frameCount!=startFrame+frame+1)throw new InvalidOperationException("Capture skipped a player frame");
                                if(frame==12 || frame==62 || frame==112)d.enhance.onClick.Invoke();
                                UiCapture.Capture(root,1920,1080,Output+"-Power"+frame.ToString("D3")+".png");
                            }catch(Exception ex){captureFailure=ex;break;}
                        }
                        done=true;
                    }
                    Time.captureDeltaTime=.04f;
                    Coroutine render=null;
                    try{
                        render=ui.StartCoroutine(Film());
                        while(!done)yield return 1;
                        if(captureFailure!=null)throw captureFailure;
                        Check(bag.Items[0].Enhancement==3,"180 continuous frames across three upgrades");
                    }finally{
                        Time.captureDeltaTime=previousStep;
                        if(!done && ui && render!=null)ui.StopCoroutine(render);
                    }
                }else{
                    foreach(var step in Click(d.enhance))yield return step;
                    Check(bag.Items[0].Enhancement==1,"one click one enhancement");
                }
                foreach(var step in Click(d.reset))yield return step;
                Check(bag.Items[0].Enhancement==0,"reset with mouse");
                foreach(var step in Click(first))yield return step;
                Check(d.Selected==bag.Items[0],"click chooses slot");
                var emptyPoint=Point(first,1,-.5f);
                yield return Pointer(emptyPoint);
                yield return Pointer(emptyPoint,true);
                yield return Pointer(emptyPoint);
                Check(d.Selected==null && !first.highlight.enabled && !d.use.interactable,"empty cell clears selection");
                var shield=grid.Items[2];
                var corner=Point(shield,.85f,.84f);
                yield return Pointer(Point(shield,-.83f,-.8f));
                yield return Pointer(Point(shield,-.83f,-.8f),true);
                yield return Pointer(corner,true);
                Check(grid.PreviewValid && grid.Preview.Position==new Vector2Int(2,0),"2x2 snaps inside corner");
                Check(SourceVisible(shield,false) && d.Lifted.model.Visible &&
                    grid.PreviewImage.color.a>0 && grid.PreviewImage.color.a<.5f,"drag clears source and shows separate preview");
                while(d.Lifting)yield return 1;
                float expectedGrip=40f*canvas.scaleFactor;
                float shieldGap=Vector2.Distance((Vector2)d.Lifted.transform.position,corner);
                Record($"GRIP shield={shieldGap:F2}px");
                Check(Mathf.Abs(shieldGap-expectedGrip)<.5f,"shield grip is 40 px at FHD");
                UiCapture.Capture(root,1920,1080,Output+"-ShieldPreview.png");
                var outside=Point(shield,3.2f,0);
                yield return Pointer(outside,true);
                yield return 14;
                Check(!grid.OverGrid && SourceVisible(shield,false) &&
                    d.Lifted.model.Visible && grid.PreviewImage.color.a==0,"only empty cells remain while carried outside grid");
                UiCapture.Capture(root,1920,1080,Output+"-SourcePocket.png");
                yield return Pointer(corner,true);
                yield return KeyInput(UnityEngine.InputSystem.Key.R);
                Check(!enabled || !d.sounds || !d.sounds.turn.armor || d.LastBagSound==d.sounds.turn.armor,"held shield uses wood turn");
                yield return KeyInput(UnityEngine.InputSystem.Key.None);
                yield return KeyInput(UnityEngine.InputSystem.Key.Escape);
                yield return KeyInput(UnityEngine.InputSystem.Key.None);
                yield return Pointer(corner);
                Check(!root.Dragging && grid.Preview==null && bag.Items[2].QuarterTurns==0 && SourceVisible(shield,true),
                    "escape restores shield and discards preview turns");
                UiCapture.Capture(root,1920,1080,Output+"-SourceRestored.png");
                var original=bag.Items[0];
                var bottom=Point(first,.5f,-1.5f);
                foreach(float end in new[]{-.72f,.72f}){
                    yield return Pointer(Point(first,0,end));
                    yield return Pointer(Point(first,0,end),true);
                    yield return Pointer(bottom,true);
                    yield return Pointer(bottom,true,120);
                    Check(grid.PreviewValid && grid.Preview.Position==new Vector2Int(0,2) &&
                        grid.Preview.QuarterTurns==1 && original.QuarterTurns==0,"same snap from either end");
                    yield return Pointer(bottom,true,-120);
                    Check(grid.Preview.QuarterTurns==0,"reverse drag scroll");
                    yield return KeyInput(UnityEngine.InputSystem.Key.R);
                    yield return KeyInput(UnityEngine.InputSystem.Key.None);
                    Check(grid.PreviewValid && grid.Preview.QuarterTurns==1 && grid.Preview.Position==new Vector2Int(0,2),"R while still");
                    if(end<0){
                        UiCapture.Capture(root,1920,1080,Output+"-Snap.png");
                        yield return Pointer(Point(grid.Items[2],.35f,.35f),true);
                        Check(!grid.PreviewValid && grid.OverGrid,"blocked by occupied cell");
                        Check(!grid.Items[1].Linked && !d.links.Sweeping,"blocked cell clears link preview");
                        UiCapture.Capture(root,1920,1080,Output+"-Blocked.png");
                        yield return Pointer(Point(grid.Items[2],.35f,.35f));
                        Check(!root.Dragging && original.Position==Vector2Int.zero && original.QuarterTurns==0 &&
                            SourceVisible(first,true),"invalid release restores pose and trim");
                    }else{
                        yield return Pointer(bottom);
                        Check(!root.Dragging && original.Position==new Vector2Int(0,2) && original.QuarterTurns==1 &&
                            SourceVisible(first,true),"commit preview pose and restore trim");
                    }
                }
                InputSystem.QueueStateEvent(keyboard,new KeyboardState(UnityEngine.InputSystem.Key.LeftCtrl,UnityEngine.InputSystem.Key.Z));
                yield return 3;
                yield return KeyInput(UnityEngine.InputSystem.Key.None);
                Check(original.Position==Vector2Int.zero && original.QuarterTurns==0 && !d.UndoMove(),
                    "Ctrl+Z restores pose and orientation only once");
                d.ResetBag();
                yield return 3;
                int beforeImpact=d.landing.SoundCount;
                yield return KeyInput(UnityEngine.InputSystem.Key.F7);
                yield return KeyInput(UnityEngine.InputSystem.Key.None);
                Check(d.Sorting && d.modelRewards.Length==d.library.entries.Length,"F7 opens the full catalog");
                Check(d.randomDrop.isActiveAndEnabled && d.randomDrop.interactable && d.guidance.text.Contains("F8"),"test reroll and shortcuts");
                bool audible=false;
                while(d.Stage.Falling){
                    if(d.landing.SoundCount>beforeImpact && root.voice && root.voice.isPlaying)audible=true;
                    yield return 1;
                }
                int afterImpact=d.landing.SoundCount;
                Record("LANDING clips="+new[]{d.landing.weapons,d.landing.armor,d.landing.gems,d.landing.consumables}.Sum(a=>a?.Length??0)+
                    " cues="+(afterImpact-beforeImpact)+" playing="+audible+" muted="+root.muted+" volume="+root.volume);
                var landed=d.picks.Where(p=>p.isActiveAndEnabled && p.icon.enabled).ToArray();
                int materials=landed.Select(p=>p.Item.Record.category).Distinct().Count();
                int landingCues=afterImpact-beforeImpact;
                bool quiet=root.muted || root.volume<=0 || !root.voice || root.style.sounds.volume<=0;
                Check(quiet?landingCues==0:landingCues>=materials && landingCues<=landed.Length,"first contact by material");
                IEnumerable<int> Press(UnityEngine.InputSystem.Key key){
                    yield return KeyInput(key);
                    yield return KeyInput(UnityEngine.InputSystem.Key.None);
                }
                foreach(var step in Press(UnityEngine.InputSystem.Key.F9))yield return step;
                Check(d.Sorting && !d.following.gameObject.activeSelf && d.picks[5].Item.Data.Data.id==11001,"F9 directly from all models");
                foreach(var step in Press(UnityEngine.InputSystem.Key.F7))yield return step;
                Check(d.Sorting && d.following.gameObject.activeSelf,"F7 directly from mixed sample");
                foreach(var step in Press(UnityEngine.InputSystem.Key.F6))yield return step;
                Check(!d.Sorting && ui.Current=="bag","F6 closes sample");
                foreach(var step in Click(first))yield return step;
                Check(d.Selected==bag.Items[0],"selection activated");
                foreach(var step in Press(UnityEngine.InputSystem.Key.Escape))yield return step;
                Check(d.Selected==null && ui.Current=="bag","escape deselects before navigation");
                foreach(var step in Press(UnityEngine.InputSystem.Key.F8))yield return step;
                Check(d.Sorting && !d.Stage.InWorld && !d.viewport.enabled && d.picks.Select(p=>p.Item.Data).Distinct().Count()==6,"F8 opens six random drops");
                var originalOffers=d.picks.Select(p=>p.Item).ToArray();
                foreach(var step in Click(d.randomDrop))yield return step;
                Check(d.Sorting && d.Stage.Falling && !d.following.gameObject.activeSelf &&
                    d.picks.All(p=>p.Item!=null && !originalOffers.Contains(p.Item) && d.modelRewards.Contains(p.Item.Data)) &&
                    d.picks.Select(p=>p.Item.Data).Distinct().Count()==6 && bag.Items.Count==4,"random button drops six distinct models");
                while(d.Stage.Falling)yield return 1;
                UiCapture.Capture(root,1920,1080,Output+"-Random.png");
                d.CancelTray();
                yield return KeyInput(UnityEngine.InputSystem.Key.F9);
                yield return KeyInput(UnityEngine.InputSystem.Key.None);
                Check(d.Sorting && d.tray.activeInHierarchy,"F9 opens mixed ground");
                while(d.Stage.Falling)yield return 1;
                var pilot=d.picks[5];
                var appearance=d.library.Find(pilot.Item.Data);
                Check(pilot.Item.Data.Data.id==11001 && appearance.model && appearance.model.triangles.Length==9000 &&
                    pilot.surface.model.Visible && pilot.Front==appearance.sprite && first.icon.sprite==pilot.Front,"3K mesh on floor and front in bag");
                var originalPoint=Point(pilot);
                var bystander=Point(d.picks[0]);
                int renders=pilot.surface.model.Draws;
                yield return 4;
                Check(renders==pilot.surface.model.Draws,"no mesh redraw while sleeping");
                yield return Pointer(Point(pilot));
                Check(ui.tooltip.icon.sprite==pilot.Front && ui.tooltip.panel.gameObject.activeSelf,"pilot tooltip uses front");
                UiCapture.Capture(root,1920,1080,Output+"-PilotHover.png");
                yield return Pointer(Point(pilot),true);
                yield return Pointer(Point(first,1,-1),true);
                Check(d.Lifting && d.Lifted.model.Visible,"drag lifts live model");
                UiCapture.Capture(root,1920,1080,Output+"-PilotLift.png");
                while(d.Lifting)yield return 1;
                Check(d.Lifted.model.Visible && d.heldIcon.color.a>0 && d.heldIcon.color.a<.5f &&
                    Vector2.Distance(d.Lifted.transform.position,d.heldIcon.transform.position)>15*canvas.scaleFactor,"mesh independent of grid ghost");
                Check(d.heldIcon.sprite==pilot.Front && grid.PreviewValid &&
                    grid.Preview.Position==Vector2Int.one && grid.Preview.QuarterTurns==0,"pilot snaps upright");
                float gripGap=Vector2.Distance((Vector2)d.Lifted.transform.position,Point(first,1,-1));
                Record($"GRIP sword={gripGap:F2}px");
                Check(Mathf.Abs(gripGap-expectedGrip)<.5f,"sword grip is 40 px at FHD");
                UiCapture.Capture(root,1920,1080,Output+"-PilotSnap.png");
                yield return Pointer(Point(first,1,-1));
                Check(d.Model.ItemAt(Vector2Int.one)==pilot.Item && bag.Items.Count==4,"pilot placement");
                Check(!d.randomDrop.interactable,"picked item protects against reroll");
                foreach(var step in Press(UnityEngine.InputSystem.Key.F8))yield return step;
                Check(d.Model.Items.Count==5 && d.Model.ItemAt(Vector2Int.one)==pilot.Item,"hotkey protects pending selection");
                int priorCues=d.landing.SoundCount;
                bool soundsOn=!quiet;
                void CheckReturnSound(string path){
                    if(!soundsOn || d.landing.weapons==null || d.landing.weapons.Length==0)return;
                    Check(d.landing.weapons.Contains(d.landing.LastSound),"floor uses its existing weapon clip on "+path);
                    Record($"FLOOR_AUDIO {path} {d.landing.LastSound.name}");
                }
                foreach(var step in Click(grid.Items[4]))yield return step;
                while(d.Stage.Falling)yield return 1;
                Check(d.landing.SoundCount==priorCues+(soundsOn?1:0),"one cue when clicked back to floor");
                CheckReturnSound("click");
                Check(pilot.surface.model.Visible && pilot.gameObject.activeInHierarchy && (Point(pilot)-originalPoint).magnitude<65*canvas.scaleFactor &&
                    (Point(d.picks[0])-bystander).magnitude<1,"return to settled pose without rearranging neighbors");
                originalPoint=Point(pilot);
                var rebound=FreePoint(d,pilot);
                priorCues=d.landing.SoundCount;
                yield return Pointer(originalPoint);
                yield return Pointer(originalPoint,true);
                yield return Pointer(rebound,true);
                Check(root.Dragging,"lift from floor for return");
                yield return KeyInput(UnityEngine.InputSystem.Key.Escape);
                yield return KeyInput(UnityEngine.InputSystem.Key.None);
                yield return Pointer(rebound);
                Check(!root.Dragging && d.landing.SoundCount==priorCues,"escape cancels without landing cue");
                yield return Pointer(originalPoint);
                yield return Pointer(originalPoint,true);
                yield return Pointer(rebound,true);
                while(d.Lifting)yield return 1;
                yield return Pointer(rebound);
                while(d.Stage.Falling)yield return 1;
                Check((Point(pilot)-rebound).magnitude<55*canvas.scaleFactor && (Point(pilot)-originalPoint).magnitude>65*canvas.scaleFactor,"drop follows pointer, not origin");
                Check(!root.Dragging && d.landing.SoundCount==priorCues+(soundsOn?1:0),"one cue when released on floor");
                CheckReturnSound("release");
                foreach(var step in Click(pilot))yield return step;
                Check(d.Lifting && d.Lifted.model.Visible,"click lifts same model");
                UiCapture.Capture(root,1920,1080,Output+"-ClickLift.png");
                while(d.Lifting)yield return 1;
                Check(d.Model.Items.Count==5 && grid.Items[4].icon.canvasRenderer.GetAlpha()>.99f,"click reveals front once");
                priorCues=d.landing.SoundCount;
                var bagPoint=Point(grid.Items[4]);
                yield return Pointer(bagPoint);
                yield return Pointer(bagPoint,true);
                yield return Pointer(originalPoint,true);
                while(d.Lifting)yield return 1;
                yield return Pointer(originalPoint);
                while(d.Stage.Falling)yield return 1;
                Check((Point(pilot)-originalPoint).magnitude<65*canvas.scaleFactor,"bag to ground follows release");
                Check(d.Model.Items.Count==4 && d.landing.SoundCount==priorCues+(soundsOn?1:0),"one cue when dragged out of bag");
                CheckReturnSound("bag-to-floor");
                var longPick=d.picks[0];
                var floorPoint=Point(longPick);
                var row=Point(first,1,-1.5f);
                yield return Pointer(floorPoint);
                yield return Pointer(floorPoint,true);
                yield return Pointer(row,true);
                Check(root.Dragging && grid.OverGrid && !grid.PreviewValid,"long item blocked upright");
                while(d.Lifting)yield return 1;
                var rotationStart=d.Lifted.Rotation;
                yield return Pointer(row,true,-120);
                float change=Quaternion.Angle(rotationStart,d.Lifted.Rotation);
                Check(change>0 && change<90,"intermediate wheel rotation visible");
                Check(grid.PreviewValid && grid.Preview.QuarterTurns==3 && longPick.Item.QuarterTurns==0,"rotate floor item counterclockwise");
                yield return Pointer(row,true,120);
                yield return KeyInput(UnityEngine.InputSystem.Key.R);
                yield return KeyInput(UnityEngine.InputSystem.Key.None);
                Check(grid.PreviewValid && grid.Preview.Position==new Vector2Int(0,2) && grid.Preview.QuarterTurns==1,"floor R snap");
                yield return 12;
                UiCapture.Capture(root,1920,1080,Output+"-FloorSnap.png");
                yield return Pointer(row);
                Check(d.Model.Items.Count==5 && d.Model.Items[4].QuarterTurns==1 && bag.Items.Count==4,"floor release commits to draft");
                foreach(var step in Click(grid.Items[4]))yield return step;
                while(d.Stage.Falling)yield return 1;
                Check(d.Model.Items.Count==4 && longPick.icon.enabled && longPick.Item.QuarterTurns==0,"release back to ground");
                var pick=d.picks[4];
                var pos=Point(pick);
                yield return Pointer(pos);
                CheckFloorTip(ui,pick);
                Check(ui.tooltip.title.text.Contains("붉은 보석"),"pointer drop hover");
                yield return Pointer(pos,true);
                var destination=Point(first,1,-.5f);
                yield return Pointer(destination,true);
                Check(root.Dragging && !ui.tooltip.panel.gameObject.activeSelf && d.heldIcon.gameObject.activeSelf,"drag pickup");
                yield return KeyInput(UnityEngine.InputSystem.Key.R);
                yield return KeyInput(UnityEngine.InputSystem.Key.None);
                yield return KeyInput(UnityEngine.InputSystem.Key.Escape);
                yield return KeyInput(UnityEngine.InputSystem.Key.None);
                yield return Pointer(destination);
                Check(d.Sorting && !root.Dragging && pick.icon.enabled && d.Model.Items.Count==4 &&
                    grid.Preview==null && pick.Item.QuarterTurns==0,"escape then release cannot pick");
                yield return Pointer(pos);
                yield return Pointer(pos,true);
                yield return Pointer(destination,true);
                yield return Pointer(destination);
                Check(d.Model.ItemAt(Vector2Int.one)?.Data==d.sampleRewards[4] && bag.Items.Count==4 && !pick.gameObject.activeSelf,
                    "pointer placement and live isolation");
                foreach(var step in Click(d.confirm))yield return step;
                Check(d.LeavingLoot,"floor warning before continuing");
                foreach(var step in Click(d.discardAccept))yield return step;
                Check(!d.Sorting && bag.Items.Count==5 && bag.ItemAt(Vector2Int.one)!=null,"pointer confirmation");
                d.ConfirmTray();
                Check(!d.UndoMove() && bag.Items.Count==5,"confirmation cannot duplicate or undo a pickup");
                for(int i=0;i<150 && d.tray.activeSelf;i++)yield return 1;
                Check(!d.tray.activeSelf && d.controls.activeSelf && !root.CapturesGameInput,"loot layer releases after confirmation");
                foreach(var step in Click(d.lootButton))yield return step;
                Check(d.Sorting && d.tray.activeSelf && d.tray.GetComponent<CanvasGroup>().blocksRaycasts,
                    "reopen as soon as the new controls receive clicks");
                while(d.Stage.Falling)yield return 1;
                Check((Point(pilot)-originalPoint).sqrMagnitude>.001f,"new encounter gets fresh positions");
                foreach(var step in Click(d.picks[5]))yield return step;
                Record($"BAG_REOPEN sorting={d.Sorting} count={d.Model.Items.Count} tooltip={ui.tooltip.panel.gameObject.activeSelf} available={d.picks[5].IsInteractable()}");
                Check(d.Sorting && d.Model.Items.Count==6 && !ui.tooltip.panel.gameObject.activeSelf,"one click one pickup");
                yield return KeyInput(UnityEngine.InputSystem.Key.Escape);
                yield return KeyInput(UnityEngine.InputSystem.Key.None);
                Check(!d.Sorting && bag.Items.Count==5 && !root.CapturesGameInput,"Escape restores bag and releases input");
                foreach(var step in Click(d.expand))yield return step;
                Check(d.Expanding && !ui.Bag.action.button.interactable,"expansion requires selection");
                for(int x=0;x<3;x++){
                    int index=bag.ExpansionCandidates().IndexOf(new Vector2Int(x,3));
                    if(index<0)throw new Exception("Expansion cell missing");
                    var cell=grid.content.GetChild(bag.OpenCount+bag.ExpansionSelection.Count+index);
                    foreach(var step in Click(cell))yield return step;
                }
                Check(bag.CanConfirmExpansion,"three mouse picks");
                foreach(var step in Click(ui.Bag.action.button))yield return step;
                Check(bag.OpenCount==15 && !d.Expanding,"pointer expansion confirmed");
                Check(!enabled || !d.sounds || !d.sounds.expand || d.LastBagSound==d.sounds.expand,"expansion uses its own cue");
                d.ResetBag();
                Check(d.links.PulseCount==0 && grid.TileAt(Vector2Int.zero).rectTransform.localScale==Vector3.one,
                    "reset cancels new cell feedback");
                for(int i=0;i<4;i++)bag.TryAdd(d.library.entries[24].item,out _);
                Check(bag.UsedCount==bag.OpenCount,"full grid");
                foreach(var step in Click(d.lootButton))yield return step;
                while(d.Stage.Falling)yield return 1;
                foreach(var step in Click(d.picks[4]))yield return step;
                Check(d.Sorting && !d.confirm.interactable && d.picks[4].gameObject.activeSelf && bag.UsedCount==12,"full grid keeps loot");
                foreach(var step in Click(d.skip))yield return step;
                Check(d.LeavingLoot,"floor warning before continuing");
                foreach(var step in Click(d.discardAccept))yield return step;
                Check(!d.Sorting && bag.UsedCount==12 && !root.CapturesGameInput,"skip with full bag");
                d.ResetBag();
                var gemView=grid.Items[1];
                IEnumerable<int> MoveGem(float row,int expected,string label){
                    var from=Point(gemView);
                    var to=Point(first,1,.5f-row);
                    int before=d.BagSoundCount;
                    yield return Pointer(from);
                    yield return Pointer(from,true);
                    yield return Pointer(to,true);
                    Check(grid.PreviewValid && d.BagSoundCount==before+(enabled?1:0),"preview plays only lift: "+label);
                    Check(first.Linked==(row<2) && !d.links.Sweeping && !grid.Items[2].Linked,
                        "only affected gear reacts to the preview: "+label);
                    yield return Pointer(to);
                    while(d.Lifting)yield return 1;
                    Check(d.BagSoundCount==before+(enabled?expected:0) && bag.Items[1].Position==new Vector2Int(1,(int)row),
                        "link sound: "+label);
                }
                foreach(var step in MoveGem(1,2,"same pair in a different cell"))yield return step;
                foreach(var step in MoveGem(2,2,"break"))yield return step;
                foreach(var step in MoveGem(0,3,"reconnect once"))yield return step;
                Check(!enabled || !d.sounds || d.LastBagSound==d.sounds.link,"link follows placement on contact");
                Check(root.reduceMotion || (d.links.Sweeping && d.links.RisingCount==1),"one gear arrow with link sound");
                Record($"BAG_LINK {d.LastBagSound?.name} playing={root.voice && root.voice.isPlaying}");
                int afterLink=d.BagSoundCount;
                yield return Pointer(Point(first));
                yield return Pointer(Point(gemView));
                yield return Pointer(Point(first));
                Check(d.BagSoundCount==afterLink,"hover and repeated inspection are silent");
                foreach(var step in Click(first))yield return step;
                Check(d.Selected==bag.Items[0] && (!enabled || !d.sounds || d.LastBagSound==d.sounds.select),"pointer item selection sound");
                for(int rank=1;rank<=3;rank++){
                    foreach(var step in Click(d.enhance))yield return step;
                    Check(d.Selected.Enhancement==rank && (!enabled || !d.sounds || d.LastBagSound==d.sounds.enhance[rank-1]),
                        "pointer enhancement sound "+rank);
                    Record($"BAG_RANK {rank} {d.LastBagSound?.name} playing={root.voice && root.voice.isPlaying}");
                }
                foreach(var step in Click(d.discard))yield return step;
                Check(root.HasModal && d.discardName.text.Contains("+3"),"pointer opens discard");
                Check(d.promptIcons.Count(i => i.isActiveAndEnabled) == 1 &&
                    d.promptIcons[0].sprite == d.library.Find(d.Selected.Data).sprite &&
                    !d.promptOverflow.gameObject.activeInHierarchy, "discard previews only the selected item");
                var marker = root.GetComponent<KeyboardFocus>().marker;
                Check(!marker.gameObject.activeSelf, "mouse opens dialog without keyboard marker");
                foreach (var step in Press(UnityEngine.InputSystem.Key.RightArrow)) yield return step;
                Check(marker.gameObject.activeInHierarchy &&
                    EventSystem.current.currentSelectedGameObject == d.discardAccept.gameObject, "arrow selects discard");
                foreach (var step in Press(UnityEngine.InputSystem.Key.Tab)) yield return step;
                Check(EventSystem.current.currentSelectedGameObject == d.discardCancel.gameObject,
                    "tab stays in the dialog");
                foreach(var step in Click(d.discardCancel))yield return step;
                Check(!root.HasModal && bag.Items.Count==4,"pointer cancel keeps item");
                foreach(var step in Click(d.discard))yield return step;
                foreach(var step in Click(d.discardAccept))yield return step;
                Check(!root.HasModal && bag.Items.Count==3 && d.Selected==null,"pointer discard only after confirmation");
                d.ResetBag();
                foreach(var step in Click(d.lootButton))yield return step;
                Check(!d.trayDiscard.gameObject.activeSelf && !d.switchTray.gameObject.activeSelf,"loot has no discard or separate mat");
                foreach(var step in Click(first))yield return step;
                Check(d.Sorting && d.OnGround && bag.Items.Count==4 && d.Model.Items.Count==3,"owned item stays on the shared floor");
                foreach(var step in Click(d.skip))yield return step;
                Check(d.LeavingLoot && root.HasModal && bag.Items.Count==4,"leaving warns before loss");
                Check(d.promptIcons[0].isActiveAndEnabled &&
                    d.promptIcons[0].sprite == d.library.Find(bag.Items[0].Data).sprite,
                    "warning shows unpacked belongings before new loot");
                foreach(var step in Click(d.discardCancel))yield return step;
                Check(!root.HasModal && d.Sorting && d.Model.Items.Count==3,"back to floor preserves changes");
                foreach(var step in Press(UnityEngine.InputSystem.Key.Escape))yield return step;
                Check(!d.Sorting && bag.Items.Count==4 && !root.CapturesGameInput,"escape restores practice bag");
                d.ResetBag();
                foreach(var step in Click(ui.Bag.action.button))yield return step;
                Check(ui.Current=="village","leave bag");
                while(root.IsBlocked)yield return 1;
                yield return KeyInput(UnityEngine.InputSystem.Key.F6);
                yield return KeyInput(UnityEngine.InputSystem.Key.None);
                while(root.IsBlocked)yield return 1;
                Check(ui.Current=="bag" && d.gameObject.activeInHierarchy && !root.CapturesGameInput,"F6 returns to desk");
                ui.Show("battle");
                while(root.IsBlocked)yield return 1;
                foreach(var step in Press(UnityEngine.InputSystem.Key.F10))yield return step;
                Check(ui.Current=="reward" && !d.Sorting,"F10 opens victory before loot");
                while(ui.clock<.17f && ui.Current=="reward")yield return 1;
                var floorPointOnScreen=new Vector2(Screen.width*.72f,Screen.height*.45f);
                yield return Pointer(floorPointOnScreen,true);
                Check(ui.Current=="reward","victory waits for release");
                yield return Pointer(floorPointOnScreen);
                while(root.IsBlocked)yield return 1;
                var rehearsal=ui.GetComponent<UiRehearsal>();
                Check(ui.Current=="bag" && d.Sorting && d.Model.Items.Count==4,"victory releases before chest pickup");
                if(rehearsal.coffer.skip.gameObject.activeInHierarchy)
                    foreach(var step in Press(UnityEngine.InputSystem.Key.Escape))yield return step;
                Check(ui.Current=="bag" && d.Sorting && !root.CapturesGameInput && d.Model.Items.Count==4,
                    "skip gesture cannot collect loot");
                while(d.Stage.Falling)yield return 1;
                foreach(var step in Click(d.picks[2]))yield return step;
                Check(d.Model.Items.Count==5 && bag.Items.Count==4,"ground pickup after fade");
                while(d.Lifting)yield return 1;
                foreach(var step in Click(d.confirm))yield return step;
                Check(d.LeavingLoot,"floor warning before continuing");
                foreach(var step in Click(d.discardAccept))yield return step;
                Check(ui.Current=="map/camp" && bag.Items.Count==5,"reward commits once before map");
                IEnumerable<int> ChooseRoad(Dungeon.NodeType type){
                    while(root.IsBlocked || ui.currentPanel.GetComponent<UiEntrance>()?.Running==true)yield return 1;
                    var routes=rehearsal.routes;
                    Check(routes.Selected?.Type==type,"map selected "+type);
                    var pin=routes.GetComponentsInChildren<UiControl>().First(p=>p.button.IsInteractable());
                    foreach(var step in Click(pin))yield return step;
                    foreach(var step in Click(ui.currentPanel.Find("control_j-btn_3").anchor))yield return step;
                    while(root.IsBlocked || routes.Entering)yield return 1;
                }
                foreach(var step in ChooseRoad(Dungeon.NodeType.Rest))yield return step;
                Check(ui.Current=="rest","camp from reward map");
                // 전투별 보상 예시
                ui.Show("enemy/elite");
                ui.FinishBattle();
                Check(ui.Current=="reward/elite","elite victory");
                while(ui.Current=="reward/elite" || root.IsBlocked || rehearsal.coffer.skip.gameObject.activeInHierarchy)yield return 1;
                Check(d.Sorting && !root.CapturesGameInput,"auto transition to loot");
                foreach(var step in Click(d.skip))yield return step;
                Check(d.LeavingLoot,"floor warning before continuing");
                foreach(var step in Click(d.discardAccept))yield return step;
                Check(bag.Items.Count==5,"skip leaves bag intact");
                Check(ui.Current=="map/boss","elite advances past camp");
                ui.Show("enemy");
                ui.FinishBattle();
                while(ui.Current=="reward" || root.IsBlocked || rehearsal.coffer.skip.gameObject.activeInHierarchy)yield return 1;
                Check(d.Sorting && d.skip.IsInteractable(),"middle boss reward");
                foreach(var step in Click(d.skip))yield return step;
                Check(d.LeavingLoot,"floor warning before continuing");
                foreach(var step in Click(d.discardAccept))yield return step;
                Check(ui.Current=="map/boss" && bag.Items.Count==5,"final route and unchanged bag");
                foreach(var step in ChooseRoad(Dungeon.NodeType.FinalBoss))yield return step;
                Check(ui.Current=="enemy/final" && ui.EnemyCount==1,"final boss from map");
                foreach(var step in Click(ui.currentPanel.Find("control_pause_0").anchor))yield return step;
                while(root.IsBlocked)yield return 1;
                Check(ui.Current=="battle/menu","pause from final boss");
                foreach(var step in Click(ui.currentPanel.Find("control_button_4").anchor))yield return step;
                while(root.IsBlocked)yield return 1;
                Check(ui.Current=="enemy/final" && ui.EnemyCount==1,"resume returns to final boss");
                ui.FinishBattle();
                Check(ui.Current=="result" && !d.Sorting,"final victory opens result");
                ui.Show("codex");
                var binding=ui.currentPanel.GetComponent<CodexBinding>();
                Check(binding && binding.Busy && root.IsBlocked,"journal opens before interaction");
                while(root.IsBlocked)yield return 1;
                var journal=ui.currentPanel.GetComponent<ItemBrowser>();
                var viewer=journal.inspection;
                Check(viewer && viewer.renderer3D.Visible && viewer.CurrentId==journal.CurrentId,"codex starts with displayed model");
                Check(journal.GetComponentsInChildren<InventoryMeshView>(true).Length==1 &&
                    System.Array.TrueForAll(journal.icons,icon=>icon && icon.sprite && icon.preserveAspect &&
                    !icon.GetComponentInChildren<InventoryMeshView>(true)),"only detail uses a mesh, grid uses 2D sprites");
                foreach(var step in Click(journal.panel.Find("control_j-card_3").anchor))yield return step;
                Check(journal.CurrentId==12001 && viewer.CurrentId==12001,"choose shield by pointer");
                while(Quaternion.Angle(Quaternion.identity,viewer.Pose)<1.5f)yield return 1;
                Check(viewer.Spinning && viewer.renderer3D.Draws>1,"slow rotation runs after front view");
                foreach(var step in Click(viewer.spin))yield return step;
                var stopped=viewer.Pose;
                int restingDraws=viewer.renderer3D.Draws;
                yield return 5;
                Check(!viewer.Spinning && stopped==viewer.Pose && restingDraws==viewer.renderer3D.Draws,"pause keeps model and skips draws");
                var origin3d=Point(viewer);
                var drag3d=origin3d+new Vector2(137,45)*canvas.scaleFactor;
                yield return Pointer(origin3d);
                yield return Pointer(origin3d,true);
                yield return Pointer(drag3d,true);
                Check(root.Dragging && Quaternion.Angle(stopped,viewer.Pose)>90,"drag turns actual mesh");
                foreach(var step in Press(UnityEngine.InputSystem.Key.Escape))yield return step;
                yield return Pointer(drag3d);
                Check(ui.Current=="codex" && !root.Dragging && stopped==viewer.Pose,"escape restores angle without leaving codex");
                yield return Pointer(origin3d);
                yield return Pointer(origin3d,true);
                yield return Pointer(drag3d,true);
                yield return Pointer(drag3d);
                Check(!root.Dragging && Quaternion.Angle(stopped,viewer.Pose)>90,"release retains angle");
                foreach(var step in Click(viewer.reset))yield return step;
                while(Quaternion.Angle(Quaternion.identity,viewer.Pose)>.1f)yield return 1;
                Check(!viewer.Spinning && !root.CapturesGameInput,"reset front without unpausing");
                foreach(var step in Click(viewer.spin))yield return step;
                Check(viewer.Spinning,"resume model rotation");
                foreach(var step in Click(journal.next))yield return step;
                Check(journal.Page==1 && viewer.CurrentId==journal.CurrentId,"page switches model");
                foreach(var step in Click(journal.panel.Find("control_j-btn_3").anchor))yield return step;
                int gems=journal.library.entries.Count(art=>art.item.Data.category==ItemCategory.Gem);
                Check(gems>0 && ui.Current=="codex/gem" && journal.Total==gems && viewer.CurrentId==journal.CurrentId,"category switches model");
                foreach(var step in Click(journal.panel.Find("control_tier_0").anchor))yield return step;
                int firstGrade=journal.library.entries.Count(art=>art.item.Data.category==ItemCategory.Gem && (int)art.item.Data.tier==0);
                Check(firstGrade>0 && journal.Total==firstGrade,"gem tier filter");
                foreach(var category in new[]{ItemCategory.Support,ItemCategory.Event})
                {
                    string mode=category==ItemCategory.Support?"support":"event";
                    var section=journal.sections.Single(s=>s.mode==mode);
                    foreach(var step in Click(section.tab.GetComponent<UnityEngine.UI.Button>()))yield return step;
                    var entries=journal.library.entries.Where(e=>e.item.Data.category==category).ToArray();
                    Check(journal.Total==entries.Length && entries.Any(e=>e.item.Data.id==viewer.CurrentId),"codex "+mode);
                }
                foreach(var step in Click(journal.panel.Find("control_j-btn_5").anchor))yield return step;
                Check(binding.Busy && binding.ClosingNow && root.IsBlocked,"close plays before leaving journal");
                while(binding.Busy)yield return 1;
                Check(ui.Current=="village" && !viewer.renderer3D.Visible && !root.Dragging,"closing codex releases renderer");
                Check(journal.footprint && journal.footprint.GetComponent<CanvasRenderer>() && !journal.footprint.raycastTarget,
                    "codex shape is rendered and cannot intercept a click");
                ui.Show("title");
                ui.Handle("start");
                ui.Show("village");
                ui.Show("bag",true);
                while(root.IsBlocked || ui.currentPanel.GetComponent<UiEntrance>()?.Running==true)yield return 1;
                Check(!d.use.gameObject.activeSelf && !d.use.interactable,"no practice action in village");
                ui.Show("shop");
                while(root.IsBlocked || ui.currentPanel.GetComponent<UiEntrance>()?.Running==true)yield return 1;
                var store=ui.currentPanel.GetComponent<MerchantCounter>();
                CheckSlotArt(store.bag.grid.content);
                CheckSlotArt(store.stock.content);
                var submit=ui.currentPanel.Find("control_j-btn_5").control.button;
                var swordView=store.bag.grid.Items.First(v=>v.isActiveAndEnabled && v.entry.source.Record.id==11001);
                int packed=bag.UsedCount;
                foreach(var step in Click(swordView))yield return step;
                Check(store.Selling && store.Selected==swordView.entry.source && submit.IsInteractable(),"shop selects exact bag item");
                var previewCell=store.Destination.Position;
                foreach(var step in Click(submit))yield return step;
                Check(bag.UsedCount==packed-2 && !submit.IsInteractable() && store.Stock.ItemAt(previewCell)?.Record.id==11001,
                    "sale follows ghost and disarms submit");
                foreach(var step in Click(submit))yield return step;
                Check(bag.UsedCount==packed-2,"second click has no effect");
                var soldView=store.stock.Items.First(v=>v.isActiveAndEnabled && v.entry.source.Record.id==11001);
                foreach(var step in Click(soldView))yield return step;
                Check(!store.Selling && submit.IsInteractable() && store.Selected==soldView.entry.source,"shop buyback targets inventory instance");
                foreach(var step in Click(submit))yield return step;
                Check(bag.UsedCount==packed && !submit.IsInteractable() && store.Stock.ItemAt(previewCell)==null,"buyback returns one item");
                foreach(var step in Click(store.bag.action.button))yield return step;
                while(root.IsBlocked)yield return 1;
                Check(ui.Current=="bag" && !d.use.gameObject.activeSelf,"merchant links to bag organization");
                ui.Back();
                while(root.IsBlocked)yield return 1;
                Check(ui.active.screen=="shop" && store.Selected==null && bag.UsedCount==packed,"shop returns without an armed sale");
                ui.Show("bag");
                d.ResetBag();
            } finally {
                if(actions)actions.devices=devices;
                if(keyboard!=null && keyboard.added)InputSystem.RemoveDevice(keyboard);
                if(mouse!=null && mouse.added)InputSystem.RemoveDevice(mouse);
                if(isolated!=settings){
                    InputSystem.settings=settings;
                    if(isolated)UnityEngine.Object.DestroyImmediate(isolated);
                }else{
                    settings.editorInputBehaviorInPlayMode=editorMode;
                    settings.backgroundBehavior=focusMode;
                }
                Check(InputSystem.settings==settings && settings.editorInputBehaviorInPlayMode==editorMode &&
                    settings.backgroundBehavior==focusMode && mouse?.added!=true && keyboard?.added!=true,"input restored");
            }
        }
    }
}
