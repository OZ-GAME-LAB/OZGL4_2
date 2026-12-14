using System.Collections.Generic;
using Unity.VisualScripting;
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

        [Header("휴식")]
        [Tooltip("최대 체력 대비 회복 비율 (0.3 = 30%)")]
        [SerializeField, Range(0f, 1f)] private float restHealRatio = 0.3f;

        [Header("랜덤 칸")]
        [Tooltip("랜덤 칸이 전투가 될 확률 (0.5 = 50%)")]
        [SerializeField, Range(0f, 1f)] private float randomBattleChance = 0.5f;

        [Tooltip("랜덤 칸 전투의 보상 배율 (1.3 = 30% 추가)")]
        [SerializeField, Min(1f)] private float randomBattleRewardMultiplier = 1.3f;

        [Tooltip("랜덤 칸에 들어갔을 때 보이는 화면")]
        [SerializeField] private RandomEventScreen eventScreen;

        [Tooltip("전투가 나왔을 때 보여 줄 이벤트 (선택지 효과 = Battle)")]
        [SerializeField] private EventData ambushEvent;

        [Tooltip("전투가 아닐 때 나올 이벤트 목록. 한 회차 안에서는 다 나올 때까지 겹치지 않는다")]
        [SerializeField] private List<EventData> events = new List<EventData>();

        [Header("아직 없는 화면 (상점)")]
        [SerializeField] private PlaceholderScreen placeholder;

        /// <summary>
        /// 지금 전투의 보상 배율. 일반 전투 = 1, 랜덤 칸에서 나온 전투 = 1.3.
        /// 다음 전투가 시작될 때까지 유지되므로, 보상을 주는 쪽이 전투 후에 읽어서 곱하면 된다.
        /// </summary>
        public float RewardMultiplier { get; private set; } = 1f;

        /// <summary>지금 전투가 랜덤 칸에서 나온 전투인지</summary>
        public bool IsRandomBattle { get; private set; }

        // 이번 회차에서 아직 안 나온 이벤트
        private readonly List<EventData> eventPool = new List<EventData>();

        private void OnEnable()
        {
            map.NodeEntered += OnNodeEntered;
            if (placeholder != null) placeholder.Finished += OnPlaceholderFinished;
            if (eventScreen != null)
            {
                eventScreen.ChoiceSelected += OnEventChoice;
                eventScreen.Closed += OnEventClosed;
            }
        }

        private void OnDisable()
        {
            map.NodeEntered -= OnNodeEntered;
            if (placeholder != null) placeholder.Finished -= OnPlaceholderFinished;
            if (eventScreen != null)
            {
                eventScreen.ChoiceSelected -= OnEventChoice;
                eventScreen.Closed -= OnEventClosed;
            }
        }

        // ───────────── 칸에 들어갔을 때 ─────────────

        private void OnNodeEntered(MapNode node)
        {
            switch (node.Type)
            {
                case NodeType.Fight:
                case NodeType.MidBoss:
                case NodeType.FinalBoss:
                    StartBattle(isRandom: false);
                    break;

                case NodeType.Rest:
                    Rest(node);
                    break;

                case NodeType.Random:
                    ResolveRandom(node);
                    break;

                case NodeType.Shop:
                    OpenPlaceholder($"{node.Floor}층 상점");
                    break;
            }
        }

        private void StartBattle(bool isRandom)
        {
            IsRandomBattle = isRandom;
            RewardMultiplier = isRandom ? randomBattleRewardMultiplier : 1f;

            // 지도 끄기·전투 켜기·BattleDemo.Begin()은 GameFlow가 한다
            gameFlow.ShowBattle();
        }

        private void Rest(MapNode node)
        {
            int amount = Mathf.RoundToInt(player.MaxHp * restHealRatio);
            player.Heal(amount);
            Debug.Log($"{node.Floor}층 휴식: HP +{amount} (최대 체력의 {restHealRatio:P0})");
            map.CompleteCurrent();
        }

        // ───────────── 랜덤 칸 ─────────────

        private void ResolveRandom(MapNode node)
        {
            // 들어가는 순간 정한다 → 같은 지도라도 들어가 봐야 무엇인지 안다
            bool isBattle = Random.value < randomBattleChance;
            EventData data = isBattle ? ambushEvent : PickEvent();

            Debug.Log($"{node.Floor}층 랜덤: {(isBattle ? "전투" : "이벤트")} ({(data != null ? data.name : "데이터 없음")})");

            if (eventScreen == null || data == null)
            {
                // 화면이나 데이터가 아직 없으면 결과만 바로 처리한다
                if (isBattle) StartBattle(isRandom: true);
                else OpenPlaceholder($"{node.Floor}층 랜덤 이벤트");
                return;
            }

            // 지도는 켜 둔 채 위에 화면을 띄운다 (Select에서 칸이 잠겨 있어 지도는 눌리지 않음)
            eventScreen.Open(data);
        }

        private EventData PickEvent()
        {
            if (eventPool.Count == 0)
            {
                foreach (var e in events)
                    if (e != null) eventPool.Add(e);
                if (eventPool.Count == 0) return null;
            }

            int index = Random.Range(0, eventPool.Count);
            EventData picked = eventPool[index];
            eventPool.RemoveAt(index);
            return picked;
        }

        private void OnEventChoice(EventChoice choice)
        {
            int value = 0;

            switch (choice.Effect)
            {
                case EventEffect.Battle:
                    eventScreen.Hide();
                    StartBattle(isRandom: true);
                    return;

                case EventEffect.Heal:
                    value = choice.Amount;
                    player.Heal(value);
                    break;

                case EventEffect.HealPercent:
                    value = Mathf.RoundToInt(player.MaxHp * choice.Amount / 100f);
                    player.Heal(value);
                    break;

                case EventEffect.Damage:
                    // 이벤트로는 죽지 않게 최소 1은 남긴다
                    value = Mathf.Min(choice.Amount, player.CurrentHp - 1);
                    if (value > 0) player.TakeDamage(value);
                    else value = 0;
                    break;
            }

            eventScreen.ShowResult(ResultText(choice, value));
        }

        private static string ResultText(EventChoice choice, int value)
        {
            if (!string.IsNullOrEmpty(choice.ResultText))
                return choice.ResultText.Replace("{amount}", value.ToString());

            switch (choice.Effect)
            {
                case EventEffect.Heal:
                case EventEffect.HealPercent:
                    return $"체력을 {value} 회복했다.";
                case EventEffect.Damage:
                    return $"체력을 {value} 잃었다.";
                default:
                    return "아무 일도 일어나지 않았다.";
            }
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
            eventPool.Clear();   // 새 회차는 이벤트를 처음부터 다시 뽑는다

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
