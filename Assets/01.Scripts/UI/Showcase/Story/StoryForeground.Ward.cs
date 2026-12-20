using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    public sealed partial class StoryForeground
    {
        // 탁자에 손목을 기댄 채 두 손가락을 펴려 한다. 새끼와 약지는 마디에서 걸린다.
        static void WardHand(VertexHelper v,float t,string key,bool quiet)
        {
            bool close=key=="predBandage";
            bool leaving=key=="predRack";
            float enter=quiet || key!="predCot"?1:Ease(t,.095f,.709f);
            float leave=leaving?(quiet?1:Ease(t,.208f,.989f)):0;
            if(leave>=1 || enter<=0)return;
            float flex=close && !quiet ?
                (Ease(t,.166f,.627f)-Ease(t,.691f,1.18f))+.69f*(Ease(t,1.1f,1.402f)-Ease(t,1.48f,1.8f)):0;
            float tremor=flex*Sin(53*t)*Cos(13*t);
            float relax=quiet?0:Pulse(t,.7f,.067f)*(close || leaving?0:1);
            float reach=1-enter;
            float height=reach*(166-47*reach)+35*Sin(PI*leave);
            float turn=4.4f+5*reach+10*leave-.9f*flex+.072f*tremor;
            float a=turn*Deg2Rad;
            var along=new Vector2(Cos(a),Sin(a));
            var across=new Vector2(-along.y,along.x);
            var wrist=new Vector2(close?371:352,close?785:843)
                + new Vector2(-1397*reach-1378*leave+13*relax,186*reach-24*leave+7*relax-height);
            float size=close?1.281f:.914f;
            var anchor=new Vector2(507,587);
            const int cols=46,rows=27;
            int start=v.currentVertCount;
            for(int j=0;j<=rows;j++)for(int i=0;i<=cols;i++){
                float u=(float)i/cols,f=(float)j/rows;
                float x=u*1672,y=f*941;

                // 각 마디를 손등, 가운데 마디, 끝마디 순서로 돌린다. 붕대 밑과 손목은 고정한다.
                Vector2 p=new Vector2(x,y);
                float outer=(1-Ease(y,326,391))*Ease(x,603,729)*(1-Ease(x+.72f*y,1347,1380));
                if(outer>0 && flex>0){
                    float ring=Ease(x+.64f*y,995,1057);
                    var baseJoint=Vector2.Lerp(new Vector2(730,334),new Vector2(865,349),ring);
                    var middle=Vector2.Lerp(new Vector2(792,216),new Vector2(1001,184),ring);
                    var nail=Vector2.Lerp(new Vector2(871,228),new Vector2(1094,204),ring);
                    float force=flex+(.045f+.06f*ring)*tremor;
                    p=Hinge(p,nail,-5.75f*force*outer*Ease(x,nail.x-34,nail.x+25));
                    p=Hinge(p,middle,-8.1f*force*outer*Ease(x,middle.x-21,middle.x+43));
                    p=Hinge(p,baseJoint,4.41f*force*outer);
                }
                float finger=Ease(x,1041,1147)*(1-Ease(y,615,670));
                if(finger>0 && flex>0){
                    float fore=Ease(y+.41f*x,880,922);
                    var knuckle=Vector2.Lerp(new Vector2(1058,414),new Vector2(1061,557),fore);
                    var link=Vector2.Lerp(new Vector2(1228,334),new Vector2(1225,508),fore);
                    float force=flex+.03f*tremor;
                    p=Hinge(p,link,force*(fore*3.82f+.92f)*finger*Ease(x,1195,1260));
                    p=Hinge(p,knuckle,force*(fore*4.58f-3.14f)*finger);
                }
                p=(p-anchor)*size;
                var at=wrist+p.x*along+p.y*across;
                float level=.99f-.34f*Ease(at.y,677,1119)-.12f*reach;
                var contact=new Vector2(14+height*.51f+outer*13,17+height+outer*60);
                var uv=new Vector2(u,1-f);
                var ink=new Color(.978f*level,.897f*level,.87f*level);
                var shade=new Color(.017f,.008f,.024f,.66f-height*.002f-outer*.32f);
                v.AddVert(new Vector3(at.x+contact.x-960,540-at.y-contact.y),shade,uv);
                v.AddVert(new Vector3(at.x-960,540-at.y),ink,uv);
            }
            // 손바닥 위를 지나가는 옆 손가락의 그림자가 가장자리 밖으로 튀지 않게 전체 손을 마지막에 그린다.
            for(int layer=0;layer<=1;layer++)for(int j=0;j<rows;j++)for(int i=0;i<cols;i++){
                int k=start+layer+2*(j*(cols+1)+i);
                int next=k+2*(cols+1);
                v.AddTriangle(k,next,next+2);v.AddTriangle(k,next+2,k+2);
            }
        }

        static Vector2 Hinge(Vector2 p,Vector2 joint,float angle)=>
            angle==0?p:joint+SpinAround(p-joint,angle);


        // 10층에서 빼앗겼던 나침반. 펴지는 두 손가락으로만 밀어서 건넨다.
        static void WardCompass(VertexHelper v,Rect uv,float t,bool hand,bool still)
        {
            float across=still?1:Ease(t,.055f,.829f);
            float glide=still?1:Ease(t,.735f,1.045f);
            float stop=still?0:Pulse(t,1.054f,.06f);
            float aside=still?1:Ease(t,1.301f,2.062f);
            float lift=still?0:Ease(t,1.214f,1.395f);
            float x=868+1445*(1-across)+73*(1-glide)+3*stop;
            float y=619-214*(1-across)-29*(1-glide)+4*stop;
            if(hand){
                if(aside>=1)return;
                float handX=x+176+748*aside;
                float handY=y-41-104*lift-738*aside;
                Joint(v,uv,handX,handY,1244,.859f,.332f,.978f,
                    7.21f-3*across+5*aside,new Color(.984f,.879f,.86f),5+55*lift);
                return;
            }
            float tilt=8.5f*(1-across)-7*glide+1.38f*stop;
            float warm=.78f+.197f*Ease(across,.43f,.995f)+.05f*stop;
            Joint(v,uv,x,y,1090,.56314f,.541f,.668f,tilt,
                new Color(warm,warm*.953f,warm*.914f),2.1f*stop);
        }

        // 의자 앞발이 먼저 걸리고 뒷발이 마루에 닿는다. 손과 얼굴은 프레임 위에 남긴다.
        static void Stool(VertexHelper v,Rect uv,float t,bool still)
        {
            float drag=still?1:Ease(t,.236f,.596f);
            float clear=still?1:Ease(t,.531f,.718f);
            float weight=still?1:Ease(t,.812f,1.055f);
            float tip=still?0:Sin(PI*drag);
            float settle=still?0:Pulse(t,.711f,.071f)-.32f*Pulse(t,.848f,.044f);
            float w=1062-45*drag;
            const float r=1199f/1312f;
            float deg=2.5f*tip-.43f*settle;
            float x=114+691*drag+61*clear;
            float y=851-57*drag-20*tip+3*settle;
            var center=new Vector2(x,y)+SpinAround(new Vector2(0,-.457f*w*r),deg);
            var box=new Rect(center.x-w*.5f,center.y-.5f*w*r,w,w*r);
            // 창에서 비스듬히 들어오는 빛에 의자 그림자가 마루를 가로지른다.
            int n=v.currentVertCount;
            float edge=.54f*(1-.34f*tip);
            for(int i=0;i<4;i++){
                float u=i>1?1:0;
                float f=i==1||i==2?1:0;
                float offset=.957f-f;
                float px=x+(u-.5f)*w+offset*597;
                float py=y-23*offset+(f-.957f)*82+deg*Deg2Rad*(u-.5f)*w;
                v.AddVert(new Vector3(px-960,540-py),new Color(.023f,.015f,.06f,edge*(1-.68f*offset)),new Vector2(u,1-f));
            }
            v.AddTriangle(n,n+1,n+2);v.AddTriangle(n,n+2,n+3);
            float level=.92f-.16f*weight;
            Stamp(v,box,uv,new Color(level,level*.84f,level*.8f),deg);
        }
    }
}
