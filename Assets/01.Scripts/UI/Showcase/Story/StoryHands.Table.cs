using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;
using static GameLab.UI.BagStory;

namespace GameLab.UI
{
    public sealed partial class BagStoryView
    {
        bool Paying=>beat.gesture==Gesture.Pay && !story.Hunt;

        void AtTable(bool still)
        {
            if(!foundation || !loose || !clasp || !foreground || !jaws)return;
            float age=still?6:shotTime;
            var h=new StoryHands{key=shot,zoom=1,t=age};
            if(shot=="baskets"){
                if(!still && age<StoryHands.RollBite+.69f && background.SmallRollContact(out var roll)){
                    if(age>1.34f && age<StoryHands.RollBite+.11f)foreground.CarryRoll(background);
                    h.LiftSmallRoll(roll);
                    clasp.Perform(h,StoryForeground.Layer.Pincer,Glove("pinchHand"));
                }else clasp.Show(null,0,false);
                return;
            }
            if(Paying){
                h.t=still?3:spokenTime;
                foundation.Perform(h,StoryForeground.Layer.Change,Glove("afterGrip"));
                h.PinMoney(h.t,shot=="loafAlone");
                clasp.Perform(h,StoryForeground.Layer.Pincer,Glove(shot=="loafAlone"?"afterGrip":"pinchHand"));
            }else if(shot=="twoEndsLeft"){
                h.PauseOverCloth();
                clasp.Perform(h,StoryForeground.Layer.Pincer,Glove("afterGrip"));
            }
        }

        void GiveBread(bool still)
        {
            bool first=beat.action==Interaction.Crust;
            if(!first && shot!="bothEnds" || !clasp || !foreground || !jaws)return;
            float age=still?3.41f:spokenTime;
            var h=new StoryHands{key=shot,zoom=1,t=still?2:shotTime};
            h.Attach(Bag,foreground.rectTransform,false);
            float bite;
            if(first){
                bool carrying=touch && touch.gameObject.activeInHierarchy && touch.Held;
                caption.enabled=speaker.enabled=!carrying && contact<=0;
                if(contact<=0 && !carrying){
                    clasp.Show(null,0,false);
                    Bag.face.Look(new Vector2(.94f,.74f),.11f);
                    return;
                }
                var start=carrying?touch.DragPoint:breadFrom;
                // 손으로 옮긴 거리를 다시 재생하지 않는다. 입 앞에서만 남은 거리를 좁힌다.
                bite=contact<=0?0:still?.82f+contact:contact+(guidedBite?0:.58f);
                if(still && contact>0)start=h.lip+new Vector2(54,14);
                h.Feed(true,bite,start,!guidedBite || still);
                float near=1-SmoothStep(0,1,InverseLerp(.76f,1.86f,MouthDistance(h.morsel,h.lip)));
                float chew=Pulse(bite,1.277f,.117f)+Pulse(bite,1.652f,.108f)*.67f;
                var direction=h.morsel-h.look;
                var pose=new BagPose{
                    gaze=Vector2.ClampMagnitude(new Vector2(direction.x/490,direction.y/333),1),
                    wide=.36f+.27f*near,pupil=.25f,
                    blink=Clamp01(1.13f*Pulse(bite,.927f,.125f)+.7f*chew),
                    smile=.6f*Rise(bite,1.13f,1.56f),brow=.52f*chew
                };
                Bag.face.ShowMeal(pose,.74f*near*(1-Rise(bite,.80f,.94f))+.36f*chew);
                Bag.ApplyPose(still);
            }else{
                // 접시 위에 오른손을 대고 왼손으로 끝을 한 번만 뗀다.
                h.t=StoryHands.LastPiece(shotTime,still);
                if(background.Contact(-1,out var a,out float d1)){
                    h.TakeCrust(-1,a,d1);
                    // 탁자 위 동전과 그림자는 Foreground의 자식이다. 그보다 앞에 있는 손 레이어에 그린다.
                    clasp.Perform(h,StoryForeground.Layer.LeftCrust,Glove("longPinch"));
                }
                if(background.Contact(1,out var b,out float d2)){
                    // 오른손은 빵에 남는다. 껍질이 갈라지는 순간의 반동만 받는다.
                    float recoil=still?0:Pulse(shotTime,StoryHands.Crack+.112f,.11f);
                    h.t=Min(.51f,h.t+.074f);
                    h.TakeCrust(1,b+new Vector2(-4,5)*recoil,d2);
                    jaws.Perform(h,StoryForeground.Layer.Pincer,Glove("pinchHand"));
                }
                return;
            }
            jaws.Perform(h,StoryForeground.Layer.Morsel,Glove("offerHand"));
            if(bite>=0)clasp.Perform(h,StoryForeground.Layer.Forearm,Glove("longPinch"));
        }
    }

