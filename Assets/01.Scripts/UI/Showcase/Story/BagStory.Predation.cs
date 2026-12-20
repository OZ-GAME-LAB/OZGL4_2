using System.Collections.Generic;
using static GameLab.UI.BagFeeling;

namespace GameLab.UI
{
    internal sealed partial class BagStory
    {
        // 손을 맡긴 뒤에는 어느 길을 고르든 같은 사건을 겪는다. 9층을 지나쳐도 장부에서 유품을 알아보게 한다.
        internal bool BeforeTravel(int floor)=>floor is 1 or 3 or 5 or 6 or 8 or 10 or 11 or 12 or 13 ||
            floor==14 && (Hunt || Final=="bread");
        internal bool ResistedSword {get;private set;}
        internal const string ReceiptText="유품만 도착";
        internal bool ResistedPen {get;private set;}
        // 한 번 버티면 검에 닿는다. 두 번 모두 버텨야 쥔 손을 지킬 수 있다.
        internal bool CanResist=>ResistedSword && ResistedPen;
        bool ReachesSword=>ResistedSword || ResistedPen;
        internal bool Survived {get;private set;}

        IEnumerable<Beat> Thorn()
        {
            yield return Note("뿌리가 축 늘어진다.","predRoot").Touch(Interaction.Lower);
            yield return Say("나","……야.","predChop").After(2.26f);
            yield return Say("나","죽었잖아. 이제 검 놔.","predStrain");
            yield return Say("가방","어디 아파?","predStrain").Feel(Listen);
            yield return Say("나","손에…… 가시가 박혔어.","predStrain");
            yield return Say("가방","어느 손가락?","predStrain");
            yield return Say("나","새끼손가락.","predStrain");
            yield return Say("가방","아. 그럼 여기만.","predPinky").With(Gesture.Uncurl);
            yield return Say("나","아니, 손을 다 펴……","predPinky");
            yield return Say("나","놓으라고!","predSplit").After(.66f);
        }

        IEnumerable<Beat> OtherAnswer()
        {
            yield return Note("다리를 건너고 나서야 검을 놓을 수 있었다.");
            yield return Note("가시 끝이 장갑 밖으로 조금 나와 있다.","predThorn").Touch(Interaction.Pluck);
            yield return Note("가시를 빼는 사이, 끈이 소매를 두 번 당긴다.","predPluck").After(1.43f);
            yield return Note(Gripped?"오른손이 끈을 길게 움켜쥔다.":"툭, 툭, 툭.",Gripped?"predHold":"predKnock")
                .With(Gesture.ForcedGrip).After(.68f);
            yield return Me("……내가 대답했어?");
            yield return Bag("아니. 내가 했어.",Listen);
            yield return Bag("검을 놔도 네 손이 내 말을 듣는지 봤어.",Watch);
            yield return Me("다시 해 봐. 이번엔 내가 막을게.");
            yield return Note("소매가 두 번 당겨진다.").With(Gesture.SleeveSound);
            yield return Note(Gripped?"오른손이 또 끈을 향해 뻗는다.":"검지가 다시 들린다.",Gripped?"predReachStrap":"predLift")
                .Touch(Interaction.BraceWrist);
            yield return Note("왼손으로 오른쪽 손목을 무릎에 눌러 둔다.","predBrace").With(Gesture.Hold);
            yield return Say("나","이제 하지 마.","predBrace");
            yield return Say("가방","응.","predBrace").Feel(Listen);
            yield return Note("끈이 돌바닥에 떨어져 있다.","predBrace").After(.53f);
            yield return Note(Gripped?"오른손이 바짓단을 한 번 길게 움켜쥔다.":"내 무릎 위로 세 번. 툭, 툭, 툭.","predAnswer")
                .With(Gesture.LastTap).After(1.58f);
            yield return Say("나","잠깐만. 너 좀 떨어져 있어 봐.","predShift").Touch(Interaction.BuckleEdge);
            yield return Say("가방","아!","predLever").Feel(Flinch).After(.53f);
            yield return Say("나","어…… 손이 펴져.","predLever");
            yield return Say("가방","버클 좀 놔. 거기 아파.","predLever");
            yield return Say("나","……난 놨어. 너도 놔.","predSlam").After(.42f);
        }

