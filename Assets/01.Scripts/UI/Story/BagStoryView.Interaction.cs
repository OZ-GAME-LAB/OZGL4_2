using UnityEngine;
using UnityEngine.InputSystem;
using static GameLab.UI.BagStory;

namespace GameLab.UI
{
    public sealed partial class BagStoryView
    {
        public StoryTouch touch;
        int strikes;
        float grip,contact;
        static readonly Vector2 BreadPlate=new(1604,918);
        Vector2 breadFrom,peel;
        bool guidedBite;
        bool keyGrip;
        const float HoldSeconds=.78f, SwordSeconds=1.18f;
        bool Waiting=>touch && beat.action!=Interaction.None && !Choosing;
        bool SignalChoice=>Choosing && beat.action is Interaction.Grip or Interaction.Knock;
        bool AtHand=>touch && beat.action==Interaction.Reach;

        void ResetInteraction()
        {
            if(beat?.action==Interaction.Crust)caption.enabled=speaker.enabled=true;
            if(touch)touch.gameObject.SetActive(false);
            strikes=0;
            grip=contact=0;
            peel=Vector2.zero;
            pressStar=0;
            guidedBite=false;
            keyGrip=false;
        }

        void ShowTarget()
        {
            if(beat.action==Interaction.None || touch.gameObject.activeSelf || contact>0)return;
            var (x,y,w,h,dy,hint)=beat.action switch{
                Interaction.Pluck when shot=="backThorn"=>(961,319,431,201,-141,"가시 빼기"),
                Interaction.OpenSide=>(889,725,307,159,-131,"금실 당기기"),
                Interaction.Pluck=>(875,312,333,221,-162,"가시 뽑기"),
                Interaction.OfferHand=>(1357,584,442,302,-183,"왼손 내밀기"),
                Interaction.BraceWrist=>(1582,691,412,318,169,"오른쪽 손목 붙잡기"),
                Interaction.LiftHand=>(605,712,451,266,217,"손 잡아 주기"),
                Interaction.Lower=>(1322,464,474,325,-237,"검 거두기"),
                Interaction.GripSword=>(991,439,352,223,-169,"길게 눌러 검 움켜쥐기"),
                Interaction.DriveSword=>(1179,482,341,249,-179,"내려찍기"),
                Interaction.TestHand=>(1047,467,359,215,-160,"손등을 길게 누르기"),
                Interaction.Unwrap=>(734,722,337,196,-163,"손목에서 끈 풀기"),
                Interaction.Sling=>(962,731,371,201,154,"왼팔을 끈에 넣기"),
                Interaction.Retreat=>(1384,425,371,235,166,"대원을 따라 한 걸음"),
                Interaction.CallOut=>(1008,285,476,236,-159,"수색대 부르기"),
                Interaction.Pebble=>(1095,572,367,222,-163,"돌멩이 두드리기"),
                Interaction.BuckleEdge when shot=="predShift"=>(567,541,412,329,-229,"가방 옆으로 밀기"),
                Interaction.BuckleEdge=>(1211,541,409,295,-228,"버클 밑으로 손가락 넣기"),
                Interaction.Compass=>(925,543,451,338,-236,"나침반으로 두 번 두드리기"),
                Interaction.Register=>(1060,668,508,219,-172,"왼손으로 이름 쓰기"),
                Interaction.Star=>(671,527,228,180,-154,"별매듭 살펴보기"),
                Interaction.Hem=>(685,526,256,192,-156,"바늘땀 살펴보기"),
                Interaction.PullScout=>(650,609,341,205,-163,"끈 당겨 일으키기"),
                Interaction.PullBack=>(1442,654,402,227,165,"손 빼기"),
                Interaction.TestLoop=>(1357,600,437,256,186,"고리 당겨 보기"),
                Interaction.Crust=>((int)BreadPlate.x,(int)BreadPlate.y,346,194,146,"빵을 가방 입까지 끌어 놓기"),
                Interaction.Wheel=>(1215,757,238,142,85,"끼인 끈 빼기"),
                Interaction.Knock=>(497,545,497,337,-240,"가방 세 번 두드리기"),
                Interaction.Grip=>(713,464,192,180,-324,"길게 눌러 끈 잡기"),
                Interaction.TearStar=>(0,0,364,351,-217,"별 자수 뜯기"),
                Interaction.SewMouth=>(Mathf.RoundToInt(vowNeedle.x),Mathf.RoundToInt(vowNeedle.y),258,173,-277,"마지막 한 땀 꿰매기"),
                Interaction.Letter=>(946,633,322,172,121,"편지 읽기"),
                Interaction.Book=>(544,916,560,194,123,"장부 펼치기"),
                Interaction.Reach=>(1117,444,393,226,153,"손 잡기"),
                _=>throw new System.InvalidOperationException()
            };
            if(beat.action==Interaction.TearStar){
                var at=EmbroideryPoint();
                x=Mathf.RoundToInt(at.x);
                y=Mathf.RoundToInt(at.y);
            }
            if(PhysicalReply){
                bool hold=beat.action==Interaction.Grip;
                // 장갑 그림 대신 가방 앞주머니나 오른쪽 어깨끈이 직접 입력을 받는다.
                var p=hold && ByTheHandle?ReplyPoint(true):
                    new Vector2(home.x+(hold?408:240)*homeScale,-home.y+(hold?138:246)*homeScale);
                x=Mathf.RoundToInt(p.x);y=Mathf.RoundToInt(p.y);
                w=hold?230:424;h=hold?214:238;dy=hold?149:-198;
                if(hold && ByTheHandle){w=263;h=152;dy=88;hint="손잡이 길게 쥐기";}
            }
            if(shot=="bandage"){
                if(beat.action==Interaction.Grip){x=1261;y=881;w=317;h=174;dy=192;}
                else{x=677;y=581;w=411;h=192;dy=-224;}
            }
            if(shot=="last"){
                if(beat.action==Interaction.Grip){x=973;y=465;dy=-230;}
                else{x=692;y=492;dy=-236;}
            }
            bool beside=SignalChoice && beat.action==Interaction.Grip;
            touch.Place(new Vector2(x,y),new Vector2(w,h),beside?new Vector2(304,12):new Vector2(0,dy),hint,root.reduceMotion,beat.action is Interaction.Crust or Interaction.TearStar);
        }

