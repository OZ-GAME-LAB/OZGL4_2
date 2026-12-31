using System.Collections.Generic;
using UnityEngine;

namespace Dungeon
{
    /// <summary>
    /// 지도 칸 진입 → 전투·휴식·랜덤·상점으로 보내고, 끝나면 지도로 돌려보낸다.
    /// 화면 켜고 끄기(타이틀·지도·전투)는 팀의 GameFlow가 맡고, 이 스크립트는 "어디로 갈지"만 정한다.
    ///
    /// 배치: 지도 캔버스 밖의 오브젝트에 붙일 것 (지도 캔버스가 꺼지면 OnDisable로 구독이 풀리기 때문)
    /// 연결: BattleDemo의 Won → RunFlow.OnBattleWon, Lost → RunFlow.OnBattleLost
    /// </summary>
    public class RunFlow : MonoBehaviour
    {
        internal RunProgress Progress { get; } = new();
        [Header("휴식처 강화")]
        [SerializeField, Min(1)] internal int upgradesPerRest = 1;
        [SerializeField] internal MarketCatalog Market = new();
        [SerializeField] internal OZGL4.Growth.RunThreads Payments = new();

        [Header("지도")]
        [SerializeField] private MapController map;

        [Tooltip("지도 화면 루트 (MapView가 붙은 쪽). 임시 화면을 띄울 때만 숨긴다")]
        [SerializeField] private GameObject mapRoot;

        [Header("팀 연동")]
        [SerializeField] private GameFlow gameFlow;
        [SerializeField] private PlayerStatus player;

        [Tooltip("골드 지갑(BattleDemo.Gold). 골드 이벤트에 쓴다. 비우면 골드 이벤트는 '변화 없음'으로 처리")]
        [SerializeField] private BattleDemo battle;

        [Header("휴식")]
        [Tooltip("최대 체력 대비 회복 비율 (0.3 = 30%)")]
        [SerializeField, Range(0f, 1f)] private float restHealRatio = 0.3f;

        [Header("랜덤 칸")]
        [Tooltip("랜덤 칸 이벤트 데이터 (Assets/03.Data/Events). 각 데이터의 Weight 비율로 하나를 뽑는다.\n" +
                 "비어 있으면 기본 동작(회복 15 / 피해 15 / 전투, 1:1:1)으로 돌아간다")]
        [SerializeField] private List<EventData> randomEvents = new List<EventData>();

        // 에셋이 하나도 없을 때 쓰는 기본 이벤트 (처음 필요할 때 한 번만 만든다)
        private List<EventData> defaultEvents;

        [Tooltip("랜덤 칸 전투의 보상 배율 (1.3 = 30% 추가)")]
        [SerializeField, Min(1f)] private float randomBattleRewardMultiplier = 1.3f;

        // 2026-12-18 한승범 | 결과를 보여 주는 곳 (위에서부터 먼저 있는 쪽)
        //   1) RandomEventRequested 를 구독한 UI → 제목·글·변화량 전부 넘김 (전찬우 RunSession 에 요청 예정)
        //   2) useOwnEventScreen 을 끈 경우 → 예전처럼 체력 변화량만 RandomResultRequested 로
        //   3) 그 외 → 내 이벤트 창(Event Screen)
        [Tooltip("UI 가 RandomEventRequested 를 구독하지 않았을 때, 랜덤 칸 결과를 Event Screen 으로 보여 줄지.\n" +
                 "끄면 UI(RunSession)가 연결돼 있을 때 체력 변화량만 RandomResultRequested 로 보낸다")]
        [SerializeField] private bool useOwnEventScreen = true;

        // 2026-12-21 한승범 | 무한 모드
        [Header("무한 모드")]
        [Tooltip("회차가 하나 오를 때마다 적 체력·공격에 더하는 비율 (0.25 = 2회차 1.25배, 3회차 1.5배)")]
        [SerializeField, Min(0f)] private float endlessScalePerLoop = 0.25f;