        IEnumerable<Beat> CompassBack()
        {
            yield return Note("오른손이 허리춤에서 나침반을 꺼낸다.","predDial");
            yield return Say("나","왜? 길 잃었어?","predDial");
            yield return Say("가방","아니. 뒤집어 봐.","predDial").Feel(Listen);
            yield return Note("오른손이 나침반을 뒤집더니 내 소매에 뒷면을 문지른다.","predSmudge");
            yield return Say("나","바늘은 앞에 있잖아.","predSmudge");
            yield return Say("가방","네 이름. 끝에 한 글자가 안 보여.","predSmudge").Feel(Stitch);
            yield return Say("나","너 내 이름 알잖아.","predEngraving").After(.56f);
            yield return Bag("나는 알지.",Watch).Pause(.48f);
        }

        string TellName()
        {
            char last=Name[Name.Length-1];
            if(last<'가' || last>'힣')return "……"+Name+".";
            return "……"+Name+((last-'가')%28==0?"요.":"이요.");
        }

        IEnumerable<Beat> InTheRain()
        {
            yield return Say("나","거기 누구 있어요?","stranded");
            yield return Say("수색대원","여기요! 발을 헛디뎌서……","stranded");
            yield return Bag("저기. 무너진 담 옆이야.",Listen);
            yield return Say("나","들려요. 금방 갈게요.","stranded").Touch(Interaction.OfferHand);
            yield return Say("나","제 손 잡으세요.","predOfferHelp");
            yield return Say("수색대원","잠깐만요. 검부터 좀 내려놔 주세요.","predOfferHelp");
            yield return Say("나","……손이 안 펴져요.","predHilt");
            yield return Say("수색대원","이 끈, 대장님도 손목에 감고 계셨는데……","predTouch");
            yield return Say("수색대원","같이 내려가요. 손이 이렇게 부었는데.","predTouch");
            yield return Say("나","네. 이 끈 좀 풀어 주실래요?","predTouch");
            yield return Say("수색대원","여기서 이걸 빼면……","predCatch").With(Gesture.MetalSnap);
            yield return Say("수색대원","아악! 빼요! 빨리!","predPin").With(Cue.Scratch).After(.69f);
            yield return Say("나","빼려는데 손이 자꾸……","predPin").With(Gesture.Squeeze);
            yield return Say("수색대원","돌리지 마요! 제발, 그냥 똑바로……","predPin");
            yield return Say("나","야! 내 손 놔!","predPin");
            yield return Say("가방","힘 빼. 내가 뺄게.","predPin","왼손으로 오른쪽 손목을 잡아당긴다.","칼이 더 비틀릴까 봐 힘을 뺀다.").Feel(Listen);
            ResistedSword=Answer==0;
            if(ResistedSword){
                yield return Note("칼끝이 자꾸 돌아간다.","predBraceBlade").After(.44f);
                yield return Say("수색대원","아악!","predBraceBlade");
                yield return Say("가방","너까지 힘주면 안 빠져.","predBraceBlade");
                yield return Note("손목을 잡은 채 일어선다. 이번엔 칼날이 곧게 빠진다.","predFree").With(Gesture.Drag);
            }else{
                yield return Say("가방","눈 감아.","predPin");
                yield return Note("눈을 감기도 전에 칼날이 쑥 빠진다.","predFree").With(Gesture.Drag);
            }
            yield return Say("수색대원","……칼집에 넣어요. 제가 보는 데서요.").With(Gesture.HandClose);
            yield return Note("천을 들고 다가가자 대원이 다친 손을 가슴에 붙인다.");
            yield return Say("수색대원","그 손 치워요!","predCare").After(.49f);
            yield return Say("수색대원","……천만 줘요. 제가 묶을게요.","predCare");
            yield return Say("수색대원","다리 건너면…… 어느 쪽으로 가요?","predWound").After(.81f);
            yield return Me("이거 가져가세요. 혹시 길 잃으시면……");
            yield return Note("나침반 뚜껑이 내 손안에서 딱 닫힌다.","predCompass").With(Gesture.CompassClicks).After(.43f);
            yield return Say("가방","그건 안 돼.","predCompass").Feel(Watch);
            yield return Bag("다리 건너서 왼쪽이야! 물 따라 내려가!",Listen);
            yield return Say("수색대원","성함이 어떻게 돼요? 수색대에 알릴게요.","predBank").After(.56f);
            yield return Say("나",TellName(),"predBank");
            yield return Say("가방","너 손에서 피 나.","predIntoRain").Feel(Worried).After(1.28f);
            yield return Say("나","내 피 아니야.","predIntoRain");
            yield return Say("가방","……아. 다행이다.","predIntoRain").Feel(Relieved).After(.51f);
        }

