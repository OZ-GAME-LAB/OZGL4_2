using UnityEngine;
using System.Collections.Generic;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
namespace GameLab.UI
{
    public sealed partial class UiShowcase : MonoBehaviour
    {
        public UiRoot root;
        public RunSession Run { get; private set; }
        RunHeaders headers;
        internal UiRehearsal rehearsal;
        internal RunMap Routes=>Run?Run.routes:rehearsal?rehearsal.routes:null;
        internal readonly List<RunChest> chestPool=new();
        internal readonly List<RunCoin> coinPool=new();
        internal LootOpening Loot {get;set;}
        public Canvas display;
        public UiPanel[] panels;
        public PreviewArena arena{get;private set;}
        public bool useArena=true;
        public void Background(int mode){
            useArena=mode==0;
            if(!currentPanel||!currentPanel.battle)return;
            currentPanel.Render(active.layout);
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
        readonly Stack<(string route,BagItem item,bool selling)> history=new();
        public bool CanReturn=>history.Count>0;
        string PreviousScreen => CanReturn ? samples.Resolve(history.Peek().route)?.screen : null;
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
            Run=GetComponent<RunSession>();
            if(Run && Run.battlePanel && Run.battlePanel.bag)Run.battlePanel.bag.Owner=this;
            if(!Run)arena=FindFirstObjectByType<PreviewArena>();
            if(inventory)inventory.gameObject.SetActive(false);
            if(display)display.gameObject.SetActive(false);
            foreach(var panel in panels){
                var actor=panel.GetComponentInChildren<TalkingBag>(true);
                if(actor)actor.Owner=this;
                panel.gameObject.SetActive(false);
                panel.ActionRequested+=Handle;
            }
            rehearsal=GetComponent<UiRehearsal>();
            headers=new RunHeaders(this);
            if(Run)return;
            if(!inventory || !startInInventory && !loopOnPlay)Show(StartRoute);
        }
        void Start(){
            if(Run)return;
            if(loopOnPlay && inventory)StartTour();
            else if(inventory && startInInventory)Show("bag");
        }
        internal RunMapGate interruptedGate;

        void LateUpdate()
        {
            if (interruptedGate && root && root.isActiveAndEnabled)
            {
                var gate = interruptedGate;
                interruptedGate = null;
                if (!gate.Running)
                {
                    gate.RestoreLayout();
                    if (visits && active?.screen == "map") visits.Hide();
                }
            }
            headers?.Advance(Time.unscaledDeltaTime);
        }
        ResourceRequest pendingVisit;
        internal VisitStage visits;
        void OnDisable(){headers?.Finish();StopTour();if(visits)visits.Hide();}
        void OnDestroy(){if(visits)Destroy(visits.gameObject);}

