using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    public sealed partial class BagStoryView
    {
        float struckAt=-10;
        bool WaitingInSilence=>shot=="bandage" && beat.gesture is BagStory.Gesture.Hold or BagStory.Gesture.Knock;

        void LeftHand(ref StoryHands h,bool still)
        {
            if(shot!="bandage")return;
            h.Answer(story.Gripped,beat.action!=BagStory.Interaction.None,WaitingInSilence,
                shotTime-struckAt,grip/HoldSeconds,spokenTime,still);
        }
    }

    internal partial struct StoryHands
    {
        internal float touchPressure,arrival;
        internal bool holdingStrap;
        internal int finger;
        internal Rect answerBox,answerUV;
        internal float wrist;
        internal Vector2 contact;

        // 오른손은 붕대를 감고 돌 위에 둔 채, 6층에서 기워 준 왼손으로 답한다.
        internal void Answer(bool holding,bool call,bool repeat,float sinceHit,float held,float time,bool still)
        {
            if(!call && !repeat)return;
            holdingStrap=holding;
            arrival=repeat||still?1:Ease(time,.03f,.72f);
            float age=Max(0,time);
            if(holding){
                touchPressure=repeat ? 1-Ease(age,.13f,.44f)+Ease(age,1.09f,1.47f)*(1-Ease(age,3.12f,3.84f))
                    : Ease(held,0,.43f);
                finger=touchPressure>.74f?2:arrival>.7f||touchPressure>.08f?1:0;
            }else{
                float tap=Exp(-9*Max(0,sinceHit))*Cos(Max(0,sinceHit)*15);
                touchPressure=Max(0,tap);
                if(repeat)touchPressure+=Beat(age,1.23f,.091f)+Beat(age,1.66f,.1f)+.85f*Beat(age,2.18f,.126f);
                finger=arrival<.65f?0:touchPressure>.58f?2:1;
            }
            if(still){touchPressure=holding && (held>0 || repeat)?1:0;finger=holding && touchPressure>0?2:1;}
            float squeeze=Clamp01(touchPressure);
            float pause=repeat&&!still?Ease(age,2.54f,3.97f):0;
            float retreat=1-arrival;
            float x=holding?1242:667;
            float y=holding?877:632;
            float shaky=still?0:Sin(29*age)*Beat(age,1.08f,.58f)*2;
            var palm=new Vector2(x+(-366*retreat+shaky)-(holding?64:31)*squeeze-23*pause,
                y+481*retreat-(holding?76:33)*squeeze+52*pause);
            float size=.727f+.07f*retreat-.035f*squeeze;
            wrist=(holding?37:14)+4*squeeze-12*retreat-5*pause;
            int left=finger==0?0:finger==1?562:1124;
            int width=finger==2?548:562;
            answerUV=new Rect(left/1672f,0,width/1672f,1);
            answerBox=new Rect(0,0,width*size,941*size);
            var anchor=holding?new Vector2(395,281):new Vector2(352,192);
            var pivot=anchor-new Vector2(width*.5f,470.5f);
            answerBox.center=palm-Spin(pivot*size,wrist);
            contact=holding?palm:new Vector2(892,729);
        }

        // 바닥에 늘어진 끈은 잡힌 구간만 들린다. 버클도 눈도 먼저 움직이지 않는다.
        internal void Lifeless(VertexHelper v)
        {
            float pull=holdingStrap?Clamp01(touchPressure):0;
            var grip=new Vector2(1242,891);
            var hitch=Vector2.Lerp(grip,contact,pull);
            var weight=new Vector2(1448-56*pull,903-16*pull);
            var basePoint=new Vector2(1098,849);
            var corner=root+new Vector2(54,164);
            var elbow=basePoint+new Vector2(-102,-51);
            new StoryCord(root,corner,elbow,basePoint).Strap(v,24,22,false,.73f);
            var start=basePoint+new Vector2(49,24);
            var pressed=hitch+new Vector2(-49,-4-7*pull);
            new StoryCord(basePoint,start,pressed,hitch).Strap(v,22,21,false,.69f);
            new StoryCord(hitch,hitch+new Vector2(94,5+29*pull),weight+new Vector2(-78,-6),weight)
                .Strap(v,21,19,true,.68f);
        }
    }

    public sealed partial class StoryForeground
    {
        void Reply(VertexHelper v)
        {
            if(hand.arrival<.001f)return;
            var r=hand.answerBox;
            var shadow=r;
            float lift=1-Clamp01(hand.touchPressure);
            shadow.position+=new Vector2(-5,8+lift*22);
            Stamp(v,shadow,hand.answerUV,new Color(.026f,.013f,.027f,.56f),hand.wrist);
            Stamp(v,r,hand.answerUV,new Color(.9f,.82f,.79f),hand.wrist);
        }
    }
}
