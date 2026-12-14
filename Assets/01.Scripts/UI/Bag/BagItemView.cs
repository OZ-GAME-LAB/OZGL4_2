using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;
namespace GameLab.UI
{
    public sealed class BagItemView : MonoBehaviour, IPointerEnterHandler,IPointerExitHandler,IBeginDragHandler,IDragHandler,IEndDragHandler
    {
        public Image icon,frame,highlight,badge,star;
        public Image[] outline;
        public void Select(bool value){highlight.gameObject.SetActive(value);highlight.enabled=value;}
        public TMP_Text label,cost;
        public Button button;
        public BagEntry entry{get;private set;}
        public BagGrid owner{get;private set;}
        public void Bind(BagGrid grid,BagEntry data,float pitch){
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
            frame.sprite=data.trim;icon.sprite=data.icon;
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
        void Awake(){button.onClick.AddListener(()=>owner.Select(entry.id));}
        public void OnPointerEnter(PointerEventData e)=>owner.Hover(this);
        public void OnPointerExit(PointerEventData e)=>owner.Hover(null);
        public void OnBeginDrag(PointerEventData e){if(e.button==PointerEventData.InputButton.Left)owner.StartDrag(this,e);}
        public void OnDrag(PointerEventData e)=>owner.Drag(this,e);
        public void OnEndDrag(PointerEventData e)=>owner.EndDrag(this,e);
    }
}
