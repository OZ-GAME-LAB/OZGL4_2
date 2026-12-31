using OZGL4.Growth;
using Dungeon;
using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    // 관리 씬 전용 진행 상태. 팀의 지도 규칙과 공용 연출 재사용
    public sealed class UiRehearsal : MonoBehaviour
    {
        internal const int Seed = 1217;
        public RunMap routes;
        public MapController map;
        public RunChest coffer;
        public RunCoin coin;
        public RawImage stage;
        public Material material;
        public RunLootAudio sounds;
        UiShowcase ui;
        bool reset = true, travelling;
        MerchantLid lid;
        float age;

        [SerializeField] ArenaRun.Fight[] opponents;
        [SerializeField] ArenaRun.WinReward[] prizes;
        ArenaBoard board;

        // 관리 씬의 모드 전환은 실제 저장 데이터와 분리한다.
        public bool EndlessPreview { get; private set; }
        internal ThreadWallet Wallet { get; } = new ThreadWallet("", _=>{});
        internal ThreadJournal Records { get; } = new ThreadJournal();

        internal void ResetMap() => reset = true;

        internal void Travel()
        {
            if (routes.Selected?.Type != NodeType.Arena) { routes.Travel(); return; }
            ShowBoard(0);
        }

        void ShowBoard(int wins)
        {
            if (!board) board=Instantiate(ui.root.style.arenaBoard,ui.root.popupLayer,false);
            board.Present(ui.root,opponents.Length,i=>opponents[i],i=>prizes[i],wins,
                routes.Selected?.Floor ?? 8,100-wins*14,100,wins*2,yes=>{
                    if (yes) routes.Travel();
                });
        }

#if UNITY_EDITOR
        [SerializeField] OZGL4.Growth.GrowthCatalog codexCatalog;
        int grants;

        // 실제 해금 가격과 판정만 공유하고 기록은 이 관리 씬의 지갑에만 남긴다.
        void Start()
        {
            if (!codexCatalog || !codexCatalog.screen || !TryGetComponent<UiShowcase>(out var owner) || owner.Run) return;
            var ledger = new OZGL4.Growth.GrowthLedger(codexCatalog, () => Wallet);
            MemoryLoom.Bind(owner, codexCatalog.screen, ledger);
        }

        public void PreviewChallenge(UiShowcase owner,string example)
        {
            if(!owner || owner.Run || owner.root.CapturesGameInput) return;
            ui=owner;
            if(example=="growth"){
                if (!codexCatalog || !codexCatalog.screen) return;
                ui.Show("title");
                ui.root.ResetView();
                MemoryLoom.ForTitle(ui,codexCatalog.screen).Show();
                return;
            }
            if(example=="codexCredit"){
                if (codexCatalog && (ui.Current=="title" || ui.FromTitle && ui.active.screen=="codex"))
                    Wallet.Reward("codex-preview",++grants,false,20);
                return;
            }
            if(example is "titleCodex" or "runCodex"){
                ui.Show(example=="titleCodex"?"title":"village");
                ui.Show("codex",true);
                return;
            }
            if(example is "story" or "endless" or "infiniteFight"){
                EndlessPreview=example!="story";
                reset=true;
                ui.Show(example=="infiniteFight"?"battle":"map");
                return;
            }
            if(example=="journal"){
                if(ui.Current is not ("village" or "map" or "shop" or "forge"))ui.Show("village");
                if(!ui.root.IsBlocked)ui.Handle("journal");
                return;
            }
            if(example=="audio"){
                ui.Show("settings");
                ui.currentPanel.GetComponentInChildren<GameOptions>().Tab(1);
                return;
            }
            if(example is "loop" or "arena" or "round")EndlessPreview=true;
            if (example=="record")
            {
                ui.Show("title");
                ui.currentPanel.GetComponent<TitleMenu>().ShowBest(3,12);
                return;
            }
            if (example is "bread" or "release" or "hunger" or "survivor")
            {
                ui.Show("result");
                RunSession.PresentEnding(ui,example);
                return;
            }
            if (example=="round")
            {
                ui.Show("battle");
                // 바로 연 대진표가 화면 전환 중 입력 차단에 걸리지 않게 한다.
                ui.root.ResetView();
                ShowBoard(2);
                return;
            }
            reset=true;
            ui.Show("map");
            if (example=="loop")
            {
                routes.Present(ui.currentPanel,map,ui.root.reduceMotion,2);
                ui.currentPanel.GetComponent<MapAscent>().Play(ui.root,2,1.25f);
                return;
            }
            map.NodeEntered-=Enter;
            try
            {
                while(map.Available.Count>0)
                {
                    var node=map.Available[0];
                    if(!map.Select(node))break;
                    map.CompleteCurrent();
                    if(node.Type==NodeType.MidBoss)break;
                }
            }
            finally{map.NodeEntered+=Enter;}
            ChallengePaths.OfferArena(map.Data,map.Current);
            map.CompleteCurrent();
            var target=System.Linq.Enumerable.FirstOrDefault(map.Available,n=>n.Type==NodeType.Arena);
            if(target==null)return;
            if(example=="elite")target.Type=NodeType.Elite;
            routes.Present(ui.currentPanel,map,true,1);
            routes.Pick(target);
            routes.Center();
        }
#endif

        internal void ShowMap(UiShowcase owner)
        {
            ui = owner;
            map.NodeEntered -= Enter;
            if (reset || map.Data == null || map.IsFinalBossCleared)
            {
                map.Generate(Seed);
                reset = false;
            }
            else if (map.Current != null && map.Available.Count == 0) map.CompleteCurrent();
            // 갤러리에서 휴식처·보스 예시로 바로 이동
            if (owner.Current == "map/boss" || owner.Current == "map/camp" && map.Current == null)
            {
                var kind = owner.Current == "map/boss" ? NodeType.FinalBoss : NodeType.Rest;
                while (map.Available.Count > 0 && map.Available[0].Type != kind &&
                      map.Available[0].Floor < map.Data.FloorCount)
                {
                    if (!map.Select(map.Available[0])) break;
                    map.CompleteCurrent();
                }
            }
            map.NodeEntered += Enter;
            routes.Present(ui.currentPanel, map, ui.root.reduceMotion);
        }

        void Enter(MapNode node)
        {
            string destination = node.Type switch
            {
                NodeType.MidBoss => "enemy",
                NodeType.Elite => "enemy/elite",
                NodeType.FinalBoss => "enemy/final",
                NodeType.Shop => "shop",
                NodeType.Rest => "rest",
                NodeType.Random => "event",
                _ => "battle"
            };
            travelling = true;
            try { ui.Show(destination, true); }
            finally { travelling = false; }
        }

        internal bool PresentArrival(UiShowcase owner, MerchantCounter market, TalkingBag bag)
        {
            if (travelling) return true;
            if (!market) return false;
            ui = owner;
            var gate = routes.gate;
            gate.PrepareAudio();
            lid = gate.merchantLid;
            lid.Begin(ui.root);
            bool staged = lid.Playing && ui.visits && ui.visits.isActiveAndEnabled;
            gate.Welcome(bag, staged ? MerchantLid.BagTime : .09f);
            if (lid.Playing)
            {
                age = staged ? -MerchantLid.SeatTime : -.72f;
                ui.root.inputBlocker.gameObject.SetActive(true);
                lid.Sample(age);
            }
            else lid = null;
            return true;
        }

        void Update()
        {
            if (!lid) return;
            age += Mathf.Min(.07f, Time.unscaledDeltaTime);
            if (!ui.root.reduceMotion) lid.Sample(age);
            if (!lid.Playing || ui.root.reduceMotion) Exit();
        }

        internal static int ChestGrade(UiExample result) => result.mode switch
        {
            "boss" => 3,
            "elite" => 2,
            _ => 1
        };

        internal void PreviewLoot(UiShowcase owner, UiExample result, System.Action<int> add, System.Func<int> wallet)
        {
            ui = owner;
            int.TryParse(result.gold?.Trim('+', ' ', 'G'), out int gold);
            var chest = new OZGL4.BattleCore.BattleRewards.Chest { grade = ChestGrade(result), title = "전투 보상", gold = gold, items = result.drops };
            bool Take(int index)
            {
                if (index != 0 || chest.gold <= 0) return false;
                add(chest.TakeGold());
                return true;
            }
            new LootOpening(owner, stage, material, coffer, coin, sounds, new[] { chest }, "", Take, wallet).BeginOpening();
        }

        internal void Exit()
        {
            if (ui) ui.Loot?.EndOpening();
            if (!lid) return;
            lid.Finish();
            lid = null;
            if (ui && ui.root) ui.root.inputBlocker.gameObject.SetActive(false);
        }

        void OnDisable()
        {
            if (map) map.NodeEntered -= Enter;
            Exit();
        }
    }
}
