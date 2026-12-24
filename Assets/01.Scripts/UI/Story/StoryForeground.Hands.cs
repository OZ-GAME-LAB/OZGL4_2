using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    public sealed partial class StoryForeground
    {
        internal enum Layer { None, Belt, Rescue, HoldGold, Beyond, Response, Patch, Boots, Mouth, StopBite, Glove, Steel, Leather, Clasp, Liner, Safety, Fists, Needle, Pincer, Crust, Morsel, Standby, Linen, Medic, Change, Carry, Braid, Ribbon, Forearm, GuyLine, Tongue, Scout, Flag, Card, Parcel, ParcelLoop, DoorArm, Bearer, Ranger, LooseEnd, LeftCrust, Tailor, Sill, Heel, Slip, SmallRoll, Pledge, Vow }
        StoryBackdrop rollStage;
        Layer layer;
        StoryHands hand;

        internal void Perform(in StoryHands h,Layer role,Texture2D texture)
        {
            if(layer!=role || sheet!=texture)SetMaterialDirty();
            layer=role;
            sheet=texture;
            shot=h.key;
            hand=h;
            SetVerticesDirty();
        }

        internal void CarryRoll(StoryBackdrop scene)
        {
            if(layer!=Layer.SmallRoll || sheet!=scene.texture)SetMaterialDirty();
            layer=Layer.SmallRoll;
            rollStage=scene;
            sheet=scene.texture;
            shot="baskets";
            SetVerticesDirty();
        }

        void PaintHand(VertexHelper v)
        {
            if(layer==Layer.Vow){VowLayer(v);return;}
            if(layer==Layer.Pledge){PledgeLayer(v);return;}
            if(layer==Layer.SmallRoll){if(rollStage)rollStage.DrawRoll(v);return;}
            if(layer==Layer.Belt){
                if(hand.key=="bandage")hand.Lifeless(v);
                else hand.Belt(v);
                return;
            }
            if(layer==Layer.LooseEnd){
                hand.Back(v);
                if(shot=="staunch")hand.Front(v);
                return;
            }
            if(layer==Layer.Sill){DoorStone(v);return;}
            if(layer==Layer.Heel){Heel(v);return;}
            if(layer==Layer.Slip){Skid(v);return;}
            if(layer==Layer.Tailor){hand.Inspect(v);return;}
            if(layer==Layer.Bearer){Bearing(v);return;}
            if(layer==Layer.Ranger){Borrower(v);return;}
            if(layer==Layer.Card){Card(v);return;}
            if(layer==Layer.Parcel){Spool(v,hand);return;}
            if(layer==Layer.ParcelLoop){hand.Deliver(v);return;}
            if(layer==Layer.GuyLine){RescueStrap(v);return;}
            if(layer==Layer.Tongue){RescueFrame(v);return;}
            if(layer==Layer.Scout){RainGlove(v);return;}
            if(layer==Layer.Flag){Marker(v);return;}
            if(layer==Layer.Forearm){Forearm(v);return;}
            if(layer==Layer.Carry){CarryCloth(v);return;}
            if(layer==Layer.Braid){Braid(v);return;}
            if(layer==Layer.Ribbon){Handkerchief(v);return;}
            if(layer==Layer.Linen){DressWound(v);return;}
            if(layer==Layer.Medic){DressWoundHand(v);return;}
            if(layer==Layer.Standby){hand.BeforeCatch(v);return;}
            if(layer==Layer.Change){ExtraCoins(v);return;}
            if(layer==Layer.LeftCrust){
                Stamp(v,hand.frame,new Rect(0,0,1,1),new Color(1,.965f,.906f),-hand.turn,true);
                return;
            }
            if(layer==Layer.Pincer){Pinch(v);return;}
            if(layer==Layer.Crust){Crusts(v);return;}
            if(layer==Layer.Morsel){Morsel(v);return;}
            if(layer==Layer.Rescue){Rescue(v);return;}
            if(layer==Layer.HoldGold){HoldGold(v);return;}
            if(layer==Layer.Beyond){Beyond(v);return;}
            if(layer==Layer.DoorArm){ReachOut(v);return;}
            if(layer==Layer.Response){Reply(v);return;}
            if(layer==Layer.Boots){FirstStep(v);return;}
            if(layer==Layer.Mouth){Throat(v);return;}
            if(layer==Layer.StopBite){Bite(v);return;}
            if(layer==Layer.Patch){
                JoinTeeth(v,Ease(hand.pinch,.001f,.067f)*Ease(1-hand.slack,.025f,.5f));
                ClosedTrack(v);
                return;
            }
            if(layer==Layer.Liner){Inside(v);return;}
            if(layer==Layer.Safety){hand.SafetyCord(v);return;}
            if(layer==Layer.Fists){Fists(v);return;}
            if(layer==Layer.Needle){hand.Embroider(v);return;}
            if(layer==Layer.Clasp){Clasp(v);return;}
            if(layer==Layer.Leather){hand.Front(v);return;}
            var full=new Rect(0,0,1,1);
            if(layer==Layer.Steel){
                if(hand.looseSword){
                    var steel=hand.blade;
                    var shade=steel;
                    shade.y+=24-19*Ease(hand.t,.52f,StoryHands.FloorHit);
                    Stamp(v,shade,full,new Color(.012f,.007f,.026f,.5f),hand.spin);
                    Stamp(v,steel,full,new Color(.93f,.88f,.84f),hand.spin);
                }else if(StoryHands.Down(shot)||StoryHands.Fading(shot)){
                    float skid=shot=="collapse"?1-Ease(hand.t,StoryHands.Impact,StoryHands.Impact+.57f):shot=="ground"?.27f*(1-Ease(hand.t,0,.46f)):0;
                    var s=hand.Screen(new Vector2(1366-307*skid,426+121*skid));
                    float w=(491+103*skid)*hand.zoom;
                    var r=new Rect(s.x-w*.5f,s.y-w*.28f,w,w*.563f);
                    float angle=-3.1f-11*skid+hand.cant;
                    var bladeShadow=r;
                    bladeShadow.y+=3.7f*hand.zoom;
                    Stamp(v,bladeShadow,full,new Color(.024f,.016f,.021f,.9f),angle);
                    bladeShadow.height*=.97f;
                    bladeShadow.y+=3.1f*hand.zoom;
                    bladeShadow.x-=7*hand.zoom;
                    Stamp(v,bladeShadow,full,new Color(.024f,.016f,.021f,.31f),angle);
                    Stamp(v,r,full,new Color(.74f,.717f,.73f),angle);
                }
                return;
            }
            bool down=StoryHands.Down(shot)||StoryHands.Fading(shot);
            var box=hand.frame;
            var shadow=box;
            shadow.y+=down?10:22;
            shadow.x-=down?5:13;
            Stamp(v,shadow,full,new Color(.024f,.009f,.022f,down?.89f:.32f),hand.turn);
            Stamp(v,box,full,down?new Color(.92f,.85f,.83f):new Color(.97f,.93f,.89f),hand.turn);
        }
    }

    internal partial struct StoryHands
    {
        internal bool Caught=>key is "snared" or "pinched" or "cinch" || Down(key);
        bool Warn=>key is "signal" or "answerTwice" or "sleeveTwice";
        float Width=>Warn?16:26;
        internal float Uncoil=>key=="ripcord"?Ease(t,SnapTime+.307f,SnapTime+1.264f):slack;
        internal Vector2 Bolt=>loop.At(.48f);
        internal Vector2 Stopper=>Bolt+new Vector2(-34-43*(1-Clamp01(tension)),9)*zoom;
        Vector2 BehindWrist=>loop.a+(Warn?
            key=="answerTwice"?new Vector2(-34,-8):new Vector2(-44,15)
            :new Vector2(-35,9)*zoom);
        Vector2 FreeEnd
        {
            get {
                var p=Vector2.Lerp(Poised?WaitingEnd:root,BehindWrist,reach);
                p.y-=Sin(PI*reach)*(Poised?226:132);
                return p;
            }
        }

        // 손목의 실루엣 밖에서 접힌 부분. 뒤쪽 곡선의 접선과 손등 곡선의 접선을 같이 쓴다.
        void TurnOver(VertexHelper v,Vector2 high,Vector2 end,float size)
        {
            if(wrap<=.001f)return;
            var a=loop.a;
            var dir=(loop.b-a).normalized;
            var join=new StoryCord(end,end+(end-high).normalized*size,a-dir*(1.38f*size),a+dir*size*.45f);
            join.Strap(v,size,size*1.04f,false,.84f,Ease(wrap,0,.043f));
        }

        // 손바닥 아래를 통과한 끈이 장갑의 실루엣에서 다시 나타난다.
        internal void Back(VertexHelper v)
        {
            var from=root; // 기존 버클의 실시간 좌표
            float flight=Sin(PI*reach);
            float weight=(1-tension)*reach;
            var end=FreeEnd;
            float size=Width*zoom;
            var low=Vector2.Lerp(from,end,.31f)+new Vector2(27,153*weight+89*flight)*zoom;
            var high=Vector2.Lerp(from,end,.69f)+new Vector2(-14,94*weight-144*flight)*zoom;
            if(Warn){
                float weightUp=Ease(reach,.41f,1);
                bool other=key=="answerTwice";
                if(other){
                    // 오른쪽 끈이 등 뒤를 돌아 왼쪽 소매까지 닿는다.
                    low+=new Vector2(161,354)*weightUp;
                    high=Vector2.Lerp(high,end+new Vector2(98,284-76*tension),weightUp);
                }else{
                    low+=new Vector2(26,133)*weightUp;
                    high=Vector2.Lerp(high,end+new Vector2(-176,-53-38*tension),weightUp);
                }
            }
            if(Fading(key)||Down(key)){
                var foot=Screen(new Vector2(1132,796));
                var dest=Fading(key) && key!="staunch"?Sleeve:Screen(new Vector2(1169,780));
                float loosen=1-effort;
                float k=Fading(key)?1:Uncoil;
                low=Vector2.Lerp(low,foot+new Vector2(-123,14)*loosen,k);
                high=Vector2.Lerp(high,foot+new Vector2(68,49)*loosen,k);
                end=Vector2.Lerp(end,dest,k);
            }
            // 손목 아래에서 앞 조각에 이음매가 가려지는 길이까지 잇는다. 단추는 맨 끝에만 있다.
            bool last=Fading(key);
            if(last){
                // 버클에서 바닥까지 이어지는 쪽은 손등보다 뒤에 둔다.
                Vector2 edge=new Vector2(Max(from.x+99,1047),789+28*GiveWay);
                float loose=1-effort;
                var lower=new StoryCord(from,from+new Vector2(123-21*effort,59),
                    edge+new Vector2(-67,6+23*loose),edge);
                Vector2 draw=lower.d-lower.c;
                Vector2 tangent=end-edge;
                float run=tangent.magnitude;
                float f=Ease(run,32,116);
                lower.Strap(v,22,22,false,.83f,1,true);
                if(run>9){
                    var path=new StoryCord(edge-draw.normalized*3,edge+draw.normalized*Min(95,run*.33f),
                        end+new Vector2(-Min(109,run*.31f),19*loose*f),end+tangent.normalized*12);
                    path.Strap(v,22,23,false,.76f);
                }
                return;
            }
            new StoryCord(from,low,high,end).Strap(v,size*.87f,last?22:size,wrap<=.004f && !last,.83f);
            if(!Fading(key) && !Down(key))TurnOver(v,high,end,size);
        }

        // 끊어진 뒤 남은 끈이 소맷자락을 두 번 건드리고 힘없이 떨어진다.
        float GiveWay=>key=="quiet"?Ease(t,.291f,1.566f):0;
        float Across=>key=="last"?Ease(t,.39f,1.78f):1;
        Vector2 Sleeve=>Vector2.Lerp(Hand(835+207*Across-76*effort,802),
            new Vector2(1216,856),GiveWay);
        void Goodbye(VertexHelper v)
        {
            var start=Sleeve;
            float drop=GiveWay;
            float slip=Ease(drop,.071f,.986f);
            float pull=effort;
            Vector2 tip=Vector2.Lerp(Hand(1012,817),Hand(1254-206*pull,453-61*pull),Across);
            float fall=key=="quiet"?1-Exp(-3.6f*Max(t-.31f,0)):1;
            float bump=key=="quiet"?Beat(t,1.51f,.073f):0;
            Vector2 stop=new Vector2(1537,855-15*bump);
            // 소맷자락에 매달린 끝이 가장 늦게 풀린다. 바닥에서는 장력과 굴곡이 함께 사라진다.
            tip=Vector2.Lerp(tip,stop,slip*slip);
            tip.x+=drop*(1-drop)*146*fall;
            Vector2 a=Vector2.Lerp(start+new Vector2(64+135*Across-52*pull,8-28*pull),start+new Vector2(89,29),drop);
            Vector2 b=Vector2.Lerp(tip+Vector2.Lerp(new Vector2(-43,1),new Vector2(87,153+21*pull),Across),
                tip+new Vector2(-78,31+15*bump),slip);
            var loose=new StoryCord(start-new Vector2(8,0),a,b,tip);
            loose.Strap(v,22.8f,19,true,.87f-.17f*drop);
        }

        internal float Trial=>key=="testLoop"?Ease(t,.11f,.54f)*(1-Ease(t,.96f,1.61f)):0;

        internal Vector2 Hitch=>new Vector2(1158+296*Trial,590-82*Trial);
        internal StoryCord Noose=>StoryCord.Hang(new Vector2(473,581),Hitch,112*(1-Trial),83);

        void Teach(VertexHelper v)
        {
            float pull=Trial;
            float place=key=="slipLoop"?Ease(t,.16f,1.05f):1;
            var at=new Vector2(1392+189*pull,608-41*pull);
            var d=new Vector2(-98-45*pull,128);
            var end=at+d+new Vector2(135,-388)*(1-place);
            var start=new Vector2(1735,199);
            var knot=Hitch;
            Noose.Star(v,6.5f);
            var far=at+new Vector2(86-45*pull,73-31*pull);
            new StoryCord(knot,knot+new Vector2(146,57),far+new Vector2(-65,86),far).Star(v,6,.72f);
            var belt=new StoryCord(start,start+new Vector2(-88,4),end+new Vector2(85,-142),end);
            belt.Strap(v,76,65,true);
            new StoryCord(knot,knot+new Vector2(126,-11),far+new Vector2(85,-267+121*pull),far).Star(v,6.6f);
            StoryCord.Knot(v,knot,Vector2.right,16);
        }

        void Wrap(VertexHelper v)
        {
            if(wrap<=.006f)return;
            float s=Width*zoom*(1-.10f*tension);
            if(Warn){
                var fold=loop.Portion(0,.83f*wrap);
                fold.Strap(v,s,1.06f*s,true);
                return;
            }
            float drop=Uncoil;
            var w = loop.Portion(0,wrap);
            var floor=Screen(new Vector2(1169,780));
            if(drop>0){
                var a=Vector2.Lerp(w.a,floor,drop);
                var b=Vector2.Lerp(w.b,floor+new Vector2(211,69),drop);
                var c=Vector2.Lerp(w.c,floor+new Vector2(332,-45),drop);
                var d=Vector2.Lerp(w.d,floor+new Vector2(403,-8),drop);
                w=new StoryCord(a,b,c,d);
            }
            float peel=Ease(drop,.002f,.74f);
            float hold=lash*(1-peel);
            // 손등에서 돌아나오는 가죽을 한 번 접어서 입 쪽으로 보낸다.
            // 곡선의 접선이 바뀌는 지점마다 폭이 끊기지 않게 두 띠를 겹쳐 덮는다.
            float bend=Ease(hold,.05f,.63f);
            float join=1-.18f*bend;
            if(hold>.001f){
                float arcTime=Sin(PI*hold);
                float curl=drop>0?0:arcTime;
                float falling=drop>0?arcTime:0;
                var tip=Vector2.Lerp(w.d,Caught?CaughtStrap:lip,hold);
                tip+=zoom*new Vector2(-197*falling,-134*curl+189*falling);
                var basePoint=w.At(join);
                var arc=Vector2.Lerp(basePoint,w.d, .57f)+new Vector2(28,-18)*zoom*bend;
                var start=Vector2.Lerp(w.d,arc+new Vector2(-29,-22)*zoom,bend);
                var turn=new StoryCord(basePoint,arc+new Vector2(13,2)*zoom*bend,arc+new Vector2(7,-22)*zoom*bend,start);
                var tail=new StoryCord(start,
                    Vector2.Lerp(start,tip,.2f)+new Vector2(38*curl,-92*curl-129*falling)*zoom,
                    Vector2.Lerp(start,tip,.78f)+new Vector2(-4,48*(1-Clamp01(tension))-89*curl-51*falling)*zoom,tip);
                tail.Strap(v,s*.89f,(19-12*hold+9*falling)*zoom,hold<.34f || drop>.05f,.86f);
                turn.Strap(v,s,s*.88f,false,.82f);
            }
            w.Portion(0,1-.041f*bend).Strap(v,s*.99f,s,bend<.44f || drop>.65f,1-.21f*drop);
            if(Caught || key=="catchFall"){
                // 손목을 한 바퀴 감은 끈의 남은 끝이 빨려 들어간다. 끈을 물어도 별실은 손목에 남는다.
                float q=Clamp01(tension);
                var knot=w.At(.48f)+new Vector2(-34-43*(1-q),9)*zoom;
                float transfer=key=="catchFall"?Ease(wrap,0,.61f):1;
                if(transfer<1)knot=Vector2.Lerp(LooseStop,knot,transfer);
                var a=lip-new Vector2(4,1)*zoom;
                var cord=LooseStar(a,knot,q);
                if(transfer<.99f)cord=StoryCord.Hang(a,knot,24+54*transfer,41-22*transfer);
                if(key is "bound" or "fray")CatchSeam(v,cord,1-drop);
                else cord.Star(v,4.7f*zoom,1.15f,1-drop);
                var p=Vector2.Lerp(LastWrap,w.At(.063f),transfer);
                var r=Vector2.Lerp(LastWrap,w.At(.89f),transfer);
                float loopSize=(1-q*.86f)*(.21f+.79f*transfer);
                var under=new StoryCord(knot,Vector2.Lerp(knot,p,.52f)+new Vector2(-62*loopSize,12)*zoom,p-w.Normal(.11f)*s*transfer,p);
                under.Star(v,5.3f*zoom,.98f,1-drop);
                var over=new StoryCord(knot,Vector2.Lerp(knot,r,.44f)+new Vector2(-62*loopSize,-97*loopSize)*zoom,
                    r-w.Normal(.84f)*s*1.59f*transfer,r);
                over.Star(v,5.35f*zoom,1.18f,1-drop);
                StoryCord.Knot(v,knot,new Vector2(.975f,.22f),10.6f*zoom,1-drop);
            }
        }

        // 왼쪽 버클의 굵은 실은 오른쪽의 별실과 한 번도 이어지지 않는다.
        internal Vector2 Seam=>Vector2.Lerp(eye,hem,.52f);
        float HeldBreath=>key=="ripcord"?(1-shock)*Ease(t,.25f,1.14f):0;
        Vector2 PullPoint=>eye+zoom*new Vector2(46-71*draw-169*shock+draw*3*Sin(27*t)*(1-shock)
                -HeldBreath*(18+3*Sin(42*t)),147-30*draw-66*shock+HeldBreath*4*Cos(19*t));
        internal Vector2 Hook{
            get{
                float fall=Ease(slack,.086f,.939f);
                var lower=hem+new Vector2(-123+16*Sin(PI*slack),24);
                return Vector2.Lerp(PullPoint,lower,fall)+new Vector2(-19,-13)*Sin(PI*fall);
            }
        }
        internal Vector2 Split=>Vector2.Lerp(eye,PullPoint,.51f);

        void LifeThread(VertexHelper v)
        {
            if(key is "bladeLoop" or "sleeveTwice" or "lowerPoint"){
                var point=tip+new Vector2(94,18);
                var bend=Vector2.Lerp(eye+new Vector2(18,83),point,draw*Ease(draw,.72f,.99f));
                new StoryCord(eye,eye+new Vector2(8,49),bend+new Vector2(-14,-37),bend).Life(v,10);
                new StoryCord(bend,bend+new Vector2(7,41),hem+new Vector2(11,-38),hem).Life(v,10);
                return;
            }
            if(!(Down(key)||Fading(key)||key is "readyFall" or "catchFall" or "snared" or "pinched" or "cinch"))return;
            var needle=eye+new Vector2(7,2)*zoom;
            var gold=new StoryCord(needle,needle+new Vector2(95,68)*zoom,hem+new Vector2(196,-39)*zoom,hem);
            if(key is "readyFall" or "catchFall" or "snared" or "pinched" or "cinch"){
                gold.Life(v,8.8f*zoom);
                return;
            }
            float crack=slack;
            bool seeking=key is "bound" or "fray";
            if(!seeking && draw<1 && (key=="unwind" || Down(key))){
                var basePin=LeftStud;
                var r=Vector2.Lerp(RestTip,Hook,draw);
                var high=basePin+new Vector2(-117+14*draw,76+3*draw)*zoom;
                var tail=Vector2.Lerp(r+new Vector2(-18,-42)*zoom,Hook+new Vector2(-72,38)*zoom,draw);
                var band=new StoryCord(basePin,high,tail,r);
                band.Strap(v,21*zoom,(21-4*draw)*zoom,false,.9f,1,true);
                var e=band.At(.991f);
                var corner=(r-tail).normalized;
                var tip=r+corner*46*zoom*(1-draw);
                new StoryCord(e,e+corner*15*zoom*(1-draw),tip-corner*9*zoom*(1-draw),tip)
                    .Strap(v,21*zoom,16*zoom,true,.96f);
            }
            var hook=Vector2.Lerp(gold.At(.56f),Hook,draw);
            var start=LeftStud;
            var deep=Vector2.Lerp(hem+new Vector2(-103,21)*zoom,hook+new Vector2(-72,38)*zoom,draw);
            float sag=Ease(crack,.11f,.87f);
            var finger=new StoryCord(start,start+new Vector2(-103-107*sag,79)*zoom,deep+new Vector2(16,-31)*sag,hook);
            if(draw>=1 || crack>.001f)finger.Strap(v,20*zoom,17*zoom,true,1-.36f*crack,1,true);
            if(crack>.001f){
                float kick=key=="ripcord"?Sin(PI*Ease(t,SnapTime,SnapTime+.179f)):0;
                float bounce=key=="ripcord"?Sin(PI*Ease(t,SnapTime+.182f,SnapTime+.351f)):0;
                float recoil=kick-.36f*bounce;
                var stop=Vector2.Lerp(Split,Seam+new Vector2(38,32),Sqrt(crack))+zoom*new Vector2(39,-16)*recoil;
                var broken=Vector2.Lerp(Split,Hook+new Vector2(-42,17),Sqrt(crack))+zoom*new Vector2(-43,21)*recoil;
                StoryCord.Hang(needle,stop,46*crack,29*crack).Life(v,8.7f*zoom,true,1-.45f*crack);
                StoryCord.Hang(Hook,broken,22*crack,-14).Life(v,8.3f*zoom,true,1-.36f*crack);
                StoryCord.Hang(Hook,hem,Min(23,(hem.y-Hook.y)*.36f+18),15).Life(v,8.1f*zoom,false,1-.39f*crack);
                StoryCord.Knot(v,Hook,new Vector2(.54f,.84f),10);
                for(int j=-2;j<3;j++){
                    var tip=stop+new Vector2(6*j,(29+11*Sin(7*j))*Sqrt(crack)-16*recoil);
                    StoryCord.Hang(stop,tip,8,j*5).Star(v,1.14f,.83f);
                    var end=broken+new Vector2(-14-2*Cos(6*j),4*j-3);
                    StoryCord.Hang(broken,end,4,j*4).Star(v,1.3f,.71f);
                }
            }else{
                StoryCord.Hang(needle,hook,19*(1-draw),33*(1-shock)).Life(v,9.5f*zoom);
                StoryCord.Hang(hook,hem,34*(1-shock),33*(1-shock)).Life(v,8.6f*zoom);
                StoryCord.Knot(v,hook,new Vector2(.34f,.94f),12*zoom);
            }
        }

        internal void Front(VertexHelper v)
        {
            if(key=="mouthStar"){
                if(tension>0 && draw<.36f){
                    for(int i=-1;i<=1;i+=2){
                        var d=new Vector2(10*i,-6);
                        StoryCord.Hang(tip+d,lip+d,4f).Star(v,2.1f,.96f,1-draw/.36f);
                    }
                }
                StarPatch(v,lip,26+8*tension+14*draw,1.13f);
                return;
            }
            if(key=="dropSteel"){Unhand(v);return;}
            if(Sewing(key)){Sew(v);return;}
            if(Lining(key)){Teach(v);return;}
            if(Buckle(key)){Fumble(v);return;}
            if(Promise(key)){Winding(v);return;}
            Torn(v);
            LifeThread(v);
            if(key is "answerTwice" or "tension"){
                float sag=(1-tension)*32;
                bool bite=key=="tension";
                float inside=bite?InsideMouth:0;
                if(inside<.895f)HangingGold(v,new Vector2(1736,1511),1,1-Ease(inside,0,.895f));
                if(inside>.01f){
                    var center=lip+new Vector2(88,39)*inside;
                    Vector2 Prev(int i){
                        float a=-.9f*PI+i*PI/5;
                        return center+new Vector2(Cos(a)*92,Sin(a)*90)*(i%2==0?inside:.42f*inside);
                    }
                    for(int i=0;i<10;i++)
                        StoryCord.Hang(Prev(i),Prev(i+1),1).Star(v,4.33f,1.2f,inside);
                    var socket=Prev(0);
                    var line=StoryCord.Hang(tip,socket,sag*(1-inside),19);
                    line.Star(v,4.6f,1.21f);
                    StoryCord.Knot(v,tip,new Vector2(1,0),7.5f);
                    return;
                }
                var cord=StoryCord.Hang(tip,lip,sag,19);
                cord.Star(v,4.1f);
                StoryCord.Knot(v,tip,new Vector2(1,0),7.5f);
            }
            if(Down(key))SplitGlove(v);
            if(key=="bandage")return;
            if(key=="staunch"){
                var start=Screen(new Vector2(1169,780));
                var end=Screen(new Vector2(1531,787));
                var mid=Hand(724,825);
                new StoryCord(start,start+new Vector2(112,34),mid+new Vector2(25,8),end)
                    .Strap(v,23,19,true,.76f);
                return;
            }
            else if(Fading(key))Goodbye(v);
            else Wrap(v);
        }
    }
}
