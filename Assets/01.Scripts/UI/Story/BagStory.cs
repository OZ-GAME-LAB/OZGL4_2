using System;
using System.Collections.Generic;
using UnityEngine;
using static GameLab.UI.BagFeeling;

namespace GameLab.UI
{
    // 6층에 손을 맡길지 정한다. 12층의 대답은 그 즉시 말투를 바꾸고, 외형은 13층에 바뀐다.
    internal sealed partial class BagStory
    {
        [Serializable] sealed class Words { public string who="",text=""; }
        [Serializable] sealed class HeroLines
        {
            public string entrustHand,lookInside,wakeFriend,rescuePlan;
        }
        [Serializable] sealed class Script
        {
            public HeroLines female,male;
            public Words[] wheel,freed,camp,split,register;
        }
        readonly Script script=JsonUtility.FromJson<Script>(Resources.Load<TextAsset>("GameLab/Story/StoryLines").text);
        readonly HeroLines heroLines;

        internal BagStory() : this(StoryArt.Default) { }
        internal BagStory(StoryArt.Hero hero)=>heroLines=hero==StoryArt.Hero.Female?script.female:script.male;

        readonly HashSet<int> read=new();
        internal bool Read(int floor)=>read.Contains(floor);
        internal void Finish(int floor)=>read.Add(floor);
        internal int Answer,NextManaFight,ManaRemarks,NextPactFight,PactSpoken;
        internal string Name {get;private set;}="모험가";
        internal void Sign(string name){Name=string.IsNullOrWhiteSpace(name)?"모험가":name.Trim();}
        internal int Trust {get;private set;}
        internal bool Gripped {get;private set;}
        internal string Middle {get;private set;}
        internal string Final {get;private set;}
        internal string Dress=>Final??Middle;
        internal bool Hunt=>Middle=="hunger1";
        internal bool MouthSewn=>Final=="release";
        internal bool ToldAtBridge {get;private set;}
        internal string Voice=>Hunt?"hunger":Final=="release"?"release":"bread";
        internal string Tone(string bread,string release,string hunger)=>Voice switch{
            "hunger"=>hunger,"release"=>release,_=>bread};
        internal BagFeeling Mood(BagFeeling bread,BagFeeling release,BagFeeling hunger)=>
            Voice switch{"hunger"=>hunger,"release"=>release,_=>bread};
        internal string Discovery=>Hunt?"나침반 좀 꺼내 봐.":"잠깐. 저기서 비 좀 피하자.";
        internal string Ending=>Survived?"생환  ·  왼손":Final switch{"hunger"=>"포식  ·  첫 종이 울릴 때","release"=>"해방  ·  한 땀","bread"=>"우정  ·  빵 두 개",_=>""};
        internal int BattleLoan {get;private set;}
        internal int TakeLoan(bool finalBoss)
        {
            // 전투에서 받는 도움은 6층에서 약속한 뒤부터 적용한다.
            BattleLoan=Middle==null?0:Hunt?2:1;
            return BattleLoan;
        }
        bool waitAtGate;
        Interaction Reply=>Gripped?Interaction.Grip:Interaction.Knock;
        internal enum Cue { None, Echo, Scratch, Seize, Swallow, Door, Rain, Memory }
        internal enum Interaction { None, Wheel, Knock, Grip, TearStar, Letter, Book, Reach, Crust, Hem, PullBack, Star, TestLoop, Lower, Retreat, CallOut, BuckleEdge, Compass, Register, BraceWrist, LiftHand, Pebble, OfferHand, Pluck, PullScout, Unwrap, Sling, TestHand, OpenSide, GripSword, DriveSword, SewMouth }
        internal enum Gesture { None, Tug, Knock, Hold, Once, Coin, Pay, Echoes, Taste, Buckle, Glance, Nibble, HideThread, Unravel, DrawSword, Brake, Uncurl, LastTap, ForcedGrip, MetalSnap, HandClose, FollowLight, CompassClicks, Drag, BloodDrop, CutOff, FarBell, ThinAir, StartName, Squeeze, Slacken, OfferSleeve, EaseOff, StepBack, HandleOnly, ReachWrist, Rebuff, WristStill, Stow, WrapHandle, HoldEnd, GiveThread, KeepThread, LiftStitch, SetStitch, SleeveSound, FindLedger, TraceNames, CheckBlade, BrushWrist, DrawBack }
        internal sealed class Beat
        {
            public string who,text,art,detail;
            public string[] options;
            public bool change,confirm,bell,closing,register;
            public float silence;
            public Beat After(float seconds){silence=seconds;return this;}
            public Cue cue;
            public Gesture gesture;
            public Interaction action;
            public float hesitation;
            public BagFeeling feeling;
            public Beat Feel(BagFeeling value){feeling=value;return this;}
            public Beat Pause(float seconds){hesitation=seconds;return this;}
            public Beat Touch(Interaction value){action=value;return this;}
            public Beat Closing(){closing=true;return this;}
            public Beat With(Gesture signal){gesture=signal;return this;}
            public Beat With(Cue effect){cue=effect;return this;}
        }