        IEnumerable<Beat> OneStep()
        {
            yield return Say("나","끈 풀려고 했다고 그 사람 손을 찔러?","predKnot").Touch(Interaction.Unwrap);
            yield return Say("가방","끈? 내가 풀어 줄게.","predUntie").Feel(Listen).After(.34f);
            yield return Me("나 저 사람 따라 내려갈 거야.");
            yield return Bag("응. 발밑 조심해.",Listen).Touch(Interaction.Retreat);
            yield return Note("내 검이 턱 밑에 닿는다.","predGuard").With(Cue.Seize).After(.55f);
            yield return Note("침을 삼키자 칼날을 타고 피가 한 줄 흐른다.","predGuard").With(Gesture.BloodDrop);
            yield return Say("가방","뒤로 한 발.","predGuard");
            yield return Note("발뒤꿈치에 가방이 닿는다.","predYield").With(Gesture.Uncurl);
            yield return Say("나","……멜게. 칼부터 내려.","predYield");
            yield return Bag("먼저 메.",Watch).Touch(Interaction.Sling);
            yield return Say("가방","잠깐. 옷깃 꼈어.","predShoulder").After(1.74f);
        }

        IEnumerable<Beat> Names()
        {
            yield return Me("수색대장. 오른손 장갑 한 짝.");
            yield return Me("여기 적힌 짐을 네가 다 마을에 갖다줬어?");
            yield return Bag("응.",Watch);
            yield return Me("사람들은 어디 두고?");
            yield return Bag("거기 좀 잡아 봐.",Listen);
            yield return Me("뭐?");
            yield return Bag("종이. 자꾸 밀리잖아.",Stitch);
            yield return Note("종이 귀퉁이를 누르자 펜 소리가 멎는다.","predBook").With(Gesture.StartName).After(2.15f);
            yield return Say("나","……내 이름이 왜 여기 있어?","predBook");
            yield return Note("펜을 쥔 건 내 오른손이다.","predBook");
            yield return Say("나","손 놔.","predBook");
            yield return Say("가방","네가 맡겼잖아.","predBook");
            yield return Note("펜이 다음 칸으로 넘어간다.","predNib","왼손으로 오른쪽 손목을 짓누른다.","뭘 쓰는지 지켜본다.").After(.49f);
            ResistedPen=Answer==0;
            if(ResistedPen){
                yield return Note(ResistedSword?"그때처럼 오른쪽 손목을 잡는다. 이번엔 탁자에 내리누른다.":
                    "왼손으로 펜을 쥔 손목을 탁자에 내리누른다.","predBreakNib").After(.35f);
                yield return Note("펜촉이 부러진다. 손목 밑에서 종이가 구겨진다.","predBreakNib");
                yield return Say("가방",ResistedSword?"……또 그 손이네.":"……봐. 부러졌잖아.","predBreakNib");
            }else{
                yield return Say("나","……"+ReceiptText+".","predItem").After(1.6f);
            }
            yield return Note("오른손이 내 이름 밑에 나침반을 내려놓는다.",ResistedPen?"predMark":"predReceipt").With(Gesture.CompassClicks);
            yield return Me("……내 유품이 이거야?");
            yield return Me("그래서 그 사람한테 못 주게 했어?");
            yield return Say("가방","응. 누가 봐도 네 거잖아.",ResistedPen?"predMark":"predReceipt").Feel(Watch).After(.24f);
        }

