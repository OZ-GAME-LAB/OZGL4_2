using System;
using System.Collections.Generic;
using System.Linq;
using Dungeon;
using OZGL4.BattleCore;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;

namespace GameLab.UI
{
    // 실게임 UI 연결
    [DefaultExecutionOrder(100)]
    public sealed partial class RunSession : MonoBehaviour
    {
        public UiShowcase ui;
        public GameFlow flow;
        public RunFlow rooms;
        public MapController map;
        public PlayerStatus player;
        public BattleDemo combat;
        public UiPanel battlePanel;
        public PreviewFeedback meters;
        // 투기장: 연속 전투 규칙 연결 필드 (비우면 씬에서 찾는다. 없으면 투기장 처리를 하지 않는다)
        public ArenaRun arena;
        public string Route => fighting ? "battle" : ui.Current;
        public int Floor => map.Current?.Floor ?? 0;
        BagInventory Bag => ui.testBag.Inventory;
        PlayerLevel Level => ui.testLevel;
        UiRoot Root => ui.root;
        RunGold Wallet => combat.Gold;
        UiPanel Page => ui.currentPanel;
        Action finishRoom, recover;
        bool fighting, inMenu, resolving, terminal;
        int won, restAmount, deltaHp, startMoney;
        internal int StartingHealth { get; private set; }
        internal int StartingMana { get; private set; }
        internal int StartingSpace => initialCells?.Length ?? 0;
        // 무한 모드 시작 전 확정된 강화만 조회
        public Func<AdventurePreparation> ReadPreparation { get; set; }
        // 스토리 클리어 연동용. 개발용 해제는 실행 중에만 유지
        readonly string StoryClearKey = "GameLab.Story.Clear.v1";
        bool testPass;
        public bool EndlessUnlocked { get => testPass || PlayerPrefs.GetInt(StoryClearKey,0)==1; set => testPass=value; }
        internal bool RevealEndless { get; private set; }

        internal void AcknowledgeUnlock() => RevealEndless = false;
        void RememberStoryClear()
        {
            if (Endless || PracticeRun || !map.IsFinalBossCleared || battle?.Phase != BattlePhase.Won ||
                PlayerPrefs.GetInt(StoryClearKey, 0) == 1) return;
            PlayerPrefs.SetInt(StoryClearKey, 1);
            PlayerPrefs.Save();
            RevealEndless = true;
        }
        // 투기장: 결과 창 제목·글 (이벤트 화면을 빌려 쓴다. null 이면 평소 길가 이벤트 문구)
        string arenaTitle, arenaBody;
        internal bool FirstVictory=>won==1;
        Vector2Int[] initialCells;
        (ItemData data, Vector2Int cell)[] initialItems;
        BattleController battle;

        void OnEnable()
        {
            if(!arena)arena=FindAnyObjectByType<ArenaRun>();
            BindThreads();
            rooms.ArenaRequested += StartChallenge;
            if (arena) arena.RoundBreak += Intermission;
            rooms.CanRecordBest = CanRecordBest;
            map.NodeEntered += EnteredFloor;
            map.MapGenerated += NewLoopMap;
            rooms.ShopRequested += EnterShop;
            rooms.RestRequested += EnterRest;
            rooms.RandomResultRequested += ShowEvent;
            combat.BattleStarted += EnterBattle;
            // 투기장: 투기장이 끝나면 결과 창을 띄운다 (투기장 종료 이벤트 구독)
            if(arena)arena.Ended += ArenaEnded;
            battlePanel.ActionRequested += BattleButton;
            battlePanel.battle.OpenSettings=BattleSettings;
            // battlePanel.battle.InspectCost=InspectCost;
            // battlePanel.battle.CostChanged=UpdateCost;
        }

