using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    public sealed partial class StoryForeground
    {
        // 먼저 왼손이 옆판을 밀고 버클이 손끝에 걸린 뒤에야 오른손이 풀린다.
        internal const float PalmDown=.237f,LeverTouch=.584f,LeverFree=.861f,LeverShut=.423f;
        readonly struct LeverPose
        {
            readonly float cosine,sine,ca,sa;
            readonly Vector2 displacement;
            internal readonly float angle,slide,letGo,snap,loose,squint;

            internal LeverPose(float t,bool push,bool release)
            {
                slide=release?1:push?Ease(t,.006f,PalmDown):0;
                letGo=release?Ease(t,.09f,.615f):0;
                snap=release?Pulse(t,LeverShut+.018f,.046f):0;
                float drive=release?1:push?Ease(t,PalmDown,.773f):0;
                float carry=push?Pulse(t,.768f,.128f):0;
                float easeBack=release?Ease(t,.197f,.631f):0;
                displacement=new Vector2(-298*drive-22*carry+16*easeBack,-14*drive-3*carry+5*snap);
                float roll=(-3.75f*drive-.71f*carry+.68f*easeBack)*Deg2Rad;
                float scale=1+.062f*drive;
                ca=Cos(roll)*scale;sa=Sin(roll)*scale;
                float tug=release?1-Ease(t,.168f,LeverShut):push?Ease(t,.506f,.835f):0;
                loose=release?1-Ease(t,.32f,.516f):push?Ease(t,.733f,1.042f):0;
                squint=push?Pulse(t,LeverFree+.06f,.114f):0;
                angle=47*tug+3.4f*squint+7.9f*snap;
                cosine=Cos(angle*Deg2Rad);sine=Sin(angle*Deg2Rad);
            }

            // 가죽과 쇠고리는 같은 강체 변환을 쓴다. 바닥과 무릎에는 적용하지 않는다.
            internal Vector2 Mount(float x,float y)
            {
                float dx=x*(1920f/1672)-558,dy=y*(1080f/941)-556;
                return new Vector2(558+ca*dx-sa*dy,556+sa*dx+ca*dy)+displacement;
            }

            internal Vector2 Project(float x,float y,float thickness=0)
            {
                const float ox=477,oy=374;
                float u=(x-ox)*.9922f-(y-oy)*.1247f;
                float v=(x-ox)*.1247f+(y-oy)*.9922f;
                float height=v*sine+thickness*cosine;
                float depth=v*cosine-thickness*sine;
                float perspective=1790/(1790-height);
                u=u*perspective-height*.21f;
                depth=depth*perspective-height*.074f;
                return Mount(ox+.9922f*u+.1247f*depth,oy-.1247f*u+.9922f*depth);
            }
        }

        // predSideBare 원화에서 가방의 오른쪽 외곽, 무릎의 위쪽 외곽을 각각 따라간다.
        static readonly Vector2[] BagRim={
            new(617,0),new(654,20),new(683,40),new(710,60),new(731,80),new(749,100),
            new(762,120),new(775,140),new(790,160),new(799,180),new(808,200),
            new(816,220),new(821,240),new(822,260),new(818,280),new(811,300),
            new(821,320),new(833,350),new(840,380),new(842,400),new(841,420),
            new(835,455),new(845,490),new(853,520),new(856,540),new(859,614),
            new(859,660),new(855,680),new(849,695),new(843,712),new(836,729),
            new(828,743),new(818,755),new(803,766),new(785,777),new(766,790),
            new(736,810),new(711,825),new(675,842),new(607,865),new(553,882),
            new(510,902),new(480,918),new(440,941)
        };
        static readonly Vector2[] KneeRim={
            new(847,941),new(924,798),new(992,686),new(1045,606),new(1107,533),
            new(1169,482),new(1225,455),new(1269,442),new(1315,437),new(1347,440),
            new(1381,447),new(1423,465),new(1457,489),new(1499,527),new(1552,591),
            new(1598,665),new(1634,745),new(1672,844)
        };

        static void BagAtKnee(VertexHelper v,LeverPose pose)
        {
            void Ribbon(Vector2[] curve,bool knee,float shade)
            {
                int start=v.currentVertCount;
                for(int i=0;i<curve.Length;i++){
                    var edge=curve[i];
                    for(int j=0;j<2;j++){
                        var q=j==0?edge:knee?new Vector2(edge.x,941):new Vector2(0,edge.y);
                        var pt=knee?new Vector2(q.x*(1920f/1672),q.y*(1080f/941)):pose.Mount(q.x,q.y);
                        Color c=Color.white;
                        if(shade>0){
                            pt+=new Vector2(shade*.48f,shade);
                            c=new Color(.002f,.006f,.018f,.22f+.36f*(1-shade/52f));
                        }
                        v.AddVert(new Vector3(pt.x-960,540-pt.y),c,new Vector2(q.x/1672,1-q.y/941));
                    }
                    if(i==0)continue;
                    int b=start+2*i-2;
                    v.AddTriangle(b,b+1,b+2);v.AddTriangle(b+2,b+1,b+3);
                }
            }
            Ribbon(KneeRim,true,0);
            Ribbon(BagRim,false,46);
            Ribbon(BagRim,false,25);
            Ribbon(BagRim,false,10);
            Ribbon(BagRim,false,0);
        }

        // 애니메이션 원화의 바깥선과 안쪽선을 따라 금속을 접는다. 검지가 아래로 들어갈 때 구멍은 뚫려 있다.
        static readonly Vector4[] LeverLoop={
            new(391,357,401,399),new(372,363,397,400),new(356,375,393,403),
            new(350,390,392,410),new(348,412,395,421),new(376,545,417,523),
            new(382,569,421,540),new(393,587,427,546),new(411,598,435,546),
            new(436,602,439,544),new(441,605,441,543),new(536,591,526,530),
            new(611,582,605,519),new(618,571,609,524),new(632,565,611,523),
            new(645,551,612,520),new(650,538,610,510),new(648,515,606,495),
            new(619,383,575,395),new(614,360,572,383),new(599,341,568,376),
            new(583,332,564,372),new(562,330,558,373)
        };
        static readonly Vector4[] LeverPin={
            new(482,409,503,403),new(487,438,509,432),new(501,502,521,492),
            new(513,529,535,520),new(517,557,541,550),new(526,563,537,560)
        };

        static void TipBuckle(VertexHelper v,LeverPose pose)
        {
            float elevation=pose.angle/60;
            float ray=.17f*pose.squint;
            foreach(bool shade in BothPasses){
                foreach(bool prong in BothPasses){
                    var band=prong?LeverPin:LeverLoop;
                    int first=v.currentVertCount;
                    for(int i=0;i<band.Length;i++){
                        var ends=band[i];
                        for(int j=0;j<2;j++){
                            float x=ends[j*2],y=ends[j*2+1];
                            var point=pose.Project(x,y,prong?4:0);
                            float weight=Clamp01((y-357)/233f);
                            float light=.94f-weight*.22f*elevation+ray;
                            var color=new Color(light,light-.042f,light-.058f,1);
                            if(shade){
                                point+=new Vector2(7+53*elevation,12+70*elevation)*weight;
                                color=new Color(.011f,.004f,.025f,.737f-.29f*elevation);
                            }
                            v.AddVert(new Vector3(point.x-960,540-point.y),color,new Vector2(x/1672f,1-y/941f));
                        }
                        if(i==0)continue;
                        int b=first+2*i-2;
                        v.AddTriangle(b,b+1,b+2);v.AddTriangle(b+2,b+1,b+3);
                    }
                }
            }
        }
        static readonly bool[] BothPasses={true,false};

        static void TouchLeather(VertexHelper v,LeverPose pose,Rect uv,float t)
        {
            var pin=pose.Project(497,586,-5);
            float away=1-pose.slide;
            float force=pose.angle/51;
            float release=pose.letGo;
            float rub=Sin(t*29)*pose.squint*2;
            // 손가락만 까딱이지 않게 손바닥 전체가 가죽에 닿는 순간부터 함께 이동한다.
            var contact=pin+new Vector2(145*away+161*release,185*away+527*release+rub);
            float pressure=pose.slide*(1-release);
            Joint(v,uv,contact.x,contact.y,1446-68*pressure,941f/1672,.664f,.05f,
                -55-4*force+7*away+6*release,new Color(.87f,.82f,.86f),36*(1-pressure)+5);
        }

        static void HandFlinches(VertexHelper v,LeverPose pose,float t)
        {
            int index=pose.loose<.16f?0:pose.loose<.83f?1:2;
            int start=index==0?0:index==1?510:1026;
            int height=index==0?504:index==1?512:510;
            var uv=new Rect(0,1-(start+height)/1536f,1,height/1536f);
            float loosen=pose.loose;
            float kick=pose.squint;
            float clench=pose.snap;
            float tension=(.23f+.77f*loosen)*Sin(t*16.6f)*Cos(t*7.21f);
            float x=1605+28*loosen-23*kick+39*clench;
            float y=893+42*loosen-39*kick+27*clench+3*tension;
            float w=1482+43*loosen+37*kick;
            float angle=10.8f-5.8f*loosen+2.4f*kick+3.1f*clench;
            Joint(v,uv,x,y,w,height/1024f,.58f,index==0?.612f:index==1?.59f:.63f,
                angle,new Color(.932f,.92f,.96f),18+30*kick+7*loosen);
        }
    }
}
