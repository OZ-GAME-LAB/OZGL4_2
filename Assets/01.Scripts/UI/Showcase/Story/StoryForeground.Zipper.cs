using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    public sealed partial class StoryForeground
    {
        Vector4 zipperUV,shutUV;

        // 입술 윗줄은 끈 앞, 안감은 끈 뒤에 놓는다. 지퍼 손잡이는 같은 원화의 마지막 프레임에서 읽는다.
        internal void Zip(in StoryHands pose,Sprite[] mouth,bool behind=false)
        {
            if(mouth==null || mouth.Length==0 || !mouth[mouth.Length-1]){Show(null,0,false);return;}
            var sprite=mouth[mouth.Length-1];
            shutUV=UnityEngine.Sprites.DataUtility.GetOuterUV(mouth[0]);
            zipperUV=UnityEngine.Sprites.DataUtility.GetOuterUV(sprite);
            Perform(pose,behind?Layer.Patch:Layer.Clasp,sprite.texture);
        }

        Vector2 JawPosition(float x,float y)=>hand.jawOrigin+hand.jawU*x+hand.jawV*y;
        Vector2 ZipUV(float x,float y)=>new Vector2(Lerp(zipperUV.x,zipperUV.z,x),Lerp(zipperUV.w,zipperUV.y,y));

        static Vector3 OnStage(Vector2 at)=>new Vector3(at.x-960,540-at.y);
        void ZPair(VertexHelper v,float x,float top,float low,float u,float uvTop,float uvLow,Color a,Color b,bool connect)
        {
            int j=v.currentVertCount;
            v.AddVert(OnStage(JawPosition(x,top)),a,ZipUV(u,uvTop));
            v.AddVert(OnStage(JawPosition(x,low)),b,ZipUV(u,uvLow));
            if(connect){v.AddTriangle(j-2,j-1,j);v.AddTriangle(j,j-1,j+1);}
        }

        // 열린 입과 닫힌 입 모두 오른쪽에 손잡이가 그려져 있다. 움직일 때 원래 손잡이
        // 자리만 닫힌 입 왼쪽 끝의 바느질로 잇는다. 가죽 결은 바깥쪽에서 원화와 섞는다.
        void JoinTeeth(VertexHelper v,float alpha)
        {
            var open=zipperUV;
            zipperUV=shutUV;
            for(int i=0;i<=19;i++){
                float u=i/19f;
                float x=.697f+u*.29f;
                float f=Ease(u,0,.168f)*(1-Ease(u,.79f,1));
                float shift=Lerp(.034f,0,u);
                var c=new Color(.96f,.96f,.98f,alpha*f);
                var soft=c;soft.a=0;
                float uv=1.009f-x;
                ZPair(v,x,.217f,.336f,uv,.217f-shift,.336f-shift,soft,c,i>0);
            }
            for(int i=0;i<=19;i++){
                float u=i/19f;
                float x=.697f+u*.29f;
                float f=Ease(u,0,.168f)*(1-Ease(u,.79f,1));
                float shift=Lerp(.034f,0,u);
                var c=new Color(.96f,.96f,.98f,alpha*f);
                ZPair(v,x,.336f,.838f,1.009f-x,.336f-shift,.824f,c,c,i>0);
            }
            for(int i=0;i<=19;i++){
                float u=i/19f;
                float x=.697f+u*.29f;
                float f=Ease(u,0,.168f)*(1-Ease(u,.79f,1));
                var c=new Color(.96f,.96f,.98f,alpha*f);
                ZPair(v,x,.838f,.958f,1.009f-x,.824f,.855f,c,c,i>0);
            }
            for(int i=0;i<=19;i++){
                float u=i/19f;
                float x=.697f+u*.29f;
                float f=Ease(u,0,.168f)*(1-Ease(u,.79f,1));
                var c=new Color(.96f,.96f,.98f,alpha*f);
                ZPair(v,x,.958f,1,1.009f-x,.855f,.958f,c,Color.clear,i>0);
            }
            zipperUV=open;
        }

        // 검만 놓고 금실은 계속 쥔다. 검이 내려가자 오른쪽에 있던
        // 손잡이가 왼쪽으로 미끄러지고, 지나간 만큼만 지퍼 안의 이가 드러난다.
        void Unzip(VertexHelper v)
        {
            bool dropping=hand.key=="dropSteel";
            float open=dropping?Ease(hand.t,.53f,.905f):1;
            float alpha=Ease(open,.002f,.13f);
            if(alpha<.004f)return;
            JoinTeeth(v,alpha);
            // 원래 손잡이 끝의 금속은 덮개의 오른쪽 아래까지 걸쳐 있다.
            var original=zipperUV;
            zipperUV=shutUV;
            for(int row=0;row<3;row++)
            for(int i=0;i<=12;i++){
                float u=i/12f;
                float x=Lerp(.788f,.982f,u);
                float blend=Ease(u,.01f,.28f)*(1-Ease(u,.713f,1));
                var c=new Color(.945f,.943f,.98f,blend*alpha);
                var edge=c;edge.a=0;
                float sample=.51f-u*.164f;
                if(row==0)ZPair(v,x,.738f,.837f,sample,.691f,.755f,edge,c,i>0);
                else if(row==1)ZPair(v,x,.837f,.96f,sample,.755f,.832f,c,c,i>0);
                else ZPair(v,x,.96f,1.043f,sample,.832f,.871f,c,edge,i>0);
            }
            zipperUV=original;
            float at=.825f-.56f*open;
            float jolt=dropping?Exp(-Pow((hand.t-.909f)/.099f,2)):0;
            // 당겨진 쪽의 끝은 닫혀 있고 가운데가 먼저 아래로 벌어진다.
            for(int row=0;row<5;row++)
            for(int i=0;i<=38;i++){
                float u=i/38f;
                float x=Lerp(at-.016f,.837f,u);
                float height=Clamp01(open*2.2f);
                float edge=Ease(u,0,.152f)*(1-Ease(u,.842f,1));
                float lift=Pow(Max(0,Sin(PI*u)),.84f)*height;
                float h=.538f-(x-.651f)*(x-.651f)*1.06f;
                float room=hand.key=="mouthStar"?.061f:0;
                float h1=h-(.204f+room+.037f*jolt)*lift;
                float h2=h+(.206f+room+.078f*jolt)*lift;
                var ink=new Color(1,.984f,.96f,alpha*edge);
                var fade=ink;fade.a=0;
                float sample=.437f+PingPong(.61f*u,.211f);
                float top=.415f-.199f*Max(0,.553f-sample);
                if(row==0)ZPair(v,x,h1-.183f,h1-.047f,sample,top-.173f,top-.057f,fade,ink,i>0);
                else if(row==1)ZPair(v,x,h1-.047f,h1+.066f,sample,top-.057f,top+.051f,ink,ink,i>0);
                else if(row==2)ZPair(v,x,h1+.064f,h2-.058f,sample,top+.049f,.571f,ink,ink,i>0);
                else if(row==3)ZPair(v,x,h2-.059f,h2+.093f,sample,.57f,.718f,ink,ink,i>0);
                else ZPair(v,x,h2+.093f,h2+.224f,sample,.718f,.824f,ink,fade,i>0);
            }
            float angle=dropping?-9+41*Sin(PI*open)+17*Cos(28*(hand.t-.906f))*Exp(-7*Max(0,hand.t-.906f))*open:-9;
            var center=JawPosition(at,.534f-(at-.651f)*(at-.651f)*1.06f);
            Pull(v,center,angle,alpha,true);
        }

        void Clasp(VertexHelper v)
        {
            if(hand.key is "dropSteel" or "tension" or "answerTwice" or "mouthStar"){Unzip(v);return;}
            float seal=Clamp01(hand.pinch);
            float at=hand.CatchSlider;
            float shut=1-hand.slack;
            float pulse=1-.36f*hand.tension;
            float alpha=SmoothStep(0,1,InverseLerp(.025f,.5f,shut))*(hand.key=="catchFall"?Ease(hand.t,.12f,.39f):1);
            if(alpha<.003f)return;
            float close=Ease(seal,.001f,.079f);
            // 좌우 끝은 원래 입에 서서히 섞는다. 윗니에 가려진 실 끝은 가방에 고정된다.
            for(int i=0;i<=26;i++){
                float u=i/26f;
                float x=Lerp(.191f,.77f,u);
                float blend=Ease(u,.01f,.31f)*(1-Ease(u,.82f,.99f));
                if(hand.Caught)blend*=1-Ease(x,at-.006f,at+.024f);
                float boundary=.35f+.094f*(1-Pow(1-u,2.61f))-.016f*u;
                float y=boundary+blend*(.033f+.061f*seal);
                var c=new Color(1,.97f,.92f,alpha*blend);
                var soft=c;soft.a=0;
                ZPair(v,x,y-.302f,y,x,boundary-.307f,boundary+.019f,soft,c,i>0);
            }
            if(seal<=.004f)return;
            Pull(v,JawPosition(at,.502f),7+7*Sin(14*hand.t)*pulse-22*hand.tension,alpha*close,false);
        }

        // 끈이 지퍼의 이빨 앞으로 늘어진다. 닫힌 이빨은 반드시 끈보다 아래에 놓는다.
        void ClosedTrack(VertexHelper v)
        {
            float seal=Clamp01(hand.pinch);
            if(seal<.004f)return;
            float at=hand.CatchSlider;
            float alpha=SmoothStep(0,1,InverseLerp(.025f,.5f,1-hand.slack));
            for(int edge=-1;edge<=1;edge+=2)
            for(int i=0;i<=17;i++){
                float u=i/17f;
                float x=Lerp(at,.796f,u);
                float y=.496f-.064f*Ease(u,0,1)*seal;
                var c=new Color(.91f,.94f,.98f,alpha*Min(1,seal*4));
                if(edge<0)ZPair(v,x,y-.069f,y+.012f,.285f+.346f*u,.355f,.448f,c,c,i>0);
                else ZPair(v,x,y,y+.088f,.285f+.346f*u,.448f,.357f,c,c,i>0);
            }
        }

        void Pull(VertexHelper v,Vector2 top,float angle,float a0,bool bread)
        {
            angle*=Deg2Rad;
            float cs=Cos(angle),sn=Sin(angle);
            for(int row=0;row<=12;row++){
                float t=row/12f;
                float width=row==0?.026f:row<3?.054f:row<9?.039f:row<12?.057f:.03f;
                float mid=row<2?.797f:.791f+t*.076f;
                if(bread){
                    mid=row<2?.821f:.827f+t*.069f;
                    width=row==0?.026f:row<3?.048f:row<9?.034f:row<12?.042f:.026f;
                }
                int baseIndex=v.currentVertCount;
                for(int j=-1;j<=1;j+=2){
                    float dx=mid-(bread?.823f:.795f)+j*width;
                    float dy=bread?t*.492f-.078f:t*.602f-.109f;
                    float ratio=hand.jawV.magnitude/Max(1,hand.jawU.magnitude);
                    var pos=top+hand.jawU*(dx*cs-dy*sn*ratio)+hand.jawV*(dy*cs+dx*sn/ratio);
                    v.AddVert(OnStage(pos),new Color(1,.99f,.91f,a0),ZipUV(mid+j*width,bread?.449f+t*.497f:.379f+t*.593f));
                }
                int p=baseIndex;
                if(row>0){v.AddTriangle(p-2,p-1,p);v.AddTriangle(p,p-1,p+1);}
            }
        }
    }
}