        static Beat Say(string who,string text,string art=null,params string[] options)=>
            new Beat{who=who,text=text,art=art,options=options};
        static Beat Note(string text,string art=null,params string[] options)=>Say("",text,art,options);
        static Beat Bag(string words,BagFeeling feeling=BagFeeling.None)=>Say("가방",words).Feel(feeling);
        static Beat Me(string words)=>Say("나",words);
        static IEnumerable<Beat> Lines(Words[] lines,string art)
        {
            foreach(var line in lines)yield return Say(line.who,line.text,art);
        }
        static Beat Change(string words,string detail,BagFeeling mood,bool dark=false)
        {
            var b=Bag(words,mood);
            b.change=true;
            b.detail=detail;
            if(dark)b.cue=Cue.Seize;
            return b;
        }
        internal IEnumerable<Beat> Chapter(int floor)=>floor switch{
            1=>Wheel(),3=>Arch(),5=>Call(),6=>Shelter(),7=>Hunt?Thorn():CaughtThorn(),
            8=>Hunt?OtherAnswer():Bridge(),9=>ShelterFromRain(),
            10=>Rescue(),11=>Hunt?OneStep():WhiteCloth(),12=>Ledger(),13=>Knot(),14 when Hunt=>Quiet(),
            14 when Final=="bread"=>OnMyBack(),
            15=>Victory(),-7 or -15=>Fall(floor),_=>Array.Empty<Beat>()};

        IEnumerable<Beat> Wheel()
        {
            foreach(var b in Lines(script.wheel,"wheel"))yield return b;
            yield return Say("가방","……오른쪽.","wheel").Touch(Interaction.Wheel);
            foreach(var b in Lines(script.freed,"freed"))yield return b;
            yield return Bag("근데 너, 어디 가는데?",Listen);
            yield return Me("관측소. 거기서 돌아오지 못한 사람들이 있어.");
            yield return Bag("흑룡 있는 데? 너 혼자?",Watch);
            yield return Me("일단 가 봐야지.");
            yield return Bag("잘됐네. 나 길 알아. 메 봐.",Tease);
            var name=Note("수색대 명부에 내 이름을 남긴다.");
            name.register=true;
            yield return name;
            // 가방의 신호는 소리로, 내 답은 처음에 정한 조작으로 주고받는다.
            yield return Note("오른쪽 끈이 내 소매를 두 번 당긴다.").With(Gesture.SleeveSound);
            yield return Say("가방","위험하면 이렇게 두 번 당길게. 들었으면 어떻게 답할래?",null,"세 번 두드릴게.","끈을 한 번 길게 잡을게.");
            Gripped=Answer==1;
            yield return Bag(Gripped?"여기. 오른쪽 끈 한번 잡아 봐.":"그럼 여기에다 세 번.").Touch(Reply);
            yield return Me("이건 ‘금방 갈게’라는 뜻이야.");
            yield return Bag(Gripped?"벌써 왔잖아. ……조금만 더 잡고 있어 봐.":"알았어. 다음엔 좀 살살 쳐.",Warm);
        }

