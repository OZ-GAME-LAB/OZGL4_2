using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    internal partial struct StoryHands
    {
        internal static bool Sewing(string s)=>s is "mend" or "crooked";
        // 6층의 마지막 세 땀. 도중에 오래 멎은 바늘이 마지막에는 비껴 간다.
        // 맨 위 모서리에서 시계 반대 방향으로, 안쪽 구멍과 바깥 구멍을 잇는다.
        static readonly Vector4[] stitches={
            new(1001,448,1028,430),new(962,441,952,402),
            new(922,447,901,411),new(879,467,856,437),
            new(836,495,811,468),new(803,530,772,508),
            new(776,570,742,551),new(759,613,720,599),
            new(752,655,715,661),new(784,665,797,705),
            new(830,653,841,692),new(879,647,886,687),
            new(926,642,931,684),new(974,646,975,683),
            new(995,619,1036,625),new(1002,568,1046,572),
            new(1010,522,1050,478)
        };
        internal const float PassOne=.172f,PassTwo=1.076f,PassThree=.424f;
        internal bool LastDarn=>key=="crooked";
        float SewTime=>LastDarn?t-PassThree:t-(t<PassTwo?PassOne:PassTwo);
        int Hole=>LastDarn?16:t<PassTwo?14:15;
        float Dance=>Ease(SewTime,.013f,.299f);
        float Guide=>Ease(SewTime,.274f,.458f);
        float DrawBack=>Ease(SewTime,.413f,.827f);
        float Settle=>Ease(SewTime,.84f,1.24f);
        float Flinch=>LastDarn?Beat(SewTime,.32f,.107f):0;
        float Finish=>LastDarn?Ease(SewTime,1.06f,1.919f):0;
        static Vector2 ThreadTo(int index,bool outside)
        {
            var p=stitches[index];
            return new Vector2(outside?p.z:p.x,outside?p.w:p.y)*(1920/1672f);
        }
        Vector2 Bobbin
        {
            get{
                var inPoint=ThreadTo(Hole,false);
                var outPoint=ThreadTo(Hole,true);
                float fore=Ease(SewTime,.021f,.24f);
                float through=Ease(SewTime,.303f,.53f);
                var p=Vector2.Lerp(outPoint,inPoint,Guide);
                var lift=(1-fore)+DrawBack;
                var start=new Vector2(249+27*DrawBack,-146+72*DrawBack);
                float hold=LastDarn?1-Ease(t,.38f,.72f):Hole==15?Settle:0;
                float sigh=Sin(4.18f*t)*hold;
                var tip=p+start*lift+new Vector2(7*Flinch+16*through,18*Flinch-42*through-121*Flinch);
                var watch=ThreadTo(16,true)+new Vector2(197,-151);
                return Vector2.Lerp(Vector2.Lerp(tip,watch+new Vector2(1,4)*sigh,hold),new Vector2(2040,610),Finish);
            }
        }
        float NeedleSlope=>-21-9*Dance+18*Guide-23*DrawBack-13*Flinch+17*Finish;
        internal Vector2 Pick=>Bobbin+Spin(new Vector2(189-29*Guide+48*DrawBack,0),NeedleSlope);
        StoryCord LooseStitch
        {
            get{
                int count=Hole;
                var exit=ThreadTo(count,false);
                float cast=(1-Guide);
                float lifted=1-Ease(DrawBack,.68f,.991f);
                // 가죽을 뚫기 전 실은 바늘귀까지 이어진다.
                var tip=ThreadTo(count,true);
                var middle=Vector2.Lerp(exit,tip,.56f);
                float fold=Ease(SewTime,.227f,.364f);
                var arch=new Vector2(159-44*Guide,-210+110*Guide)*lifted*fold;
                return new StoryCord(exit,middle+arch+new Vector2(-41*cast,0)*fold,
                    middle+arch+new Vector2(128*cast,93*cast)*fold,tip);
            }
        }
        static void FellStitch(VertexHelper v,int i)
        {
            var a=ThreadTo(i,false);
            var b=ThreadTo(i,true);
            var axis=(b-a).normalized;
            var d=Vector2.Perpendicular(axis);
            // 구멍과 실 밑의 얇은 그늘이 불빛을 받아도 자리가 바뀌지 않는다.
            var shadow=new Color(.067f,.038f,.019f,.75f);
            for(int side=-1;side<=1;side+=2){
                var p=side<0?a:b;
                Pair(v,p-5*axis-4*d,p-5*axis+4*d,shadow,shadow,false);
                Pair(v,p+5*axis-6*d,p+5*axis+6*d,shadow,shadow,true);
            }
            StoryCord.Hang(a,b,-5,2).Star(v,6.38f,.89f);
        }
        internal void Sew(VertexHelper v)
        {
            for(int i=0;i<Hole;i++)FellStitch(v,i);
            var point=Bobbin;
            var cap=Pick;
            var along=(cap-point).normalized;
            var n=Vector2.Perpendicular(along);
            if(Finish<1){
                float hold=LastDarn?1-Ease(t,.38f,.84f):Hole==15?Settle:0;
                var clamp=cap-65*along;
                var rest=new Vector2(1977,420-165*hold);
                var bend=clamp+new Vector2(145,164-181*hold-117*Flinch);
                var lap=new StoryCord(rest,rest+new Vector2(-163,269-259*hold),bend,clamp);
                lap.Strap(v,50,36,true,.93f);
                var eye=cap+17*along;
                for(int k=0;k<=1;k++){
                    bool dark=k==0;
                    var tint=dark?new Color(.018f,.013f,.029f,.81f):new Color(1,.97f,.85f);
                    var edge=dark?tint:new Color(.45f,.39f,.49f);
                    var d=dark?new Vector2(2,9+21*(1-Dance+DrawBack)):Vector2.zero;
                    var p=point+d;
                    Pair(v,p-n,p+n,tint,tint,false);
                    Pair(v,p+52*along-3*n,p+52*along+3*n,tint,edge,true);
                    Pair(v,cap+d-6*n,cap+d+6*n,tint,edge,true);
                    Pair(v,eye+d-4*n,eye+d+4*n,tint,edge,true);
                }
                StoryCord.Hang(clamp-22*n,clamp+26*n,0,2).Strap(v,22,17,true,.98f);
            }
            float through=Ease(SewTime,.216f,.295f);
            if(DrawBack<.992f)LooseStitch.Star(v,5.1f,1.01f,through);
            else FellStitch(v,Hole);
            if(Finish<.34f){
                var source=Vector2.Lerp(ThreadTo(Hole,false),ThreadTo(Hole,true),through*(1-Guide));
                var lead=Vector2.Lerp(source,cap+9*along,(1-Ease(Finish,.11f,.34f)));
                StoryCord.Hang(source,lead,74*(1-DrawBack)+29+23*Settle,36).Star(v,3.36f,1,1-Ease(Finish,.02f,.34f));
            }
        }
    }
}
