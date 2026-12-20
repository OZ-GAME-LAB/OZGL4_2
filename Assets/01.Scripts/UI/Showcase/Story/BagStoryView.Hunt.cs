using TMPro;
using UnityEngine;
using static UnityEngine.Mathf;
using Gesture=GameLab.UI.BagStory.Gesture;

namespace GameLab.UI
{
    public sealed partial class BagStoryView
    {
        float compassImpact,penWidth;
        float patchStart=-1;
        bool alteredInk;
        Vector2 paperPosition,paperSize,writingPosition,writingSize;
        Quaternion paperTurn,writeTurn;
        float typeSize;
        bool autoSize,rich;
        TextAlignmentOptions originalAlignment;
        Color inkColor;
        // 두 책에서 이름 순서를 같게 두면 첫 장에서 온 물건과 돌아온 사람이 짝을 이룬다.
        // 넷째 줄의 개행까지 줄 높이를 고정해야 오른쪽 이름의 높이가 글꼴에 따라 밀리지 않는다.
        const string Seals="<size=33><line-height=87><voffset=-17><pos=78>에다<pos=244>유품만 도착\n"+
            "<pos=65>마르<pos=232>유품만 도착\n<pos=53>이안<pos=220>유품만 도착\n"+
            "<pos=33>수색대장<pos=209>유품만 도착</voffset></size>\n</line-height>";
        const string Roll="<size=33><line-height=52><voffset=-91><pos=93>에다<pos=259>돌아옴\n"+
            "<pos=81>마르<pos=248>돌아옴\n<pos=63>이안<pos=236>돌아옴\n"+
            "<pos=47>수색대장<pos=225>돌아옴</voffset></line-height></size>\n<pos=563>";
        const string FormName="<line-height=92><voffset=95><pos=687>";
        const string Remnant="\n<pos=688><size=39>"+BagStory.ReceiptText+"</size>";

        void ResetHuntInk()
        {
            if(huntContact)huntContact.Restore();
            if(biteSkin)biteSkin.ClearFace();
            if(engravingEdge)engravingEdge.gameObject.SetActive(false);
            if(!alteredInk || !signature || !inkMask)return;
            var a=inkMask.rectTransform;
            var b=signature.rectTransform;
            a.anchoredPosition=paperPosition;
            a.sizeDelta=paperSize;
            a.localRotation=paperTurn;
            b.anchoredPosition=writingPosition;
            b.sizeDelta=writingSize;
            b.localRotation=writeTurn;
            signature.enableAutoSizing=autoSize;
            signature.fontSize=typeSize;
            signature.alignment=originalAlignment;
            signature.richText=rich;
            signature.color=inkColor;
            signature.maxVisibleCharacters=int.MaxValue;
            inkMask.padding=Vector4.zero;
            alteredInk=false;
        }

        void StartHuntLine()
        {
            compassImpact=-2;
            bool ledger=HuntShot.Writing(shot);
            if(!ledger && !HuntShot.Signing(shot) && !HuntShot.Inscription(shot))return;
            if(!inkMask || !signature)return;
            inkMask.gameObject.SetActive(true);
            var a=inkMask.rectTransform;
            var b=signature.rectTransform;
            if(!alteredInk){
                paperPosition=a.anchoredPosition;paperSize=a.sizeDelta;paperTurn=a.localRotation;
                writingPosition=b.anchoredPosition;writingSize=b.sizeDelta;writeTurn=b.localRotation;
                typeSize=signature.fontSize;autoSize=signature.enableAutoSizing;rich=signature.richText;
                inkColor=signature.color;originalAlignment=signature.alignment;
                alteredInk=true;
            }
            if(HuntShot.Inscription(shot)){
                EngraveName(a,b);
                return;
            }
            a.sizeDelta=ledger?new Vector2(1190,541):new Vector2(1040,403);
            a.anchoredPosition=ledger?new Vector2(371,-293):new Vector2(386,-457);
            a.localRotation=Quaternion.identity;
            // 여섯째 줄의 줄높이까지 잡아 둔다. 잉크 마스크와 펜의 시작점은 위쪽 기준 그대로 둔다.
            b.sizeDelta=a.sizeDelta+new Vector2(0,ledger?158:72);
            b.anchoredPosition=Vector2.zero;
            b.localEulerAngles=new Vector3(0,0,ledger?1.1f:1.82f);
            signature.enableAutoSizing=false;
            signature.fontSize=ledger?49:46;
            signature.alignment=TextAlignmentOptions.TopLeft;
            signature.richText=true;
            signature.color=new Color32(47,22,15,249);
            signature.maxVisibleCharacters=int.MaxValue;
            string name="<noparse>"+story.Name+"</noparse>";
            penWidth=Clamp(signature.GetPreferredValues(name).x,25,376);
            signature.text=ledger?Seals+FormName+name+(shot is "predItem" or "predReceipt"?Remnant:"")+"</voffset></line-height>":Roll+(shot=="predSign"?"":name);
            signature.ForceMeshUpdate(true);
            scrape=-1;
            HuntInk(root.reduceMotion?6:shotTime,false);
        }

