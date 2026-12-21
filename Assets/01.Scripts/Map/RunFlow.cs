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

        // 2026-12-18 한승범 | UI 쪽 결과 화면은 체력 숫자만 보여 줘서 이벤트 글이 안 보임 → 기본은 내 이벤트 창으로 보여 준다
        [Tooltip("켜면 랜덤 칸 결과(제목·글)를 Event Screen 으로 보여 준다 (UI 레이아웃 예시용).\n" +
                 "끄면 UI(RunSession)가 연결돼 있을 때 체력 변화량만 RandomResultRequested 로 보낸다")]
        [SerializeField] private bool useOwnEventScreen = true;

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

        // 12/18 신영준 추가 · 플레이어를 실행 중에 생성하므로 생성하는 쪽(PlayerSpawner)이 Awake 전에 넘김
        public void InitPlayer(PlayerStatus playerStatus)
        {
            player = playerStatus;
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

        private void OnNodeEntered(MapNode node)
        {
            switch (node.Type)
            {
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
                    ResolveRandom(node);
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
        private void StartBattle(MapNode node, bool isRandom)
        {
            IsRandomBattle = isRandom;
            RewardMultiplier = isRandom ? randomBattleRewardMultiplier : 1f;

            // 지도 끄기·전투 켜기·BattleDemo.Begin(node)은 GameFlow가 한다
            gameFlow.ShowBattle(node);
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

            Debug.Log($"{node.Floor}층 랜덤: {data.name} ({data.Result})");

            int before = player.CurrentHp;

            switch (data.Result)
            {
                case EventResult.Battle:
                    // 화면 없이 바로 전투
                    StartBattle(node, isRandom: true);
                    return;

                case EventResult.Heal:
                    player.Heal(data.Amount);
                    ShowEventResult(node, data, player.CurrentHp - before);   // +회복량
                    return;

                case EventResult.Damage:
                    // 랜덤 칸으로는 죽지 않게 최소 1은 남긴다
                    int damage = Mathf.Min(data.Amount, player.CurrentHp - 1);
                    if (damage > 0) player.TakeDamage(damage);
                    ShowEventResult(node, data, player.CurrentHp - before);   // -피해량
                    return;

                // 2026-12-18 한승범 | 자잘한 이벤트
                case EventResult.Nothing:
                    ShowEventResult(node, data, 0, isHpChange: false);
                    return;

                case EventResult.GoldGain:
                    ShowEventResult(node, data, GiveGold(data.Amount), isHpChange: false);
                    return;

                case EventResult.GoldLoss:
                    ShowEventResult(node, data, -TakeGold(data.Amount), isHpChange: false);
                    return;
            }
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

        /// <summary>결과를 이벤트 창(기본) 또는 UI(전찬우 RunSession)로 보여 준다</summary>
        private void ShowEventResult(MapNode node, EventData data, int change, bool isHpChange = true)
        {
            // 2026-12-16 전찬우 | 실제 회복·피해량 표시 (UI 화면이 연결돼 있으면 그쪽으로)
            // 2026-12-18 한승범 | useOwnEventScreen 을 끈 경우, 체력 변화 이벤트만 UI 로 보낸다
            if (!useOwnEventScreen && isHpChange && RandomResultRequested != null)
            {
                RandomResultRequested(change, map.CompleteCurrent);
                return;
            }

            string title = string.IsNullOrEmpty(data.Title) ? $"{node.Floor}층 이벤트" : data.Title;
            ShowRandomResult(title, data.BuildMessage(Mathf.Abs(change)));
        }

        private void ShowRandomResult(string title, string message)
        {
            if (eventScreen == null)
            {
                // 화면이 아직 없으면 콘솔에만 찍고 넘어간다
                Debug.Log($"{title}: {message}");
                map.CompleteCurrent();
                return;
            }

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
            map.CompleteCurrent();
        }

        // ───────────── 전투가 끝났을 때 (BattleDemo의 UnityEvent에 연결) ─────────────

        /// <summary>BattleDemo의 Won 이벤트에 연결</summary>
        public void OnBattleWon()
        {
            // RewardMultiplier는 다음 전투가 시작될 때까지 유지된다 → 보상 화면에서 읽어 쓰면 된다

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

        // ───────────── 내부 ─────────────

        private void EndRun()
        {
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