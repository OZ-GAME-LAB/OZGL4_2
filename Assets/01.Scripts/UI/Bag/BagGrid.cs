using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System;
using System.Collections.Generic;
using UnityEngine.EventSystems;
namespace GameLab.UI
{
    [System.Serializable] public sealed class BagEntry
    {
        public string id,kind,title,detail;
        public int cost;
        public Vector2Int position,size;
        public Vector2Int[] cells;
        public float tilt;
        public Sprite icon,trim;
    }
    public sealed class BagGrid : MonoBehaviour
    {
        public RectTransform content;
        public ScrollRect scroll;
        public Button slotPrefab;
        public BagItemView itemPrefab;
        public TMP_Text capacity;
        public UiStyle style;
        public event Action<string> Chosen;
        public event Action<BagItemView> Inspected;
        public event Action<string,Vector2Int> Dropped;
        public event Action<Vector2Int> CellClicked;
        public IReadOnlyList<BagItemView> Items=>items;
        public int Count{get;private set;}
        public float Pitch{get;private set;}
        public bool CanDrag;
        readonly List<BagItemView> items=new();
        readonly List<Button> cells=new();
        readonly List<Vector2Int> coords=new();
        BagItemView held;
        UiRoot root;
        Image ghost;
        Vector2 origin;
        public void Present(IReadOnlyList<Vector2Int> open,IReadOnlyList<Vector2Int> choices,IReadOnlyList<BagEntry> contents,int used){
            CancelDrag();
            Count=open.Count;
            capacity.text=used+" / "+Count+"칸";
            coords.Clear();coords.AddRange(open);
            if(choices!=null)coords.AddRange(choices);
            Vector2Int lo=Vector2Int.zero,hi=Vector2Int.zero;
            if(coords.Count>0)lo=hi=coords[0];
            foreach(var xy in coords){lo=Vector2Int.Min(lo,xy);hi=Vector2Int.Max(hi,xy);}
            var span=hi-lo+Vector2Int.one;
            Pitch=Mathf.Clamp(Mathf.Floor(Mathf.Min(276f/span.x,228f/span.y)),42,68);
            var bounds=new Vector2(span.x,span.y)*Pitch;
            var size=Vector2.Max(new Vector2(276,228),bounds);
            content.sizeDelta=size;content.anchoredPosition=Vector2.zero;
            scroll.horizontal=bounds.x>276;scroll.vertical=bounds.y>228;
            origin=(size-bounds)*.5f-(Vector2)lo*Pitch;
            while(cells.Count<coords.Count){
                var cell=Instantiate(slotPrefab,content);int index=cells.Count;
                cell.onClick.AddListener(()=>CellClicked?.Invoke(coords[index]));cells.Add(cell);
            }
            for(int i=0;i<cells.Count;i++){
                var cell=cells[i];cell.gameObject.SetActive(i<coords.Count);if(i>=coords.Count)continue;
                cell.transform.SetSiblingIndex(i);
                var pos=origin+(Vector2)coords[i]*Pitch;
                UiWidget.Place((RectTransform)cell.transform,new Rect(pos+Vector2.one,Vector2.one*(Pitch-2)));
                cell.transform.GetChild(0).gameObject.SetActive(i>=open.Count);
                cell.transform.GetChild(1).GetComponent<Image>().color=i>=open.Count?new Color(1,.75f,.38f):Color.white;
                cell.targetGraphic.color=i<open.Count?Color.white:new Color(1,.82f,.41f,.94f);
            }
            while(items.Count<contents.Count)items.Add(Instantiate(itemPrefab,content));
            for(int i=0;i<items.Count;i++){
                var view=items[i];view.gameObject.SetActive(i<contents.Count);if(i>=contents.Count)continue;
                var item=contents[i];
                view.Bind(this,item,Pitch);
                var box=new Rect(origin+(Vector2)item.position*Pitch+Vector2.one*2,(Vector2)item.size*Pitch-Vector2.one*4);
                UiWidget.Place((RectTransform)view.transform,box);view.transform.SetAsLastSibling();
            }
        }
        public void Select(string id){if(!held)Chosen?.Invoke(id);}
        public void Hover(BagItemView item){if(!held)Inspected?.Invoke(item);}
        public void Mark(Vector2Int xy,bool on){
            int i=coords.IndexOf(xy);
            if(i>=0)cells[i].targetGraphic.color=on?style.theme.mana:Color.white;
        }
        public void Highlight(string id){
            foreach(var item in items)if(item.gameObject.activeSelf)item.Select(item.entry.id==id);
        }
        public void StartDrag(BagItemView item,PointerEventData e){
            if(!CanDrag||held)return;
            root=GetComponentInParent<UiRoot>();if(!root||root.CapturesGameInput)return;
            held=item;
            if(!ghost){ghost=Instantiate(item.icon,root.dragLayer);ghost.raycastTarget=false;}
            ghost.gameObject.SetActive(true);ghost.sprite=item.icon.sprite;ghost.preserveAspect=true;
            var t=ghost.rectTransform;t.anchorMin=t.anchorMax=t.pivot=Vector2.one*.5f;
            t.sizeDelta=((RectTransform)item.transform).sizeDelta;
            root.SetDrag(CancelDrag);Drag(item,e);
        }
        public void Drag(BagItemView item,PointerEventData e){
            if(held!=item)return;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(root.dragLayer,e.position,e.pressEventCamera,out var p);
            ghost.rectTransform.anchoredPosition=p;
        }
        public void EndDrag(BagItemView item,PointerEventData e){
            if(held!=item)return;
            CancelDrag();
            if(!RectTransformUtility.RectangleContainsScreenPoint(scroll.viewport,e.position,e.pressEventCamera))return;
            if(RectTransformUtility.ScreenPointToLocalPointInRectangle(content,e.position,e.pressEventCamera,out var p)){
                var xy=Vector2Int.FloorToInt((new Vector2(p.x,-p.y)-origin)/Pitch);
                if(coords.Contains(xy))Dropped?.Invoke(item.entry.id,xy);
            }
        }
        public void CancelDrag(){
            if(!held)return;
            held=null;if(ghost)ghost.gameObject.SetActive(false);if(root)root.SetDrag(null);
        }
        void OnDisable()=>CancelDrag();
        void OnDestroy(){if(ghost)Destroy(ghost.gameObject);}
    }
}