        // 1층 명부의 이름 그대로 새긴다. 마지막 글자의 폭은 글꼴에서 직접 구한다.
        TMP_Text engravingEdge;
        float wornInset;
        void EngraveName(RectTransform mask,RectTransform type)
        {
            mask.sizeDelta=type.sizeDelta=new Vector2(490,154);
            mask.anchoredPosition=new Vector2(696,-356);
            type.anchoredPosition=Vector2.zero;
            mask.localRotation=type.localRotation=Quaternion.identity;
            signature.richText=false;
            signature.enableAutoSizing=false;
            signature.fontSize=74;
            signature.alignment=TextAlignmentOptions.Center;
            signature.maxVisibleCharacters=int.MaxValue;
            signature.text=story.Name;
            signature.color=new Color32(103,48,13,245);
            float width=signature.GetPreferredValues(story.Name,1300,180).x;
            if(width>412)signature.fontSize*=412/width;
            signature.ForceMeshUpdate(true);
            var info=signature.textInfo;
            if(info.characterCount>0){
                var last=info.characterInfo[info.characterCount-1];
                wornInset=Clamp(mask.rect.width-Lerp(last.origin,last.xAdvance,.19f),0,mask.rect.width);
            }else wornInset=0;
            // 조각칼이 남긴 아래 모서리에만 금빛을 받게 한다.
            if(!engravingEdge){
                engravingEdge=Instantiate(signature,mask,false);
                engravingEdge.gameObject.name="Engraved bevel";
                engravingEdge.raycastTarget=false;
                engravingEdge.rectTransform.SetAsFirstSibling();
                engravingEdge.color=new Color32(255,225,139,206);
            }
            engravingEdge.gameObject.SetActive(true);
            engravingEdge.rectTransform.anchoredPosition=new Vector2(-.7f,-2.3f);
            engravingEdge.fontSize=signature.fontSize;
            engravingEdge.text=signature.text;
            RevealEngraving(shotTime,root.reduceMotion);
        }

        void RevealEngraving(float t,bool still)
        {
            if(!inkMask || !signature)return;
            float clean=shot=="predSmudge"?0:still?1:Rise(t,.136f,.572f);
            float edge=wornInset*(1-clean);
            var pad=new Vector4(0,0,edge,0);
            if(inkMask.padding!=pad)inkMask.padding=pad;
            if(air)air.WornLetter(1186-wornInset,clean);
        }

        void HuntInk(float t,bool animate)
        {
            bool ledger=HuntShot.Writing(shot);
            float u=ledger?shot=="predBook"?Rise(t,.37f,2.06f):1:shot=="predOwn"?Rise(t,.84f,3.28f):0;
            float item=shot=="predItem"?Rise(t,.21f,1.54f):0;
            float slide=shot=="predNib"?Rise(t,.08f,.55f):shot is "predItem" or "predBlot" or "predBreakNib"?1:0;
            float cut=shot=="predBlot"?Rise(t,.16f,.32f):0;
            float part=shot=="predItem"?item*BagStory.ReceiptText.Length:u*story.Name.Length;
            float progress=Floor(part)+Rise(part%1,.015f,.985f);
            float ink=penWidth*(u>=1?1:progress/Max(1,story.Name.Length));
            bool moving=ledger?u>0 && u<1 || item>0 && item<1:shot=="predOwn" && t>.84f && t<3.28f;
            // 이름은 글자 사이에서 잠깐 멈춘다. 뒤이어 적는 유품 칸은 이미 쓴 이름을 가리지 않는다.
            float written=0;
            if(shot=="predItem"){
                // 실제 활자의 시작점과 공백 폭을 따른다. 이름 길이와 상관없이 둘째 줄만 차례로 보인다.
                var info=signature.textInfo;
                int count=BagStory.ReceiptText.Length;
                int first=info.characterCount-count;
                if(first>=0){
                    int i=Clamp(FloorToInt(part),0,count-1);
                    var letter=info.characterInfo[first+i];
                    written=Lerp(letter.origin,letter.xAdvance,progress-i)-info.characterInfo[first].origin;
                    signature.maxVisibleCharacters=first+Clamp(CeilToInt(part),0,count);
                    moving&=letter.character!=' ';
                }
            }
            var pad=new Vector4(0,0,u>=1?0:Max(0,inkMask.rectTransform.sizeDelta.x-ink-(ledger?686:563)),0);
            if(inkMask.padding!=pad)inkMask.padding=pad;
            if(animate && moving && (int)(part*2)!=scrape){
                scrape=(int)(part*2);
                if(ledger)Foley(nib[scrape%3],.51f);
                else CloseSound("HushInk",.069f);
            }
            if(!animate || !jaws)return;
            if(!ledger){
                float enter=shot=="predOwn"?Rise(t,.29f,.82f):shot=="predFalter"?1-Rise(t,.28f,.62f):1;
                float skid=shot=="predFirst"?HuntShot.Skid(t):1;
                float recoil=shot=="predFirst"?Rise(t,.4f,.754f):1;
                var missed=HuntShot.SlipPoint(skid)+new Vector2(-76*recoil,46*recoil);
                float outOfFrame=shot=="predOwn"?Rise(t,3.37f,4.14f):0;
                float wobble=moving?Sin(t*31)*12:0;
                float twitch=shot=="predFalter"?Pulse(t,.275f,.073f):0;
                var tip=shot=="predOwn"?new Vector2(949+ink,695-.029f*ink+wobble):missed;
                tip+=new Vector2(-29*twitch-388*(1-enter)-871*outOfFrame,24*twitch+562*(1-enter)+408*outOfFrame);
                jaws.HuntLeft(tip,-11+3.2f*Sin(PI*skid)+6*twitch-12*(1-enter)-7*outOfFrame,t,root.reduceMotion);
                return;
            }
            float settle=shot=="predBook"?1-Rise(t,.02f,.38f):0;
            float sway=moving?Sin(t*33):0;
            float x=1078+ink*(1-slide)+written+cut*288+settle*451;
            float y=553+91*slide+17*sway-68*Sin(slide*PI)-settle*47-129*cut-(moving?0:13);
            float tilt=-2*sway-4*cut+4*settle;
            if(shot=="predBreakNib"){
                float stop=Rise(t,.39f,.54f),shove=Rise(t,.54f,.70f);
                float blow=Pulse(t,.544f,.055f);
                x+=5*stop-64*shove;
                y+=18*stop+23*shove+9*blow;
                tilt+=9*stop-5*shove+3*blow;
                if(clasp)clasp.Show("predClampPen",t,root.reduceMotion);
            }
            jaws.HuntPen(new Vector2(x,y),tilt,t,root.reduceMotion);
        }