        bool CanTouch=>Busy && !writing && !hidden && !book.activeSelf && !root.IsBlocked &&
            touch.gameObject.activeInHierarchy && pressed!=Time.frameCount;

        internal void TouchPoint()
        {
            if(!CanTouch)return;
            if(shot=="backThorn")Foley("Tug",.38f);
            if(beat.action is Interaction.Hem or Interaction.Star)Foley("Grip",.32f);
            if(beat.action==Interaction.LiftHand && floor==15 && story.Hunt)CloseSound("HushGrip",.21f);
            else if(beat.action is Interaction.BraceWrist or Interaction.LiftHand or Interaction.OfferHand)Foley("Grip",.35f);
            if(beat.action==Interaction.PullBack)Foley("Tug",.58f);
            if(beat.action==Interaction.TestLoop)Foley("Grip",.35f);
            if(beat.action==Interaction.Crust)return;
            if(beat.action==Interaction.Book)Foley("Leaf",.43f);
            if(beat.action is Interaction.Grip or Interaction.TestHand or Interaction.GripSword){
                if(grip==0)touch.Flash();
                return;
            }
            pressed=Time.frameCount;
            if(beat.action==Interaction.Compass){
                Strike(strikes==0?"Lined1":"Lined0",strikes==0?.56f:.38f);
                Accent(session.ui.inventory.feeding.metal,strikes==0?.21f:.15f);
                compassImpact=shotTime;
                touch.Flash();
                if(++strikes<2)return;
            }else if(beat.action==Interaction.Knock){
                struckAt=shotTime;
                Strike(strikes==0?"Tap0":strikes==1?"Tap1":"Tap2",.75f-.11f*strikes);
                if(!actor && shot!="bandage")Bag.React(BagReaction.Guard,false);
                if(shot!="bandage")Bag.face.Look(new Vector2(.1f,.76f),.32f);
                touch.Flash();
                if(++strikes<3)return;
                if(!actor && shot!="bandage")Bag.face.Hit();
                if(ReplyDelay())return;
                RememberSignal();
            }else if(beat.action is Interaction.Reach or Interaction.PullScout){
                if(beat.action==Interaction.PullScout)Foley("Grip",.48f);
                touch.gameObject.SetActive(false);
                contact=.001f;
                return;
            }else if(beat.action==Interaction.Letter && !story.Hunt){
                Foley("Leaf",.47f);
            }else if(beat.action==Interaction.TearStar){
                touch.gameObject.SetActive(false);
                contact=.001f;
                return;
            }else if(beat.action==Interaction.Letter){
                if(!Foley("Chime",.36f))Accent(Bag.style.sounds.jingle,.23f);
            }
            Next(false);
        }