        void ShowPlace(string previous)
        {
            if(!visits && pendingVisit==null && active.screen=="map")
                pendingVisit=Resources.LoadAsync<GameObject>("GameLab/Visits/PF_VisitStage");
            if(!visits && active.screen is "shop" or "rest" or "forge"){
                var template=pendingVisit?.asset is GameObject asset ? asset.GetComponent<VisitStage>() : Resources.Load<VisitStage>("GameLab/Visits/PF_VisitStage");
                pendingVisit=null;
                if(template)visits=Instantiate(template);
            }
            if(visits)visits.Present(this,previous,active.screen);
        }
        void Update()
        {
            if(active==null)return;
            float elapsed=Mathf.Min(Time.unscaledDeltaTime,.1f)*speed;
            clock+=elapsed;
            var keys=Keyboard.current;
            if(active.screen=="settings")SettingsReturn();
            if(Run){
                if(currentPanel.film && currentPanel.film.Busy)return;
                if(!root.IsBlocked && !root.HasModal && !victory)Playback();
                return;
            }
            if(TourInput(keys))return;
            if(Loot?.Opening==true){
                if(keys?.escapeKey.wasPressedThisFrame==true)Loot.SkipOpening();
                else Loot.AdvanceOpening(Mathf.Min(.09f,Time.unscaledDeltaTime));
                return;
            }
            if(victory){
                presenting=Touring;
                try{UpdateRewards(keys);}finally{presenting=false;}
                return;
            }
            if(root.IsBlocked)return;
            if(EditingSearch)return;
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
                if(resultAt>=0 || inventory && inventory.CancelPrompt())return;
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
            if (Run && route == "village") route = "map";
            if(Touring && !presenting)StopTour();
            if(remember && inventory && (route=="expand" || route=="expand/storage")){
                if(!LiveBag)Show("bag",true);
                if(!inventory.Expanding)inventory.Expand();
                return;
            }
            if(rehearsal && route=="battle/menu"){
                if(!remember || !InBattle)Show("battle");
                Show("settings",true);
                return;
            }
            var next=samples.Resolve(route);
            if(next==null)return;
            // Opening a raw sample in the workbench keeps its test controls.
            if(next.screen=="bag"){
                if(active?.screen!="reward")PracticeTools=!Run && !remember;
            }else if(next.screen!="reward")PracticeTools=false;
            RecordReturn(route, next, remember);
            Switch(next);
        }
        public TalkingBag VisibleBag => merchant ? merchant.bag : forge ? forge.bag : Bag;
        internal bool LowHealth => Run ? Run.player && Run.player.CurrentHp>0 && Run.player.CurrentHp*10<=Run.player.MaxHp*3 :
            active?.mode=="danger" || previewHP>0 && previewHP<=14;
        internal bool FirstLoot => Run ? Run.FirstVictory : wins<=1;

        // 같은 화면에서 장비를 고르거나 거래할 때는 원래 시간을 쓴다.
        internal bool TimedTransition(string from, string to) => (from, to) switch
        {
            ("map", "shop" or "rest") or ("shop", "map") or ("rest", "forge") => true,
            ("map", "battle") => Routes && Routes.Selected?.Type == Dungeon.NodeType.Fight,
            (_, "codex") or ("codex", _) => from != to,
            _ => false
        };

        void Switch(UiExample next,BagItem item=null,bool selling=false)
        {
            headers?.Finish();
            if(rehearsal)rehearsal.Exit();
            bool hadBag=VisibleBag && VisibleBag.gameObject.activeInHierarchy;
            string previous=active?.screen;
            bool first=active==null;
            bool navigate=!first && next.screen!=active.screen;
            bool filterTab=!first && !navigate && next.screen=="codex";
            string query=filterTab?currentPanel.search.text:"";
            if(rehearsal && next.screen=="settings")openingOptions=true;
            if(next.screen=="settings" && (first || navigate)){
                settingsSnapshot=(root.muted,root.volume,fullscreen);
                openingOptions=true;
            }
            if(next.screen=="forge" && (!CanReturn || active?.screen is not ("bag" or "settings")))forgeFromBag=false;
            var panel=System.Array.Find(panels,p=>p.screenId==next.screen);
            bool timed=navigate && TimedTransition(previous,next.screen);
            bool skip=timed && root.SkipTransition;
            var fire=!skip && active?.screen=="rest" && next.screen=="forge"
                ?panel.GetComponentInChildren<ForgeArrival>(true):null;
            var camp=fire && fire.Ready?currentPanel.GetComponent<CanvasGroup>():null;
            // 휴식처는 마력 부여 입장 연출이 끝날 때까지 이전 패널을 함께 보여 준다.
            ReplacePanel(panel, next, keepPrevious: camp);

            var binding = navigate && active.screen == "codex" ? currentPanel.GetComponent<CodexBinding>() : null;
            bool openingShop = rehearsal && !hadBag && !root.reduceMotion && next.screen == "shop" && previous != "settings";
            if (navigate && active.screen != "reward" && !binding && !camp && !openingShop) root.ShowTransition(timed);
            searchQuery = query;
            AfterChange();

            if (Run)
            {
                PresentOptions();
                Run.Present(active.screen, item, selling);
            }
            else PresentPreview();

            ShowPlace(previous);
            if (camp) { fire.Begin(this, camp); return; }
            if (!skip) PlayEntrance(binding, navigate || first, hadBag, openingShop, timed);
            else if (binding) binding.Open(root);
        }