        IEnumerable<Beat> Arch()
        {
            yield return Note("돌문을 빠져나오다 왼손 장갑이 돌 틈에 걸렸다.","tornThumb");
            yield return Note("손을 빼자 엄지 쪽이 찢어졌다.","tornThumb");
            yield return Me("너 이쪽은 안전하다며.");
            yield return Bag("……장갑은 내가 기워 줄게.",Guilty).Pause(.35f);
            yield return Me("저기 뭐가 있었는지 알고 있었지?");
            yield return Bag("응. 넌 싸울 때마다 세지니까. 지름길도 맞고.",Guilty).Pause(.56f);
            yield return Say("가방","……화났어?",null,"다음엔 먼저 말해. 같이 정하자.","이겼으니 됐어. 뭐 나왔나 보자.").Feel(Plead);
            waitAtGate=Answer==0;
            if(waitAtGate){
                Trust++;
                yield return Bag("……그게 다야? 보통 이쯤에서 날 집어던지던데.",Startle);
                yield return Me("던지면 짐은 누가 들어.");
                yield return Bag("아. 그렇네.",Relieved);
            }else{
                yield return Bag("거 봐. 다음엔 더 좋은 거 있는 데로 가자.",Tease);
            }
        }

        IEnumerable<Beat> Call()
        {
            yield return Note("비에 젖은 수색대 명부를 펼쳐 말린다.");
            yield return Bag("이 사람들, 다 아는 사이야?",Listen);
            yield return Me("아니. 얼굴도 몰라.");
            yield return Bag("근데 왜 여기까지 와?",Watch);
            yield return Me("나도 여기서 길을 잃은 적이 있거든.");
            yield return Note("그날은 비가 왔다. 목이 다 쉬어서 소리도 안 나왔다.","found");
            yield return Say("나","사흘째 되던 밤에 누가 내 이름을 부르더라.","found");
            yield return Say("나","처음 듣는 목소리였어. 그 사람이 밤새 날 불렀어.","found");
            yield return Bag("대답은 했어?",Worried);
            yield return Me("돌멩이로 옆에 있던 바위를 두드렸어.");
            yield return Note("가방이 내 소매를 두 번 당긴다.").With(Gesture.SleeveSound).Touch(Reply);
            yield return Bag("다행이다.",Relieved).Pause(.5f);
            yield return Me("뭐가?");
            yield return Bag("……그 사람이 네 소릴 들어서.",Guilty);
        }