        void OnDisable()
        {
            StopObservingAwards();
            presentingAwards=false;
            EndAside();
            StopSequence();
            if(ui)ui.Loot?.EndOpening();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            StopTools();
#endif
            rooms.CanRecordBest = null;
            UnbindThreads();
            rooms.ArenaRequested -= StartChallenge;
            if (arena) { arena.RoundBreak -= Intermission; arena.PackForLoot=false; }
            map.NodeEntered -= EnteredFloor;
            map.MapGenerated -= NewLoopMap;
            TrackEnemies(null);
            rooms.ShopRequested -= EnterShop;
            rooms.RestRequested -= EnterRest;
            rooms.RandomResultRequested -= ShowEvent;
            combat.BattleStarted -= EnterBattle;
            // 투기장: 종료 이벤트 구독 해제
            if(arena)arena.Ended -= ArenaEnded;
            battlePanel.ActionRequested -= BattleButton;
            battlePanel.battle.OpenSettings=null;
            // battlePanel.battle.InspectCost=null;
            // battlePanel.battle.CostChanged=null;
            if(battlePanel.battle.turnBanner)battlePanel.battle.turnBanner.Unbind();
            if(battle!=null){battle.BattleEnded-=BattleEnded;battle.EnemyActed-=WarnBeforeStrike;}
        }

        bool CanRecordBest() => Endless && Threads == ThreadWallet.Shared;

        void Start()
        {
            initialCells=Bag.OpenCells.ToArray();
            initialItems=Bag.Items.Select(i=>(i.Data,i.Position)).ToArray();
            startMoney=Wallet.Gold;
            StartingHealth=player.MaxHp;
            StartingMana=player.MaxMp;
            ui.inventory.BindRun(ui);
            lootAudio.Prepare();
            ui.SyncDisplay();
            ui.Show("title");
        }

        bool BeginAdventure(bool endless, AdventurePreparation saved, int number = 1)
        {
            if (!endless) number = 1;
            if (endless && (Threads == null || !Threads.OwnsAdventurer(number) || !CanEquip(number, saved))) return false;
            PlayerAnimation.SelectAdventurer(player, number);
            Endless = false;
            ui.Park();
            ClearTerminal();
            if (endless) RunMode.BeginEndless();
            else RunMode.BeginStory();
            finishRoom=recover=null;
            won=0;
            arenaTitle=arenaBody=null;
            resolving=false;
            ui.testBag.Close();
            PrepareBag(endless, saved);
            if (!EquipStarter(Bag, number))
            {
                ToTitle();
                return false;
            }
            RememberGear();
            Level.ResetLevel();
            Wallet.WithdrawUpTo(Wallet.Gold);
            Wallet.Deposit(startMoney);
            ResetServices();
            RestartStory();
            EndlessOutfit=Endless ? BagCloset.Read(readOutfit()) : null;
            if (Endless) story = null;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            DevStart();
#endif
            NewJournal();
            StartRecords();
            ObserveBagAwards();
            // 출발할 때 이전 모드의 특수 칸을 물려받지 않고 지도를 원래 시드로 복원
            map.Generate(map.Data!=null && map.Current==null ? map.Data.Seed : 0);
            flow.NewGame();
            // StatusReset에서 영구 강화가 적용됐다. 새 판에만 직업별 차이를 더한다.
            if (number != 1)
            {
                var kit = AdventurerKit.For(number);
                int hp = player.MaxHp + kit.Health;
                int mp = Mathf.Min(player.MaxMpLimit, player.MaxMp + kit.Mana);
                player.RestoreRun(hp, hp, mp, mp);
            }
            ui.Show("village");
            return true;
        }

        void EnterBattle(BattleController next)
        {
            if(battle!=null){battle.BattleEnded-=BattleEnded;battle.EnemyActed-=WarnBeforeStrike;}
            StopSequence();
            TrackEnemies(next);
            battle=next;
            WatchBoss();
            int borrowed=story?.TakeLoan(map.Current?.Type==NodeType.FinalBoss)??0;
            if(borrowed!=0){
                if(borrowed==1)next.TurnStarted+=DefendOnce;
                else if(next.Pack!=null)next.Pack.LendAttack();
            }
            void DefendOnce(int turn){
                next.TurnStarted-=DefendOnce;
                if(turn==1)player.AddBlock(6);
            }
            fightNumber++;
            rewards=null;
            paid=false;
            battle.BattleEnded+=BattleEnded;
            ListenForStrike();
            fighting=true;
            ui.Park();
            if (meters) meters.Unbind();
            BattleLabels();
            battlePanel.battle.SetJourney(Endless,loop);
            if(battlePanel.battle.turnBanner)
                battlePanel.battle.turnBanner.Bind(battle,combat.GetComponent<OZGL4.Monsters.ChaTierView>(),battlePanel,Root);
            BeginSequence(BossShot.Intro);
        }

