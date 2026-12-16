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
            labelBox.sizeDelta=new Vector2(-2.4f,24f);
            label.text=data.title;label.fontSize=pitch<62.4f?13.2f:16.8f;
            badge.gameObject.SetActive(data.cost>=0);
            cost.text=data.cost.ToString();cost.fontSize=pitch<62.4f?12f:14.4f;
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
            bool small=pitch<62.4f, tiny=data.size==Vector2Int.one;
            float edge=small?18f:21.6f, offset=small?2.4f:3.6f;
            badge.rectTransform.sizeDelta=Vector2.one*edge;
            badge.rectTransform.anchoredPosition=new Vector2(-edge*.5f-offset,-edge*.5f-offset);
            float margin=tiny?(small?8.4f:10.8f):data.kind=="shield"?10.8f:4.8f;
            icon.rectTransform.offsetMin=new Vector2(margin+(tiny?0:1.2f),small?18f:24f);
            icon.rectTransform.offsetMax=new Vector2(-margin-(small&&tiny?6f:0),-margin);
            label.rectTransform.anchoredPosition=new Vector2(0,small?10.8f:13.2f);
            label.characterSpacing=small?-2:0;
            icon.rectTransform.localEulerAngles=new Vector3(0,0,data.tilt);
            star.gameObject.SetActive(data.kind=="blade"&&data.cells==null);
            if(data.kind=="blade")icon.rectTransform.offsetMax=new Vector2(-4.8f,small?-18f:-22.8f);
            if(data.kind=="focus"){
                var t=icon.rectTransform;
                t.offsetMin=new Vector2(-3.6f,10.8f);t.offsetMax=new Vector2(-14.4f,8.4f);
                t.localEulerAngles=new Vector3(0,0,-47);
            }
            if(data.cells!=null&&data.cells.Length>0){
                Vector2Int c=data.cells[0];var cell=(Vector2)c*grid.CellStep;
                UiWidget.Place(iconBox,new Rect(cell+new Vector2(6f,3.6f),grid.CellStep-new Vector2(16.8f,24f)));
                UiWidget.Place(labelBox,new Rect(cell+new Vector2(0,pitch-22.8f),new Vector2(grid.CellStep.x-4.8f,16.8f)));
                label.fontSize=12f;badge.gameObject.SetActive(false);
            }
            Select(false);
        }
        void BindIcon(BagEntry data,float pitch){
            frame.type=data.cells==null && data.trim.border!=Vector4.zero?Image.Type.Sliced:Image.Type.Simple;
            frame.pixelsPerUnitMultiplier=Mathf.Max(1, data.trim.border.x/frame.pixelsPerUnit/Mathf.Min(14.4f,pitch*.18f));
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
                float badgeWidth=data.cost>=0?Mathf.Min(38f,pitch*.66f):Mathf.Min(27.6f,pitch*.49f);
                cost.rectTransform.anchorMin=Vector2.zero;
                cost.rectTransform.anchorMax=Vector2.one;
                cost.rectTransform.offsetMin=cost.rectTransform.offsetMax=Vector2.zero;
                badge.sprite=data.trim;
                badge.type=Image.Type.Sliced;
                badge.pixelsPerUnitMultiplier=Mathf.Max(1,data.trim.border.x/badge.pixelsPerUnit/(badgeWidth*.20f));
                UiWidget.Place(badge.rectTransform,new Rect(start.x*owner.CellStep.x+BagGrid.CellInset,start.y*owner.CellStep.y+BagGrid.CellInset,badgeWidth,badgeWidth*(data.cost>=0?.67f:.81f)));
                cost.text="+"+data.rank;cost.fontSize=Mathf.Min(13.2f,badgeWidth*.61f);
                cost.color=data.rank==1?new Color32(242,208,154,255):
                    data.rank==2?new Color32(156,223,255,255):new Color32(255,220,106,255);
                if(data.cost>=0){
                    cost.fontSize=Mathf.Min(16.8f,badgeWidth*.43f);
                    cost.text="◆"+data.cost;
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
        public void OnPointerEnter(PointerEventData e)=>KeyboardFocus.Point(this,true);
        public void OnPointerExit(PointerEventData e)=>KeyboardFocus.Point(this,false);
        public void OnBeginDrag(PointerEventData e){if(e.button==PointerEventData.InputButton.Left)owner.StartDrag(this,e);}
        public void OnDrag(PointerEventData e)=>owner.Drag(this,e);
        public void OnEndDrag(PointerEventData e)=>owner.EndDrag(this,e);
    }
}