        [Tooltip("테스트용: 켜면 플레이 시작부터 무한 모드 (타이틀 모드 선택 UI 가 생기기 전까지)")]
        [SerializeField] private bool testEndless;

        [Header("화면")]
        [Tooltip("회복·피해 결과를 보여 줄 화면")]
        [SerializeField] private RandomEventScreen eventScreen;

        [Tooltip("아직 없는 화면 (상점)")]
        [SerializeField] private PlaceholderScreen placeholder;

        /// <summary>
        /// 지금 전투의 보상 배율. 일반 전투 = 1, 랜덤 칸에서 나온 전투 = 1.3.
        /// 다음 전투가 시작될 때까지 유지되므로, 보상을 주는 쪽이 전투 후에 읽어서 곱하면 된다.
        /// </summary>
        public float RewardMultiplier { get; private set; } = 1f;

        /// <summary>지금 전투가 랜덤 칸에서 나온 전투인지</summary>
        public bool IsRandomBattle { get; private set; }

        // 2026-12-16 전찬우 | UI 종료 후 칸 완료
        public event System.Action<MapNode, System.Action> ShopRequested;
        public event System.Action<MapNode, int, System.Action, System.Action> RestRequested;
        public event System.Action<int, System.Action> RandomResultRequested;
        internal System.Func<MapNode, bool> TryRoadEvent;

        /// <summary>
        /// 2026-12-18 한승범 | 랜덤 칸 결과 표시 요청 (제목·글·변화량 전부).
        /// 구독한 쪽이 화면을 띄우고, 플레이어가 닫으면 두 번째 인자(done)를 불러 주면 다음 층이 열린다.
        /// 구독자가 없으면 Event Screen 으로 보여 준다.
        /// </summary>
        public event System.Action<RandomEventInfo, System.Action> RandomEventRequested;

        /// <summary>
        /// 2026-12-21 한승범 | 선택지 이벤트 표시 요청 (제목·설명·버튼 글씨·잠김 여부).
        /// 구독한 쪽이 버튼을 보여 주고, 플레이어가 누른 버튼 번호(0부터)를 두 번째 인자에 넘기면
        /// 결과를 처리해서 RandomEventRequested 로 결과 화면을 다시 요청한다.
        /// 구독자가 없으면 Event Screen(선택지 2개까지) → 그것도 없으면 첫 번째로 고를 수 있는 선택지를 자동으로 고른다.
        /// </summary>
        public event System.Action<RandomChoiceInfo, System.Action<int>> RandomChoiceRequested;

        /// <summary>UI 버튼 수 (전찬우 UI 이벤트 화면의 버튼 4개)</summary>
        private const int MaxChoices = 4;

        // 12/18 신영준 추가 · 플레이어를 실행 중에 생성하므로 생성하는 쪽(PlayerSpawner)이 Awake 전에 넘김
        public void InitPlayer(PlayerStatus playerStatus)
        {
            player = playerStatus;
        }

        private void Awake()
        {
            // 2026-12-21 한승범 | 무한 모드 설정
            RunMode.ScalePerLoop = endlessScalePerLoop;
            if (testEndless) RunMode.BeginEndless();
        }

        private void OnEnable()
        {
            map.NodeEntered += OnNodeEntered;
            if (placeholder != null) placeholder.Finished += OnPlaceholderFinished;
            if (eventScreen != null) eventScreen.Closed += OnEventClosed;
        }

        private void OnDisable()
        {
            map.NodeEntered -= OnNodeEntered;
            if (placeholder != null) placeholder.Finished -= OnPlaceholderFinished;
            if (eventScreen != null) eventScreen.Closed -= OnEventClosed;
        }

        // ───────────── 칸에 들어갔을 때 ─────────────

        // 12/22 전찬우 · 연습 판 최고 기록 저장 차단 · AI 검토 시 사용자에게 공유
        internal System.Func<bool> CanRecordBest { get; set; }