    internal partial struct StoryHands
    {
        internal void PinMoney(float age,bool alone)
        {
            var cash=MoveMoney(age,alone,out _,out float hover);
            float enter=1-Ease(age,0,.385f);
            float recoil=Ease(age,1.08f,1.73f);
            float grasp=1-enter-recoil;
            turn=Lerp(14,22,grasp)+1.9f*hover;
            var pinch=cash+new Vector2(24-11*hover,-9+8*hover);
            pinch+=new Vector2(265*enter+424*recoil,457*enter+544*recoil);
            Pin(1665+128*hover,643,392,pinch);
        }

        internal static Vector2 MoveMoney(float t,bool alone,out float inset,out float lift)
        {
            var purse=alone?new Vector2(515,568):new Vector2(610,688);
            var table=alone?new Vector2(1132,714):new Vector2(969,777);
            float u=1-Ease(t,.491f,1.074f);
            inset=1-Ease(t,.345f,.539f);
            lift=Sin(PI*u);
            var between=Vector2.Lerp(table,purse,u);
            return between+new Vector2(28*lift,-117*lift+12*inset);
        }

        internal void PauseOverCloth()
        {
            // 손이 천 모서리에서 멎는다. 두 조각은 그대로 남긴다.
            float offer=Ease(t,.05f,.94f);
            float think=Beat(t,1.46f,.35f);
            float stop=Ease(t,2.06f,3.37f);
            turn=13-7*offer+4*stop+1.41f*think;
            Pin(1456,645,394,new Vector2(1284+394*(1-offer)+12*think+385*stop,
                696+495*(1-offer)-6*think+537*stop));
        }

        internal float taste;
        internal Vector2 morsel;
        internal float portion,crustAngle;
        internal float Nosh=>key=="bothEnds"?taste-.568f:taste;

        // 6층에 내밀었던 바삭한 모서리 한 조각을 다시 손바닥 위에 놓는다.
        internal void ServeEnds(float bite)
        {
            taste=bite;
            float travel=Ease(t,0,.84f);
            float soft=Beat(t,.728f,.166f);
            float back=Ease(bite,.669f,1.19f)-.45f*Ease(bite,1.914f,2.581f);
            float offer=Ease(bite,.14f,.526f);
            float inhale=Sin(3.61f*t);
            turn=-21-7*travel+9*offer-19*back+.32f*inhale;
            float size=1864+31*soft-92*offer;
            var sit=new Vector2(1305-61*(1-travel)-22*offer+123*back,
                698+691*(1-travel)-21*soft+4*inhale+26*offer+537*back);
            Pin(size,1672-816,510,sit);
            morsel=Hand(1672-792,406);
            crustAngle=turn;
            portion=frame.width/1672;
        }

        internal void Feed(bool first,float bite,Vector2 start,bool byHand)
        {
            taste=bite;
            float time=Nosh;
            float pick=first?1:Ease(bite,.083f,.50f);
            float carry=Ease(time,byHand?.58f:0,.821f);
            float close=Ease(time,.754f,1.067f);
            float retreat=first?.047f*Ease(time,1.093f,1.57f):Ease(time,1.093f,2.013f);
            // 손끝을 모은 뒤에는 왼손이 내려가도 떼어 든 빵은 오른손 끝에 남는다.
            var table=first?start:bite<.568f?morsel:new Vector2(1273,609);
            float wobble=Beat(time,.966f,.087f);
            float weight=first?1:Ease(time,-.08f,.34f);
            float size=first?1:portion;
            float angle=first?-10:crustAngle;
            float scale=1704-89*carry+68*retreat;
            var at=lip+new Vector2(69-15*close+7*wobble,14+5*wobble);
            var until=Vector2.Lerp(table,at,carry);
            until.y-=Sin(PI*carry)*(first?(byHand?9:68):24);
            var center=until+new Vector2(775*retreat,736*retreat-87*Sin(PI*retreat));
            angle=Lerp(angle,5,weight);
            float wave=2*Sin(time*5)*weight+4*wobble;
            portion=Lerp(size,first?1.113f:.985f,weight);
            crustAngle=angle+wave;
            morsel=center;
            turn=45+14*(1-pick)-3*Sin(PI*carry)+12*retreat+wave*.56f;
            var thumb=center+Spin(new Vector2(first?53:46,8)*portion,crustAngle);
            thumb+=new Vector2(712,369)*(1-pick)+new Vector2(0,-130)*Sin(PI*pick);
            Pin(scale,69,484,thumb);
        }
    }

