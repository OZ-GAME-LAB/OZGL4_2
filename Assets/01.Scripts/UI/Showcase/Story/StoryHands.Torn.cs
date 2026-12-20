using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    internal partial struct StoryHands
    {
        internal bool Venting=>key is "ripcord" or "tearOpen";
        internal float Escape=>key=="tearOpen"?Ease(t,.1f,1.28f):0;
        internal float BreakAt(float k)=>Ease(1.31f*slack-k,0,.29f);
        internal float CleftWidth=>Venting?(16+58*Escape)*zoom:17;
        internal Vector2 Opening(float k,float side)
        {
            var a=eye+new Vector2(-8,8);
            var b=hem+new Vector2(22,9);
            var path=new StoryCord(a,a+new Vector2(-17,43),b+new Vector2(-12,-53),b);
            float x=Sin(k*PI);
            float wave=BreakAt(k)*Pow(Max(0,x),.77f);
            float width=CleftWidth+Sin(k*39)*2+Cos(k*58+side)*1.6f;
            float drift=Sin(7*k)*3.4f+Cos(k*73)*3.1f;
            return path.At(k)+new Vector2((drift+side*width)*wave,0);
        }

        // 틈 속 원화와 밖으로 뻗는 팔이 화면 전환 직전까지 한 어깨를 공유한다.
        internal Rect Captain
        {
            get{
                float top=Opening(0,0).y;
                float size=Max(80,Opening(1,0).y-top);
                float press=Ease(t,.74f,2.14f)*Escape;
                float h=size*(1.13f+.212f*press);
                float w=h*941f/1672;
                float y=top+(size-h)*.366f+size*(.086f-.125f*press);
                var anchor=Opening(.45f,0);
                return new Rect(anchor.x-w*(.52f+.042f*press),y,w,h);
            }
        }

        internal float Outside=>key=="tearOpen"?Ease(t,.962f,1.373f):0;
        internal Vector2 Shoulder
        {
            get{
                var box=Captain;
                return new Vector2(box.x+box.width*.672f,box.y+box.height*.471f);
            }
        }

        // 한 땀씩 끊어지고, 꺼진 뒤에도 양쪽에 보풀이 남는다.
        void Torn(VertexHelper v)
        {
            if(slack<.001f)return;
            for(int side=-1;side<2;side+=2){
                const int steps=42;
                for(int j=0;j<=steps;j++){
                    float k=j/(float)steps;
                    var p=Opening(k,side);
                    var outwards=new Vector2(side*BreakAt(k),0);
                    var c=new Color(.105f,.019f,.013f,BreakAt(k));
                    var outer=Venting?new Color(.79f,.37f,.1f,c.a):new Color(.45f,.24f,.14f,c.a);
                    Pair(v,p-outwards*1.5f,p+outwards*(6+Cos(k*51)),c,outer,j!=0);
                }
                for(int j=0;j<9;j++){
                    float k=(j+.45f)/9;
                    float cut=BreakAt(k);
                    if(cut<.01f)continue;
                    var p=Opening(k,side)+new Vector2(side*8,0);
                    var tip=p+new Vector2(-side*(8+12*cut+4*Sin(k*61)),8+10*Sin(k*21)+11*cut);
                    tip+=new Vector2(8*side,-22)*Sin(PI*cut);
                    var turn=p+new Vector2(-side*15,-11);
                    new StoryCord(p,turn,Vector2.Lerp(turn,tip,.63f),tip).Star(v,3.5f,Venting?1.09f:.68f,cut);
                    StoryCord.Hang(tip,tip+new Vector2(-side*(8+Cos(82*k)*6),5),3,3).Star(v,1.2f,.89f,cut);
                }
            }
        }
    }

    public sealed partial class StoryForeground
    {
        // 솔기를 따라 열리는 창 너머의 수색대장. 카메라가 이동해도 인물의 수직은 그대로 둔다.
        void Beyond(VertexHelper v)
        {
            float a=Ease(hand.slack,.47f,.78f);
            if(a<.001f)return;
            var frame=hand.Captain;
            float x0=frame.x,y0=frame.y,w=frame.width,h=frame.height;
            for(int j=0;j<=54;j++){
                float k=j/54f;
                for(int u=0;u<9;u++){
                    float side=(u-4f)/4;
                    var p=hand.Opening(k,side);
                    float x=Clamp01((p.x-x0)/w);
                    float y=Clamp01((p.y-y0)/h);
                    float rim=Pow(Abs(side),2.6f);
                    var c=new Color(1,.976f-.045f*rim,.936f-.24f*rim,a);
                    v.AddVert(new Vector3(p.x-960,540-p.y),c,new Vector2(x,1-y));
                    if(j<1||u<1)continue;
                    int i=v.currentVertCount-1;
                    v.AddTriangle(i-10,i-9,i);v.AddTriangle(i,i-1,i-10);
                }
            }
        }
        // 소매 뿌리 쪽만 망토 안으로 숨긴다. 손가락은 잡아늘리지 않고 네 장의 포즈를 교대한다.
        void ReachOut(VertexHelper v)
        {
            float alpha=hand.Outside;
            if(alpha<=.001f)return;
            float t=hand.t;
            int cel=t<1.429f?0:t<1.779f?1:t<2.127f?2:3;
            var upper=hand.Shoulder;
            var from=new Vector2(125,169);
            var end=cel switch{
                0=>new Vector2(632,234),
                1=>new Vector2(660,331),
                2=>new Vector2(735,337),
                _=>new Vector2(697,373)
            };
            var local=end-from;
            float thrust=Ease(t,1.094f,2.181f);
            float stress=Exp(-Pow((t-2.196f)/.073f,2));
            float landing=Ease(t,1.968f,2.276f);
            float w=hand.Captain.width;
            var curl=new Vector2(.437f+.294f*thrust,.132f-.18f*Sin(PI*thrust));
            var goal=Vector2.Lerp(upper+w*curl,new Vector2(1528,716+11*stress),landing);
            var axis=goal-upper;
            float scale=axis.magnitude/local.magnitude;
            float angle=(Atan2(axis.y,axis.x)-Atan2(local.y,local.x));
            float cs=Cos(angle),sn=Sin(angle);
            int column=cel%2,row=cel/2;
            for(int shade=1;shade>=0;shade--){
                var tint=shade==1?new Color(.018f,.012f,.017f,.49f):
                    new Color(1,.974f,.938f,1);
                for(int i=0;i<=20;i++){
                    float u=i*.05f;
                    float opacity=Ease(u,.068f,.21f)*alpha;
                    var c=tint;
                    c.a*=opacity;
                    int j=v.currentVertCount;
                    for(int edge=0;edge<2;edge++){
                        var p=new Vector2(u*887,443.5f*edge)-from;
                        Vector2 world=upper+new Vector2(cs*p.x-sn*p.y,sn*p.x+cs*p.y)*scale;
                        world.y+=shade*Lerp(16,3,landing);
                        world.x+=shade*9;
                        v.AddVert(OnStage(world),c,new Vector2(.5f*(u+column),1-.5f*(row+edge)));
                    }
                    if(i==0)continue;
                    v.AddTriangle(j-2,j-1,j);v.AddTriangle(j,j-1,j+1);
                }
            }
        }
    }
}
