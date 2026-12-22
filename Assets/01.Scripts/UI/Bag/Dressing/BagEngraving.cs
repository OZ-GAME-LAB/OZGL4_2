using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace GameLab.UI
{
    // Thin stamped lines in the same local 32 unit block. These remain inside the
    // scroll mask and are batched with ordinary Canvas primitives.
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class BagEngraving : MaskableGraphic
    {
        internal enum Mark { Star, Previous, Back, Reset, Pack, Say, Eye, Fold, Unfold, Check, Swords, Remove, Pendant, Locate, Bookmark, Ribbon, Chevron }
        readonly struct Line
        {
            internal readonly bool solid;
            internal readonly Vector2[] points;
            internal Line(bool solid,params float[] xy)
            {
                this.solid=solid;
                points=new Vector2[xy.Length/2];
                for(int i=0;i<points.Length;i++)points[i]=new Vector2(xy[2*i]-16,16-xy[2*i+1]);
            }
        }
        static readonly Line[][] strokes={
            // Star
            new Line[]{new(true,16,0, 19,12, 30,16, 19,19, 16,32, 13,19, 2,16, 13,12),
                new(false,4,4, 10,10),
                new(false,28,4, 22,10),
                new(false,4,28, 10,22),
                new(false,28,28, 22,22)},
            // Previous
            new Line[]{new(false,23,3, 9,16, 23,29),
                new(false,29,6, 18,16, 29,26),
                new(true,6,13, 9,16, 6,19, 3,16)},
            // Back
            new Line[]{new(false,29,16, 4,16),
                new(false,14,6, 4,16, 14,26),
                new(true,27,13, 31,16, 27,19, 23,16)},
            // Reset
            new Line[]{new(false,8,10, 11,6, 16,4, 21,5, 26,8, 28,13, 28,18, 26,23, 21,27, 15,28, 10,26, 6,22),
                new(false,3,5, 6,13, 14,11)},
            // Pack
            new Line[]{new(false,4,11, 7,7, 25,7, 28,11, 29,25, 26,28, 6,28, 3,25, 4,11),
                new(false,11,7, 12,4, 16,3, 20,4, 21,7),
                new(false,5,12, 16,16, 27,12),
                new(true,13,15, 16,12, 19,15, 16,19),
                new(false,9,23, 23,23)},
            // Say
            new Line[]{new(false,3,6, 7,3, 25,3, 29,7, 29,20, 25,23, 15,23, 7,29, 8,23, 5,22, 3,20, 3,6),
                new(true,9,10, 11,13, 9,16, 7,13),
                new(true,16,10, 18,13, 16,16, 14,13),
                new(true,23,10, 25,13, 23,16, 21,13)},
            // Eye
            new Line[]{new(false,1,16, 7,10, 12,8, 18,7, 24,9, 31,16, 25,22, 19,24, 13,24, 7,22, 1,16),
                new(true,11,16, 12,13, 15,11, 19,11, 17,14, 21,15, 21,18, 18,21, 14,21, 11,18)},
            // Fold
            new Line[]{new(false,4,5, 28,5),
                new(false,10,9, 16,14, 22,9),
                new(false,10,23, 16,18, 22,23),
                new(false,4,27, 28,27)},
            // Unfold
            new Line[]{new(false,4,4, 28,4),
                new(false,10,13, 16,8, 22,13),
                new(false,10,19, 16,24, 22,19),
                new(false,4,28, 28,28)},
            // Check
            new Line[]{new(false,4,17, 12,24, 28,7),
                new(false,4,13, 12,21, 25,8)},
            // Swords
            new Line[]{new(false,4,3, 10,5, 26,22, 22,26, 5,9, 4,3),
                new(false,18,27, 27,18),
                new(false,24,24, 29,29),
                new(true,27,29, 29,26, 32,29, 29,32),
                new(false,28,3, 22,5, 18,10),
                new(false,28,3, 27,9, 22,14),
                new(false,12,19, 6,25, 4,23, 10,16),
                new(false,5,18, 14,27),
                new(false,7,25, 3,29),
                new(true,0,29, 3,26, 6,29, 3,32)},
            // Remove
            new Line[]{new(false,4,16, 28,16),
                new(true,13,16, 16,13, 19,16, 16,19)},
            // pendant
            new Line[]{new(false,12,6, 13,3, 16,2, 19,3, 20,6, 19,9, 16,10, 13,9, 12,6),
                new(false,16,10, 27,18, 16,30, 5,18, 16,10),
                new(true,16,14, 20,18, 16,24, 12,18)},
            // locate
            new Line[]{new(false,14,3, 9,5, 5,9, 3,14, 3,18, 5,23, 9,27, 14,29, 18,29, 23,27, 27,23, 29,18, 29,14, 27,9, 23,5, 18,3, 14,3),
                new(false,16,0, 16,8),
                new(false,16,24, 16,32),
                new(false,0,16, 8,16),
                new(false,24,16, 32,16),
                new(true,16,11, 21,16, 16,21, 11,16)},
            // bookmark
            new Line[]{new(false,7,3, 25,3, 25,30, 16,24, 7,30, 7,3),
                new(true,16,7, 18,12, 22,14, 18,16, 16,21, 14,16, 10,14, 14,12)},
            new Line[]{new(true,4,0, 28,0, 28,30, 16,24, 4,30)},
            new Line[]{new(false,7,12,16,21,25,12)},
        };
        [SerializeField] Mark stamp;
        internal Mark Icon {
            set { if(stamp!=value){stamp=value;SetVerticesDirty();} }
        }

        protected override void OnPopulateMesh(VertexHelper canvas)
        {
            canvas.Clear();
            var r=GetPixelAdjustedRect();
            float scale=Mathf.Min(r.width,r.height)/32;
            if(scale<=0)return;
            var tint=color;
            var fade=new Color(tint.r,tint.g,tint.b,0f);
            float core=Mathf.Max(.39f,.92f*scale-.28f);
            float feather=core+.83f;
            void Point(Vector2 at,Color c)=>canvas.AddVert(r.center+at,c,Vector2.zero);
            foreach(var line in strokes[(int)stamp]){
                var path=line.points;
                int start=canvas.currentVertCount;
                if(line.solid){
                    // Stars have concave shoulders. A centre fan keeps those notches open.
                    Vector2 centre=Vector2.zero;
                    foreach(var p in path)centre+=p;
                    Point(centre*(scale/path.Length),tint);
                    for(int k=0;k<path.Length;k++)Point(path[k]*scale,tint);
                    for(int k=0;k<path.Length;k++)canvas.AddTriangle(start,start+1+k,start+1+(k+1)%path.Length);
                    continue;
                }
                bool loop=path[0]==path[path.Length-1];
                for(int k=0;k<path.Length;k++){
                    var p=path[k];
                    var a=k>0?path[k-1]:loop?path[path.Length-2]:p;
                    var b=k+1<path.Length?path[k+1]:loop?path[1]:p;
                    Vector2 tangent=((p-a).normalized+(b-p).normalized).normalized;
                    Vector2 normal=new Vector2(-tangent.y,tangent.x);
                    var side=k==0?b-p:p-a;
                    normal/=Mathf.Max(.56f,Vector2.Dot(tangent,side.normalized));
                    Point(p*scale-normal*feather,fade);Point(p*scale-normal*core,tint);
                    Point(p*scale+normal*core,tint);Point(p*scale+normal*feather,fade);
                    if(k>0)for(int j=0;j<3;j++){
                        int i=start+(k-1)*4+j;
                        canvas.AddTriangle(i,i+4,i+5);canvas.AddTriangle(i,i+5,i+1);
                    }
                }
            }
        }
    }

    // Cards and charm slots share navigation. Only the bag cards have a rising portrait and a gilt rim.
    internal sealed class BagShelfFocus : MonoBehaviour, ISelectHandler, IDeselectHandler,
        IPointerEnterHandler, IPointerExitHandler, IScrollHandler
    {
        internal BagRoom room;
        internal int row;
        RawImage hover,gilt,badge;
        Graphic streak,star;
        RectTransform portrait;
        bool pointer,focus,chosen,worn;
        float lift,rim,gleam=1,ribbon=1;
        Vector2 origin;

        internal void Bind(RawImage roll,RawImage picked,RectTransform art,RawImage bookmark,Graphic beam,Graphic point)
        {
            hover=roll;gilt=picked;portrait=art;badge=bookmark;streak=beam;star=point;
            origin=art.anchoredPosition;
            SetLight(false,0);
        }
        public void OnSelect(BaseEventData e)
        {
            if(!room||e is PointerEventData)return;
            room.BringIntoView(row);
            focus=true;
        }
        public void OnDeselect(BaseEventData e)=>focus=false;
        public void OnPointerEnter(PointerEventData e)=>pointer=true;
        public void OnPointerExit(PointerEventData e)=>pointer=false;
        public void OnScroll(PointerEventData e)=>room.Wheel(e);

        internal void Highlight(bool selected,bool saved,bool animate)
        {
            bool moving=animate&&!room.Still&&isActiveAndEnabled;
            if(!moving)rim=selected?1:0;
            if(chosen!=selected)gleam=moving&&selected?0:1;
            if(worn!=saved)ribbon=moving&&saved?0:1;
            chosen=selected;worn=saved;
            badge.gameObject.SetActive(saved);
            Paint();
        }
        void OnEnable(){if(portrait)Paint();}
        void OnDisable()
        {
            pointer=focus=false;
            if(!portrait)return;
            gleam=ribbon=1;lift=0;rim=chosen?1:0;
            Paint();
        }
        void Update()
        {
            if(!portrait)return;
            bool still=room.Still;
            float end=(pointer||focus)&&!still?1:0;
            float gold=chosen?1:0;
            if(lift==end&&rim==gold&&gleam>=1&&ribbon>=1)return;
            float dt=still?1:Mathf.Min(Time.unscaledDeltaTime,.06f);
            rim=Mathf.MoveTowards(rim,gold,dt*6.5f);
            lift=Mathf.MoveTowards(lift,end,dt*7.5f);
            gleam=Mathf.Min(1,gleam+dt*2.15f);
            ribbon=Mathf.Min(1,ribbon+dt*4);
            Paint();
        }
        void Paint()
        {
            float rise=Mathf.SmoothStep(0,1,lift);
            hover.canvasRenderer.SetAlpha(rise*(1-rim));
            gilt.canvasRenderer.SetAlpha(Mathf.SmoothStep(0,1,rim));
            float arch=gleam<1?Mathf.Sin(gleam*Mathf.PI):0;
            portrait.anchoredPosition=origin+Vector2.up*(2.6f*rise+3.1f*arch*arch);
            if(worn)badge.rectTransform.anchoredPosition=new Vector2(176.5f,-27+9*Mathf.Pow(1-ribbon,3));
            SetLight(gleam<1,arch);
        }
        void SetLight(bool live,float alpha)
        {
            streak.enabled=star.enabled=live;
            if(!live)return;
            float u=Mathf.SmoothStep(-1,1,gleam);
            var point=new Vector2(99.5f+80*u,-2.3f-16*u*u*(1.68f-.68f*Mathf.Abs(u)));
            streak.rectTransform.anchoredPosition=star.rectTransform.anchoredPosition=point;
            streak.canvasRenderer.SetAlpha(alpha*.86f);
            star.canvasRenderer.SetAlpha(alpha);
        }
    }
}
