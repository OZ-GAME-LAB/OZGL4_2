using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    public sealed partial class StoryForeground
    {
        // 11층의 손목과 길 위에 풀어 둔 끈. 첫 대화 때 걸어 준 가죽의 실밥과 고리를 그대로 쓴다.
        readonly struct Bend
        {
            readonly Vector2 from,c1,c2,to;
            internal Bend(Vector2 a,Vector2 b,Vector2 c,Vector2 d){from=a;c1=b;c2=c;to=d;}
            internal Vector2 At(float u)
            {
                float s=1-u;
                return s*s*s*from+3*s*s*u*c1+3*s*u*u*c2+u*u*u*to;
            }
            internal Vector2 Slope(float u)
            {
                float s=1-u;
                return (s*s*(c1-from)+2*s*u*(c2-c1)+u*u*(to-c2)).normalized;
            }
        }

        // 진행 방향을 따라 결을 이어 놓는다. 고리는 끈의 접선 방향으로 돌아간다.
        static void RedHide(VertexHelper v,in Bend curve,float head,float w1,float w2,float tiles,
            float phase,float height,float light,float crown=0,float ring=-1)
        {
            if(head<=.001f)return;
            int pieces=Max(10,CeilToInt(head*tiles*11));
            for(int k=0;k<2;k++){
                bool shadow=k==0;
                for(int i=0;i<=pieces;i++){
                    float u=head*i/pieces;
                    float f=Sin(PI*u);
                    var d=curve.Slope(u);
                    float width=Lerp(w1,w2,u)*(1+.075f*crown*f);
                    var n=new Vector2(-d.y,d.x)*(width+(shadow?2.7f:0));
                    var pos=curve.At(u);
                    float exposure=light*(1-.27f*crown+.39f*crown*f+.06f*Cos(u*14+phase));
                    float sample=16+278*PingPong(u*tiles+phase,1);
                    if(shadow)pos+=new Vector2(2+height*.078f,4+height*(.08f+.92f*f));
                    int j=v.currentVertCount;
                    for(int side=0;side<2;side++){
                        var p=pos+(2*side-1)*n;
                        var uv=new Vector2(sample/1672,1-(640-.041f*sample+103*side)/941);
                        float g=(side==0?1:.78f)*exposure*(1-.53f*Ease(p.y,769,1100));
                        var color=shadow?new Color(.008f,.011f,.032f,.64f-.27f*Clamp01(height*.019f)):
                            new Color(.92f*g,.88f*g,1.05f*g);
                        v.AddVert(new Vector2(p.x-960,540-p.y),color,uv);
                    }
                    if(i>0){v.AddTriangle(j-2,j-1,j);v.AddTriangle(j,j-1,j+1);}
                }
            }
            if(ring<0 || ring>head-.027f)return;
            var c=curve.At(ring);
            var dir=curve.Slope(ring);
            float h=Lerp(w1,w2,ring)*2.92f;
            var uvRing=Rect.MinMaxRect(417/1672f,1-755/941f,532/1672f,1-599/941f);
            var b=new Rect(c.x-h*.37f,c.y-h*.5f,h*.74f,h);
            Stamp(v,b,uvRing,new Color(.89f,.9f,.98f),Atan2(dir.y,dir.x)*Rad2Deg+4);
        }

        // 앞에 걸린 두 바퀴가 따로 빠지도록 손목 앞/뒤를 나누어 그린다.
        static void Unwrap(VertexHelper v,Rect uv,float t,string layer)
        {
            float tug=Pulse(t,HuntShot.Peel+.12f,.114f);
            float pull=Ease(t,HuntShot.Peel+.035f,HuntShot.SlipFree);
            float catchUp=Pulse(t,.806f,.105f);
            float release=Ease(t,.93f,1.194f);
            float watch=Ease(t,1.24f,1.74f);
            float slack=Ease(t,1.762f,2.277f);
            float jerk=Pulse(t,1.174f,.12f);
            float a=-1.14f*tug-.75f*catchUp+1.8f*jerk+3.38f*watch+1.24f*slack;
            var pivot=new Vector2(1240-32*tug-37*catchUp+92*release-99*watch+86*slack,
                563+18*tug+12*catchUp-37*jerk-16*watch+105*slack);
            const float w=2472,ratio=941f/1672f;
            Vector2 At(float u,float y)=>pivot+SpinAround(new Vector2((u-.677f)*w,(y-.574f)*w*ratio),a);
            if(layer=="predRightCuff"){
                Joint(v,uv,pivot.x,pivot.y,w,ratio,.677f,.574f,a,new Color(.91f,.96f,1));
                return;
            }
            if(layer=="predLeftCuff"){
                float reach=Ease(t,.024f,.494f),back=Ease(t,.45f,.79f),lower=Ease(t,1.03f,1.64f);
                if(reach==0 || lower>=1)return;
                var tips=new Vector2(-107+863*reach-93*back-442*lower,
                    1266-544*reach-88*Sin(reach*PI)-72*back+698*lower);
                Joint(v,uv,tips.x,tips.y,1233,ratio,.785f,.328f,
                    6+2*reach-16*back-5*lower,new Color(.89f,.92f,1),33+34*back);
                return;
            }
            var lower1=At(.662f,.749f);
            var upper1=At(.756f,.563f);
            var lower2=At(.622f,.722f);
            var upper2=At(.727f,.471f);
            float slide=2.52f*pull;
            if(layer=="predLead"){
                float tension=tug+.32f*catchUp;
                float free=Ease(t,.92f,1.43f);
                var lead=new Bend(new Vector2(-164,775-83*tension+199*free),
                    new Vector2(466,822-245*tension+173*free),lower1+new Vector2(-385,-100-53*tension+67*free),
                    lower1+new Vector2(53,-24-15*tension));
                RedHide(v,lead,1-free,52,42,5.6f,slide,19+8*tension,1,.15f,.66f-.94f*pull);
                var back1=new Bend(upper1,At(.783f,.68f),At(.711f,.778f),lower2);
                RedHide(v,back1,1-Ease(t,.66f,.80f),44,49,1.52f,slide,6,.71f);
                return;
            }
            float spin=Pulse(t,.489f,.118f);
            float spin2=Pulse(t,.842f,.123f);
            var loop2=new Bend(lower2,At(.583f,.583f)+new Vector2(-41*spin,-33*spin),
                At(.68f,.401f)+new Vector2(-54*spin,-34*spin),upper2);
            RedHide(v,loop2,1-Ease(t,.396f,.678f),42,44,2.4f,slide+.43f,9+15*spin,1.23f,1);
            var loop1=new Bend(lower1,At(.613f,.64f)+new Vector2(-44*spin2,-36*spin2),
                At(.706f,.476f)+new Vector2(-26*spin2,-65*spin2),upper1);
            RedHide(v,loop1,1-Ease(t,.719f,HuntShot.SlipFree),46,42,2.06f,slide,11+21*spin2,1.18f,1);
        }

        static void RoadArm(VertexHelper v,Rect uv,float t,string layer,float phase,bool still)
        {
            bool sling=phase>=2,blade=phase>=1;
            if(layer=="predNeck"){
                // 끈을 주워 올리는 중에도 칼은 남아 있다. 팔이 고리 속으로 들어가야 힘이 풀린다.
                float drop=sling?Ease(t,HuntShot.LowerSteel,1.617f):0;
                if(drop>=1)return;
                float tremor=still?0:(1-drop)*(3.1f*Sin(t*37)+1.6f*Cos(t*82));
                float pressure=sling?Pulse(t,.86f,.25f):still?0:Pulse(t,.149f,.134f);
                float draw=still?0:Sin(t*3.3f)*5+Sin(t*1.13f)*6;
                float roll=-1.1f-3.7f*pressure-16.2f*drop+tremor*.111f;
                Joint(v,uv,1524-34*pressure+303*drop+tremor,717-34*pressure+916*drop+draw,
                    2496,941f/1671f,.658f,.465f,roll,new Color(.81f,.87f,1));
                return;
            }

            var bag=new HuntShot.RoadBag(t,sling,blade);
            if(bag.exit>.997f)return;
            float turn=-9-13*Ease(t,.76f,1.1f)+17*bag.pick-34*bag.exit;
            float width=1457+415*bag.pick+1236*bag.exit;
            if(layer=="predThrough"){
                if(t<.086f)return;
                Joint(v,uv,bag.hand.x,bag.hand.y,width,.5628f,.457f,.583f,turn,
                    new Color(.91f,.92f,1),21+24*bag.pick);
                return;
            }
            bool back=layer=="predSlingBack";
            float thread=sling?Ease(t,.421f,.741f):0;
            float wear=sling?Ease(t,.71f,1.39f):0;
            float land=blade?1:Ease(t,.355f,.685f);
            float slap=blade?0:Pulse(t,.621f,.092f);
            float rise=blade?0:1-Ease(t,.071f,.574f);
            var crown=bag.Loop(426,165);
            var foot=bag.Loop(451,255);
            var resting=new Vector2(1114-82*rise+38*slap,747-583*rise-53*slap);
            // 장갑 원화의 윤곽선 양쪽을 짚는다. 손바닥을 통과하면 고리가 소매까지 내려온다.
            Vector2 OnGlove(float x,float y)=>bag.hand+SpinAround(new Vector2((x-.457f)*width,(y-.583f)*width*.5628f),turn);
            var underThumb=OnGlove(.574f-.129f*wear,.666f+.242f*wear);
            var overPalm=OnGlove(.439f-.134f*wear,.348f+.227f*wear);
            var outEdge=Vector2.Lerp(resting,underThumb,thread);
            var inEdge=Vector2.Lerp(foot,overPalm,thread);
            var arch=SpinAround(new Vector2(68,-46)*(width/1457),turn);
            float size=bag.scale/1.36f;
            float tension=1-bag.pick;
            float slack=1-thread;
            if(back){
                var inside=new Bend(crown,crown+new Vector2(67+67*land,141*tension-39),
                    Vector2.Lerp(outEdge+new Vector2(47,-36-116*rise),underThumb-arch+new Vector2(52,63),thread),outEdge);
                RedHide(v,inside,1,18*size,22*size,3.43f,.03f,5+22*(1-land),.83f,.85f);
                if(thread>.01f){
                    var backToBag=new Bend(inEdge,inEdge-arch*.85f*thread,foot+new Vector2(9,68*thread),foot);
                    RedHide(v,backToBag,1,24*size,22*size,2.31f,.06f,7,1,.61f);
                }
            }else{
                var side=Vector2.Lerp(outEdge+new Vector2(-16,59+28*slap+153*rise),underThumb+arch*1.64f,thread);
                var top=Vector2.Lerp(foot+new Vector2(72,194-76*rise),overPalm+arch*1.57f,thread);
                var outside=new Bend(outEdge,side,top,inEdge);
                RedHide(v,outside,1,(22-3*slack)*size,(24-2*slack)*size,3.58f,.49f-thread*.4f,
                    7+10*thread+12*rise,1.13f,.94f,.438f-.112f*wear);
            }
        }
    }
}
