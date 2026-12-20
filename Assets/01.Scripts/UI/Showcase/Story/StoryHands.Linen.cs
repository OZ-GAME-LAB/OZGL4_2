using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    internal partial struct StoryHands
    {
        internal float DressProgress=>Ease(t,.53f,2.55f);
        internal float LastPress=>Beat(t,2.51f,.16f);
        internal float Apply=>Ease(t,.02f,.55f)*(1-Ease(t,2.63f,3.194f));
        internal float FoldTurn=>-5.4f-4.8f*Sin(4*PI*DressProgress)-4*LastPress;

        internal Vector2 RollCenter
        {
            get{
                float cross=DressProgress;
                float behind=Sin(4*PI*cross-.87f);
                var joint=Hand(969-375*cross+23*behind,594+91*behind-11*LastPress);
                var approach=new Vector2(517,-762);
                var far=t>2?new Vector2(590,-840):approach;
                return joint+far*(1-Apply);
            }
        }

        internal Rect Roll
        {
            get{
                const float s=.86f;
                var box=new Rect(0,0,1672*s,941*s);
                box.center=RollCenter-Spin(new Vector2(601-836,754-470.5f)*s,FoldTurn);
                return box;
            }
        }
    }

    public sealed partial class StoryForeground
    {
        // 같은 장갑의 두 상태를 맞대어, 손등 굴곡을 따라 감은 자리부터 거즈가 남는다.
        void DressWound(VertexHelper v)
        {
            float p=hand.DressProgress;
            // 드러난 손등 위에 솔기를 먼저 그리고 감은 만큼만 그 위를 거즈로 덮는다.
            if(p<1)hand.SplitGlove(v);
            if(p<=0)return;
            if(p>=1){
                Stamp(v,hand.frame,new Rect(0,0,1,1),new Color(.92f,.85f,.83f),hand.turn);
                return;
            }
            int start=v.currentVertCount;
            const int rows=24;
            for(int j=0;j<=rows;j++){
                float y=941*j/(float)rows;
                float edge=1132-765*p-.29f*(y-636)+10*Sin(4*PI*p+3*y/941);
                float dim=Lerp(1,.91f,j/(float)rows);
                var color=new Color(.92f*dim,.85f*dim,.83f*dim);
                for(int side=0;side<3;side++){
                    float x=side==0?edge:side==1?edge+12:1672;
                    var q=hand.Hand(x,y);
                    var tint=side==0?color*.62f:color;
                    tint.a=1;
                    v.AddVert(new Vector3(q.x-960,540-q.y),tint,new Vector2(x/1672,1-y/941));
                    if(j==0||side==0)continue;
                    int i=start+j*3+side;
                    v.AddTriangle(i-4,i-1,i);v.AddTriangle(i-4,i,i-3);
                }
            }
            float tension=Ease(p,0,.13f)*(1-Ease(p,.83f,1));
            if(tension<=.01f)return;
            // 붕대 끝은 항상 장갑과 두루마리 양쪽에 고정한다.
            var rest=hand.Hand(1033-518*p,592+141*Cos(p*4*PI));
            var roll=hand.RollCenter+new Vector2(67,28);
            var tape=StoryCord.Hang(rest,roll,18*(1-hand.LastPress),19);
            for(int j=0;j<=12;j++){
                float k=j/12f;
                float light=.73f+.23f*Sin(PI*k);
                var tint=new Color(light,.95f*light,.96f*light,tension);
                for(int side=0;side<2;side++){
                    var a=tape.At(k)+Vector2.Lerp(new Vector2(-37,8),new Vector2(46,-29),side)*(.82f+.18f*k);
                    v.AddVert(new Vector3(a.x-960,540-a.y),tint,new Vector2((674+98*side)/1672f,1-(554+136*k)/941));
                }
                if(j==0)continue;
                int i=v.currentVertCount-2;
                v.AddTriangle(i-2,i-1,i);v.AddTriangle(i,i-1,i+1);
            }
        }

        void DressWoundHand(VertexHelper v)
        {
            float close=hand.Apply;
            if(close<=.002f)return;
            var box=hand.Roll;
            var shade=box;
            shade.y+=36+75*(1-close);
            shade.x-=38+41*(1-close);
            var full=new Rect(0,0,1,1);
            Stamp(v,shade,full,new Color(.015f,.007f,.019f,.62f*close*close),hand.FoldTurn);
            Stamp(v,box,full,new Color(.94f,.93f,.965f),hand.FoldTurn);
        }
    }
}