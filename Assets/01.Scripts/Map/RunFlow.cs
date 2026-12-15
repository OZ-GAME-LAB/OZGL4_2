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

        [Tooltip("지도 화면 루트 (MapView가 붙은 쪽). 랜덤·상점 임시 화면을 띄울 때만 숨긴다")]
        [SerializeField] private GameObject mapRoot;

        [Header("팀 연동")]
        [SerializeField] private GameFlow gameFlow;
        [SerializeField] private PlayerStatus player;

        [Header("휴식")]
        [SerializeField, Min(0)] private int restHeal = 30;

        [Header("아직 없는 화면 (랜덤·상점)")]
        [SerializeField] private PlaceholderScreen placeholder;

        private void OnEnable()
        {
            map.NodeEntered += OnNodeEntered;
            if (placeholder != null) placeholder.Finished += OnPlaceholderFinished;
        }

        private void OnDisable()
        {
            map.NodeEntered -= OnNodeEntered;
            if (placeholder != null) placeholder.Finished -= OnPlaceholderFinished;
        }

        // ───────────── 칸에 들어갔을 때 ─────────────

        private void OnNodeEntered(MapNode node)
        {
            switch (node.Type)
            {
                case NodeType.Fight:
                case NodeType.MidBoss:
                case NodeType.FinalBoss:
                    // 지도 끄기·전투 켜기·BattleDemo.Begin()은 GameFlow가 한다
                    gameFlow.ShowBattle();
                    break;

                case NodeType.Rest:
                    player.Heal(restHeal);
                    Debug.Log($"{node.Floor}층 휴식: HP +{restHeal}");
                    map.CompleteCurrent();
                    break;

                case NodeType.Random:
                    OpenPlaceholder($"{node.Floor}층 랜덤 이벤트");
                    break;

                case NodeType.Shop:
                    OpenPlaceholder($"{node.Floor}층 상점");
                    break;
            }
        }

        // ───────────── 전투가 끝났을 때 (BattleDemo의 UnityEvent에 연결) ─────────────

        /// <summary>BattleDemo의 Won 이벤트에 연결</summary>
        public void OnBattleWon()
        {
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