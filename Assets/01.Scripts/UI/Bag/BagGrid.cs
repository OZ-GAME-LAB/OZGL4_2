using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System;
using System.Collections.Generic;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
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
        public ItemData definition;
        [NonSerialized] public ItemAppearance appearance;
        [NonSerialized] public BagItem source;
        [NonSerialized] public Material effect;
        [NonSerialized] internal Sprite faces;
        [NonSerialized] internal InventoryLibrary diceLibrary;
        [NonSerialized] public int rank;
        [NonSerialized] public int magnitude;
    }
    public sealed class BagGrid : MonoBehaviour
    {
        public RectTransform content;
        public ScrollRect scroll;
        public Button slotPrefab;
        public BagItemView itemPrefab;
        public TMP_Text capacity;
        [SerializeField] TMP_Text storageTitle;
        [SerializeField] RectTransform storageRule;
        public UiStyle style;
        internal Func<bool> CanPress;
        internal Func<BagItemView,PointerEventData,bool> WeaponDown;
        internal Action<BagItemView,int,bool> WeaponUp;
        public event Action<string> Chosen;
        public event Action<BagItemView> Inspected;
        public event Action<string,Vector2Int> Dropped;
        public event Action<Vector2Int> CellClicked;
        public event Action<BagItemView,int,Vector2Int> Wheel;
        public event Action<BagItem> PreviewRotated;
        public event Action<BagItemView> DragStarted;
        public event Action<BagItemView,bool> DragFinished;
        internal Func<BagItemView,PointerEventData,bool> OfferDrop;
        public Func<BagItem,Vector2Int,ItemRecord,bool> CanDrop;
        public event Action<BagItem,BagItem> Placed;
        public RectTransform ReturnArea { get; set; }
        public RectTransform DiscardArea { get; set; }
        public event Action<BagItem> DiscardRequested;
        public event Action<string,PointerEventData> Returned;
        public bool IsDragging => held;
        public IReadOnlyList<BagItemView> Items=>items;
        public void SetCellInput(bool enabled){
            foreach(var cell in cells)cell.interactable=enabled;
        }
        public int Count{get;private set;}
        // Placement uses both axes. Icons and lettering use one scale to preserve their proportions.
        public Vector2 CellStep{get;private set;}
        public float Pitch=>Mathf.Min(CellStep.x,CellStep.y);
        public bool CanDrag;
        public bool FitAllCells { get; set; }
        [Min(1)] public float fittedPitchLimit=MaxPitch;
        readonly List<BagItemView> items=new();
        readonly List<Button> cells=new();
        readonly List<TMP_Text> symbols=new();
        readonly List<Image> tiles=new();
        readonly List<Vector2Int> coords=new();
        internal Vector2Int OpenCell(int index)=>coords[index];
        BagItemView held;
        UiRoot root;
        Image ghost,carried;
        internal BagGrid TradePartner {get;set;}
        internal BagGrid PreviewGrid {get;private set;}
        Vector2 origin;
        public BagItem Preview {get;private set;}
        public Image PreviewImage=>dragIcon;
        public Vector2 PointerCenter {get;private set;}
        public float PreviewDegrees {get;private set;}
        public bool PreviewValid {get;private set;}
        public bool OverGrid {get;private set;}
        BagItem original;
        Image dragIcon,outline;
        InventorySelection contour;
        ItemAppearance art;
        Func<BagItem,Vector2Int,ItemRecord,bool> canPlace;
        Vector2 cursor;
        Camera dragCamera;
        int wheelFrame = -1;
        internal const float MaxPitch=81.6f;
        internal const float CellInset=1.2f;
        internal const float ItemInset=2*CellInset;
        internal const float ItemGap=2*ItemInset;
        Vector2Int LocalCell(BagItemView view, Vector2 screen, Camera camera){
            var rect=(RectTransform)view.transform;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rect,screen,camera,out var p);
            return Vector2Int.FloorToInt(new Vector2(p.x-rect.rect.xMin+ItemInset,rect.rect.yMax-p.y+ItemInset)/CellStep);
        }
        public void Scroll(BagItemView view, PointerEventData e){
            if(Preview!=null){e.Use();return;}
            if(held || !CanDrag || Wheel==null || view.entry?.appearance==null){
                if(!held)scroll.OnScroll(e);
                return;
            }
            if(Mathf.Abs(e.scrollDelta.y)<0.001f || wheelFrame==Time.frameCount)return;
            if(!root)root=GetComponentInParent<UiRoot>();
            if(root && root.CapturesGameInput)return;
            wheelFrame=Time.frameCount;
            Wheel.Invoke(view,e.scrollDelta.y>0?1:-1,LocalCell(view,e.position,e.enterEventCamera));
            e.Use();
        }
        // 제목과 수량의 좌우 위치와 구분선 폭은 가방 프리팹이 정한다.
        public Vector2 LayoutStorage(Vector2Int span)
        {
            var window=scroll.viewport;
            var area=((RectTransform)transform).rect.size;
            bool square=span.x==span.y;
            const float bottom=10.8f;
            float top=square?37.2f:39.6f;
            float available=area.y-top-bottom;
            float width=area.x-(square?18f:0f);
            float pitchX=Mathf.Min(MaxPitch,width/span.x);
            float pitchY=Mathf.Min(pitchX,available/span.y);
            var step=new Vector2(square?pitchX:pitchY,pitchY);

            // 남는 높이를 제목 영역과 격자 위아래 여백에 나눈다.
            float extra=Mathf.Clamp((available-step.y*span.y)/3f,0,14.4f);
            top+=extra;
            float labelY=(square?18f:19.8f)+extra*.5f;
            void PlaceLabel(TMP_Text label)
            {
                label.fontSize=square?15f:16f;
                var rect=label.rectTransform;
                rect.sizeDelta=new Vector2(rect.sizeDelta.x,square?20.4f:22.8f);
                rect.anchoredPosition=new Vector2(rect.anchoredPosition.x,-labelY);
            }
            PlaceLabel(storageTitle);
            PlaceLabel(capacity);
            storageRule.anchoredPosition=new Vector2(storageRule.anchoredPosition.x,-top+(square?7.2f:4.8f));
            window.sizeDelta=new Vector2(area.x,area.y-top-bottom);
            window.anchoredPosition=new Vector2(area.x*.5f,-top-window.sizeDelta.y*.5f);
            return step;
        }

        public void Present(IReadOnlyList<Vector2Int> open,IReadOnlyList<Vector2Int> choices,IReadOnlyList<BagEntry> contents,int used){
            CancelDrag();
            Count=open.Count;
            capacity.text=used+" / "+Count+"칸";
            coords.Clear();coords.AddRange(open);
            if(choices!=null)coords.AddRange(choices);
            Vector2Int lo=Vector2Int.zero,hi=Vector2Int.zero;
            if(coords.Count>0)lo=hi=coords[0];
            foreach(var xy in coords){lo=Vector2Int.Min(lo,xy);hi=Vector2Int.Max(hi,xy);}
            // Fit the visible cells, including selectable neighbours, in the actual viewport.
            var span=hi-lo+Vector2Int.one;
            if(storageTitle && storageRule && FitAllCells)CellStep=LayoutStorage(span);
            else{
                var area=scroll.viewport.rect.size;
                float fit=Mathf.Min(area.x/span.x,area.y/span.y);
                CellStep=Vector2.one*(FitAllCells?Mathf.Min(fit,fittedPitchLimit):Mathf.Clamp(fit,50.4f,MaxPitch));
            }
            var viewport=scroll.viewport.rect.size;
            var bounds=(Vector2)span*CellStep;
            var size=Vector2.Max(viewport,bounds);
            content.sizeDelta=size;content.anchoredPosition=Vector2.zero;
            scroll.horizontal=bounds.x>viewport.x+.01f;scroll.vertical=bounds.y>viewport.y+.01f;
            origin=(size-bounds)*.5f-(Vector2)lo*CellStep;
            while(cells.Count<coords.Count){
                var cell=Instantiate(slotPrefab,content);int index=cells.Count;
                var symbol=cell.transform.GetChild(0).GetComponent<TMP_Text>();
                tiles.Add(cell.transform.GetChild(1).GetComponent<Image>());
                symbols.Add(symbol);
                symbol.transform.SetAsLastSibling();
                cell.onClick.AddListener(()=>CellClicked?.Invoke(coords[index]));cells.Add(cell);
            }
            for(int i=0;i<cells.Count;i++){
                var cell=cells[i];cell.gameObject.SetActive(i<coords.Count);if(i>=coords.Count)continue;
                // Base slots sit behind item buttons. Only available growth cells take keyboard focus.
                var navigation=cell.navigation;
                navigation.mode=i<open.Count?Navigation.Mode.None:slotPrefab.navigation.mode;
                cell.navigation=navigation;
                cell.transform.SetSiblingIndex(i);
                var pos=origin+(Vector2)coords[i]*CellStep;
                UiWidget.Place((RectTransform)cell.transform,new Rect(pos+Vector2.one*CellInset,CellStep-Vector2.one*(2*CellInset)));
                var symbol=symbols[i];
                symbol.gameObject.SetActive(i>=open.Count);
                if(i>=open.Count){
                    symbol.text="+";
                    symbol.color=new Color(1,.82f,.5f);
                    symbol.fontSize=Mathf.Min(31.2f,Pitch*.65f);
                }
                tiles[i].color=i>=open.Count?new Color(1,.75f,.38f,.84f):Color.white;
                cell.targetGraphic.color=i<open.Count?Color.white:new Color(1,.82f,.41f,.94f);
            }
            while(items.Count<contents.Count)items.Add(Instantiate(itemPrefab,content));
            for(int i=0;i<items.Count;i++){
                var view=items[i];view.gameObject.SetActive(i<contents.Count);if(i>=contents.Count)continue;
                var item=contents[i];
                view.Bind(this,item,Pitch);
                var box=new Rect(origin+(Vector2)item.position*CellStep+Vector2.one*ItemInset,(Vector2)item.size*CellStep-Vector2.one*ItemGap);
                UiWidget.Place((RectTransform)view.transform,box);view.transform.SetAsLastSibling();
            }
        }
        public void Select(string id){if(!held && Preview==null)Chosen?.Invoke(id);}
        public void Hover(BagItemView item){if(!held && Preview==null)Inspected?.Invoke(item);}
        public Image TileAt(Vector2Int xy){
            int i=coords.IndexOf(xy);
            return i>=0 && i<Count?tiles[i]:null;
        }
        public Vector3 CellCenter(Vector2Int xy){
            var p=origin+((Vector2)xy+Vector2.one*.5f)*CellStep;
            return content.TransformPoint(new Vector2(content.rect.xMin+p.x,content.rect.yMax-p.y));
        }
        public void Mark(Vector2Int xy,bool on){
            int i=coords.IndexOf(xy);
            if(i>=0)cells[i].targetGraphic.color=on?style.theme.mana:Color.white;
        }
        public void MarkExpansion(Vector2Int xy,int order,bool stitched=false){
            int i=coords.IndexOf(xy);
            if(i<Count)return;
            var symbol=symbols[i];
            symbol.text=order.ToString();
            if(stitched){
                symbol.color=new Color32(255,224,161,255);
                symbol.fontSize=Mathf.Min(21.6f,Pitch*.48f);
                tiles[i].color=new Color32(200,124,57,206);
                cells[i].targetGraphic.color=new Color32(255,198,128,255);
                return;
            }
            symbol.color=new Color(.78f,1,.96f);
            tiles[i].color=new Color(.32f,1,.91f,.69f);
            cells[i].targetGraphic.color=style.theme.mana;
        }
        // 항상 커서가 가리키는 칸을 점유하는 후보만 비교한다. 처음 집은 부분과 아이콘 여백은 무관하다.
        bool Snap(Vector2 point)
        {
            var cell=Vector2Int.FloorToInt(point);
            Vector2 half=(Vector2)Preview.Size*.5f;
            var best=Vector2Int.FloorToInt(point-half+Vector2.one*.5f);
            float nearest=float.PositiveInfinity;
            bool found=false;
            var shape=Preview.Record;
            for(int y=0;y<shape.height;y++)
            for(int x=0;x<shape.width;x++){
                if(!shape.IsOccupied(x,y))continue;
                var at=cell-new Vector2Int(x,y);
                float distance=((Vector2)at+half-point).sqrMagnitude;
                bool valid=canPlace(original,at,shape);
                // 빈자리가 우선이고, 같은 상태에서는 중심이 더 가까운 쪽을 쓴다.
                if(valid==found ? distance>=nearest : !valid)continue;
                best=at;
                nearest=distance;
                found=valid;
            }
            Preview.Position=best;
            return found;
        }

        public void BeginPreview(BagItem item,Image image,ItemAppearance appearance,
            Func<BagItem,Vector2Int,ItemRecord,bool> validator)
        {
            if(!root)root=GetComponentInParent<UiRoot>();
            original=item;
            Preview=item.PreviewCopy();
            PreviewDegrees=-90*item.QuarterTurns;
            canPlace=validator;
            dragIcon=image;
            art=appearance;
            if(!outline){
                outline=Instantiate(itemPrefab.highlight,root.dragLayer);
                foreach(var child in outline.GetComponentsInChildren<Image>(true))
                    if(child!=outline)child.enabled=false;
                outline.raycastTarget=false;
                outline.enabled=true;
                contour=outline.GetComponent<InventorySelection>();
            }
            var t=outline.rectTransform;
            t.anchorMin=t.anchorMax=t.pivot=Vector2.one*.5f;
            t.SetAsLastSibling();
            image.transform.SetAsLastSibling();
            image.raycastTarget=false;
        }

        // 현재 커서 아래가 빈 슬롯이거나 가방 바깥이어도, 드래그 중인 물건이 입력을 받는다.
        bool ReadTurn()
        {
            if(wheelFrame==Time.frameCount || root.HasModal || root.IsBlocked)return false;
            float wheel=Mouse.current?.scroll.ReadValue().y??0f;
            int direction=Keyboard.current?.rKey.wasPressedThisFrame==true?1:
                Mathf.Abs(wheel)<.001f?0:wheel>0?1:-1;
            if(direction==0)return false;
            wheelFrame=Time.frameCount;
            RotatePreview(direction);
            return true;
        }
        public void RotatePreview(int direction)
        {
            if(Preview==null || (direction!=1 && direction!=-1))return;
            Preview.ApplyTurn(direction,Preview.Turned(direction));
            PreviewDegrees-=90*direction;
            DrawPreview();
            PreviewRotated?.Invoke(Preview);
        }
        void LateUpdate()
        {
            if(Preview==null)return;
            ReadTurn();
            if(carried && carried.gameObject.activeSelf){
                var t=carried.rectTransform;
                t.localRotation=Quaternion.Slerp(t.localRotation,Quaternion.Euler(0,0,PreviewDegrees),
                    root.reduceMotion?1:1-Mathf.Exp(-23*Time.unscaledDeltaTime));
            }
        }
        public void UpdatePreview(PointerEventData e)
        {
            cursor=e.position;
            dragCamera=e.pressEventCamera;
            if(!ReadTurn())DrawPreview();
        }
        void DrawPreview()
        {
            var layer=root.dragLayer;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(layer,cursor,dragCamera,out var center);
            PointerCenter=center;
            var grid=this;
            OverGrid=GridPoint(cursor,dragCamera,out var point);
            if(!OverGrid && TradePartner && TradePartner.GridPoint(cursor,dragCamera,out point)){
                grid=TradePartner;
                OverGrid=true;
            }
            PreviewGrid=OverGrid?grid:null;
            PreviewValid=OverGrid && Snap(point);
            var size=(Vector2)Preview.Size;
            float scale=layer.InverseTransformVector(grid.content.TransformVector(Vector3.right)).magnitude;
            float pitch=grid.Pitch*scale;
            outline.gameObject.SetActive(OverGrid);
            if(OverGrid){
                var p=grid.origin+((Vector2)Preview.Position+size*.5f)*grid.CellStep;
                center=layer.InverseTransformPoint(grid.content.TransformPoint(
                    new Vector2(grid.content.rect.xMin+p.x,grid.content.rect.yMax-p.y)));
                outline.rectTransform.anchoredPosition=center;
                outline.rectTransform.sizeDelta=size*grid.CellStep*scale-Vector2.one*ItemGap;
                contour.Preview(Preview.Record,grid.CellStep*scale,PreviewValid);
            }
            var rect=dragIcon.rectTransform;
            var data=original.Data.Data;
            rect.sizeDelta=new Vector2(data.width,data.height)*(pitch*(art?.scale??.9f));
            rect.localRotation=Quaternion.Euler(0,0,-90*Preview.QuarterTurns);
            rect.anchoredPosition=center+(Vector2)(rect.localRotation*(Vector3)((art?.offset??Vector2.zero)*pitch));
            // The mesh follows the hand. This image only previews the proposed grid placement.
            if(TradePartner && carried){
                carried.rectTransform.anchoredPosition=PointerCenter+Vector2.up*40;
                carried.rectTransform.sizeDelta=new Vector2(data.width,data.height)*(Pitch*(art?.scale??.9f));
            }
            bool mesh=TradePartner || art?.model && art.modelMaterial;
            float alpha=mesh?(OverGrid?(PreviewValid?.42f:.25f):0):.96f;
            dragIcon.color=OverGrid && !PreviewValid?new Color(1,.43f,.32f,alpha):new Color(1,1,1,alpha);
        }
        public void ClearPreview()
        {
            Preview=null;original=null;canPlace=null;dragIcon=null;art=null;
            PreviewValid=OverGrid=false;
            if(outline)outline.gameObject.SetActive(false);
        }
        public void Highlight(string id){
            foreach(var item in items)if(item.gameObject.activeSelf)item.Select(item.entry.id==id);
        }
        public void StartDrag(BagItemView item,PointerEventData e){
            if(!CanDrag||held)return;
            root=GetComponentInParent<UiRoot>();if(!root||root.CapturesGameInput)return;
            held=item;
            e.eligibleForClick=false;
            if(!ghost){
                ghost=Instantiate(item.icon,root.dragLayer);
                ghost.raycastTarget=false;
                InventoryRadiance.Apply(ghost,null);
            }
            ghost.gameObject.SetActive(true);ghost.sprite=item.icon.sprite;ghost.preserveAspect=true;
            var t=ghost.rectTransform;t.anchorMin=t.anchorMax=t.pivot=Vector2.one*.5f;
            ghost.material=item.entry.appearance!=null?null:item.icon.material;
            if(CanDrop!=null && item.entry.source!=null){
                BeginPreview(item.entry.source,ghost,item.entry.appearance,CanDrop);
                if(TradePartner){
                    if(!carried)carried=Instantiate(ghost,root.dragLayer);
                    carried.transform.SetAsLastSibling();
                    carried.sprite=ghost.sprite;
                    carried.color=Color.white;
                    carried.rectTransform.localRotation=item.icon.rectTransform.localRotation;
                    carried.gameObject.SetActive(true);
                }
            }else{
                t.sizeDelta=((RectTransform)item.transform).sizeDelta;
                t.localRotation=item.icon.rectTransform.localRotation;
            }
            item.SetCarried(true);
            Inspected?.Invoke(null);
            if(Preview!=null)item.Select(false);
            root.SetDrag(CancelDrag);Drag(item,e);
            DragStarted?.Invoke(item);
        }
        public void Drag(BagItemView item,PointerEventData e){
            if(held!=item)return;
            if(Preview!=null){UpdatePreview(e);return;}
            RectTransformUtility.ScreenPointToLocalPointInRectangle(root.dragLayer,e.position,e.pressEventCamera,out var p);
            ghost.rectTransform.anchoredPosition=p;
            ghost.color=new Color(1,1,1,.93f);
        }
        bool Returning(PointerEventData e)=>ReturnArea && ReturnArea.gameObject.activeInHierarchy &&
            RectTransformUtility.RectangleContainsScreenPoint(ReturnArea,e.position,e.pressEventCamera);
        bool GridPoint(Vector2 screen,Camera camera,out Vector2 point){
            point=default;
            if(!RectTransformUtility.RectangleContainsScreenPoint(scroll.viewport,screen,camera))return false;
            if(!RectTransformUtility.ScreenPointToLocalPointInRectangle(content,screen,camera,out var p))return false;
            point=(new Vector2(p.x-content.rect.xMin,content.rect.yMax-p.y)-origin)/CellStep;
            return true;
        }
        public void EndDrag(BagItemView item,PointerEventData e){
            if(held!=item)return;
            if(OfferDrop?.Invoke(item,e)==true){
                FinishDrag(true);
                PreviewGrid=null;
                return;
            }
            string id=item.entry.id;
            if(DiscardArea && DiscardArea.gameObject.activeInHierarchy &&
                RectTransformUtility.RectangleContainsScreenPoint(DiscardArea,e.position,e.pressEventCamera)){
                var target=item.entry.source;
                FinishDrag(true);
                DiscardRequested?.Invoke(target);
                return;
            }
            if(Returning(e)){FinishDrag(true);Returned?.Invoke(id,e);return;}
            if(Preview!=null){
                UpdatePreview(e);
                var pose=Preview;
                var source=original;
                bool valid=PreviewValid;
                // 직접 취소한 드래그와 칸 바깥을 구분한다.
                if(!valid && OverGrid && root)root.PlayContact(root.Sounds?.invalidPlacement,1f,.14f);
                FinishDrag(valid);
                if(valid)Placed?.Invoke(source,pose);
                PreviewGrid=null;
                return;
            }
            bool hit=GridPoint(e.position,e.pressEventCamera,out var point);
            var xy=Vector2Int.FloorToInt(point);
            hit=hit && coords.Contains(xy);
            FinishDrag(hit);
            if(hit)Dropped?.Invoke(id,xy);
        }
        public void CancelDrag()=>FinishDrag(false);
        void FinishDrag(bool valid){
            if(!held)return;
            var item=held;
            item.SetCarried(false);
            if(Preview!=null)ClearPreview();
            if(carried)carried.gameObject.SetActive(false);
            if(!valid)PreviewGrid=null;
            held=null;if(ghost)ghost.gameObject.SetActive(false);if(root)root.SetDrag(null);
            DragFinished?.Invoke(item,valid);
        }
        void OnDisable()=>CancelDrag();
        void OnDestroy(){if(carried)Destroy(carried.gameObject);if(ghost)Destroy(ghost.gameObject);if(outline)Destroy(outline.gameObject);}
    }
}
