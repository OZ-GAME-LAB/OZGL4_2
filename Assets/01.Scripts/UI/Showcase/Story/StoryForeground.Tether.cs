using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    public sealed partial class StoryForeground
    {
        // 8층. 가방 쪽부터 끈이 팽팽해지고 버클이 먼저 들린 뒤 소매가 당겨진다.
        // 화면 왼쪽은 가방에 고정된 단면, 오른쪽은 손목 아래로 들어가는 끝이다.
        readonly struct Ribbon
        {
            internal readonly Vector2 p,dir,n;
            internal readonly float lift,light;

            internal Ribbon(float u,float t,Vector2 wrist)
            {
                float strength=HuntShot.PullStrength(t+.095f*(1-u));
                float follow=HuntShot.PullStrength(t-.115f+.076f*(1-u));
                float bend=Sin(u*PI);
                float s=Sin((u-.06f)*PI*2),c=Cos((u-.06f)*PI*2);
                float wave=221*(1-strength)-37*follow;
                float fall=62+48*strength;
                float phase=Sin((u*.74f+.15f)*PI);
                float span=wrist.x+154;
                lift=bend*(12+83*strength-6*follow);
                float dx=span+wave*.53f*(PI*Cos(PI*u)*s+2*PI*bend*c);
                float dy=wrist.y-768-(wave*.69f+fall)*PI*Cos(PI*u)+wave*1.7f*c;
                dir=new Vector2(dx,dy).normalized;
                light=.63f+.28f*phase+.13f*c+.17f*strength;
                float width=53+21*u+10*strength-15*Abs(s)*bend*(1-strength);
                n=new Vector2(-dir.y,dir.x)*width;
                p=new Vector2(-154+span*u+wave*.53f*bend*s,
                    Lerp(768,wrist.y,u)-(wave*.69f+fall)*bend+wave*.27f*(s+.368f));
            }

            internal Vector2 At(float side)=>p+side*n;
        }

        static void LeatherFace(VertexHelper v,Vector2 a,Vector2 b,Vector2 c,Vector2 d,Color left,Color right)
        {
            int i=v.currentVertCount;
            v.AddVert(new Vector2(a.x-960,540-a.y),left,Vector2.zero);
            v.AddVert(new Vector2(b.x-960,540-b.y),left,Vector2.zero);
            v.AddVert(new Vector2(c.x-960,540-c.y),right,Vector2.zero);
            v.AddVert(new Vector2(d.x-960,540-d.y),right,Vector2.zero);
            v.AddTriangle(i,i+1,i+2);v.AddTriangle(i,i+2,i+3);
        }

        static void ScoutStill(VertexHelper v)
        {
            const float z=HuntShot.ScoutScale;
            var foot=HuntShot.ScoutFoot;
            var body=new Rect(foot.x-232*z,foot.y-853*z,444*z,887*z);
            const float width=444f/1774;
            var mirror=new Rect(body.x,foot.y-3,body.width,body.height*.39f);
            Stamp(v,mirror,new Rect(0,1,width,-1),new Color(.121f,.145f,.16f,.57f),0);
            Stamp(v,body,new Rect(0,0,width,1),new Color(.858f,.858f,1),0);
        }

        // 뒷면의 긴 끈이 손가락 사이로 들어갔다가, 피 묻은 손등을 한 번만 훑는다.
        static void Rinse(VertexHelper v,Rect uv,float t,string layer,bool still)
        {
            float lift=Ease(t,.01f,.746f);
            if(lift<=.001f)return;
            float touch=Pulse(t,1.293f,.173f);
            float turn=Ease(t,1.61f,2.21f);
            float pause=still?0:Sin(t*3.89f)*2.13f;
            float angle=9.4f-9.9f*lift+1.444f*touch-1.39f*turn;
            float w=2104+54*turn;
            const float ratio=941f/1672f;
            var wrist=new Vector2(1451-453*lift+37*touch-16*turn,1494-965*lift-57*Sin(lift*PI)+pause+18*touch);
            Vector2 At(float x,float y)=>wrist+SpinAround(new Vector2(w*(x-.373f),w*ratio*(y-.393f)),angle);
            if(layer=="predRinse"){
                Joint(v,uv,wrist.x,wrist.y,w,ratio,.373f,.393f,angle,new Color(.93f,.942f,1));return;
            }
            float swing=Pulse(t,1.074f,.146f);
            float stroke=Ease(t,.736f,1.29f);
            float off=Ease(t,1.487f,1.952f);
            float entry=Ease(t,.51f,1.087f);
            float bend=stroke*(1-off);
            float slip=Ease(t,1.666f,2.374f);
            float curl=Pulse(t,1.691f,.103f);
            var gap=At(.272f,.277f);
            var edge=Vector2.Lerp(At(.25f,.50f),gap,entry)+new Vector2(-388*slip,-105*slip);
            if(layer=="predWaterLoop"){
                // 손등과 손바닥 사이로 끈이 이어진다.
                var coil=new Bend(new Vector2(-182,917+42*slip),
                    new Vector2(316,871-225*entry+334*slip),
                    edge+new Vector2(-267-85*swing,559-118*entry+154*slip),edge);
                CelStrap(v,coil,1-Ease(t,1.931f,2.474f),64,35,t,0);
                return;
            }
            if(bend<=.01f)return;
            var end=At(.451f,.49f);
            var strip=new Bend(edge,edge+new Vector2(56,-42-104*swing-65*curl),
                end+new Vector2(-248,-66+32*touch-177*curl),end);
            CelStrap(v,strip,bend,34,44,t,1);
        }

        static void CelStrap(VertexHelper v,in Bend curve,float end,float width,float tip,float t,int face)
        {
            const int count=54;
            float flare=.47f+.36f*Pulse(t,1.22f,.17f);
            for(int k=0;k<count;k++){
                float u=k/(float)count,b=Min(end,(k+1)/(float)count);
                if(u>=end)return;
                var p=curve.At(u);var q=curve.At(b);
                var left=curve.Slope(u);var right=curve.Slope(b);
                var n=new Vector2(-left.y,left.x)*Lerp(width,tip,u);
                var m=new Vector2(-right.y,right.x)*Lerp(width,tip,b);
                float roll=face==0?1-.335f*Sin(PI*u):.74f+.26f*Cos(PI*u);
                float g=face==0?.72f+.18f*Cos(13*u):roll+.14f*Sin(12*u);
                Color shade=new Color(.037f,.013f,.031f);
                void Stripe(float a,float d,Color color){
                    LeatherFace(v,p+a*n,p+d*n,q+d*m,q+a*m,color,color);
                }
                Stripe(-1.065f,1.16f,shade);
                Stripe(-.976f,.962f,new Color(.34f*g,.076f*g,.042f*g));
                Stripe(-.945f,-.865f,new Color(.75f*g,.25f*g,.065f*g));
                Stripe(-.875f,-.56f,new Color(.46f*g,.091f*g,.043f*g));
                Stripe(.697f,.96f,new Color(.163f*g,.043f,.031f));
                if((k&1)!=0){
                    var c=new Color(.91f*g,.53f*g,.223f*g);
                    Stripe(-.73f,-.662f,c);Stripe(.579f,.641f,c);
                }
                if(face!=0 && end-u<.11f){
                    var wet=new Color(.208f,.012f,.023f);
                    Stripe(-.94f,.952f,wet);
                    if(end-u<.049f)Stripe(-.969f,.59f,new Color(.35f,.025f,.031f));
                    Stripe(-.91f,-.835f,new Color(flare,.193f,.09f));
                }
            }
        }

        // 당김 전후로 같은 끈이다. 다음 컷에서 손가락이 닿는 판과 양옆의 박음질을
        // 그대로 쓰되 장식은 단단하게, 가죽만 손목과 무릎의 곡면을 따라 휜다.
        static void LapBelt(VertexHelper v,float t)
        {
            var wrist=HuntShot.CaughtRight(t,out _)+new Vector2(445,329);
            float strain=HuntShot.PullStrength(t+.067f);
            float latch=.506f-.108f*strain+.035f*HuntShot.PullStrength(t-.058f);
            const int steps=96;
            static Vector2 UV(Vector2 p)=>new Vector2(p.x/960,1-p.y/540);
            static Vector2 ScreenPoint(Vector2 p)=>new Vector2(p.x-960,540-p.y);
            static void Face(VertexHelper dst,int i)
            {
                dst.AddTriangle(i,i+1,i+2);dst.AddTriangle(i+2,i+1,i+3);
            }
            void Belt(bool shadow)
            {
                // 원단을 교대로 뒤집어 솔기가 이음매에서 끊기지 않도록 한다.
                for(int i=0;i<=steps;i++){
                    float u=i/(float)steps;
                    var p=new Ribbon(u,t,wrist);
                    float f=PingPong(i/12f,1);
                    float shade=.71f+.27f*p.light+.09f*strain;
                    float occluded=Pulse(u,latch+.012f,.061f);
                    float reflection=Pulse(u,.44f-.15f*strain,.21f);
                    float cast=shadow?1:0;
                    var offset=cast*new Vector2(12+12*strain,21+p.lift);
                    var c=shadow?new Color(.018f,.014f,.066f,.7f-.26f*strain):
                        new Color(1.05f+.18f*reflection,.93f+.11f*reflection,.97f+.05f*strain);
                    if(!shadow){c*=shade*(1-.54f*occluded);c.a=1;}
                    int j=v.currentVertCount;
                    // 빛을 받는 윗면과 옆 단면. x에 따라 굽어진 원단의 양쪽 가장자리를 추적한다.
                    var near=Vector2.Lerp(new Vector2(34,209),new Vector2(154,272),f);
                    var far=Vector2.Lerp(new Vector2(4,261),new Vector2(118,325),f);
                    near.y-=5.4f*4*f*(1-f);far.y-=3.6f*4*f*(1-f);
                    v.AddVert(ScreenPoint(p.At(-1)+offset),c,UV(near));
                    v.AddVert(ScreenPoint(p.At(1.06f)+offset),c,UV(far));
                    if(i>0)Face(v,j-2);
                }
            }
            Belt(true);Belt(false);

            var loop=new Ribbon(latch,t,wrist);
            float roll=Atan2(loop.dir.y,loop.dir.x)-.206f*HuntShot.PullStrength(t-.02f);
            var along=new Vector2(Cos(roll),Sin(roll));
            var across=new Vector2(-along.y,along.x);
            var center=loop.p+loop.n*.04f;
            float light=.78f+.11f*loop.light+.09f*strain+.29f*(Pulse(t,.43f,.052f)+Pulse(t,.746f,.047f));
            var face=new Color(light,.976f*light,.99f*light);
            // 판의 바닥을 네 귀퉁이의 리벳에 맞추고, 두꺼운 단면은 끈 위로 올린다.
            Vector2 Plate(Vector2 a){
                Vector2 e=a-new Vector2(231,360);
                float x=(e.x*.61f+e.y)/114;
                float y=(e.y-.735f*e.x)/82;
                return center+along*(x*151)+across*(y*loop.n.magnitude*2.24f);
            }
            int pivot=v.currentVertCount;
            v.AddVert(ScreenPoint(center),face,UV(new Vector2(231,360)));
            void Edge(float x,float y){
                var pt=new Vector2(x,y);
                var j=v.currentVertCount;
                v.AddVert(ScreenPoint(Plate(pt)),face,UV(pt));
                if(j>pivot+1)v.AddTriangle(pivot,j-1,j);
            }
            Edge(158,347);Edge(185,331);Edge(189,326);Edge(222,309);
            Edge(228,309);Edge(237,313);Edge(281,348);Edge(284,356);
            Edge(304,371);Edge(305,379);Edge(247,415);Edge(239,415);
            Edge(158,355);Edge(158,347);
        }
    }
}
