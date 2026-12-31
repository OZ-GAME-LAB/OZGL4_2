using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    // 전리품, 거래, 마력 부여, 가방에서 쓰는 공용 카드의 위치와 하단 문구.
    [ExecuteAlways, DefaultExecutionOrder(10)]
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
            int price = -1, bool warning = false, bool beside = false, int bowCells = -1, RectTransform bowGrid = null,
            BagInventory bag = null, InventoryLibrary library = null, (int gold,string reason)? trade = null)
        {
            var item = BattleItemTip.Resolve(entry);
            if (item == null || !anchor) { Hide(); return; }
            owner = root;
            follow = anchor;
            bowArea = bowGrid;
            besideItem = beside;
            panel.gameObject.SetActive(true);
            panel.SetAsLastSibling();
            if(context=="주운 장비" && anchor.GetComponentInParent<RoadView>() is { } road && !road.CanPull)
                context="최대 마나 한도";
            Populate(entry,item,context,price,warning,bowCells,bag,library,trade);
            if (!surface) surface = root.tooltipLayer.GetComponentInParent<Canvas>();
            PositionCard();
        }

        void Populate(BagEntry entry,BagItem item,string context,int price,bool warning,int bowCells=-1,
            BagInventory bag=null,InventoryLibrary library=null,(int gold,string reason)? trade=null)
        {
            card.Inspect(entry,item,owner?owner.ItemStyle:ItemTipStyle.C,context,price,warning,bowCells,bag,library,trade);
            panel.sizeDelta=card.rectTransform.rect.size;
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
            // 상세 보기를 전환할 때도 프레임과 위치 계산에 같은 크기를 쓴다.
            if(panel.sizeDelta!=card.rectTransform.rect.size)panel.sizeDelta=card.rectTransform.rect.size;
            var bounds=((RectTransform)panel.parent).rect;
            float room=besideItem?bounds.height-706:bounds.height-24;
            float fit=Mathf.Clamp01(Mathf.Min((bounds.width-24)/panel.rect.width,room/panel.rect.height));
            panel.localScale=new Vector3(fit,fit,1);
            if (bowArea)
            {
                // 활의 방향과 마우스 위치에 관계없이 가방 칸과 숫자를 가리지 않는다.
                var canvasRect = (RectTransform)panel.parent;
                var edge = canvasRect.InverseTransformPoint(bowArea.TransformPoint(bowArea.rect.max));
                var center = canvasRect.InverseTransformPoint(follow.TransformPoint(follow.rect.center));
                var radius = panel.rect.size * (.5f*fit);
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
            var half = panel.rect.size * (.5f*fit);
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