        IEnumerable<Beat> NoWayBack()
        {
            yield return Note("버클이 먼저 잠긴다.").With(Gesture.HandClose);
            yield return Me("내 손으로 풀게.");
            yield return Bag("네 손?",Watch).Pause(.32f);
            yield return Note("오른손이 검을 뽑아 돌문 너머를 가리킨다.").With(Gesture.DrawSword);
            yield return Me("장부에 있던 사람들, 어디 있어?");
            yield return Bag("여기.",Listen);
            yield return Note("지퍼 틈으로 장갑 낀 손이 비친다.","predPocket").With(Gesture.HideThread);
            yield return Note("그 뒤로 또 한 사람, 또 한 사람. 전부 손을 뻗고 있다.","predPocket");
            yield return Say("나","……저 사람들 살아 있어?","predStillBlood").After(.64f);
            yield return Say("가방","응. 저 핏방울 봐. 아직도 안 떨어졌어.","predStillBlood").After(.31f);
            yield return Bag("안주머니를 닫으면 안에선 시간이 멎거든.",Listen);
            yield return Me("열어. 저 손부터 잡게.");
            yield return Note("지퍼에 손을 대자 칼등이 왼쪽 손목을 후려친다.").With(Gesture.Brake);
            yield return Bag("네가 들어갈 때 열어 줄게.",Watch);
            yield return Me("……내 나침반 보고 또 누가 찾아오게?");
            yield return Bag("네가 흑룡을 못 잡으면 그래야지.",Listen);
            yield return Me("잡으면?");
            yield return Bag("네가 마지막이야.",Watch).Pause(.36f);
            yield return Me("우릴 다 어디로 데려가는데?");
            yield return Bag("주인한테.",Listen);
            yield return Me("……주인은 어디 있는데?");
            yield return Say("가방","무덤에.","predMaster").After(.76f);
            yield return Say("가방","주인이 그랬어. 강한 사람들 영혼을 모아 오면 자기가 다시 살 수 있대.","predKnots").After(.42f);
            yield return Me("검은 네가 휘두르잖아.");
            yield return Bag("나 혼자선 그거 못 들어.",Listen);
            yield return Me("지금도 들고 있잖아.");
            yield return Bag("응. 네 팔로.",Watch);
            yield return Note("왼손을 뻗자 오른손이 왼쪽 손목을 움켜쥔다.","predLock").With(Cue.Seize);
            Final="hunger";
            yield return Change("이쪽 손도 줘.","손잡이에서 풀려 나온 쇠사슬이 두 손목을 감는다.",Threat,true);
            yield return Note("왼손도 저절로 주먹을 쥔다.","predChain").With(Gesture.Squeeze);
            if(CanResist){
                yield return Note("손바닥에 파고들던 검지가 조금씩 펴진다.","predFingerFree").After(.66f);
                yield return Say("가방","……어?","predFingerFree");
                yield return Note("다시 꽉 쥔다. 이번엔 내가 먼저 편다.","predReopen").After(.86f);
                yield return Say("가방","가만히 좀 있어.","predReopen");
            }
            yield return Me("……난 안 가.");
            yield return Note("오른팔이 등 뒤로 꺾인다. 한 발 내딛자 어깨가 풀린다.","predStumble").With(Gesture.Drag).With(Cue.Scratch);
            yield return Note("팔이 또 꺾인다. 이번엔 아프기도 전에 발이 나갔다.","predStep").With(Gesture.Drag);
        }

        IEnumerable<Beat> Quiet()
        {
            yield return Note("손목의 쇠사슬이 풀린다. 소매에 감긴 끈도 돌 위로 떨어진다.","predLay").With(Gesture.Uncurl);
            yield return Note("나무 사이로 불빛 둘이 올라온다.","predTrail").With(Gesture.FollowLight);
            yield return Say("수색대",Name+" 씨! 다친 대원한테 얘기 들었어요!","predTrail");
            yield return Say("수색대","들리면 대답해요!","predTrail").Touch(Interaction.CallOut);
            yield return Say("나","여……!","predMute").With(Gesture.CutOff).With(Cue.Scratch);
            yield return Note("가죽 맛이 난다. 내 오른손이 입을 틀어막고 있다.","predMute");
            yield return Note("무릎 옆에 돌멩이가 있다.","predWeak").Touch(Interaction.Pebble);
            if(CanResist){
                yield return Note("딱 한 번 소리가 났다.","predRap").After(.71f);
                yield return Say("수색대","쉿. 방금 저쪽에서……","predRap");
            }else{
                yield return Note("손톱이 손바닥을 파고든다.","predClamped").After(.89f);
            }
            yield return Note("입을 막았던 손이 칼자루로 내려간다.","predTrail").With(Gesture.Uncurl);
            yield return Note("엄지가 칼집의 걸쇠를 민다.","predTrail").With(Gesture.MetalSnap);
            yield return Say("수색대","거기 누구 있어요?","predBlade").With(Gesture.DrawSword);
            yield return Say("나","칼 들고 있어요! 오지 마세요!","predBlade");
            yield return Note("한 명은 뛰어 내려간다. 다른 한 명은 나무 뒤에서 등불을 끈다.","predLights").With(Gesture.FollowLight);
            yield return Note("숲이 캄캄해지고 나서야 검이 칼집으로 들어간다.","predLights").With(Gesture.HandClose);
            yield return Say("가방","이젠 불러도 돼.","predLights").After(.57f);
        }