        void BattleLabels()
        {
            // battlePanel.battle.BossEncounter=map.Current?.Type is NodeType.MidBoss or NodeType.FinalBoss;
            var place=battlePanel.Find("hud_place_0").texts;
            place[1].text=map.Data.FloorCount+"층";
            place[2].gameObject.SetActive(false);
            place[3].rectTransform.anchoredPosition=new Vector2(216, -20.89f);
            place[1].rectTransform.anchoredPosition=new Vector2(249, -20.89f);
            place[^1].text=arena && arena.Running ? $"투기장  {arena.CurrentFight} / {arena.FightCount}" : map.Current?.Type switch {
                NodeType.Elite=>"엘리트 전투",
                NodeType.MidBoss=>"중간 보스",NodeType.FinalBoss=>"최종 보스",
                _=>rooms.IsRandomBattle?"기습 전투":"일반 전투"};
            battlePanel.Find("hud_traveller_0").texts[1].text="Lv. "+Level.Level;
        }

        internal bool InBattleMenu=>inMenu;
        int menuFrame=-1;
        // BagEntry inspectedGear;
        void BattleSettings()
        {
            if(menuFrame!=Time.frameCount)BattleButton("pause");
        }

        // void InspectCost(BagEntry entry)
        // {
            // inspectedGear=entry;
            // UpdateCost();
        // }
        // void UpdateCost()
        // {
            // if(!fighting || !battlePanel.gameObject.activeInHierarchy)return;
            // var line=battlePanel.Find("hud_readout_0").texts[5];
            // var entry=inspectedGear;
            // bool shortfall=entry!=null && player.CurrentMp<entry.cost;
            // line.color=shortfall?new Color32(255,164,130,255):Root.style.theme.brass;
            // if(entry==null){
                // line.text="적 클릭으로 대상 변경    ·    아이템 클릭으로 사용";
                // return;
            // }
            // string cost=entry.cost<0?"":shortfall?$"마나 {entry.cost} 필요":$"마나 {entry.cost}";
            // line.text=$"{entry.title}   {cost}   {entry.detail}";
        // }

        void BattleButton(string key)
        {
            if(!fighting || resolving || Root.IsBlocked)return;
            if(key!="pause")return;
            if(battle==null || battle.Phase!=BattlePhase.PlayerTurn)return;
            menuFrame=Time.frameCount;
            inMenu=true;
            fighting=false;
            battlePanel.battle.HideForSettings();
            ui.tooltip.Hide();
            ui.Show("settings");
        }

        void Resume()
        {
            menuFrame=Time.frameCount;
            ui.Park();
            battlePanel.gameObject.SetActive(true);
            inMenu=false;
            fighting=true;
            // InspectCost(null);
            battlePanel.battle.Guide?.Inspect(null);
        }

        void BattleEnded(bool victory)
        {
            if(inMenu)Resume();
            if(resolving || !fighting)return;
            CloseBattleRecord();
            resolving=true;
            fighting=false;
            battle.BattleEnded-=BattleEnded;
            battle.EnemyActed-=WarnBeforeStrike;
            // if(battlePanel.battle.turnBanner)battlePanel.battle.turnBanner.Unbind();
            // 마지막 피격 연출 대기
            StopSequence();
            if(victory && (!arena || !arena.Running)){AwardFloor(battle.Setup);BeginSequence(BossShot.Fall);}
            StartCoroutine(Settle(victory,battle));
        }