        // 12/22 전찬우 · 투기장은 랜덤 이벤트와 분리하고 3연전 전체를 한 칸으로 처리. AI 검토 시 사용자에게 공유
        public event System.Action ArenaRequested;

        private void OnNodeEntered(MapNode node)
        {
            // 2026-12-21 한승범 | 무한 모드 최고 기록 (스토리 모드면 아무것도 안 함)
            // if (RunMode.Record(node.Floor)) Debug.Log($"무한 모드 최고 기록: {RunMode.BestText}");
            if ((CanRecordBest?.Invoke() ?? true) && RunMode.Record(node.Floor))
                Debug.Log($"무한 모드 최고 기록: {RunMode.BestText}");

            switch (node.Type)
            {
                case NodeType.Arena:
                    IsRandomBattle = false;
                    RewardMultiplier = 1f;
                    if (ArenaRequested != null) ArenaRequested();
                    else StartBattle(node, false);
                    break;

                case NodeType.Elite:
                case NodeType.Fight:
                case NodeType.MidBoss:
                case NodeType.FinalBoss:
                    StartBattle(node, isRandom: false);
                    break;

                case NodeType.Rest:
                    // 2026-12-16 전찬우 | 휴식·재련 선택 분기
                    if (RestRequested != null)
                    {
                        RestRequested(node, Mathf.RoundToInt(player.MaxHp * restHealRatio),
                            () => Rest(node), map.CompleteCurrent);
                        break;
                    }
                    Rest(node);
                    break;

                case NodeType.Random:
                    if (TryRoadEvent?.Invoke(node) != true) ResolveRandom(node);
                    break;

                case NodeType.Shop:
                    // 2026-12-16 전찬우 | 상점 퇴장 시 진행
                    if (ShopRequested != null)
                    {
                        ShopRequested(node, map.CompleteCurrent);
                        break;
                    }
                    OpenPlaceholder($"{node.Floor}층 상점");
                    break;
            }
        }

        // 칸 정보를 넘겨 전투를 시작한다. 층·칸 종류에 맞는 몬스터는 BattleDemo 가 고른다.
        private void SetBattleRewards(bool isRandom)
        {
            IsRandomBattle = isRandom;
            RewardMultiplier = isRandom ? randomBattleRewardMultiplier : 1f;
        }

        // 미지의 길에서 수락한 전투. 지도 칸과 방 완료 경로는 그대로 두고 편성만 지정한다.
        internal void StartRoadBattle(MapNode node, OZGL4.Monsters.MonsterFormationSet.Member[] formation)
        {
            SetBattleRewards(true);
            gameFlow.ShowArenaStage();
            battle.BeginRoadBattle(node.Floor, formation, RewardMultiplier);
        }

        private void StartBattle(MapNode node, bool isRandom)
        {
            SetBattleRewards(isRandom);
            // 지도 끄기·전투 켜기·BattleDemo.Begin(node)은 GameFlow가 한다
            gameFlow.ShowBattle(node, RewardMultiplier);
        }

        private void Rest(MapNode node)
        {
            int amount = Mathf.RoundToInt(player.MaxHp * restHealRatio);
            player.Heal(amount);
            Debug.Log($"{node.Floor}층 휴식: HP +{amount} (최대 체력의 {restHealRatio:P0})");
            map.CompleteCurrent();
        }

        // ───────────── 랜덤 칸 ─────────────
        // 결과는 PlayerStatus.Heal / TakeDamage, StartBattle 로만 요청한다. 내용(수치·글)은 EventData 에셋에 있다.

