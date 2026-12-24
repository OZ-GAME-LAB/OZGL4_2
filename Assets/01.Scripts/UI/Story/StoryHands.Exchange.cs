using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;
using static GameLab.UI.BagStory;

namespace GameLab.UI
{
    public sealed partial class BagStoryView
    {
        float GestureLength=>story.Hunt?0:beat.gesture switch{
            Gesture.WrapHandle=>3.58f,Gesture.GiveThread=>2.32f,Gesture.KeepThread=>1.52f,
            Gesture.DrawSword=>.76f,
            Gesture.OfferSleeve when floor==8=>2.76f,
            Gesture.Pay=>1.72f,Gesture.Nibble=>2.91f,
            Gesture.ReachWrist=>.91f,
            Gesture.Rebuff=>.62f,
            Gesture.HandleOnly=>1.28f,
            Gesture.StepBack=>1.17f,
            _=>0
        };

        // 대화 도중에도 이미 뽑은 검과 잡은 끈의 자리가 유지된다.
        void Exchange(bool still)
        {
            if(story.Hunt || beat.art!=null || !loose || !foundation || !clasp || !foreground)return;
            var stage=beat.gesture;
            float time=still?5:spokenTime;
            bool lower=stage==Gesture.OfferSleeve;
            bool armed=drawn || lower && time<.51f;
            bool reach=stage is Gesture.ReachWrist or Gesture.Rebuff or Gesture.WristStill;
            bool retreat=stage==Gesture.StepBack;
            bool handle=stage==Gesture.HandleOnly;
            if(!armed && !reach && !handle && !retreat)return;
            var h=new StoryHands{key="exchange",t=time,zoom=1};
            h.Attach(Bag,foreground.rectTransform,false);
            if(armed){
                h.Unsheathe(stage==Gesture.DrawSword,lower,floor==8,still?0:shotTime);
                loose.Perform(h,StoryForeground.Layer.Glove,Glove("steadySword"));
                return;
            }
            if(reach){
                h.BackOff(stage);
                loose.Perform(h,StoryForeground.Layer.Glove,Glove("looseGrip"));
            }else if(handle){
                var handleTop=new Vector2(home.x+207*homeScale,-home.y+21*homeScale);
                if(!still)dialogue.bagSlot.anchoredPosition=home+new Vector2(-6,30)*Rise(time,1.083f,1.37f);
                h.PickUp(handleTop);
                clasp.Perform(h,StoryForeground.Layer.Response,Glove(ReplySheet));
            }else{
                var point=ReplyPoint(true);
                h.Respond(true,1,0,2,point,Rise(time,.06f,.57f),still);
                h.Rest(false,point,-home.y+343*homeScale,0,0,false);
                h.FollowHand(Rise(time,.09f,.73f),true);
                clasp.Perform(h,StoryForeground.Layer.Response,Glove(ReplySheet));
            }
            foundation.Perform(h,StoryForeground.Layer.Belt,stitching);
        }
    }

    internal partial struct StoryHands
    {
        bool heldThenReleased;
        float stretch,followOut;
        int approach;

        internal void FollowHand(float retreat,bool recoil)
        {
            heldThenReleased=true;
            stretch=recoil?Beat(t,.47f,.27f):.23f*Sin(retreat*PI);
            followOut=recoil?Ease(t,.58f,1.28f):retreat;
        }

        // 8층은 등 뒤의 적을 찾는다. 13층의 칼끝은 가방에서 멈춘다.
        internal void Unsheathe(bool begin,bool lower,bool guarding,float breath)
        {
            float draw=begin?Ease(t,.08f,.49f):1;
            float overshoot=begin?Beat(t,.461f,.117f):0;
            float retract=lower?Ease(t,0,.504f):0;
            float tension=Sin(breath*2.61f);
            float low=1-draw+retract;
            float startY=guarding?775:841;
            turn=(guarding?29:-7.9f)+(guarding?-21:12)*low+3*overshoot+.39f*tension;
            var point=new Vector2((guarding?1777:1714)+486*low-54*overshoot,
                startY+497*low-34*overshoot+3*tension);
            Pin(guarding?1397:1478,1261,607,point);
        }

        internal void BackOff(Gesture stage)
        {
            approach=1;
            float after=stage==Gesture.Rebuff?Ease(t,0,.41f):0;
            float close=stage==Gesture.ReachWrist?Ease(t,.07f,.756f):1;
            float recoil=stage==Gesture.Rebuff?Beat(t,.137f,.092f):0;
            float hurry=stage==Gesture.WristStill?Ease(t,.08f,.24f):stage==Gesture.Rebuff?1:0;
            float hesitate=stage==Gesture.ReachWrist?Beat(t,.69f,.134f):0;
            turn=2-4*close-6*after+4*hurry;
            var at=new Vector2(865+219*close+172*hurry+53*recoil+822*after,442+74*close+47*hurry+470*after);
            Pin(2304-341*close,833,410,at);
            var target=Hand(1118,656)+new Vector2(-66-224*hurry,-18);
            var slack=root+new Vector2(64,147);
            var hand=Vector2.Lerp(slack,target,Ease(close,.13f,.98f));
            hand.y+=5+12*hesitate;
            freeBelt=Vector2.Lerp(hand,slack+new Vector2(-45,-52),after);
            followOut=after;
            stretch=recoil;
        }

        internal void PickUp(Vector2 handle)
        {
            approach=2;
            float advance=Ease(t,.042f,.892f);
            float stop=Ease(t,.853f,1.086f);
            float up=Ease(t,1.083f,1.37f);
            var point=Vector2.Lerp(new Vector2(-110,1043),handle,advance);
            point.y-=117*Sin(PI*advance)+33*up;
            finger=stop>.6f?2:advance>.34f?1:0;
            touchPressure=stop;
            arrival=advance;
            int left=finger==0?0:finger==1?562:1124;
            int w=finger==2?548:562;
            float size=.728f+.104f*(1-advance);
            answerUV=new Rect(left/1672f,0,w/1672f,1);
            answerBox=new Rect(0,0,w*size,941*size);
            wrist=45+44*advance-3*up;
            answerBox.center=point-Spin((new Vector2(365,259)-new Vector2(w*.5f,470.5f))*size,wrist);
            float offer=Ease(t,0,.56f);
            followOut=Ease(t,.73f,1.4f);
            freeBelt=root+new Vector2(78+245*offer-159*followOut,189-27*offer+135*followOut);
        }

        void ReachBelt(VertexHelper v)
        {
            var tip=freeBelt;
            float up=approach==1?followOut:0;
            var first=root+new Vector2(99-47*up,134-142*up);
            var behind=tip+new Vector2(-95+94*up,115-198*up-94*stretch);
            new StoryCord(root,first,behind,tip).Strap(v,20,(1-.66f*up)*19,true,.92f-.39f*up);
        }
    }
}
