using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    // 승리 화면의 두 번째 장면. 가방 확장과 마나 지급은 기존 정산 경로에서 처리.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class LevelUpView : MaskableGraphic
    {
        public const float Duration=2.54f;
        [SerializeField] RectTransform compass;
        [SerializeField] TMP_Text heading, previous, current, gains;
        [SerializeField] CanvasGroup content;
        float seconds, opacity, rewardHalfWidth;
        int cue;
        bool reduced;

        static float Fade(float t,float start,float span)=>SmoothStep(0,1,(t-start)/span);
        internal static float Envelope(float t)=>Fade(t,0,.26f)*(1-Fade(t,Duration-.28f,.28f));

        internal void Begin(int from,int to,int cells,int mana)
        {
            previous.text=$"Lv. {from}";
            current.text=$"Lv. {to}";
            string slots=cells>0?$"가방 확장  <color=#FFCF78>+{cells}칸</color>":"";
            string mp=mana>0?$"최대 마나  <color=#87E8DB>+{mana}</color>":"";
            gains.text=cells>0 && mana>0?slots+"    <color=#BE9459>·</color>    "+mp:slots+mp;
            cue=0;
            gameObject.SetActive(true);
            rewardHalfWidth=gains.text.Length==0?0:gains.preferredWidth*.5f+40;
        }

        internal void Sample(float t,UiRoot root)
        {
            var sound=root.style.sounds;
            var clips=sound.items;
            reduced=root.reduceMotion;
            seconds=reduced?1.6f:t;
            opacity=reduced?1:Envelope(t);
            content.alpha=opacity;
            if(cue==0){
                if(!reduced)root.PlayAccent(clips?.air,.34f);
                cue++;
            }
            if(cue==1 && seconds>=.56f){
                root.PlayAccent(clips?.gleam?clips.gleam:sound.expand,.82f);
                cue++;
            }
            if(cue==2 && seconds>=.94f){
                if(!reduced)root.PlayAccent(clips?.bell,.31f);
                cue++;
            }

            float rise=Fade(seconds,0,.5f);
            float hit=reduced?0:Pulse(seconds,.64f,.24f);
            compass.localRotation=Quaternion.Euler(0,0,-38*(1-rise));
            compass.localScale=Vector3.one*(.72f+.28f*rise+.065f*hit);
            heading.alpha=Fade(seconds,.14f,.29f);
            previous.alpha=Fade(seconds,.35f,.22f);
            current.alpha=Fade(seconds,.51f,.16f);
            current.rectTransform.localScale=Vector3.one*(.84f+.16f*current.alpha+.13f*hit);
            gains.alpha=Fade(seconds,.82f,.25f);
            gains.rectTransform.anchoredPosition=new Vector2(0,-154-10*(1-gains.alpha));
            SetVerticesDirty();
        }

        static float Pulse(float t,float at,float span)=>1-SmoothStep(0,1,Abs(t-at)/span);

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if(opacity<=0)return;
            float t=seconds;
            var gold=new Color(1,.74f,.34f,1);
            var amber=new Color(1,.46f,.1f,1);
            var hot=new Color(1,.92f,.68f,1);
            Color Ink(Color c,float a){c.a=Clamp01(a*opacity);return c;}
            void Line(Vector2 a,Vector2 b,float width,Color start,Color end)
            {
                Vector2 n=Vector2.Perpendicular(b-a).normalized*(width*.5f);
                int k=vh.currentVertCount;
                vh.AddVert(a-n,start,Vector2.zero);vh.AddVert(a+n,start,Vector2.zero);
                vh.AddVert(b+n,end,Vector2.zero);vh.AddVert(b-n,end,Vector2.zero);
                vh.AddTriangle(k,k+1,k+2);vh.AddTriangle(k,k+2,k+3);
            }
            void Glow(Vector2 p,float w,float h,Color color,int count=24)
            {
                int k=vh.currentVertCount;
                vh.AddVert(p,color,Vector2.zero);
                var edge=count>=24?Color.clear:new Color(color.r,color.g,color.b,0);
                for(int i=0;i<count;i++){
                    float angle=2*PI*i/count;
                    vh.AddVert(p+new Vector2(w*Cos(angle),h*Sin(angle)),edge,Vector2.zero);
                    vh.AddTriangle(k,k+i+1,k+(i+1)%count+1);
                }
            }
            void Spark(Vector2 p,float size,float strength)
            {
                Glow(p,size*2.6f,size*2.6f,Ink(amber,.23f*strength),10);
                Glow(p,size*1.8f,1.7f,Ink(gold,strength),8);
                Glow(p,1.9f,size,Ink(gold,strength),8);
                Glow(p,2.6f,2.6f,Ink(hot,strength),6);
            }

            // 나침반의 눈금과 숫자가 바뀌는 순간의 빛
            var origin=new Vector2(0,178);
            float hit=reduced?0:Pulse(t,.64f,.34f);
            float reach=Fade(t,.04f,.58f);
            Glow(new Vector2(0,-24),840,508,Ink(new Color(.039f,.022f,.024f),.92f),48);
            Glow(origin,550,333,Ink(new Color(.8f,.46f,.17f),.14f+hit*.09f),48);
            Glow(origin,184,184,Ink(new Color(.95f,.56f,.17f),.24f+.3f*hit),40);
            Glow(origin,330,8,Ink(gold,hit*.45f));
            Vector2 Ray(float a)=>new(Cos(a),Sin(a));
            for(int i=0;i<96;i++){
                float a=i*PI/48;
                Vector2 v=Ray(a);
                float light=Fade(reach,Abs(v.x)*.64f,.36f);
                if(light<=0)continue;
                var ring=Ink(gold,.45f*light);
                Line(origin+v*74,origin+Ray(a+PI/48)*74,1,ring,ring);
                if(i%2==0){
                    bool major=i%12==0;
                    Line(origin+v*78,origin+v*(major?88:82),major?2:1,Ink(gold,light*(major?.96f:.55f)),ring);
                }
                if(hit>0){
                    float length=103+(i*71%85);
                    Line(origin+v*66,origin+v*length,1+i%4,Ink(gold,.23f*hit),Ink(amber,0));
                }
            }
            for(int s=-1;s<=1;s+=2){
                float sweep=Fade(t,.2f,.54f);
                Vector2 p=new(s*161,37);
                Line(p,new Vector2(s*(161+286*sweep),37),1.35f,Ink(gold,.92f*sweep),Ink(amber,0));
                Spark(p,4.6f,sweep);
                if(sweep<1)Spark(new Vector2(s*(161+286*sweep),37),8,Sin(PI*sweep));
            }

            float flight=Fade(t,.39f,.24f);
            Vector2 tip=new(Lerp(-29,29,flight),-54);
            Line(new Vector2(-30,-54),tip,2.4f,Ink(gold,.4f*flight),Ink(hot,flight));
            for(int s=-1;s<=1;s+=2)
                Line(tip,tip+new Vector2(-11,s*10),2.4f,Ink(hot,flight),Ink(gold,flight));
            if(hit>0){
                Glow(new Vector2(121,-54),135,53,Ink(amber,.33f*hit));
                Spark(new Vector2(176,-35),14,hit);
            }
            // 글자 폭에 맞춰 배경을 펼치고 양끝을 흐리게 처리
            if(rewardHalfWidth>0 && gains.alpha>0){
                float a=gains.alpha;
                float y=gains.rectTransform.anchoredPosition.y;
                float half=rewardHalfWidth*(.8f+.2f*a);
                var shadow=new Color(.082f,.041f,.034f);
                var panel=Ink(shadow,.93f*a);
                Line(new Vector2(-half,y),new Vector2(half,y),64,panel,panel);
                for(int s=-1;s<=1;s+=2){
                    float end=s*(half+122);
                    Line(new Vector2(s*half,y),new Vector2(end,y),64,panel,Ink(shadow,0));
                    for(int j=-1;j<=1;j+=2){
                        float edge=y+32*j;
                        Line(new Vector2(0,edge),new Vector2(end,edge),1.3f,Ink(gold,.68f*a),Ink(amber,0));
                    }
                    Spark(new Vector2(s*half,y),4,.66f*a);
                }
            }
            if(reduced)return;
            for(int i=0;i<54;i++){
                float life=(t-.09f-(i*31%59)*.022f)/1.24f;
                if(life<=0 || life>=1)continue;
                float x=(i%2==0?1:-1)*(88+i*73%306+life*62);
                float y=66+i*61%110+life*(55+i%8*15);
                float a=Sin(life*PI);
                var point=new Vector2(x,y);
                if(i%9==0)Spark(point,5,a);
                else{
                    Glow(point,6,6,Ink(amber,.26f*a),6);
                    Glow(point,1.1f+i%3*.48f,2.4f,Ink(hot,.92f*a),6);
                }
            }
        }
    }
}
