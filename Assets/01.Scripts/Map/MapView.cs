using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Dungeon
{
    /// <summary>
    /// 직접 배치한 MapSlot들에 지도 데이터를 입힌다.
    /// - 칸 위치: 씬/프리팹에서 직접 배치 (자식에 있는 MapSlot을 자동으로 찾음)
    /// - 칸 종류: 종류별 아이콘 스프라이트로 표시
    /// - 연결선: 매 판 바뀌므로 칸 위치를 읽어 코드가 그린다
    /// </summary>
    public class MapView : MonoBehaviour
    {
        [SerializeField] private MapController controller;

        [Header("칸 종류별 아이콘 / UI 담당님께서 참고하시고 해당 오브젝트 안에 넣으시면 됩니다")] 
        [SerializeField] private Sprite fightIcon; //전투
        [SerializeField] private Sprite randomIcon;  // 랜덤
        [SerializeField] private Sprite restIcon;  //휴식
        [SerializeField] private Sprite shopIcon; //상점
        [SerializeField] private Sprite midBossIcon; //중간보스 
        [SerializeField] private Sprite finalBossIcon; //마지막 보스

        [Header("연결선 / UI 담당님께서 참고하시고 해당 오브젝트 안에 넣으시면 됩니다")]
        [Tooltip("선이 생성될 RectTransform. Hierarchy에서 칸들보다 위에 두면 선이 칸 뒤에 깔린다")]
        [SerializeField] private RectTransform linesRoot;
        [Tooltip("(선택) 선 이미지. 비우면 단색")]
        [SerializeField] private Sprite lineSprite;
        [SerializeField] private float lineWidth = 4f;
        [SerializeField] private Color lineColor = new Color(0.35f, 0.35f, 0.35f, 1f);

        private readonly Dictionary<(int floor, int lane), MapSlot> slots = new Dictionary<(int, int), MapSlot>();

        private void Awake()
        {
            foreach (var slot in GetComponentsInChildren<MapSlot>(true))
            {
                var key = (slot.Floor, slot.Lane);
                if (slots.ContainsKey(key))
                {
                    Debug.LogWarning($"[MapView] 같은 자리 칸이 두 개 있음: {slot.name}", slot);
                    continue;
                }
                slots.Add(key, slot);
                slot.Clicked += OnSlotClicked;
            }
        }

        private void OnEnable()
        {
            controller.MapGenerated += Apply;
            controller.AvailableChanged += Refresh;

            // 숨겨져 있던 동안 새 지도가 만들어졌을 수 있으므로 다시 입힌다
            if (controller.Data != null)
            {
                Apply(controller.Data);
                Refresh(controller.Available);
            }
        }

        private void OnDisable()
        {
            controller.MapGenerated -= Apply;
            controller.AvailableChanged -= Refresh;
        }

        private void Apply(MapData data)
        {
            foreach (var slot in slots.Values) slot.Bind(null, null);

            foreach (var floor in data.Floors)
            {
                foreach (var node in floor)
                {
                    if (slots.TryGetValue((node.Floor, node.Lane), out var slot))
                        slot.Bind(node, IconOf(node.Type));
                    else
                        Debug.LogWarning($"[MapView] 배치되지 않은 자리: {node.Floor}층 길 {node.Lane}");
                }
            }

            DrawLines(data);
        }

        private void Refresh(IReadOnlyList<MapNode> available)
        {
            foreach (var slot in slots.Values)
            {
                if (slot.Node == null) continue;
                bool canSelect = false;
                for (int i = 0; i < available.Count; i++)
                    if (available[i] == slot.Node) { canSelect = true; break; }
                slot.SetSelectable(canSelect);
            }
        }

        private void OnSlotClicked(MapSlot slot)
        {
            if (slot.Node != null) controller.Select(slot.Node);
        }

        // ---------------- 연결선 ----------------

        private void DrawLines(MapData data)
        {
            if (linesRoot == null) return;

            for (int i = linesRoot.childCount - 1; i >= 0; i--)
                Destroy(linesRoot.GetChild(i).gameObject);

            foreach (var floor in data.Floors)
                foreach (var node in floor)
                    foreach (var next in node.Next)
                        if (slots.TryGetValue((node.Floor, node.Lane), out var a) &&
                            slots.TryGetValue((next.Floor, next.Lane), out var b))
                            CreateLine(PositionInLines(a), PositionInLines(b));
        }

        // 칸이 어느 부모 아래에 있든 linesRoot 기준 좌표로 바꾼다
        private Vector2 PositionInLines(MapSlot slot)
        {
            return linesRoot.InverseTransformPoint(slot.transform.position);
        }

        private void CreateLine(Vector2 from, Vector2 to)
        {
            var go = new GameObject("Line", typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)go.transform;
            rt.SetParent(linesRoot, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);

            Vector2 dir = to - from;
            rt.sizeDelta = new Vector2(dir.magnitude, lineWidth);
            rt.localPosition = (from + to) * 0.5f;
            rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);

            var image = go.GetComponent<Image>();
            image.sprite = lineSprite;
            image.color = lineColor;
            image.raycastTarget = false;   // 선이 칸 클릭을 가로채지 않게
        }

        private Sprite IconOf(NodeType type)
        {
            switch (type)
            {
                case NodeType.Fight: return fightIcon;
                case NodeType.Random: return randomIcon;
                case NodeType.Rest: return restIcon;
                case NodeType.Shop: return shopIcon;
                case NodeType.MidBoss: return midBossIcon;
                case NodeType.FinalBoss: return finalBossIcon;
                default: return null;
            }
        }
    }
}
