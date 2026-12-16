using UnityEngine;
using System.Collections.Generic;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
namespace GameLab.UI
{
    public sealed partial class UiShowcase : MonoBehaviour
    {
        public UiRoot root;
        public Canvas display;
        public UiPanel[] panels;
        public PreviewArena arena{get;private set;}
        public bool useArena=true;
        public void Background(int mode){
            useArena=mode==0;
            if(!currentPanel||!currentPanel.battle)return;
            currentPanel.Render(active.layout);
            if(active.mode=="aim" && selection!=null && System.Array.Find(active.items,i=>i.id==selection) is BagEntry entry)
                DescribeGear(entry);
            PreviewAction();
            PresentOptions();
            if(arena)arena.Display(useArena,EnemyCount,active.screen=="enemy"&&EnemyCount==1);
            if(!arena||!useArena){
                currentPanel.battle.Attach(null,null);
                currentPanel.battle.ShowCount(EnemyCount);
            }
            if(Current=="battle/menu")LockBehind();
        }
        public int EnemyCount{get;private set;}
        public void CountEnemies(int count){
            if(!currentPanel.battle)return;
            EnemyCount=Mathf.Clamp(count,1,currentPanel.battle.plates.Length);
            if(arena&&useArena)arena.Display(true,EnemyCount,active.screen=="enemy"&&EnemyCount==1);
            else currentPanel.battle.ShowCount(EnemyCount);
            if(Current=="battle/menu"){currentPanel.battle.ShowCount(0);return;}
            if(Target>=EnemyCount)LookAt(0);
        }
        public UiExamples samples;
        public InventoryDesk inventory;
        public PlayerBag testBag;
        public PlayerLevel testLevel;
        public bool startInInventory;
        bool LiveBag => inventory && active?.screen=="bag";
        public const string StartRoute="title";
        public string Current => active?.route;
        public UiExample active {get; private set;}
        public UiPanel currentPanel {get; private set;}
        public bool repeat,hideControls;
        internal bool PracticeTools {get;private set;}
        [Range(.25f,2f)] public float speed=1;
        readonly Stack<string> history=new();
        public bool CanReturn=>history.Count>0;
        public void DemonstrateShape(){
            if(!Bag)return;
            Show("battle");
            var board=new List<Vector2Int>();
            for(int i=0;i<30;i++)if(i!=5&&i!=24)board.Add(new Vector2Int(i%6,i/6));
            var template=samples.Resolve("battle").items;
            var l=new BagEntry{id="sample-L",kind="preview",title="ㄱ",cost=-1,icon=template[1].icon,trim=template[1].trim,position=Vector2Int.zero,
                size=new Vector2Int(2,2),cells=new[]{Vector2Int.zero,Vector2Int.right,Vector2Int.one}};
            var t=new BagEntry{id="sample-T",kind="preview",title="T",cost=-1,icon=template[3].icon,trim=template[3].trim,position=new Vector2Int(2,2),
                size=new Vector2Int(3,2),cells=new[]{Vector2Int.right,Vector2Int.zero,new Vector2Int(2,0),Vector2Int.one}};
            var demo=active.Copy();
            demo.items=new[]{l,t};demo.cells=board.ToArray();demo.choices=null;demo.slots=board.Count;
            Switch(demo);
        }
        public event System.Action<string> Request;
        public string lastAction;
        public float clock {get; private set;}
        public bool editorPlay = true;
        partial void BeforeChange();
        partial void AfterChange();
        partial void Playback();
        partial void BagCommand(string command, ref bool handled);
        void Awake()
        {
            arena=FindFirstObjectByType<PreviewArena>();
            if(inventory)inventory.gameObject.SetActive(false);
            display.gameObject.SetActive(false);
            foreach(var panel in panels){
                panel.gameObject.SetActive(false);
                panel.ActionRequested+=Handle;
            }
            if(!inventory || !startInInventory && !loopOnPlay)Show(StartRoute);
        }
        void Start(){
            if(loopOnPlay && inventory)StartTour();
            else if(inventory && startInInventory)Show("bag");
        }
        void OnDisable()=>StopTour();
        void Update()
        {
            if(active==null)return;
            float elapsed=Mathf.Min(Time.unscaledDeltaTime,.1f)*speed;
            clock+=elapsed;
            var keys=Keyboard.current;
            if(TourInput(keys))return;
            if(victory){
                presenting=Touring;
                try{UpdateRewards(keys);}finally{presenting=false;}
                return;
            }
            if(root.IsBlocked)return;
            if(currentPanel.search&&currentPanel.search.isFocused)return;
            if(currentPanel.film&&currentPanel.film.Busy){currentPanel.film.Input(keys);return;}
            if(InBattle && Current!="battle/menu" && !root.HasModal && keys?.f10Key.wasPressedThisFrame==true){
                FinishBattle();return;
            }
            if(inventory && !root.HasModal && !root.Dragging && keys!=null){
                int shortcut=keys.f6Key.wasPressedThisFrame?6:keys.f7Key.wasPressedThisFrame?7:
                    keys.f8Key.wasPressedThisFrame?8:keys.f9Key.wasPressedThisFrame?9:0;
                if(shortcut!=0){
                    if(!LiveBag)Show("bag",true);
                    inventory.Shortcut(shortcut);
                    return;
                }
            }
            if(keys!=null && keys.escapeKey.wasPressedThisFrame){
                if(resultAt>=0)return;
                if(merchant && !root.CapturesGameInput && merchant.Deselect())return;
                if(LiveBag && !root.CapturesGameInput && inventory.ClearSelection())return;
                if(!root.Cancel())Back();return;
            }
            if(keys!=null&&keys.f2Key.wasPressedThisFrame)hideControls=!hideControls;
            if(LiveBag && keys?.f4Key.wasPressedThisFrame==true && !root.CapturesGameInput && !inventory.Sorting){
                PracticeTools=!PracticeTools;
                inventory.RefreshTools();
            }
            if(!root.HasModal)Playback();
            AdvanceTour(elapsed);
        }
        public void Show(string route, bool remember=false)
        {
            if(Touring && !presenting)StopTour();
            if(remember && inventory && (route=="expand" || route=="expand/storage")){
                if(!LiveBag)Show("bag",true);
                if(!inventory.Expanding)inventory.Expand();
                return;
            }
            var next=samples.Resolve(route);
            if(next==null)return;
            // Opening a raw sample in the workbench keeps its test controls.
            if(next.screen=="bag"){
                if(active?.screen!="reward")PracticeTools=!remember;
            }else if(next.screen!="reward")PracticeTools=false;
            if(!remember){history.Clear();returnPick=null;pauseState=null;}
            else if(active!=null&&active.screen=="reward"&&next.screen=="bag")returnPick=chosen;
            if(remember && active!=null && route!=active.route){
                if(route=="battle/menu" && InBattle){
                    pauseState=new PauseState(Current,selection,Target,EnemyCount,Bag.Folded);
                }else if(active.screen!=next.screen)history.Push(active.route);
            }
            Switch(next);
        }
        void Switch(UiExample next)
        {
            bool first=active==null;
            bool navigate=!first && next.screen!=active.screen;
            bool filterTab=!first && !navigate && next.screen=="codex";
            string query=filterTab?currentPanel.search.text:"";
            if(!filterTab)tier=0;
            if(next.screen=="settings" && (first || navigate))settingsSnapshot=(root.muted,root.volume,fullscreen);
            if(next.screen=="forge" && (history.Count==0 || active?.screen is not ("bag" or "settings")))forgeFromBag=false;
            BeforeChange();root.ResetView();
            if(EventSystem.current)EventSystem.current.SetSelectedGameObject(null);
            if(currentPanel)currentPanel.gameObject.SetActive(false);
            active=next;clock=0;
            currentPanel=System.Array.Find(panels,p=>p.screenId==active.screen);
            RenderScreen(currentPanel,active);
            var binding=navigate && active.screen=="codex"?currentPanel.GetComponent<CodexBinding>():null;
            if(navigate && active.screen!="reward" && !binding)root.ShowTransition();
            searchQuery=query;
            AfterChange();
            PresentPreview();
            if(binding)binding.Open(root);
            else if((navigate || first) && currentPanel.TryGetComponent<UiEntrance>(out var entrance))
                entrance.Play(root);
        }
        internal void RenderScreen(UiPanel panel,UiExample data)
        {
            var tr=(RectTransform)panel.transform;
            tr.SetParent(root.screens,false);
            tr.anchorMin=tr.anchorMax=tr.pivot=Vector2.one*.5f;
            tr.localScale=Vector3.one;tr.anchoredPosition=Vector2.zero;
            panel.Render(data.layout);
            if(panel.screenId=="expand"){
                // The gallery shows the live card. Standalone examples have their own authored controls.
                var card=panel.GetComponentInChildren<WorkshopCard>(true);
                if(card)card.gameObject.SetActive(false);
                if(panel.TryGetComponent<GrowthBench>(out var bench))bench.page.gameObject.SetActive(false);
            }
            panel.gameObject.SetActive(true);
        }
        void LeaveJournal()
        {
            if(history.Count>0)Switch(samples.Resolve(history.Pop()));
            else Show("village");
        }
        public void Back()
        {
            if(active.screen=="codex" && currentPanel.TryGetComponent<CodexBinding>(out var binding)){
                binding.Close(LeaveJournal);
                return;
            }
            if(victory){ContinueVictory();return;}
            if(LiveBag && inventory.Sorting){inventory.BackFromTray();return;}
            if(LiveBag && inventory.Expanding){inventory.Model.ClearExpansionSelection();return;}
            if(Current=="battle/menu"){ResumePreview();return;}
            if(InBattle){Show("battle/menu",true);return;}
            if(active.screen=="settings"){
                (root.muted,root.volume,fullscreen)=settingsSnapshot;
                if(!CanReturn){Show(StartRoute);return;}
            }
            if(Current=="title/exit"){Show("title",true);return;}
            if(history.Count>0){
                Switch(samples.Resolve(history.Pop()));
                if(active.screen=="reward"&&returnPick!=null){chosen=returnPick;Choice("pick:"+chosen);returnPick=null;}
                return;
            }
            Show(active.screen=="title"?"title/exit":"village");
        }
        public void Handle(string command)
        {
            if(Touring && !presenting)StopTour();
            if(victory){if(command=="claim")ContinueVictory();return;}
            if(root.IsBlocked||string.IsNullOrWhiteSpace(command))return;
            if(active.screen=="codex" && command=="go:village" || active.screen=="settings" && command=="go:title"){Back();return;}
            if(command=="pause" && (!InBattle || Current=="battle/menu" || resultAt>=0))return;
            if(command=="apply" && active.screen=="settings")settingsSnapshot=(root.muted,root.volume,fullscreen);
            if(command=="start" && active.screen=="title" || command=="new" && active.screen=="result")ResetPreview();
            if(command=="restart" && Current=="battle/menu"){RestartPreview();return;}
            if(currentPanel.TryGetComponent<UiEntrance>(out var entrance))entrance.Finish();
            lastAction=command;
            if(!command.StartsWith("target:")&&command!="action")Request?.Invoke(command);
            bool handled=false;
            BagCommand(command,ref handled);
            if(handled)return;
            var token=command.Split(':');
            string arg=token.Length>1?token[1]:"";
            string dest=null;
            switch(token[0]){
                case "go": dest=arg;break;
                case "variant": dest=active.screen+"/"+arg;break;
                case "manage":dest=arg=="prep"?"bag":"expand/"+arg;break;
                case "storage":case "mana":dest="expand/"+command;break;
                case "prep":dest="bag";break;
                case "event":dest=arg=="battle"?"battle":arg;break;
                case "resume":case "close-menu":case "apply":case "exit":Back();return;
                case "restart":dest="battle";break;
                case "pause": dest="battle/menu";break;
                case "road":dest="map";break;
                case "next":dest="title";break;
                case "start":dest=active.mode=="again"?"village":"dialogue";break;
                case "replay":dest="opening";break;
                case "loaded":dest="title";break;
                case "retry":dest="loading";break;
                case "dialogue":dest=Current=="dialogue/guide"?"battle/aim":"village";break;
                case "claim":dest=inventory?"reward"+(active.mode=="level"?"/level":""):active.mode=="level"?"expand":"map/camp";break;
                case "skip":dest="map/camp";break;
                case "forge":dest="forge/done";break;
                case "rest":dest="rest/full";break;
                case "new":dest=active.mode=="loss"?"dialogue/after":"village";break;
                case "trade":dest=active.mode=="sell"?"shop":"shop/sell";break;
                case "route":dest=arg=="3"?"map/camp":arg=="6"?"map/boss":"map";break;
                case "travel":dest=active.mode=="boss"?"enemy/final":active.mode=="camp"?"rest":"battle";break;
            }
            if(dest!=null)Show(dest,true);
        }
    }
}
