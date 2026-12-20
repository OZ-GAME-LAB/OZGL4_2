using UnityEngine;
using static UnityEngine.Mathf;
using Gesture=GameLab.UI.BagStory.Gesture;

namespace GameLab.UI
{
    public sealed partial class BagStoryView
    {
        // 손과 금속의 접점에 맞춘 짧은 소리는 장면에서 처음 쓸 때만 불러온다.
        void CloseSound(string key,float volume)
        {
            if(!recordings.TryGetValue(key,out var clip)){
                clip=Resources.Load<AudioClip>("GameLab/Story/"+key);
                recordings.Add(key,clip);
            }
            if(clip && accents)Accent(clip,volume);
        }

        string HuntScore()
        {
            if(HuntShot.AtCounter(shot) || shot=="again" || HuntShot.InWard(shot) || HuntShot.Signing(shot))return "Abandoned";
            if(floor==15 && shot is "predHands" or "predReachIn" or "predFold" or "feast" or "predHeld" or "predTurn" or "predCrush")return "Lining";
            if(HuntShot.AtEye(shot)||HuntShot.OnFloor(shot)||shot is "predHesitate" or "predBurst" or "predCarry" or "predDescent")return "Lining";
            if(shot is "predMaw" or "predTrace" or "predGap" or "predFallingBead" or "predSeal" or "predRend" or "predSink" or "predBlack" or "predFall" or "predSlack" or "predLow" or "predFound" or "predEmpty" or "predSpill")return "Lining";
            if((floor==13 && story.Final!=null || floor==14) && Clip("HuntUnder"))return "HuntUnder";
            return floor switch{
                6=>"Hearth",7 or 13=>"Embers",8=>"Trail",9 or 10=>"Rain",
                11 or 12=>"Ruins",_=>"Tether"
            };
        }

        float HuntLevel(float a)
        {
            if(book.activeSelf)return Min(a,.13f);
            float t=shotTime;
            if(root.reduceMotion)return a*(shot=="predBlack"?0:.68f);
            return shot switch{
                "predBlind" or "predDriveEye" or "predFinishEye"=>0,
                "predDefy" or "predRegrasp" or "predGripSteel" or "predLoseSteel" or "predSever"=>a*.075f,
                "predDropSteel" or "predHesitate" or "predReachSteel" or "predTurn"=>a*.145f,
                "predBurst"=>a*.064f*Rise(t,.68f,1.77f),
                "predCarry"=>a*.19f,
                "predSign"=>a*.17f,
                "predDescent"=>a*.25f*Rise(t,0,2.5f),
                "predBlack" or "predRip" or "predCrush" or "predFall"=>0,
                "predChop" or "predStrain" or "predSplit"=>a*.24f,
                "predPinky" or "predThorn" or "predPluck"=>a*.1f,
                "predHold" or "predKnock" or "predLift" or "predReachStrap"=>a*.16f,
                "predShift"=>a*.08f,"predLever"=>0,"predSlam"=>a*.07f,
                "predBrace"=>a*.14f,"predAnswer" or "predSeal" or "predWeak" or "predRap" or "predClamped"=>0,
                "predMaw"=>a*.18f,
                "predWound" or "predCare"=>a*.51f,
                "predCatch"=>a*(1-Rise(t,.03f,.3f)),
                "predSpill"=>a*.16f*Rise(t,.18f,2.45f),
                "predPin" when beat.gesture==Gesture.Squeeze=>0,
                "predPin"=>a*Rise(t,1.5f,4)*.24f,
                "predGuard"=>a*Rise(t,1.9f,5)*.29f,
                "predAche" or "predBleed" or "predKnots" or "predWetSeam" or "predDeskSeam" or "predMaster" or "predFray" or "predBlot" or "predFirst" or "predFalter"=>a*.11f,
                "predBook" or "predItem" or "predOwn"=>a*.18f,
                "predStumble" or "predStep"=>a*.29f,
                "predMute"=>a*(.11f+.39f*Rise(t,2,6)),
                "predHands" or "predReachIn"=>a*.14f,
                "predFold" or "predHeld" or "predSink" or "predSlip"=>0,
                "predEdge" or "predSnag" or "predHook"=>a*.15f,
                "predTrace"=>a*(.076f+.058f*Rise(t,.91f,1.74f)),
                "predGap" or "predFallingBead"=>a*.145f,"predRend"=>a*.094f,
                _ when HuntShot.AtCounter(shot)=>a*.29f,
                "predReceipt" or "predMark"=>a*.12f,
                "predWard"=>a*.41f*Rise(t,.3f,6), "predRack"=>a*.22f*(1-Rise(t,1.4f,4)),
                "predAbandoned"=>a*.119f*(1-Rise(t,2.64f,4)), "predStillLid"=>0,
                "predSeat"=>a*(.14f+.26f*Rise(t,1.88f,6)),_ when HuntShot.InWard(shot)=>a*.26f,
                _=>a*(floor>=13?.54f:floor>=10?.65f:.91f)
            };
        }