        private void ResolveRandom(MapNode node)
        {
            // 들어가는 순간 정한다 → 같은 지도라도 들어가 봐야 무엇인지 안다
            EventData data = PickEvent(randomEvents);
            if (data == null)
            {
                // 씬에 에셋이 아직 안 들어가 있어도 랜덤 칸이 멈추지 않게 기본 이벤트를 쓴다
                if (defaultEvents == null)
                {
                    Debug.LogWarning("[RunFlow] Random Events 목록이 비어 있어 기본 이벤트(회복 15 / 피해 15 / 전투)를 씁니다. " +
                                     "Assets/03.Data/Events 의 에셋을 넣어 주세요.", this);
                    defaultEvents = CreateDefaultEvents();
                }
                data = PickEvent(defaultEvents);
            }

            // 2026-12-21 한승범 | 선택지 이벤트면 먼저 고르게 한다
            if (data.HasChoices)
            {
                Debug.Log($"{node.Floor}층 랜덤: {data.name} (선택지 {data.Choices.Count}개)");
                OfferChoices(node, data);
                return;
            }

            Debug.Log($"{node.Floor}층 랜덤: {data.name} ({data.Result})");
            ApplyOutcome(node, data, data.Result, data.Amount, data.HpCost, data.BuildMessage);
        }

        /// <summary>
        /// 2026-12-21 한승범 | 결과 하나를 적용하고 결과 화면을 띄운다 (선택지 없는 이벤트·고른 선택지 공통).
        /// buildMessage: 실제 변화량(절댓값)을 받아 결과 글을 만든다
        /// </summary>
        private void ApplyOutcome(MapNode node, EventData data, EventResult result, int amount, int hpCost,
            System.Func<int, string> buildMessage)
        {
            // 2026-12-21 한승범 | 대가(체력) 먼저 낸다. 전투·투기장은 제외
            //                     최대 마나가 이미 상한이면 대가도 받지 않는다
            bool noEffect = result == EventResult.MaxMpGain && !player.CanIncreaseMaxMp;
            if (result != EventResult.Battle && result != EventResult.Arena && !noEffect) PayHpCost(hpCost);

            int before = player.CurrentHp;

            switch (result)
            {
                case EventResult.Battle:
                    // 화면 없이 바로 전투
                    StartBattle(node, isRandom: true);
                    return;

                case EventResult.Heal:
                    player.Heal(amount);
                    ShowEventResult(node, data, result, player.CurrentHp - before, buildMessage);   // +회복량
                    return;

                case EventResult.Damage:
                    // 랜덤 칸으로는 죽지 않게 최소 1은 남긴다
                    int damage = Mathf.Min(amount, player.CurrentHp - 1);
                    if (damage > 0) player.TakeDamage(damage);
                    ShowEventResult(node, data, result, player.CurrentHp - before, buildMessage);   // -피해량
                    return;

                // 2026-12-18 한승범 | 자잘한 이벤트
                case EventResult.Nothing:
                    ShowEventResult(node, data, result, 0, buildMessage, isHpChange: false);
                    return;

                case EventResult.GoldGain:
                    ShowEventResult(node, data, result, GiveGold(amount), buildMessage, isHpChange: false);
                    return;

                case EventResult.GoldLoss:
                    ShowEventResult(node, data, result, -TakeGold(amount), buildMessage, isHpChange: false);
                    return;

                // 2026-12-21 한승범 | 최대 마나 증가 (상한이면 0 → '변화 없음' 글)
                case EventResult.MaxMpGain:
                    ShowEventResult(node, data, result, player.IncreaseMaxMp(amount), buildMessage, isHpChange: false);
                    return;

                // 2026-12-22 한승범 | 변경: 투기장은 김지웅 님 ArenaRun 쪽에서 만들기로 해서 RunFlow 에서는 뺐다.
                //                      혹시 Arena 결과를 고른 이벤트가 있으면 일반 랜덤 전투로 대신한다
                case EventResult.Arena:
                    Debug.LogWarning($"[RunFlow] {data.name}: Arena 결과는 RunFlow 에서 쓰지 않습니다. 일반 랜덤 전투로 대신합니다.", data);
                    StartBattle(node, isRandom: true);
                    return;

                // 2026-12-21 한승범 | 아이템 1개 (Amount = 등급 1~3)
                case EventResult.ItemGain:
                    string itemLine = GiveRandomItem(TierOf(amount), weaponOnly: false);
                    ShowEventResult(node, data, result, 1, buildMessage, isHpChange: false, extraLine: itemLine);
                    return;
            }
        }

