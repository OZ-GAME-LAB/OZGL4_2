using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    public sealed partial class StoryForeground
    {
        // 두 끈은 모두 원래 황동 고리에서 나온다. 바닥에 짚었을 때는 가방의 떨림이 끝단까지 전해지지 않는다.
        static Vector2 FromGround(in VowFrame f,float x,float y)
        {
            var uv=f.OnSheet(new Vector2(x/1920,y/1080));
            return new Vector2(uv.x*1920,uv.y*1080);
        }
        static Vector2 Eyelet(in VowFrame f,int side)
        {
            var joint=side<0?f.rig.eye:f.rig.root;
            var n=side<0?1:-1;
            return joint+new Vector2(5.4f*n,8.9f)*f.size;
        }
        static void RestingEnds(VertexHelper v,in VowFrame f,bool bed)
        {
            var p=Eyelet(f,-1);
            var q=Eyelet(f,1);
            if(bed){
                // 손이 닿는 짧은 구간만 들어 올린다. 반대쪽 끈은 매트리스 위에 그대로 둔다.
                f.rig.Lifeless(v);
            }else{
                new StoryCord(p,p+new Vector2(-43,218),new Vector2(183,728),new Vector2(58,719))
                    .Strap(v,21,19,true,.805f,1,true);
                var elbow=new Vector2(958,691);
                new StoryCord(q,q+new Vector2(25,159),elbow+new Vector2(-67,-55),elbow)
                    .Strap(v,21.9f,20.3f,false,.832f,1,true);
                new StoryCord(elbow,elbow+new Vector2(34,28),new Vector2(1038,685),new Vector2(1071,676))
                    .Strap(v,20.3f,19.1f,true,.781f,1,true);
            }
        }

        static void CatchTheJaw(VertexHelper v,in VowFrame f)
        {
            float press=f.effort;
            float fling=f.travel;
            for(int i=0;i<2;i++){
                int side=i==0?-1:1;
                float advance=Clamp01(press*(1-fling)+.045f*press*(1-press)*side);
                Vector2 start=Eyelet(f,side);
                var clamp=f.Jaw(i==0?76:96,i==0?17:37);
                var free=start+new Vector2(side*(44+65*fling),160-37*fling)*f.size;
                var pad=Vector2.Lerp(free,clamp,advance);
                var c1=start+new Vector2((21+32*fling)*side,124+17*side*advance)*f.size;
                var c2=pad+new Vector2((57+22*advance)*side,(17+35*side)*advance-21*fling)*f.size;
                float tension=Sin(PI*press)*8;
                c2.y+=tension*side;
                float half=(10+1.2f*advance)*f.size;
                new StoryCord(start,c1,c2,pad).Strap(v,half,half*.94f,true,.93f,1,true);
            }
        }

        static Vector2 KnotTip(in VowFrame f)
        {
            var turn=new Vector2(-21-79*f.tear-31*f.draw,9-14*f.reach+35*f.tear+19*f.draw);
            return f.Side+turn*f.size;
        }

        static void ResistTheStar(VertexHelper v,in VowFrame f)
        {
            float planted=f.effort;
            float lift=f.reach,slip=f.travel;
            var p=Eyelet(f,-1);
            var s=f.size;
            var left=FromGround(f,57+168*slip,764+24*slip);
            var trailing=p+new Vector2(-72,225)*s;
            left=Vector2.Lerp(trailing,left,planted);
            var end=Vector2.Lerp(left,KnotTip(f),lift);
            float pull=Sin(PI*lift);
            end+=new Vector2(-43,-37)*pull*s;
            // 둘째 땀으로 끈 끝을 밀어 넣은 뒤에는 손을 놓지 않고 한 번에 젖힌다.
            var a=p+new Vector2(-13-46*lift,137-52*planted-28*lift)*s;
            var b=end+new Vector2(36-103*lift,21+62*lift-62*planted-38*f.tear)*s;
            b.y+=33*pull*s;
            var leftBelt=new StoryCord(p,a,b,end);
            leftBelt.Strap(v,11.7f*s,10.95f*s,true,.92f,1,true);

            var q=Eyelet(f,1);
            var footing=FromGround(f,616+214*slip,742+61*slip);
            var r=Vector2.Lerp(q+new Vector2(72,227)*s,footing,planted);
            var bend=q+new Vector2(16+24*planted,175-59*planted-17*f.load)*s;
            var curl=r+new Vector2(-28-33*planted,(1-planted)*7-19*planted-15*f.load)*s;
            new StoryCord(q,bend,curl,r).Strap(v,12.1f*s,11*s,true,.871f,1,true);
        }

        static void DrawLife(VertexHelper v,in VowFrame f)
        {
            float grab=Ease(f.reach,.82f,.986f);
            if(grab<.001f)return;
            var d=f.size;var slip=f.tear;var end=KnotTip(f);
            Vector2 origin=f.Side;
            var pin=origin+new Vector2(6*(1-slip),-11+slip*18)*d;
            var hook=end+new Vector2(-4,1)*d;
            var baseThread=Vector2.Lerp(pin,hook,grab);
            var wrap=new Vector2(6,10)*d;
            var loose=new Vector2(-13,5)*d;
            float torn=f.draw;
            var gold=new StoryCord(pin,pin+new Vector2(-11,5)*d,baseThread+new Vector2(8,-5)*d,baseThread-wrap);
            if(torn<.999f)gold.Portion(0,1-Ease(torn,.1f,.99f)).Life(v,2.33f*d,true,1,.88f*grab);
            StoryCord.Knot(v,baseThread,new Vector2(-.84f,-.54f),10.6f*d,grab);
            var top=baseThread+wrap;
            var next=Vector2.Lerp(origin+new Vector2(-5,11)*d,baseThread+new Vector2(37,40)*d,torn);
            new StoryCord(top,top+loose*1.05f,new Vector2(next.x-15*d,next.y+18*d*torn),next)
                .Life(v,1.87f*d,true,.99f,grab);
            if(torn<.011f)return;
            float kick=Sin(torn*PI);
            var free=pin+new Vector2(-10-37*kick,4+15*torn)*d;
            new StoryCord(pin,pin+new Vector2(-9,-14)*d,free+new Vector2(7,1)*d,free)
                .Star(v,1.68f*d,1.1f,torn);
        }

        static void FindSleeve(VertexHelper v,in VowFrame f)
        {
            float reach=f.effort;
            float rest=f.reach;
            float k=f.travel;
            float s=f.size;
            // 3회 짚고 나아간다. 끈 끝을 먼저 내고 몸의 무게가 뒤따른다.
            for(int i=0;i<2;i++){
                int sign=i==0?-1:1;
                var p=Eyelet(f,sign);
                float lead=reach*(i==0?.37f:1);
                float lower=i==0?19:2;
                var ground=FromGround(f,117+i*482+859*k+lead*67,705+135*k+lower+9*rest-6*lead);
                var c1=p+new Vector2(8*sign+29*lead,128-19*lead-2*f.load)*s;
                var c2=ground+new Vector2(-88*sign+lead*29,10-22*lead-5*rest)*s;
                var belt=new StoryCord(p,c1,c2,ground);
                belt.Strap(v,11.82f*s,11.28f*s,true,.831f-.17f*rest,1,true);
            }
        }

        // 같은 구도의 왼손과 소매 앞단만 가린다. 유효한 배경 UV가 도는 동안에도 앞뒤 화소가 맞는다.
        static readonly Vector2[] PalmEdge={
            new(719,810),new(725,764),new(731,742),new(742,724),new(763,700),new(785,673),
            new(810,655),new(832,641),new(878,632),new(910,625),new(953,613),new(974,615),
            new(1016,623),new(1071,636),new(1104,643),new(1129,636),new(1152,638),
            new(1199,622),new(1231,616),new(1264,621),new(1299,635),new(1324,624),new(1351,604),
            new(1378,580),new(1399,564),new(1423,548),new(1457,526),new(1529,496),new(1593,478),new(1672,470)
        };
        static void OverSleeve(VertexHelper v,in VowFrame f)
        {
            const int rows=12;
            bool linear=QualitySettings.activeColorSpace==ColorSpace.Linear;
            for(int i=0;i<PalmEdge.Length;i++){
                Vector2 k=PalmEdge[i];
                for(int j=0;j<=rows;j++){
                    float y=j==0?k.y-2:j==1?k.y+2:Lerp(k.y+2,941,(float)(j-1)/(rows-1));
                    var uv=new Vector2(k.x/1672,y/941);
                    Vector2 local=f.OnSheet(uv);
                    float a=local.x*2-1,b=local.y*2-1;
                    float light=(1-.89f*Ease(local.y,.62f,1)-.52f*Ease(local.y,.22f,0))*
                        (1-.22f*a*a-.16f*a*a*b*b);
                    light=Clamp01(light);
                    if(linear)light=LinearToGammaSpace(light*light);
                    var clr=new Color(light,light,light,j==0?0:1);
                    int index=v.currentVertCount;
                    v.AddVert(new Vector3(1920*local.x-960,540-1080*local.y),clr,new Vector2(uv.x,1-uv.y));
                    if(i==0 || j==0)continue;
                    int last=index-rows-1;
                    v.AddTriangle(last-1,last,index);v.AddTriangle(last-1,index,index-1);
                }
            }
        }
    }
}
