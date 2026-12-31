using OZGL4.Growth;
using System;
using System.Collections.Generic;
using System.Linq;
using Dungeon;
using OZGL4.BattleCore;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.EventSystems;

namespace GameLab.UI
{
    internal enum RunCommandResult { Handled, ContinueInUi, Back }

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
        RunProgress Progress => rooms.Progress;
        internal BagInventory Bag => Progress.Pack.Inventory;
        PlayerLevel Level => Progress.Level;
        UiRoot Root => ui.root;
        RunGold Wallet => combat.Gold;
        UiPanel Page => ui.currentPanel;
        Action finishRoom, recover;
        bool fighting, inMenu, resolving, terminal;
        int restAmount, deltaHp;
        internal int StartingHealth => Progress.StartingHealth;
        internal int StartingMana => Progress.StartingMana;
        internal int StartingSpace => initialCells?.Length ?? 0;
        // 무한 모드 시작 전 확정된 강화만 조회
        public Func<AdventurePreparation> ReadPreparation { get; set; }
        // 스토리 클리어 연동용. 개발용 해제는 실행 중에만 유지
        bool testPass;
        public bool EndlessUnlocked { get => testPass || RunMode.StoryCleared; set => testPass=value; }
        internal bool RevealEndless { get; private set; }

        internal void AcknowledgeUnlock() => RevealEndless = false;
        void RememberStoryClear()
        {
            if (Endless || PracticeRun || !map.IsFinalBossCleared || battle?.Phase != BattlePhase.Won ||
                !RunMode.UnlockEndless()) return;
            RevealEndless = true;
        }
        // 투기장: 결과 창 제목·글 (이벤트 화면을 빌려 쓴다. null 이면 평소 길가 이벤트 문구)
        string arenaTitle, arenaBody;
        internal bool FirstVictory => Progress.Wins == 1;
        Vector2Int[] initialCells => Progress.InitialCells;
        (ItemData data, Vector2Int cell)[] initialItems => Progress.InitialItems;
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
        }

        void OnDisable()
        {
            EndFallShot();
            HideEnchantTip();
            StopGuide(false);
            StopObservingAwards();
            presentingAwards=false;
            EndAside();
            StopSequence();
            if(ui)ui.Loot?.EndOpening();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            StopTools();
#endif
            rooms.CanRecordBest = null;
            StopBook();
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
            if(battlePanel.battle.turnBanner)battlePanel.battle.turnBanner.Unbind();
            if(battle!=null){battle.BattleEnded-=BattleEnded;battle.EnemyActed-=WarnBeforeStrike;}
        }

        bool CanRecordBest() => Endless && Threads == ThreadWallet.Shared;

        void Start()
        {
            Progress.Bind(player, Wallet);
            ui.inventory.BindRun(ui);
            lootAudio.Prepare();
            ui.SyncDisplay();
            ui.Show("title");
        }

        bool BeginAdventure(bool endless, AdventurePreparation saved, int number = 1, bool preview = false)
        {
            if (SavingBags && !PracticeRun) return false;
            if (!endless) number = 1;
            if (endless && (Threads == null || !Threads.OwnsAdventurer(number) || !CanEquip(number, saved))) return false;
            StopObservingAwards();
            PlayerAnimation.SelectAdventurer(player, number);
            Progress.Active = false;
            ui.Park();
            ClearTerminal();
            if (endless) RunMode.BeginEndless();
            else RunMode.BeginStory();
            finishRoom=recover=null;
            arenaTitle=arenaBody=null;
            resolving=false;
            Progress.Pack.Close();
            var profile = endless ? Profile(number) : default;
            Progress.Begin(number, profile.Valid ? profile.ranks : default, saved);
            Bag.ResetGrid(Progress.Preparation.StartCells(initialCells, Bag.MaxWidth, Bag.MaxHeight));
            if (!EquipStarter(Bag, number, profile.Level))
            {
                ToTitle();
                return false;
            }
            Level.ResetLevel(storyGrowth: !endless);
            Progress.ResetGold(Wallet);
            ResetServices();
            RestartStory();
            EndlessOutfit=Endless ? StartingOutfit() : null;
            if (Endless) story = null;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            DevStart();
#endif
            NewJournal();
            awaitingLoop = abandoned = false;
            Progress.RememberBest(PracticeRun);
            BeginBagProgress(preview);
            ObserveBagAwards();
            // 출발할 때 이전 모드의 특수 칸을 물려받지 않고 지도를 원래 시드로 복원
            bool openingStory = story != null && !preview;
            map.Generate(map.Data!=null && map.Current==null ? map.Data.Seed : 0, openingStory);
            flow.NewGame(showMap: !openingStory);
            // StatusReset에서 영구 강화가 적용됐다. 새 판에만 직업별 차이를 더한다.
            if (endless)
            {
                var kit = AdventurerKit.For(number);
                int hp = player.MaxHp + kit.Health;
                int mp = Mathf.Min(player.MaxMpLimit, player.MaxMp + kit.Mana);
                player.RestoreRun(hp, hp, mp, mp);
            }
            if (openingStory) ReadStory(1, FirstBattle);
            else if (!preview)
            {
                // 모험가 확정 버튼을 연달아 눌러도 1층으로 바로 이동하지 않는다.
                travelAfter = Time.unscaledTime + .35f;
                ui.Show("map");
            }
            return true;
        }

        void EnterBattle(BattleController next)
        {
            if(battle!=null){battle.BattleEnded-=BattleEnded;battle.EnemyActed-=WarnBeforeStrike;}
            StopSequence();
#if UNITY_EDITOR
            bool record = !InTrial;
#else
            const bool record = true;
#endif
            storyAttempt = record && !Endless && map.Current != null ? new StoryAttempt(this) : null;
            if (record) TrackEnemies(next);
            battle=next;
            if (Endless) next.Pack?.SetMastery(Progress.Ranks);
            if (record) WatchBoss();
            int borrowed=record ? story?.TakeLoan(map.Current?.Type==NodeType.FinalBoss)??0 : 0;
            if(borrowed!=0){
                if(borrowed==1)next.TurnStarted+=DefendOnce;
                else if(next.Pack!=null)next.Pack.LendAttack();
            }
            void DefendOnce(int turn){
                next.TurnStarted-=DefendOnce;
                if(turn==1)player.AddBlock(6);
            }
            if (record)
            {
                BeginItemBattle(next);
                Progress.BeginFight();
            }
            if (battlePanel.bag) battlePanel.bag.BeginHealthCue(ui.LowHealth);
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
            if (record) StartGuide();
        }

        void BattleLabels()
        {
            // battlePanel.battle.BossEncounter=map.Current?.Type is NodeType.MidBoss or NodeType.FinalBoss;
            var place=battlePanel.Find("hud_place_0").texts;
            place[1].text=map.Data.FloorCount+"층";
            place[2].gameObject.SetActive(battle.Setup.Grade == MonsterGrade.FinalBoss);
            place[3].rectTransform.anchoredPosition=new Vector2(216, -20.89f);
            place[1].rectTransform.anchoredPosition=new Vector2(249, -20.89f);
            place[^1].text=arena && arena.Running ? $"투기장  {arena.CurrentFight} / {arena.FightCount}" : map.Current?.Type switch {
                NodeType.Random when map.Current.RoadEvent == (int)RoadKind.Bern => "히든 보스",
                NodeType.Elite=>"엘리트 전투",
                NodeType.MidBoss=>"중간 보스",NodeType.FinalBoss=>"최종 보스",
                _=>rooms.IsRandomBattle?"기습 전투":"일반 전투"};
#if UNITY_EDITOR
            if (InTrial)
            {
                place[1].text = visit.group.code;
                place[^1].text = "테스트 전투  ·  F1";
            }
#endif
            battlePanel.Find("hud_traveller_0").texts[1].text="Lv. "+Level.Level;
        }

        internal bool InBattleMenu=>inMenu;
        int menuFrame=-1;
        void BattleSettings()
        {
            if(menuFrame!=Time.frameCount)BattleButton("pause");
        }


        void BattleButton(string key)
        {
            if(!fighting || resolving || Root.IsBlocked)return;
            if(key!="pause")return;
            if(battle==null || battle.Phase!=BattlePhase.PlayerTurn || Root.HasModal || sequence!=null ||
               battlePanel.bag && battlePanel.bag.grid.CanPress?.Invoke()==false)return;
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
            battlePanel.battle.Guide?.Inspect(null);
        }

        void BattleEnded(bool victory)
        {
            if(inMenu)Resume();
            if(resolving || !fighting)return;
#if UNITY_EDITOR
            if (InTrial) { TrialEnded(victory); return; }
#endif
            storyAttempt=null;
            StopGuide(true);
            if(victory)FinishItemBattle();
            RecordBagVictory(victory);
            CloseBattleRecord();
            resolving=true;
            fighting=false;
            battle.BattleEnded-=BattleEnded;
            battle.EnemyActed-=WarnBeforeStrike;
            // if(battlePanel.battle.turnBanner)battlePanel.battle.turnBanner.Unbind();
            // 마지막 피격 연출 대기
            StopSequence();
            // if(victory && (!arena || !arena.Running)){AwardFloor(battle.Setup);BeginSequence(BossShot.Fall);}
            // 연쇄 공격이 남아 보스가 아직 서 있으면 처치 연출은 마지막 공격이 닿은 뒤에 시작한다.
            fallPending=false;
            if(victory && (!arena || !arena.Running))
            {
                AwardFloor(battle.Setup);
                fallPending=combat && combat.TryGetComponent<OZGL4.Monsters.ChaTierView>(out var actors) && actors.WaitingForFall;
                if(!fallPending)BeginSequence(BossShot.Fall);
            }
            StartCoroutine(Settle(victory,battle));
        }

        // 보스 처치 연출이 마지막 공격을 기다리는 중인지
        bool fallPending;

        System.Collections.IEnumerator Settle(bool victory,BattleController owner)
        {
            var banner=battlePanel.battle.turnBanner;
            while(!victory && banner && banner.WaitingForImpact)yield return null;
            // 마지막 적을 쓰러뜨린 장비가 화면에 닿을 때까지 승리 화면 전환을 기다린다.
            while (victory && owner==battle && isActiveAndEnabled && battlePanel.battle.itemCue && battlePanel.battle.itemCue.isActiveAndEnabled &&
                   combat && combat.TryGetComponent<OZGL4.Monsters.ChaTierView>(out var stage) && stage.WaitingForFall)
                yield return null;
            if (owner != battle || !isActiveAndEnabled) yield break;
            if (fallPending)
            {
                fallPending = false;
                BeginSequence(BossShot.Fall);
            }
            if (!victory && !Root.reduceMotion && !IsBossBattle && player &&
                player.TryGetComponent<PlayerAnimation>(out var hero))
            {
                yield return AdventurerDefeat(hero, owner);
                yield break;
            }
            yield return new WaitForSecondsRealtime(Root.reduceMotion?.06f:.56f);
            // 12/19 전찬우 · 마지막 처치로 진화할 때만 결합 연출 후 전리품 전환
            var cue=battlePanel.battle.itemCue;
            while(victory && owner==battle && isActiveAndEnabled && !Root.reduceMotion &&
                  (owner.KnightBusy || cue && cue.FinishingGrowth))
                yield return null;
            if(owner!=battle || !isActiveAndEnabled)yield break;
            // 투기장: 투기장 중 승리일 때만 아래 평소 승리 처리보다 먼저 빠져나가는 분기
            // 투기장 중 승리: 보상 화면·지도 없이 전투 화면을 켠 채로 다음 전투로 넘긴다.
            // resolving 을 먼저 풀어야 다음 전투의 BattleEnded 를 다시 받는다.
            // 마지막 전투면 combat.Finish() 안에서 ArenaRun 이 끝 보상을 주고 Ended → ArenaEnded 가 불린다.
            if(victory && arena && arena.Running){
                if(banner)banner.Unbind();
                if (!ReplayingArenaWin) Progress.Win();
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
            HideBattlePanel();
            if(sequence!=null)
            {
                // 전투 상단 버튼이 화면에서 빠진 뒤 카메라를 전환한다.
                yield return new WaitForSecondsRealtime(.2f);
                if(owner!=battle || !isActiveAndEnabled)yield break;
                if(sequence!=null){sequence.Reveal();yield break;}
            }
            FinishResolution();
        }

        void HideBattlePanel()
        {
            var banner = battlePanel.battle.turnBanner;
            if (banner) banner.Unbind();
            battlePanel.gameObject.SetActive(false);
            ui.tooltip.Hide();
        }

        // 일반 전투 패배. 사망 모션이 시작되기 전에는 피격 카메라와 입력을 건드리지 않는다.
        FallShot fallShot;

        void EndFallShot()
        {
            fallShot?.Restore();
            fallShot = null;
        }

        System.Collections.IEnumerator AdventurerDefeat(PlayerAnimation hero, BattleController owner)
        {
            float elapsed = 0f;
            try
            {
                while (owner == battle && hero && isActiveAndEnabled && !Root.reduceMotion && elapsed < 2.6f)
                {
                    float pose = hero.FallProgress;
                    if (pose > .05f && fallShot == null && !Root.IsBlocked && !Root.HasModal &&
                        combat && combat.TryGetComponent<BattleStageDirector>(out var stage) && stage.view)
                    {
                        fallShot = new FallShot();
                        fallShot.Begin(stage.view, hero, battlePanel, Root);
                    }
                    // 등이 닿은 뒤부터 문구가 사라질 때까지 전투 구도와 입력 잠금을 함께 유지한다.
                    if (fallShot != null && fallShot.Farewell && pose >= .675f)
                    {
                        float time = 0f;
                        while (owner == battle && hero && isActiveAndEnabled && !Root.reduceMotion && fallShot?.Farewell)
                        {
                            float close = fallShot.Farewell.Draw(Root, time);
                            fallShot.Frame(Mathf.Clamp(hero.FallProgress, .675f, .777f) + .163f * close);
                            if (close >= 1f) break;
                            time += BattleOrnament.FrameStep;
                            yield return null;
                        }
                        break;
                    }
                    fallShot?.Frame(pose);
                    if (pose >= .94f) break;
                    elapsed += BattleOrnament.FrameStep;
                    yield return null;
                }
                if (owner != battle || !isActiveAndEnabled) yield break;
                HideBattlePanel();
                // 결과창이 불투명해지기 전 카메라가 전투 구도로 돌아가지 않게 한다.
                while (owner == battle && isActiveAndEnabled && SavingBags) yield return null;
                if (owner != battle || !isActiveAndEnabled) yield break;
                fallShot?.ReleaseInput();
                FinishResolution();
                if (fallShot != null && !Root.reduceMotion) yield return new WaitForSecondsRealtime(.26f);
            }
            finally { EndFallShot(); }
        }

        sealed class FallShot
        {
            Camera camera;
            UiRoot root;
            Transform hips;
            Vector3 start, target;
            Quaternion rotation;
            float lens, size, alpha;
            CanvasGroup hud;
            bool temporary, blocked;
            CinematicBars bars;
            internal AdventurerFarewell Farewell { get; private set; }
            Volume volume;
            VolumeProfile profile;
            ColorAdjustments grade;

            internal void Begin(Camera view, PlayerAnimation hero, UiPanel panel, UiRoot ui)
            {
                camera = view;
                start = view.transform.position;
                rotation = view.transform.rotation;
                lens = view.fieldOfView;
                size = view.orthographicSize;
                var rig = hero.VisualAnimator;
                if (rig && rig.isHuman) hips = rig.GetBoneTransform(HumanBodyBones.Hips);
                target = hips ? hips.position : hero.transform.position + Vector3.up * .6f;
                root = ui;
                blocked = root.inputBlocker && !root.IsBlocked;
                if (blocked) root.inputBlocker.gameObject.SetActive(true);
                temporary = !panel.TryGetComponent(out hud);
                if (temporary) hud = panel.gameObject.AddComponent<CanvasGroup>();
                alpha = hud.alpha;
                bars = new CinematicBars(root.screens);
                var template = Resources.Load<AdventurerFarewell>("GameLab/Story/AdventurerFarewell");
                if (template) Farewell = Instantiate(template, root.screens, false);
                volume = new GameObject("Adventurer defeat").AddComponent<Volume>();
                volume.transform.SetParent(root.transform, false);
                volume.isGlobal = true;
                volume.priority = 99;
                volume.weight = 0;
                volume.sharedProfile = profile = ScriptableObject.CreateInstance<VolumeProfile>();
                var edge = profile.Add<Vignette>();
                edge.intensity.Override(.39f);
                edge.smoothness.Override(.61f);
                grade = profile.Add<ColorAdjustments>();
                grade.saturation.Override(-47f);
                grade.postExposure.Override(-.38f);
            }

            static float Ease(float from, float to, float pose) =>
                Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, pose));

            internal void Frame(float pose)
            {
                if (!camera || !root || !hud || !volume) return;
                float dolly = Ease(.06f, .69f, pose);
                hud.alpha = alpha * (1f - Ease(.06f, .23f, pose));
                float close = Ease(.78f, .94f, pose);
                bars.Draw(.058f * Ease(.09f, .39f, pose) * (1 - close));
                volume.weight = Ease(.22f, .79f, pose);
                grade.postExposure.value = -.38f - 4.5f * close;
                if (hips) target = Vector3.Lerp(target, hips.position, 1f - Mathf.Exp(-9f * Time.deltaTime));
                var look = Quaternion.AngleAxis(-9f, Vector3.up) * rotation * Quaternion.Euler(-7f, 0, 0);
                // 화면 높이의 5%만큼 인물을 내려 무릎을 꿇은 자세에서도 머리와 대사 사이를 비운다.
                const float halfHeight = 1.97f;
                float distance = halfHeight / Mathf.Tan(lens * .46f * Mathf.Deg2Rad);
                var finish = target + look * new Vector3(0, halfHeight * .1f, -distance);
                camera.transform.SetPositionAndRotation(Vector3.Lerp(start, finish, dolly),
                    Quaternion.Slerp(rotation, look, dolly));
                if (camera.orthographic) camera.orthographicSize = Mathf.Lerp(size, halfHeight, dolly);
                else camera.fieldOfView = Mathf.Lerp(lens, lens * .92f, dolly);
            }

            internal void ReleaseInput()
            {
                if (blocked && root && root.inputBlocker) root.inputBlocker.gameObject.SetActive(false);
                blocked = false;
            }

            internal void Restore()
            {
                if (camera)
                {
                    camera.transform.SetPositionAndRotation(start, rotation);
                    if (camera.orthographic) camera.orthographicSize = size;
                    else camera.fieldOfView = lens;
                }
                if (hud) { hud.alpha = alpha; if (temporary) Destroy(hud); }
                ReleaseInput();
                if (Farewell)
                {
                    Farewell.gameObject.SetActive(false);
                    Destroy(Farewell.gameObject);
                    Farewell = null;
                }
                bars?.Release();
                if (volume) { volume.enabled = false; Destroy(volume.gameObject); }
                if (profile)
                {
                    foreach (var part in profile.components) Destroy(part);
                    Destroy(profile);
                }
            }
        }

        void FinishResolution()
        {
            if (SavingBags) { StartCoroutine(WaitForBagSave(battle)); return; }
            if(battle.Phase==BattlePhase.Lost){StoryResult(false);return;}
            if(battle.Phase!=BattlePhase.Won)return;
            Progress.Win();
            if(story?.Read(6)==true && map.Current?.Type==NodeType.MidBoss && !story.Read(7))
                ReadStory(7,StartReward);
            else StartReward();
        }

        System.Collections.IEnumerator WaitForBagSave(BattleController owner)
        {
            while (owner == battle && resolving && SavingBags) yield return null;
            if (owner == battle && resolving && isActiveAndEnabled) FinishResolution();
        }

        void Result(bool victory)
        {
            if (Endless) Payments.FlushPending();
            // 전리품을 확정하면 resolving이 먼저 꺼진다. 모험 포기는 이미 닫힌 전투를 다시 끝내지 않는다.
            // hasBattleToClose = resolving;
            hasBattleToClose = !abandoned && battle?.Finished == true;
            if (victory)
            {
                if (Collecting && !Endless && story?.Final != null && map.IsFinalBossCleared && battle?.Phase == BattlePhase.Won)
                    collection.Ending(departure.runId, story.Final, story.Survived);
                RememberStoryClear();
            }
            terminal=true;
            resolving=false;
            ui.Show(victory?"result":"result/loss");
            if (!victory && !abandoned && hasBattleToClose)
                Root.PlayContact(Root.Sounds?.defeat, .89f);
        }

        void ToTitle()
        {
            StopObservingAwards();
            collection?.Restore(null);
            resumeAwards = collection != null && collection.Pending.Any();
            EndlessOutfit=null;
            Progress.Active = false;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            StopTools();
            if (PracticeRun) Root.RestoreSound();
            Payments.EndPractice();
            Progress.ClearPractice();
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
            Progress.EndRest();
            finishRoom=recover=null;
            if (arenaBody == null) AwardFloor();
            // 투기장: 결과 창을 닫을 때 투기장 글을 지운다
            arenaTitle=arenaBody=null;
            int before = player.CurrentHp;
            var node = map.Current;
            complete();
            if (heal && player.CurrentHp > before && node?.Type == NodeType.Rest && node == map.Current)
                RoomForBags(node, true);
            AfterBagAwards(()=>ui.Show("map"));
        }

        UiWidget Widget(string key)=>Page.Find(key);
        void SetLabels(string key, params string[] values) => RunRoomView.SetLabels(Page, key, values);
        void Button(int index, string text, string command, bool enabled = true) =>
            RunRoomView.Button(Page, index, text, command, enabled);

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
                "shop"=>"상점",
                "forge"=>"마력 부여",
                _=>"탐험 지도"
            };
            string mode=Endless?$"무한 모드   ·   {loop}회차":"스토리 모드";
            bool before=Floor==0;
            string progress=before?"던전 입구":$"제{Floor}층";
            logbook.Present(Root,Endless,mode,progress+"   ·   "+place,journey,Progress.Wins,Progress.Kills,
                Payments.ArenaVictories,player.MaxMp,Bag.OpenCount,journal,before);
        }

        internal void Present(string screen, BagItem item, bool selling)
        {
            Status();
            switch(screen){
                case "title":
                    if(!Page.TryGetComponent<TitleMenu>(out _))AddDressing();
                    break;
                case "rest":
                    restCount = RunRoomView.Rest(Page, player.CurrentHp, player.MaxHp, restAmount, Attempts);
                    ShowStock();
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
                    SetLabels("panel_j-stats_0","도달 구간",Floor+"층","전투 승리",Progress.Wins+"회","소지 골드",Wallet.Gold+" G");
                    Button(1,"새 게임","new");
                    PresentReport();
                    break;
                case "settings":
                    PresentRetire();
                    break;
                case "map":
                    PresentMap();
                    PresentBalance(Widget("panel_j-hud_0"));
                    break;
                case "shop":
                    PresentServiceHeader();
                    PresentShop(item, selling);
                    break;
                case "forge":
                    PresentServiceHeader();
                    PresentForge(item);
                    break;
            }
        }

        internal RunCommandResult Command(string id)
        {
            if(ShowingBagAward || Reading || Root.HasModal || Root.Dragging || Opening)return RunCommandResult.Handled;
            if(ui.active==null)return RunCommandResult.Handled;
            var screen=ui.active.screen;
            // 지연 입력의 연습 화면 진입 차단
            if(id=="start" && screen!="title" && screen!="opening")return RunCommandResult.Handled;
            if(screen=="result"){
                if (HoldReport()) return RunCommandResult.Handled;
                if(id=="new" || id=="go:title")ExitReport(id=="new");
                return RunCommandResult.Handled;
            }
            // 일반 설정은 적용 후 공통 UI에서 스냅샷을 갱신하고 이전 화면으로 돌아간다.
            if(screen=="settings"){
                if(id=="apply"){
                    ui.ApplyRunOptions(!PracticeRun);
                    if(inMenu){Resume();return RunCommandResult.Handled;}
                }
                return RunCommandResult.ContinueInUi;
            }
            if(screen=="title"){
                if(id=="start"){
                    if(Page.TryGetComponent<TitleMenu>(out var menu))menu.Choose(NewGame);
                    else ChooseMode();
                    return RunCommandResult.Handled;
                }
                if(id=="exit"){flow.Quit();return RunCommandResult.Handled;}
                if(id=="variant:start"){ToTitle();return RunCommandResult.Handled;}
                return RunCommandResult.ContinueInUi;
            }
            if(screen=="reward")return RunCommandResult.Handled;
            if(id=="go:forge" && (screen!="rest" || finishRoom==null))return RunCommandResult.Handled;
            if(screen=="rest" && id=="rest"){Depart(true);return RunCommandResult.Handled;}
            if(screen=="event" && id=="leave"){Depart();return RunCommandResult.Handled;}
            if (screen == "bag" && id == "action" && !Bag.IsExpanding && !ui.inventory.Sorting)
                return resolving ? RunCommandResult.Handled : RunCommandResult.Back;
            if (ServiceCommand(screen, id)) return RunCommandResult.Handled;
            if (id=="journal") { OpenJournal(); return RunCommandResult.Handled; }
            return RunCommandResult.ContinueInUi;
        }

        internal bool Back(string route, string screen)
        {
            if (ShowingBagAward || Reading) return true;
            if (inMenu) { Resume(); return true; }
            switch (route)
            {
                case "result":
                case "result/loss":
                    if (!HoldReport()) ExitReport(false);
                    return true;
                case "event/done":
                case "shop":
                    Depart();
                    return true;
                case "map":
                case "rest":
                case "reward":
                    return true;
                case "bag" when resolving && !ui.inventory.Expanding && !ui.inventory.Sorting:
                    return true;
            }
            if (screen != "forge") return false;
            LeaveForge();
            return true;
        }

        void Update()
        {
            UpdateCollection();
            if(ShowingBagAward || TickBook())return;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            CheckTools();
#endif
            RetryThreads();
            JourneyTick();
            UpdateGuide();
            CheckEnchantTip();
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
            if (Keyboard.current?.escapeKey.wasPressedThisFrame == true) ui.HandleRunEscape();
        }
    }
}
