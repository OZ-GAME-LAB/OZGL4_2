using System;
using UnityEngine;
using UnityEngine.UI;

namespace Dungeon
{
    /// <summary>
    /// 지도에 직접 배치하는 칸 자리. 층(floor)과 길(lane)만 지정해 두면
    /// MapView가 매 판 칸 종류 아이콘과 선택 가능 여부를 채워 넣는다.
    /// 보스 층(7, 15층)은 lane 1 자리 하나만 두면 된다.
    /// </summary>
    [RequireComponent(typeof(Button))]
    public class MapSlot : MonoBehaviour
    {
        [SerializeField] private int floor = 1;

        [Tooltip("0 = 왼쪽(아래), 1 = 가운데, 2 = 오른쪽(위). 보스 층은 1")]
        [SerializeField] private int lane = 0;

        [Tooltip("칸 종류 아이콘을 표시할 Image. 비우면 버튼의 Image를 사용")]
        [SerializeField] private Image icon;

        [Tooltip("(선택) 지나온 칸에 켜질 표시")]
        [SerializeField] private GameObject visitedMark;

        public int Floor => floor;
        public int Lane => lane;
        public MapNode Node { get; private set; }

        public event Action<MapSlot> Clicked;

        private Button button;

        private void Awake() => Init();

        // MapView가 이 칸의 Awake보다 먼저 호출할 수 있어서 필요할 때 초기화한다
        private void Init()
        {
            if (button != null) return;
            button = GetComponent<Button>();
            if (icon == null) icon = button.image;
            button.onClick.AddListener(() => Clicked?.Invoke(this));
        }

        /// <summary>이번 판 지도의 칸을 연결. node가 null이면 이 자리는 숨긴다.</summary>
        public void Bind(MapNode node, Sprite sprite)
        {
            Init();
            Node = node;
            gameObject.SetActive(node != null);
            if (node != null && sprite != null) icon.sprite = sprite;
        }

        public void SetSelectable(bool selectable)
        {
            if (Node == null) return;
            Init();
            button.interactable = selectable;
            if (visitedMark != null) visitedMark.SetActive(Node.Visited);
        }

        // 인스펙터에서 층·길을 바꾸면 오브젝트 이름이 자동으로 바뀐다 (Slot_층_길)
        private void OnValidate()
        {
            if (!gameObject.scene.IsValid()) return;   // 프리팹 에셋 원본은 이름을 바꾸지 않음
            gameObject.name = $"Slot_{floor:00}_{lane}";
        }
    }
}