        IEnumerable<Beat> AtTheClasp()
        {
            yield return Note("어깨를 틀어 칼끝을 가방 쪽으로 돌렸다.").With(Gesture.DrawSword);
            yield return Bag("검 내려놔. 두 손 다 비워야지.",Threat);
            yield return Me("네가 내 손부터 놔.");
            yield return Note("오른손이 펴진다. 검이 미끄러져 왼쪽 무릎 옆에 멎는다.","predDropSteel").After(.80f);
            yield return Note("지퍼에 손가락이 끼어 있다. 손끝에 핏방울이 맺힌 채다.","predHands");
            yield return Say("나","들려요? 제 손 잡으세요.","predHands").Touch(Interaction.LiftHand);
            yield return Say("가방","손가락 조심해.","predReachIn").After(.84f);
            yield return Note("잡아 주려던 손가락을 내가 거꾸로 꺾어 넣는다.","predFold").With(Gesture.Squeeze);
            yield return Say("가방","거기 끼면 아파.","predFold");
            yield return Note(CanResist?"팔을 잡아빼자 더 깊이 문다.":"팔을 잡아빼자 이빨이 팔꿈치 위에 다시 박힌다.","feast").With(Cue.Swallow).After(2.52f);
            yield return Say("나","빼 줘!","predHeld");
            yield return Say("가방","힘 빼. 내가 뺄게.","predHeld");
            yield return Note("왼손이 내 귀를 스친다.","predTurn").With(Gesture.Uncurl);
            if(CanResist){
                foreach(var b in LeftHand())yield return b;
                yield break;
            }
            if(ReachesSword){
                yield return Note("뒤통수로 올라가던 왼손이 멎는다.","predHesitate").After(.34f);
                yield return Note("왼손으로 칼자루를 꽉 쥔다.","predGripSteel").After(.45f);
                yield return Say("가방","손 펴.","predGripSteel");
                yield return Say("나","……싫어.","predGripSteel");
                yield return Note("손가락이 하나씩 풀린다. 칼자루가 미끄러진다.","predLoseSteel").After(.81f);
                yield return Note("손이 다시 올라온다.","predTurn").With(Gesture.Uncurl);
            }
            foreach(var b in Inside())yield return b;
        }

        IEnumerable<Beat> Inside()
        {
            yield return Say("나","손 떼. 떼라고!","predTurn");
            yield return Note("내 왼손이 뒤통수를 누른다.","predSink").With(Cue.Seize).After(.19f);
            yield return Say("가방","입 벌려 봐. 조금만 더.","predMaw").After(.62f);
            yield return Note("이 사이로 장갑 낀 손가락이 밀려든다. 방금 내가 꺾은 거다.","predMaw").With(Gesture.HandClose);
            yield return Note("나침반이 돌바닥에 떨어진다.","predTrace").With(Gesture.CompassClicks);
            yield return Note("뺨에 뜨거운 게 떨어진다. 그 손끝에 맺혀 있던 피다.","predGap").With(Gesture.BloodDrop);
            yield return Say("나","아…… 아……","predGap");
            yield return Note("움직이지 않는 내 손을 안감이 덮는다.","predSeal");
            yield return Note("아침 첫 종이 울린다. 빵집 앞 분실물 탁자에 내 나침반이 놓여 있다.","predReturn").With(Gesture.FarBell);
            yield return Say("수색대원","이거 어제 저한테 주려던 건데……","predIdentify");
            yield return Say("수색대원","그분은요?","predIdentify");
            yield return Say("가방","같이 왔어.","predWithdraw").After(.57f);
            yield return Say("가방","빵 하나만 줘.","predReturn").With(Gesture.Pay);
            yield return Say("마부","공동묘지 쪽으로 보낼 짐 더 없어요?","predReturn").After(.31f);
            yield return Note("마부가 등을 돌리자 오른쪽 끈이 바퀴 밑으로 기어든다.","again").After(.87f);
            yield return Say("마부","어디가 꼈어?","again");
            yield return Say("가방","……오른쪽.","again").After(.82f).Closing();
        }