        IEnumerable<Beat> Shelter()
        {
            for(int i=0;i<script.camp.Length;i++){
                var line=script.camp[i];
                yield return Say(line.who,line.text,i==0?"campClasp":null);
            }
            yield return Note("빵을 꺼내는데 가방이 여전히 내 손을 빤히 쳐다본다.").Feel(Crumbs);
            yield return Me("이건 안 떨어뜨려.");
            yield return Bag("……손 보는 거 아닌데.",Crumbs).Pause(.38f);
            foreach(var b in Lines(script.split,"split"))yield return b;
            yield return Me("너 빵 처음 먹어 봐?");
            yield return Bag("응. 맨날 담아만 봤지.",Listen);
            yield return Me("그럼 여기. 제일 바삭한 데.").Touch(Interaction.Crust);
            yield return Say("나","거기까지만. 그다음은 내 손이야.","firstCrust").After(.18f);
            yield return Me("어때?").Feel(Taste).After(.64f);
            yield return Bag("……한 입만 더 줘.",Crumbs).Pause(.43f);
            yield return Me("내일 첫 종 울리면 갓 구운 거 사 줄게.");
            yield return Bag("……내일도?",Startle).Pause(.52f);
            yield return Me("왜? 싫어?");
            yield return Bag("두 개……",Crumbs);
            yield return Note("가방이 동전 하나를 툭 뱉는다.").With(Gesture.Coin);
            yield return Bag("내 몫이야. 모자라면…… 네가 좀 보태.",Tease);
            yield return Me("그럼 이건 내일 네가 직접 내.");
            yield return Note("동전을 앞주머니에 넣는데, 장갑 실밥이 지퍼에 걸린다.").With(Gesture.Stow);
            yield return Bag("왼손 줘 봐.",Listen);
            yield return Me("왜?");
            yield return Bag("여기. 아까보다 더 벌어졌잖아.",Worried);
            yield return Note("가방이 장갑의 찢어진 엄지 쪽을 깁는다. 두어 땀 뜨다 바늘이 멎는다.","mend").After(.36f);
            yield return Say("가방","전에 날 메고 다니던 사람도 여기 앉았었어. 그때 내가……",null,
                "응. 그때 네가 뭘 했는데?","쉬자. 장갑은 내일 마저 꿰매고.").Feel(Guilty);
            if(Answer==0){
                Trust++;
                yield return Bag("바느질 좀 가르쳐 달랬어.",Listen);
                yield return Me("잘 배웠어?");
            }else{
                yield return Bag("조금만. 여기까진 꿰매야 내일 안 쓸려.",Stitch);
            }
            yield return Note("바늘이 다시 움직인다. 마지막 한 땀만 유난히 삐뚤다.","crooked").After(.64f);
            yield return Bag("검 쥘 때 손 아프지?",Worried).Pause(.34f);
            yield return Me("응.");
            var pact=Say("가방","내가 잡아 줄까?",null,"넌 뒤를 봐 줘. 검은 내가 쥘게.",heroLines.entrustHand);
            pact.detail="이후 전투마다 뒤를 맡기면 보호막 +6, 손을 맡기면 첫 공격 +5.";
            yield return pact;
            bool hunt=Answer==1;
            if(hunt){
                var warn=Say("가방","내가 쥐고 있으면 네가 놓고 싶어도 못 놔. 그래도 돼?",null,
                    "응. 끝까지 맡길게.","잠깐. 그냥 내 등을 지켜 줘.").Feel(Watch);
                warn.confirm=true;
                warn.detail="손을 맡기면 이번 여정이 끝날 때까지 되돌릴 수 없다.";
                yield return warn;
                hunt=Answer==0;
            }
            if(hunt){
                yield return Note("끝까지 버티던 검지마저 접힌다.","wrist").With(Cue.Seize).After(1.34f);
                yield return Me("나 지금…… 손 펴려고 하는데.");
                Middle="hunger1";
                yield return Change("이러면 안 아프지?","내가 손을 펴려 할수록 끈이 더 깊이 파고든다.",Watch,true);
                yield return Bag("힘 빼. 내가 할게.",Listen).Pause(.35f);
            }else{
                yield return Bag("맨날 네 뒤통수만 보라는 거야?",Deflect);
                yield return Me("거기까진 내가 못 보거든.");
                yield return Me("빵 쌌던 천 좀 쓸게. 여기 다 해졌어.").With(Gesture.WrapHandle);
                yield return Bag("실 남았어. 끝은 내가 묶어 줄……",Stitch).With(Gesture.HoldEnd);
                yield return Me("봐. 내 장갑이랑 똑같이 삐뚤어졌어.").With(Gesture.HoldEnd);
                Middle="bread1";
                yield return Change("……난 일부러 삐뚤게 꿰맨 건데.","",Warm);
            }
        }