        System.Collections.IEnumerator Settle(bool victory,BattleController owner)
        {
            var banner=battlePanel.battle.turnBanner;
            while(!victory && banner && banner.WaitingForImpact)yield return null;
            yield return new WaitForSecondsRealtime(Root.reduceMotion?.06f:.56f);
            // 12/19 전찬우 · 마지막 처치로 진화할 때만 결합 연출 후 전리품 전환
            var cue=battlePanel.battle.itemCue;
            while(victory && owner==battle && isActiveAndEnabled && !Root.reduceMotion && cue && cue.FinishingGrowth)
                yield return null;
            if(owner!=battle || !isActiveAndEnabled)yield break;
            // 투기장: 투기장 중 승리일 때만 아래 평소 승리 처리보다 먼저 빠져나가는 분기
            // 투기장 중 승리: 보상 화면·지도 없이 전투 화면을 켠 채로 다음 전투로 넘긴다.
            // resolving 을 먼저 풀어야 다음 전투의 BattleEnded 를 다시 받는다.
            // 마지막 전투면 combat.Finish() 안에서 ArenaRun 이 끝 보상을 주고 Ended → ArenaEnded 가 불린다.
            if(victory && arena && arena.Running){
                if(banner)banner.Unbind();
                won++;
                resolving=false;
                combat.Finish();
                yield break;
            }
            // 마지막 적중 알림 이후에도 공격 모델이 원위치로 돌아오는 시간이 남는다.
            if(!victory && !Root.reduceMotion && IsBossBattle &&
                combat.TryGetComponent<OZGL4.Monsters.ChaTierView>(out var actors))
            {
                while(actors && actors.Tracks(owner) && actors.PlayingActions && owner==battle &&
                      isActiveAndEnabled && !Root.reduceMotion) yield return null;
                if(owner!=battle || !isActiveAndEnabled)yield break;
                BeginSequence(BossShot.Triumph);
            }
            if(banner)banner.Unbind();
            battlePanel.gameObject.SetActive(false);
            ui.tooltip.Hide();
            if(sequence!=null)
            {
                // 전투 상단 버튼이 화면에서 빠진 뒤 카메라를 전환한다.
                yield return new WaitForSecondsRealtime(.2f);
                if(owner!=battle || !isActiveAndEnabled)yield break;
                if(sequence!=null){sequence.Reveal();yield break;}
            }
            FinishResolution();
        }

        void FinishResolution()
        {
            WonBagAwards(battle.Phase==BattlePhase.Won);
            if(battle.Phase==BattlePhase.Lost){StoryResult(false);return;}
            if(battle.Phase!=BattlePhase.Won)return;
            won++;
            if(story?.Read(6)==true && map.Current?.Type==NodeType.MidBoss && !story.Read(7))
                ReadStory(7,StartReward);
            else StartReward();
        }

        void Result(bool victory)
        {
            if (Endless && journal?.Pending == true) SaveThreads();
            hasBattleToClose = resolving;
            if (victory) RememberStoryClear();
            terminal=true;
            resolving=false;
            ui.Show(victory?"result":"result/loss");
        }

        void ToTitle()
        {
            StopObservingAwards();
            EndlessOutfit=null;
            Endless = false;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            StopTools();
            Threads = ThreadWallet.Shared;
            practiceThreads = null;
            practiceBestLoop = practiceBestFloor = 0;
            silentStart = false;
#endif
            ClearTerminal();
            RunMode.BeginStory();
            ui.Show("title");
        }

        void EnterRest(MapNode node,int amount,Action heal,Action leave)
        {
            restAmount=Mathf.Min(amount,player.MaxHp-player.CurrentHp);
            recover=heal;
            finishRoom=leave;
            BeginRest();
            ui.Show("rest");
            Campfire();
        }

        void ShowEvent(int change,Action leave)
        {
            // 투기장: 길가 이벤트에 투기장 결과 글이 남지 않게 지운다
            arenaTitle=arenaBody=null;
            deltaHp=change;
            finishRoom=leave;
            ui.Show("event/done");
            AfterTrail();
        }

