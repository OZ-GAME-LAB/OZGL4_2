using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;
using static GameLab.UI.BagStory;

namespace GameLab.UI
{
    public sealed partial class BagStoryView
    {
        // 손잡이부터 바뀐다. 덮개가 흔들려도 매듭은 손잡이 위의 같은 자리에 남는다.
        void DressHandle(bool still)
        {
            if(floor!=6 || story.Hunt || !foundation || !loose || !clasp || !Bag)return;
            bool wind=beat.gesture==Gesture.WrapHandle;
            bool hold=beat.gesture==Gesture.HoldEnd;
            if(!wind && !hold && !(changing && !changed)){
                if(beat.change)foundation.Show(null,0,false);
                return;
            }
            float age=wind&&!still?spokenTime:5;
            var h=new StoryHands{ key="wind", t=age, zoom=1 };
            if(wind){
                float lean=Rise(age,0,.66f)*(1-Rise(age,2.86f,3.55f));
                float jerk=Pulse(age,2.65f,.076f);
                float scale=1+.253f*lean;
                var slot=dialogue.bagSlot;
                slot.localScale=Vector3.one*(homeScale*scale);
                slot.anchoredPosition=home+new Vector2(240,-347)*(homeScale*(1-scale))+new Vector2(76*lean+9*jerk,0);
                float x=age<.843f?-.41f:-.41f+.86f*h.Cover;
                var eye=new BagPose{
                    gaze=new Vector2(x,-.83f*lean),wide=.61f*lean,pupil=.18f*lean,
                    blink=Clamp01(1.18f*jerk),brow=.68f*lean,smile=Rise(age,2.71f,3.2f)*.52f
                };
                Bag.face.ShowMeal(eye,0);
                Bag.ApplyPose(still);
            }
            h.Attach(Bag,foundation.rectTransform,false);
            var leather=Glove("Leather/bread1");
            foundation.Perform(h,StoryForeground.Layer.Braid,leather);
            if(age>3.54f)return;
            loose.Perform(h,StoryForeground.Layer.Ribbon,leather);
            var hand=Glove("longPinch");
            jaws.Perform(h,StoryForeground.Layer.Carry,hand);
            clasp.Perform(h,StoryForeground.Layer.Forearm,hand);
        }
    }

    internal partial struct StoryHands
    {
        internal Vector2 gripBase,gripX,gripY;
        internal Vector2 leftTip,rightTip,touch;
        internal float Cover=>.27f*Ease(t,.812f,1.209f)+.28f*Ease(t,1.269f,1.676f)+
            .24f*Ease(t,1.754f,2.106f)+.21f*Ease(t,2.136f,2.56f);
        internal Vector2 OnGrip(float x,float y)=>gripBase+gripX*x+gripY*y;
        internal float KnotPull=>Beat(t,2.65f,.082f);
        internal float TurnEnd=>Ease(t,2.26f,2.684f);

        void WindHandle()
        {
            float reach=Ease(t,.015f,.768f),release=Ease(t,2.777f,3.435f);
            float arrive=Ease(t,.14f,.893f),outward=Ease(t,2.824f,3.532f);
            float arc=(Cover-.5f)*2;
            float twist=PI*(.01f+7*Cover);
            float puff=1-TurnEnd;
            touch=OnGrip(164+147*Cover,18+arc*arc*26);
            var peg=OnGrip(167,48);
            leftTip=Vector2.Lerp(new Vector2(-94,1086),peg,reach);
            leftTip+=new Vector2(-17*Sin(reach*PI)+5*Sin(t*16)*puff-71*release+8*KnotPull,
                1042*release-55*Sin(PI*reach)+5*Sin(11*t)*puff);
            var over=new Vector2(73+34*Cos(twist)*puff+28*KnotPull-48*TurnEnd,
                83*Sin(twist)*puff+8+14*TurnEnd+6*KnotPull);
            rightTip=Vector2.Lerp(new Vector2(1207,1233),touch+over,arrive);
            rightTip+=new Vector2(-43*Sin(PI*arrive)+692*outward,833*outward-107*Sin(PI*arrive));
            turn=61-8*arrive+5*Sin(twist)*puff-7*TurnEnd+13*outward;
            Pin(1626+101*(1-arrive)+38*Cos(twist)*puff,69,484,rightTip);
        }
    }