        IEnumerable<Beat> LeftHand()
        {
            yield return Note("뒤통수를 누르려는 왼손을 겨우 멈췄다.","predHesitate").After(.34f);
            yield return Note("손목을 틀어 무릎 옆을 더듬는다. 손끝에 칼자루가 걸린다.","predReachSteel").After(.45f);
            yield return Say("가방","손 펴.","predReachSteel").Touch(Interaction.GripSword);
            yield return Note("손가락이 펴지려 할 때마다 더 세게 쥔다.","predGripSteel").After(.32f);
            yield return Say("가방","……뭐 해?","predGripSteel");
            yield return Say("나","놔.","predHeld");
            yield return Say("가방","잠깐. 팔 빼 줄게.","predHeld").With(Gesture.Uncurl);
            yield return Note("어금니가 팔꿈치 위에서 맞물린다.","predCrush").After(.37f);
            yield return Note("턱을 벌리려면 검을 놓아야 한다.","predRegrasp");
            yield return Note("칼자루를 더 세게 쥐고 몸을 뺀다. 뚝. 빈 소매만 따라온다.","predSever").After(.44f);
            yield return Note("왼손으로 검을 들어 올린다.","predDefy").After(.75f);
            yield return Say("가방","……야.","predDefy").Touch(Interaction.DriveSword);
            yield return Note("눈을 찌른다. 검을 빼고, 다시 찌른다.","predDriveEye").After(1.72f);
            yield return Note("칼자루를 끝까지 누른다. 이빨 부딪치는 소리가 멎는다.","predFinishEye").After(.79f);
            yield return Note("검을 뽑는다. 이빨 사이에 내 오른팔이 남아 있다.","predBlind").After(1.03f);
            yield return Note("가방 옆구리의 금실이 툭툭 끊어진다. 솔기가 벌어진다.","predBurst").After(.88f);
            yield return Note("오른팔로 바닥을 짚으려 했다.","predFall").After(.36f);
            yield return Note("얼굴부터 돌바닥에 부딪힌다.","predBlack").With(Gesture.CutOff).After(.41f);
            yield return Note("지퍼에 낀 손끝에서 핏방울이 떨어진다.","predFallingBead").With(Gesture.BloodDrop).After(.61f);
            yield return Note("금실이 끊어진 틈으로 사람들이 기어 나온다.","predSpill").After(1.88f);
            yield return Say("누군가","여기 사람 있어요!","predSpill");
            yield return Say("수색대장","숨 쉬어?","predCarry").After(.42f);
            yield return Say("누군가","……네!","predCarry");
            yield return Say("수색대장","거기 꽉 누르고 있어. 하나, 둘!","predCarry");
            yield return Note("사람들이 번갈아 들것을 메고 산을 내려갔다.","predDescent").After(.92f);
            Survived=true;
            yield return Note("며칠 뒤, 진료소에서 눈을 떴다.","predWard").After(.89f);
            yield return Note("오른손 새끼손가락이 따끔거린다. 아직 가시가 박혀 있는 것 같다.","predWard");
            yield return Note("가시를 뽑으려고 더듬다가 팔꿈치 위에 묶인 매듭을 만진다.","predWard");
            yield return Say("수색대원","일어나셨네요.","predCot");
            yield return Say("나","……다른 사람들은요?","predCot");
            yield return Say("수색대원","다 내려왔어요. 대장님도요.","predCot");
            yield return Say("나","그 손은……","predCot");
            yield return Say("수색대원","아, 이거요?","predBandage").After(.53f);
            yield return Say("수색대원","이 두 개가 여기서 더 안 펴져요.","predBandage");
            yield return Say("수색대원","돌아오신 분들 명부예요.","predSign");
            yield return Note("나침반 옆에 한 줄이 비어 있다.","predSign").Touch(Interaction.Register);
            yield return Note("왼손으로 쓴 첫 획이 길게 미끄러진다.","predFirst").With(Gesture.StartName);
            yield return Say("수색대원","제가 잡아 드릴까요?","predFirst");
            yield return Note("붕대 감은 손이 다가온다. 나도 모르게 왼손을 감춘다.","predFalter").With(Gesture.Drag);
            yield return Say("나","……종이만요.","predFalter");
            yield return Note("종소리가 그칠 때쯤 마지막 획을 긋는다.","predOwn").With(Gesture.FarBell).After(2.84f).Closing();
        }
    }
}