        IEnumerable<Beat> CaughtThorn()
        {
            yield return Note("트렌트가 쓰러졌다. 등을 돌렸다.","predRoots").After(.46f);
            yield return Note("툭, 툭.","vowThorn").With(Gesture.SleeveSound).After(.21f);
            yield return Note("소매가 당겨지자마자 몸을 숙였다. 가시가 귓가를 스쳤다.","vowDuck").After(.53f);
            yield return Say("가방","……잠깐만. 나 좀 내려 줘.","predRoots");
            yield return Note("손잡이에 감아 둔 천을 뚫고 가시가 박혔다.","backThorn").After(.43f);
            yield return Say("나","이게 언제 박혔어?","backThorn");
            yield return Say("가방","네가 돌아섰을 때. ……살살 빼 줘.","backThorn").Touch(Interaction.Pluck);
            yield return Bag("……아야.",Flinch).Pause(.19f);
            yield return Me("많이 아파?");
            yield return Bag("너는? 등은 괜찮아?",Worried);
            yield return Me("……응. 멀쩡해.");
            yield return Bag("다행이다.",Relieved).Pause(.39f);
        }

        IEnumerable<Beat> Bridge()
        {
            yield return Note("다리 끝에서 끈이 소매를 두 번 당겼다.").With(Gesture.SleeveSound).Touch(Reply);
            yield return Me("어디야? 뒤에 또 있어?").With(Gesture.CheckBlade);
            yield return Bag("……아니.",Deflect).Pause(.38f);
            yield return Me("두 번은 위험할 때라며.");
            yield return Bag("그냥. 불러도 대답해 주나 해서.",Plead).Pause(.61f);
            yield return Note("검을 거두고 소매를 조금 내려 줬다.").With(Gesture.Slacken);
            yield return Bag(Gripped?"야, 살살. 끈 늘어나겠다.":"……살살 치라니까.",Warm);
            yield return Bag("빵 쌌던 천, 좀 남았어?",Listen);
            yield return Me("손잡이에 더 감아 줄까?");
            yield return Bag("아니. 갈림길에 묶어 두자. 돌문 말고 다리 쪽에.",Worried);
            yield return Me("돌문 쪽이 지름길이라며.");
            yield return Bag("다들 너처럼 검을 잘 쓰진 않잖아.",Guilty).Pause(.46f);
            yield return Say("나","여기면 멀리서도 보이겠지?","waymark");
        }

        IEnumerable<Beat> ShelterFromRain()
        {
            if(Hunt){
                foreach(var b in CompassBack())yield return b;
                yield break;
            }
            yield return Note("처마 밑으로 들어가 비를 피했다.");
            yield return Bag("거기서 한 발만 왼쪽으로.",Listen);
            yield return Me("여기?");
            yield return Bag("응. 거긴 안 새.",Warm);
            yield return Note("정수리에 빗방울이 똑 떨어졌다.").Feel(Flinch).After(.42f);
            yield return Bag("이상하다. 그 대장이 다 고쳤댔는데.",Deflect);
            yield return Say("나","대장님?",null,"너, 수색대장이랑 여기 왔었어?","일단 너부터 안 젖게 하자.");
            if(Answer==0){
                Trust++;
                yield return Bag("……응. 그날도 비 왔어.",Guilty).Pause(.6f);
            }else{
                yield return Note("가방을 안쪽으로 옮겨 줬다.");
                yield return Bag("거긴 더 새.",Listen).Pause(.36f);
            }
        }

        IEnumerable<Beat> Rescue()
        {
            yield return Note("돌 부딪히는 소리가 난다. 두 번. 잠시 뒤에 또 두 번.","stranded").With(Gesture.Echoes);
            if(Hunt){
                foreach(var b in InTheRain())yield return b;
                yield break;
            }
            yield return Bag("저기, 돌무더기 옆. 누가 우릴 불러!",HearScout);
            yield return Say("수색대원","여기요! 발을 헛디뎌서…… 못 일어나겠어요.","stranded");
            yield return Say("나","들려요. 금방 갈게요.","stranded").After(.36f);
            yield return Say("가방","다친 발은 딛지 마. 내 끈 잡아!","aidGrip");
            yield return Say("나","하나, 둘……","aidGrip").Touch(Interaction.PullScout);
            yield return Say("수색대원","고맙습니다. 마을로 내려가려면 어느 쪽으로……","raise");
            yield return Say("가방","다리 끝에 흰 천 보이지? 그쪽으로 내려가.","raise");
            yield return Say("수색대원","잠깐, 그 목소리…… 대장님 짐 가져다준 가방 맞죠?").Feel(Recognized);
            yield return Note("아래쪽에서 대원을 부르는 소리가 들렸다. 가방은 입을 다물었다.").Feel(Guilty);
            yield return Me("……대장님은 어디 계셔?");
            yield return Bag("……잠깐만. 저 사람 내려가는 것까지만 보자.",WatchLamp);
        }

