using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    public sealed partial class StoryForeground
    {
        // 실제로 떨어져 있는 두 손이 처음 닿을 때까지는 서로 다른 어깨를 축으로 움직인다.
        // 열린 손의 두 윤곽 사이에 있는 투명 부분을 지나도록 정한 원화 좌표다.
        static readonly Vector2[] GapBetweenArms={
            new(0,280),new(658,303),new(806,370),new(913,359),
            new(937,353),new(975,331),new(1047,313),new(1060,312),
            new(1110,291),new(1148,278),new(1196,380),new(1225,380),
            new(1243,373),new(1290,349),new(1395,304),new(1477,322),
            new(1567,515),new(1642,685),new(2172,724)
        };

        static readonly Color RescueLight=new(.71f,.733f,.84f);

        static void Reaching(VertexHelper v,float t,bool fromLeft)
        {
            float seek=fromLeft?Ease(t,0,.415f):Ease(t,.076f,HuntShot.Meet);
            float stretch=Ease(t,.325f,HuntShot.Meet);
            float swing=fromLeft?-11+8.7f*seek-3*stretch:8-12.6f*seek;
            float w=1.382f;
            Vector2 shift=fromLeft?
                new Vector2(-609*(1-seek)+34*stretch,164*(1-seek)+13*Sin(PI*seek)-8*stretch):
                new Vector2(561*(1-seek),-224*(1-seek)+22*stretch);
            var at=new Vector2(917,493)+shift;
            var tint=RescueLight;
            var baseAt=new Vector2(1086,362);
            int first=v.currentVertCount;
            for(int i=0;i<GapBetweenArms.Length;i++){
                Vector2 border=GapBetweenArms[i];
                for(int j=0;j<2;j++){
                    float y=(fromLeft?j==0:j==1)?border.y:fromLeft?724:0;
                    var px=at+SpinAround((new Vector2(border.x,y)-baseAt)*w,swing);
                    v.AddVert(new Vector3(px.x-960,540-px.y),tint,new Vector2(border.x/2172f,1-y/724f));
                }
                if(i==0)continue;
                int k=first+2*i-2;
                v.AddTriangle(k,k+1,k+3);
                v.AddTriangle(k,k+3,k+2);
            }
        }

        static void RescueGrip(VertexHelper v,float t,Rect uv,string pose)
        {
            if(pose=="predUnjoined"){
                Reaching(v,t,true);
                Reaching(v,t,false);
                return;
            }
            float clasp=Ease(t,HuntShot.Meet,HuntShot.Rescue);
            float grab=Pulse(t,HuntShot.Rescue+.051f,.072f);
            float resist=Ease(t,.837f,HuntShot.Drag);
            float haul=Ease(t,HuntShot.Drag,HuntShot.Reveal+.102f);
            float shake=(1-haul)*resist*Sin(t*41.8f)*3.1f;
            float x=958+11*clasp+16*grab-91*resist+513*haul;
            float y=501-39*clasp+61*grab+78*resist-198*haul+shake;
            float angle=-6-3.2f*grab+2.2f*resist-4*haul;
            if(pose=="predSaveGrip")
                Joint(v,uv,x,y,2120+71*resist+510*haul,941f/1671,.475f,.56f,angle,RescueLight);
            else Joint(v,uv,x,y,2900-210*clasp,1/3f,.523f,.539f,angle,RescueLight);
        }

        static void CutSleeve(VertexHelper v,Rect uv,float t,bool still)
        {
            var arm=new TornCuff(still?4:t);
            Joint(v,uv,arm.origin.x,arm.origin.y,TornCuff.Size,941f/1672,.284f,.526f,arm.turn,
                new Color(.89f,.83f,.926f),arm.lift);
        }
    }

    // 어깨가 한 차례 들린다. 소매에서 떨어진 핏방울은 팔을 따라가지 않는다.
    internal readonly struct TornCuff
    {
        public readonly Vector2 origin;
        public readonly float turn,lift;
        internal const float Size=1648;
        public TornCuff(float t)
        {
            float enter=1-HuntShot.Up(t,.013f,.598f);
            float tryOnce=HuntShot.Up(t,.54f,1.097f)-HuntShot.Up(t,1.117f,1.416f);
            float moved=HuntShot.Up(t,1.176f,1.43f);
            float hit=HuntShot.Hit(t,1.5f,.064f);
            float shiver=tryOnce*Sin(46*t)*3;
            origin=new Vector2(1214+405*enter-44*tryOnce+64*moved+shiver,561+216*enter-122*tryOnce+82*moved-13*hit+shiver);
            turn=11.2f+4*enter+6.8f*tryOnce-2*moved-.51f*hit;
            lift=11+80*tryOnce+5*hit-9*moved;
        }

        public Vector2 Hem(float u,float down)
        {
            float x=(u-.284f)*Size,y=(down-.526f)*Size*941f/1672;
            float a=turn*Deg2Rad;
            return origin+new Vector2(x*Cos(a)-y*Sin(a),y*Cos(a)+x*Sin(a));
        }
    }

    public sealed partial class StoryAir
    {
        static void JoinWater(VertexHelper v,float t)
        {
            float pull=HuntShot.Up(t,HuntShot.Drag,HuntShot.Reveal);
            // 옷에 고였던 물이 서로 손목을 잡는 순간, 다시 끌어 올리는 순간에 흩어진다.
            for(int i=0;i<54;i++){
                float age=t-(i<25?HuntShot.Meet:HuntShot.Drag)-.122f*Seed(i+310);
                if(age<=0 || age>.65f)continue;
                float r=Seed(i+970);
                float x=Seed(i+158);
                float vx=(x-.42f)*910+(i>=25?322:0);
                float vy=-88-410*r;
                var p=new Vector2(677+x*615+pull*70+vx*age,646+x*67+vy*age+1284*age*age);
                var dir=new Vector2(vx,vy+2568*age).normalized;
                Color top=new(.76f,.88f,1,.79f*r*(1-age/.65f));
                Color baseColor=new(.47f,.63f,.84f,0);
                Segment(v,p-dir*(5+7*r),p,.46f,.76f+1.83f*r,baseColor,top);
            }
            Splash(v,new Vector2(936,915),t-.636f,1.09f);
            Iris(v,.22f+.6f*(1-HuntShot.Up(t,0,.378f))+.083f*HuntShot.Hit(t,HuntShot.Rescue,.117f),.89f);
        }

        static void AfterRain(VertexHelper v,float t,bool blade)
        {
            float q=blade?.055f*(1-Ease(t/4.01f)):.024f*Ease((t-.22f)/3.43f);
            var from=blade?new Vector2(749,593):new Vector2(1117,700);
            var middle=new Vector2(960,540);
            from=middle+(from-middle)/(1-q);
            float dt=t-(blade?.38f:.56f);
            float age=dt/(blade?.239f:.198f);
            if(age>-.34f && age<1){
                var crown=new Color(.79f,.75f,.629f,.81f);
                var end=from+new Vector2(-2.63f,3+age*age*(blade?137:118));
                float size=4*Ease((age+.34f)/.34f);
                InkSpot(v,end,size,1.38f*size,new Color(.1f,.153f,.23f,.82f));
                InkSpot(v,end+new Vector2(-1,2),.79f*size,.23f*size,crown);
            }
            float land=t-(blade?.619f:.758f);
            Splash(v,from+new Vector2(-3,blade?140:121),land,blade?.47f:.68f);
            Splash(v,new Vector2(443,738),t-1.77f,.33f);
            if(blade)Splash(v,new Vector2(1389,382),t-3.516f,.22f);
        }

        static void HemDrip(VertexHelper v,float t,float u,float y,float when,float r)
        {
            float age=t-when;
            if(age<-.19f || age>.58f)return;
            Vector2 from=new TornCuff(Min(t,when)).Hem(u,y);
            float dt=Max(0,age);
            Vector2 p=from+new Vector2(-46*dt,73*dt+2000*dt*dt);
            Color blood=new(.319f,.003f,.011f,.943f);
            Color tip=new(.5f,.039f,.019f,.9f);
            float width=r*Ease((age+.193f)*5.31f);
            if(age<.115f){
                var end=new TornCuff(t).Hem(u,y);
                Segment(v,end-Vector2.up*3,p,width*1.17f*(1-Ease(age*9)),width*.79f,blood,tip);
            }
            InkSpot(v,p,width,width*(1+1.43f*dt),blood);
            InkSpot(v,p-new Vector2(width*.31f,1),width*.36f,width*.57f,tip);
            Splash(v,new Vector2(p.x,957),age-.31f,.33f);
        }
    }
}
