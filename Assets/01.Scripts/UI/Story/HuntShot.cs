using UnityEngine;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    // 같은 사건의 카메라, 효과음과 손을 한 시계에서 구동한다. 좌표 기준은 1920 × 1080.
    internal static class HuntShot
    {
        internal static bool Is(string s)=>s!=null && s.StartsWith("pred",System.StringComparison.Ordinal);
        internal static bool ByBuckle(string s)=>s is "predShift" or "predLever" or "predSlam";
        internal static bool Sore(string s)=>s is "predAche" or "predBleed";
        internal static bool OnClasp(string s)=>AtEye(s) || s is "predHesitate" or "predEdge" or "predMiss" or "predTurn" or "predSink";
        internal static bool Deposit(string s)=>s is "predReceipt" or "predMark";
        internal static bool Writing(string s)=>s is "predBook" or "predNib" or "predItem" or "predBlot" or "predBreakNib" || Deposit(s);
        internal static bool AtCounter(string s)=>s is "predReturn" or "predIdentify" or "predWithdraw";
        internal static bool Inscription(string s)=>s is "predSmudge" or "predEngraving";
        internal static bool InWard(string s)=>s is "predWard" or "predCot" or "predBandage" or "predRack" or "predChair" or "predSeat" or "predAbandoned" or "predStillLid";
        internal static bool Signing(string s)=>s is "predSign" or "predFalter" or "predFirst" or "predOwn";
        internal static bool OnBridge(string s)=>s is "predRoot" or "predChop" or "predStrain" or "predPinky" or "predSplit";
        internal static bool ByStone(string s)=>s is "predWeak" or "predRap" or "predClamped";
        internal const float Stab=.237f, Thrust=.407f, Silence=Thrust+.19f, Grounded=.99f;
        internal static bool Lifeless(string shot,float time)=>shot=="predBlind" || shot=="predFinishEye" && time>=Silence;
        internal static readonly Vector2 Eye=new(1179,482);
        // 한 번의 입력으로 시작한다. 짧은 세 번 뒤 검을 확 빼서 깊게 찍고, 다시 체중을 싣는다.
        internal static readonly float[] Strokes={Stab,.874f,1.27f,1.584f,2.314f};
        static float Inside(float t){
            float a=0;
            for(int i=0;i<Strokes.Length;i++)
                a+=Hit(t,Strokes[i]+.027f,.051f)*(i==4?1.17f:i==0?1:.81f);
            return a;
        }

        // 3단계 가방의 눈을 기준점으로 잡는다. 가방이 몸부림쳐도 박힌 칼끝과 상처는 떨어지지 않는다.
        internal readonly struct Struggle
        {
            internal readonly Vector2 eye,tip;
            internal readonly float roll,size,angle,sink,mouth,blink,slump,spasm,age,drag,stained;
            internal readonly int cuts;
            internal Vector2 Local(float x,float y)
            {
                float a=-roll*Deg2Rad;
                return eye+new Vector2(Cos(a)*x-Sin(a)*y,Sin(a)*x+Cos(a)*y)*size;
            }
            internal Struggle(string shot,float t,bool still)
            {
                bool sever=shot=="predSever",start=sever||shot=="predDefy",flurry=shot=="predDriveEye",drive=shot=="predFinishEye",fall=shot=="predBlind";
                if(still)t=5;
                // 마지막 힘을 실은 뒤에는 스스로 움직이지 않는다. 검이 빠지며 무게가 바닥으로 옮겨 간다.
                if(fall)t=Min(t,Grounded);
                if(drive)t=Min(t,Silence);
                float release=fall?Up(t,.14f,.54f):0,finish=fall?1:drive?Up(t,.205f,Thrust+.072f):0;
                float time=start?0:flurry?t:3.4f;
                cuts=0;
                while(cuts<Strokes.Length && time>=Strokes[cuts])cuts++;
                float d=cuts>0?time-Strokes[cuts-1]:-1;
                age=cuts==0?0:flurry?t-Stab:drive?2.5f+t:4.1f+t;
                float throwback=drive && t>=Silence?0:Lurch(shot,t);
                float stagger=d<0 || !flurry?0:Exp(-d*7.3f)*Sin(39*d);
                float shiver=drive?Sin(57*t)*(1-Up(t,.33f,Silence)):0;
                float fight=still?0:flurry?Up(t,.25f,.33f)*(1-Up(t,2.32f,2.83f)):drive?.27f*(1-finish):0;
                spasm=stagger+.54f*shiver;
                // 칼끝이 빠진 뒤에만 바닥으로 무너진다.
                float rock=fall?Hit(t,.91f,.054f)*(1-Up(t,.91f,Grounded)):0;
                slump=fall?Up(t,.39f,.94f):0;
                float reveal=sever?1:start?1-Up(t,0,.61f):0;
                size=3.34f+.48f*reveal+.18f*throwback+.19f*finish-.84f*slump-.068f*rock;
                roll=-7+fight*Sin(16*t)*5+5*spasm+7*finish-22*slump-2*rock;
                eye=Eye+new Vector2(55*reveal+44*throwback+fight*44*Sin(18*t)+54*finish-213*slump,
                    32*reveal+51*throwback+25*spasm+27*fight*Cos(17*t)+39*finish-66*slump+22*rock);
                if(sever){
                    float escape=1-Up(t,.07f,.76f);
                    size+=escape*5.7f;
                    eye+=new Vector2(-163,-614)*escape;
                    roll+=9*escape;
                }
                blink=Clamp01(.91f*throwback+Up(age,0,1.34f)*.53f+.47f*finish+fight*.17f*Sin(21*t));
                mouth=Clamp01(.47f+.31f*throwback+.21f*spasm+.21f*fight*Cos(14*t)-.2f*finish-.1f*slump);
                float wind=cuts==0?1-Pow(Clamp01(time/Stab),2.75f):0;
                float pull=0,bank=-58;
                if(cuts>0 && cuts<Strokes.Length){
                    float rest=Strokes[cuts-1]+(cuts==1?.176f:.062f);
                    float next=Strokes[cuts],high=next-(cuts==4?.18f:.109f);
                    pull=Up(t,rest,high);
                    wind=pull*(1-Pow(Clamp01((t-high)/(next-high)),2.58f));
                    bank+=(cuts==1?8:cuts==2?-6:cuts==3?7:16)*wind;
                }
                float depth=cuts==0?0:cuts==5?213:cuts==1?158:123;
                sink=Max(0,depth*Up(d,0,.062f)*(1-Up(pull,0,.38f))+114*finish+12*spasm-390*release);
                // 검이 뽑힐 때만 눈가 가죽이 날을 따라 당겨진다. 이미 묻은 피는 다음 타격에도 남는다.
                drag=fall?Up(release,.02f,.74f)*(1-Up(release,.74f,1)):
                    Up(pull,.01f,.27f)*(1-Up(pull,.27f,.56f));
                stained=fall?327:Max(sink,cuts>1 || pull>0?158:0);
                float lift=start?1-Up(t,.04f,.71f):0;
                float swing=wind*(cuts==0?1:cuts==4?1.45f:cuts==1?1.05f:.65f);
                angle=bank-8*wind+1.5f*spasm+5*finish-12*lift;
                tip=eye+new Vector2(-342*swing,-196*swing-131*Sin(PI*wind))-new Vector2(570,-1070)*lift
                    -new Vector2(1260,808)*Up(release,.65f,1);
            }
        }
        internal static bool AtEye(string s)=>s is "predSever" or "predDefy" or "predDriveEye" or "predFinishEye" or "predBlind";
        internal static bool OnFloor(string s)=>s is "predDropSteel" or "predReachSteel" or "predGripSteel" or "predRegrasp" or "predLoseSteel";
        internal static bool InRain(string s)=>OnFloor(s) || AtEye(s) || s is "predBraceBlade" or "predCarry" or "predDescent" or "predBurst" or "predOfferHelp" or "predHilt" or "predLetter" or "predCheck" or "predFall" or "predWound" or "predCare" or "predWetSeam" or "predTouch" or "predCatch" or "predPin" or "predFree" or "predCompass" or "predLow" or "predFound" or "predEmpty" or "predSlack" or "predSpill";
        internal static bool Downstream(string s)=>s is "predBank" or "predIntoRain" or "predRinse";
        internal static bool Patrol(string s)=>s is "predTrail" or "predMute" or "predBlade" or "predLights";
        internal static string Plate(string s)=>s switch{
            "predBraceBlade"=>"predSpasm","predLock"=>"predCatchWrist","predSpill"=>"predRescued",
            "predRegrasp"=>"predGripSteel","predFallingBead"=>"predStillBlood",
            "predDropSteel"=>"predDropped","predLoseSteel"=>"predReachSteel",
            _ when AtEye(s)=>"rainRoad","predHesitate"=>"predStone","predReopen"=>"predFingerFree",
            "wrist"=>"hearth","huntArena"=>"predStone",
            "predKnot" or "predUntie" or "predShoulder"=>"rainRoad",
            _ when Downstream(s)=>"predBank",
            _ when ByBuckle(s)=>"predPaving",
            _ when AtCounter(s)=>"predReturn",
            _ when OnBridge(s)=>"rainRoad",
            "predDial"=>"predCheck","predSmudge"=>"predEngraving",
            "predOfferHelp"=>"stranded","predHilt"=>"predRecognition","predCatch"=>"predTouch","predYield"=>"predGuard",
            "predPluck"=>"predThorn",
            "predHold" or "predReachStrap" or "predLift"=>"predKnock",
            "predAnswer"=>"predBrace","predReachIn"=>"predHands","predGap" or "predSeal"=>"predLining",
            "predDrag" or "predStumble" or "predStep"=>"predPaving","predLay"=>"predTrail",
            "predAche" or "predBleed"=>"predPaving",
            "predSlip"=>"predHook", "predRap" or "predClamped"=>"predWeak", "predCare"=>"predFree",
            _ when Writing(s)=>"predBook",
            "predMute" or "predBlade" or "predLights"=>"predTrail",
            "predTurn" or "predEdge" or "predMiss" or "predSink" or "predBlack" or "predTrace" or
            "predHeld" or "feast" or "predCrush"=>"predStone",
            "predRip"=>"predSnag","predFound"=>"predLow",
            "predRack" or "predBandage"=>"predCot",
            "predEmpty"=>"predSleeveFloor",
            _ when Signing(s)=>"predSign",
            _=>s
        };
        internal static float PreRoll(string s)=>s switch{
            "predPluck"=>1.25f,"predUntie"=>.40f,"predShoulder"=>2.04f,
            "predOfferHelp"=>.43f,"predHilt"=>.25f,
            "predStumble"=>.82f,"predStep"=>.72f,
            "predSmudge"=>.32f,"predDial"=>.29f,
            "predLetter"=>.91f,"predCheck"=>.43f,"predIdentify"=>.54f,
            _ when Deposit(s)=>1.25f,
            "predMaw"=>.76f,"predSeal"=>.91f,"predWeak"=>.53f,"predRap" or "predClamped"=>.82f,
            "predLever"=>.69f,"predSlam"=>.31f,
            "predAnswer"=>1.62f,"predBrace"=>.31f,"predReachIn"=>.71f,"predFold"=>1.05f,"predGap"=>.59f,
            "predBleed"=>.78f,"predKnots"=>.65f,"predAche"=>.35f,
            "predMaster"=>.61f,"predCot"=>.19f,"predRack"=>.41f,"predChair"=>.77f,"predSeat"=>.83f,"predBandage"=>.41f,"predWetSeam" or "predDeskSeam"=>.45f,
            "predSpill"=>1.87f,"predPinky"=>.43f,"predPocket"=>.69f,"predLay"=>.57f,"predDrag"=>.69f,"predKnock" or "predHold"=>.53f,"predGuard" or "predFingerFree" or "predChain"=>.7f,
            "predCatch"=>.53f,"predLock" or "predPin" or "predFree"=>.44f,
            "predBlot"=>.51f,"predBlade"=>.59f,"predFall"=>.52f,"predCrush"=>.35f,
            "predTrace"=>.84f,"predLow"=>.5f,"predRip"=>.46f,"predLining"=>.43f,
            "predWard"=>.69f,"predFirst"=>.53f,"predFalter"=>.38f,"predEdge"=>.45f,
            _=>0
        };
        internal static float Lock(string s)=>s switch{
            "predBraceBlade"=>.99f,"predBreakNib"=>1.09f,"predSever"=>1.24f,"predDriveEye"=>2.58f,"predFinishEye"=>1.26f,"predBlind"=>1.55f,"predBurst"=>1.29f,
            "predHesitate"=>.85f,"predLoseSteel"=>1.14f,"predReopen"=>1.19f,
            "predBleed"=>2.31f,"predKnots"=>2.43f,
            "predAbandoned"=>1.14f,"predStillLid"=>1.81f,"predCot"=>1.32f,"predRack"=>1.14f,"predChair"=>1.1f,"predSeat"=>2.09f,"predBandage"=>2.04f,
            "predBank"=>.89f,"predIntoRain"=>.91f,"predRinse"=>2.14f,
            "predPluck"=>1.95f,"predUntie"=>1.73f,"predShoulder"=>2.31f,"rainRoad"=>.97f,
            "predOfferHelp"=>1.2f,"predHilt"=>1.31f,"predCompass"=>.82f,
            "predStumble" or "predStep"=>1.58f,
            "predDial"=>.69f,"predSmudge"=>.86f,"predEngraving"=>.98f,
            "predLetter"=>1.65f,"predCheck"=>1.59f,"predIdentify"=>1.24f,"predWithdraw"=>1.33f,"predReturn"=>1.2f,
            _ when Deposit(s)=>1.71f,
            "predFall"=>1.67f,"predMaw"=>1.72f,"predSlip"=>.83f,"predWound"=>1.1f,"predCare"=>1.69f,"predRap" or "predClamped"=>1.32f,
            "predLever"=>1.38f,"predSlam"=>1.21f,
            "predAnswer"=>1.95f,"predReachIn"=>1.39f,"predFold"=>1.51f,
            "predFallingBead"=>1.32f,"predRegrasp"=>1.09f,"predGap"=>1.25f,"predSeal"=>1.17f,"predRend"=>1.49f,"predMaster"=>1.18f,
            "predLift" or "predReachStrap"=>.46f,"predWetSeam" or "predDeskSeam"=>1.07f,
            "wrist"=>1.67f,"predLights"=>3.72f,"predStillBlood"=>1.33f,"predSpill"=>3.33f,"predLay"=>1.02f,"predPocket"=>1.12f,"predDrag"=>1.42f,"predEmpty"=>2.16f,
            "predBook"=>2.51f,"predItem"=>1.8f,"predOwn"=>4.26f,
            "predChop"=>LastBlow+.34f,"predStrain"=>1.32f,"predPinky"=>.77f,"predSplit"=>1.13f,
            "predHold" or "predKnock"=>1.87f,"predPin"=>1.32f,"predLock" or "predFree"=>.85f,
            "predFray" or "predBlade" or "predEdge"=>.79f,"predChain" or "predFingerFree"=>1.34f,
            "predCatch"=>.84f,"predSink" or "predTrace" or "predMiss"=>1.29f,
            "predFirst" or "predFalter" or "predTurn" or "predFound" or "predWard"=>.96f,"predRip"=>1.45f,
            "predHands" or "predHook"=>.83f,"predCrush"=>.74f,
            "predLow"=>.54f,"predLining"=>1.12f,
            _=>0
        };
        // 대원은 같은 돌 위에 서 있다. 손에 든 등불과 물에 비친 빛도 이 자리에 고정한다.
        internal const float ScoutScale=.478f;
        internal static readonly Vector2 ScoutFoot=new Vector2(1151,676);
        internal static Vector2 ScoutLamp=>ScoutFoot+new Vector2(-171,-252)*ScoutScale;

        // 11층의 피와 검은 같은 손목 좌표를 쓴다. 물러날 때 날을 따라 흐른 피가 떠 있지 않게 한다.
        internal const float GuardWidth=2304;
        internal static Vector2 BladeRim(float step)
        {
            // 손잡이가 아닌 steadySword의 칼날 아래쪽 경계를 따라 움직이는 핏방울.
            float x=Lerp(652,117,step);
            float y=245+x*(.407f-.000106f*x)-4*Sin(6.28f*step);
            return new Vector2(x-.59f*1672,y-.53f*941)*(GuardWidth/1672);
        }

        internal static void BladePose(string s,float t,bool still,out Vector2 guard,out float angle)
        {
            float lunge=still || s=="predYield"?1:Up(t,.012f,.24f);
            float ease=s=="predYield"?Up(t,.11f,.93f):0;
            float snap=still||s=="predYield"?0:Hit(t,.24f,.056f);
            float tremor=still?0:Sin(t*42)*Exp(-t*1.87f)*7+Sin(t*4.9f)*3.7f;
            guard=new Vector2(1264+521*(1-lunge)+117*ease,496+764*(1-lunge)+208*ease-26*snap+tremor);
            angle=-33.2f-13*(1-lunge)-6.2f*ease+1.65f*snap;
        }

        // 배경의 줌과 금실/침이 붙은 원화 위 지점이 서로 미끄러지지 않게 한다.
        internal static float Skid(float t)=>Up(t,.14f,.398f);
        internal static Vector2 SlipPoint(float u)=>new Vector2(
            949+127*u+5*Sin(4*u),695+71*u-6*Sin(PI*u)+1.65f*Sin(u*11));
        internal static float CuffLens(string key,float t)=>key=="predChain"?.053f*(1-Up(t,.1f,1.64f)):
            key=="predReopen"?.021f*Hit(t,.62f,.097f):.019f*Hit(t,.39f,.09f);
        internal static float MawLens(float t,float close)=>.073f*Up(t,.03f,2.46f)+.063f*Hit(t,.314f,.123f)+
            .008f*Sin(t*3.1f)+.138f*Up(close,.04f,.51f);
        internal static float SlipLens(float t)=>.011f+.172f*Up(t,.08f,.43f)-.033f*Up(t,.38f,.65f);
        internal static float Up(float t,float a,float b)=>SmoothStep(0,1,InverseLerp(a,b,t));
        internal static float Hit(float t,float a,float w){float x=(t-a)/w;return Exp(-x*x);}
        internal const float RootOpens=1.414f,LastBlow=2.996f,Split=.62f,Flash=.207f,Pin=.443f,Pull=.207f,Tear=.98f;
        internal const float FirstPress=.164f,LastPress=.92f,Spasm=Pin;
        internal static float Wrench(float lineTime)=>4.2f*Hit(lineTime,.203f,.09f)-3.5f*Hit(lineTime,.47f,.103f);
        internal static float RainLens(float t,float twist)=>.02f+.072f*Hit(t,Pin,.065f)+.087f*Hit(t,.188f,.083f)+
            .024f*Up(t,.52f,4.5f)+.005f*Abs(twist);

        internal static Vector2 EntryPoint(bool drive,float t,bool still,float twist)
        {
            var wound=new Vector2(466,741);
            if(still)return wound;
            var offset=wound-new Vector2(960,540);
            float zoom=drive?RainLens(t,twist):.044f*(1-Up(t,.04f,.51f));
            return wound+offset*(zoom/(1-zoom))+new Vector2(2.4f*twist,twist*1.46f);
        }
        // 같은 구도를 유지한 채 손가락 관절만 바뀌는 셀을 접촉음에 맞춘다.
        internal static string AnswerPlate(float t,bool grip,bool still)
        {
            if(still)return grip?"predClutch":"predTapping";
            t-=.69f;
            bool set=grip?t>=.26f:t>=.84f || t>=.247f && t<.39f || t>=.535f && t<.686f;
            return set?grip?"predClutch":"predTapping":"predBrace";
        }
        // 먼저 손목을 붙든다. 잡아당기는 동작 한가운데서 멀리 있는 두 사람으로 자른다.
        internal const float Meet=.593f,Rescue=.692f,Drag=1.189f,Reveal=1.463f;
        internal static string JoinArms(float t)=>t<Meet?"predUnjoined":t<Rescue?"predClasping":"predSaveGrip";
        internal static string EntrancePlate(string shot,float t,bool grip,bool still)=>shot switch{
            "predChain" when !still && t<.54f=>"predUnclosed",
            "predFingerFree" when !still && t<.39f=>"predChain",
            "predReopen" when !still && t<.61f=>t<.13f?"predFingerFree":"predChain",
            "predLoseSteel" when !still=>t<.42f?"predGripSteel":t<.94f?"predReachSteel":"predDropped",
            "predSpill" when !still && t<Reveal=>"predFall",
            "predPin" when !still && t<Spasm=>t<Flash?"predDrawnEdge":"predDryPalm",
            "predCompass" when still || t>=.384f=>"predCompassDown",
            "predFree" when !still && t<Pull=>"predSpasm",
            "predPin"=>"predSpasm",
            "predAnswer"=>AnswerPlate(t,grip,still),
            "predFold" when !still && t<LastPress=>t<FirstPress?"predHands":"predFoldStart",
            _=>StoryHands.Plate(shot)
        };
        internal const float Flex=.264f,Tip=.382f,Open=.462f;
        internal static string Uncurl(float t)=>t<Flex?"predUncurl":t<Tip?"predHooked":t<Open?"predExtended":"predPinky";
        internal const float Rebound=1.024f;
        internal static float RaiseBlade(float t)=>Up(t,.063f,.704f)*(1-Up(t,.849f,Rebound));
        // 검을 내리려는데 첫 한 번 뒤로 오른손이 더 빨라진다. 여섯 번째 뒤에야 잠깐 멈춘다.
        // 든 높이와 찍는 곳이 달라도 손과 칼끝, 파편과 소리는 같은 시각에 닿는다.
        internal readonly struct Blow
        {
            internal readonly float at,rise,fall,force,arc,turn;
            internal readonly Vector2 point;
            internal Blow(float at,float rise,float fall,float force,float arc,float turn,float x,float y)
            {
                this.at=at;this.rise=rise;this.fall=fall;this.force=force;this.arc=arc;this.turn=turn;
                point=new Vector2(x,y);
            }
        }
        internal static readonly Blow[] Blows={
            new Blow(.538f,    .97f,.146f, .87f,126, 1,706,864),
            new Blow(1.024f,   .84f,.131f, .78f, 81,-6,758,895),
            new Blow(RootOpens,.72f,.117f,1.07f,112, 4,647,816),
            new Blow(1.736f,   .63f,.103f, .69f, 69,-5,711,858),
            new Blow(2.004f,   .55f,.092f, .84f, 96, 3,686,842),
            new Blow(2.224f,   .46f,.083f, .76f, 42,-3,737,884),
            new Blow(LastBlow,1.06f,.146f,1.18f,142, 3,726,882)
        };
        static void Frenzy(float t,out Vector2 tip,out float angle)
        {
            var origin=new Vector2(726,882);
            float last=0,twist=0;
            for(int i=0;i<Blows.Length;i++){
                var b=Blows[i];
                float time=t-b.at;
                if(time<0){
                    float take=i==0?.04f:last+(i==Blows.Length-1?.283f:.054f);
                    float top=b.at-b.fall;
                    float lift=Up(t,take,top-.02f);
                    float fall=Clamp01((t-top)/b.fall);
                    // 뿌리에서 칼을 뽑을 때는 손목이 먼저 젖고, 떨어질 때는 끝까지 가속한다.
                    float wind=b.rise*lift*(1-fall*fall);
                    float rotate=Up(t,take-.012f,top-.038f);
                    float follow=b.rise*rotate*(1-Pow(fall,1.73f));
                    tip=Vector2.Lerp(origin,b.point,lift)+new Vector2(187*wind-b.arc*Sin(PI*wind),-550*wind);
                    angle=18+39*follow+Lerp(twist,b.turn,rotate)+2.1f*Sin(PI*wind);
                    return;
                }
                if(time<.054f || i==Blows.Length-1){
                    float drive=b.force*Sin(PI*Clamp01(time/.054f));
                    float ring=i==Blows.Length-1?Exp(-time*13)*Sin(time*74):0;
                    tip=b.point+new Vector2(-6*drive,22*drive-6*ring);
                    angle=18+b.turn*(1-Up(time,.044f,.24f))-.94f*drive+1.5f*ring;
                    return;
                }
                last=b.at;origin=b.point;twist=b.turn;
            }
            tip=origin;angle=18;
        }
        // 껍질이 비스듬히 갈라진 부분을 기준으로 칼날이 잠긴 길이를 구한다.
        internal static float CrossBark(Vector2 v)=>v.y-.66f*v.x;
        internal static float RootDepth(Vector2 tip)=>Max(0,CrossBark(tip-new Vector2(726,806)));
        internal static float HiddenSteel(Vector2 tip,Vector2 axis)=>RootDepth(tip)/Max(.4f,-CrossBark(axis));
        internal static Vector2 Steel(float tilt)=>new Vector2(Cos((tilt-43)*Deg2Rad),Sin((tilt-43)*Deg2Rad));
        internal static Vector2 BitePoint(Vector2 tip,float angle)
        {
            var axis=Steel(angle);
            return tip+axis*HiddenSteel(tip,axis);
        }

        internal static void CutPose(string key,float t,out Vector2 tip,out float angle)
        {
            if(key=="predChop"){Frenzy(t,out tip,out angle);return;}
            bool split=key=="predSplit";
            float wind=split?Up(t,.03f,.358f)*(1-Up(t,.398f,Split)):0;
            float shock=Lurch(key,t);
            float recoil=split?Hit(t,Split+.105f,.082f):0;
            float finger=key is "predPinky" or "predUncurl" or "predHooked" or "predExtended"?
                Hit(t,Tip,.094f)-.39f*Hit(t,Open+.101f,.086f):0;
            // 팔은 빼려 하지만 검 쥔 손이 다시 누른다. 이어지는 떨림은 칼끝을 중심으로 돈다.
            bool resisting=key=="predStrain";
            if(resisting)wind=.303f*RaiseBlade(t)+.013f*Hit(t,Rebound+.119f,.054f);
            float torque=0;
            if(resisting){
                float squeeze=Up(t,.25f,.73f)*(1-Up(t,.83f,1.27f));
                float struggle=Hit(t,1.9f,.27f)+.79f*Hit(t,3.15f,.32f)+.65f*Hit(t,5.32f,.27f);
                torque=-5.41f*wind+1.28f*struggle+(squeeze+.45f*struggle)*(.69f*Sin(t*54)+.3f*Sin(t*83));
            }
            float s=Clamp01(wind);
            float arc=Sin(PI*s);
            float x=726+184*s-131*arc+8*shock+4*recoil;
            float y=882-556*s+27*shock-27*recoil-4*finger;
            angle=18+torque+40*s+2.7f*arc+finger*1.44f-1.5f*shock+1.94f*recoil;
            tip=new Vector2(x,y);
        }

        // 가시와 왼손이 맞물리는 지점. 당겨지는 소매 때문에 한 번 빗나갔다가 두 번째에 빠진다.
        // 손등 솔기의 접점을 기준으로 손, 칼, 핏줄기를 함께 움직인다.
        internal readonly struct WhiteKnuckles
        {
            internal readonly Vector2 seam;
            internal readonly float angle,weight,pressure,recoil,peel;
            internal WhiteKnuckles(float t,bool wet,float hold,bool still)
            {
                float heft=still || wet?1:Up(t,.074f,.662f);
                recoil=still || !wet?0:Hit(t,.291f,.12f);
                peel=wet?Up(t,.33f,.938f):0;
                pressure=wet?1-Up(t,.221f,.501f):Up(hold,.07f,.91f);
                weight=heft;
                float fatigue=still?0:(.64f+.46f*pressure)*(Sin(31*t)+.588f*Cos(53*t));
                float inhale=still?0:Sin(3.14f*t)*9.2f+Cos(6.48f*t)*2;
                angle=2.18f+fatigue*.305f-2.14f*pressure-6.2f*(1-heft)+1.23f*recoil;
                seam=new Vector2(1037+26*pressure-18*recoil+1.96f*fatigue,
                    471+568*(1-heft)+49*pressure+4*fatigue+inhale-21*recoil);
            }
        }

        internal const float Peel=.351f, SlipFree=1.033f, OnRoad=.441f, TakeStrap=.82f, LowerSteel=1.18f;
        // 시점은 가방 바닥의 중심을 따라간다. 어깨끈 끝과 가방은 내려놓거나 들어도 떨어지지 않는다.
        internal readonly struct RoadBag
        {
            public readonly Vector2 foot;
            public readonly float scale,squash,bank,pick,exit,ground;
            public readonly Vector2 hand;
            public RoadBag(float time,bool sling,bool blade)
            {
                float t=Max(0,time);
                float fall=blade?0:1-Pow(Clamp01(t/OnRoad),1.88f);
                float hit=blade?0:Hit(t,OnRoad+.039f,.048f);
                float rebound=blade?0:Hit(t,.557f,.074f);
                float bounce=blade?0:Hit(t,.682f,.057f);
                float swing=sling?Up(t,.716f,1.2f):0;
                pick=sling?Up(t,1.044f,1.72f):0;
                exit=sling?Up(t,1.391f,2.18f):0;
                ground=(1-fall)*(1-Up(pick,.04f,.47f));
                float reach=sling?Up(t,.12f,.886f):0;
                float behind=blade && !sling?1-Up(t,.01f,.58f):0;
                float stretch=sling?Hit(t,.97f,.098f):0;
                scale=1.36f+.28f*fall+.075f*behind+.11f*swing+.72f*pick+1.12f*exit;
                squash=.085f*hit-.018f*rebound+.012f*bounce-.027f*stretch;
                bank=6.4f*fall-.94f*hit+.84f*rebound-.28f*bounce-2.6f*swing-14.7f*pick+36*exit;
                foot=new Vector2(510-96*fall+17*rebound+26*behind+62*swing-326*pick-1390*exit,
                    764-361*fall-21*rebound+5*bounce+18*behind+43*swing-213*pick-226*exit);
                hand=new Vector2(138+599*reach+36*swing-158*pick-883*exit,
                    1454-560*reach-125*swing-383*pick-265*exit);
            }
            // 480 × 347 가방 일러스트 안의 좌표
            public Vector2 Loop(float x,float y)
            {
                var d=new Vector2((x-240)*scale*(1+.29f*squash),(y-347)*scale*(1-squash));
                float a=-bank*Deg2Rad;
                return foot+new Vector2(Cos(a)*d.x-Sin(a)*d.y,Sin(a)*d.x+Cos(a)*d.y);
            }
        }
        internal const float FirstTug=.504f,SecondTug=.828f,Extract=1.096f;
        internal static Vector2 Splinter=>new Vector2(902,329);
        internal static float TugZoom(float t)=>.013f*Hit(t,FirstTug,.087f)+.017f*Hit(t,SecondTug,.073f);
        internal static float PullStrength(float t)=>.8f*Hit(t,FirstTug,.086f)+Hit(t,SecondTug,.093f);
        internal static Vector2 CaughtRight(float t,out float turn)
        {
            float tug=PullStrength(t-.026f);
            float back=.64f*Hit(t,.661f,.054f)+.41f*Hit(t,.973f,.071f);
            float pain=Hit(t,1.202f,.068f)+.31f*Hit(t,1.416f,.097f);
            turn=-3.4f*tug+1.32f*back+1.99f*pain;
            return Splinter+new Vector2(-87*tug+27*back+26*pain,92*tug-22*back-21*pain);
        }
        internal static Vector2 PullThorn(float t,out float turn)
        {
            float reach=Up(t,.04f,.451f),back=Hit(t,.617f,.071f);
            float release=Up(t,1.034f,1.216f),look=Up(t,1.214f,1.523f),exit=Up(t,1.669f,2.245f);
            float flick=Hit(t,1.205f,.079f);
            turn=3-6*reach+8*back+3*release+7*flick-9*look-12*exit;
            var away=new Vector2(-570+60*Sin(reach*PI),343-222*Sin(reach*PI))*(1-reach);
            var aim=CaughtRight(t-.035f,out _);
            return aim+new Vector2(-62,-39)+away+new Vector2(-64*back-286*release+73*look-468*exit,
                -21*back-113*release+192*look-33*flick+742*exit);
        }
        internal static float Knock(float t)=>Hit(t,.28f,.081f)+Hit(t,.57f,.073f)+Hit(t,.86f,.071f);
        static float Chop(float t)
        {
            float bump=0;
            foreach(var b in Blows){
                float dt=t-b.at;
                if(dt>=-.012f && dt<.17f)bump+=b.force*Hit(dt,.029f,.046f);
            }
            return bump;
        }
        internal static float Lurch(string s,float t)=>s switch{
            "predDriveEye"=>Inside(t),"predFinishEye"=>t>=Silence?0:Hit(t,Thrust+.027f,.068f),
            "predBreakNib"=>Hit(t,.544f,.068f),"predBraceBlade"=>Hit(t,.26f,.09f),
            "predBurst"=>Hit(t,.488f,.089f),
            "predChop"=>Chop(t),"predStrain"=>.63f*Hit(t,Rebound,.048f),"predSplit"=>Hit(t,Split,.093f),
            "predPin"=>Hit(t,Pin,.065f),"predLock"=>Hit(t,.23f,.066f),
            "predGuard"=>Hit(t,.24f,.09f),"predMute"=>Hit(t,.155f,.078f),
            "predBlot"=>Hit(t,.23f,.073f),"predRip"=>Hit(t,Tear,.09f),
            "predCrush"=>Hit(t,.22f,.07f)+.66f*Hit(t,.59f,.043f),
            "predFall"=>Hit(t,.172f,.08f)+.41f*Hit(t,.39f,.07f),_=>0
        };
    }
}