        IEnumerable<Beat> WhiteCloth()
        {
            yield return Say("수색대원","저기다. 저 흰 천.","scoutRoad").After(.52f);
            yield return Note("다리 건너편에서 등불이 한 번 크게 흔들렸다.","scoutRoad").After(.48f);
            yield return Bag("나, 아까 겁났어.",AdmitFear);
            yield return Me("널 알아봐서?").Feel(Hesitate);
            yield return Bag("아니. 돌 두드리는 소리가 멎을까 봐.",LostSound).Pause(.64f);
            yield return Bag("……저 위에 돌다리가 하나 더 있어. 거기 가면 얘기할게.",NextBridge);
        }

        IEnumerable<Beat> Ledger()
        {
            if(Hunt){
                yield return Note("짐마차 바퀴 밑에서 장부를 꺼낸다.\n표지에 수색대 인장이 찍혀 있다.").Touch(Interaction.Book);
                foreach(var b in Lines(script.register,"ledger"))yield return b;
                foreach(var b in Names())yield return b;
                yield break;
            }
            yield return Me("다 왔어. 아까 하려던 얘기가 뭐야?").With(Gesture.FindLedger);
            yield return Bag("……저 바퀴 밑에 있는 장부부터 봐.",Guilty).With(Gesture.FindLedger).Pause(.39f);
            yield return Note("장부를 꺼냈다. 표지에 수색대 인장이 찍혀 있었다.").Touch(Interaction.Book);
            foreach(var line in script.register){
                // 동행에서는 다음 대사에서 열쇠의 위치를 떠올린다.
                string text=line==script.register[1]?"유품을 가져온 건…… 눈이 하나고, 열쇠가 달린 가방.":line.text;
                yield return Say(line.who,text,"ledger");
            }
            yield return Me("……너 처음엔 오른쪽 끈에 열쇠 달고 있었지.");
            yield return Note("열쇠가 있던 자리에 작은 방울이 달려 있다.").Feel(Guilty);
            yield return Me(Read(10)?"대장님만이 아니었네. 이 사람들 짐도 다 네가 갖다줬어?":"이 사람들 짐, 전부 네가 가져왔어?");
            yield return Bag("……응.",Guilty).Pause(.54f);
            yield return Me("짐은 돌아왔는데 사람들은 왜 안 와?");
            yield return Say("가방","너 나 버릴 거야?",null,
                "화낼지도 몰라. 그래도 네 입으로 듣고 싶어.",
                "안 버려. 힘들면 나중에 얘기해.",
                heroLines.lookInside).Feel(Plead).Pause(.78f);
            int answer=Answer;
            ToldAtBridge=answer==0 && Trust>=2;
            if(answer==0 && !ToldAtBridge){
                yield return Bag("이거 말하고 나면……",Guilty);
                yield return Say("","가방이 입을 다문다. 오른쪽 끈이 손등을 스친다.",null,
                    Gripped?"약속대로 끈을 잡는다.":"약속대로 세 번 두드린다.","장부를 덮는다.").Touch(Reply);
                ToldAtBridge=Answer==0;
                if(ToldAtBridge)yield return Bag(Gripped?"……놓지 마. 다 말할 때까지.":"……세 번. 들었어.",Relieved);
            }
            if(ToldAtBridge){
                if(waitAtGate)yield return Bag("돌문 앞에서 그랬지. 다음엔 먼저 말하라고.",Guilty);
                yield return Bag("장부에 유품이라고 적혀 있지?",Guilty).Pause(.41f);
                yield return Me("응.");
                yield return Bag("그 사람들, 아직 살아 있어. 나 그거 알면서 짐만 갖다줬어.",Drained);
            }else{
                if(answer==2){
                    yield return Note("짐을 한쪽으로 밀고 안감을 들추려는데 지퍼가 닫혔다.").With(Gesture.HideThread);
                    yield return Bag("잠깐만. 내 얘기 좀 들어 봐.",Worried);
                }else{
                    yield return Bag("……여기 오면 말할 수 있을 줄 알았는데.",Guilty);
                    yield return Me("그럼 이것만 대답해 줘.");
                }
                yield return Me("그 사람들 살아 있어?");
                yield return Bag("응. 그 대장도, 여기 적힌 사람들도.",Worried);
            }
            yield return Me("왜 짐만 돌려보냈어?");
            yield return Bag("짐이 돌아가면, 누군가는 그 사람을 찾으러 온대.",Guilty);
            yield return Me("누가 그래?");
            yield return Bag("날 만든 사람.",Drained);
            yield return Me("……그래서 나한테 길을 안다고 했구나.");
            yield return Bag("응. 흑룡을 잡을 사람을 데려오랬어.",Guilty).Pause(.4f);
            yield return Note("장부에 적힌 이름들을 손끝으로 짚었다.","ledger").With(Gesture.TraceNames).After(.48f);
            yield return Say("나","……이 사람들, 지금 어디 있어?","ledger").With(Gesture.TraceNames).After(.57f);
            yield return Note("가방이 어깨끈을 내밀었다. 나는 손잡이만 쥐고 일어섰다.").With(Gesture.HandleOnly).After(.18f);
        }