        private static ItemTier TierOf(int amount) =>
            amount >= 3 ? ItemTier.Tier3 : amount == 2 ? ItemTier.Tier2 : ItemTier.Tier1;

        // ───────────── 선택지 이벤트 (2026-12-21 한승범) ─────────────

        /// <summary>선택지를 보여 줄 곳을 찾아 보낸다: UI(새 신호) → 내 Event Screen(2개까지) → 자동 선택</summary>
        private void OfferChoices(MapNode node, EventData data)
        {
            int count = Mathf.Min(data.Choices.Count, MaxChoices);
            if (data.Choices.Count > MaxChoices)
                Debug.LogWarning($"[RunFlow] {data.name}: 선택지는 {MaxChoices}개까지만 씁니다.", data);

            var labels = new string[count];
            var hints = new string[count];
            var enabled = new bool[count];
            int firstEnabled = -1;
            for (int i = 0; i < count; i++)
            {
                var choice = data.Choices[i];
                labels[i] = string.IsNullOrEmpty(choice.label) ? $"선택 {i + 1}" : choice.label;
                hints[i] = choice.Hint;
                enabled[i] = CanAfford(choice);
                if (enabled[i] && firstEnabled < 0) firstEnabled = i;
            }

            // 전부 잠기면(대가 없는 선택지를 안 넣은 경우) 멈추지 않게 전부 열어 둔다
            if (firstEnabled < 0)
            {
                Debug.LogWarning($"[RunFlow] {data.name}: 고를 수 있는 선택지가 없어 전부 열어 둡니다. 대가 없는 선택지를 하나 넣어 주세요.", data);
                for (int i = 0; i < count; i++) enabled[i] = true;
                firstEnabled = 0;
            }

            string title = string.IsNullOrEmpty(data.Title) ? $"{node.Floor}층 이벤트" : data.Title;

            // 한 번만 받는다 (버튼 연타·중복 호출 방지)
            bool picked = false;
            void Pick(int index)
            {
                if (picked) return;
                picked = true;
                ApplyChoice(node, data, Mathf.Clamp(index, 0, count - 1));
            }

            // 1) UI (전찬우 RunSession, 이벤트 화면 기본 형태의 버튼 4개)
            if (RandomChoiceRequested != null)
            {
                RandomChoiceRequested(new RandomChoiceInfo(data.Id, node.Floor, title, data.Body, labels, hints, enabled), Pick);
                return;
            }

            // 2) 내 Event Screen (확인·두 번째 버튼 = 선택지 2개까지)
            if (useOwnEventScreen && OwnScreenUsable && count <= 2)
            {
                var message = new System.Text.StringBuilder(data.Body ?? string.Empty);
                for (int i = 0; i < count; i++)
                    if (!string.IsNullOrEmpty(hints[i])) message.Append($"\n· {labels[i]}: {hints[i]}");

                eventScreen.OpenChoice(title, message.ToString().TrimStart('\n'),
                    labels[0], count > 1 ? labels[1] : null,
                    accept: () => Pick(enabled[0] ? 0 : firstEnabled),
                    decline: count > 1 ? () => Pick(enabled[1] ? 1 : firstEnabled) : (System.Action)null);
                return;
            }

            // 3) 보여 줄 곳이 없음 → 첫 번째로 고를 수 있는 선택지
            Debug.Log($"[RunFlow] 선택지 화면이 없어 '{labels[firstEnabled]}'을(를) 자동으로 골랐습니다.", this);
            Pick(firstEnabled);
        }