    public sealed partial class StoryForeground
    {
        // 2단계 원단의 실제 결을 쓴다. 손끝이 감은 만큼만 손잡이에 새 천이 남는다.
        void Braid(VertexHelper v)
        {
            var h=hand;
            float cover=h.Cover;
            if(cover<=0)return;
            const int n=48;
            int start=v.currentVertCount;
            float lower=158,upper=Lerp(lower,320,cover);
            for(int i=0;i<=n;i++){
                float x=Lerp(lower,upper,i/(float)n);
                float a=Abs((x-239)/80);
                float limit=Min(62,44+23*a*a);
                float light=1-.19f*(1-h.TurnEnd)*Ease(x,upper-32,upper);
                var c=new Color(light,light,light);
                for(int j=0;j<2;j++){
                    float y=j*limit;
                    var xy=h.OnGrip(x,y);
                    v.AddVert(new Vector3(xy.x-960,540-xy.y),c,new Vector2((4+x*2)/2048,1-(4+y*2)/2048));
                }
                if(i==0)continue;
                int k=start+2*i;
                v.AddTriangle(k-2,k-1,k);
                v.AddTriangle(k,k-1,k+1);
            }
        }

        void Handkerchief(VertexHelper v)
        {
            var h=hand;
            float open=1-Ease(h.t,2.635f,2.846f);
            if(open<=0)return;
            float enter=Ease(h.t,.733f,.98f);
            float slack=Lerp(211,31,enter)-24*h.KnotPull;
            var a=Vector2.Lerp(h.leftTip,h.touch,enter);
            var b=h.rightTip;
            var fold=new Vector2(-24*Sin(h.t*13)*enter,slack);
            var curve=new StoryCord(a,a+fold+new Vector2(32,9),b+fold-new Vector2(34,28),b);
            // 얇은 아랫면을 한 겹 더 그려서 손끝이 조일 때 주름이 보인다.
            for(int pass=0;pass<2;pass++){
                const int n=26;
                int start=v.currentVertCount;
                for(int i=0;i<=n;i++){
                    float u=i/(float)n;
                    var top=curve.At(u);
                    var tangent=curve.At(Min(u+.023f,1))-curve.At(Max(u-.023f,0));
                    var cross=new Vector2(-tangent.y,tangent.x).normalized;
                    float rip=Sin(10*u+.4f+h.t*3);
                    float width=open*(18+7*Sin(PI*u)+2*rip)*(1-.52f*enter-.23f*h.TurnEnd);
                    float light=.87f+.096f*Sin(16*u+h.t*3);
                    for(int j=0;j<3;j++){
                        var point=top+cross*width*(j-1);
                        if(pass==0)point+=new Vector2(-3,8);
                        float l=light*(j==1?1:j==0?.83f:.64f);
                        Color c=pass==0?new Color(.014f,.009f,.003f,.44f*open):new Color(l,.93f*l,.81f*l,open);
                        v.AddVert(new Vector3(point.x-960,540-point.y),c,
                            new Vector2((411+125*u)/2048f,1-(34+14*j)/2048f));
                    }
                    if(i==0)continue;
                    for(int j=0;j<2;j++){
                        int k=start+3*i+j;
                        v.AddTriangle(k-3,k-2,k);
                        v.AddTriangle(k,k-2,k+1);
                    }
                }
            }
        }

        void Forearm(VertexHelper v)
        {
            var box=hand.frame;
            var uv=new Rect(0,0,1,1);
            var shade=box;
            shade.center+=new Vector2(-6,17);
            Stamp(v,shade,uv,new Color(.016f,.01f,.007f,.39f),hand.turn);
            Stamp(v,box,uv,new Color(.972f,.914f,.866f),hand.turn);
        }
        void CarryCloth(VertexHelper v)
        {
            float angle=-69+9*Ease(hand.t,.23f,.81f)-8*Ease(hand.t,2.72f,3.36f);
            float scale=.895f+.119f*(1-Ease(hand.t,.1f,.83f));
            var pivot=hand.leftTip+StoryHands.Spin(new Vector2(-767,-13.5f)*scale,angle);
            var size=new Vector2(1672,941)*scale;
            var region=new Rect(1,0,-1,1);
            PlacePiece(v,region,pivot+new Vector2(6,18),size,new Color(.043f,.011f,.003f,.41f),angle);
            PlacePiece(v,region,pivot,size,new Color(.93f,.872f,.835f),angle);
        }
    }
}
