using UnityEngine;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    // 손, 검, 양쪽 끈, 카메라가 한 프레임에서 만든 자세를 공유한다. 화면은 1920 × 1080.
    internal partial struct StoryHands
    {
        internal string key;
        internal float effort,t,turn,tension,reach,shock,wrap,slack,pinch,draw,zoom,lash;
        internal Rect frame,blade;
        internal float spin;
        internal Vector2 tip,cuff,lip,root,eye,hem,look,offset;
        internal Vector2 jawOrigin,jawU,jawV;
        internal float damage,pressure,tab;
        internal StoryCord loop;
        internal string cel;
        internal bool looseSword=>blade.width>0;
        internal const float FirstTug=.44f, SecondTug=1.03f;
        internal const float Stir=9.84f, ReturnLook=Stir+3.1f;
        internal const float SnapTime=1.48f;
        internal const float LetGo=.47f;
        internal const float FloorHit=1.01f;
        internal const float SnapShut=.82f;
        internal static float Ease(float t,float a,float b)=>SmoothStep(0,1,InverseLerp(a,b,t));
        static float Beat(float t,float a,float w){float x=(t-a)/w;return Exp(-x*x);}
        internal static float Double(float t)=>Beat(t,.55f,.087f)+.86f*Beat(t,1.01f,.098f);
        internal static bool HasSword(string k)=>k is "lowerPoint" or "bladeLoop" or "sleeveTwice" or "catchHilt" or "heldHilt" or "readyFall" or "catchFall" or "letFall";
        internal static bool AtMouth(string k)=>k is "dropSteel" or "tension" or "answerTwice" or "snared" or "pinched" or "cinch";
        internal static bool Down(string k)=>k is "collapse" or "ground" or "bound" or "fray" or "ratchet" or "unwind" or "ripcord" or "tearOpen";
        internal static bool Fading(string k)=>k is "staunch" or "last" or "listen" or "quiet" or "bandage";
        internal static bool Lining(string k)=>k is "slipLoop" or "testLoop";
        internal static bool Live(string k)=>HasSword(k)||AtMouth(k)||Down(k);
        internal static bool NoFade(string k)=>k is "raise" or "catchFall" or "sleeveTwice" or "answerTwice" or "heldHilt" or "snared" or "pinched" or "cinch" or "collapse" or "ground" or "bound" or "fray" or "ratchet" or "unwind" or "ripcord" or "tearOpen" or "passage" or "listen" or "quiet" or "testLoop" or "openStar" or "seam" or "keepGold" or "thumbWind" or "tension" or "lowerPoint";
        internal static bool Unsewing(string k)=>k is "goldLift" or "goldPull" or "goldAlarm" or "goldFalter" or "goldFade" or "goldQuiet" or "goldLoose" or "goldMend" or "goldWake";
        internal static string Plate(string k)=>k switch{
            _ when Unsewing(k)=>"arch",
            "bladeLoop" or "sleeveTwice" or "lowerPoint" or "catchHilt" or "heldHilt" or "letFall"=>"arch",
            _ when Sewing(k)=>"mendNight",
            _ when Buckle(k)=>"claspClose",
            "rightPalm"=>"arch",
            "keepGold" or "chooseStar" or "thumbWind"=>"archAlone",
            "undoSeam"=>"predSeam","repairSeam"=>"claspClose","heartStar"=>"bareLining",
            "letGold" or "holdGold" or "stillStar"=>"lastLight",
            "loafAlone"=>"shutEye","bothEnds"=>"baskets",
            "aidGrip"=>"predPaving","waymark"=>"stillPole","letterInk"=>"predLetter",
            _ when Lining(k)=>"bareLining",
            _ when Pocket(k)=>"lastLight",
            "lastOrder"=>"predMaster",
            "threadHome" or "threadSalve"=>"lastLight",
            "walkingBack"=>"rainRoad",
            "seam"=>"openedWay","reach"=>"lastLight",
            _ when Live(k)||Fading(k)=>"lastLight",
            _=>HuntShot.Plate(k)
        };
        internal static float Rip(float t)=>Ease(t,SnapTime-.24f,SnapTime);
        internal static float Slack(float t)=>Ease(t,SnapTime,SnapTime+.72f);
        internal static float Lock(string k)=>k switch{
            "lowerPoint"=>1.37f,"dropSteel"=>1.78f,"bladeLoop"=>.96f,"sleeveTwice" or "answerTwice"=>1.62f,
            "readyFall"=>1.52f,"catchHilt"=>1.32f,"catchFall"=>2.08f+FailedStep,
            "heldHilt"=>.64f,"letFall"=>2.91f,"snared"=>1.28f,
            "openStar"=>2.47f,"tearOpen"=>2.87f,"staunch"=>3.07f, "unwind"=>1.55f, "testLoop"=>1.68f,
            "bandage"=>1.86f,"ground"=>.96f,"pinched"=>.69f,"cinch"=>1.01f,"collapse"=>1.98f,
            "bound"=>1.93f,"fray"=>3.04f,"ratchet"=>1.27f,"ripcord"=>3.21f,"quiet"=>3.19f,"listen"=>.97f,
            "undoSeam"=>1.21f,"repairSeam"=>1.68f,"heartStar"=>1.36f,"holdGold"=>.81f,"stillStar"=>1.04f,
            "baskets"=>RollBite+1.04f,
            "goldLift"=>1.28f,"goldPull"=>1.75f,"goldAlarm"=>1.6f,"goldFalter"=>1.76f,
            "goldFade"=>2.96f,"goldMend"=>3.21f,"goldWake"=>ReturnLook,"sorryBack"=>2.73f,
            "lookGold"=>.69f,"missGold"=>2.39f,"offerGold"=>1.42f,
            "thumbWind"=>2.39f,"rightPalm"=>1.16f,"keepGold"=>1.43f,"letGold"=>2.69f,
            "letterInk"=>1.37f,"aidGrip"=>GripTime,"scoutRoad"=>2.68f,"waymark"=>2.43f,
            "mend"=>2.54f,"crooked"=>2.45f,"campClasp"=>1.06f,"bothEnds"=>AfterCrust,"twoEndsLeft"=>3.58f,
            "walkingBack"=>1.71f,"threadHome"=>2.63f,"threadSalve"=>3.17f,
            "passage"=>1.95f,"seam"=>1.93f,"inTheFold"=>1.61f,"lastOrder"=>1.33f,"tension"=>2.54f,_=>HuntShot.Lock(k)
        };

        Vector2 Offset(float x,float y)
        {
            float a=turn*Deg2Rad,u=(x/1672-.5f)*frame.width,v=(y/941-.5f)*frame.height;
            return new Vector2(Cos(a)*u-Sin(a)*v,Sin(a)*u+Cos(a)*v);
        }

        internal Vector2 Hand(float x,float y)=>frame.center+Offset(x,y);
        void Pin(float w,float x,float y,Vector2 at)
        {
            frame=new Rect(0,0,w,w*941/1672);
            frame.center=at-Offset(x,y);
        }

        internal Vector2 Screen(Vector2 xy)
        {
            var at=xy*zoom+offset;
            if(cant==0)return at;
            var center=new Vector2(960,540);
            return center+Spin(at-center,cant);
        }

        void Focus(float factor,Vector2 at)
        {
            zoom=1+factor;
            offset=-at*factor;
        }

        // 접점은 애니메이션 적용 뒤 실제 가방 좌표로 가져온다. 장식 흔들림과 카메라 확대를 두 번 적용하지 않는다.
        internal void Attach(TalkingBag bag,Transform stage,bool release)
        {
            var flap=bag.joints[0];
            Vector2 Point(Transform part,Vector2 p){
                var v=stage.InverseTransformPoint(part.TransformPoint(p));
                return new Vector2(960+v.x,540-v.y);
            }
            Vector2 Face(float x,float y)=>Point(flap,new Vector2(x-flap.rect.width*flap.pivot.x,flap.rect.yMax-y));
            var jaw=bag.face.jaw.rectTransform;
            var origin=new Vector2(jaw.rect.xMin,jaw.rect.yMax);
            jawOrigin=Point(jaw,origin);
            jawU=Point(jaw,origin+Vector2.right*jaw.rect.width)-jawOrigin;
            jawV=Point(jaw,origin-Vector2.up*jaw.rect.height)-jawOrigin;
            float zip=key=="dropSteel"?Ease(t,.467f,.98f):key=="readyFall"?0:key=="catchFall"?Ease(t,.18f,.59f):1;
            tab=Clamp01(.91f*zip-.79f*pinch);
            lip=jawOrigin+jawU*(.436f+.059f*(1-tab))+jawV*(.446f+.056f*tab);
            if(Caught)lip=Vector2.Lerp(lip,PinnedStar,Ease(lash,.03f,.52f));
            if(key=="tension")lip=Vector2.Lerp(lip,PocketEntry,InsideMouth);
            if(key is "wind" or "topGrip"){
                gripBase=Face(0,0);
                gripX=(Face(480,0)-gripBase)/480;
                gripY=(Face(0,246)-gripBase)/246;
                if(key=="wind")WindHandle();
            }
            root=Face(420,148);
            eye=release?Face(87,145):Face(70,151);
            var body=bag.rig;
            hem=Point(body,new Vector2(body.rect.xMin+40,body.rect.yMax-294));
            look=Face(240,122);
        }

        // 소매에 닿기 전엔 끈을 감지 않는다. 손목 뒤로 돌아온 길이를 먼저 회수한 뒤에 놓는다.
        void Wind(float motion)
        {
            reach=Ease(motion,0,.806f);
            wrap=Ease(motion,.806f,1);
        }

        // 입 안의 별실과 가죽끈이 지퍼 손잡이의 왼쪽에서 겹쳐 물린다.
        internal float CatchSlider=>.777f-.35f*Clamp01(pinch);
        internal Vector2 CaughtStrap=>jawOrigin+jawU*(CatchSlider-.026f)+jawV*.518f;
        internal Vector2 PinnedStar=>jawOrigin+jawU*(CatchSlider-.076f)+jawV*.549f;

        void DressCuff()
        {
            if(key is "tension" or "answerTwice"){
                loop=new StoryCord(Hand(444,572),Hand(558,551),Hand(753,740),Hand(684,936));
            }else if(Down(key)||Fading(key)){
                var drift=Uncoil*new Vector2(-161,88);
                loop=new StoryCord(Hand(913,776)+drift,Hand(833+pressure*41,761)+drift,
                    Hand(838+pressure*57,538)+drift,Hand(956,512+pressure*18)+drift);
            }else if(key is "signal" or "sleeveTwice"){
                loop=new StoryCord(Hand(1163,813),Hand(1180,658),Hand(1352,583),Hand(1456,660));
            }else{
                loop=new StoryCord(Hand(1115,737),Hand(1081,626),Hand(1210,506),Hand(1284,553));
            }
            cuff=loop.At(.48f);
        }

        // 검을 놓기 전까지는 원화의 칼자루를 쥔다. 손가락이 펴지는 첫 프레임에서 검을 독립시킨다.
        void ReleaseBlade(float age)
        {
            if(age<0)return;
            cel=age<.105f?"looseGrip":"missedGrip";
            if(age>.91f)return;
            float f=Clamp01(age/(FloorHit-LetGo));
            float bounce=Clamp01((age-FloorHit+LetGo)/.23f);
            float slide=Ease(age,.53f,.92f);
            spin=-19-3*f+2*Ease(f,.87f,1)+4*bounce;
            Vector2 center=new Vector2(1487-129*f-128*slide,716+314*f*f-4*bounce*(1-bounce)*34+260*slide);
            if(key=="catchFall"){
                float sweep=Ease(age,.133f,.61f);
                center.x-=419*sweep;
                spin+=19*sweep;
            }
            float w=1850-267*f;
            blade=new Rect(0,0,w,w*941/1672);
            float a=spin*Deg2Rad;
            var u=new Vector2(310,39)*w/1672;
            blade.center=center-new Vector2(u.x*Cos(a)-u.y*Sin(a),u.x*Sin(a)+u.y*Cos(a));
        }

        void Sword()
        {
            cel="steadySword";
            if(key=="lowerPoint"){
                float d=Ease(t,.21f,1.27f);
                float hesitate=Beat(t,.29f,.13f);
                turn=-6*d+1.73f*hesitate;
                Pin(1765,22,255,new Vector2(608+763*d+18*hesitate,602+811*d+128*Sin(d*PI)));
            }else if(key is "bladeLoop" or "sleeveTwice"){
                bool stop=key=="sleeveTwice";
                float push=stop?1:Ease(t,.07f,.86f);
                float pull=stop?Double(t):0;
                float retreat=stop?Ease(t,1.09f,1.71f):0;
                turn=2-7*push+2.5f*pull+5*retreat;
                Pin(1765,22,255,new Vector2(254+481*(1-push)+354*retreat-38*pull,512+88*(1-push)-33*pull+90*retreat+2*Sin(t*5)));
                Wind(stop?Ease(t,0,.452f)*(1-Ease(t,1.277f,1.68f)):0);
                tension=pull;draw=push*(1-retreat);
            }else if(key=="readyFall"){
                float hover=Ease(t,.01f,.63f);
                float stutter=Sin(t*38)*(.12f+Beat(t,.79f,.23f)+Beat(t,1.48f,.26f)+.32f*Beat(t,2.01f,.29f));
                turn=-16.5f+1.71f*stutter+11*(1-hover);
                tension=.12f*Abs(stutter);
                Pin(1850,1261,607,new Vector2(1751+98*(1-hover)+8*stutter,734+106*(1-hover)+5*stutter));
            }else{
                bool rehearsal=key=="letFall";
                bool accident=key=="catchFall";
                bool trial=key is "catchHilt" or "heldHilt";
                float time=key=="heldHilt"?2:t;
                float drop=Ease(time,.1f,.56f),tremor=trial||accident?Sin(41*time)*Beat(time,.29f,.23f):0;
                float catchUp=rehearsal?0:Ease(time,.56f,.91f);
                float kick=Beat(time,.78f,.096f)*catchUp;
                turn=-16.5f-3.5f*drop+4.7f*catchUp+1.8f*kick+1.35f*tremor;
                float x=1659-18*drop-101*catchUp-13*kick+(accident?92*(1-Ease(time,.01f,.47f)):0);
                float y=734+72*drop-59*catchUp-8*kick+4*tremor;
                if(rehearsal||accident){
                    ReleaseBlade(time-LetGo);
                    y+=rehearsal?29*Ease(time,.48f,.71f):0;
                }
                // 연습 때는 검을 보는 순간 손목까지 갔다가 눈앞에서 멈춘다.
                float halt=Ease(time,.236f,.587f)*(1-Ease(time,1.079f,1.733f));
                reach=rehearsal?halt*(.823f+.044f*Beat(time,.52f,.062f)-.018f*Beat(time,.79f,.066f)):Ease(time,.24f,.56f);
                tension=catchUp*.78f+kick*.22f;
                wrap=rehearsal?0:Ease(time,.563f,.92f);
                Pin(1850+66*catchUp,1261,607,new Vector2(x,y));
            }
            tip=Hand(22,255);
        }

        void Trap()
        {
            cel="missedGrip";
            float seal=key=="snared"?Ease(t,.13f,SnapShut):1;
            float recoil=key=="snared"?Beat(t,SnapShut,.083f):0;
            float test=key=="cinch"?Ease(t,.01f,.3f):0;
            float trip=key=="cinch"?Ease(t,.34f,.91f):0;
            float focus=key=="snared"?0:key=="pinched"?Ease(t,.03f,.59f):1;
            Focus(.49f*focus-.26f*trip,new Vector2(1052,511));
            tension=.78f+.18f*seal+recoil*.34f;
            pinch=.26f*seal+.3f*trip;
            lash=seal;
            draw=test;
            shock=trip;
            reach=wrap=1;
            turn=-15.3f+12.3f*seal+2*test-18*trip;
            var grip=new Vector2(1540-104*seal-26*recoil+113*test-337*trip,747-69*seal+24*test+108*trip);
            Pin((1916+282*seal)*zoom,1261,607,Screen(grip));
        }

        internal float InsideMouth=>Ease(shock,.366f,.99f);
        internal float Latch=>Beat(t,.911f,.067f);
        internal Vector2 PocketEntry=>new Vector2(1425-126*shock,512+13*Latch);

        void Brace()
        {
            cel="openGlove";
            if(key=="dropSteel"){
                float hold=1-Ease(t,.46f,1.136f);
                float shake=Beat(t,.833f,.091f);
                turn=-4-16*hold+1.6f*shake;
                float w0=1344-123*hold;
                frame=new Rect(-126-244*hold+12*shake,408+91*hold-11*shake,w0,w0*941/1672);
                tip=Hand(1244,414);
                return;
            }
            bool tug=key=="answerTwice";
            float rush=tug?0:Ease(t,.146f,.608f)*(1-Ease(t,1.79f,2.37f));
            float stop=tug?0:Latch;
            float brace=tug?1:Ease(t,.97f,1.73f);
            shock=rush;
            tension=tug?Double(t):0;
            Wind(tug?Ease(t,0,.457f)*(1-Ease(t,1.23f,1.62f)):0);
            turn=-4-5*rush+2.1f*stop-3*tension;
            float w=1344+236*rush;
            float pull=Beat(t,1.37f,.27f)*Sin(45*t)*3.2f;
            frame=new Rect(-126-149*rush+59*stop+71*tension+pull,
                408-135*rush+28*stop-23*brace-26*tension,w,w*941/1672);
            tip=Hand(1244,414);
        }

        void Fallen(float beat)
        {
            bool late=Fading(key);
            cel=late && key!="staunch"?"dressedHand":"restingGlove";
            bool torn=key=="tearOpen" || late;
            bool tear=key=="ripcord";
            bool grab=key=="unwind";
            bool jam=key=="ratchet";
            float land=key=="collapse"?1-Ease(t,Impact,Impact+.27f):0;
            bool fray=key=="fray";
            // 별실이 장갑을 조일 때 먼저 끈을 놓는다. 손을 빼지 못하는 건 걸쇠가 물려 있기 때문.
            float tug=fray?Ease(t,.47f,1.046f):0;
            float tryFree=key=="bound"?.22f*Ease(t,1.26f,1.84f):fray?(.22f+.78f*tug)*(1-Ease(t,EaseKnot,1.828f)):0;
            damage=fray?Ease(t,FirstSplit,LastSplit):torn||tear||grab||jam?1:0;
            pressure=tryFree;
            float crush=tear?Ease(t,.16f,.46f):0;
            float tooth=jam?Ease(t,.12f,.45f):grab||tear?1:0;
            slack=torn?1:tear?Slack(t):0;
            tension=(tryFree+.45f*tooth+.45f*crush)*(1-Uncoil);
            pinch=(.56f+.24f*tooth+.2f*crush)*(1-slack);
            lash=1;
            draw=grab?Ease(t,.15f,1.24f):tear||torn?1:0;
            shock=torn?1:tear?Rip(t):0;
            wrap=late?0:1;
            reach=1;
            // 처음에는 양쪽 버클이 다 보인다. 끈이 실을 건 다음에만 손등 가까이 들어간다.
            // 끈을 감는 동안엔 둘 다 보인다. 실에 힘이 걸리기 전에 조이는 쪽으로 시선을 옮긴다.
            float watch=fray?Ease(t,.017f,.842f)*(1-Ease(t,1.693f,2.96f)):0;
            float detail=key=="bound"?.216f*Ease(t,.08f,1.57f):
                fray?.216f+1.251f*watch+.19f*Ease(t,1.69f,2.96f):
                jam?.406f*(1-Ease(t,.26f,1.16f)):0;
            // 끊는 자리에서 잠시 멈췄다가 다시 손목이 보일 때에 맞춰 고리를 푼다.
            float near=grab?Ease(t,.1f,1.2f):tear?1-Ease(t,SnapTime+.169f,SnapTime+.794f):0;
            float closer=tear?Ease(t,.36f,1.28f)*near:0;
            float lean=key=="tearOpen"?Ease(t,.06f,1.78f):0;
            float cross=key=="tearOpen"?Ease(t,.983f,2.326f):0;
            Focus(detail+.79f*near+lean*1.66f+cross*2.194f+1.24f*closer,detail>0?new Vector2(1154+264*watch,721-89*watch):new Vector2(364,512));
            offset.x+=481*lean+255*near+293*closer;
            offset.x+=224*cross;
            offset.y+=79*closer-174*cross+19*Beat(t,2.213f,.119f)*cross;
            float aid=key=="staunch"?Ease(t,.01f,.71f)*(1-Ease(t,2.47f,3.15f)):0;
            float pulse=key=="last" && beat>0?Beat(beat,.59f,.13f)+.46f*Beat(beat,1.26f,.169f):0;
            effort=pulse;
            turn=land*10-2*tension+aid*(2f+2.32f*Sin((t-.58f)*6.43f));
            float dx=(-72*tryFree-89*tooth-93*crush)*(1-Uncoil);
            float jolt=fray?Beat(t,1.106f,.083f)-.52f*Beat(t,1.315f,.09f):
                jam?Beat(t,.42f,.089f)-.44f*Beat(t,.536f,.083f):0;
            turn-=1.16f*jolt;
            var position=new Vector2(1521+dx+118*land-47*pulse-13*jolt,634-11*tension-197*land-9*pulse+2*jolt);
            position.y-=aid*(51+9*Cos(t*6.43f));
            if(key=="bandage"){
                float wake=1-Ease(t,.49f,1.83f);
                turn=5.35f-2.16f*wake;
                Pin(1261,934,640,new Vector2(1725-21*wake,815+28*wake));
            }else Pin(1442*zoom,934,640,Screen(position));
        }

        internal static StoryHands Pose(string key,float t,float beat=0)
        {
            // 검이 손에서 풀려 매듭이 걸리는 반 초만 길게 본다. 효과음도 같은 시간을 쓴다.
            if(key is "catchFall" or "letFall")t=SwordTime(key,t);
            var h=new StoryHands{key=key,t=t,zoom=1};
            if(key=="collapse"){
                if(t<Impact){
                    h.key="cinch";
                    h.t=.95f+t;
                    h.Trap();
                    h.Tumble(t);
                    return h;
                }
                h.Recover();
            }
            if(Pocket(key)){h.SetCuffs();return h;}
            if(Promise(key)){h.PromisePose();return h;}
            if(HasSword(key))h.Sword();
            else if(key is "tension" or "answerTwice" or "dropSteel")h.Brace();
            else if(key is "snared" or "pinched" or "cinch")h.Trap();
            else if(Down(key)||Fading(key))h.Fallen(beat);
            else if(key=="signal"){
                h.cel="looseGrip";
                h.Wind(Ease(t,0,.443f)*(1-Ease(t,1.24f,1.62f)));
                h.tension=Double(t);
                h.turn=-3+4*h.tension;
                h.Pin(1992,1261,607,new Vector2(1557-64*h.tension,755-43*h.tension+705*Ease(t,1.35f,2.22f)));
            }
            if(key=="cinch"){
                h.cant=3.8f*Ease(t,.51f,1.06f);
                h.sink=.014f*Ease(t,.51f,1.06f);
            }
            h.DressCuff();
            return h;
        }
    }
}
