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

        internal void ResetMap() => reset = true;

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
                NodeType.MidBoss => "enemy/elite",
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

        internal static int ChestGrade(UiExample result)=>result.mode=="elite"?2:1;

        internal void PreviewLoot(UiShowcase owner, UiExample result, System.Action<int> add, System.Func<int> wallet)
        {
            ui = owner;
            int.TryParse(result.gold?.Trim('+', ' ', 'G'), out int gold);
            var chest = new RunSession.Chest { grade = ChestGrade(result), title = "전투 보상", gold = gold, items = result.drops };
            new LootOpening(owner, stage, material, coffer, coin, sounds, new[] { chest }, "", add, wallet).BeginOpening();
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