        float approach;
        bool nicked,weaponDown;
        void HuntTick(float prev,bool still)
        {
            if(huntContact)huntContact.Render(shot,shotTime,still,Bag,foundation,foreground,background);
            if(HuntShot.Patrol(shot) && shot!="predLights")
                approach=still?5:Min(6,approach+Max(0,shotTime-prev));
            if(shot is "predChop" or "predSplit" or "predLever" or "predPin" or "predIntoRain"){
                // 조작이 끝나고 첫 음절이 나오기 전에는 화자도 가린다.
                string label=!still && writing && printed==0?"":beat.who;
                if(speaker.text!=label)speaker.text=label;
            }
            if(shot=="predReachSteel"){
                string frame=grip>=SwordSeconds*.54f?"predGripSteel":"predReachSteel";
                if(!background.texture || background.texture.name!=frame)
                    background.Show(frame,true,Choosing,BagStory.Cue.None,still);
            }
            if(shot is "predLoseSteel" or "predReopen" or "predSpill" or "predPin" or "predCompass" or "predAnswer" or "predFold" or "predFree" or "predChain" or "predFingerFree"){
                string next=HuntShot.EntrancePlate(shot,shotTime,story.Gripped,still);
                if(!background.texture || background.texture.name!=next)
                    background.Show(next,true,Choosing,shot=="predPin" && prev<HuntShot.Pin && shotTime>=HuntShot.Pin?BagStory.Cue.Scratch:BagStory.Cue.None,still);
            }
            if(!still && !book.activeSelf)HuntSounds(prev);
        }