        bool ReplyDelay()
        {
            if(root.reduceMotion || !(PhysicalReply || shot=="bandage"))return false;
            // 마지막 한 번도 눈으로 확인하고 다음 대사로 넘어간다. 12층은 다른 선택과 중복되지 않게 한다.
            contact=.001f;
            touch.gameObject.SetActive(false);
            return true;
        }

        void RememberSignal()
        {
            if(!SignalChoice)return;
            story.Answer=0;
            journal.Add("<color=#A9E3D4>나</color>    "+beat.options[0]);
        }

        // 지퍼 모양을 따라 가로로 넓게 받는다. 옆에 놓으면 대사와 빵을 그대로 둔다.
        static float MouthDistance(Vector2 point,Vector2 mouth)
        {
            var d=point-mouth;
            return new Vector2(d.x/222f,d.y/112f).magnitude;
        }

        internal void ReleaseProp(Vector2 point)
        {
            if(!CanTouch || contact>0)return;
            if(beat.action==Interaction.TearStar){
                peel=Vector2.ClampMagnitude(point-touch.DragStart,148f);
                TouchPoint();
                return;
            }
            if(beat.action!=Interaction.Crust)return;
            if(MouthDistance(point,EmbroideryPoint())>1){touch.Flash();return;}
            OfferBread(point,false);
        }

        void OfferBread(Vector2 from,bool guided)
        {
            guidedBite=guided;
            breadFrom=from;
            touch.gameObject.SetActive(false);
            contact=.001f;
        }

        void TouchKey()
        {
            if(!CanTouch || Choosing && !SignalChoice)return;
            if(beat.action==Interaction.Crust){
                if(!touch.Held)OfferBread(BreadPlate,true);
            }else if(beat.action is Interaction.Grip or Interaction.TestHand or Interaction.GripSword)keyGrip=true;
            else TouchPoint();
        }