        void ReplacePanel(UiPanel panel, UiExample next, bool keepPrevious)
        {
            // 암살자의 복귀음이 끝나기 전에 보상 창이 열린다. 전투에서 바로 넘어올 때만 잔향을 둔다.
            bool finishAttack = next.screen == "reward" && !currentPanel && Run && Run.player &&
                Run.player.TryGetComponent<PlayerAnimation>(out var actor) && actor.Assassin;
            BeforeChange();
            root.ResetForPanel(finishAttack);
            if (EventSystem.current) EventSystem.current.SetSelectedGameObject(null);
            if (currentPanel && !keepPrevious) currentPanel.gameObject.SetActive(false);

            active = next;
            clock = 0;
            currentPanel = panel;
            RenderScreen(currentPanel, active);
        }

        void PlayEntrance(CodexBinding binding, bool entering, bool hadBag, bool openingShop, bool timed)
        {
            if (binding) binding.Open(root);
            else if (entering && currentPanel.TryGetComponent<UiEntrance>(out var entrance))
                entrance.Play(root, timed ? root.TransitionRate : 1f);

            // 상점 첫 진입은 지도와 동기화. 정리·거래·성장 전환 시 재등장 방지
            if (!Routes || root.reduceMotion || hadBag) return;
            if (rehearsal && (!merchant || openingShop) && rehearsal.PresentArrival(this, merchant, VisibleBag)) return;
            if (!merchant && VisibleBag && !VisibleBag.Folded) Routes.gate.Welcome(VisibleBag, .085f);
        }
        internal void RenderScreen(UiPanel panel,UiExample data)
        {
            panel.transform.SetParent(root.screens,false);
            panel.Render(data.layout);
            if (panel.screenId=="result")
            {
                bool clear=data.route=="result";
                if (panel.GetComponentInChildren<EndingStill>(true) is EndingStill still)
                    still.Show(clear ? "clear" : null);
                if (clear)
                    panel.Find("panel_vellum_0").texts[2].text="던전의 모든 층을 정복했습니다.";
                var defeat=panel.GetComponentInChildren<LivingBackdrop>(true);
                if (defeat) defeat.gameObject.SetActive(data.route=="result/loss");
            }
            if(panel.screenId=="title" && panel.TryGetComponent<TitleMenu>(out var home))
                home.Present(this,data);
            if(panel.screenId=="expand"){
                // The gallery shows the live card. Standalone examples have their own authored controls.
                var card=panel.GetComponentInChildren<WorkshopCard>(true);
                if(card)card.gameObject.SetActive(false);
                if(panel.TryGetComponent<GrowthBench>(out var bench))bench.page.gameObject.SetActive(false);
            }
            panel.gameObject.SetActive(true);
        }
        void RecordReturn(string route, UiExample next, bool remember)
        {
            if (!remember)
            {
                history.Clear();
                returnPick = null;
                pauseState = null;
                return;
            }
            if (active == null) return;
            if (active.screen == "reward" && next.screen == "bag") returnPick = chosen;
            if (route == active.route) return;
            if (InBattle && (route == "battle/menu" || rehearsal && next.screen == "settings"))
            {
                pauseState = new PauseState(Current, selection, Target, EnemyCount, Bag.Folded);
                return;
            }
            if (active.screen == next.screen) return;

            // 복귀할 때 원래 아이템이 아직 가방이나 진열대에 있는지 다시 확인한다.
            var item = merchant ? merchant.Selected : forge ? forge.Selected : null;
            history.Push((active.route, item, merchant && merchant.Selling));
        }

        void ReturnToPrevious()
        {
            var previous=history.Pop();
            Switch(samples.Resolve(previous.route),previous.item,previous.selling);
        }
        void LeaveJournal()
        {
            if(CanReturn)ReturnToPrevious();
            else Show("village");
        }
        internal void Park()
        {
            if(visits)visits.Hide();
            headers?.Finish();
            BeforeChange();
            if(currentPanel)currentPanel.gameObject.SetActive(false);
            currentPanel=null;
            active=null;
            history.Clear();
            root.ResetView();
            if(EventSystem.current)EventSystem.current.SetSelectedGameObject(null);
        }