        void HuntLayers(float t,bool still)
        {
            if(HuntShot.Inscription(shot)){
                RevealEngraving(t,still);
                return;
            }
            if(HuntShot.AtEye(shot)){
                if(!biteSkin)biteSkin=Bag.face.GetComponent<HuntFlap>();
                if(!biteSkin)biteSkin=Bag.face.gameObject.AddComponent<HuntFlap>();
                biteSkin.Hold(Bag,HuntShot.Lifeless(shot,t));
                biteSkin.Draw(Bag,shade,new HuntShot.Struggle(shot,t,still),Glove("predRemnant"),Glove("predPierced"),HuntContact.Eye(shot,t,still));
                if(clasp && shot=="predSever" && !still)clasp.Show("predUndone",t,still);
                return;
            }
            if(HuntShot.OnBridge(shot)){
                bool fresh=shot=="predRoot" || shot=="predChop" && !still && t<HuntShot.RootOpens;
                float damage=shot=="predRoot"?0:shot=="predChop" && !still?t:4;
                if(jaws){
                    // 새끼손가락이 펴져도 칼끝과 날에 남은 수액은 그대로 둔다.
                    bool open=shot=="predSplit" || shot=="predPinky" && (still || t>=HuntShot.Tip);
                    jaws.Show(open?(shot=="predSplit"?"predSplitEdge":"predOpenEdge"):null,t,still);
                }
                if(foundation)foundation.Show(fresh?"predBark":"predBarkSplit",damage,still,shot=="predChop"?HuntShot.Lurch(shot,t):0);
                return;
            }
            if(shot=="predBraceBlade"){
                jaws.Show("predRestrain",t,still);
                if(clasp)clasp.Show("predClamp",t,still);
                return;
            }
            if(shot=="predFree" && story.ResistedSword && clasp)
                clasp.Show(t<.6f && !still?"predWithdrawLeft":null,t,still);
            if(HuntShot.ByBuckle(shot)){
                float step=shot=="predSlam"?2:shot=="predLever"?1:0;
                if(foundation)foundation.Show("predBagSide",t,still,step);
                if(loose)loose.Show("predPushPalm",t,still,step);
                jaws.Show("predRigid",t,still,step);
                return;
            }
            if(shot=="predSpill"){
                jaws.Show(!still && t<HuntShot.Reveal?HuntShot.JoinArms(t):null,t,still);
                return;
            }
            if(shot=="predSeat"){
                jaws.Show("predGentle",t,still);
                return;
            }
            if(HuntShot.Sore(shot)){
                float pressure=Clamp01(grip/HoldSeconds);
                bool wet=shot=="predBleed";
                if(loose)loose.Show(wet?"predBloodGrip":"predIronGrip",t,still,pressure);
                if(jaws)jaws.Show(wet?"predBloodTest":"predIronTest",t,still,pressure);
                return;
            }
            if(HuntShot.Downstream(shot)){
                if(foundation)foundation.Show("predScoutStill",0,true);
                if(shot=="predRinse"){
                    if(loose)loose.Show("predWaterLoop",t,still);
                    if(jaws)jaws.Show("predWipe",t,still);
                }
                return;
            }
            if(shot is "predKnot" or "predUntie"){
                bool closed=shot=="predKnot";
                float progress=closed?0:still?5:t;
                if(foundation)foundation.Show("predLead",progress,still,closed?1:0);
                if(loose)loose.Show("predRightCuff",progress,still,closed?1:0);
                if(jaws)jaws.Show("predLeftCuff",progress,still,closed?1:0);
                return;
            }
            if(shot=="predShoulder"){
                SlingLayers(still?5:t,true,still);
                return;
            }
            if(shot is "predThorn" or "predPluck"){
                float clock=shot=="predPluck" && !still?t:0;
                if(foundation)foundation.Show("predLap",clock,still);
                if(loose)loose.Show("predTornTip",clock,still);
                return;
            }
            if(shot is "predStumble" or "predStep"){
                jaws.Show(shot=="predStep"?"predWalkLeft":"predWalkRight",t,still);
                return;
            }
            if(HuntShot.Deposit(shot)){
                if(loose)loose.Show("predPage",5,still);
                if(beat.gesture==Gesture.CompassClicks)jaws.Show("predSetDown",t,still);
                else{
                    // 같은 장부, 같은 유품. 손가락이 닿은 다음에만 나침반을 들어 허리 쪽으로 당긴다.
                    float back=still?2:t;
                    if(foreground)foreground.Show("predLiftDial",back,still);
                    jaws.Show("predTakeDial",back,still);
                }
                return;
            }
            if(HuntShot.Writing(shot) || shot is "predFirst" or "predOwn" or "predFalter"){
                if(loose && HuntShot.Writing(shot) && shot!="predBreakNib")loose.Show("predPage",shot=="predBook"?t:shot=="predBlot"?t+.26f:5,still);
                if(foundation && HuntShot.Signing(shot))foundation.Show("predSkid",shot=="predFirst"?t:5,still);
                HuntInk(still?6:t,true);return;
            }
            if(shot=="predSign"){
                if(beat.action!=BagStory.Interaction.Register){jaws.Show(null,0,still);return;}
                float inHand=still?1:Rise(spokenTime,.06f,.74f);
                jaws.HuntLeft(new Vector2(949-482*(1-inHand),695+561*(1-inHand)-32*Sin(PI*inHand)),
                    -11-6*(1-inHand),spokenTime,still);
                return;
            }
            if(loose && (shot=="predLay" || HuntShot.Patrol(shot)))
                loose.Show("predWetStrap",shot=="predLay"?t:5,still);
            // 생환의 핏방울은 갇힌 사람 쪽에서 본다. 주인공의 왼손은 가방 밖에 있다.
            if(loose && !story.CanResist && (shot is "predGap" or "predSeal")){
                loose.Show(story.Gripped?"predLastHold":"predLastKnock",0,still);
            }
            string layer=shot switch{
                "predSeal"=>"predSlider",
                "predLetter"=>"predSlide",
                "predCare" when !still && t<2.28f=>"predCareHand",
                "predWeak"=>"predBraceTip",
                "predRap"=>"predRapTip",
                "predClamped"=>"predBlockedTip",
                "predReachIn"=>"predOfferIn",
                "predFold" when !still && t<HuntShot.FirstPress=>"predPress",
                "predTouch"=>"predNear",
                "predCatch"=>"predBuckle",
                "predPin"=>"predDrive",
                "predFree" when !still && t<.6f=>"predRetract",
                "predTrace"=>"predCompassRoll",
                "predSlack"=>"predCompassSlide",
                "predTrail" when beat.gesture==Gesture.MetalSnap=>"predDraw",
                "predTrail" when beat.gesture==Gesture.Uncurl && !still=>"predUncover",
                "predLights"=>"predSheathe",
                "predSink"=>"predClose",
                "predCrush" when !still && t<.65f=>"predClose",
                _=>null
            };
            if(shot=="predLights"){
                // 대사를 넘겨도 등불을 끈 시점은 장면 시계와 함께 보존한다.

                t=beat.gesture==Gesture.HandClose?spokenTime:weaponDown?1.5f:0;
            }
            if(shot=="predTrail" && layer=="predDraw")t=spokenTime;
            float twist=shot=="predPin" && beat.gesture==Gesture.Squeeze && !still?
                HuntShot.Wrench(spokenTime):0;
            jaws.Show(layer,t,still,shot=="predLights"?shotTime:twist);
        }

        void HuntAir(float t,bool still)
        {
            if(HuntShot.AtEye(shot) || HuntShot.OnBridge(shot))
                background.HuntGround(shot,t,still);
            string airKey=shot switch{
                "rainRoad"=>hasBlade?"predRoadReturn":"predRoadDrop",
                _=>shot
            };
            air.Hunt(airKey,t,still,beat.gesture,spokenTime,beat.closing,story.Gripped,compassImpact,approach,nicked,story.CanResist && shot=="predLights");
        }

