using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    // 안주머니를 내려다본 시점이다. 굵은 실을 쥔 오른손은 움직이지 않는다.
    // 마지막 바늘땀이 빠져야 안감이 뒤집히고 다음 컷의 발이 그 틈으로 보인다.
    internal partial struct StoryHands
    {
        internal const float FirstStitch=.26f, LastStitch=1.37f;
        internal static bool Pocket(string k)=>k is "twoThreads" or "openStar" or "chooseStar" or "thumbWind";
        internal static bool Craft(string k)=>Memento(k)||Sewing(k)||Pocket(k)||Lining(k)||Buckle(k)||Promise(k)||k is "seam" or "reach" or "waymark" or "aidGrip" or "letterInk";
        internal float OpenTime=>key=="openStar"?t:-1;
        internal float Unpick{
            get{
                float f=Clamp01((OpenTime-FirstStitch)/(LastStitch-FirstStitch));
                float stitch=10*f;
                return stitch-.35f*Sin(stitch*PI*2)/(2*PI);
            }
        }
        internal float Reveal=>Ease(OpenTime,LastStitch-.08f,2.22f);
        internal float LiningLight=>Ease(OpenTime,1.16f,1.52f)*(1-.65f*Ease(OpenTime,1.58f,2.31f));
        float Strain=>Ease(OpenTime,.018f,.26f)*(1-Ease(OpenTime,1.24f,1.51f));
        float Kick=>Beat(OpenTime,1.47f,.068f);
        float Advance=>key=="twoThreads"?1-Ease(t,0,.38f):0;
        float MainFold(float u)=>569-229*(u-.413f)-23*Sin((u-.384f)*PI*2);
        internal float FoldY(float u)=>MainFold(u)/1154;
        float Arc(float u)
        {
            float gate=Clamp01((u-.252f)/.518f);
            return Pow(Max(0,Sin(PI*gate)),.82f);
        }

        internal Vector2 Fabric(float u,float v,int side)
        {
            float line=MainFold(u);
            float y=side<0?line*v:Lerp(line,1154,v);
            float follow=side<0?v:1-v;
            float proximity=Arc(u);
            float fold=follow*proximity;
            float pull=Strain;
            float r=Reveal;
            float pinch=Beat(u,.408f,.11f)*pull;
            float x=1968*u-24-31*pull*fold-17*pinch*follow;
            y+=Advance*57-54*r*(1-v)*(side<0?1:0)+17*Crease(u)*fold*pull;
            y+=side*fold*(r*218+26*Kick)*(.92f+side*.06f);
            return new Vector2(x,y);
        }
        float Crease(float u)=>Sin(1+31*u+.24f*Sin(t*9));
        internal Vector2 StitchCenter=>Fabric(.406f,1,-1)+new Vector2(0,-11);
        internal Vector2 RingPoint=>new Vector2(1818,452+Advance*30-11*Reveal);
        internal Vector2 NeedleTip{
            get{
                float pull=Unpick;
                int i=Min(9,FloorToInt(pull));
                return Vector2.Lerp(StarCorner(i),StarCorner(i+1),pull-i);
            }
        }
        internal Vector2 StarCorner(int i)
        {
            float a=-PI*.9f+i*PI/5;
            float radius=i%2==0?103:43;
            return StitchCenter+new Vector2(Cos(a)*radius,Sin(a)*radius*.96f);
        }

        // 수평으로 두 손을 벌려 넣은 원화에서 각 손의 실이 감긴 마디를 축으로 쓴다.
        internal void SetCuffs()
        {
            if(Binding){PrepareLoop();return;}
            float d=OpenTime;
            float lift=Ease(d,.08f,1.46f);
            float snap=Beat(d,1.53f,.132f);
            float back=Ease(d,1.28f,1.61f);
            float vibrate=Sin(Unpick*2*PI)*6*Strain;
            float ahead=Advance;
            tip=new Vector2(465-189*lift-94*back+53*snap+vibrate-68*ahead,
                584-201*lift-154*back+27*snap+vibrate+91*ahead);
            turn=1.4f-8.9f*lift-3.7f*snap+5*ahead;
            reach=1;
            frame=Fist(tip,new Vector2(551,235),turn,1.351f+lift*.085f);
            cuff=new Vector2(1442+4*Strain-7*Kick+24*Advance,450+7*Kick+45*Advance+17*Reveal);
            spin=-1.6f+.78f*Strain+2*Kick;
            blade=Fist(cuff,new Vector2(428,171),spin,1.374f);
        }

        internal static Vector2 Spin(Vector2 p,float angle)
        {
            float a=angle*Deg2Rad;
            return new Vector2(Cos(a)*p.x-Sin(a)*p.y,Sin(a)*p.x+Cos(a)*p.y);
        }
        static Rect Fist(Vector2 target,Vector2 axis,float degrees,float size)
        {
            var box=new Rect(0,0,836*size,941*size);
            box.center=target-Spin((axis-new Vector2(418,470.5f))*size,degrees);
            return box;
        }

        internal void SafetyCord(VertexHelper v)
        {
            var grommet=RingPoint;
            var feed=cuff+new Vector2(-3,27);
            var tail=cuff+new Vector2(-239,232);
            var tip=tail+new Vector2(-240,-37+21*Kick);
            new StoryCord(grommet,grommet+new Vector2(-135,189),feed+new Vector2(91,151),feed).Life(v,12.4f);
            new StoryCord(tail,tail+new Vector2(-46,65),tip+new Vector2(62,112),tip).Life(v,12.1f,true);
            for(int i=-2;i<=2;i++){
                var q=tip+new Vector2(-16+4*i,-23-7*Cos(6*i));
                StoryCord.Hang(tip,q,5,3*i).Star(v,2.36f,.9f);
            }
            if(Binding)BackLoop(v);
        }

        internal void Embroider(VertexHelper v)
        {
            var pulled=Unpick;
            var knot=NeedleTip;
            for(int i=0;i<10;i++){
                if(pulled>=i+1)continue;
                var a=StarCorner(i);
                var b=StarCorner(i+1);
                var from=Vector2.Lerp(a,b,Clamp01(pulled-i));
                var dir=(b-a).normalized;
                var n=new Vector2(-dir.y,dir.x);
                var seam=StoryCord.Hang(from,b+dir*1.6f,1);
                seam.Star(v,5.52f,1.22f);
                var point=(a+b)*.5f;
                if(pulled<i+.5f)StoryCord.Hang(point-4*n,point+5*n,1).Star(v,1.6f,.57f);
            }
            if(Binding){FrontLoop(v,knot);return;}
            // 5개 꼭짓점에서 실이 조금씩 걸린다. 마지막 땀이 빠지면 장력 없이 감겨 내려온다.
            float loose=Ease(OpenTime,LastStitch,1.83f);
            float hang=1-Strain;
            var end=Vector2.Lerp(knot,tip+new Vector2(202,332-79*Kick),loose);
            var left=Vector2.Lerp(tip,end,.27f)+new Vector2(-156*loose,-21*hang-291*loose);
            var right=Vector2.Lerp(tip,end,.82f)+new Vector2(242*loose,12*hang-132*loose);
            var silk=new StoryCord(tip,left,right,end);
            silk.Star(v,3.8f,1.3f);
            if(loose<.98f)StoryCord.Knot(v,end,new Vector2(.93f,-.37f),7,1-loose);
        }

        // 두 장의 안감 뒤, 다음 장면의 일부를 한 박자 먼저 드러낸다.
        internal void Threshold(VertexHelper v)
        {
            if(OpenTime<1.132f)return;
            // 구멍의 곡선과 같은 분할 수로 그린다. 판의 투명한 윗부분으로 발이 새지 않는다.
            float z=.052f*Ease(OpenTime,1.42f,2.76f);
            for(int col=15;col<=51;col++){
                float u=col/64f;
                int k=v.currentVertCount;
                for(int i=0;i<2;i++){
                    var at=Fabric(u,1-i,2*i-1);
                    at.y+=i==0?-6:6;
                    var uv=new Vector2(.505f+(at.x-957)/(2230-372*z),
                        .655f-(at.y-526)/1254+.036f-z);
                    v.AddVert(new Vector3(at.x-960,540-at.y),new Color(1,.99f,.94f),uv);
                }
                if(col==15)continue;
                v.AddTriangle(k-2,k-1,k);v.AddTriangle(k,k-1,k+1);
            }
        }
    }

    public sealed partial class StoryForeground
    {
        void Inside(VertexHelper v)
        {
            const int across=64,down=9;
            for(int sign=-1;sign<=1;sign+=2){
                for(int row=0;row<=down;row++)for(int col=0;col<=across;col++){
                    float u=col/(float)across,part=row/(float)down;
                    var p=hand.Fabric(u,part,sign);
                    float y=hand.FoldY(u);
                    float edge=sign<0?part:1-part;
                    float roll=Pow(edge,5.2f)*hand.Reveal;
                    float side=Sin(PI*Clamp01((u-.25f)*1.94f));
                    float a=(.91f+.09f*hand.Reveal)-.18f*Ease(p.y,781,1110);
                    float spark=roll*Max(0,side);
                    var c=new Color(a,a-.18f*spark,a-.27f*spark);
                    int k=v.currentVertCount;
                    float texY=sign<0?y*part:Lerp(y,1,part);
                    v.AddVert(OnStage(p),c,new Vector2(u,1-texY));
                    if(row==0||col==0)continue;
                    v.AddTriangle(k-across-2,k-1,k);
                    v.AddTriangle(k-across-2,k,k-across-1);
                }
            }
        }

        void Fists(VertexHelper v)
        {
            for(int i=0;i<2;i++){
                var r=i==0?hand.frame:hand.blade;
                float a=i==0?hand.turn:hand.spin;
                var uv=new Rect(i*.5f,0,.5f,1);
                var shade=r;shade.position+=new Vector2(11,31);
                Stamp(v,shade,uv,new Color(.09f,.024f,.009f,.55f),a);
                Stamp(v,r,uv,new Color(1,.98f,.96f),a);
            }
        }
    }
}