    public sealed partial class StoryForeground
    {
        static Rect OnCloth(float x,float y,float w,float h)=>Rect.MinMaxRect(x/1672f,1-(y+h)/941f,(x+w)/1672f,1-y/941f);

        static void PlacePiece(VertexHelper v,Rect uv,Vector2 center,Vector2 size,Color color,float angle)
        {
            var box=new Rect(0,0,size.x,size.y);
            box.center=center;
            Stamp(v,box,uv,color,angle);
        }

        // 가방의 한 닢이 멈춘 뒤, 내 쪽에서 두 닢을 평평하게 밀어 넣는다.
        void ExtraCoins(VertexHelper v)
        {
            bool one=hand.key=="loafAlone";
            var center=one?new Vector2(1132,714):new Vector2(969,777);
            for(int i=0;i<2;i++){
                float s=hand.t-.915f-i*.199f;
                if(s<=0)continue;
                float coast=1-Pow(1-Clamp01(s/.563f),2.6f);
                var target=center+new Vector2((one?1:-1)*(i==0?78:23),i==0?21:43);
                var point=Vector2.Lerp(target+new Vector2(245+87*i,452),target,coast);
                float r=Exp(-13*Abs(s-.468f))*Sin(36*(s-.468f));
                var uv=OnCloth(104,241+359*i,346,190);
                var size=new Vector2(83-2*i,29-i*2+6*r);
                PlacePiece(v,uv,point+new Vector2(-3,5),size*1.12f,new Color(.03f,.013f,.008f,.79f),0);
                PlacePiece(v,uv,point,size,new Color(.84f,.78f,.711f),2.6f*r);
            }
        }

        void Pinch(VertexHelper v)
        {
            // 손목의 축에서 전체 장갑을 강체로 움직인다. 가려진 곳에만 짧은 접촉 그림자를 남긴다.
            var pivot=hand.Hand(1114,470.5f);
            var uv=OnCloth(556,0,1116,941);
            var scale=hand.frame.width/1672;
            var size=new Vector2(1116,941)*scale;
            PlacePiece(v,uv,pivot+new Vector2(-5,24),size,new Color(.021f,.008f,.005f,.327f),hand.turn);
            PlacePiece(v,uv,pivot,size,new Color(.99f,.92f,.88f),hand.turn);
        }

        void Crusts(VertexHelper v)
        {
            var palm=hand.Hand(1672-1116,470.5f);
            var uv=new Rect(1,0,-1112/1672f,1);
            float scale=hand.frame.width/1672;
            var size=new Vector2(1112,941)*scale;
            PlacePiece(v,uv,palm+new Vector2(9,29),size,new Color(.02f,.01f,.005f,.32f),hand.turn);
            PlacePiece(v,uv,palm,size,new Color(1,.95f,.87f),hand.turn);
        }

        void Morsel(VertexHelper v)
        {
            float t=hand.Nosh;
            float pull=Ease(t,.806f,.974f);
            float eaten=Ease(t,.817f,1.134f);
            var whole=OnCloth(132,166,299,212);
            float size=hand.portion;
            if(eaten<.999f){
                // 손가락 끝은 그대로 두고 지퍼에 물린 쪽부터 한 입 베어 낸다.
                var heel=whole;
                heel.xMin+=whole.width*eaten;
                var pos=hand.morsel+StoryHands.Spin(new Vector2(73*eaten-22*pull,0)*size,hand.crustAngle);
                var large=new Vector2(146*(1-eaten),104*(1-.33f*pull))*size;
                var shadow=new Color(.071f,.022f,.012f,hand.key=="bothEnds"?.64f*(1-Ease(t,0,.19f)):0);
                if(shadow.a>0)PlacePiece(v,heel,pos+new Vector2(0,28),large,shadow,hand.crustAngle);
                PlacePiece(v,heel,pos,large,new Color(1,.936f,.83f),hand.crustAngle);
            }
            if(hand.key!="bothEnds" && eaten>.36f){
                var part=OnCloth(157,595,264,200);
                var torn=hand.morsel+StoryHands.Spin(new Vector2(27,3)*size,hand.crustAngle);
                PlacePiece(v,part,torn,new Vector2(89,69)*size,new Color(1,.943f,.846f,Ease(eaten,.36f,.674f)),hand.crustAngle);
            }
            if(t>=.902f && t<=1.715f){
                for(int i=0;i<7;i++){
                    float d=(t-.914f-.019f*i)/.516f;
                    if(d<0 || d>1)continue;
                    var chip=hand.lip+new Vector2(29+(i-2.8f)*35*d,248*d*d-(26+13*i)*d);
                    PlacePiece(v,whole,chip,new Vector2(9+i,8+i),new Color(1,.92f,.75f,1-d*d),i*77+281*d);
                }
            }
        }
    }
}