        float HuntLens(float t,float zoom)
        {
            if(!HuntShot.Is(shot))return zoom;
            if(HuntShot.AtEye(shot))return .047f*HuntShot.Lurch(shot,t);
            if(shot=="predDropSteel")return .12f*(1-Rise(t,0,.37f))+.026f*Pulse(t,.47f,.065f);
            if(shot=="predReachSteel")return .047f*Clamp01(grip/SwordSeconds);
            if(shot=="predFallingBead")return .054f;
            if(shot=="predRegrasp")return .047f+.012f*Pulse(t,.793f,.097f);
            if(shot=="predGripSteel")return .047f+.017f*Pulse(t,.25f,.075f);
            if(shot=="predLoseSteel")return .047f*(1-Rise(t,.34f,.71f));
            if(shot=="predBurst")return .083f*(1-Rise(t,0,.52f))+.05f*HuntShot.Lurch(shot,t);
            if(HuntShot.Inscription(shot)||shot=="predDial")return 0;
            if(HuntShot.ByBuckle(shot)||HuntShot.Downstream(shot)||HuntShot.Sore(shot)||shot=="predKnots")return 0;
            float r=HuntShot.Lurch(shot,t);
            if(HuntShot.OnBridge(shot))return (shot=="predChop"?.032f:.055f)*r;
            if(HuntShot.Signing(shot)||HuntShot.Writing(shot)||HuntShot.AtCounter(shot) || shot is "predLetter" or "predCheck")return 0;
            return shot switch{
                "predCare" or "predWound" or "predStumble" or "predStep"=>0,
                "predBandage"=>.57f+.058f*Rise(t,0,1.72f),
                "predRack"=>.065f*Rise(t,.35f,2.43f),
                "predAbandoned"=>.055f*(1-Rise(t,0,4.01f)),
                "predStillLid"=>.024f*Rise(t,.22f,3.65f),
                "predChair"=>.022f+.026f*Pulse(t,.54f,.47f),
                "predCot" or "predSeat"=>0,
                "predKnot" or "predUntie" or "predShoulder"=>0,
                "predWeak" or "predRap" or "predClamped"=>0,
                "predThorn"=>0,"predPluck"=>HuntShot.TugZoom(t),
                "predBrace"=>.036f*Rise(t,0,3.5f),
                "predAnswer"=>.036f+.012f*Rise(t,0,2)+.022f*(story.Gripped?Pulse(t,.96f,.081f):HuntShot.Knock(t-.69f)),
                "predMaster"=>.081f*Rise(t,.02f,6.1f),
                "predWetSeam"=>.017f*Pulse(t,.387f,.113f),
                "predDeskSeam"=>.021f*Pulse(t,.249f,.085f),
                "predRend"=>.089f*(1-Rise(t,0,.56f))+.02f*Pulse(t,.62f,.108f),
                "predOfferHelp"=>.061f+.054f*Rise(t,.02f,2.38f),
                "predHilt"=>0,
                "predTouch"=>0,
                "predCatch"=>.028f*Rise(t,.31f,.68f),
                "predPin"=>HuntShot.RainLens(t,beat.gesture==Gesture.Squeeze?HuntShot.Wrench(spokenTime):0),
                "predBraceBlade"=>.044f,
                "predFree"=>.044f*(1-Rise(t,.04f,.51f)),
                "predSpill"=>t<HuntShot.Reveal?.132f-.073f*Rise(t,.08f,HuntShot.Rescue)+.091f*Rise(t,HuntShot.Drag,HuntShot.Reveal):
                    .156f*(1-Rise(t,1.45f,3.66f))+.013f*Pulse(t,1.736f,.102f),
                "predStillBlood"=>.054f*Rise(t,.1f,3.82f),
                "predPocket"=>.061f*Rise(t,.56f,6.89f),
                "predLay"=>.093f*(1-Rise(t,.05f,.99f)),
                "predEmpty"=>.08f*(1-Rise(t,0,3.8f)),
                "predKnock" or "predHold"=>.019f*Pulse(t,.82f,.38f),
                "predCompass"=>.041f*Pulse(t,.384f,.071f)+.051f*Rise(t,.05f,2.5f),
                "predTrail" or "predBlade" or "predLights"=>.018f+.067f*Rise(approach,.1f,4.09f)*(1-(shot=="predLights"?Rise(t,1.33f,3.89f):0)),
                "predMute"=>.049f+.059f*r+.011f*Sin(t*5),
                "predGuard"=>.132f*Rise(t,0,.24f)-.02f*Rise(t,.27f,1.62f)+.014f*Pulse(t,1,.14f),
                "predYield"=>.112f*(1-Rise(t,0,1.19f)),
                "predChain" or "predFingerFree" or "predReopen"=>HuntShot.CuffLens(shot,t),
                "predHook"=>.011f*Rise(t,.03f,1.94f),
                "predSlip"=>HuntShot.SlipLens(t),
                "predMaw"=>HuntShot.MawLens(t,beat.gesture==Gesture.HandClose?spokenTime:0),
                "predSnag"=>.036f*Rise(t,.15f,3.1f),
                "predRip"=>.22f*Rise(t,0,HuntShot.Tear),
                "predGap" or "predSeal"=>0,
                "predFall"=>.18f-.14f*Rise(t,0,.55f)+.08f*r,
                "predLow"=>.03f+.051f*Pulse(t,compassImpact,.062f),
                "predFound"=>.03f+.071f*Rise(t,.22f,2.42f),
                "predSlack"=>.064f*(1-Rise(t,0,5.2f)),
                "predHands" or "predReachIn"=>.023f,
                "predFold"=>.023f+.031f*Pulse(t,HuntShot.FirstPress,.08f)+.092f*Pulse(t,HuntShot.LastPress,.09f)+.059f*Rise(t,1.2f,3),
                _=>.042f*Rise(t,.1f,5.1f)+.09f*r
            };
        }

