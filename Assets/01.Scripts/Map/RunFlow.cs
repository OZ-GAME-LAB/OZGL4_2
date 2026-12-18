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
        private enum RandomOutcome { Heal, Damage, Battle }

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

        [Header("랜덤 칸 - 결과")]
        [SerializeField, Min(0)] private int randomHealAmount = 15;
        [SerializeField, Min(0)] private int randomDamageAmount = 15;

        [Tooltip("랜덤 칸 전투의 보상 배율 (1.3 = 30% 추가)")]
        [SerializeField, Min(1f)] private float randomBattleRewardMultiplier = 1.3f;

        [Header("랜덤 칸 - 비율 (회복 : 피해 : 전투)")]
        [SerializeField, Min(0f)] private float healWeight = 1f;
        [SerializeField, Min(0f)] private float damageWeight = 1f;
        [SerializeField, Min(0f)] private float battleWeight = 1f;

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


        //이하 코드에서, 간단하게 글자로 넣어놓음 
       
        private void ResolveRandom(MapNode node)
        {
            // 들어가는 순간 정한다 → 같은 지도라도 들어가 봐야 무엇인지 안다
            RandomOutcome outcome = RollRandomOutcome();
            Debug.Log($"{node.Floor}층 랜덤: {outcome}");

            string title = $"{node.Floor}층 랜덤 이벤트";
            int before = player.CurrentHp;

            switch (outcome)
            {
                case RandomOutcome.Battle:
                    // 화면 없이 바로 전투
                    StartBattle(node, isRandom: true);
                    return;

                case RandomOutcome.Heal:
                    player.Heal(randomHealAmount);
                    int healed = player.CurrentHp - before;
                    // 2026-12-16 전찬우 | 실제 회복량 표시
                    if (RandomResultRequested != null)
                    {
                        RandomResultRequested(healed, map.CompleteCurrent);
                        return;
                    }
                    ShowRandomResult(title, healed > 0
                        ? $" Health {healed} Up."  //임시로 해당 코드에서 설명 및 기획 변경
                        : "already Health Full.");
                    return;

                case RandomOutcome.Damage:
                    // 랜덤 칸으로는 죽지 않게 최소 1은 남긴다
                    int damage = Mathf.Min(randomDamageAmount, player.CurrentHp - 1);
                    if (damage > 0) player.TakeDamage(damage);
                    int lost = before - player.CurrentHp;
                    // 2026-12-16 전찬우 | 실제 피해량 표시
                    if (RandomResultRequested != null)
                    {
                        RandomResultRequested(-lost, map.CompleteCurrent);
                        return;
                    }
                    ShowRandomResult(title, lost > 0
                        ? $"Health {lost} Down." //임시로 해당 코드에서 설명 및 기획 변경
                        : "Nothnig.");
                    return;
            }
        }

        /// <summary>회복 : 피해 : 전투 비율대로 하나를 뽑는다 (기본 1:1:1)</summary>
        private RandomOutcome RollRandomOutcome()
        {
            float total = healWeight + damageWeight + battleWeight;
            if (total <= 0f) return RandomOutcome.Battle;

            float roll = Random.value * total;
            if (roll < healWeight) return RandomOutcome.Heal;
            roll -= healWeight;
            if (roll < damageWeight) return RandomOutcome.Damage;
            return RandomOutcome.Battle;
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