        /// <summary>대가(골드·체력)를 낼 수 있는지</summary>
        private bool CanAfford(EventChoice choice)
        {
            if (choice.goldCost > 0)
            {
                var gold = battle != null ? battle.Gold : null;
                if (gold == null || gold.Gold < choice.goldCost) return false;
            }
            return choice.hpCost <= 0 || player.CurrentHp > choice.hpCost;
        }

        /// <summary>고른 선택지 처리: 골드 대가 → 실패 확률 → 결과(체력 대가 포함)</summary>
        private void ApplyChoice(MapNode node, EventData data, int index)
        {
            var choice = data.Choices[index];
            Debug.Log($"{node.Floor}층 랜덤: {data.name} → '{choice.label}' ({choice.result})");

            if (choice.goldCost > 0) TakeGold(choice.goldCost);

            if (choice.failChance > 0f && Random.value < choice.failChance)
            {
                // 실패: 체력 대가는 내고 아무 일도 없음
                PayHpCost(choice.hpCost);
                ShowEventResult(node, data, EventResult.Nothing, 0, _ => choice.FailMessage, isHpChange: false);
                return;
            }

            ApplyOutcome(node, data, choice.result, choice.amount, choice.hpCost, choice.BuildMessage);
        }

        /// <summary>목록에서 Weight 비율로 하나를 뽑는다 (비어 있거나 Weight 0 은 건너뜀)</summary>
        private static EventData PickEvent(List<EventData> events)
        {
            if (events == null) return null;

            float total = 0f;
            foreach (var e in events)
                if (e != null && e.Weight > 0f) total += e.Weight;
            if (total <= 0f) return null;

            float roll = Random.value * total;
            foreach (var e in events)
            {
                if (e == null || e.Weight <= 0f) continue;
                if (roll < e.Weight) return e;
                roll -= e.Weight;
            }

            // 부동소수 오차로 끝까지 온 경우: 마지막 유효 항목
            for (int i = events.Count - 1; i >= 0; i--)
                if (events[i] != null && events[i].Weight > 0f) return events[i];
            return null;
        }

        /// <summary>에셋이 없을 때 쓰는 기본 이벤트 3종 (예전 코드와 같은 수치·문구)</summary>
        private static List<EventData> CreateDefaultEvents()
        {
            return new List<EventData>
            {
                EventData.CreateRuntime(1001, EventResult.Heal, 15, "Health {amount} Up.", "already Health Full."),
                EventData.CreateRuntime(1002, EventResult.Damage, 15, "Health {amount} Down.", "Nothing."),
                EventData.CreateRuntime(1003, EventResult.Battle, 0),
            };
        }

        /// <summary>결과를 UI(새 신호) → UI(예전 신호) → 내 이벤트 창 순서로 보여 준다</summary>
        private void ShowEventResult(MapNode node, EventData data, EventResult result, int change,
            System.Func<int, string> buildMessage, bool isHpChange = true, string extraLine = null)
        {
            string title = string.IsNullOrEmpty(data.Title) ? $"{node.Floor}층 이벤트" : data.Title;
            string message = buildMessage(Mathf.Abs(change));
            if (!string.IsNullOrEmpty(extraLine))
                message = string.IsNullOrEmpty(message) ? extraLine : $"{message}\n{extraLine}";

            // 2026-12-21 한승범 | result: 선택지 이벤트면 고른 선택지의 결과 (EventData.Result 가 아님)
            var info = new RandomEventInfo(data.Id, node.Floor, title, data.Body, message, result, change);

            Present(info, map.CompleteCurrent, legacyHpChange: isHpChange ? change : 0);
        }