        // 전투에서 보던 가방과 손을 같은 조명에 둔다. 신호, 손바닥, 문서 등 개별 컷은 자체 색을 쓴다.
        Color HuntShade(bool still,float t)
        {
            if(HuntShot.AtEye(shot) || HuntShot.OnBridge(shot)){
                float edge=still?0:.09f*HuntShot.Lurch(shot,t);
                return new Color(.43f+edge,.53f+edge,.73f+edge);
            }
            if(shot=="predMaw"){
                float shade=still?.97f:.947f+fireAt(t)+.029f*Sin(4.28f*t);
                return new Color(shade,shade*.9f,shade*.94f);
            }
            if(shot is "predMaster" or "predKnots")return new Color(.94f+fireAt(t),.88f+fireAt(t),.94f);
            float fireAt(float age)=>still?0:.024f*Sin(age*7.4f)+.012f*Sin(age*13.7f);
            if(shot is "predKnot" or "predUntie" or "rainRoad" or "predShoulder"){
                float g=fireAt(t);
                return new Color(.63f+g,.736f+g,.94f);
            }
            if(beat.art!=null && shot is not ("ledger" or "ashen"))return Color.white;
            if(floor<8)return Color.white;
            float fire=still?0:.026f*Sin(t*5.81f)+.013f*Cos(t*7.42f);
            return floor switch{
                8=>new Color(.65f,.77f,.93f),
                9 or 10 or 11=>new Color(.56f+fire,.7f,.95f),
                12=>new Color(.63f,.75f,.93f),
                13=>new Color(.71f,.64f,.78f),
                14=>new Color(.54f,.71f,.9f),
                15=>new Color(.69f+fire,.61f,.7f),
                _=>Color.white
            };
        }

        // 배경 대화가 이어져도 손은 직전 동작이 끝난 위치에서 움직인다.
        CanvasRenderer roadShade;
        bool pointAtBag,hasBlade;
        HuntFlap biteSkin;
        HuntContact huntContact;
        void BeginHuntProp()
        {
            if(huntContact)huntContact.Restore();
            if(shot is "predRoot" or "predChop" or "feast" or "predWeak" or "predRap" or "predFallingBead" or "predRegrasp"){
                if(!huntContact)huntContact=gameObject.AddComponent<HuntContact>();
                huntContact.Prepare();
            }
            if(biteSkin && !HuntShot.AtEye(shot))biteSkin.ClearFace();
            if(floor!=13 || shot!="arch" || beat.art!=null)patchStart=-1;
            else if(beat.gesture==Gesture.OfferSleeve)patchStart=shotTime;
            if(shot=="predRoot" && !root.reduceMotion){
                Glove("predBarkSplit");Clip("HuntRoot");Clip("HuntPuncture");Clip("HuntSet");Clip("HuntTear");Clip("HuntCrack");
            }
            if(shot=="predPin")Glove("Backdrops/predBraceBlade");
            if(shot=="predNib")Glove("Backdrops/predBreakNib");
            if(shot=="predReachSteel")Glove("Backdrops/predGripSteel");
            if(shot=="predCrush"){Glove("predRemnant");Glove("predShoulderRip");}
            if(shot=="predDefy"){Glove("predLeftStrike");Glove("predPierced");Clip("HuntPuncture");Clip("HuntTear");}
            if(shot=="predFinishEye")Glove("Backdrops/predBurst");
            if(shot=="predChain")Glove("Backdrops/predFingerFree");
            if(shot=="predDial")Glove("Backdrops/predEngraving");
            if(shot=="predOfferHelp")Glove("Backdrops/predRecognition");
            if(shot=="predStrain" && !root.reduceMotion){
                Glove("predBarkPalm");
            }
            if(shot=="predFall" && !root.reduceMotion){
                Glove("predUnjoined");Glove("predClasping");Glove("predSaveGrip");Glove("Backdrops/predRescued");
            }
            if(floor!=11 || shot=="predKnot")hasBlade=false;
            else if(shot=="predGuard")hasBlade=true;
            if(!HuntShot.Patrol(shot) && !HuntShot.ByStone(shot))approach=0;
            if(shot!="predLights")weaponDown=false;
            else if(beat.gesture==Gesture.HandClose)weaponDown=true;
            if(shot!="predGuard")nicked=false;
            else if(beat.gesture==Gesture.BloodDrop)nicked=true;
            if(beat.art!=null || floor!=15)pointAtBag=false;
            else if(beat.gesture==Gesture.DrawSword)pointAtBag=true;
            else if(beat.gesture==Gesture.Uncurl)pointAtBag=false;
        }

