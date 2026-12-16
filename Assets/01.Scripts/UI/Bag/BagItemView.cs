using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;
namespace GameLab.UI
{
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class BagItemView : MonoBehaviour, IPointerEnterHandler,IPointerExitHandler,IBeginDragHandler,IDragHandler,IEndDragHandler,IScrollHandler
    {
        public Image icon,frame,highlight,badge,star;
        public Image[] outline;
        public bool Linked { get; private set; }
        public bool Hovering {get;private set;}
        public void Select(bool value,bool linked=false,bool hover=false){
            if(Linked!=linked || Hovering!=hover)highlight.SetVerticesDirty();
            Hovering=hover;
            Linked=linked;
            highlight.gameObject.SetActive(value);
            highlight.enabled=value;
        }
        public TMP_Text label,cost;
        public Button button;
        public BagEntry entry{get;private set;}
        public BagGrid owner{get;private set;}
        public void Bind(BagGrid grid,BagEntry data,float pitch){
            if(entry?.source!=data.source)turnOffset=turnSpeed=0;
            entry=data;owner=grid;
            frame.SetVerticesDirty();
            var iconBox=icon.rectTransform;
            iconBox.anchorMin=Vector2.zero;iconBox.anchorMax=Vector2.one;
            var labelBox=label.rectTransform;
            labelBox.anchorMin=Vector2.zero;labelBox.anchorMax=Vector2.right;
            labelBox.sizeDelta=new Vector2(-2,20);
            label.text=data.title;label.fontSize=pitch<52?11:14;
            badge.gameObject.SetActive(data.cost>=0);
            cost.text=data.cost.ToString();cost.fontSize=pitch<52?10:12;
            icon.sprite=data.icon;
            if(data.appearance!=null){
                InventoryLining.Bind(frame,data.trim,data.appearance.item.Data);
                foreach(var edgeImage in outline)edgeImage.enabled=false;
                BindIcon(data,pitch);
                return;
            }
            frame.sprite=data.trim;
            foreach(var edgeImage in outline)edgeImage.enabled=true;
            icon.material=null;
            label.gameObject.SetActive(true);
            badge.rectTransform.anchorMin=badge.rectTransform.anchorMax=Vector2.one;
            icon.preserveAspect=true;
            frame.type=data.cells==null && data.trim && data.trim.border!=Vector4.zero?Image.Type.Sliced:Image.Type.Simple;
            frame.pixelsPerUnitMultiplier=1;
            bool small=pitch<52, tiny=data.size==Vector2Int.one;
            float edge=small?15:18, offset=small?2:3;
            badge.rectTransform.sizeDelta=Vector2.one*edge;
            badge.rectTransform.anchoredPosition=new Vector2(-edge*.5f-offset,-edge*.5f-offset);
            float margin=tiny?(small?7:9):data.kind=="shield"?9:4;
            icon.rectTransform.offsetMin=new Vector2(margin+(tiny?0:1),small?15:20);
            icon.rectTransform.offsetMax=new Vector2(-margin-(small&&tiny?5:0),-margin);
            label.rectTransform.anchoredPosition=new Vector2(0,small?9:11);
            label.characterSpacing=small?-2:0;
            icon.rectTransform.localEulerAngles=new Vector3(0,0,data.tilt);
            star.gameObject.SetActive(data.kind=="blade"&&data.cells==null);
            if(data.kind=="blade")icon.rectTransform.offsetMax=new Vector2(-4,small?-15:-19);
            if(data.kind=="focus"){
                var t=icon.rectTransform;
                t.offsetMin=new Vector2(-3,9);t.offsetMax=new Vector2(-12,7);
                t.localEulerAngles=new Vector3(0,0,-47);
            }
            if(data.cells!=null&&data.cells.Length>0){
                Vector2Int c=data.cells[0];var cell=new Vector2(c.x,c.y)*pitch;
                UiWidget.Place(iconBox,new Rect(cell+new Vector2(5,3),new Vector2(pitch-14,pitch-20)));
                UiWidget.Place(labelBox,new Rect(cell+new Vector2(0,pitch-19),new Vector2(pitch-4,14)));
                label.fontSize=10;badge.gameObject.SetActive(false);
            }
            Select(false);
        }
        void BindIcon(BagEntry data,float pitch){
            frame.type=data.cells==null && data.trim.border!=Vector4.zero?Image.Type.Sliced:Image.Type.Simple;
            frame.pixelsPerUnitMultiplier=Mathf.Max(1, data.trim.border.x/Mathf.Min(12,pitch*.18f));
            InventoryRadiance.Apply(icon,data.effect);
            icon.preserveAspect=true;
            label.gameObject.SetActive(false);
            star.gameObject.SetActive(false);
            var art=data.appearance;
            var rect=icon.rectTransform;
            rect.anchorMin=rect.anchorMax=rect.pivot=Vector2.one*.5f;
            rect.sizeDelta=new Vector2(art.item.Data.width,art.item.Data.height)*pitch*art.scale;
            rect.localRotation=Quaternion.Euler(0,0,data.tilt);
            rect.anchoredPosition=rect.localRotation*(Vector3)(art.offset*pitch);
            badge.gameObject.SetActive(data.rank>0 || data.cost>=0);
            if(data.rank>0 || data.cost>=0){
                var start=data.cells==null?Vector2Int.zero:data.cells[0];
                float badgeWidth=Mathf.Min(23,pitch*.49f);
                badge.sprite=data.trim;
                badge.type=Image.Type.Sliced;
                badge.pixelsPerUnitMultiplier=Mathf.Max(1,data.trim.border.x/(badgeWidth*.20f));
                UiWidget.Place(badge.rectTransform,new Rect(start.x*pitch+1,start.y*pitch+1,badgeWidth,badgeWidth*.81f));
                cost.text="+"+data.rank;cost.fontSize=Mathf.Min(11,badgeWidth*.61f);
                cost.color=data.rank==1?new Color32(242,208,154,255):
                    data.rank==2?new Color32(156,223,255,255):new Color32(255,220,106,255);
                if(data.cost>=0){
                    cost.text=data.cost.ToString();
                    cost.color=new Color32(151,230,238,255);
                }
            }
            Select(false);
        }
        public void SetCarried(bool carried){
            // The slot and snap preview live outside this group. Keep the drag handler alive.
            var group=GetComponent<CanvasGroup>();
            group.alpha=carried?0:1;
            group.blocksRaycasts=!carried;
            var light=icon.GetComponentInChildren<InventoryRadiance>(true);
            if(light)light.gameObject.SetActive(!carried && entry.effect);
        }
        float turnOffset,turnSpeed;
        public void AnimateTurn(int direction){
            turnOffset+=90*direction;
            icon.rectTransform.localRotation=Quaternion.Euler(0,0,entry.tilt+turnOffset);
        }
        void LateUpdate(){
            if(turnOffset==0)return;
            turnOffset=Mathf.SmoothDamp(turnOffset,0,ref turnSpeed,.061f,Mathf.Infinity,Time.unscaledDeltaTime);
            if(Mathf.Abs(turnOffset)<.08f)turnOffset=turnSpeed=0;
            icon.rectTransform.localRotation=Quaternion.Euler(0,0,entry.tilt+turnOffset);
        }
        public void OnScroll(PointerEventData e)=>owner.Scroll(this,e);
        void Awake(){button.onClick.AddListener(()=>owner.Select(entry.id));}
        public void OnPointerEnter(PointerEventData e)=>owner.Hover(this);
        public void OnPointerExit(PointerEventData e)=>owner.Hover(null);
        public void OnBeginDrag(PointerEventData e){if(e.button==PointerEventData.InputButton.Left)owner.StartDrag(this,e);}
        public void OnDrag(PointerEventData e)=>owner.Drag(this,e);
        public void OnEndDrag(PointerEventData e)=>owner.EndDrag(this,e);
    }
}