        void TickInteraction()
        {
            if(!touch || beat.action==Interaction.None || book.activeSelf || hidden || writing)return;
            float dt=PageDelta;
            if(beat.action==Interaction.TearStar && contact<=0){
                pressStar=touch.Held?Mathf.Min(.36f,pressStar+dt):0;
            }
            if(contact>0){
                float prev=contact;
                contact+=dt;
                if(beat.action==Interaction.TearStar){
                    float snap=root.reduceMotion?.034f:.094f;
                    if(prev<snap && contact>=snap && !Foley("BreakStitches",.86f))Accent(session.ui.inventory.feeding.leather,.34f);
                    if(contact>=(root.reduceMotion?.25f:1.799f)){
                        pressed=Time.frameCount;
                        Next(false);
                    }
                    return;
                }
                if(beat.action==Interaction.Crust){
                    float biteTime=root.reduceMotion?.08f:guidedBite?.907f:.327f;
                    var audio=session.ui.inventory.feeding;
                    if(prev<biteTime && contact>=biteTime && !Foley("Crust",.43f))Accent(audio.bite,.17f);
                    if(prev<biteTime+.36f && contact>=biteTime+.36f)Accent(audio.chewSound,.124f);
                    if(contact>=(root.reduceMotion?.53f:biteTime+.75f)){
                        pressed=Time.frameCount;
                        Next(false);
                    }
                    return;
                }
                if(AtHand && !root.reduceMotion){
                    if(prev<StoryHands.TouchFingers && contact>=StoryHands.TouchFingers)Accent(session.ui.inventory.feeding.leather,.24f);
                    if(prev<StoryHands.CloseGrip && contact>=StoryHands.CloseGrip)Foley("Grip",.51f);
                    if(prev<.63f && contact>=.63f)Foley("Tug",.27f);
                }
                bool lift=beat.action==Interaction.PullScout;
                if(lift && !root.reduceMotion){
                    if(prev<.174f && contact>=.174f)Foley("Tug",.61f);
                    if(prev<.439f && contact>=.439f)Accent(session.ui.inventory.feeding.leather,.36f);
                }
                float duration=lift?StoryHands.WeightTime:AtHand?StoryHands.PullUp:shot=="bandage"?.205f:.397f;
                if(contact>(root.reduceMotion?.28f:duration)){
                    if(!AtHand && !lift)RememberSignal();
                    pressed=Time.frameCount;
                    Next(false);
                }
                return;
            }
            if(Choosing && !choices[SignalChoice?1:0].IsInteractable())return;
            if(!root.reduceMotion && (AtHand && shotTime<.87f || beat.action==Interaction.Letter && shotTime<.76f))return;
            if(!root.reduceMotion && beat.action is Interaction.TestLoop or Interaction.PullBack && shotTime<(beat.action==Interaction.TestLoop?1.12f:.69f))return;
            if(!root.reduceMotion && shot=="aidGrip" && shotTime<StoryHands.GripTime)return;
            if(!root.reduceMotion && beat.action==Interaction.TearStar && spokenTime<.97f)return;
            if(!root.reduceMotion && beat.gesture==Gesture.Tug && spokenTime<1.32f)return;
            if(!root.reduceMotion && shot=="bandage" && spokenTime<.74f)return;
            if(PhysicalReply && beat.gesture==Gesture.SleeveSound && spokenTime<.73f)return;
            if(beat.action==Interaction.TestHand && !root.reduceMotion && shotTime<.82f)return;
            if(!root.reduceMotion && beat.action==Interaction.OpenSide && shotTime<1.36f)return;
            if(beat.action==Interaction.SewMouth && !root.reduceMotion && shotTime<VowCut.StitchWait)return;
            ShowTarget();
            if(beat.action is Interaction.TearStar or Interaction.SewMouth && auto && !touch.Held && CanTouch){
                age+=dt;
                if(age>=1.21f){TouchPoint();return;}
            }
            if(beat.action==Interaction.Crust && auto && !touch.Held && CanTouch){
                age+=dt;
                if(age>=1.48f){OfferBread(BreadPlate,true);return;}
            }
            if(beat.action is Interaction.TestHand or Interaction.GripSword){
                float duration=beat.action==Interaction.GripSword?SwordSeconds:HoldSeconds;
                var k=Keyboard.current;
                keyGrip=keyGrip && k!=null && (k.spaceKey.isPressed || k.enterKey.isPressed);
                if(touch.Held || keyGrip){
                    if(grip<=0){
                        if(beat.action==Interaction.GripSword)CloseSound("HushGrip",.36f);
                        else Foley("Grip",.36f);
                    }
                    grip+=Mathf.Min(dt,.078f);
                    if(grip>=duration){
                        pressed=Time.frameCount;
                        Next(false);
                        return;
                    }
                }else grip=Mathf.Max(0,grip-dt*3.6f);
                touch.Animate(dt,Mathf.Clamp01(grip/duration),root.reduceMotion);
                return;
            }
            if(beat.action==Interaction.Grip){
                var k=Keyboard.current;
                keyGrip=keyGrip && k!=null && (k.spaceKey.isPressed || k.enterKey.isPressed);
                if(touch.Held || keyGrip){
                    if(grip==0){
                        if(!Foley("Grip",.61f))Accent(session.ui.inventory.feeding.leather,.4f);
                        if(!actor && shot!="bandage")Bag.React(BagReaction.Guard,false);
                    }
                    grip+=dt;
                    if(shot!="bandage")Bag.face.Look(new Vector2(.8f,.06f),.2f);
                    if(grip>=HoldSeconds){
                        pressed=Time.frameCount;
                        if(!actor && shot!="bandage")Bag.React(BagReaction.Open,false);
                        if(ReplyDelay())return;
                        RememberSignal();
                        Next(false);
                        return;
                    }
                }else grip=0;
            }
            touch.Animate(dt,beat.action==Interaction.Grip?grip/HoldSeconds:strikes/(beat.action==Interaction.Compass?2f:3f),root.reduceMotion);
        }
    }
}