        // 투기장이 끝남 (완주 또는 Retreat): 전투 화면을 끄고, 끝 보상 결과를 이벤트 화면에 보여 준 뒤 지도로.
        // 쓰러져서 끝났으면 평소 패배 흐름(Settle → Result(false))이 이미 처리하므로 아무것도 하지 않는다.
        void ArenaEnded(bool cleared,int wins)
        {
            arena.PackForLoot=false;
            if(!cleared && player.CurrentHp<=0)return;

            // 전투 상태 정리 (Retreat 로 전투 도중에 끝났을 때도 남지 않게)
            // 12/22 전찬우 · 투기장 중도 퇴장 시 적 행동 구독 해제 · AI 검토 시 사용자에게 공유
            // if(battle!=null)battle.BattleEnded-=BattleEnded;
            if (battle != null)
            {
                battle.BattleEnded -= BattleEnded;
                battle.EnemyActed -= WarnBeforeStrike;
                TrackEnemies(null);
            }
            fighting=false;
            resolving=false;
            inMenu=false;
            var banner=battlePanel.battle.turnBanner;
            if(banner)banner.Unbind();
            battlePanel.gameObject.SetActive(false);
            ui.tooltip.Hide();
            // 12/22 전찬우 · 지도 투기장은 모든 상자를 모아 전리품 확정 뒤 한 칸만 진행. AI 검토 시 사용자에게 공유
            if (map.Current?.Type == NodeType.Arena)
            {
                ShowArenaSummary();
                return;
            }
            flow.ShowMap();

            arenaTitle=cleared?$"투기장 완주 · {wins}승":$"투기장 종료 · {wins}승";
            arenaBody=ArenaRewardText(arena.LastRewards);
            deltaHp=0;
            finishRoom=()=>{};
            ui.Show("event/done");
        }

        // 투기장: 끝 보상 내용을 결과 창 글로 만든다
        static string ArenaRewardText(ArenaRun.Rewards rewards)
        {
            if(rewards==null)return "보상 없음";
            var lines=new List<string>();
            if(rewards.Gold>0)lines.Add($"골드 +{rewards.Gold}");
            foreach(var item in rewards.Items)lines.Add($"'{item.Data.displayName}' 획득");
            foreach(var item in rewards.Failed)lines.Add($"'{item.Data.displayName}' (가방에 자리가 없어 받지 못함)");
            return lines.Count>0?string.Join("\n",lines):"보상 없음";
        }

        void Depart(bool heal=false)
        {
            if(finishRoom==null)return;
            if(ui.visits && ui.visits.Depart(()=>FinishDeparture(heal),
                player.CurrentHp,heal?restAmount:0,player.MaxHp))return;
            FinishDeparture(heal);
        }

        void FinishDeparture(bool heal)
        {
            if(finishRoom==null)return;
            var complete=heal?recover:finishRoom;
            finishRoom=recover=null;
            if (arenaBody == null) AwardFloor();
            // 투기장: 결과 창을 닫을 때 투기장 글을 지운다
            arenaTitle=arenaBody=null;
            CheckBagAwards();
            AfterBagAwards(()=>{ complete(); ui.Show("map"); });
        }

        UiWidget Widget(string key)=>Page.Find(key);
        void SetLabels(string key,params string[] values)
        {
            var w=Widget(key);
            if(w==null)return;
            for(int i=0;i<Math.Min(w.texts.Length,values.Length);i++)
                if(values[i]!=null)w.texts[i].text=values[i];
        }
        void Button(int index,string text,string command,bool enabled=true)
        {
            var w=Widget("control_j-btn_"+index);
            w.texts[0].text=text;
            w.control.command=command;
            ButtonFinish.SetAvailable(w.control.button,enabled);
        }
        JourneyHud journey;
        AdventureJournal logbook;

        void Status()
        {
            var hud=Widget("panel_j-hud_0");
            // 전환 효과가 이전 눈금을 다시 연결해도 새 상태 표시줄과 겹치지 않게 한다.
            if (meters)
            {
                meters.Unbind();
                meters.enabled=false;
            }
            if(hud==null || !hud.anchor.gameObject.activeInHierarchy) { journey=null; return; }

            // 화면별 헤더 전환과 클리핑은 원래 앵커에서 유지한다.
            journey=hud.anchor.GetComponentInChildren<JourneyHud>(true);
            if (!journey)
                journey=Instantiate(Resources.Load<JourneyHud>("GameLab/JourneyHud"),hud.anchor,false);
            UiWidget.Place(hud.anchor,new Rect(642,64,1190,122));
            if (hud.graphic) hud.graphic.enabled=false;
            foreach(var t in hud.texts) if(t) t.enabled=false;
            foreach(var key in new[]{"control_j-btn_0","control_j-btn_1"})
            {
                var w=Widget(key);
                if (w?.control && w.control.command is "go:bag" or "go:settings") w.anchor.gameObject.SetActive(false);
            }
            var xp=Level.IsMaxLevel?"최대 레벨":$"{Level.Exp} / {Level.ExpToNext}";
            journey.Bind(ui,Endless,"Lv. "+Level.Level,$"{player.CurrentHp} / {player.MaxHp}",
                player.CurrentHp/(float)Mathf.Max(1,player.MaxHp),xp,
                Level.IsMaxLevel?1:Level.Exp/(float)Mathf.Max(1,Level.ExpToNext),Wallet.Gold);
            if (Endless) journey.ShowThreads(Threads,journal,0);
        }

