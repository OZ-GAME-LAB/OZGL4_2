using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    public sealed partial class StoryForeground
    {
        // 돌바닥에서 끈 끝을 고정하고 하중이 옮겨가는 쪽을 축으로 가방을 세운다.
        readonly struct StreetPose
        {
            readonly Vector2 pivot,foot;
            readonly float angle,scale,lean,tilt;
            public StreetPose(VowFrame f)
            {
                angle=f.roll;
                scale=f.size;
                bool weak=f.key=="vowHome";
                float end=weak?1329:1152;
                float left=weak?344:305;
                float x=Lerp(left,end,Ease(angle,-4,4));
                pivot=new Vector2(x,weak?904:913);
                foot=f.slot+Vector2.right*((x-797)*scale)+new Vector2(0,5+Abs(angle)*.6f);
                lean=(weak?6.1f:2.1f)+f.load*(weak?5.4f:2.94f)-3*f.press;
                tilt=(weak?-.023f:.024f)*f.load;
            }
            public Vector2 Place(float x,float y)
            {
                // Perspective of the front and side as weight travels across the base.
                float u=(x-800)/750;
                float z=1+tilt*u;
                Vector2 plane=new Vector2(x-pivot.x+(914-y)*Sin(lean*Deg2Rad),(y-pivot.y)*Cos(lean*Deg2Rad));
                return foot+StoryInk.Turn(plane*scale/z,angle);
            }
        }
        static void AlongStone(StoryInk a,VowFrame f,VowPlane plane)
        {
            var pose=new StreetPose(f);
            bool weak=f.key=="vowHome";
            if(weak && f.t>=1.504f && f.t<3.348f && !f.still){
                if(plane==VowPlane.Panel)Print(a,Color.white);
                if(plane==VowPlane.Action)LastGrip(a,f.t);
                return;
            }
            var main=pose.Place(weak?569:393,363);
            var lip=pose.Place(903,491);
            var foot=f.slot;
            if(plane==VowPlane.Under){
                Print(a,Color.white);
                return;
            }
            if(plane==VowPlane.Panel){
                // Panelling, hand loop and shell take the same projected foothold.
                var c=Color.Lerp(new Color(.987f,.904f,.917f),new Color(.689f,.659f,.738f),weak?.34f:0);
                int rows=16,cols=22;
                for(int j=0;j<=rows;j++)for(int i=0;i<=cols;i++){
                    float u=(float)i/cols,v=(float)j/rows;
                    var p=pose.Place(1672*u,941*v);
                    var tint=Color.Lerp(c,new Color(.58f,.467f,.589f),.41f*v*v);
                    a.Vertex(p,tint,u,v);
                    if(j>0&&i>0)a.Link(cols+1);
                }
                return;
            }
            if(plane==VowPlane.Touch){
                if(!weak && f.spark>0){
                    var pulse=new Color(.984f,.745f,.496f,f.spark);
                    float r=39f+7*f.load;
                    Vector2 Q(float x,float y)=>lip+StoryInk.Turn(new Vector2(x,y)*r,f.roll-9);
                    a.Tile(Q(-1,-1),Q(1,-1),Q(1,1),Q(-1,1),pulse,pulse);
                }
                return;
            }
            if(plane==VowPlane.Finish){
                // Crochet the upturned thumb back into the foreground as the bag crosses behind.
                if(weak && f.travel>.04f)CoverCuff(a);
                return;
            }
            if(!weak){
                var glow=new Color(1,.433f,.072f,.42f*f.spark);
                a.Wash(lip,144,104,glow,-9);
                a.Wash(lip,53,56,new Color(1,.83f,.361f,.543f*f.load));
                a.Wash(foot+new Vector2(129,8),176,34,new Color(1,.267f,.036f,.141f*f.spark));
            }else{
                float q=f.lid;
                if(q>.001f){
                    var l=pose.Place(953,425);var r=pose.Place(1230,412);
                    a.Curve(l,pose.Place(1010,442+67*q),pose.Place(1181,416+51*q),r,2+34*q,new Color(.052f,.043f,.078f,.974f),24,4);
                }
            }
            // 2점 지지. 앞끈이 걸려 팽팽해지기 전에는 뒷끈으로만 버틴다.
            var ground=f.near;
            float load=f.load;
            float tension=Clamp01(Vector2.Distance(main,ground)/(weak?434:372));
            var sag=(1-tension)*94;
            var elbow=main+new Vector2(-91-11*load,143+sag);
            var drag=Vector2.Lerp(elbow,ground,.65f)+new Vector2(0,73*(1-tension)+14);
            var mid=main;
            var m=Color.Lerp(new Color(.021f,.009f,.029f,.197f),new Color(.022f,.009f,.032f,.562f),tension);
            a.Wash(ground+new Vector2(-34,11),100,17,m,-4);
            a.Wash(ground+new Vector2(4,8),35,11,new Color(.017f,.009f,.015f,.837f));
            Band(a,mid,elbow,drag,ground,weak?32:34,0);
            a.Dot(main,14,14,new Color(.351f,.195f,.143f));
            a.Dot(main,8,8,new Color(.959f,.585f,.218f));
            a.Wash(main,27,17,new Color(1,.54f,.148f,.24f));
            if(f.still)return;
            float t=f.t;
            float s=weak?t<1.84f?t-.585f:t<3.25f?t-2.36f:t-3.4f:
                f.key=="vowSlip"?t<1?t-.112f:t-1.17f:f.key=="vowDrag"?t-.103f:2;
            if(s>=0 && s<.53f){
                float now=s/.53f;
                for(int i=0;i<18;i++){
                    float x=(31+i*4)*Sin(i*5.21f)*now;
                    float y=-184*now*(.35f+.65f*Abs(Cos(i)))*(1-now);
                    var p=ground+new Vector2(x,y+3*Sin(i));
                    a.Dot(p,1+i%3,.66f+i%2,new Color(.952f,.526f,.228f,.89f*(1-now)),74*i+now*113);
                }
            }
        }
        static void LastGrip(StoryInk a,float t)
        {
            float reach=Ease(t,1.526f,2.06f);
            float skid=Ease(t,2.085f,2.392f);
            float catchRock=Ease(t,2.49f,2.936f);
            float tense=Ease(t,2.948f,3.42f);
            float spring=Pulse(t,2.396f,.064f);
            var p=new Vector2(438+463*reach-241*skid+163*catchRock,635-137*reach+78*skid-25*catchRock-58*Sin(PI*reach)+7*spring);
            var start=new Vector2(-216,528+116*skid-248*tense);
            var behind=new Vector2(241,783-234*reach+233*skid-187*tense);
            var before=p+new Vector2(-185,12+86*skid-105*catchRock-19*tense);
            var shadow=new Vector2(12,62*(1-reach)+24-12*tense);
            var dark=new Color(.019f,.007f,.024f,.48f);
            a.Curve(start+shadow,behind+shadow,before+shadow,p+shadow,99,dark);
            a.Wash(p+new Vector2(19,26),152,58,new Color(.017f,.01f,.029f,.74f),-22);
            Band(a,start,behind,before,p,117,0);
            a.Wash(p-new Vector2(4,9),78,41,new Color(1,.44f,.11f,.27f+.22f*spring));
            a.Dot(p-new Vector2(5,9),10,3,new Color(1,.867f,.526f),-33);
            float flight=Clamp01((t-2.223f)/.524f);
            for(int i=0;i<27;i++){
                float x=Sin(9*i)*218*flight,y=Cos(i*.79f)*34*flight;
                var stone=new Vector2(742+x,574+y-482*flight*(1-flight));
                a.Line(stone,stone+new Vector2(i%6,i%4-2),2+i%4,new Color(.96f,.598f,.264f,.88f*Sin(flight*PI)),1);
            }
        }
        static void UnderStep(StoryInk a,VowFrame f)
        {
            if(f.key=="vowHome" && f.t>=1.504f && f.t<3.348f && !f.still)return;
            var pose=new StreetPose(f);
            var foot=f.slot;
            var far=pose.Place(1232,408);
            a.Wash(foot+new Vector2(87,4),388,64,new Color(.03f,.011f,.061f,.606f),3);
            a.Wash(foot+new Vector2(0,3),273,37,new Color(.015f,.006f,.028f,.836f));
            a.Wash(pose.Place(833,908),237,26,new Color(.017f,.006f,.035f,.95f),f.roll);
            a.Wash(pose.Place(1131,919),108,23,new Color(.014f,.004f,.011f,.85f),f.roll);
            a.Wash(foot+new Vector2(0,-4),201,24,new Color(.009f,.004f,.019f,.958f));
            a.Wash(f.far+new Vector2(9,4),63,13,new Color(.024f,.007f,.024f,.632f));
            Band(a,far,far+new Vector2(93,82),f.far+new Vector2(-59,-38),f.far,28,0);
        }

        static readonly Vector2[] CuffEdge={
            new(797,791),new(827,704),new(850,682),new(886,644),new(954,627),new(992,609),
            new(1049,604),new(1067,598),new(1047,573),new(1043,549),new(1052,529),new(1066,525),
            new(1099,556),new(1144,572),new(1172,580),new(1202,590),new(1242,594),
            new(1281,575),new(1314,494),new(1404,438),new(1523,421),new(1672,292)
        };
        static void CoverCuff(StoryInk a)
        {
            // 가장자리의 휘어 들어간 엄지도 원화에 있던 좌표를 그대로 따른다.
            for(int j=0;j<CuffEdge.Length;j++){
                var p=CuffEdge[j];
                a.Vertex(p,Color.white,p.x/1672,p.y/941);
                a.Vertex(new Vector2(p.x,941),Color.white,p.x/1672,1);
                if(j>0)a.Link(2);
            }
        }
    }
}