        // 칼이 닿는 소리는 샷 시간을 따른다. 대사만 바뀌어도 베는 소리가 다시 나면 안 된다.
        void HuntSounds(float prev)
        {
            if(!HuntShot.Is(shot) && shot!="rainRoad")return;
            bool At(float at)=>prev<at && shotTime>=at;
            var feed=session.ui.inventory.feeding;
            void Hit(string key,float gain,AudioClip backup){
                if(!Foley(key,gain))Accent(backup,gain*.51f);
            }
            switch(shot){
                case "predBraceBlade":
                    if(At(.22f))Hit("HuntStrain",.63f,feed.leather);
                    if(At(.41f))Foley("HuntSet",.34f);
                    break;
                case "predBreakNib":
                    if(At(.35f))Hit("Nib0",.74f,feed.leather);
                    if(At(.53f))Hit("HuntCrack",.42f,feed.crunch);
                    if(At(.61f))Foley("Leaf",.44f);
                    break;
                case "predReopen":
                    if(At(.12f))Foley("Fetters",.53f);
                    if(At(.57f))Foley("Grip",.56f);
                    break;
                case "predDropSteel":
                    if(At(.115f))Foley("HuntLatch",.38f);
                    if(At(.245f))Foley("HuntSet",.29f);
                    break;
                case "predRegrasp":
                    if(At(.789f))CloseSound("HushGrip",.26f);
                    break;
                case "predMark":case "predReceipt":
                    if(beat.gesture!=Gesture.CompassClicks && At(.95f))Accent(feed.leather,.15f);
                    if(beat.gesture!=Gesture.CompassClicks && At(1.53f))Accent(feed.metal,.17f);
                    break;
                case "predLoseSteel":
                    if(At(.254f))CloseSound("HushGrip",.29f);
                    if(At(.412f))Foley("HuntSet",.22f);
                    break;
                case "predHesitate":case "predReachSteel":case "predGripSteel":
                    if(At(.15f)||At(.71f))Foley("HuntPulse",.51f);
                    if(shot=="predGripSteel" && At(.07f))Foley("HuntStrain",.27f);
                    break;
                case "predSever":
                    if(At(.086f))Hit("HuntTear",.72f,feed.crunch);
                    if(At(.55f))CloseSound("HushPool",.32f);
                    break;
                case "predDefy":
                    if(At(.31f))CloseSound("HushGrip",.24f);
                    break;
                case "predDriveEye":
                    for(int i=0;i<HuntShot.Strokes.Length;i++){
                        float at=HuntShot.Strokes[i];
                        // 녹음마다 가장 큰 소리가 나는 시점이 달라 그만큼 앞서 재생한다.
                        if(At(at-(i==0?.043f:i==4?.039f:.005f)))
                            CloseSound(i==0?"HushEnter":i==4?"HushSink":"HushCut",
                                i==0?.75f:i==4?.83f:i==2?.48f:.56f);
                        if(i==0 && At(at+.14f))CloseSound("HushDraw",.29f);
                        if(i==3 && At(at+.11f))CloseSound("HushDraw",.38f);
                    }
                    break;
                case "predFinishEye":
                    if(At(.067f))CloseSound("HushGrip",.27f);
                    if(At(HuntShot.Thrust-.04f))CloseSound("HushSplit",.72f);
                    break;
                case "predBlind":
                    if(At(.253f))CloseSound("HushDraw",.58f);
                    if(At(.87f))CloseSound("HushRest",.59f);
                    break;
                case "predBurst":
                    if(At(.048f))Foley("HuntStrain",.31f);
                    if(At(.452f))CloseSound("HushSplit",.52f);
                    break;
                case "predCarry":
                    if(At(.12f))CloseSound("HushGrip",.2f);
                    if(At(.59f))Foley("HuntPulse",.26f);
                    break;
                case "predDescent":
                    if(At(.33f))Foley("Footfalls",.115f);
                    break;
                case "predDial":
                    if(At(.115f))Accent(feed.leather,.23f);
                    if(At(.31f))Hit("HuntLatch",.21f,feed.metal);
                    break;
                case "predSmudge":
                    if(At(.21f))Hit("Grip",.32f,feed.leather);
                    if(At(.52f))Accent(feed.leather,.21f);
                    break;
                case "predEngraving":
                    if(At(.11f))Hit("Tug",.25f,feed.leather);
                    break;
                case "predLever":
                    if(At(StoryForeground.PalmDown-.046f))Hit("Hamper",.37f,feed.leather);
                    if(At(StoryForeground.PalmDown+.038f))Hit("HuntPull",.44f,feed.leather);
                    if(At(StoryForeground.LeverTouch-.056f))Hit("HuntLatch",.46f,feed.metal);
                    if(At(StoryForeground.LeverFree-.09f))Hit("Seam",.32f,feed.leather);
                    if(At(StoryForeground.LeverFree+.102f))Foley("Grip",.23f);
                    break;
                case "predSlam":
                    if(At(.113f))Accent(feed.leather,.27f);
                    if(At(StoryForeground.LeverShut-.047f))Hit("HuntLatch",.61f,feed.metal);
                    if(At(.421f))Hit("Hamper",.45f,feed.leather);
                    if(At(.52f))Foley("Grip",.27f);
                    break;
                case "predRinse":
                    if(At(.18f))Foley("Grip",.34f);
                    if(At(.879f))Foley("Tug",.38f);
                    if(At(1.336f))Foley("HuntPull",.23f);
                    if(At(1.954f))Foley("HuntDrop",.37f);
                    break;
                case "predKnot":
                    if(At(.18f))Accent(feed.leather,.23f);break;
                case "predUntie":
                    if(At(.14f))Hit("Grip",.28f,feed.leather);
                    if(At(HuntShot.Peel-.045f))Hit("HuntLatch",.38f,feed.metal);
                    if(At(.53f))Hit("Tug",.39f,feed.leather);
                    if(At(HuntShot.SlipFree-.23f))Hit("Seam",.26f,feed.leather);
                    if(At(1.21f))Accent(feed.leather,.21f);
                    break;
                case "rainRoad":
                    if(hasBlade){if(At(.09f))Hit("Grip",.19f,feed.leather);break;}
                    if(At(.108f))Foley("Tug",.26f);
                    if(At(HuntShot.OnRoad-.046f))Hit("Hamper",.56f,feed.leather);
                    if(At(HuntShot.OnRoad+.036f))Accent(feed.metal,.18f);
                    if(At(.622f))Hit("HuntDrop",.22f,feed.leather);
                    break;
                case "predShoulder":
                    if(At(.215f))Accent(feed.leather,.25f);
                    if(At(HuntShot.TakeStrap-.065f))Hit("Grip",.49f,feed.leather);
                    if(At(1.012f))Hit("Tug",.31f,feed.leather);
                    if(At(HuntShot.LowerSteel+.02f))Accent(feed.metal,.19f);
                    if(At(1.52f))Hit("HuntStrain",.24f,feed.leather);
                    if(At(1.86f))Accent(feed.leather,.31f);
                    if(At(2.06f))Hit("HuntLatch",.23f,feed.metal);
                    break;
                case "predPluck":
                    if(At(.27f))Accent(feed.leather,.21f);
                    if(At(HuntShot.FirstTug-.063f))Hit("Tug",.39f,feed.leather);
                    if(At(HuntShot.SecondTug-.063f))Hit("Tug",.48f,feed.leather);
                    if(At(1))Hit("HuntStrain",.31f,feed.leather);
                    if(At(HuntShot.Extract-.018f))Hit("HuntDrop",.47f,feed.leather);
                    if(At(1.81f))Accent(feed.leather,.19f);
                    break;
                case "predFirst":
                    if(At(.134f))CloseSound("HushInk",.14f);
                    break;
                case "predFalter":
                    if(At(.26f))CloseSound("HushGrip",.12f);
                    break;
                case "predLetter":
                    if(At(.397f))Accent(feed.leather,.21f);
                    if(At(.66f))Hit("Leaf",.68f,feed.leather);
                    if(At(.94f))Hit("Grip",.21f,feed.metal);
                    break;
                case "predIdentify":
                    if(At(.67f))Hit("Leaf",.29f,feed.leather);
                    break;
                case "predWithdraw":
                    if(At(.57f))Hit("Grip",.26f,feed.leather);
                    break;
                case "predPocket":
                    if(At(.074f))Accent(feed.zipper,.43f);
                    if(At(.5f))Foley("HuntPulse",.28f);
                    break;
                case "predStumble":case "predStep":{
                    bool first=shot=="predStumble";
                    if(At(.136f))Hit("Fetters",first?.5f:.31f,feed.metal);
                    if(first && At(.25f))Hit("HuntStrain",.47f,feed.leather);
                    if(At(first?.781f:.677f))Accent(feed.leather,first?.33f:.24f);
                    if(At(first?.843f:.75f))Hit("Grip",first?.35f:.22f,feed.leather);
                    if(first && At(1.09f))Foley("HuntPulse",.29f);
                    break;
                }
                case "predDrag":
                    if(At(.05f))Hit("Fetters",.42f,feed.metal);
                    if(At(.41f))Foley("Footfalls",.34f);
                    break;
                case "predSpill":
                    if(At(HuntShot.Meet-.067f))CloseSound("HushGrip",.36f);
                    if(At(HuntShot.Drag-.071f))CloseSound("HushPool",.44f);
                    break;
                case "predEmpty":
                    if(At(.11f)||At(.78f)||At(1.54f))Foley("HuntPulse",.42f);
                    if(At(1.294f))Foley("HuntDrop",.39f);
                    if(At(1.383f))Foley("HuntSet",.45f);
                    break;
                case "predChop":
                    for(int i=0;i<HuntShot.Blows.Length;i++){
                        var b=HuntShot.Blows[i];
                        // 껍질이 갈라진 뒤에는 같은 검이 깊이 들어가도 울림이 다르다.
                        string clip=i switch {
                            0=>"HushBark",1 or 4=>"HushPith",2=>"HushRiven",
                            3 or 5=>"HushSap",_=>"HushHollow"
                        };
                        if(At(b.at-.018f))CloseSound(clip,.711f*b.force);
                        if((i==0 || i==2 || i==5) && At(b.at+.083f))CloseSound("HushDraw",i==5?.28f:.17f);
                    }
                    if(At(.11f))CloseSound("HushGrip",.23f);
                    if(At(2.476f))Foley("HuntStrain",.31f);
                    break;
                case "predStrain":
                    if(At(.136f))Hit("HuntPull",.34f,feed.leather);
                    if(At(.531f))Foley("HuntStrain",.3f);
                    if(At(HuntShot.Rebound-.016f))CloseSound("HushPith",.32f);
                    if(At(1.74f)||At(3.04f))Foley("Grip",.13f);
                    break;
                case "predSplit":
                    if(At(HuntShot.Split-.029f))CloseSound("HushRiven",.74f);
                    if(At(HuntShot.Split))Hit("HuntStrain",.39f,feed.leather);
                    break;
                case "predOfferHelp":
                    if(At(.179f))Accent(feed.leather,.13f);
                    break;
                case "predPin":
                    if(At(HuntShot.Pin-.21f))Hit("Sword",.175f,feed.metal);
                    if(At(HuntShot.Pin-.042f))CloseSound("HushEnter",.71f);
                    if(At(.98f))Foley("HuntDrop",.41f);
                    break;
                case "predFree":
                    if(At(HuntShot.Pull-.036f))CloseSound("HushDraw",.61f);
                    if(At(HuntShot.Pull+.26f))Foley("HuntDrop",.32f);
                    break;
                case "predGuard":
                    if(At(.048f))CloseSound("HushGrip",.48f);
                    if(At(.207f))Foley("HuntLatch",.157f);
                    break;
                case "predBlot":
                    if(At(.19f))Hit("Nib0",.74f,feed.leather);
                    if(At(.24f))Foley("Leaf",.44f);
                    break;
                case "predLock":
                    if(At(.19f))Hit("HuntStrain",.55f,feed.leather);
                    break;
                case "predChain":case "predFingerFree":
                    if(At(.47f))Hit("HuntStrain",.49f,feed.leather);
                    if(At(.74f))Accent(feed.metal,.15f);
                    break;
                case "predMute":
                    if(At(.13f))Hit("Grip",.71f,feed.leather);
                    if(At(.36f)||At(1.07f))Foley("HuntPulse",.39f);
                    break;
                case "predHeld":
                    if(beat.gesture!=Gesture.Uncurl && (At(.19f)||At(.79f)))Foley("HuntPulse",.41f);
                    break;
                case "predEdge":
                    if(At(.35f))Hit("Grip",.46f,feed.leather);
                    break;
                case "predCrush":
                    if(At(.09f))Hit("HuntCrack",.78f,feed.crunch);
                    if(At(.41f))Hit("HuntStrain",.47f,feed.leather);
                    // 왼손에 쥔 검을 보여 준 뒤, 팔이 빠지는 predSever에서만 찢어지는 소리를 낸다.
                    break;
                case "predRip":
                    if(At(.37f))Foley("Seam",.45f);
                    if(At(HuntShot.Tear-.063f))Hit("HuntTear",.94f,feed.crunch);
                    break;
                case "predSink":
                    if(At(.28f))Foley("HuntPulse",.4f);
                    if(At(.56f))Hit("HuntClose",.88f,feed.crunch);
                    break;
                case "predFall":
                    if(At(.134f))CloseSound("HushRest",.67f);
                    if(At(.32f))CloseSound("HushPool",.19f);
                    break;
                case "predGap":
                    if(!story.CanResist && At(.28f))Foley("HuntPulse",.32f);
                    break;
                case "predSeal":
                    if(At(.084f))CloseSound("HushLining",.52f);
                    break;
                case "predAnswer":
                    if(At(.96f))Foley("HuntStrain",.24f);
                    break;
                case "predKnots":
                    if(At(.13f))Foley("HuntStrain",.16f);
                    if(At(.28f)||At(1.35f))Foley("HuntPulse",.218f);
                    if(At(2.05f))Foley("Seam",.14f);
                    break;
                case "predAche":
                    if(At(.13f))Foley("Grip",.43f);
                    if(At(.568f))Accent(feed.metal,.127f);
                    break;
                case "predBleed":
                    if(At(.044f))Foley("HuntPull",.18f);
                    if(At(.231f))Foley("HuntPulse",.416f);
                    if(At(.386f))Foley("Grip",.27f);
                    if(At(1.761f))Foley("HuntDrop",.39f);
                    if(At(2.78f))Foley("HuntDrop",.26f);
                    break;
                case "predMaster":
                    if(At(.31f))Foley("HuntDepth",.25f);
                    if(At(2.33f))Accent(feed.metal,.086f);
                    break;
                case "predReachIn":
                    if(At(.62f))CloseSound("HushGrip",.18f);
                    break;
                case "predFold":
                    if(At(HuntShot.FirstPress-.053f))Hit("HuntStrain",.39f,feed.leather);
                    if(At(HuntShot.LastPress-.14f))Hit("HuntCrack",.43f,feed.crunch);
                    if(At(HuntShot.LastPress-.016f))CloseSound("HushPool",.25f);
                    break;
                case "predRend":
                    if(At(.067f))Hit("Seam",.51f,feed.leather);
                    if(At(.25f))Hit("HuntPull",.47f,feed.leather);
                    if(At(.59f))Hit("HuntRoot",.44f,feed.crunch);
                    break;
                case "predWound":
                    if(At(.036f))Hit("Seam",.57f,feed.leather);
                    if(At(.64f)||At(1.41f))Foley("HuntDrop",.27f);
                    break;
                case "predCare":
                    if(At(.37f)||At(.871f))Accent(feed.leather,.28f);
                    break;
                case "predWeak":
                    if(At(.41f))Hit("Grip",.29f,feed.leather);
                    break;
                case "predRap":
                    if(At(.472f))Strike("Lined1",.83f);
                    break;
                case "predClamped":
                    if(At(.23f))Hit("HuntStrain",.31f,feed.leather);
                    break;
                case "predSlip":
                    if(At(.11f))Hit("HuntCrack",.61f,feed.crunch);
                    if(At(.35f))Hit("Seam",.37f,feed.leather);
                    break;
                case "predMaw":
                    if(At(.27f)||At(1.23f))Foley("HuntPulse",.39f);
                    if(At(.16f))Hit("HuntStrain",.42f,feed.leather);
                    break;
                case "predSlack":
                    if(At(.226f))Foley("Seam",.29f);
                    if(At(.57f))Accent(feed.metal,.23f);
                    if(At(1.026f))Accent(feed.metal,.17f);
                    break;
                case "predAbandoned":
                    if(At(.61f))Foley("HuntDrop",.143f);
                    break;
                case "predStillLid":
                    if(At(.728f))Foley("HuntDrop",.217f);
                    break;
                case "predRack":
                    if(At(.36f))Foley("Leaf",.18f);
                    break;
                case "predChair":
                    if(At(.15f))Hit("HuntChair",.31f,feed.leather);
                    if(At(.84f))Accent(feed.leather,.11f);
                    break;
                case "predSeat":
                    if(At(.27f))Accent(feed.leather,.18f);
                    if(At(.684f))Accent(feed.metal,.15f);
                    if(At(.97f))Hit("HuntSet",.29f,feed.leather);
                    break;
            }
        }