        void HuntProp(bool still)
        {
            if(!jaws || beat.art!=null)return;
            float t=still?4:spokenTime;
            if(shot=="rainRoad"){
                RoadPose(still?5:shotTime,false,still);
                SlingLayers(still?5:shotTime,false,still);
                return;
            }
            if(patchStart>=0 && floor==13)jaws.Show("predPatch",still?4:shotTime-patchStart,still);
            if(floor==13 && beat.gesture==Gesture.DrawSword)jaws.Show("predPoint",t,still);
            if(floor==13 && beat.gesture==Gesture.Brake && !still){
                jaws.Show("predParry",t,false);
                if(loose)loose.Show("predReachPocket",t,false);
            }
            if(floor!=15)return;
            if(pointAtBag)jaws.Show("predWarning",beat.gesture==Gesture.DrawSword?t:1.7f+spokenTime,still);
            else if(beat.gesture==Gesture.Uncurl){
                if(t<.18f)jaws.Show("predWarning",1.69f+t,still);
                else jaws.Show("predReleaseGrip",t,still);
                if(loose)loose.Show("predDiscard",t,still);
            }
        }

        void SlingLayers(float t,bool sling,bool still)
        {
            float phase=sling?2:hasBlade?1:0;
            if(foundation)foundation.Show("predSlingBack",t,still,phase);
            if(loose)loose.Show(sling?"predThrough":null,t,still,phase);
            if(jaws)jaws.Show("predSlingFront",t,still,phase);
            if(clasp)clasp.Show(hasBlade?"predNeck":null,t,still,phase);
        }

        void RoadPose(float t,bool sling,bool still)
        {
            var r=new HuntShot.RoadBag(t,sling,hasBlade);
            var slot=dialogue.bagSlot;
            var top=r.Loop(0,0);
            slot.localRotation=Quaternion.Euler(0,0,r.bank);
            slot.localScale=r.scale*new Vector3(1+.29f*r.squash,1-r.squash,1);
            slot.anchoredPosition=new Vector2(top.x,-top.y);
            float spread=r.scale*Lerp(1.29f,1,r.ground);
            UiWidget.Place(shade,new Rect(Lerp(510,r.foot.x,r.ground)-260*spread,706,520*spread,116));
            if(!roadShade)roadShade=shade.GetComponent<CanvasRenderer>();
            roadShade.SetAlpha(.885f*r.ground+.115f*(1-r.exit));
            if(!sling)return;
            var pose=new BagPose{
                gaze=new Vector2(.93f-.57f*r.pick,.58f-.74f*r.pick),
                brow=.15f*HuntShot.Hit(t,.91f,.13f),
                blink=still?0:BagPose.Blink(t,1.27f),key=9*Sin(13*t)*r.pick,
                tassel=-10*r.pick,pupil=-.04f
            };
            Bag.face.ShowMeal(pose,0);Bag.ApplyPose(still);
        }

        void ClaspPose(float t,ref BagPose p,out float x,out float y,out float size,out float roll,out float mouth)
        {
            if(HuntShot.AtEye(shot)){
                var b=new HuntShot.Struggle(shot,t,root.reduceMotion);
                roll=b.roll;size=b.size;mouth=b.mouth;
                var foot=b.Local(-10.7f,226.9f);
                x=foot.x;y=foot.y;
                p.gaze=new Vector2(b.cuts==0?-.13f:.38f*b.spasm,-.14f-.6f*b.spasm);
                p.blink=b.blink;p.brow=-.26f+.48f*b.spasm;
                p.squint=.06f+.17f*b.slump;p.pupil=-.13f-.27f*b.blink;
                p.tassel=14*b.spasm+9*b.slump;p.key=-19*b.spasm;
                p.zip=-12*mouth;
                return;
            }
            float exit=shot=="predTurn"?.7f*Rise(t,.04f,.86f):
                shot=="predHesitate"?.7f*(1-Rise(t,.37f,1.19f)):shot=="predSink"?.7f+.3f*Rise(t,0,.27f):0;
            float press=shot=="predSink"?Rise(t,.08f,.66f):0;
            float rock=shot=="predMiss"?Pulse(t,.18f,.086f):0;
            float a=1+.33f*press;
            roll=4.17f*exit-5.16f*press;
            float angle=-roll*Deg2Rad;
            float u=1290-744*press,w=1542-376*press+6*rock;
            x=960+a*(Cos(angle)*u-Sin(angle)*w);
            y=540+a*(Sin(angle)*u+Cos(angle)*w);
            size=6.54f*a;
            mouth=.06f+.71f*press;
            p.gaze=new Vector2(-.74f,.55f);
            p.squint=.52f;
            p.brow=-.63f;
            p.pupil=-.28f;
            p.smile=.34f;
            p.zip=-9*press;
        }
    }

    // 15층에서만 원래 가죽 메시에 손상 전후의 표면을 입힌다. 눈과 입은 이 표면에서 함께 움직인다.
    internal sealed class HuntFlap : MonoBehaviour
    {
        static readonly int ImpactId=Shader.PropertyToID("_Impact");
        static readonly int BladeId=Shader.PropertyToID("_Steel"),PoseId=Shader.PropertyToID("_Strain"),HitId=Shader.PropertyToID("_Pierce");
        UnityEngine.UI.Image flap;
        BagFace face;
        Material skin,old;
        StoryPlate shadow;
        BagInlay inlay;
        float brass;
        bool iris,lid,jaw,bed;
        TalkingBag heldStill;

