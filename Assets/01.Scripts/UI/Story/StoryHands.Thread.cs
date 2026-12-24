using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    public sealed partial class BagStoryView
    {
        // 암전 중에도 조작은 유지하고 포인터가 버튼에 닿으면 즉시 되돌린다.
        readonly System.Collections.Generic.List<Graphic> wakeLabels=new();
        readonly System.Collections.Generic.List<float> wakeAlphas=new();

        void FadeWakeControls(float amount)
        {
            if(amount<=0 && wakeLabels.Count==0)return;
            if(wakeLabels.Count==0){
                foreach(var button in new[]{skip,automatic,log,hide}){
                    foreach(var g in button.GetComponentsInChildren<Graphic>(true)){
                        wakeLabels.Add(g);
                        wakeAlphas.Add(g.canvasRenderer.GetAlpha());
                    }
                }
            }
            var pointer=UnityEngine.InputSystem.Mouse.current;
            bool hover=false;
            if(amount>0 && pointer!=null){
                var pos=pointer.position.ReadValue();
                if(Over(skip)||Over(automatic)||Over(log)||Over(hide))hover=true;
                bool Over(Button b)=>RectTransformUtility.RectangleContainsScreenPoint(
                    (RectTransform)b.transform,pos,b.targetGraphic?b.targetGraphic.canvas?.worldCamera:null);
            }
            for(int i=0;i<wakeLabels.Count;i++){
                var g=wakeLabels[i];
                if(g)g.canvasRenderer.SetAlpha(wakeAlphas[i]*(hover?1:1-amount));
            }
            if(amount<=0){wakeLabels.Clear();wakeAlphas.Clear();}
        }

        // 눈과 왼쪽 솔기를 한 화면에 둔다. 두 땀이 풀리면 빛도 실을 따라 빠져나간다.
        void Unsew(float time,bool still)
        {
            float t=still?15:time;
            bool lift=shot=="goldLift", pull=shot=="goldPull", sew=shot=="goldMend", wake=shot=="goldWake";
            // 수선 뒤에는 컷을 유지한다. 암전 중에 카메라가 눈으로 넘어간다.
            bool waiting=wake && beat.who=="";
            float wakeTime=t-StoryHands.Stir;
            float shy=wake && beat.who=="가방"?Rise(still?3:spokenTime,.24f,1.48f):0;
            float first=Rise(t,.33f,.71f),second=Rise(t,1.03f,1.47f);
            float pick=pull?Rise(t,0,.37f):0;
            float firstPass=Rise(t,.49f,1.17f),secondPass=Rise(t,1.79f,2.51f);
            float draw=shot switch{
                "goldLift" or "goldWake"=>0,"goldPull"=>first+second,
                "goldMend"=>2-firstPass-secondPass,_=>2
            };
            float tug=pull?Pulse(t,.65f,.107f)+Pulse(t,1.38f,.102f):0;
            float warn=!still && shot=="goldAlarm"?Pulse(t,StoryHands.FirstTug,.080f)+.48f*Pulse(t,StoryHands.SecondTug,.1f):0;
            float shut=shot switch{
                "goldLift"=>.015f+.072f*Rise(t,.54f,1.28f),
                "goldPull"=>.087f+.055f*first+.13f*second+.16f*tug,
                "goldAlarm"=>.272f-.139f*Rise(t,.31f,.72f)+.165f*Rise(t,1.1f,2.3f)-.054f*warn,
                "goldFalter"=>.298f+.182f*Rise(t,.01f,1.39f)-.057f*Pulse(t,.41f,.178f),
                "goldFade"=>.48f+.329f*Rise(t,.02f,.98f)-.125f*Pulse(t,1.21f,.25f)+.191f*Rise(t,1.33f,2.24f),
                "goldWake"=>1-.038f*Pulse(wakeTime,.23f,.095f)-.19f*Rise(wakeTime,.43f,.92f)
                    +.125f*Pulse(wakeTime,1.08f,.165f)-.656f*Rise(wakeTime,1.28f,2.15f)
                    -.085f*Rise(wakeTime,2.18f,2.88f)+.16f*shy,
                _=>1
            };
            // 솔기와 눈을 함께 본다. 대사가 바뀌어도 구도는 유지하고 시선만 움직인다.
            float close=shot switch{
                "goldFalter"=>.32f*Rise(t,.01f,1.97f),
                "goldFade"=>.32f+.68f*Rise(t,0,2.6f),
                "goldQuiet"=>1,
                "goldLoose"=>1-Rise(t,0,1.404f),
                "goldWake"=>Rise(t,3.63f,5.76f),_=>0
            };
            float loss=shot switch{
                "goldLift"=>0,"goldPull"=>draw*.102f,
                "goldAlarm"=>.204f+.065f*Rise(t,.5f,1.82f),
                "goldFalter"=>.269f+.106f*Rise(t,.21f,1.4f),
                "goldFade"=>.375f+.625f*Rise(t,.14f,2.42f),
                "goldMend"=>1-.13f*firstPass-.215f*secondPass,
                "goldWake"=>.655f+.169f*Rise(t,3.5f,5.7f)-.709f*Rise(wakeTime,.29f,2.98f),_=>1
            };
            float look=shot switch{
                "goldPull"=>.092f*draw,
                "goldAlarm"=>.184f+.754f*Rise(t,.24f,.47f)-.115f*Rise(t,1.08f,1.46f),
                "goldFalter"=>.823f-.65f*Rise(t,.45f,1.14f),
                "goldFade"=>.173f+.47f*Rise(t,.86f,1.29f),
                "goldWake"=>.78f*Rise(wakeTime,1.41f,2.4f)-1.81f*shy,_=>0
            };
            float focus=lift?Rise(t,0,1.19f):1;
            float leave=shot=="goldLoose"?Rise(t,.26f,1.07f):0;
            float heat=1-loss*.86f;
            float breath=still?0:Sin(1.9f*t)*heat;
            float mend=sew?1:shot=="goldLoose"?1-close:wake?1-Rise(t,3.48f,5.72f):0;
            // 손을 거두고 다시 꿰맬 때도 같은 위치를 본다. 눈 쪽으로 옮기는 컷은 완전히 어두울 때만.
            bool returnToEye=wake && t>=4.45f;
            float lean=sew || wake || shot=="goldLoose"?1:close;
            float zoom=returnToEye?2.2f:1.192f+.082f*lean;
            var offset=returnToEye
                ?new Vector2(1075-1250*zoom,427-244*zoom)
                :new Vector2(942-836*zoom-51*lean,534-470.5f*zoom-8*lean);
            var h=new StoryHands{key=shot,t=t,frame=new Rect(offset,new Vector2(1672,941)*zoom),
                pinch=Clamp01(shut),damage=loss,zoom=returnToEye?.30f:close,pressure=draw,shock=tug,eye=new Vector2(look,breath),
                slack=leave,draw=draw,offset=offset,tab=lift?focus:1,tension=warn,
                effort=sew?1:wake?0:1-leave};
            // 오른손은 꼬리를 쥐고 있다가 바늘을 가지러 나갔다가 같은 방향에서 돌아온다.
            h.reach=lift?0:pull?pick:sew?Rise(t,.01f,.39f)*(1-Rise(t,2.58f,3.18f)):wake?0:1-leave;
            float pullAmount=draw*.5f;
            h.tip=new Vector2(832+309*pullAmount+27*tug-7*warn,619-42*pullAmount+15*tug+7*warn+44*close);
            h.look=new Vector2(mend,still?0:Min(t,4));
            h.turn=-5.2f*pullAmount+1.9f*tug;
            if(shot=="goldLoose")h.tip=Vector2.Lerp(h.tip,StoryForeground.ThreadRest,Rise(t,.35f,1.15f));
            if(sew){
                // 바늘을 두 번 찌르고 각 매듭을 조일 때까지만 손이 솔기에 닿는다.
                float a=Rise(t,.14f,.49f)-Rise(t,.53f,1.17f);
                float b=Rise(t,1.42f,1.79f)-Rise(t,1.88f,2.52f);
                float step=Rise(t,1.24f,1.57f);
                h.spin=step;
                h.turn=-3+10*(a+b);
                h.wrap=a+b;
                var hole=Vector2.Lerp(StoryForeground.SeamEye(2,0),StoryForeground.SeamEye(0,0),step);
                var press=hole+StoryForeground.NeedleAxis(h.wrap)*StoryForeground.NeedlePoint;
                h.tip=Vector2.Lerp(new Vector2(1011+16*step,675-75*step),press,h.wrap);
                h.effort=1-Rise(t,2.49f,2.89f);
            }
            h.lip=h.tip+new Vector2(663,321)*(1-h.reach);
            if(sew && t<.49f){
                // 손이 들어와 실 끝을 덮은 다음에만 실이 바늘귀를 따라 움직인다.
                var axis=StoryForeground.NeedleAxis(h.wrap);
                var rest=StoryForeground.ThreadRest-axis*StoryForeground.NeedleEye;
                var from=rest+new Vector2(164,477)*(1-Rise(t,0,StoryForeground.Collect));
                var target=StoryForeground.SeamEye(2,0)+axis*StoryForeground.NeedlePoint;
                h.lip=Vector2.Lerp(from,target,Rise(t,StoryForeground.Collect,.49f));
            }
            h.root=new Vector2(825,621);
            h.lash=lift?1-Rise(t,.004f,.39f):wake?Rise(t,1.94f,3.39f)*(1-Rise(t,6,8)):0;
            if(waiting)FadeWakeControls(still?0:Rise(t,1.94f,3.26f)*(1-Rise(t,11.94f,StoryHands.ReturnLook)));
            PaintPledge(foundation,h,"hide","Backdrops/watchNeedle");
            PaintPledge(loose,h,"lid");
            PaintPledge(foreground,h,"silk");
            if(h.reach>0)PaintPledge(jaws,h,"finger","Backdrops/threadFinger");
            else jaws.Show(null,0,false);
            PaintPledge(clasp,h,"afterLight");
            if(still){
                caption.alpha=1;
                caption.maxVisibleCharacters=int.MaxValue;
                return;
            }
            if(shot=="goldFade"){
                // 눈이 완전히 감기기 전에 지문을 읽을 시간을 주고 마지막 반 박자는 비운다.
                caption.alpha=Rise(t,.06f,.37f)*(1-Rise(t,2.04f,2.49f));
                advance.enabled=t>=2.96f && !writing;
            }
            if(shot=="goldAlarm" && beat.gesture==BagStory.Gesture.SleeveSound){
                // 볼륨과 무관하게 두 번의 접촉을 같은 간격으로 읽는다.
                caption.alpha=1;
                caption.maxVisibleCharacters=spokenTime<StoryHands.FirstTug?0:spokenTime<StoryHands.SecondTug?2:int.MaxValue;
                advance.enabled=spokenTime>=1.55f && !writing;
            }
            if(waiting){
                caption.alpha=Rise(t,3.45f,3.98f)*(1-Rise(t,5.34f,5.88f));
                advance.enabled=t>=StoryHands.ReturnLook && !writing;
            }
        }
    }

    public sealed partial class StoryForeground
    {
        static readonly float[] lidTop={242,241,240,239,236,233,229,225,220,215,210,205,200,195,191,187,184,181,179,178,177};
        static readonly float[] lidBottom={242,256,267,277,285,291,294,297,299,299,297,295,290,284,276,267,255,241,224,202,177};

        // 원화에서 딴 눈꺼풀 윤곽. 동공을 찌그러뜨리지 않고 덮는다.
        static float Lid(float[] contour,float column)
        {
            int n=Clamp(FloorToInt(column),0,19);
            return Lerp(contour[n],contour[n+1],column-n);
        }

        static void LeatherGrain(StoryInk art,StoryHands h)
        {
            const int nx=100,ny=65;
            float loss=h.damage;
            var dim=new Color(.36f,.51f,.713f);
            var ivory=new Color(1,.968f,.965f);
            for(int j=0;j<=ny;j++){
                float b=(float)j/ny;
                float y=b*941;
                for(int i=0;i<=nx;i++){
                    float a=(float)i/nx,x=a*1672;
                    float seam=Exp(-Pow((x-680)/152,2)-Pow((y-641)/150,2));
                    float buckle=Exp(-Pow((x-735)/214,4)-Pow((y-361)/199,4));
                    float gaze=Clamp01((x-1096)/93)*Clamp01((1436-x)/129)*
                               Clamp01((y-205)/37)*Clamp01((313-y)/24);
                    var p=new Vector2(x+seam*h.shock*14,y+buckle*(1-h.tab)*44+seam*(3*h.shock+h.pressure*2));
                    float light=Exp(-Pow((x-1248)/337,2)-Pow((y-243)/248,2));
                    float flame=Clamp01(1-x/820);
                    float tick=h.eye.y*.023f;
                    float task=h.look.x*Exp(-Pow((x-735)/394,2)-Pow((y-660)/305,2));
                    float shade=1-.496f*loss*(1-light*.93f)-.12f*seam*h.draw*.5f+.51f*task;
                    var tint=Color.Lerp(ivory,dim,loss*(1-light*.32f)*(1-.92f*task));
                    tint.r*=shade;tint.g*=shade;tint.b*=Lerp(shade,1,.31f);
                    tint.g+=flame*tick;tint.b+=flame*tick*.44f;
                    art.Vertex(p,tint,a-h.eye.x*gaze*.020f,b+h.eye.x*gaze*.0085f);
                    if(i>0 && j>0)art.Link(nx+1);
                }
            }
            // 위쪽 주름까지의 가죽만 별도의 곡면으로 내려 눈동자를 덮는다.
            for(int j=0;j<=12;j++){
                float k=j/12f;
                for(int i=0;i<=80;i++){
                    float q=i*.25f,x=1090+20*q;
                    float a=Lid(lidTop,q),b=Lid(lidBottom,q);
                    float taper=Min(1,Min(i,80-i)*.3333f);
                    float bottom=a-3,shift=(b-a+6)*h.pinch*taper;
                    float top=a-99;
                    float y=Lerp(top,bottom,k);
                    float thickness=k*k*(3-2*k);
                    float glow=Exp(-Pow((x-1248)/337,2)-Pow((y-243)/248,2));
                    float shade=1-.496f*loss*(1-glow*.93f);
                    var c=Color.Lerp(ivory,dim,loss*(1-glow*.32f));
                    c.r*=shade;c.g*=shade;c.b*=Lerp(shade,1,.31f);
                    c.a=taper;
                    art.Vertex(new Vector2(x,y+shift*thickness),c,x/1672,y/941);
                    if(i>0 && j>0)art.Link(81);
                }
            }
        }

        static void LastLook(StoryInk art,StoryHands h)
        {
            var black=new Color(.069f,.035f,.054f,.92f);
            for(int j=0;j<3;j++){
                for(int i=0;i<=80;i++){
                    float q=i*.25f,x=1090+20*q;
                    float a=Lid(lidTop,q),b=Lid(lidBottom,q);
                    float y=a-3+(b-a+6)*h.pinch*Min(1,Min(i,80-i)*.3333f);
                    float taper=Min(1,Min(i,80-i)*.1f);
                    float thick=taper*(j==0?7:j==1?17:2);
                    var c=j==2?new Color(.91f,.356f,.075f,.19f*(1-h.damage)*h.pinch):black;
                    if(j==1)c.a=.4f*(1-h.pinch);
                    float line=y+(j==0?-4:j==1?0:-17);
                    art.Vertex(new Vector2(x,line),c);
                    if(j==1)c.a=0;
                    art.Vertex(new Vector2(x,line+thick),c);
                    if(i>0)art.Link(2);
                }
            }
            // 마지막 등불이 시선을 따라갔다가 위 눈꺼풀 뒤로 사라진다.
            float g=(1-h.damage)*(1-Ease(h.pinch,.11f,.34f));
            var glint=new Vector2(1219+h.eye.x*31,255-h.eye.x*7);
            art.Wash(glint,42,39,new Color(1,.57f,.18f,.39f*g));
            art.Dot(glint,9,8,new Color(1,.912f,.65f,.92f*g));
            // 깜박이는 동안 등불이 아래 눈꺼풀에 한 올 남았다가 사라진다.
            float k=h.key=="goldFade"?Ease(h.t,.51f,1.41f)*(1-Ease(h.t,1.93f,2.57f)):
                h.key=="goldWake"?Ease(h.t-StoryHands.Stir,.53f,1.1f)*(1-Ease(h.t-StoryHands.Stir,1.22f,1.88f)):0;
            if(k>.001f){
                float center=7.58f+h.eye.x;
                for(int i=0;i<=38;i++){
                    float u=i/38f;
                    float col=center+(u-.5f)*(2.16f+5.96f*k);
                    var xy=new Vector2(1090+20*col,Lid(lidBottom,col)-3);
                    var a=new Color(1,.548f,.141f,.68f*k*Sin(PI*u));
                    art.Vertex(xy+Vector2.up*1.16f,a);art.Vertex(xy-Vector2.up*.37f,a);
                    if(i>0)art.Link(2);
                }
                var focus=new Vector2(1090+20*center,Lid(lidBottom,center)-3);
                art.Wash(focus,84,16,new Color(1,.44f,.081f,.42f*k));
                art.Wash(focus,21,9,new Color(1,.73f,.43f,.57f*k));
            }
        }

        // 같은 구멍 좌표로 바늘과 손의 위치를 함께 계산한다.
        internal const float NeedlePoint=113,NeedleEye=51,Collect=.25f;
        internal static readonly Vector2 ThreadRest=new(848,744);
        static readonly Vector2 slackStart=new(23,71),slackEnd=new(-14,-51);

        internal static Vector2 NeedleAxis(float press)
        {
            var across=(SeamEye(3,0)-SeamEye(2,0)).normalized;
            return Vector2.Lerp(StoryInk.Turn(Vector2.right,-13),across,press).normalized;
        }

        internal static Vector2 SeamEye(int index,float stretch)
        {
            int row=index/2;
            float side=(index&1)==0?-1:1;
            float y=593+71*row+side*3;
            return new Vector2(700-(y-559)*.214f+side*(26+3*stretch),y);
        }

        static void Gold(StoryInk art,Vector2 a,Vector2 b,Vector2 c,Vector2 d,float thickness,float light,float alpha=1)
        {
            if(alpha<=.001f)return;
            var dir=new Vector2(0,5);
            Color gold=Color.Lerp(new Color(.612f,.248f,.063f,alpha),new Color(1,.699f,.131f,alpha),light);
            art.Curve(a+dir,b+dir,c+dir,d+dir,thickness+4,new Color(.04f,.018f,.029f,.6f*alpha));
            art.Curve(a,b,c,d,thickness+3.6f,new Color(.19f,.065f,.025f,.91f*alpha));
            art.Curve(a,b,c,d,thickness,gold);
            dir=new Vector2(.19f,-1.9f);
            art.Curve(a+dir,b+dir,c+dir,d+dir,Max(1,thickness*.293f),
                new Color(1,.88f,.451f,alpha*(.65f*light+.2f)),24,1.1f);
        }

        // 두 겹의 가죽이 한 땀씩 벌어진다. 빛이 새기 전에 어두운 안감부터 먼저 보인다.
        static void TwoStitches(StoryInk art,StoryHands h)
        {
            bool sew=h.key=="goldMend",lift=h.key=="goldLift",wake=h.key=="goldWake";
            float light=1-h.damage+.35f*h.look.x;
            float alpha=lift?Ease(h.t,.22f,.79f):1;
            var soot=new Color(.046f,.014f,.018f,alpha);
            float first=Clamp01(h.draw),lower=Clamp01(h.draw-1);
            float top=h.tab;
            // 장갑을 기운 자리에 남아 있던 빛이 바늘 끝까지 닿는다.
            if(h.look.x>0){
                float k=h.look.x;
                art.Wash(new Vector2(678,635),297,203,new Color(1,.322f,.053f,.096f*k));
            }
            for(int k=0;k<=40;k++){
                float q=k*.025f;
                float y=554+191*q,x=700-(y-559)*.214f;
                float width=Sin(q*PI)*(first*10*(1-q)+lower*12*q+5*h.shock);
                var root=new Vector2(x,y);
                var left=root-Vector2.right*width;
                var right=root+Vector2.right*width;
                art.Vertex(left,soot);
                art.Vertex(right,soot);
                if(k!=0)art.Link(2);
            }
            for(int j=0;j<4;j++){
                var p=SeamEye(j,h.shock);
                var glow=new Color(1,.46f,.086f,.47f*light*alpha);
                art.Wash(p,34,22,glow);
                art.Dot(p+new Vector2(0,2.5f),9,10,new Color(.84f,.29f,.045f,.68f*(1-h.damage*.89f)*alpha),14);
                art.Dot(p,7.6f,9,soot,14);
            }
            Vector2 start=SeamEye(1,h.shock);
            for(int row=0;row<2;row++){
                float free=row==0?first:lower;
                float remain=1-free;
                if(remain<.001f)continue;
                var a=SeamEye(row*2,h.shock);
                var d=SeamEye(row*2+1,h.shock);
                var b=a+new Vector2(10,10+9*free);
                var c=d+new Vector2(-19,8+26*free);
                var end=StoryInk.Arc(a,b,c,d,remain);
                Gold(art,a,Vector2.Lerp(a,b,remain),Vector2.Lerp(Vector2.Lerp(a,b,remain),Vector2.Lerp(b,c,remain),remain),
                    end,7.6f,maxLight(row),alpha);
            }
            float maxLight(int row)=>Max(light, .76f*(1-Clamp01(h.draw-row)));
            if(wake)return;
            if(sew){
                // 바늘귀를 통과한 실의 고리가 당길 때 팽팽해진다.
                var axis=NeedleAxis(h.wrap);
                var p=h.lip;
                var eye=p+axis*NeedleEye;
                var point=p-axis*NeedlePoint;
                var knot=Vector2.Lerp(SeamEye(3,0),SeamEye(1,0),h.spin);
                float slack=88+119*h.wrap;
                if(h.effort>0){
                    var tail=h.t<Collect?ThreadRest:Vector2.Lerp(knot,eye,h.effort);
                    float gathered=Ease(h.t,Collect,.49f);
                    var b=knot+Vector2.Lerp(slackStart,new Vector2(26,slack+42),gathered);
                    var c=tail+Vector2.Lerp(slackEnd,new Vector2(34,slack*h.effort),gathered);
                    Gold(art,knot,b,c,tail,6.83f,light,h.effort);
                }
                float z=h.reach;
                art.Line(point+Vector2.up*2,eye,2,new Color(.075f,.032f,.061f,.92f*z),10);
                art.Line(point,eye,1,new Color(.967f,.82f,.59f,z),6);
                art.Line(point,eye+Vector2.up,2.37f,new Color(1,.927f,.76f,z));
                art.Dot(eye,6,3.1f,new Color(1,.815f,.487f,z),-12);
                art.Dot(eye,4.2f,1.61f,new Color(.2f,.07f,.034f,z),-12);
                var spot=Vector2.Lerp(p,point,h.wrap);
                art.Wash(spot,43,23,new Color(1,.731f,.3f,.27f*h.wrap));
                return;
            }
            float pick=h.key=="goldPull"?h.reach:lift?0:1;
            Vector2 from=Vector2.Lerp(start,SeamEye(2,h.shock),first);
            from=Vector2.Lerp(from,SeamEye(3,h.shock),lower);
            float fall=h.slack;
            float hang=lift?24+38*(1-top):(1-pick)*31+29*fall*(1-fall);
            var endPoint=h.tip;
            var drift=new Vector2(2,38*(1-pick));
            Vector2 a1=from+new Vector2(29+50*pick,15+79*fall+hang)-Vector2.up*hang;
            Vector2 b1=Vector2.Lerp(from,endPoint,.67f)+new Vector2(2,12+2*hang+66*fall);
            if(fall>0){
                a1=Vector2.Lerp(a1,from+slackStart,fall);
                b1=Vector2.Lerp(b1,endPoint+slackEnd,fall);
            }
            if(lift || pick<.01f)endPoint=h.root;
            float weight=7.6f-.63f*pick;
            Gold(art,from,a1,b1,endPoint,weight,light,alpha);
            // 손에 가려지는 짧은 실꼬리.
            var last=endPoint+new Vector2(54,41+55*fall)+drift;
            Gold(art,endPoint,endPoint+new Vector2(25,0),last+new Vector2(-22,-11),last,weight,light,alpha*(1-fall));
        }

        static void ThreadHand(StoryInk art,StoryHands h)
        {
            var anchor=new Vector2(141,378);
            float scale=.811f-.103f*Clamp01(h.draw*.55f);
            Vector2 At(float x,float y)=>h.lip+StoryInk.Turn((new Vector2(x,y)-anchor)*scale,h.turn);
            var a=At(0,0);var b=At(1672,0);var c=At(1672,941);var d=At(0,941);
            var shade=new Vector2(-17,20);
            var deep=new Color(.061f,.021f,.019f,.52f*h.reach);
            art.Tile(a+shade,b+shade,c+shade,d+shade,deep,deep);
            var cream=Color.Lerp(new Color(1,.948f,.924f),new Color(.35f,.456f,.653f),h.damage*(.82f-.52f*h.look.x));
            art.Tile(a,b,c,d,cream,cream*new Color(.77f,.75f,.79f));
        }

        static void AfterLight(StoryInk art,StoryHands h)
        {
            float loss=h.damage;
            var blue=new Color(.011f,.021f,.054f,.56f*loss);
            var p=new Color(blue.r,blue.g,blue.b,0);
            art.Field(0,364,new Color(.008f,.012f,.04f,.11f+.47f*loss),p);
            art.Field(588,1080,p,new Color(.012f,.004f,.013f,.2f+.57f*loss-.30f*h.look.x));
            float pulse=.18f*h.eye.y;
            art.Wash(new Vector2(-62,313+14*pulse),666,670,new Color(.99f,.269f,.016f,(.20f+pulse*.3f)*(1-loss)));
            if(h.zoom>.16f){
                float lost=Ease(h.zoom,.16f,1);
                art.Wash(new Vector2(862,1039),1547,589,new Color(.01f,.012f,.034f,.6f*lost));
                art.Wash(new Vector2(1774,258),663,1126,new Color(.01f,.007f,.016f,.42f*lost));
            }
            if(h.key=="goldWake" && h.t>3.5f){
                float night=1-.76f*Ease(h.t-StoryHands.Stir,.55f,2.92f);
                art.Field(0,1080,new Color(.049f,.104f,.191f,.16f*night),new Color(.018f,.035f,.08f,.09f*night));
            }
            if(h.lash>.001f){
                var close=h.key=="goldWake"?new Color(0,0,0,h.lash):new Color(.047f,.017f,.026f,h.lash);
                art.Field(0,1080,close,close);
            }
        }
    }
}
