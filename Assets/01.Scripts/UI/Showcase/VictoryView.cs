using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    // A single overlay above the preview arena. It has no role in calculating rewards.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class VictoryView : MaskableGraphic
    {
        public CanvasGroup heading, earnings;
        public TMP_Text title, gold, experience;
        public AnimationCurve unfold=AnimationCurve.EaseInOut(0,0,1,1);
        public const float Duration=2.24f;
        float reveal=1, shade=1, curtain, time=-1;

        public void Bind(string title,string coins,string xp)
        {
            this.title.text=title;
            gold.text=coins;
            experience.text=xp;
        }

        public void Sample(float seconds,bool reduced)
        {
            time=reduced?-1:seconds;
            float t=reduced?1:seconds;
            float appear=unfold.Evaluate(Mathf.Clamp01(t/.48f));
            shade=Mathf.SmoothStep(0,1,t/.31f);
            reveal=Mathf.SmoothStep(0,1,(t-.06f)/.53f);
            curtain=Mathf.SmoothStep(0,1,(t-1.94f)/.30f);
            heading.alpha=appear*(1-curtain);
            earnings.alpha=Mathf.SmoothStep(0,1,(t-.28f)/.33f)*(1-curtain);
            heading.transform.localScale=Vector3.one*(.89f+.11f*appear);
            ((RectTransform)heading.transform).anchoredPosition=Vector2.down*(1-appear)*14;
            ((RectTransform)earnings.transform).anchoredPosition=Vector2.down*(1-earnings.alpha)*7;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            void Quad(Vector2 a,Vector2 b,Vector2 c,Vector2 d,Color start,Color end)
            {
                int n=vh.currentVertCount;
                vh.AddVert(a,start,Vector2.zero);vh.AddVert(b,start,Vector2.zero);
                vh.AddVert(c,end,Vector2.zero);vh.AddVert(d,end,Vector2.zero);
                vh.AddTriangle(n,n+1,n+2);vh.AddTriangle(n,n+2,n+3);
            }
            Color Ink(float alpha)=>Color.Lerp(new Color(.061f,.036f,.045f,alpha*shade),new Color(.034f,.021f,.026f,1),curtain);
            var bounds=rectTransform.rect.size;
            if(canvas && canvas.rootCanvas.renderMode!=RenderMode.WorldSpace)
                bounds=((RectTransform)canvas.rootCanvas.transform).rect.size;
            float width=bounds.x*.5f;
            float height=bounds.y*.5f;
            for(int sign=-1;sign<=1;sign+=2){
                void Band(float y,float h,float a,float b)=>Quad(new Vector2(-width,y*sign),new Vector2(width,y*sign),
                    new Vector2(width,h*sign),new Vector2(-width,h*sign),Ink(a),Ink(b));
                Band(0,145,.96f,.89f);
                Band(145,355,.89f,.67f);
                Band(355,height,.67f,.95f);
            }
            float intensity=(1-curtain)*reveal;
            Color brass=new Color(.96f,.74f,.39f,.89f*intensity);
            Color faded=new Color(.93f,.58f,.29f,0);
            // Draw the reflected light and the short burst of dust behind the leather in one mesh.
            void Glow(Vector2 center,Vector2 size,Color light,int sides)
            {
                int n=vh.currentVertCount;
                vh.AddVert(center,light,Vector2.zero);
                light.a=0;
                for(int i=0;i<sides;i++){
                    float a=2*Mathf.PI*i/sides;
                    vh.AddVert(center+new Vector2(size.x*Mathf.Cos(a),size.y*Mathf.Sin(a)),light,Vector2.zero);
                    vh.AddTriangle(n,n+1+i,n+1+(i+1)%sides);
                }
            }
            Glow(new Vector2(0,40),new Vector2(580,221),new Color(.79f,.36f,.08f,.24f*intensity),40);
            if(time>0 && time<2.1f){
                for(int i=0;i<32;i++){
                    float life=(time-.18f-(i*17%31)*.023f)/1.21f;
                    if(life<=0 || life>=1)continue;
                    float alpha=Mathf.Sin(life*Mathf.PI)*intensity;
                    float x=(i%2==0?1:-1)*(84+(i*97%338)+life*41);
                    float y=72+(i*47%76)+life*(32+i%6*8);
                    float r=.78f+(i%5)*.28f;
                    var p=new Vector2(x,y);
                    Glow(p,Vector2.one*(r*4),new Color(1,.51f,.11f,.16f*alpha),8);
                    Glow(p,new Vector2(r,r*1.35f),new Color(1,.84f,.53f,.92f*alpha),6);
                }
            }
            void Diamond(float x,float y,float size)
            {
                Quad(new Vector2(x-size,y),new Vector2(x,y+size*1.45f),
                     new Vector2(x+size,y),new Vector2(x,y-size*1.45f),brass,
                     new Color(.76f,.46f,.20f,intensity));
            }
            for(int s=-1;s<=1;s+=2){
                void Rule(float from,float to,float y)
                {
                    float x=Mathf.Lerp(from,to,reveal)*s;
                    Quad(new Vector2(from*s,y-.65f),new Vector2(from*s,y+.65f),
                        new Vector2(x,y+.45f),new Vector2(x,y-.45f),brass,faded);
                }
                Rule(189,363,-124);
                Diamond(179*s,-124,2);
            }
            Diamond(0,-124,3);
        }
    }
}
