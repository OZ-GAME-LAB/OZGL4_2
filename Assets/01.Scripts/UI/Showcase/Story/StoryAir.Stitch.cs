using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    public sealed partial class StoryAir
    {
        // 네 매듭을 스친 불빛이 마지막 빈 고리에 잠깐 머문다.
        static void Burial(VertexHelper v,float t,bool still)
        {
            float flicker=still?0:.038f*Sin(25*t)+.041f*Sin(8.3f*t);
            float flame=still?.8f:.69f+flicker+.26f*HuntShot.Hit(t,2.066f,.211f);
            Glow(v,851,-131,269,391,new Color(1,.27f,.019f,.223f*flame));
            Glow(v,863,-135,103,178,new Color(1,.62f,.074f,.33f*flame));
            if(still)return;
            float spark=HuntShot.Up(t,.1f,2.51f);
            for(int i=0;i<4;i++){
                float f=HuntShot.Hit(t,.413f+.327f*i,.251f);
                float x=i switch{0=>446,1=>688,2=>936,_=>1176};
                Glow(v,x-960,56,82,67,new Color(1,.16f,.028f,.235f*f));
                Glow(v,x-976,67,21,7,new Color(1,.53f,.17f,.36f*f));
            }
            float y=276+115*spark+28*Pow(spark,9);
            var p=new Vector2(848+585*spark,y);
            float travel=Sin(PI*spark);
            Glow(v,p.x-960,540-p.y,76,24,new Color(1,.51f,.04f,.34f*travel));
            for(int i=0;i<11;i++){
                float age=Repeat(t*.12f+Seed(i+95),1);
                float x=1151+481*Seed(23+i)-32*age+22*Sin(t*.59f+i);
                float intensity=Sin(PI*age)*Seed(2+i);
                Glow(v,x-960,236-age*321,1.8f,2.31f,new Color(1,.77f,.49f,.48f*intensity));
            }
            // 비어 있는 고리에서 주인의 검지까지 빛이 튄다.
            float slip=HuntShot.Hit(t,2.13f,.143f);
            if(slip>.002f){
                Glow(v,481,115,45,25,new Color(1,.58f,.085f,.53f*slip));
                Glow(v,-128,260,59,21,new Color(1,.55f,.071f,.38f*slip));
            }
        }

        // 바깥에서 튄 피와 구별되게 실구멍 안에서 작은 방울들이 먼저 맺힌다.
        static void ThroughStitches(VertexHelper v,float t,bool still)
        {
            var arm=new HuntShot.WhiteKnuckles(t,true,1,still);
            float sn=Sin(arm.angle*Deg2Rad),cs=Cos(arm.angle*Deg2Rad);
            Vector2 Point(float x,float y)=>arm.seam+new Vector2(cs*x-sn*y,sn*x+cs*y);
            static float Arch(float x)=>-.46f*x+.00103f*x*x;
            Color wet=new(.41f,.004f,.013f,.94f),deep=new(.175f,.002f,.013f),flash=new(.94f,.244f,.105f,.76f);
            // 솔기의 꺾인 면을 따라 고이고, 검집 쪽으로 무게가 실린 두 방울만 떨어진다.
            float open=HuntShot.Up(t,.006f,.64f);
            for(int k=0;k<10;k++){
                float x=13+31*k;
                float swell=HuntShot.Up(t,.041f+k*.046f,.31f+k*.101f);
                float radius=(k==1||k==4||k==7?13:7)*swell;
                var drop=Point(x,Arch(x)+radius*.34f);
                InkSpot(v,drop,radius*1.54f,radius*1.692f,new Color(.119f,0,.01f,.43f*swell));
                InkSpot(v,drop,radius,radius*1.15f,wet);
                InkSpot(v,drop-new Vector2(2,.61f*radius),radius*.46f,radius*.154f,flash);
            }
            var top=Point(59,-19);
            for(int i=0;i<28;i++){
                float x=59+(i+1)*6.3f*open;
                var p=Point(x,Arch(x)+3+Sin(x*.077f));
                float s=Max(.2f,(7+.79f*Cos(i*1.6f))*open);
                Segment(v,top,p,s+2.3f,s+1.77f,deep,deep);
                Segment(v,top,p,s,s,wet,wet);
                top=p;
            }
            void Trail(float x,float age,float length,float width,float frequency,float bend){
                if(age<=0)return;
                float w=HuntShot.Up(age,.006f,.27f);
                float raw=HuntShot.Up(age,.04f,.956f);
                float progress=Pow(raw,1.45f);
                var a=Point(x,Arch(x)+3);
                Vector2 last=a;
                float tail=width*w;
                for(int j=1;j<=28;j++){
                    float q=j*progress/28;
                    float shimmer=Sin(q*27+frequency);
                    float b=width*w*(.55f+.45f*Pow(1-q,2)+.16f*shimmer);
                    float distance=length*q;
                    var here=Point(x+bend*q+8*Sin(q*7)+4*shimmer*q,Arch(x)+4+distance);
                    Segment(v,last,here,tail+2,b+2,deep,deep);
                    Segment(v,last,here,tail,b,wet,wet);
                    if(q>.16f && shimmer>.15f){
                        var glint=new Vector2(.56f*b,-.42f*b);
                        Segment(v,last-glint,here-glint,1.12f,1.42f,flash,flash);
                    }
                    last=here;tail=b;
                }
                float slip=HuntShot.Up(age,.57f,1.106f);
                float r=(.79f+Sin(PI*slip)*.89f)*width*w;
                InkSpot(v,last,r*1.18f,r*1.65f,deep);
                InkSpot(v,last,r,r*1.49f,wet);
                InkSpot(v,last-new Vector2(.26f,.68f)*r,r*.47f,r*.29f,flash);
                if(still || age<=.926f || age>=1.52f)return;
                float fall=age-.926f;
                var tip=last+new Vector2(-119*fall,80*fall+2320*fall*fall);
                float scale=width*1.38f*(1-HuntShot.Up(fall,.409f,.575f));
                if(fall<.16f)Segment(v,last,tip,3.4f*(1-fall/.16f),scale*.67f,wet,deep);
                InkSpot(v,tip,scale,scale*(1.4f+8*fall),wet);
                InkSpot(v,tip-new Vector2(2.6f,1.31f*scale),scale*.319f,scale*.7f,flash);
            }
            Trail(64,t-.104f,271,9.53f,.23f,-258);
            Trail(136,t-.355f,137,6.21f,1.82f,-18);
            Trail(234,t-.83f,371,8.81f,3.32f,65);
            Trail(41,t-1.117f,187,6.44f,.872f,-189);
        }
    }
}