        // 같은 화면 안에서 다시 발생하는 소리만 대사 시계를 쓴다.
        void HuntGesture(float dt)
        {
            bool At(float at)=>spokenTime<at && spokenTime+dt>=at;
            var feed=session.ui.inventory.feeding;
            if(changing){
                if(At(.247f*ChangeLength))Foley("HuntStrain",.37f);
                if(At(.461f*ChangeLength))Foley("HuntPulse",.45f);
                if(floor==13 && At(.723f*ChangeLength))Foley("HuntLatch",.52f);
            }
            switch(beat.gesture){
                case Gesture.LastTap:case Gesture.ForcedGrip:
                    bool inside=shot=="predGap";
                    float lead=beat.gesture==Gesture.LastTap && !inside?.69f:0;
                    if(story.Gripped){
                        if(At(lead+.24f) && !Foley("Grip",inside?.35f:.59f))Accent(feed.leather,.29f);
                        if(!inside && At(lead+.61f))Foley("Tug",.41f);
                    }else{
                        if(At(lead+.28f))Strike(inside?"Lined0":"Tap0",inside?.56f:.72f);
                        if(At(lead+.57f))Strike(inside?"Lined1":"Tap1",inside?.43f:.64f);
                        if(!inside && At(lead+.86f))Strike("Tap2",.56f);
                    }
                    break;
                case Gesture.Squeeze:
                    if(shot=="predPin" && At(.18f))Foley("HuntPull",.49f);
                    else if(shot=="predBlack" && At(.17f))Foley("Seam",.5f);
                    else if(shot=="predFold" && At(.32f))Accent(feed.leather,.24f);
                    else if(shot=="predSnag" && At(.41f))Foley("Grip",.53f);
                    break;
                case Gesture.Drag:
                    if(shot is "predRip" or "predFree" or "predStumble" or "predStep" or "predFalter")break;
                    if(At(shot=="predWetSeam"?.32f:.16f) && !Foley(shot is "predWetSeam" or "predDeskSeam" or "predFray" or "predHook"?"Seam":"Tug",.49f))Accent(feed.leather,.27f);
                    break;
                case Gesture.MetalSnap:
                    if(At(shot=="predCatch"?.363f:.16f) && !Foley("HuntLatch",.41f))Accent(feed.metal,.22f);
                    break;
                case Gesture.CompassClicks:
                    if(shot=="predCheck"){
                        if(At(.151f))Accent(feed.metal,.19f);
                        if(At(1.231f))Foley("HuntLatch",.34f);
                        break;
                    }
                    if(HuntShot.Deposit(shot)){
                        if(At(.53f))Accent(feed.leather,.16f);
                        if(At(.75f))Accent(feed.metal,.31f);
                        if(At(1.21f))Foley("Leaf",.26f);
                        break;
                    }
                    if(shot=="predTrace"){
                        if(At(.476f))CloseSound("HushDial",.57f);
                    }else if(At(.37f))Accent(feed.metal,.27f);
                    break;
                case Gesture.HandClose:
                    if(shot=="predMaw"){if(At(.254f))CloseSound("HushDraw",.38f);break;}
                    if(shot=="predBlack"){if(At(.26f))Foley("HuntPull",.31f);break;}
                    if(At(shot=="predLights"?.47f:.24f) && !Foley("HuntLatch",.46f))Accent(feed.metal,.19f);
                    break;
                case Gesture.FarBell:
                    if(At(shot=="predOwn"?.12f:.42f) && !Foley("Matins",shot=="predOwn"?.34f:.55f))Accent(firstBell,.4f);
                    break;
                case Gesture.Uncurl:
                    if(shot is "predHeld" or "predTurn"){
                        if(At(.157f))CloseSound("HushGrip",.19f);
                        break;
                    }
                    if(At(.22f))Accent(feed.leather,.15f);
                    if(shot=="predPinky" && At(.33f))Foley("HuntStrain",.32f);
                    if(floor==14 && shot=="predLay" && At(.61f))Foley("Fetters",.34f);
                    if(shot=="predLay" && At(.755f))Accent(feed.metal,.17f);
                    if(floor==15 && beat.art==null && At(.54f))Accent(feed.metal,.29f);
                    break;
                case Gesture.FollowLight:
                    if(At(.39f))Foley("Footfalls",shot=="predFound"?.54f:.22f);
                    break;
                case Gesture.BloodDrop:
                    if(shot is "predGap" or "predFallingBead"){
                        if(At(.948f))CloseSound("HushPool",.29f);
                    }else if(At(.72f))Foley("HuntDrop",.46f);
                    break;
            }
        }
    }
}
