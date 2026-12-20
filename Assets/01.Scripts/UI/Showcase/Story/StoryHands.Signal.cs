using UnityEngine;
using UnityEngine.UI;
using static GameLab.UI.BagStory;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    public sealed partial class BagStoryView
    {
        bool drawn;
        bool OccupyHands=>drawn || beat.gesture is Gesture.Tug or Gesture.StepBack
            or Gesture.HandleOnly or Gesture.ReachWrist or Gesture.WristStill or Gesture.Rebuff;

        bool PhysicalReply=>beat.art==null && !story.Hunt && beat.action is Interaction.Knock or Interaction.Grip;

        void PrepareReply()
        {
            if(floor!=14 || story.Final!="bread")askedAgain=false;
            else if(beat.who=="가방")askedAgain=true;
            if(Fitting)Glove("Backdrops/sorryBack");
            if(!story.Hunt){
                if(beat.gesture==Gesture.DrawSword)drawn=true;
                if(beat.gesture==Gesture.OfferSleeve || shot is "bladeLoop" or "catchHilt")drawn=false;
                if(drawn)Glove("steadySword");
                if(beat.gesture is Gesture.ReachWrist or Gesture.OfferSleeve)Glove("looseGrip");
                if(beat.gesture is Gesture.StepBack or Gesture.HandleOnly ||
                    LiftingFriend)Glove(ReplySheet);
            }
        }

        string ReplySheet=>floor<6?"earlyReply":"replyCels";

        // 같은 자리에 손을 댔을 때만 차이가 보인다. 15층에서는 끈을 스스로 들지 못한다.
        Vector2 ReplyPoint(bool hold)
        {
            if(hold && ByTheHandle)return new Vector2(home.x+236*homeScale,-home.y+31*homeScale);
            return new Vector2(home.x+(hold?525:246)*homeScale,-home.y+(hold?312:263)*homeScale);
        }

        void HandleReply(bool still)
        {
            if(story.Hunt || beat.art!=null || !clasp || !loose || !foundation || !foreground)return;
            if(Fitting){TryItOn(still);return;}
            if(LiftingFriend){ShoulderBag(still?1.02f:spokenTime,still);return;}
            if(beat.gesture!=Gesture.OfferSleeve)return;
            float now=still?5:spokenTime;
            if(now<.51f)return;
            var hand=new StoryHands{key="reply",zoom=1,t=now};
            hand.Attach(Bag,foreground.rectTransform,false);
            hand.Offer(still?1.38f:Max(0,now-.44f));
            if(strap)strap.Behind(hand,stitching);
            if(jaws)jaws.Perform(hand,StoryForeground.Layer.Leather,stitching);
            loose.Perform(hand,StoryForeground.Layer.Glove,Glove("looseGrip"));
        }
    }

    internal partial struct StoryHands
    {
        // 손을 미리 쥐지 않는다. 아래팔은 화면 밖에 두고, 클릭한 순간에만 손가락을 접는다.
        internal void Respond(bool hold,float age,float grip,float impact,Vector2 point,float leave,bool still)
        {
            age=Max(age,0);
            arrival=Ease(age,0,.48f)*(1-leave);
            float bounce=still?0:Beat(impact,.165f,.073f);
            float tap=still?0:1-Ease(impact,.061f,.207f);
            float pressure=hold?Ease(grip,0,.62f):tap;
            touchPressure=pressure*(1-leave);
            holdingStrap=hold;
            finger=pressure>(hold?.53f:.16f)?2:arrival>.59f?1:0;
            int left=finger==0?0:finger==1?562:1124;
            int w=finger==2?548:562;
            answerUV=new Rect(left/1672f,0,w/1672f,1);
            // 3장의 셀마다 검지 관절의 위치가 다르다. 엄지 아래와 손목의 버클이 튀지 않게 한다.
            var pivot=new Vector2(hold?376:278,hold?262:193);
            float size=Max(hold?.707f:.754f,(1152-point.y)/(941-pivot.y))+.036f*(1-arrival)-.031f*pressure;
            answerBox=new Rect(0,0,w*size,941*size);
            wrist=(hold?14:9)+3*pressure-11*(1-arrival)-4*bounce;
            contact=point+new Vector2(-141-135*leave,671)*(1-arrival)
                +(hold?new Vector2(-54,68)*(1-pressure):Vector2.zero)
                +(hold?new Vector2(-17,19):new Vector2(16,-27))*pressure
                +new Vector2(-5,17)*bounce;
            answerBox.center=contact-Spin((pivot-new Vector2(w*.5f,470.5f))*size,wrist);
        }

        internal void Offer(float clock)
        {
            float to=Ease(clock,0,.9f);
            float pause=1-Ease(clock,1.97f,2.62f);
            float k=to*pause;
            turn=-2+4*k;
            Pin(2158,1261,607,new Vector2(2049-521*k,1160-454*k-66*Beat(clock,.55f,.32f)));
            key="signal";
            Wind(Ease(clock,.28f,1.09f)*(1-Ease(clock,1.73f,2.365f)));
            DressCuff();
        }

        internal bool stillBelt,buckleUp;
        internal Vector2 freeBelt;
        internal float paving,falling,shoulder;

        internal void Rest(bool lifeless,Vector2 grip,float floor,float fall,float lift,bool buckle)
        {
            stillBelt=lifeless;
            paving=floor;
            falling=fall;
            shoulder=lift;
            buckleUp=buckle;
            freeBelt=grip;
        }

        void Carried(VertexHelper v)
        {
            float taut=Ease(t,.592f,1.123f);
            float sway=Beat(t,1.235f,.194f)-.67f*Beat(t,1.712f,.146f);
            var resting=new Vector2(root.x+146,paving+4);
            Vector2 grip=Vector2.Lerp(resting,contact,Ease(t,.438f,.66f));
            var a=root+Vector2.Lerp(new Vector2(116,128),new Vector2(95,64),taut);
            var b=grip+Vector2.Lerp(new Vector2(-92,6),new Vector2(-37,87),taut);
            var tail=Vector2.Lerp(resting+new Vector2(143,19),grip+new Vector2(147+38*sway,114-58*sway),shoulder);
            var fold=grip+Vector2.Lerp(new Vector2(43,0),new Vector2(55,44),taut);
            var tip=tail+Vector2.Lerp(new Vector2(-75,-5),new Vector2(-27,-84),taut);
            new StoryCord(root,a,b,grip).Strap(v,21+6*taut,23+5*taut,false,.79f,1,true);
            new StoryCord(grip,fold,tip,tail).Strap(v,23+5*taut,21+3*taut,true,.881f);
        }

        internal void Belt(VertexHelper v)
        {
            if(approach!=0){ReachBelt(v);return;}
            if(buckleUp){Carried(v);return;}
            float raised=shoulder;
            bool low=stillBelt;
            float pull=holdingStrap?Clamp01(touchPressure):0;
            float dark=low?.82f:.94f;
            float drop=1-falling*(1-Ease(t,.19f,.78f));
            var ground=new Vector2(root.x+146,paving+4);
            var end=low?ground+new Vector2(143,19):freeBelt+new Vector2(172,48);
            var point=low?ground:freeBelt;
            if(heldThenReleased){
                float release=followOut;
                var atRest=root+new Vector2(51,113);
                point=Vector2.Lerp(point,atRest,release);
                end=Vector2.Lerp(end,atRest+new Vector2(-91,159),release);
                point+=new Vector2(55,75)*stretch;
                end+=new Vector2(-9,132)*stretch;
            }
            if(low){
                float k=1-drop;
                point+=new Vector2(113*k,-184*k-39*Beat(t,.811f,.086f)*falling);
                end+=new Vector2(113*k,-212*k-21*Beat(t,.917f,.094f)*falling);
                var high=new Vector2(root.x+162,root.y+121);
                var highEnd=new Vector2(root.x+227,1104);
                point=Vector2.Lerp(point,high,raised);
                end=Vector2.Lerp(end,highEnd,raised);
                if(raised<.999f && !buckleUp){
                    var contactPoint=Vector2.Lerp(point,contact,pull);
                    end+=.49f*pull*(contact-point);
                    point=contactPoint;
                }
            }else{
                point=Vector2.Lerp(point,contact,pull);
                end+=new Vector2(-8,16)*pull;
            }
            float slack=low?drop*(1-raised):.46f;
            var a=root+new Vector2(116-38*raised,128-69*raised);
            var b=point+new Vector2(-92+67*raised,6-93*(1-slack));
            if(heldThenReleased)b=Vector2.Lerp(b,point+new Vector2(9,-62),followOut);
            var dir=(point-b).normalized;
            var c=point+dir*Min(53,.37f*(end-point).magnitude);
            var d=end+Vector2.Lerp(low?new Vector2(-75,-5):new Vector2(-66,-14),new Vector2(5,-74),raised);
            if(heldThenReleased)d=Vector2.Lerp(d,end+new Vector2(69,-21),followOut);
            var first=new StoryCord(root,a,b,point);
            var last=new StoryCord(point,c,d,end);
            float shade=dark-.09f*slack;
            first.Strap(v,21,22,false,dark);
            last.Strap(v,22,21,true,shade);
        }
    }
}
