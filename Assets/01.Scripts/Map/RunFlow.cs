using UnityEngine;

namespace Dungeon
{
    /// <summary>
    /// 지도 ↔ 칸(전투·휴식·상점·랜덤) 전환 관리. 같은 씬 안에서 지도 프리팹을 숨기고 보인다.
    /// 지금은 모든 칸을 PlaceholderScreen으로 대신한다.
    /// </summary>
    public class RunFlow : MonoBehaviour
    {
        [SerializeField] private MapController map;

        [Tooltip("지도 화면 루트 (MapView가 붙은 쪽). MapController는 이 아래에 두지 말 것")]
        [SerializeField] private GameObject mapRoot;

        [SerializeField] private PlaceholderScreen placeholder;

        private void OnEnable()
        {
            map.NodeEntered += OnNodeEntered;
            placeholder.Finished += OnNodeFinished;
        }

        private void OnDisable()
        {
            map.NodeEntered -= OnNodeEntered;
            placeholder.Finished -= OnNodeFinished;
        }

        private void OnNodeEntered(MapNode node)
        {
            mapRoot.SetActive(false);

            switch (node.Type)
            {
                case NodeType.Fight:
                    placeholder.Open($"{node.Floor}층 전투", canFail: true); break;
                case NodeType.MidBoss:
                    placeholder.Open($"{node.Floor}층 중간 보스전", canFail: true); break;
                case NodeType.FinalBoss:
                    placeholder.Open($"{node.Floor}층 최종 보스전", canFail: true); break;
                case NodeType.Rest:
                    placeholder.Open($"{node.Floor}층 휴식", canFail: false); break;
                case NodeType.Shop:
                    placeholder.Open($"{node.Floor}층 상점", canFail: false); break;
                case NodeType.Random:
                    placeholder.Open($"{node.Floor}층 랜덤 이벤트", canFail: false); break;
            }
        }

        private void OnNodeFinished(bool success)
        {
            if (!success)
            {
                Debug.Log("패배 → 새 회차 시작");
                StartNewRun();
                return;
            }

            if (map.IsFinalBossCleared)
            {
                Debug.Log("최종 보스 클리어 → 새 회차 시작");
                StartNewRun();
                return;
            }

            // 지도를 먼저 켜야 MapView가 이벤트를 다시 구독한 상태에서 갱신을 받는다
            mapRoot.SetActive(true);
            map.CompleteCurrent();
        }

        private void StartNewRun()
        {
            mapRoot.SetActive(true);
            map.Generate(0);   // 0 = 랜덤 시드
        }
    }
}