        internal void SampleVictory(){if(victory)victory.Sample(clock,root.reduceMotion);}
        internal void SyncDisplay(){fullscreen=Screen.fullScreen;}

        internal void HandleRunEscape()
        {
            if (EditingSearch || inventory.CancelPrompt() || root.Cancel()) return;
            if (Current == "bag" && inventory.ClearSelection()) return;
            if (Current == "shop" && merchant && merchant.Deselect()) return;
            Back();
        }

        public void Back()
        {
            if(!Run && forge && forge.Busy)return;
            if (active?.screen == "settings")
            {
                bool reset = options && (options.Changed || settingsSnapshot != (root.muted,root.volume,fullscreen));
                (root.muted, root.volume, fullscreen) = settingsSnapshot;
                root.DismissSound();
                if (reset)
                {
                    options.Revert(fullscreen, Aspect());
                    SettingsReturn(true);
                    return;
                }
            }
            else if(Current=="title/exit" || Current=="battle/menu")root.DismissSound();
            if (Run && Run.Back(Current, active?.screen)) return;
            if (active == null) return;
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
                if(!Run && rehearsal && pauseState!=null){ResumePreview();return;}
                if(!CanReturn){Show(StartRoute);return;}
            }
            if(Current=="title/exit"){Show("title",true);return;}
            if(CanReturn){
                ReturnToPrevious();
                if(active.screen=="reward"&&returnPick!=null){chosen=returnPick;Choice("pick:"+chosen);returnPick=null;}
                return;
            }
            Show(active.screen=="title"?"title/exit":"village");
        }
        public void Handle(string command)
        {
            if (Run)
            {
                if (root.IsBlocked || string.IsNullOrEmpty(command)) return;
                switch (Run.Command(command))
                {
                    case RunCommandResult.Handled: return;
                    case RunCommandResult.Back: Back(); return;
                    case RunCommandResult.ContinueInUi: break;
                }
            }
            else if ((forge && forge.Busy) || Loot?.Opening == true) return;

            if(Touring && !presenting)StopTour();
            if(victory){if(command=="claim")ContinueVictory();return;}
            if(root.IsBlocked||string.IsNullOrWhiteSpace(command))return;
            if (!Run && HandlePreviewCommand(command)) return;
            if(command=="organize" && inventory){
                Show("bag",true);
                inventory.Organize();
                return;
            }
            if(command=="go:forge" && visits && visits.ToFont())return;
            if(active.screen=="codex" && command=="go:village" || active.screen=="settings" && command=="go:title"){Back();return;}
            if(command=="pause" && (!InBattle || Current=="battle/menu" || resultAt>=0))return;
            if(command=="apply" && active.screen=="settings")settingsSnapshot=(root.muted,root.volume,fullscreen);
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
                case "start":dest=rehearsal || active.mode=="again"?"village":"dialogue";break;
                case "replay":dest="opening";break;
                case "loaded":dest="title";break;
                case "retry":dest="loading";break;
                case "dialogue":dest=Current=="dialogue/guide"?"battle/aim":"village";break;
                case "claim":dest=inventory?"reward"+(active.mode=="level"?"/level":""):active.mode=="level"?"expand":"map/camp";break;
                case "skip":dest="map/camp";break;
                case "forge":dest="forge/done";break;
                case "rest":dest="rest/full";break;
                case "new":dest=!rehearsal && active.mode=="loss"?"dialogue/after":"village";break;
                case "trade":dest=active.mode=="sell"?"shop":"shop/sell";break;
                case "route":dest=arg=="3"?"map/camp":arg=="6"?"map/boss":"map";break;
                case "travel":dest=active.mode=="boss"?"enemy/final":active.mode=="camp"?"rest":"battle";break;
            }
            if(dest!=null)Show(dest,true);
        }
    }
}