        /// <summary>
        /// 2026-12-21 한승범 | 결과 글을 보여 주고, 닫히면 done 을 부른다. 먼저 되는 쪽으로 보낸다.
        /// 1) UI 가 RandomEventRequested 를 구독함 → UI (제목·글 전부)
        /// 2) 내 이벤트 창을 쓸 수 있음 (useOwnEventScreen 켬 + 씬에서 켜져 있음) → 내 이벤트 창
        /// 3) UI 가 예전 RandomResultRequested 를 구독함 → UI (체력 변화량만. legacyHpChange 가 null 이면 건너뜀)
        /// 4) 아무것도 없음 → 콘솔에만 찍고 바로 진행 (멈추지 않게)
        /// BuildScene 처럼 EventCanvas 가 꺼져 있는 씬에서 창이 안 보여 게임이 멈추던 문제(12/21) 대응
        /// </summary>
        private void Present(RandomEventInfo info, System.Action done, int? legacyHpChange = null)
        {
            if (RandomEventRequested != null)
            {
                RandomEventRequested(info, done);
                return;
            }

            if (useOwnEventScreen && OwnScreenUsable)
            {
                ShowRandomResult(info.Title, info.Message, done);
                return;
            }

            if (legacyHpChange.HasValue && RandomResultRequested != null)
            {
                RandomResultRequested(legacyHpChange.Value, done);
                return;
            }

            Debug.Log($"{info.Title}: {info.Message}", this);
            done();
        }

        /// <summary>내 이벤트 창이 씬에서 켜져 있어 실제로 보이는지</summary>
        private bool OwnScreenUsable => eventScreen != null && eventScreen.isActiveAndEnabled;

        /// <summary>2026-12-21 한승범 | 대가로 체력을 낸다 (이벤트로는 죽지 않게 최소 1 남김)</summary>
        private void PayHpCost(int hpCost)
        {
            int cost = Mathf.Min(hpCost, player.CurrentHp - 1);
            if (cost > 0) player.TakeDamage(cost);
        }

        // 2026-12-21 한승범 | 창이 닫힌 뒤 할 일 (없으면 다음 층 열기)
        private System.Action afterEventClosed;

        private void ShowRandomResult(string title, string message, System.Action done = null)
        {
            if (!OwnScreenUsable)
            {
                // 화면이 없거나 꺼져 있으면 콘솔에만 찍고 넘어간다
                Debug.Log($"{title}: {message}");
                (done ?? map.CompleteCurrent)();
                return;
            }

            afterEventClosed = done;

            // 지도는 켜 둔 채 위에 화면을 띄운다 (Select에서 칸이 잠겨 있어 지도는 눌리지 않음)
            eventScreen.Open(title, message);
        }

        // 2026-12-18 한승범 | 골드 (BattleDemo 의 RunGold 지갑 사용)
        private RunGold Wallet()
        {
            var gold = battle != null ? battle.Gold : null;
            if (gold == null) Debug.LogWarning("[RunFlow] Battle(BattleDemo)이 연결되지 않아 골드 이벤트를 '변화 없음'으로 처리합니다.", this);
            return gold;
        }

        /// <summary>골드를 준다. 실제로 준 양을 돌려준다</summary>
        private int GiveGold(int amount)
        {
            var gold = Wallet();
            if (gold == null || amount <= 0) return 0;
            gold.Deposit(amount);
            return amount;
        }

        /// <summary>골드를 가진 만큼만 가져간다. 실제로 가져간 양을 돌려준다</summary>
        private int TakeGold(int amount)
        {
            var gold = Wallet();
            return gold == null ? 0 : gold.WithdrawUpTo(amount);
        }

        private void OnEventClosed()
        {
            var next = afterEventClosed ?? map.CompleteCurrent;
            afterEventClosed = null;
            next();
        }

        // ───────────── 아이템 지급 (ItemGain 이벤트) ─────────────

