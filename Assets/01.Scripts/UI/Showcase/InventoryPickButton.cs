using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GameLab.UI
{
    public sealed class InventoryPickButton : Button, IScrollHandler, IBeginDragHandler, IDragHandler, IEndDragHandler, ICanvasRaycastFilter
    {
        public Image icon;
        public InventoryFloorArt surface;
        internal const float Padding=18f;
        readonly LootSilhouette silhouette=new();
        bool projected;
        public Vector2 Bounds {get;private set;}
        float thickness;
        ItemAppearance appearance;
        public ItemAppearance Appearance=>appearance;
        public Vector3 WorldCenter {get;set;}
        public Vector2 Extent { get; private set; }
        public BagItem Item { get; private set; }
        public Sprite Front { get; private set; }
        public void Present(BagItem item, BagEntry art, bool packed, bool blocked)
        {
            if(Item!=item)SetFocus(false);
            Item=item;
            gameObject.SetActive(item!=null && !packed);
            if(item==null)return;
            icon.enabled=true;
            surface.InWorld=false;
            Front=art.icon;
            appearance=art.appearance;
            var ground=appearance?.groundSprite;
            icon.sprite=ground?ground:Front;
            var size=new Vector2(item.Data.Data.width,item.Data.Data.height);
            float longest=Mathf.Max(size.x,size.y);
            bool bulky=size.x>=2;
            bool gem=item.Record.category==ItemCategory.Gem;
            bool potion=item.Record.category==ItemCategory.Consumable;
            float extent=longest>=3?364.8f:bulky?268.8f:longest>=2?231.6f:gem?98.4f:potion?128.4f:177.6f;
            Vector2 bounds=size*(extent/longest);
            float aspect=icon.sprite.rect.width/icon.sprite.rect.height;
            if(appearance?.model){
                var size3=appearance.model.bounds.size;
                aspect=size3.x/size3.y;
                icon.sprite=Front;
            }
            if(aspect>size.x/size.y)bounds.y=bounds.x/aspect;else bounds.x=bounds.y*aspect;
            if(appearance!=null && appearance.floorLength>0)
                bounds*=appearance.floorLength/Mathf.Max(bounds.x,bounds.y);
            thickness=potion?9.6f:bulky?12f:gem?8.4f:6f;
            Bounds=bounds;
            if(surface.model)surface.model.SetEffect(art.effect);
            icon.material=appearance?.model?null:art.effect;
            icon.color=blocked?new Color(.61f,.6f,.59f):Color.white;
            transform.localScale=Vector3.one;
        }
        public void Project(Vector2 center,Quaternion pose,float scale,float height)
        {
            var t=(RectTransform)transform;
            t.anchoredPosition=center;
            if(!isActiveAndEnabled || !icon.enabled)return;
            icon.rectTransform.sizeDelta=Bounds*scale;
            Extent=surface.Pose(pose,thickness*scale,Bounds*scale,appearance,height);
            t.sizeDelta=Extent+Vector2.one*(Padding*2);
            projected=false;
            if(!surface.InWorld && surface.model && appearance?.model && appearance.modelMaterial){
                var mesh=appearance.model;
                var size=mesh.bounds.size;
                float length=surface.Length/Mathf.Max(size.x,size.y);
                SetProjection(mesh,Matrix4x4.TRS(Vector3.zero,pose,Vector3.one*length)*
                    Matrix4x4.Translate(-mesh.bounds.center),Vector2.zero,0);
            }
        }
        internal void SetProjection(Mesh mesh,Matrix4x4 pose,Vector2 center,float lens)
        {
            projected=mesh.isReadable;
            if(projected)silhouette.Set(mesh,pose,center,lens);
        }
        public void ShowArt(bool visible)
        {
            icon.enabled=visible;
            if(surface.model)surface.model.gameObject.SetActive(visible);
        }

        // 각 아이템이 차지하는 화면 영역과 바닥 경계를 기준으로 크기를 맞춘다.
        // 이미 챙긴 물건의 자리도 유지해 클릭할 때 나머지 물건이 움직이지 않게 한다.
        public void Fit(InventoryPickButton[] others, Vector2 area)
        {
            if(Item==null)return;
            var centerPos=((RectTransform)transform).anchoredPosition;
            var xy=new Vector2(centerPos.x,-centerPos.y);
            var space=Vector2.Min(xy,area-xy)-Vector2.one*12f;
            float scale=Mathf.Min(1,2*space.x/Extent.x,2*space.y/Extent.y);
            foreach(var other in others){
                if(other==this || other.Item==null)continue;
                var gap=centerPos-((RectTransform)other.transform).anchoredPosition;
                var span=(Extent+other.Extent)*.5f;
                float fit=Mathf.Max((Mathf.Abs(gap.x)-27.6f)/span.x,(Mathf.Abs(gap.y)-27.6f)/span.y);
                scale=Mathf.Min(scale,fit);
            }
            transform.localScale=Vector3.one*Mathf.Max(.1f,scale);
        }
        public bool IsRaycastLocationValid(Vector2 screen,Camera camera)=>desk && desk.PickAt(screen,camera)==this;

        internal bool Hit(Vector2 screen,Camera camera,out float gap,out float depth)
        {
            gap=depth=0;
            if(!isActiveAndEnabled || !IsInteractable() || !icon || !icon.enabled || Item==null)return false;
            var rect=(RectTransform)transform;
            if(!RectTransformUtility.ScreenPointToLocalPointInRectangle(rect,screen,camera,out var local) ||
               !rect.rect.Contains(local))return false;
            if(projected){
                silhouette.Measure(local,out gap,out depth);
                if(gap>Padding*Padding)return false;
            }
            else{
                var size=icon.rectTransform.rect.size;
                if(!surface.Contains(local,size,Padding))return false;
                if(!surface.Contains(local,size,0))gap=Padding*Padding;
            }
            if(!surface.InWorld)depth=-transform.GetSiblingIndex();
            return true;
        }
        void SetFocus(bool focused){if(surface)surface.Focus(focused);}
        InventoryDesk desk;
        protected override void Awake()
        {
            base.Awake();
            desk=GetComponentInParent<InventoryDesk>();
            onClick.AddListener(()=>desk.Take(this));
        }
        public override void OnPointerEnter(PointerEventData e)
        {
            base.OnPointerEnter(e);
            KeyboardFocus.Point(this,true);
        }
        public override void OnPointerExit(PointerEventData e)
        {
            base.OnPointerExit(e);
            KeyboardFocus.Point(this,false);
        }
        internal void Inspect(bool active)
        {
            SetFocus(active);
            if(desk)desk.InspectOffer(active?this:null);
        }
        public void OnScroll(PointerEventData e)
        {
            if(Mathf.Abs(e.scrollDelta.y)<.001f)return;
            desk.TurnOffer(Item,e.scrollDelta.y>0?1:-1);
            e.Use();
        }
        public void OnBeginDrag(PointerEventData e)
        {
            if(e.button!=PointerEventData.InputButton.Left)return;
            e.eligibleForClick=false;
            desk.StartOffer(this,e);
        }
        public void OnDrag(PointerEventData e)=>desk.DragOffer(Item,e,false);
        public void OnEndDrag(PointerEventData e)=>desk.DragOffer(Item,e,true);
    }
}