        // 기본 호흡과 장식, 마나의 점멸만 정지한다. 비와 손, 낙하 궤적은 장면 시계를 따른다.
        internal void Hold(TalkingBag actor,bool lockPose){
            if(!lockPose){
                if(heldStill)heldStill.DrivenByTransition=false;
                heldStill=null;
            }else if(!heldStill && !actor.DrivenByTransition){
                heldStill=actor;
                actor.DrivenByTransition=true;
                actor.Animate(0,true);
            }
        }

        internal void Draw(TalkingBag actor,RectTransform ground,HuntShot.Struggle s,Texture2D held,Texture2D torn,Vector4 impact)
        {
            if(!face){
                var bag=actor.face;
                var shader=Resources.Load<Shader>("GameLab/Story/HuntFlap");
                if(!shader || !shader.isSupported || !held || !torn)return;
                flap=bag.transform.Find("bag-face").GetComponent<UnityEngine.UI.Image>();
                var region=UnityEngine.Sprites.DataUtility.GetOuterUV(flap.sprite);
                old=flap.material;
                skin=new Material(shader){hideFlags=HideFlags.HideAndDontSave};
                skin.SetTexture("_Clench",held);
                skin.SetTexture("_Rupture",torn);
                skin.SetVector("_Bounds",new Vector4(region.x,region.w,1/(region.z-region.x),1/(region.y-region.w)));
                flap.material=skin;
                face=bag;
                inlay=actor.GetComponentInChildren<BagInlay>(true);
                if(inlay)brass=inlay.canvasRenderer.GetAlpha();
                var g=new GameObject("Leather contact",typeof(RectTransform),typeof(CanvasRenderer),typeof(StoryPlate));
                shadow=g.GetComponent<StoryPlate>();
                shadow.shadow=true;
                shadow.raycastTarget=false;
                var rect=shadow.rectTransform;
                rect.SetParent(ground.parent,false);
                rect.SetSiblingIndex(ground.GetSiblingIndex());
                rect.pivot=new Vector2(.5f,.5f);
                iris=face.iris.enabled;lid=face.lid.enabled;jaw=face.jaw.enabled;bed=face.bed.enabled;
                face.lid.enabled=face.iris.enabled=face.jaw.enabled=face.bed.enabled=false;
            }
            if(inlay)inlay.canvasRenderer.SetAlpha(brass*(.32f-.14f*s.slump));
            var center=s.Local(6,66);
            var span=new Vector2(595,409)*s.size;
            var rt=shadow.rectTransform;
            rt.anchorMin=rt.anchorMax=Vector2.up;
            rt.sizeDelta=span;
            rt.anchoredPosition=new Vector2(center.x,-center.y);
            rt.localRotation=Quaternion.Euler(0,0,s.roll);
            float wrench=HuntShot.Up(s.age,0,.082f);
            float wound=wrench*(.38f+.122f*s.cuts);
            float tilt=s.roll*Mathf.Deg2Rad,dir=(s.angle+s.roll)*Mathf.Deg2Rad;
            Vector2 offset=(s.tip-s.eye)/(246*s.size);
            float x=offset.x*Mathf.Cos(tilt)-offset.y*Mathf.Sin(tilt);
            float y=offset.x*Mathf.Sin(tilt)+offset.y*Mathf.Cos(tilt);
            skin.SetVector(ImpactId,impact);
            skin.SetVector(BladeId,new Vector4(x,y,Mathf.Sin(dir),-Mathf.Cos(dir)));
            skin.SetVector(PoseId,new Vector4(s.mouth-.47f,s.spasm,s.slump,s.blink));
            skin.SetVector(HitId,new Vector4(wound,s.drag,s.sink/327,Mathf.Clamp01(1-(s.tip-s.eye).magnitude/320)));
        }

        internal void ClearFace(){
            Hold(null,false);
            if(inlay)inlay.canvasRenderer.SetAlpha(brass);
            inlay=null;
            if(shadow){
                shadow.enabled=false;
                Destroy(shadow.gameObject);
                shadow=null;
            }
            if(!face)return;
            if(flap && flap.material==skin)flap.material=old;
            face.iris.enabled=iris;face.lid.enabled=lid;
            face.jaw.enabled=jaw;face.bed.enabled=bed;
            face=null;
            if(skin)Destroy(skin);
            skin=null;flap=null;old=null;
        }
        void OnDisable()=>ClearFace();
    }

    public sealed partial class StoryBackdrop
    {
        // 같은 돌길 세트의 카메라를 바닥 쪽으로 기울여 발밑의 돌과 그림자만 잡는다.
        internal void HuntGround(string shot,float t,bool still)
        {
            if(!Live || roomKey!="rainRoad")return;
            bool close=HuntShot.AtEye(shot);
            float kick=still?0:HuntShot.Lurch(shot,t);
            float slump=shot=="predBlind"?HuntShot.Up(still?3:t,.39f,.94f):0;
            var lensHead=stage.transform;
            lensHead.localRotation=roadRotation*Quaternion.Euler((close?43:18)+8*slump+1.5f*kick,
                close?-7:0,(close?-6:2)-kick+5*slump);
            lensHead.localPosition=rest+lensHead.forward*(.064f*kick-.12f*slump)
                +lensHead.right*((still || HuntShot.Lifeless(shot,t)?0:.008f*Mathf.Sin(t*2))+.046f*kick-.145f*slump);
        }
    }
}