        private string GiveRandomItem(ItemTier tier, bool weaponOnly)
        {
            var dm = DataManager.Instance;
            var bag = PlayerBag.Instance;
            if (dm == null || bag == null)
            {
                Debug.LogWarning("[RunFlow] DataManager 또는 PlayerBag 이 없어 아이템 보상을 건너뜁니다.", this);
                return "(아이템 보상을 줄 수 없음)";
            }

            var pool = dm.GetItemsByTier(tier).FindAll(i => i != null &&
                (weaponOnly ? i.Data.category == ItemCategory.Weapon
                            : i.Data.category != ItemCategory.Consumable && i.Data.category != ItemCategory.Event));   // 2026-12-21 한승범 | 이벤트 아이템 제외
            // 해금하지 않은 아이템은 후보에서 제외
            pool.RemoveAll(i => !WeaponTiers.InSupply(i.Data) || !OZGL4.Growth.RunGrowth.CanAppear(i.Data.id));
            // 이미 가진 맥동 코어는 후보에서 제외
            pool.RemoveAll(i => ItemSupplyTable.CoreOwned(i.Data, bag.Inventory));
            if (pool.Count == 0) return "(줄 수 있는 아이템이 없음)";

            ItemData item = pool[Random.Range(0, pool.Count)];
            return bag.TryAddItem(item)
                ? $"'{item.Data.displayName}' 획득"
                : $"'{item.Data.displayName}' (가방에 자리가 없어 받지 못함)";
        }

        // ───────────── 전투가 끝났을 때 (BattleDemo의 UnityEvent에 연결) ─────────────

        /// <summary>BattleDemo의 Won 이벤트에 연결</summary>
        public void OnBattleWon()
        {

            // 2026-12-21 한승범 | 무한 모드: 최종 보스를 이기면 다음 회차 지도로
            if (RunMode.Endless && map.IsOnFinalBoss)
            {
                StartNextLoop();
                return;
            }

            if (map.IsFinalBossCleared)
            {
                Debug.Log("최종 보스 클리어 → 새 지도 만들고 타이틀로");
                EndRun();
                return;
            }

            // 지도를 먼저 켜야 MapView가 이벤트를 다시 구독한 상태에서 갱신을 받는다
            gameFlow.ShowMap();
            map.CompleteCurrent();
        }

        /// <summary>BattleDemo의 Lost 이벤트에 연결</summary>
        public void OnBattleLost()
        {
            Debug.Log("패배 → 새 지도 만들고 타이틀로");
            EndRun();
        }

        // ───────────── 무한 모드 (2026-12-21 한승범) ─────────────

        /// <summary>다음 회차: 회차 +1 → 지도 화면 → 새 15층 지도 (체력·가방·골드는 그대로)</summary>
        private void StartNextLoop()
        {
            RunMode.NextLoop();
            Debug.Log($"무한 모드 {RunMode.Loop}회차 시작 (적 체력 x{RunMode.EnemyScale:0.00}, 최고 기록 {RunMode.BestText})");

            // 지도를 먼저 켜야 MapView 가 새 지도를 받는다
            gameFlow.ShowMap();
            map.Generate(0);   // 0 = 랜덤 시드. 1층부터 다시 고를 수 있게 된다
        }

        // ───────────── 내부 ─────────────

        private void EndRun()
        {
            // 2026-12-21 한승범 | 무한 모드면 회차를 1로 (모드는 타이틀에서 다시 고를 때까지 유지)
            if (RunMode.Endless) Debug.Log($"무한 모드 종료: {RunMode.Loop}회차 (최고 기록 {RunMode.BestText})");
            RunMode.EndRun();

            afterEventClosed = null;

            // 다음 NewGame에서 새 지도가 바로 보이도록 미리 만들어 둔다
            map.Generate(0);   // 0 = 랜덤 시드
            gameFlow.ShowTitle();
        }

        private void OpenPlaceholder(string title)
        {
            if (placeholder == null)
            {
                // 임시 화면이 없으면 그냥 통과
                map.CompleteCurrent();
                return;
            }

            mapRoot.SetActive(false);
            placeholder.Open(title, canFail: false);
        }

        private void OnPlaceholderFinished(bool success)
        {
            mapRoot.SetActive(true);
            map.CompleteCurrent();
        }
    }
}