        IEnumerable<Beat> Knot()
        {
            if(Hunt){
                foreach(var b in NoWayBack())yield return b;
                yield break;
            }
            yield return Note("돌문 앞에 가방을 내려놓았다.");
            yield return Say("가방","……너한테 아직 못 한 얘기가 있어.",null,
                "괜찮아. 무슨 얘기든 끝까지 들을게.",
                "나중에 얘기해도 돼. 난 너 믿으니까.").Feel(Plead).Pause(.76f);
            if(Answer==0){
                yield return Bag("네가 아까 물었잖아. 사람들은 어디 갔냐고.",Guilty);
                yield return Bag("……내가 먹었어.",Drained).Pause(.74f);
                yield return Me("……다들 이 안에 있다고?");
                yield return Bag("응. 안주머니에선 시간이 안 가.",Worried);
                yield return Say("가방","……그때 그 대장도 그냥 일으켜 주면 됐는데.","inTheFold").After(.53f);
                foreach(var beat in Friendship())yield return beat;
                yield break;
            }
            foreach(var beat in ReleasePlan())yield return beat;
        }

        IEnumerable<Beat> Victory()
        {
            yield return Final is "bread" or "release"
                ?Note("흑룡의 날개가 돌바닥에 내려앉았다.","quietWing").After(.63f)
                :Note("흑룡의 날개가 땅에 내려앉는다.","ashen");
            var ending=Hunt?AtTheClasp():Final=="release"?BreakSeam():FriendshipEnding();
            foreach(var beat in ending)yield return beat;
        }

        IEnumerable<Beat> Fall(int floor)
        {
            yield return Note("검이 돌바닥에 떨어진다. 가방이 소매를 두 번 당긴다.","rain").With(Gesture.Tug);
            yield return Note("대답이 없다. 잠시 뒤, 다시 두 번.","rain").With(Gesture.Tug);
            if(floor==-15)yield return Note(Hunt
                ?"수레 앞에 누군가 멈춰 선다. 가방의 오른쪽 끈이 바퀴 밑으로 기어든다."
                :"수레 앞에 누군가 멈춰 선다. 가방은 등판에 난 네모난 구멍을 더듬는다.","wheel").With(Cue.Memory);
        }
    }
}