        void OpenJournal()
        {
            if(!journey || !journey.isActiveAndEnabled || Root.CapturesGameInput) return;
            if(!logbook)
                logbook=Instantiate(Resources.Load<AdventureJournal>("GameLab/AdventureJournal"),Root.popupLayer,false);
            string place=ui.active.screen switch
            {
                "village"=>"성문 앞 광장",
                "shop"=>"상점",
                "forge"=>"마력 부여",
                _=>"탐험 지도"
            };
            string mode=Endless?$"무한 모드   ·   {loop}회차":"스토리 모드";
            bool before=Floor==0 && (ui.active.screen=="village" || OpeningEnchant);
            string progress=before?"출발 준비":Floor>0?$"제{Floor}층":"던전 입구";
            logbook.Present(Root,Endless,mode,progress+"   ·   "+place,journey,won,kills,
                arenaVictories,player.MaxMp,Bag.OpenCount,journal,before);
        }

        internal void Present(BagItem item,bool selling)
        {
            Status();
            switch(ui.active.screen){
                case "title":
                    if(!Page.TryGetComponent<TitleMenu>(out _))AddDressing();
                    break;
                case "village":
                    SetLabels("panel_j-stats_0","체력",$"{player.CurrentHp} / {player.MaxHp}",
                        "최대 마나",player.MaxMp.ToString(),"수납칸",$"{Bag.UsedCount} / {Bag.OpenCount}");
                    var codex=Widget("control_j-btn_3");
                    if (codex?.control && codex.control.command=="go:codex")
                    {
                        codex.anchor.gameObject.SetActive(false);
                        var enter=Widget("control_j-btn_4").anchor;
                        enter.anchoredPosition=new Vector2(enter.anchoredPosition.x,-730);
                    }
                    Button(4,preparation.Enchant && !enchantOffered ? "출발 전 마력 부여" : "던전 입장","go:map");
                    break;
                case "rest":
                    SetLabels("panel_j-stats_0","현재 체력",$"{player.CurrentHp} / {player.MaxHp}",
                        "회복량","+"+restAmount,"휴식 후",(player.CurrentHp+restAmount).ToString());
                    Page.GetComponentInChildren<RestGauge>(true).Display(player.CurrentHp,restAmount,player.MaxHp);
                    Button(0,"마력 부여","go:forge");
                    Button(1,restAmount>0?"휴식하기":"그냥 지나가기","rest");
                    break;
                case "event":
                    // 투기장: 결과 창. 투기장 글이 있을 때만 쓰고, 아래 기존 길가 이벤트 화면은 그대로
                    if(arenaBody!=null){
                        SetLabels("panel_vellum_0","투기장",arenaTitle,arenaBody,
                            $"현재 체력   {player.CurrentHp} / {player.MaxHp}");
                        Button(0,UiShowcase.MapReturnCaption,"leave");
                        break;
                    }
                    SetLabels("panel_vellum_0",$"제{Floor}층   ·   길가의 흔적",
                        deltaHp>0?"잠깐의 휴식":deltaHp<0?"숨어 있던 함정":"무사히 통과",
                        deltaHp>0?$"체력을 {deltaHp} 회복했습니다.":deltaHp<0?$"체력을 {-deltaHp} 잃었습니다.":"체력 변화가 없습니다.",
                        $"현재 체력   {player.CurrentHp} / {player.MaxHp}");
                    Button(0,UiShowcase.MapReturnCaption,"leave");
                    break;
                case "result":
                    SetLabels("panel_j-stats_0","도달 구간",Floor+"층","전투 승리",won+"회","소지 골드",Wallet.Gold+" G");
                    Button(1,"새 게임","new");
                    PresentReport();
                    break;
                case "settings":
                    PresentRetire();
                    break;
                case "map":
                    PresentService(item,selling);
                    PresentBalance(Widget("panel_j-hud_0"));
                    break;
                case "shop":case "forge":
                    SetLabels("panel_j-header_0",Endless ? $"{loop}회차   ·   "+(Floor==0?"던전 입구":$"제{Floor}층") : Floor==0?"던전 입구":$"제{Floor}층   /   {map.Data.FloorCount}층");
                    PresentService(item,selling);
                    break;
            }
        }

