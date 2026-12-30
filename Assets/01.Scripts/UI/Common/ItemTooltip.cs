using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    // 전리품, 거래, 마력 부여, 가방에서 쓰는 공용 카드의 위치와 하단 문구.
    [ExecuteAlways]
    public sealed class ItemTooltip : MonoBehaviour
    {
        public RectTransform panel;
        [SerializeField] BattleItemTip card;
        public TMP_Text title => card.Title;
        public TMP_Text body => card.Rule;
        public Image icon => card.Icon;

        RectTransform follow, bowArea;
        bool besideItem;
        UiRoot owner;
        Canvas surface;

        public void Hide()
        {
            follow = bowArea = null;
            owner = null;
            panel.gameObject.SetActive(false);
        }

        internal void InspectItem(UiRoot root, BagEntry entry, string context, RectTransform anchor,
            int price = -1, bool warning = false, bool beside = false, int bowCells = -1, RectTransform bowGrid = null)
        {
            var item = BattleItemTip.Resolve(entry);
            if (item == null || !anchor) { Hide(); return; }
            owner = root;
            follow = anchor;
            bowArea = bowGrid;
            besideItem = beside;
            panel.gameObject.SetActive(true);
            panel.SetAsLastSibling();
            Populate(entry,item,context,price,warning,bowCells);
            if (!surface) surface = root.tooltipLayer.GetComponentInParent<Canvas>();
            PositionCard();
        }

        void Populate(BagEntry entry,BagItem item,string context,int price,bool warning,int bowCells = -1)
        {
            var data = item.Record;
            int mana = ItemLinks.CanUse(data) && !item.Awakened &&
                data.Effect is not (EffectKey.PulseCore or EffectKey.BladeWheel or EffectKey.RemedyPouch)
                ? data.manaCost : -1;
            card.Begin(entry,item,mana,beforeBattle:true);
            if (item.Awakened)
            {
                card.Row("마나 1 / 2 / 3 사용", $"피해 {InventoryActions.AttackPower(item,1)} / {InventoryActions.AttackPower(item,2)} / {InventoryActions.AttackPower(item,3)}");
            }
            else if (data.Effect == EffectKey.Gate) card.PassageRules();
            else if (ItemText.HasRoll(data.id))
                card.Row(data.id==11034?"피해 범위":"첫 타 피해",ItemText.DamageRange(data,item.Enhancement));
            else if (bowCells >= 0 && data.Effect == EffectKey.WindBow)
                card.Row($"빈칸 {bowCells}개 반영", $"피해 {InventoryActions.BaseAmount(item) + bowCells}  (+{bowCells})");
            else if (ItemLinks.Direct(item))
                card.Row(data.Effect == EffectKey.Pierce ? "방어 무시 피해" : "기본 피해", InventoryActions.BaseAmount(item).ToString());
            else if (data.Effect is EffectKey.Block or EffectKey.Crescent)
                card.Row("기본 방어도", InventoryActions.BaseAmount(item).ToString());
            int count = 0;
            foreach (var cell in item.OccupiedCells()) count++;
            string shape = ItemText.ShowTier(data) ? $"{ItemText.Tier(data)}  ·  {count}칸" : $"{count}칸";
            if (price >= 0)
                card.End($"{context}  ·  {shape}", $"{price} G", warning);
            else card.End(context, shape, warning);
            panel.sizeDelta = card.rectTransform.rect.size;
        }

#if UNITY_EDITOR
        // 관리 씬 예시만 공용 카드에 표시
        [SerializeField, HideInInspector] InventoryLibrary sampleLibrary;
        [SerializeField, HideInInspector] ItemData sampleItem;

        void OnEnable()
        {
            if (Application.IsPlaying(gameObject) || !sampleLibrary || !sampleItem || !card) return;
            var item = new BagItem(0,sampleItem,Vector2Int.zero);
            Populate(sampleLibrary.Present(item,true),item,"가방",-1,false);
        }
#endif

        void PositionCard()
        {
            if (bowArea)
            {
                // 활의 방향과 마우스 위치에 관계없이 가방 칸과 숫자를 가리지 않는다.
                var canvasRect = (RectTransform)panel.parent;
                var edge = canvasRect.InverseTransformPoint(bowArea.TransformPoint(bowArea.rect.max));
                var center = canvasRect.InverseTransformPoint(follow.TransformPoint(follow.rect.center));
                var radius = panel.rect.size * .5f;
                var limits = canvasRect.rect;
                panel.localPosition = new Vector2(
                    Mathf.Min(edge.x + 36 + radius.x, limits.xMax - radius.x - 12),
                    Mathf.Clamp(center.y, limits.yMin + radius.y + 12, limits.yMax - radius.y - 12));
                return;
            }
            if (!besideItem)
            {
                BattleItemTip.PlaceByPointer(panel, surface, follow);
                return;
            }
            // 한 입만!에서는 장비 오른쪽 빈 공간을 써서 위의 안내와 아래의 보상을 비워 둔다.
            var area = (RectTransform)panel.parent;
            var middle = area.InverseTransformPoint(follow.TransformPoint(follow.rect.center));
            var half = panel.rect.size * .5f;
            panel.localPosition = new Vector2(area.rect.xMax - 72 - half.x,
                Mathf.Clamp(middle.y, area.rect.yMin + 486 + half.y, area.rect.yMax - 220 - half.y));
        }

        void LateUpdate()
        {
#if UNITY_EDITOR
            if (!Application.IsPlaying(gameObject)) return;
#endif
            if (!owner || !follow || !follow.gameObject.activeInHierarchy || owner.Dragging || owner.HasModal)
            {
                Hide();
                return;
            }
            PositionCard();
        }
    }
}
