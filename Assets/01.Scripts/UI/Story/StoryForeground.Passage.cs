using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    public sealed partial class StoryForeground
    {
        // 금실이 사라지는 검은 프레임을 피한다. 입 안쪽의 초점도 엄지와 이어진 별에 둔다.
        void Throat(VertexHelper v)
        {
            float f=hand.InsideMouth;
            if(f<.001f)return;
            float t=hand.t;
            var tint=new Color(.78f,.66f,.62f,f);
            float s=hand.Latch;
            Stamp(v,new Rect(-48+11*s,-47-8*s,2020,1180),new Rect(.084f,.019f,.82f,.648f),tint,-.82f+.14f*Sin(t*18));
        }
        void Bite(VertexHelper v)
        {
            float f=hand.InsideMouth;
            if(f<.008f)return;
            float t=hand.t;
            float movement=Ease(t,.34f,.61f);
            float close=Ease(t,.68f,.914f);
            float resist=Ease(t,1.05f,1.52f);
            float quake=Pulse(t,1.18f,.24f);
            float shaking=Sin(79*t)*quake*8;
            float separate=321-205*close+156*resist+shaking;
            float lift=3.1f*Sin(PI*resist);
            float w=2120+142*movement+89*close;
            float h=w*.282f;
            var c=new Color(.95f,.87f,.76f,f);
            float x=960-w*.5f-15*quake;
            Stamp(v,new Rect(x,541-h-separate+6*shaking*.34f,w,h),new Rect(0,.5f,1,.5f),c,lift);
            Stamp(v,new Rect(x,541+separate+36,w,h),new Rect(0,0,1,.5f),c,-lift);
        }

        // 뒤꿈치를 먼저 딛고 나서 앞꿈치에 무게를 싣는다.
        static void Boot(VertexHelper v,bool front,Vector2 heel,float scale,float angle,float air,float weight)
        {
            var pin=front?new Vector2(331,808):new Vector2(1254-836,807);
            var box=new Rect(0,0,836*scale,941*scale);
            var delta=(pin-new Vector2(418,470.5f))*scale;
            var a=angle*Deg2Rad;
            box.center=heel-new Vector2(Cos(a)*delta.x-Sin(a)*delta.y,Sin(a)*delta.x+Cos(a)*delta.y);
            var uv=new Rect(front?0:.5f,0,.5f,1);
            var cast=new Rect(heel.x-(front?218:364)*scale,heel.y-56*scale+air,box.width,127*scale);
            var shadow=new Color(.14f,.025f,.006f,.29f+.45f*weight);
            Stamp(v,cast,uv,shadow,2);
            var touch=cast;touch.height*=.75f;touch.y+=27*scale;
            Stamp(v,touch,uv,new Color(.016f,.008f,.005f,.61f*weight),2);
            Color tint=front?new Color(1,.97f,.94f):new Color(.91f,.85f,.76f);
            Stamp(v,box,uv,tint,angle);
        }

        void FirstStep(VertexHelper v)
        {
            float t=hand.t;
            float foot=Ease(t,.04f,.72f);
            float land=Ease(t,.69f,.93f);
            float load=Pulse(t,.77f,.127f);
            float leave=Ease(t,.62f,1.19f);
            float tail=Ease(t,.91f,1.61f);
            float settle=Ease(t,1.56f,1.79f);
            float y=Sin(PI*foot);
            float arc=Sin(PI*tail);
            var leading=new Vector2(911+60*foot,448+124*foot-y*94+4*load);
            var following=new Vector2(821-132*tail,458+193*tail-102*arc);
            if(tail<.54f)Boot(v,false,following,.64f+.27f*tail,4*leave-3*arc+3*settle,102*arc,1-arc);
            Boot(v,true,leading,.577f+.203f*foot,-5.5f*y-6*foot+6*land+1.8f*load,94*y,land);
            if(tail>=.54f)Boot(v,false,following,.64f+.27f*tail,4*leave-3*arc+3*settle,102*arc,1-arc);
        }
    }
}