        internal static string Aspect()
        {
            int x=Screen.width,y=Screen.height;
            if(x==0||y==0)return "";
            int a=x,b=y;
            while(b!=0)(a,b)=(b,a%b);
            return $"{x/a} : {y/a}";
        }

        internal bool Command(string id)
        {
            if(ShowingBagAward || Reading || Root.HasModal || Root.Dragging || Opening)return true;
            if(ui.active==null)return true;
            var screen=ui.active.screen;
            // 지연 입력의 연습 화면 진입 차단
            if(id=="start" && screen!="title" && screen!="opening")return true;
            if(screen=="result"){
                if (HoldReport()) return true;
                if(id=="new" || id=="go:title")ExitReport(id=="new");
                return true;
            }
            if(screen=="settings"){
                if(id=="apply"){
                    ui.CommitOptions(!PracticeRun);
                    ui.ApplyDisplay();
                    if(inMenu){Resume();return true;}
                }
                return false;
            }
            if(screen=="title"){
                if(id=="start"){
                    if(Page.TryGetComponent<TitleMenu>(out var menu))menu.Choose(NewGame);
                    else ChooseMode();
                    return true;
                }
                if(id=="exit"){flow.Quit();return true;}
                if(id=="variant:start"){ToTitle();return true;}
                return false;
            }
            if(screen=="village" && id=="go:map" && OfferEnchant())return true;
            if(screen=="reward")return true;
            if(screen=="rest" && id=="rest"){Depart(true);return true;}
            if(screen=="event" && id=="leave"){Depart();return true;}
            if(screen=="bag" && id=="action" && !Bag.IsExpanding && !ui.inventory.Sorting){
                if(!resolving)ui.Back();
                return true;
            }
            if (ServiceCommand(id)) return true;
            if (id=="journal") { OpenJournal(); return true; }
            return false;
        }

        internal bool Back()
        {
            if(ShowingBagAward || Reading)return true;
            if(inMenu){Resume();return true;}
            if(ui.Current=="result" || ui.Current=="result/loss"){
                if (!HoldReport()) ExitReport(false);
                return true;
            }
            if(ui.Current=="event/done"){Depart();return true;}
            if(ui.Current=="shop"){Depart();return true;}
            if(ui.Current=="map" || ui.Current=="rest" || ui.Current=="reward")return true;
            if(resolving && ui.Current=="bag" && !ui.inventory.Expanding && !ui.inventory.Sorting)return true;
            return ServiceBack();
        }

        void Update()
        {
            if(ShowingBagAward)return;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            CheckTools();
#endif
            RetryThreads();
            JourneyTick();
            if(Reading)return;
            if(Opening){
                if(Keyboard.current?.escapeKey.wasPressedThisFrame==true)ui.Loot.SkipOpening();
                else ui.Loot.AdvanceOpening(Mathf.Min(.09f,Time.unscaledDeltaTime));
                return;
            }
            if(fighting || Root.IsBlocked || ui.active==null || menuFrame==Time.frameCount)return;
            if(ui.Current=="reward"){AdvanceReward();return;}
            if(ui.currentPanel.film && ui.currentPanel.film.Busy){
                ui.currentPanel.film.Input(Keyboard.current);
                return;
            }
            if(Keyboard.current?.escapeKey.wasPressedThisFrame!=true || ui.EditingSearch)return;
            if(ui.inventory.CancelPrompt() || Root.Cancel())return;
            if(ui.Current=="bag" && ui.inventory.ClearSelection())return;
            if(ui.Current=="shop" && Page.GetComponent<MerchantCounter>().Deselect())return;
            ui.Back();
        }
    }
}
