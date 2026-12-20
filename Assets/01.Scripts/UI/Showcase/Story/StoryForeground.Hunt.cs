using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    public sealed partial class StoryForeground
    {
        static string HuntImage(string key)=>key switch{
            "predUnjoined" or "predClasping" or "predSaveGrip"=>key,
            "predMapPoint"=>"predPointing",
            "predShift" or "predLever" or "predSlam"=>"Backdrops/predFirstLever",
            "predBagSide"=>"Backdrops/predSideBare","predPushPalm"=>"predHelp","predRigid"=>"predShudder",
            "predLap"=>"Backdrops/predKnock",
            "predPluck"=>"predPluck","predTornTip"=>"predTornTip",
            "predBark" or "predBarkSplit"=>key,
            "predUndone"=>"predShoulderRip",
            "predRoot" or "predChop" or "predStrain" or "predUncurl" or "predHooked" or "predSplitEdge" or "predOpenEdge"=>"predRootGrip",
            "predDrive" or "predRetract" or "predRestrain"=>"predBarkBlade",
            "predClamp" or "predWithdrawLeft"=>"Backdrops/predBraceBlade",
            "predClampPen"=>"Backdrops/predBreakNib",
            "predNear" or "predBuckle"=>"predScout",
            "predOfferHelp"=>"predHelp",
            "predPinky" or "predSplit" or "predExtended"=>"predBarkPalm",
            "predKnock" or "predHigh"=>"predFinger","predHold" or "predIdleStrap"=>"predFist",
            "predOfferIn" or "predPress" or "predCareHand"=>"predOffer",
            "predLastHold"=>"predLastHold","predLastKnock"=>"predFreeTip",
            "predBlockedTip" or "predBraceTip"=>"predBlockedTip","predRapTip"=>"predFreeTip", "predSlider"=>"predSlider",
            "predBlade" or "predDraw" or "predSheathe" or "predThreat" or "predDrop"=>"steadySword",
            "predCover" or "predMute" or "predUncover"=>"predCover",
            "predDefy" or "predDriveEye" or "predFinishEye" or "predBlind"=>"predLeftStrike",
            "predHesitate" or "predMiss" or "predEdge" or "predLoose" or "predTurn"=>"predGlove",
            "predHeld" or "predCrush"=>"puncture","predTrace"=>"trace","predQuill"=>"predPen",
            "predOwn" or "predFalter"=>"predAssist","predSelf"=>"predLeftNib",
            "predLetter"=>"predLetterProp","predSlide" or "predSetDown" or "predTakeDial"=>"predOffer",
            "predStumble" or "predStep"=>"Backdrops/predPaving",
            "predWalkLeft" or "predWalkRight"=>"predBoot",
            "predCheck"=>"predCaseTop","predReceipt" or "predMark" or "predLiftDial"=>"predCompassDrop",
            "predCot" or "predBandage" or "predRack"=>"predAttendant",
            "predSeat"=>"predCompassDrop","predChair"=>"predStool",
            "predGentle" or "predIdentify" or "predWithdraw"=>"predAssist","predFall"=>"predShoulderRip","predEmpty"=>"predTornSleeve",
            "predGuard" or "predYield"=>"steadySword",
            "predScoutStill"=>"predScoutWalk","predRinse"=>"predWetGlove",
            "predKnot" or "predUntie" or "predLead" or "predSlingBack" or "predSlingFront"=>"wrist",
            "predRightCuff"=>"missedGrip","predLeftCuff" or "predThrough"=>"predPlain","predNeck"=>"predNeck",
            "predWetStrap"=>"predWetStrap",
            "predPage"=>"predPlain",
            "predWrist"=>"wrist","predOne" or "predTwo" or "predThree" or "predClench"=>key,
            "predCompassRoll" or "predCompassSlide"=>"predCompassDrop",
            "predPoint" or "predWarning" or "predParry"=>"steadySword",
            "predReachPocket" or "predPatch"=>"predPlain",
            "predIronGrip" or "predBloodGrip"=>"predSore",
            "predIronTest" or "predBloodTest"=>"predFreeTip",
            "predDiscard"=>"fallingBlade","predReleaseGrip"=>"missedGrip",
            "predClose"=>"fangs",_=>null
        };

        Vector2 nibAt;
        float quillTilt;
        internal void HuntPen(Vector2 tip,float turn,float t,bool still)
        {
            nibAt=tip;
            quillTilt=turn;
            Show("predQuill",t,still);
        }

        internal void HuntLeft(Vector2 tip,float turn,float t,bool still)
        {
            nibAt=tip;quillTilt=turn;
            Show("predSelf",t,still);
        }

        // 손잡이 대신 접점(칼끝, 펜촉, 검지)을 기준으로 돌린다. 화면 아래로 갈수록 조명도 줄어든다.
        static Vector2 SpinAround(Vector2 offset,float degrees)
        {
            float a=degrees*Deg2Rad;
            return new Vector2(offset.x*Cos(a)-offset.y*Sin(a),offset.x*Sin(a)+offset.y*Cos(a));
        }

        static void Joint(VertexHelper v,Rect uv,float x,float y,float w,float ratio,float u,float down,
            float turn,Color tint,float lift=-1)
        {
            float h=w*ratio;
            var center=new Vector2(x,y)+SpinAround(new Vector2((.5f-u)*w,(.5f-down)*h),turn);
            var box=new Rect(center.x-w*.5f,center.y-h*.5f,w,h);
            if(lift>=0){
                var drop=box;
                drop.position+=new Vector2(7+.38f*lift,12+lift);
                Stamp(v,drop,uv,new Color(.028f,.014f,.017f,.51f*(1-.65f*Clamp01(lift/80))),turn);
            }
            Stamp(v,box,uv,tint,turn);
        }

        // 칼이 들어간 자리는 도로 붙지 않는다. 맨 위의 나뭇결과 안쪽 섬유는 깊이가 다르다.
        // 3타에 속이 드러나고 7타에 마지막으로 붙들던 살점이 무너진다.
        static void Trunk(VertexHelper v,float t,float kick)
        {
            const float width=1970,height=width*.563f;
            var center=new Vector2(711,796);
            var bounds=new Rect(center.x-width*.37f,center.y-height*.738f,width,height);
            Stamp(v,new Rect(bounds.x+10,bounds.y+24,width,height),new Rect(0,0,1,1),new Color(.012f,.002f,.008f,.51f));
            int hitCount=0;
            float open=0,fall=0;
            foreach(var b in HuntShot.Blows){
                float age=t-b.at;
                if(age<0)break;
                open+=b.force*Ease(age,0,.089f);
                fall+=b.force*Ease(age,.024f,.27f);
                hitCount++;
            }
            bool struck=hitCount!=0;
            var blow=HuntShot.Blows[Max(0,hitCount-1)];
            var cut=HuntShot.BitePoint(blow.point,18+blow.turn);
            float shock=struck?kick:0;
            float split=Ease(t,HuntShot.RootOpens,HuntShot.RootOpens+.103f);
            float collapse=Ease(t,HuntShot.LastBlow,HuntShot.LastBlow+.245f);
            float damp=struck?Exp(-Max(0,t-blow.at)*10):0;
            float suction=struck?damp*Sin(Max(0,t-blow.at)*36):0;
            // 원근 투영. 칼날 바로 밑은 먼저 내려앉고 양쪽의 갈라진 테두리는 뒤늦게 뒤집힌다.
            const int cols=55,rows=37;
            int start=v.currentVertCount;
            for(int j=0;j<=rows;j++){
                float d=j/(float)rows;
                for(int i=0;i<=cols;i++){
                    float u=i/(float)cols;
                    float x=bounds.x+width*u,y=bounds.y+height*d;
                    float along=(x-729)*.8346f+(y-802)*.5508f;
                    float across=(y-802)*.8346f-(x-729)*.5508f;
                    float extent=1-Ease(Abs(along),58,316);
                    float pocket=extent*(1-Ease(Abs(across),3,94));
                    float edge=extent*Pulse(Abs(across),66,37);
                    float impulse=shock*Pulse(x-cut.x,0,174)*Pulse(y-cut.y,0,147);
                    float lip=(open*2.1f+4*split+7*collapse+9*impulse+4*suction)*edge;
                    float z=lip-(4.5f*fall+20*collapse+31*impulse)*pocket;
                    float k=1560/(1560-z);
                    float bend=lip*Clamp(across/29,-1,1);
                    var p=new Vector2(960+(x-960)*k-.551f*bend+3*shock,
                        540+(y-540)*k+.835f*bend+6*shock+14*impulse+pocket*(2.1f*fall+14*collapse));
                    float shade=(1-.33f*Ease(p.y,726,1200))*(1-(.054f*open+.2f*collapse)*pocket);
                    float glint=edge*(.025f*open+.27f*impulse+.07f*suction);
                    var tint=new Color(.97f*shade+glint,.912f*shade+.26f*glint,.94f*shade+.088f*glint);
                    v.AddVert(new Vector3(p.x-960,540-p.y),tint,new Vector2(u,1-d));
                    if(j==0 || i==0)continue;
                    int k0=start+j*(cols+1)+i;
                    v.AddTriangle(k0-cols-2,k0-1,k0);v.AddTriangle(k0-cols-2,k0,k0-cols-1);
                }
            }
        }

        // 같은 검의 두 접촉면에서 칼끝을 비스듬히 가린다. 몸통과 손등 모두 관통한 길이만큼 날이 짧아진다.
        enum BladePart { Whole, Edge, Grip }
        // 두 자세의 손잡이 끝을 고정한다. 펼친 손만 이 축에 맞추며 검과 가드는 바뀌지 않는다.
        const float HandTurn=-3.58f,RootWidth=1648;
        static readonly Vector2 Pommel=new Vector2(1274,115);
        internal static readonly Vector2 PinkyPrick=(Pommel+SpinAround(new Vector2(811,274)-Pommel,HandTurn)
            -new Vector2(.23f*1670,.995f*941))*(RootWidth/1670);
        static void EmbeddedBlade(VertexHelper v,Rect uv,Vector2 tip,float tilt,float width,float depth,Color tint,
            float point=.225f,BladePart part=BladePart.Whole)
        {
            float height=width*.563f;
            if(depth<.1f && part==BladePart.Whole){
                Joint(v,uv,tip.x,tip.y,width,.563f,point,.995f,tilt,tint);
                return;
            }
            var right=SpinAround(new Vector2(width,0),tilt);
            var down=SpinAround(new Vector2(0,height),tilt);
            var corner=tip-right*point-down*.995f;
            // 손목이 돌아가도 잘린 단면은 뿌리의 사선과 일치한다.
            float dx=HuntShot.CrossBark(right),dy=HuntShot.CrossBark(down);
            float left=Clamp01(.995f+(point*dx-depth)/Max(1,dy));
            float bottom=Clamp01(point-(depth+.005f*dy)/Min(-1,dx));
            float Shade(float py)=>1-.54f*Ease(py,660,1130);
            int start=v.currentVertCount;
            void Put(float u,float d,float shade){
                var p=corner+right*u+down*d;
                if(part==BladePart.Grip){
                    var sample=Pommel+SpinAround(new Vector2(u*1670,d*941)-Pommel,-HandTurn);
                    u=sample.x/1670;d=sample.y/942;
                }
                v.AddVert(new Vector3(p.x-960,540-p.y),
                    new Color(tint.r*shade,tint.g*shade,tint.b*shade,tint.a),new Vector2(uv.x+u*uv.width,uv.yMax-d*uv.height));
            }
            float a=Shade(corner.y),b=Shade(corner.y+down.y),c=Shade(corner.y+right.y+down.y);
            if(part!=BladePart.Whole){
                // 가드 등선을 따라 두 소재를 나누고 팔 아래의 빈 영역에서 수직으로 끝낸다.
                const float top=.279f,side=.636f,join=.603f;
                float head=Shade(corner.y+top*right.y);
                float elbow=Shade(corner.y+side*right.y+join*down.y);
                float hem=Shade(corner.y+side*right.y+down.y);
                if(part==BladePart.Grip){
                    Put(1,0,Shade(corner.y+right.y));Put(top,0,head);Put(side,join,elbow);
                    Put(side,1,hem);Put(1,1,c);
                }else{
                    if(depth<.1f){left=1;bottom=0;}
                    Put(top,0,head);Put(0,0,a);Put(0,left,Lerp(a,b,left));Put(bottom,1,Lerp(b,c,bottom));
                    Put(side,1,hem);Put(side,join,elbow);
                }
                for(int n=start+1;n<v.currentVertCount-1;n++)v.AddTriangle(start,n,n+1);
                return;
            }
            Put(0,0,a);Put(0,left,Lerp(a,b,left));Put(bottom,1,Lerp(b,c,bottom));
            Put(1,1,c);Put(1,0,Shade(corner.y+right.y));
            for(int n=1;n<=3;n++)v.AddTriangle(start,start+n,start+n+1);
        }

        // 9층. 뚜껑의 윗단을 경첩 축으로 삼는다. 가장자리가 먼저 보이고 닫힐 때 유리 위에 그림자가 맺힌다.
        static void CheckLid(VertexHelper v,float t,bool still)
        {
            float open=still?0:Ease(t,.166f,.454f)-Ease(t,1.01f,1.274f);
            float catchBack=still?0:Pulse(t,.483f,.049f)*.043f+Pulse(t,1.321f,.041f)*.026f;
            float angle=(102*open+103*catchBack)*Deg2Rad;
            float ca=Cos(angle),sa=Sin(angle);
            const float diameter=481,ax=967,ay=284;
            var shadow=new Rect(ax-237,273+28*sa,diameter+8,diameter+6);
            float alpha=.73f-.71f*open;
            Stamp(v,shadow,new Rect(0,0,1,1),new Color(.023f,.002f,.001f,alpha));
            // 곡면의 앞뒷면에 반사되는 빛의 방향이 다르다.
            void Face(float edge,bool bevel)
            {
                const int cols=9,rows=16;
                for(int j=0;j<=rows;j++){
                    float d=j/(float)rows;
                    float a=(d-.037f)*diameter;
                    float z=sa*a+edge*ca;
                    float k=1470/(1470-z);
                    float y=540+(ay-540+a*ca-edge*sa)*k;
                    float gleam=still?0:Pulse(t,.306f,.088f)+Pulse(t,1.155f,.062f);
                    for(int i=0;i<=cols;i++){
                        float u=i/(float)cols;
                        float x=960+(ax-960+(u-.496f)*diameter)*k;
                        float streak=Pulse(u+.27f*d,.19f+open*.91f,.138f)*gleam;
                        var light=Clamp01(.83f-.16f*u+.29f*streak-.17f*sa);
                        var tint=bevel ? new Color(.27f+.59f*streak,.19f+.44f*streak,.13f) :
                            ca<=0?new Color(.52f,.49f,.48f):new Color(light+.13f,light+.11f,light+.05f);
                        int ix=v.currentVertCount;
                        v.AddVert(new Vector3(x-960,540-y),tint,new Vector2(u,1-d));
                        if(i==0||j==0)continue;
                        v.AddTriangle(ix-cols-2,ix-1,ix);v.AddTriangle(ix-cols-2,ix,ix-cols-1);
                    }
                }
            }
            Face(ca<0?8:-8,true);
            Face(0,false);
        }

        static void SlideLetter(VertexHelper v,Rect uv,float t,bool hand)
        {
            float ready=Ease(t,.035f,.45f);
            float tug=Ease(t,.634f,.99f);
            float drag=Ease(t,.915f,1.171f);
            float stop=Pulse(t,1.043f,.07f);
            float back=Ease(t,1.075f,1.735f);
            if(hand){
                // 집으러 갔다가 검지 끝이 닿자마자 반대 방향으로 민다.
                float x=1366+429*(1-ready)-498*tug-38*drag+1227*back;
                float y=611+481*(1-ready)-145*tug-25*drag+694*back;
                Joint(v,uv,x,y,1490,2f/3f,.084f,.41f,9.6f+4.2f*tug-2*stop+7*back,
                    new Color(.89f,.82f,.96f),38*(1-ready)+45*back);
            }else{
                float w=1155-210*tug-34*drag;
                float tilt=-7.43f*tug-2.24f*drag+.47f*stop;
                Joint(v,uv,938-397*tug-56*drag+5*stop,585-149*tug-12*drag,w,.5628f,.5f,.5f,tilt,
                    new Color(.96f,.94f,.88f),1.3f+4.1f*Sin(PI*tug));
            }
        }

        // 12층. 나침반을 내려놓은 뒤 손만 물린다. 이름과 물건이 같은 페이지에 남는다.
        static void PutDown(VertexHelper v,Rect uv,float t,bool hand)
        {
            float reach=Ease(t,.068f,.79f),err=1-reach;
            float settle=Pulse(t,.849f,.052f);
            float slip=Ease(t,.8f,.97f);
            float pull=Ease(t,.97f,1.6f);
            float lift=err*87+9*settle;
            float x=1529+729*err-24*slip;
            float y=767+235*err-lift+8*slip;
            if(hand){
                if(pull<1)Joint(v,uv,x-152+991*pull,y-47+416*pull,1377,2f/3f,.084f,.41f,
                    15-9*pull-3*settle,new Color(.87f,.81f,.84f),lift+6+33*pull);
            }else{
                Joint(v,uv,x,y,624+103*err,.563f,.541f,.668f,13*err+2*settle-3*slip,
                    new Color(.96f,.89f,.83f),lift+1.5f);
            }
        }

        // 포식 뒤. 수색대원이 닿기 직전 멈추는 손. 10층에 다친 손가락 둘은 아직 펴지지 않는다.
        static void Recognize(VertexHelper v,Rect uv,float t,bool withdraw)
        {
            float enter=withdraw?1:Ease(t,.08f,.81f);
            float leave=withdraw?Ease(t,.55f,1.26f):0;
            float startle=withdraw?Pulse(t,.525f,.081f):0;
            float reach=enter-leave;
            if(reach<=0)return;
            float x=861+486*(1-reach)+23*startle;
            float y=742-838*(1-reach)-47*startle;
            float lift=12+51*(1-reach);
            Joint(v,uv,x,y,1022,.859f,.332f,.978f,1.4f+4*(1-reach)-3*startle,
                new Color(.89f,.83f,.77f),lift);
        }

        static void MissGround(VertexHelper v,Rect uv,float t,bool still)
        {
            float swing=Ease(t,.012f,.174f);
            float rebound=Pulse(t,.248f,.079f);
            float settle=Ease(t,.201f,.634f);
            float tryAgain=still?0:Pulse(t,1.18f,.25f);
            float y=701+311*(1-swing)-76*rebound+24*settle-56*tryAgain;
            float x=993+1195*(1-swing)+147*settle-37*tryAgain;
            float roll=14.4f+4*rebound-3.8f*settle+2.09f*tryAgain;
            Joint(v,uv,x,y,1683,.5628f,.287f,.55f,roll,new Color(.82f,.82f,.93f),1+45*tryAgain+55*rebound);
        }

        // 손등의 상처가 회전축이다. 빼는 동안에는 날이 드러난 뒤에 손이 바깥쪽으로 빠진다.
        static Vector2 SwordBase(VertexHelper v,Rect uv,Vector2 gash,float angle,float drive,float alpha)
        {
            var along=HuntShot.Steel(angle);
            Vector2 inside=-along*(94*drive);
            var free=gash+inside;
            EmbeddedBlade(v,uv,free,angle,2315,HuntShot.CrossBark(inside),new Color(.91f,.89f,.98f,alpha));
            return free;
        }

        // 손과 칼을 함께 회전시킨다. 닿은 뒤에는 관통한 부분만 눈의 접평면 아래로 가린다.
        static void LeftBlade(VertexHelper v,float t,string key,bool still)
        {
            var b=new HuntShot.Struggle(key,t,still);
            if(key=="predBlind" && (still || t>.55f))return;
            var edge=b.tip;
            float bank=b.angle,sink=b.sink;
            const float h=925,w=h*2,u=.7427f,tip=.998f;
            var tint=new Color(.92f,.865f,.91f);
            if(sink<=.1f && b.cuts==0){
                Joint(v,new Rect(0,0,1,1),edge.x,edge.y,w,h/w,u,tip,bank,tint);
            }else{
                // 검의 원근과 손목은 유지한다. 날이 들어간 깊이에 따라 가장자리만 불규칙하게 가린다.
                var across=SpinAround(Vector2.right,bank);
                var along=new Vector2(-across.y,across.x);
                float pressure=Ease(sink,0,63);
                const int strips=16, rows=12;
                int start=v.currentVertCount;
                for(int col=0;col<=strips;col++){
                    float x=col==0?-u*w:col==strips?(1-u)*w:(col-strips*.5f)*9;
                    float notch=Min(1,Abs(x)*.022f);
                    float lip=pressure*(4.2f*Sin(.11f*x)+2*Sin(.33f*x)+8*notch*notch-5);
                    float top=sink-tip*h;
                    for(int row=0;row<rows;row++){
                        float z=row switch{0=>top,1=>-399,2=>-336,3=>-298,4=>-224,5=>-165,6=>-130,
                            7=>-69,8=>-34,9=>-15,10=>-5,_=>Lerp(0,3,pressure)};
                        float y=z-lip*Ease(z,-32,0);
                        var pt=edge+across*x+along*y;
                        float stain=pressure*Ease(z,-81,-14);
                        float gleam=pressure*Ease(z,-22,-15)*(1-Ease(z,-15,-5));
                        float trace=Ease(b.stained-sink+y+7*Sin(x*.16f),-14,27)*(1-Ease(Abs(x),44,61));
                        var cold=Color.Lerp(tint,new Color(.69f,.167f,.166f),.91f*trace);
                        var color=Color.Lerp(cold,new Color(.55f,.089f,.084f),stain);
                        color.r+=gleam*.18f;
                        float falloff=(1-.54f*Ease(pt.y,660,1130))*(1-pressure*.92f*Ease(z,-24,1));
                        color*=falloff;
                        color.a=1-pressure*Ease(z,-8,3);
                        v.AddVert(new Vector3(pt.x-960,540-pt.y),color,new Vector2(u+x/w,1-tip+(sink-y)/h));
                        if(col==0||row==0)continue;
                        int n=start+col*rows+row;
                        v.AddTriangle(n-rows-1,n-rows,n);
                        v.AddTriangle(n-rows-1,n,n-1);
                    }
                }
            }
        }

        // 검이 비틀릴 때 손목도 같은 축을 따른다. 왼손은 수색대원 쪽으로 내려가지 않는다.
        static void CatchSword(VertexHelper v,Rect uv,float t,bool still,bool blade,bool release)
        {
            float turn=still || release?0:3.3f*Pulse(t,.41f,.12f)-2.6f*Pulse(t,.69f,.15f)
                +Sin(19*t)*.63f+Sin(5*t)*.53f;
            float draw=release?Ease(t,HuntShot.Pull-.032f,.494f):0;
            float pull=release?Pulse(t,HuntShot.Pull,.057f):0;
            var point=HuntShot.EntryPoint(false,release?t:0,still,0);
            point+=new Vector2(984*draw+188*draw*draw,-590*draw-13*pull);
            float angle=19+7.1f*draw+turn+.83f*pull;
            float alpha=1-Ease(draw,.65f,.99f);
            float depth=release?1-Ease(t,.057f,HuntShot.Pull):1;
            if(blade){
                SwordBase(v,uv,point,angle,depth,1);
                return;
            }
            var wrist=point-HuntShot.Steel(angle)*(94*depth)+SpinAround(new Vector2(1118,-632),angle);
            float reach=still || release?1:Ease(t,.03f,.30f);
            float bump=release?0:Pulse(t,.275f,.07f);
            wrist+=new Vector2(-1150,992)*(1-reach)+new Vector2(12,18)*bump;
            Joint(v,uv,wrist.x,wrist.y,1720,.5628f,.841f,.44f,-17+turn-7*draw-13*(1-reach),
                new Color(.81f,.77f,.84f,alpha),7+58*(1-reach));
        }

        void HuntMesh(VertexHelper v,float t,Rect uv)
        {
            float flicker=reduced?0:Sin(t*16)*Sin(t*2.8f);
            switch(shot){
                case "predBark":case "predBarkSplit":{
                    Trunk(v,reduced && shot=="predBark"?0:t,reduced?0:tug);
                    break;
                }
                case "predUndone":{
                    if(reduced)return;
                    float outwards=Ease(t,.42f,.91f);
                    float whip=Ease(t,.04f,.32f);
                    Joint(v,uv,1143+161*whip+758*outwards,732-166*whip+532*outwards,
                        1500,.563f,.26f,.46f,21-28*whip+31*outwards,new Color(.94f,.82f,.8f));
                    break;
                }
                case "predUnjoined":case "predClasping":case "predSaveGrip":RescueGrip(v,t,uv,shot);break;
                case "predShift":case "predLever":case "predSlam":{
                    TipBuckle(v,new LeverPose(t,shot=="predLever",shot=="predSlam"));
                    break;
                }
                case "predBagSide":case "predRigid":case "predPushPalm":{
                    var pose=new LeverPose(t,tug==1,tug==2);
                    if(shot=="predBagSide")BagAtKnee(v,pose);
                    else if(shot=="predPushPalm")TouchLeather(v,pose,uv,t);
                    else HandFlinches(v,pose,t);
                    break;
                }
                case "predMapPoint":FingerOnMap(v,uv,t);break;
                case "predStumble":case "predStep":case "predWalkLeft":case "predWalkRight":
                    Stagger(v,t,shot is "predStep" or "predWalkLeft",shot is "predStumble" or "predStep");break;
                case "predIronGrip":case "predBloodGrip":case "predIronTest":case "predBloodTest":{
                    var arm=new HuntShot.WhiteKnuckles(t,shot is "predBloodGrip" or "predBloodTest",tug,reduced);
                    if(shot is "predBloodGrip" or "predIronGrip"){
                        Joint(v,uv,arm.seam.x,arm.seam.y,2384,.5628f,.566f,.337f,arm.angle,new Color(.947f,.88f,.945f),84);
                        break;
                    }
                    float push=arm.pressure,peel=arm.peel;
                    float away=1-Ease(arm.weight,.16f,1)+peel;
                    if(away>.999f)break;
                    var at=arm.seam+new Vector2(-251*(1-push)-1110*away-28*arm.recoil,217*(1-push)+584*away+5*arm.recoil);
                    Joint(v,uv,at.x,at.y,1622,941/1671f,.938f,.441f,-24.91f+4.9f*push-2*away,
                        new Color(.956f,.86f,.899f),28*(1-push)+7);
                    break;
                }
                case "predChair":Stool(v,uv,t,reduced);break;
                case "predCot":case "predBandage":case "predRack":WardHand(v,t,shot,reduced);break;
                case "predSeat":case "predGentle":WardCompass(v,uv,t,shot=="predGentle",reduced);break;
                case "predScoutStill":ScoutStill(v);break;
                case "predRinse":case "predWaterLoop":case "predWipe":Rinse(v,uv,t,shot,reduced);break;
                case "predKnot":case "predUntie":case "predLead":case "predRightCuff":case "predLeftCuff":
                    Unwrap(v,uv,shot=="predKnot" || shot!="predUntie" && tug==1?0:t,shot);
                    break;
                case "predSlingBack":case "predSlingFront":case "predThrough":case "predNeck":
                    RoadArm(v,uv,t,shot,tug,reduced);break;
                case "predLap":LapBelt(v,t);break;
                case "predTornTip":{
                    var point=HuntShot.CaughtRight(t,out float turn);
                    Joint(v,uv,point.x,point.y,2240,.5628f,.431f,.501f,turn+26.5f,new Color(.81f,.79f,.88f),13+17*HuntShot.PullStrength(t));
                    break;
                }
                case "predPluck":{
                    if(reduced || t>=2.245f)break;
                    var p=HuntShot.PullThorn(t,out float turn);
                    float lift=14+85*(1-Ease(t,.11f,.44f))+Pulse(t,.623f,.12f)*12+76*Ease(t,1.042f,1.36f);
                    Joint(v,uv,p.x,p.y,1080,.666667f,.952f,.391f,turn,new Color(.91f,.89f,.98f),lift);
                    break;
                }
                case "predLetter":case "predSlide":SlideLetter(v,uv,t,shot=="predSlide");break;
                case "predCheck":CheckLid(v,t,reduced);break;
                case "predLiftDial":case "predTakeDial":{
                    float reach=Ease(t,.39f,.87f),lift=Ease(t,.91f,1.16f),pull=Ease(t,1.03f,1.66f);
                    float x=1505-39*lift+393*pull,y=775-38*lift+633*pull*pull;
                    float angle=-3+8*lift+16*pull;
                    if(shot=="predTakeDial"){
                        if(reach>0 && pull<1)Joint(v,uv,x-152+925*(1-reach)+35*pull,y-47+425*(1-reach)-25*lift,
                            1377+129*pull,2f/3f,.084f,.41f,5+10*reach+8*lift+12*pull,
                            new Color(.87f,.81f,.84f),6+41*(1-reach)+23*lift);
                    }else if(pull<1)Joint(v,uv,x,y,624+46*lift+60*pull,.563f,.541f,.668f,angle,
                        new Color(.96f,.89f,.83f),1.5f+21*lift);
                    break;
                }
                case "predReceipt":case "predMark":case "predSetDown":PutDown(v,uv,t,shot=="predSetDown");break;
                case "predIdentify":case "predWithdraw":Recognize(v,uv,t,shot=="predWithdraw");break;
                case "predEmpty":CutSleeve(v,uv,t,reduced);break;
                case "predFall":MissGround(v,uv,t,reduced);break;
                case "predRoot":case "predChop":case "predStrain":case "predPinky":case "predUncurl":case "predHooked":case "predExtended":case "predSplit":
                case "predOpenEdge":case "predSplitEdge":{
                    var pose=shot switch{"predOpenEdge"=>"predPinky","predSplitEdge"=>"predSplit",_=>shot};
                    var part=shot is "predOpenEdge" or "predSplitEdge"?BladePart.Edge:
                        shot is "predPinky" or "predExtended" or "predSplit"?BladePart.Grip:BladePart.Whole;
                    HuntShot.CutPose(pose,t,out var tip,out float angle);
                    var light=part==BladePart.Grip?new Color(.81f,.75f,.76f):new Color(.89f,.86f,.88f);
                    EmbeddedBlade(v,uv,tip,angle,RootWidth,HuntShot.RootDepth(tip),light,.23f,part);
                    break;
                }
                case "predWrist":case "predOne":case "predTwo":case "predThree":case "predClench":{
                    float pull=Ease(t,.07f,.23f)-.25f*Ease(t,.24f,.4f);
                    float clench=Ease(t,.37f,.87f)+.39f*Ease(t,1.11f,1.18f);
                    float thumb=Pulse(t,.41f,.05f)+Pulse(t,.55f,.045f)+Pulse(t,.715f,.043f)+2.31f*Pulse(t,1.171f,.061f);
                    float strain=reduced?0:Sin(t*55)*Exp(-Abs(t-.94f)*6);
                    float breathe=reduced?0:Sin(t*1.9f)*5;
                    var tint=new Color(.99f,.95f-.052f*clench,.93f-.065f*clench);
                    Joint(v,uv,1101-127*pull+4*strain-15*thumb,781-97*pull+7*clench+5*thumb+breathe,2120,.5628f,.528f,.623f,
                        -3.65f+pull*3.9f+clench*1.85f+strain*.4f+.83f*thumb,tint);
                    break;
                }
                case "predGuard":case "predYield":{
                    HuntShot.BladePose(shot,t,reduced,out var guard,out var angle);
                    float glint=reduced || shot=="predYield"?0:Pulse(t,.221f,.095f);
                    Joint(v,uv,guard.x,guard.y,HuntShot.GuardWidth,941f/1672,.59f,.53f,angle,
                        new Color(.84f+.16f*glint,.866f+.13f*glint,.98f));
                    break;
                }
                case "predPatch":{
                    float enter=Ease(t,.069f,.71f);
                    if(enter==0)break;
                    float twist=Ease(t,.542f,1.31f);
                    float lean=reduced?0:4*Cos(t*3.13f)-1.74f*Sin(t*7.63f);
                    Joint(v,uv,811-278*(1-enter)+97*twist,779+612*(1-enter)-61*twist+lean,
                        1441,.5628f,.683f,.491f,-8-7*enter+15*twist,new Color(.79f,.77f,.94f),26);
                    break;
                }
                case "predParry":case "predReachPocket":{
                    float stop=Pulse(t,.542f,.062f);
                    if(shot=="predReachPocket"){
                        float l=Ease(t,.008f,.535f);
                        float flee=Ease(t,.533f,.829f);
                        float x=672-332*(1-l)-233*flee;
                        float y=577+696*(1-l)+845*flee+5*stop;
                        Joint(v,uv,x,y,1388,.5628f,.802f,.219f,7-9*l+12*flee,new Color(.74f,.79f,.98f));
                    }else{
                        float bat=Ease(t,.345f,.526f);
                        if(bat<.01f)break;
                        float outOfView=Ease(t,.64f,1.18f);
                        float x=1641+420*(1-bat)+218*outOfView;
                        float y=684+712*(1-bat)+653*outOfView+34*stop;
                        Joint(v,uv,x,y,1743,.5628f,.591f,.53f,-10-29*(1-bat)+12*outOfView-3.1f*stop,new Color(.91f,.89f,.98f));
                    }
                    break;
                }
                case "predPoint":case "predWarning":case "predDiscard":case "predReleaseGrip":{
                    bool point=shot=="predPoint";
                    bool drop=shot=="predDiscard" || shot=="predReleaseGrip";
                    float inHand=drop?1:Ease(t,.025f,.59f);
                    float release=drop?Ease(t,.13f,.25f):0;
                    float app=point?1-Ease(t,1.15f,1.81f):1;
                    float grip=point?inHand*app:inHand;
                    if(grip<=0)break;
                    float shiver=point?0:2.1f*flicker+1.5f*Sin(44*t);
                    float tilt=point?9:-12;
                    float x=(point?1746:1543)+397*(1-grip);
                    float y=(point?742:690)+705*(1-grip);
                    float reach=point?1427:1619;
                    float angle=tilt*grip-26*(1-grip)+shiver*.2f;
                    if(shot=="predWarning" && !reduced){
                        // 손아귀는 걸린 채로 어깨가 먼저 틀어진다. 검과 손목은 한 축을 지킨다.
                        float turn=Ease(t,.27f,.86f),stop=Pulse(t,.86f,.106f);
                        float lag=1-turn;
                        x+=191*lag-12*stop;
                        y+=41*lag-7*stop;
                        angle+=13*lag-.83f*stop;
                    }
                    if(shot=="predDiscard"){
                        float f=Clamp01((t-.184f)/.411f);
                        if(f<1)Joint(v,uv,x-271*f,y+604*f*f,reach,.5628f,.59f,.53f,angle-34*f,Color.white);
                        break;
                    }
                    bool loose=shot=="predReleaseGrip";
                    if(loose && release<.4f)break;
                    if(loose){
                        float dropHand=Ease(t,.35f,.94f);
                        x+=108*dropHand;y+=486*dropHand;
                        angle-=22*dropHand;
                    }
                    Joint(v,uv,x,y+shiver,reach,.5628f,.59f,.53f,angle,new Color(.91f,.92f,1));
                    break;
                }
                case "predCompassSlide":{
                    float skid=Ease(t,.16f,1.032f);
                    float arrest=Pulse(t,1.057f,.071f);
                    float knock=Pulse(t,.592f,.084f);
                    float lift=Sin(PI*skid)*11+knock*22;
                    float x=503+729*skid+29*knock+5*arrest;
                    float y=675+152*skid-lift+3*arrest;
                    float w=362+231*skid;
                    float tilt=11*(1-skid)+2.4f*knock-3*arrest;
                    if(t<.16f)break;
                    Joint(v,uv,x,y,w,.563f,.552f,.915f,tilt,new Color(.761f,.752f,.81f,Ease(t,.16f,.364f)),lift);
                    break;
                }
                case "predCompassRoll":{
                    float fall=Clamp01((t-.062f)/.417f);
                    float first=Clamp01((t-.479f)/.234f);
                    float second=Clamp01((t-.713f)/.132f);
                    float settle=Ease(t,.81f,1.19f);
                    float x=802+302*fall+84*first+35*second+8*settle;
                    float lift=(1-fall*fall)*1084+367*first*(1-first)+97*second*(1-second);
                    float y=805-lift;
                    float turn=-64*(1-fall)+13*Sin(PI*first)-6*Sin(PI*second)+
                        (1-settle)*Sin(36*(t-.848f))*second*4.6f;
                    if(!reduced && t<.06f)break;
                    Joint(v,uv,x,y,708-114*fall,.563f,.552f,.915f,turn,new Color(.82f,.8f,.79f),Min(lift,92));
                    break;
                }
                case "predSkid":StoryAir.MissedStroke(v,t);break;
                case "predSeal":StoryAir.SealTeeth(v,t);break;
                case "predSlider":{
                    Vector2 pivot=StoryAir.SliderPos(t);
                    if(pivot.x< -66)break;
                    float swing=-7-16*Ease(t,.11f,.39f)+19*Ease(t,.52f,.93f)+1.7f*Sin(t*51);
                    Joint(v,uv,pivot.x,pivot.y,219,1.429f,.472f,.214f,swing,new Color(.86f,.72f,.72f),4);
                    break;
                }
                case "predLastKnock":case "predLastHold":{
                    // 지퍼가 움직여도 약속한 답을 보낼 수 없다. 흔들림을 포함한 재생을 하지 않는다.
                    var shade=new Color(.77f,.595f,.618f);
                    if(shot=="predLastHold")
                        Joint(v,uv,976,626,1550,.563f,.825f,.22f,1.4f,shade);
                    else
                        Joint(v,uv,858,731,1328,.563f,.933f,.425f,-5,shade);
                    break;
                }
                case "predCareHand":{
                    float extend=Ease(t,.037f,.67f),flinch=Ease(t,.812f,.941f);
                    float back=Ease(t,1.24f,2.03f),pause=Pulse(t,.776f,.082f);
                    float x=2121-1064*extend+156*flinch+960*back+8*pause;
                    float y=932-291*extend-47*flinch+581*back-90*Sin(PI*extend)+3*flicker;
                    Joint(v,uv,x,y,1097,2f/3f,.084f,.41f,7-6*extend+10*flinch,
                        new Color(.77f,.72f,.81f),14+59*(1-extend+back));
                    break;
                }
                case "predBraceTip":case "predBlockedTip":case "predRapTip":{
                    bool first=shot=="predBraceTip",opens=shot=="predRapTip";
                    float launch=first?Ease(t,.04f,.67f):1;
                    float fail=shot=="predBlockedTip" && !reduced?Pulse(t,.43f,.29f)+.41f*Pulse(t,.82f,.21f):0;
                    float press=opens && !reduced?Pulse(t,.497f,.068f):0;
                    float rise=opens?Ease(t,.04f,.31f):0;
                    float slide=opens?Ease(t,.16f,.47f):0;
                    float stun=opens?Ease(t,.64f,1.02f):0;
                    float shake=reduced?0:(.2f+fail)*Sin(t*51);
                    // 검지가 펴져야만 닿는 거리다. 못 펴면 주먹이 떨리다 멎는다.
                    float x=1031-437*(1-launch)+57*slide-26*stun+59*fail+6*shake;
                    float y=487+341*(1-launch)-14*rise+44*press+9*shake+6*fail;
                    if(opens && !reduced){
                        float touch=HuntContact.Finger(t);
                        x+=3*touch;
                        y+=16*touch;
                    }
                    float turn=4-14*(1-launch)-1.4f*rise+3.8f*press-3*stun+.81f*shake;
                    Joint(v,uv,x,y,1514,.563f,.939f,.427f,turn,
                        new Color(.65f+.14f*press,.68f,.81f),3+26*(1-launch)+12*(1-press)*rise);
                    break;
                }
                case "predOfferIn":case "predPress":{
                    bool push=shot=="predPress";
                    float reach=push || reduced?1:Ease(t,.08f,.91f);
                    float r=1-reach;
                    float close=push?Ease(t,0,HuntShot.FirstPress):0;
                    float hover=reduced?0:Sin(t*3.6f)*3+2*flicker;
                    // 오른손 검지에서 시작해 중지, 마지막으로 엄지로 무게가 넘어간다.
                    float x=780+1136*r-63*close;
                    float y=517+363*r-137*Sin(PI*r)+hover+194*close;
                    Joint(v,uv,x,y,1406,.666667f,.084f,.41f,-5+r*23-11*close,
                        new Color(.95f,.93f,.91f),15+35*r);
                    break;
                }
                case "predHold":case "predIdleStrap":{
                    float dt=shot=="predIdleStrap"?0:t;
                    float seize=shot=="predIdleStrap"?0:reduced?1:Ease(dt,.108f,.47f)*(1-.89f*Ease(dt,.97f,1.23f));
                    float pull=Pulse(dt,.54f,.13f);
                    float twitch=reduced?0:Sin(dt*26)*pull;
                    // 끈이 버클에서 빠지지 않도록 스트랩 끝을 회전축으로 쓴다.
                    Joint(v,uv,457+15*seize,682+18*seize,1832,.563f,.173f,.828f,16-11.8f*seize+2*twitch,new Color(.84f,.885f,.957f),4+12*seize);
                    break;
                }
                case "predKnock":case "predHigh":{
                    float n=HuntShot.Knock(t);
                    float lift=shot=="predHigh"?1:reduced?0:1-n;
                    Joint(v,uv,456+17*lift,693-115*lift,2052,.5625f,.128f,.706f,5*lift,new Color(.89f,.885f,.957f),42*lift);
                    break;
                }
                case "predOfferHelp":{
                    float h=reduced?1:Ease(t,.028f,.778f);
                    if(h<=0)break;
                    float reach=Pulse(t,.634f,.139f);
                    float tremor=reduced?0:Sin(t*14)*1.51f+3*Sin(t*3.23f);
                    Joint(v,uv,1129-336*(1-h)+18*reach,484+715*(1-h)-13*reach+tremor,
                        1522,.5628f,.737f,.107f,-7+6*h,new Color(.78f,.75f,.86f));
                    break;
                }
                case "predNear":case "predBuckle":{
                    // 녹색 소매는 왼쪽에서 이어지고 검과 버클은 끝까지 오른쪽에 있다.
                    bool close=shot=="predBuckle";
                    float entry=close||reduced?1:Ease(t,0,.53f);
                    float lean=close?Ease(t,.032f,.37f):0;
                    float jolt=close?Pulse(t,.39f,.076f):0;
                    float x=1172+89*lean-235*(1-entry)-9*jolt;
                    float y=628+61*lean-137*(1-entry)+3*flicker-7*jolt;
                    Joint(v,uv,x,y,1574,941f/1672,.909f,.875f,1.6f+lean*3.2f-6*(1-entry),
                        new Color(.94f,1,.945f),18*(1-lean));
                    break;
                }
                case "predRestrain":case "predClamp":case "predWithdrawLeft":
                    CatchSword(v,uv,t,reduced,shot=="predRestrain",shot=="predWithdrawLeft");
                    break;
                case "predClampPen":{
                    float meet=Ease(t,.026f,.397f);
                    float force=Ease(t,.39f,.54f),slide=Ease(t,.54f,.7f),hit=Pulse(t,.54f,.05f);
                    float x=384+1168*meet-48*slide+10*hit,y=779-114*Sin(PI*meet)+68*force+28*slide;
                    Joint(v,uv,x,y,1220,.5628f,.79f,.438f,-19+12*meet+4*force,
                        new Color(.9f,.77f,.68f),9+67*Sin(PI*meet));
                    break;
                }
                case "predDrive":case "predRetract":{
                    bool drive=shot=="predDrive";
                    if(drive && !reduced && t<HuntShot.Flash)break;
                    float cast=Clamp01((t-HuntShot.Flash-.016f)/(HuntShot.Pin-HuntShot.Flash-.016f));
                    float draw=drive?1-cast*cast:Ease(t,HuntShot.Pull-.032f,.494f);
                    float strike=drive?Pulse(t,HuntShot.Pin,.033f):-Pulse(t,HuntShot.Pull,.057f);
                    float twist=drive?flicker*1.33f+tug:0;
                    if(!drive && t>.583f)break;
                    var point=HuntShot.EntryPoint(drive,t,reduced,tug);
                    float x=point.x+984*draw+188*draw*draw;
                    float y=point.y-590*draw+(drive?4:13)*strike;
                    float angle=19+7.1f*draw+twist-.83f*strike;
                    float depth=drive?Ease(t,HuntShot.Pin-.012f,HuntShot.Pin+.049f):1-Ease(t,.057f,HuntShot.Pull);
                    SwordBase(v,uv,new Vector2(x,y),angle,depth,drive?1:1-Ease(t,.36f,.53f));
                    break;
                }
                case "predBlade":case "predDraw":case "predSheathe":case "predThreat":case "predDrop":{
                    float f=shot switch{
                        "predDraw"=>.39f*Ease(t,.06f,.51f),
                        "predSheathe"=>1-Ease(t,.16f,.96f),
                        "predDrop"=>1-Ease(t,.17f,.72f),
                        "predBlade"=>.39f+.61f*Ease(t,.03f,.52f),
                        _=>Ease(t,.08f,.71f)
                    };
                    if(f<=0)break;
                    float tremor=flicker*(shot=="predThreat"?7:2.5f);
                    float slip=shot=="predDrop"?1-f:0;
                    float turn=-47+19*f+.1f*tremor-38*slip;
                    float left=shot=="predSheathe"?(reduced?0:1-Ease(tug,2.91f,3.41f)):1;
                    float ray=reduced?0:Pulse(f,.782f,.124f);
                    float follow=shot=="predSheathe" && !reduced?Min(1,tug*.32f):0;
                    float strain=follow*(1-follow)*12;
                    var shade=new Color(.47f+.38f*left+.15f*ray,.58f+.241f*left+.147f*ray,.84f+.1f*left);
                    Joint(v,uv,1372+128*(1-f)-404*slip,1324-733*f+tremor+320*slip+strain,1775,941f/1672,
                        .59f,.53f,turn-.32f*strain,shade);
                    break;
                }
                case "predCover":case "predUncover":case "predMute":{
                    float snap=shot=="predUncover"?1-Ease(t,0,.32f):Ease(t,.008f,.162f);
                    if(snap<=0)break;
                    float breath=reduced?0:Sin(t*5.3f)*9+flicker*3;
                    float shock=Pulse(t,.19f,.062f);
                    Joint(v,uv,1410+510*(1-snap),939+497*(1-snap)+breath-36*shock,2020,.5625f,.732f,.714f,
                        -27*(1-snap)+1.7f*shock,new Color(.84f,.83f,.9f));
                    break;
                }
                case "predSelf":{
                    Joint(v,uv,nibAt.x,nibAt.y,1058,.914f,.845f,.699f,quillTilt,new Color(1,.97f,.95f),9);
                    break;
                }
                case "predFalter":case "predOwn":{
                    bool pause=shot=="predFalter";
                    float reach=pause?Ease(t,0,.37f)-.33f*Ease(t,.44f,.78f):.67f+.33f*Ease(t,.13f,.68f);
                    float settle=pause?0:Ease(t,.1f,.63f);
                    float back=1-reach;
                    float x=1107+253*back+199*settle;
                    float y=618-686*back-146*settle;
                    Joint(v,uv,x,y,815,.859f,.332f,.981f,-2+3*back-3*settle,
                        new Color(.98f,.91f,.79f),8+42*back);
                    break;
                }
                case "predWetStrap":{
                    // 버클이 돌에 부딪혀 두 번만 튄다.
                    float u=Clamp01((t-.055f)/.55f);
                    float skid=Ease(t,.55f,.97f);
                    float bounce=Pulse(t,.682f,.06f)+.27f*Pulse(t,.826f,.041f);
                    float z=Max(0,1-u*u)*596+17*bounce;
                    float turn=17*(1-u)+2*bounce-(1-skid)*2;
                    var buckle=new Vector2(693+83*(1-u)+34*(1-skid),596-z);
                    Joint(v,uv,buckle.x+2,buckle.y+z+6,729,.3333f,.196f,.754f,turn,
                        new Color(.007f,.012f,.019f,.69f*Exp(-.014f*z)));
                    Joint(v,uv,buckle.x,buckle.y,729,.3333f,.196f,.754f,turn,new Color(.94f,.93f,1));
                    break;
                }
                case "predPage":{
                    float rest=reduced?1:Ease(t,0,.42f);
                    float recoil=Pulse(t,.21f,.096f);
                    Joint(v,uv,381-327*(1-rest)-23*recoil,752+484*(1-rest),1104,.563f,.739f,.236f,
                        -2-5*recoil,new Color(.96f,.83f,.75f),11);
                    break;
                }
                case "predQuill":{
                    Joint(v,uv,nibAt.x,nibAt.y,1056,1.2f,.006f,.561f,quillTilt,new Color(.9f,.83f,.77f),12);
                    break;
                }
                case "predHeld":case "predCrush":{
                    float shock=HuntShot.Lurch(shot,t);
                    float air=shot=="predHeld"?tug:0;
                    float strain=(reduced?0:Sin(t*3)*.012f)+.09f*shock-.041f*air;
                    float tear=shot=="predCrush" && !reduced?Ease(t,.54f,.78f):0;
                    float w=2472*(1+strain-.14f*tear);
                    Joint(v,uv,867+21*shock+65*tear,481+shock*35+4*flicker+88*tear,w,.5625f,.5f,.5f,-4+1.1f*shock+4*tear,new Color(1,.94f,.89f));
                    break;
                }
                case "predClose":{
                    float close=Ease(t,.26f,.78f),space=508*(1-close)-53*close;
                    var c=new Color(.86f,.62f,.61f,Ease(t,.23f,.51f)*(1-.42f*Ease(t,1.08f,1.47f)));
                    Stamp(v,new Rect(-248,-122-space,2416,682),new Rect(0,.5f,1,.5f),c,-2);
                    Stamp(v,new Rect(-248,535+space,2416,682),new Rect(0,0,1,.5f),c,2);
                    break;
                }
                case "predDefy":case "predDriveEye":case "predFinishEye":case "predBlind":
                    LeftBlade(v,t,shot,reduced);
                    break;
                case "predHesitate":{
                    float tremor=reduced?0:Sin(42*t)*9*(1-Ease(t,.44f,1.2f));
                    float lower=Ease(t,.37f,1.19f);
                    Joint(v,uv,410+tremor+390*lower,255+2*tremor+1220*lower,1575,2f/3f,.937f,.185f,
                        -23+41*lower,new Color(1,.85f,.79f),17);
                    break;
                }
                case "predEdge":case "predLoose":case "predMiss":case "predTurn":{
                    float reach=shot is "predEdge" or "predLoose"?Ease(t,.05f,.79f):1;
                    float exit=shot=="predTurn"?Ease(t,.06f,.84f):0;
                    float cant=shot=="predMiss"?Pulse(t,.18f,.086f):0;
                    float probe=shot=="predMiss"?Pulse(t,.54f,.139f):0;
                    float shiver=reduced?0:Ease(t,.12f,.22f)*(1-Ease(t,.74f,1.01f))*Sin(t*51);
                    if(shot=="predTurn"){
                        Joint(v,uv,410+757*(1-exit)+shiver,255+332*(1-exit)-86*Sin(PI*exit)+2*shiver,
                            1418+157*exit,2f/3f,.937f,.185f,-1-22*exit,new Color(1,.85f,.79f),17);
                        break;
                    }
                    float w=1260+158*reach+641*exit;
                    float x=1178-442*(1-reach)-1300*exit*exit+8*cant+22*probe+2.2f*shiver;
                    float y=587+453*(1-reach)-415*Sin(PI*exit)-309*exit+7*cant+11*probe+2.7f*shiver;
                    float contact=reach*(1-Ease(exit,0,.33f));
                    if(exit<1)Joint(v,uv,x,y,w,2f/3f,.937f,.185f,-1.15f-21.8f*exit+.97f*probe,
                        new Color(1,.91f,.84f),42*(1-contact));
                    break;
                }
                case "predTrace":{
                    float settle=Ease(t,0,1.1f);
                    Stamp(v,new Rect(350-24*settle,639,831,234),uv,new Color(.89f,.84f,.83f));
                    break;
                }
            }
        }
    }
}
