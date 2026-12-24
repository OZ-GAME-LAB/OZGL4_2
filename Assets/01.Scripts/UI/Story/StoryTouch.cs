using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    // 맞춰야 하는 것은 빛의 중심이 아니라 그 아래의 물건 전체다.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class StoryTouch : MaskableGraphic, IPointerClickHandler, IPointerDownHandler,
        IPointerUpHandler, IPointerEnterHandler, IPointerExitHandler, IDragHandler
    {
        public TMP_Text hint;
        public BagStoryView owner;
        Vector2 label;
        float clock,progress,echo,half;
        bool hover,still,draggable;
        internal Vector2 DragStart {get;private set;}
        internal Vector2 DragPoint {get;private set;}
        int? finger;
        internal bool Held=>finger.HasValue;

        internal void Place(Vector2 point,Vector2 area,Vector2 offset,string title,bool quiet,bool drag=false)
        {
            rectTransform.sizeDelta=area;
            rectTransform.anchoredPosition=new Vector2(point.x,-point.y);
            label=offset;
            hint.rectTransform.anchoredPosition=label;
            hint.text=title;
            hint.enabled=true;
            draggable=drag;
            half=hint.GetPreferredValues(title).x*.5f+24;
            hint.rectTransform.sizeDelta=new Vector2(2*half,50);
            hint.raycastTarget=true;
            still=quiet;
            clock=progress=echo=0;
            hover=false;
            finger=null;
            gameObject.SetActive(true);
            SetVerticesDirty();
        }

        internal void Animate(float dt,float fraction,bool quiet)
        {
            still=quiet;
            if(!still)clock+=dt;
            if(!still || progress!=fraction || echo>0)SetVerticesDirty();
            progress=fraction;
            echo=Max(0,echo-dt*2.85f);
        }

        internal void Flash()=>echo=1;

        public void OnPointerEnter(PointerEventData e){hover=true;SetVerticesDirty();}
        public void OnPointerExit(PointerEventData e){
            if(!draggable && e.pointerId==finger)finger=null;
            hover=false;SetVerticesDirty();
        }
        public void OnPointerDown(PointerEventData e){
            if(e.button!=PointerEventData.InputButton.Left || Held)return;
            finger=e.pointerId;
            if(!draggable)return;
            hint.enabled=false;
            OnDrag(e);
            DragStart=DragPoint;
            SetVerticesDirty();
        }
        // 누른 자리에서 벗어나도 처음 집은 포인터만 따라간다.
        public void OnDrag(PointerEventData e){
            if(!draggable || e.pointerId!=finger)return;
            if(RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform,e.position,e.pressEventCamera,out var local)){
                var at=rectTransform.anchoredPosition+local;
                DragPoint=new Vector2(at.x,-at.y);
            }
        }
        public void OnPointerUp(PointerEventData e){
            if(e.pointerId!=finger)return;
            OnDrag(e);
            finger=null;
            if(!draggable)return;
            hint.enabled=true;
            SetVerticesDirty();
            owner.ReleaseProp(DragPoint);
        }
        void OnApplicationFocus(bool active){
            if(active || !draggable || !Held)return;
            finger=null;
            hint.enabled=true;
            SetVerticesDirty();
        }
        public void OnPointerClick(PointerEventData e){
            if(!draggable && e.button==PointerEventData.InputButton.Left)owner.TouchPoint();
        }

        protected override void OnDisable(){finger=null;hover=false;base.OnDisable();}

        protected override void OnPopulateMesh(VertexHelper v)
        {
            v.Clear();
            if(draggable && Held)return;
            float pulse=still?0:.5f+.5f*Sin(clock*3.6f);
            Color gold=new Color(1,.79f,.39f,.92f),bright=new Color(1,.94f,.73f),shadow=new Color(.03f,.017f,.012f,.82f);
            float radius=32+(hover?3:0)+(still?0:2*pulse-3*echo);
            void Quad(Vector2 a,Vector2 b,Vector2 c,Vector2 d,Color tint){
                int n=v.currentVertCount;
                v.AddVert(a,tint,Vector2.zero);v.AddVert(b,tint,Vector2.zero);
                v.AddVert(c,tint,Vector2.zero);v.AddVert(d,tint,Vector2.zero);
                v.AddTriangle(n,n+1,n+2);v.AddTriangle(n,n+2,n+3);
            }
            void Arc(float r,float width,Color tint,float fraction=1){
                if(fraction<=0)return;
                int steps=Max(2,CeilToInt(fraction*76));
                var before=Vector2.up;
                for(int i=1;i<=steps;i++){
                    float angle=2*PI*i*fraction/steps;
                    var after=new Vector2(Sin(angle),Cos(angle));
                    Quad(before*(r-width),before*r,after*r,after*(r-width),tint);
                    before=after;
                }
            }
            void Gem(Vector2 p,float w,float h,Color tint){
                Quad(p+Vector2.left*w,p+Vector2.up*h,p+Vector2.right*w,p+Vector2.down*h,tint);
            }
            // 글자 아래에만 얇은 먹빛을 깐다. 물건이 보이도록 원의 안쪽은 비워 둔다.
            float hh=23;
            var axis=Vector2.right*(half-7);
            var b=Vector2.up*hh;
            Quad(label-axis+b,label+axis+b,label+axis-b,label-axis-b,shadow);
            for(int sign=-1;sign<=1;sign+=2){
                var p=label+axis*sign;
                Quad(p+b,p+Vector2.right*sign*10,p-b,p,shadow);
            }
            if(!still){
                float t=Repeat(clock*.71f,1);
                Arc(radius+5+23*t,1.6f,new Color(1,.81f,.42f,.52f*(1-t)));
                if(echo>0)Arc(radius+35*(1-echo),2.7f,new Color(1,.92f,.63f,echo));
            }
            Arc(radius+2.6f,5.2f,shadow);
            Arc(radius+1,2.1f,hover?bright:gold);
            Arc(radius-4,1.1f,new Color(1,.91f,.55f,.53f));
            for(int i=0;i<4;i++){
                float a=i*PI*.5f;
                var p=new Vector2(Sin(a),Cos(a))*radius;
                Gem(p,5.6f,6.6f,shadow);
                Gem(p,4.3f,5.4f,bright);
            }
            if(progress>0){
                Arc(radius+9,7,shadow);
                Arc(radius+8,5,bright,progress);
            }
        }
    }
}
