using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    // 캡션 뒤에 놓이는 앞쪽 빛과 비. 별도의 카메라나 파티클 오브젝트를 만들지 않는다.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed partial class StoryAir : MaskableGraphic
    {
        string key;
        float time;
        bool reduced;
        bool quietTable;
        internal void ClosingTable(float t,bool still){
            quietTable=still;
            Show("bothEnds",t,false);
        }
        internal void Show(string shot,float elapsed,bool still)
        {
            if(!StoryHands.Live(shot) && !StoryHands.Craft(shot) && shot is not ("lampBridge" or "heartStar" or "repairSeam" or "bothEnds" or "walkingBack" or "inTheFold" or "lastOrder" or "bandage" or "listen" or "slipLoop" or "pinched" or "cinch" or "bladeLoop" or "looseEnd" or "answerTwice" or "sleeveTwice" or "twoThreads" or "openStar" or "wrongStitch" or "unpick" or "passage" or "tearOpen" or "loafAlone" or "letGo" or "twoEndsLeft" or "recognize" or "rollCall" or "holdOpen" or "found" or "stranded" or "raise" or "scoutRoad" or "waymark" or "nextSpring" or "roadHome" or "welcome" or "palm" or "rightPalm" or "tension" or "untouched" or "stitch" or "keepsake" or "signature" or "last" or "quiet" or "inside" or "again" or "dawn" or "baskets" or "bakery" or "lost" or "reach" or "wrist" or "ledger" or "ring" or "grove" or "arch" or "cart" or "feast" or "rain" or "outpost" or "door" or "seam" or "camp" or "fire" or "hearth" or "hearthreturn" or "stars" or "pool"))shot=null;
            if(still)elapsed=0;
            if(key==shot && reduced==still && (key==null || time==elapsed))return;
            reduced=still;
            key=shot;time=elapsed;
            SetVerticesDirty();
        }

        static float Seed(int id)=>Repeat(Sin(id*37.19f+8.13f)*17431.5f,1f);
        static float Ease(float x)=>SmoothStep(0,1,Clamp01(x));

        static void Glow(VertexHelper vh,float x,float y,float w,float h,Color c)
        {
            // 몇 겹으로 나눠 바깥으로 갈수록 광량을 빨리 낮춘다.
            if(w>100){
                for(int j=1;j<=5;j++){
                    float ratio=j*.2f;
                    Dot(vh,x,y,w*ratio,h*ratio,new Color(c.r,c.g,c.b,c.a*(6-j)/15f));
                }
            }else Dot(vh,x,y,w,h,c);
        }

        static void Dot(VertexHelper vh,float x,float y,float w,float h,Color c)
        {
            int j=vh.currentVertCount;
            vh.AddVert(new Vector3(x,y),c,Vector2.zero);
            c.a=0;
            for(int i=0;i<=16;i++){
                float a=i*PI/8;
                vh.AddVert(new Vector3(x+Cos(a)*w,y+Sin(a)*h),c,Vector2.zero);
                if(i>0)vh.AddTriangle(j,j+i+1,j+i);
            }
        }

        static void Band(VertexHelper v,float x,float y,float dx,float dy,float w,Color a,Color b)
        {
            int i=v.currentVertCount;
            v.AddVert(new Vector3(x-w,y),a,Vector2.zero);
            v.AddVert(new Vector3(x+w,y),a,Vector2.zero);
            v.AddVert(new Vector3(x+w+dx,y+dy),b,Vector2.zero);
            v.AddVert(new Vector3(x-w+dx,y+dy),b,Vector2.zero);
            v.AddTriangle(i,i+1,i+2);v.AddTriangle(i,i+2,i+3);
        }

        Vector2 hem;
        float scale;
        string thread;
        bool final;
        internal void Thread(Vector2 home,float size,float fraction,string voice,bool third)
        {
            key="thread";
            hem=home+new Vector2(240,-347)*size-new Vector2(960,-540);
            scale=size;time=fraction;thread=voice;final=third;
            SetVerticesDirty();
        }

        // 꿰맨 실이 가죽을 감아 올라가다 손잡이에서 풀린다.
        void Stitch(VertexHelper v)
        {
            var tint=thread=="release"?new Color(.43f,.86f,1):new Color(1,.72f,.29f);
            var silk=Color.Lerp(tint,Color.white,.56f);
            float t=time;
            float fade=Ease(t/.19f)*Ease((1-t)/.21f);
            float peak=Exp(-Pow((t-.5f)*10,2));
            float size=scale*(final?1.13f:1.07f);
            float width=size*232;
            var center=hem+Vector2.up*size*172;
            // 검지에 매듭을 다 지은 다음에만 가죽 위로 금빛이 번진다.
            if(final && thread=="bread"){
                float light=Ease((t-.34f)/.162f)*Ease((.932f-t)/.41f);
                if(light<=0)return;
                var leather=hem+Vector2.up*width*.13f;
                tint.a=light*.348f;
                Glow(v,leather.x,leather.y,width*1.36f,width*.97f,tint);
                silk.a=peak*.42f;
                Glow(v,leather.x,leather.y,width*.91f,width*.28f,silk);
                for(int k=0;k<13;k++){
                    float u=Clamp01((t-.34f-.23f*Seed(71+k))/.391f);
                    var glint=leather+new Vector2((Seed(31+k)-.5f)*width*1.36f+u*19,(u-.162f)*width*(.52f+.33f*Seed(k)));
                    silk.a=.71f*Sin(PI*u)*light;
                    Dot(v,glint.x,glint.y,1.36f,2.15f,silk);
                }
                return;
            }
            Band(v,0,-540,0,1080,960,new Color(.01f,.009f,.021f,.46f*fade),new Color(.015f,.024f,.048f,.34f*fade));
            var aura=tint;
            aura.a=fade*(.16f+.8f*peak);
            Glow(v,center.x,center.y,width*1.69f,width*1.29f,aura);
            if(peak>.015f){
                var light=silk;
                light.a=peak*(final?.92f:.68f);
                Glow(v,center.x,center.y,width*1.26f,width*.82f,light);
            }
            int strands=final?3:2;
            for(int row=0;row<strands;row++){
                float freq=(final?1.64f:1.3f)*PI*2;
                var p=Vector2.zero;
                for(int j=0;j<=80;j++){
                    float u=j/80f;
                    float a=freq*(t-.38f*(1-u))+row*2*PI/strands;
                    float rise=Ease((t-.095f*(1-u)-.07f)/.79f);
                    var q=center+new Vector2(Cos(a)*width*(1.04f-.31f*rise),Lerp(-.76f,.79f,rise)*width+Sin(a)*width*.19f);
                    float light=fade*(.43f+.57f*(.5f+.5f*Sin(a)))*u;
                    if(j>0){
                        Vector2 delta=q-p;
                        var n=new Vector2(-delta.y,delta.x).normalized;
                        for(int k=0;k<2;k++){
                            var off=n*(k==0?4.6f:1.11f);
                            var col=k==0?tint:silk;
                            col.a=light*(k==0?.19f:.98f);
                            int i=v.currentVertCount;
                            v.AddVert(p-off,col,Vector2.zero);
                            v.AddVert(q-off,col,Vector2.zero);
                            v.AddVert(q+off,col,Vector2.zero);
                            v.AddVert(p+off,col,Vector2.zero);
                            v.AddTriangle(i,i+1,i+2);
                            v.AddTriangle(i,i+2,i+3);
                        }
                    }
                    p=q;
                }
                tint.a=.81f*fade;
                Glow(v,p.x,p.y,54,38,tint);
                silk.a=fade;
                Glow(v,p.x,p.y,6,8,silk);
            }
            for(int j=0;j<(final?56:28);j++){
                float a=Seed(j)*PI*2;
                var d=Vector2.Scale(new Vector2(Cos(a),Sin(a)),new Vector2(1,.75f));
                float f=Clamp01((t-.16f-Seed(j+43)*.38f)*2.3f);
                var q=center+d*width*(.36f+.85f*f)+Vector2.up*102*f;
                silk.a=.94f*Sin(PI*f)*fade;
                Dot(v,q.x,q.y,2.7f,5.7f,silk);
            }
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if(key==null)return;
            if(key=="lightThrough"){InTheSeam(vh);return;}
            if(key=="firstLight"){FromTheSeam(vh);return;}
            if(key=="lampBridge"){
                // 등불과 물에 비친 빛이 함께 흔들린다. 얼굴 앞에는 빗줄기를 두지 않는다.
                float flame=.81f+.12f*Sin(time*5.26f)+.07f*Sin(time*13.7f);
                Glow(vh,563,5,146,155,new Color(1,.54f,.19f,.32f*flame));
                Glow(vh,563,5,52,64,new Color(1,.85f,.42f,.26f*flame));
                Glow(vh,401,126,103,90,new Color(1,.49f,.14f,.22f*flame));
                for(int i=0;i<10;i++){
                    float s=Seed(181+i);
                    Glow(vh,408+13*Sin(9*s+time*.94f),36-215*s,17+26*s,2+3*s,
                        new Color(1,.67f,.32f,.26f*flame*(.6f+.4f*Sin(29*s+time*3.16f))));
                }
                if(!reduced)for(int i=0;i<86;i++){
                    float h=13+29*Seed(i+18);
                    float y=Repeat(Seed(i)*1190-time*(518+16*h),1190)-595;
                    float x=1860*Seed(207+i)-920+.16f*y;
                    if(x< -120 && y<322)continue;
                    Band(vh,x,y,h*.16f,h,.59f,new Color(.62f,.83f,1,.11f),Color.clear);
                }
                return;
            }
            if(key=="heartStar"){
                // 안감의 별 위에서만 두 번 뛴다. 손에 내려앉은 별은 그대로 둔다.
                float Beat(float at)=>Exp(-Pow((time-at)/.121f,2));
                float heat=reduced?.17f:.12f+.55f*Beat(.44f)+.37f*Beat(.73f);
                Glow(vh,-514,-29,138,114,new Color(1,.57f,.12f,heat));
                Glow(vh,-514,-29,64,60,new Color(1,.77f,.31f,heat*.68f));
                return;
            }
            if(key=="repairSeam"){
                if(!reduced){
                    Glint(vh,new Vector2(566,835),.68f*Exp(-Pow((time-.49f)/.128f,2)));
                    Glint(vh,new Vector2(703,834),.56f*Exp(-Pow((time-1.18f)/.128f,2)));
                }
                return;
            }
            if(key=="bothEnds"){
                if(!quietTable)BreadFlakes(vh,StoryHands.Crack,-1);
                var dark=new Color(0,0,0,StoryHands.Ease(time,StoryHands.RestCrust,StoryHands.CrustDark));
                Band(vh,0,-600,0,1200,1300,dark,dark);
                return;
            }
            if(key=="thread"){
                if(thread=="hunger"){
                    TakeGrip(vh);
                    if(final)BindClasp(vh);
                }else Stitch(vh);
                return;
            }
            if(HuntShot.Is(key)){HuntEffects(vh);return;}
            float t=time;
            if(StoryHands.Live(key)||StoryHands.Fading(key)||StoryHands.Craft(key))HandLight(vh,t);
            if(key is "inTheFold" or "lastOrder")Remnant(vh,t);
            if(key is "passage" or "seam")Vessel(vh,t);
            if(StoryHands.Live(key) || StoryHands.Craft(key) || key is "walkingBack" or "inTheFold" or "lastOrder" or "bandage" or "listen" or "slipLoop" or "pinched" or "cinch" or "bladeLoop" or "looseEnd" or "answerTwice" or "sleeveTwice" or "twoThreads" or "openStar" or "wrongStitch" or "unpick" or "passage" or "tearOpen" or "loafAlone" or "letGo" or "twoEndsLeft" or "recognize" or "rollCall" or "holdOpen" or "last" or "quiet" or "signature" or "found" or "stranded" or "raise" or "scoutRoad" or "waymark" or "nextSpring" or "roadHome" or "welcome" or "palm" or "rightPalm" or "tension" or "untouched" or "stitch" or "keepsake" or "reach" or "wrist" or "ring" or "ledger" or "rain" or "outpost" or "feast" or "door"){
                // 경사진 소매와 밝은 종이 위에서도 자막을 읽을 수 있게 한다.
                Band(vh,0,-540,0,326,968,new Color(.012f,.013f,.025f,.97f),new Color(0,0,0,0));
                Band(vh,0,540,0,-166,968,new Color(.019f,.015f,.028f,.58f),Color.clear);
                if(!reduced){
                    float enter=key is "quiet" or "listen" or "ground" or "collapse" or "bound" or "ripcord"?0:key=="bandage"?1-Ease((t-.14f)/1.18f):.84f*(1-Ease(t/(key=="openStar"?.08f:key is "nextSpring" or "wrongStitch" or "loafAlone"?1.09f:key=="tearOpen"?.075f:.28f)));
                    if(!StoryHands.NoFade(key) && key is not ("feast" or "missed") && enter>0){
                        var black=new Color(.009f,.006f,.014f,enter);
                        Band(vh,0,-540,0,1080,960,black,black);
                    }
                }
            }
            if(!reduced && key=="collapse")HitGround(vh,t);
            if(!reduced && key=="quiet"){
                var dim=new Color(.012f,.009f,.019f,Ease((t-1.83f)/1.26f));
                if(dim.a>0)Band(vh,0,-540,0,1080,962,dim,dim);
            }
            if(key=="walkingBack"){
                if(!reduced)for(int i=0;i<27;i++){
                    float f=Seed(i+134);
                    float k=Repeat(Seed(i+267)+t*(.092f+.047f*f),1);
                    float size=Sin(k*PI)*f*f;
                    float x=(k*2-1)*1160+284;
                    float y=Seed(i+428)*951-402-97*Sin(k*PI);
                    Glow(vh,x,y,6,5,new Color(.985f,.779f,.461f,.396f*size));
                }
                return;
            }
            if(StoryHands.Live(key) || key is "inTheFold" or "lastOrder")return;
            if(StoryHands.Pocket(key))return;
            if(key=="passage" || key=="holdOpen"){
                bool open=key=="passage";
                if(open && !reduced)Scatter(vh,new Vector2(308,581),t,true);
                float light=reduced?.08f:open?.15f+.22f*(1-Ease(t/.95f)):.066f+.034f*Sin(t*4);
                Glow(vh,open?-648:38,open?-16:37,open?393:218,368,new Color(1,.72f,.32f,light));
                return;
            }
            if(key is "tension" or "palm" or "rightPalm"){
                float glow=reduced?0:Sin(PI*Clamp01(t/1.2f));
                Glow(vh,key=="tension"?-188:-97,key=="tension"?-51:32,180,92,new Color(1,.71f,.26f,.41f*glow));
                return;
            }
            if(key=="stitch"){
                float flash=Ease((t-.44f)/.44f)*(1-Ease((t-.93f)/1.03f));
                Glow(vh,18,-12,149,92,new Color(1,.72f,.24f,.39f*flash));
                return;
            }
            if(key=="untouched"){
                Glow(vh,508,178,702,522,new Color(1,.58f,.26f,.09f*Ease(t/3)));
                for(int i=0;i<24;i++){
                    float h=Repeat(Seed(i)+t*.058f,1);
                    Glow(vh,Seed(i+35)*1226-414+32*h,614*h-237,1.3f,2,new Color(1,.86f,.64f,Sin(PI*h)*.4f));
                }
                return;
            }
            if(key=="inside"){
                float close=reduced?.53f:Ease(t/.76f);
                float slit=531-392*close;
                for(int side=-1;side<=1;side+=2){
                    float y=68+slit*side;
                    Band(vh,0,side*561,0,y-side*561,976,new Color(.014f,.003f,.008f,1),new Color(.038f,.01f,.01f,.99f));
                    Band(vh,0,y,0,-side*51,979,new Color(.027f,.006f,.01f,.99f),Color.clear);
                }
                return;
            }
            if(reduced)return;
            if(key is "dawn" or "bakery" or "baskets" or "lost" or "again"){
                float fade=1-Ease(t/(key=="baskets"?.12f:.59f));
                if(key!="baskets" && fade>0){
                    Color veil=key=="dawn"?new Color(1,.92f,.71f,.82f*fade):new Color(.025f,.01f,.017f,.9f*fade);
                    Band(vh,0,-540,0,1080,960,veil,veil);
                }
                if(key is "lost" or "again")return;
                float bright=key=="dawn"?.28f:.15f;
                Glow(vh,89,297,684,488,new Color(1,.57f,.15f,bright));
                Glow(vh,89,297,210,147,new Color(1,.8f,.46f,bright));
                for(int i=0;i<59;i++){
                    float d=Seed(i+48);
                    float h=Repeat(Seed(i)+t*(.094f+.055f*d),1);
                    Glow(vh,Seed(i+75)*1900-985+h*142,793*h-325,1+2*d,2+2*d,
                        new Color(1,.79f,.43f,Sin(h*PI)*.63f));
                }
                return;
            }
            if(key is "grove" or "arch" or "cart" or "pool"){
                float y=key=="cart"?-130:key=="arch"?-94:-83;
                float value=.31f+.06f*Sin(9.3f*t)+.029f*Sin(16*t);
                Glow(vh,-879,y,269,274,new Color(1,.44f,.084f,value));
                Glow(vh,-879,y,75,83,new Color(1,.68f,.2f,.8f*value));
                if(key!="pool"){
                    for(int i=0;i<43;i++){
                        float f=Repeat(t*(.085f+.07f*Seed(i))+Seed(33+i),1);
                        float d=Seed(i+213);
                        float x=Seed(128+i)*1600-744+90*f+Sin(.7f*t+i)*21;
                        float h=Seed(i+49)*470+139*f-80;
                        Glow(vh,x,h,1+d*3,1+d*3,new Color(1,.82f,.48f,Sin(f*PI)*.69f));
                    }
                    return;
                }
            }
            if(key=="ring"){
                float flash=Ease((t-.46f)/.26f)*(1-Ease((t-.72f)/.67f));
                Glow(vh,-20,23,117,10,new Color(1,.83f,.48f,flash*.66f));
                Glow(vh,-20,23,68,48,new Color(1,.64f,.23f,flash*.51f));
            }
            if(key=="wrist"){
                float tug=Ease(t/.16f)*(1-Ease((t-.17f)/.51f));
                Glow(vh,-779,-104,515,897,new Color(.65f,.032f,.006f,.28f*tug));
                return;
            }
            if(key=="feast"){
                // 합쳐지는 시야를 잠시 닫은 뒤 바닥의 유품부터 보여 준다.
                if(t>=.94f && t<1.7f){
                    float dt=t-.94f;
                    float sting=(1-Ease(dt/.14f))*.29f;
                    var hit=new Color(.72f,.045f,.012f,sting);
                    Band(vh,0,-540,0,1080,960,hit,hit);
                    // 송곳니 끝에서 튀는 방울마다 서로 다른 초속과 낙하 시간을 준다.
                    for(int i=0;i<68;i++){
                        float a=Seed(i+91)*6.28f;
                        float s=dt-Seed(i+61)*.097f;
                        if(s<0)continue;
                        float speed=520+Seed(i+37)*2320;
                        float dx=Cos(a)*speed,dy=Sin(a)*speed*.79f;
                        float px=39+dx*s,py=81+dy*s-1070*s*s;
                        float radius=1.85f+Seed(i+181)*8;
                        var red=new Color(.29f+Seed(i)*.38f,.017f,.019f,.92f*(1-Ease((s-.31f)/.45f)));
                        Band(vh,px,py,-dx*.013f,-(dy-2140*s)*.013f,radius*.6f,red,new Color(.42f,.009f,.02f,0));
                        Dot(vh,px,py,radius,radius,red);
                    }
                }
                float shut=Ease((t-1.48f)/.20f)*(1-Ease((t-2.10f)/.57f));
                if(shut<=0)return;
                for(int k=-1;k<=1;k+=2){
                    float end=-79+k*(720-814*shut);
                    var dark=new Color(.016f,.005f,.008f,.995f);
                    Band(vh,0,k*562,0,end-k*562,979,dark,dark);
                    Band(vh,0,end,0,-k*131,979,dark,new Color(.06f,.009f,.005f,0));
                }
                return;
            }
            if(key is "scoutRoad" or "aidGrip")Spray(vh,t);
            if(key is "rain" or "outpost" or "pool" or "ring" or "keepsake" or "aidGrip" or "raise" or "scoutRoad" or "stranded"){
                for(int i=0;i<(key is "pool" or "ring" or "keepsake"?38:102);i++){
                    float depth=Seed(i+73),h=21+depth*69;
                    float y=Repeat(Seed(i)*1230-t*(650+970*depth),1230)-615;
                    float x=Seed(i+251)*2180-1090+y*.15f;
                    Band(vh,x,y,.15f*h,h,.4f+.56f*depth,
                        new Color(.66f,.81f,.94f,.07f+.14f*depth),new Color(.46f,.71f,.95f,0));
                }
                return;
            }
            if(key=="door"){
                Glow(vh,0,242,698,607,new Color(1,.66f,.27f,.21f));
                float wash=.76f*(1-Ease(t/.57f));
                if(wash>0){
                    var light=new Color(1,.85f,.58f,wash);
                    Band(vh,0,-540,0,1080,960,light,light);
                }
            }
            bool door=key is "door" or "reach";
            bool seam=key=="seam";
            if(!door && !seam && key is not ("camp" or "fire" or "hearth" or "hearthreturn" or "stars"))return;
            float warmth=Sin(11*t)*.016f+Sin(18.7f*t)*.009f+.07f;
            float sx=key switch{"camp"=>419,"fire"=>428,"stars"=>238,"hearth"=>215,_=>0};
            float sy=key switch{"camp"=>-88,"fire"=>-85,"stars"=>-156,"hearth"=>-252,_=>-62};
            if(door || seam){
                float burst=key=="reach"?Ease(t/.38f)*(1-Ease((t-.42f)/1.09f)):0;
                if(key=="reach"){
                    float contact=Ease((hand.touchPressure-.16f)/.14f)*(1-Ease((hand.touchPressure-.34f)/.44f));
                    float glow=.09f+.12f*contact;
                    sx=-3;sy=47;
                    Glow(vh,sx,sy,531,402,new Color(1,.64f,.21f,glow));
                    Glow(vh,sx,sy,129,99,new Color(1,.85f,.42f,glow));
                    Glow(vh,sx,sy,83,11,new Color(1,.96f,.84f,.28f*contact));
                }
                Glow(vh,sx,sy,door?910:430,door?670:330,new Color(1,.75f,.37f,door?.039f+.31f*burst:.09f));
                if(door)Glow(vh,sx,sy,335,17,new Color(1,.9f,.64f,.32f*burst));
            }else if(key!="hearthreturn")Glow(vh,sx,sy,304,261,new Color(1,.36f,.035f,warmth));
            int count=door?94:37;
            for(int i=0;i<count;i++){
                float q=Seed(93+i),life=Repeat(t*(door?.32f:.26f+.24f*q)+Seed(i),1);
                float alpha=Sin(PI*life);
                float x=sx+137*(Seed(i+52)-.5f)+Sin(t*2.3f+i)*26;
                float y=sy+life*(150+q*323);
                if(door || seam){
                    float radius=door?19+life*life*1130:31+life*221;
                    x=sx+Cos(i*12.9f+t*.067f)*radius;
                    y=sy+Sin(i*12.9f+t*.067f)*radius*.66f+life*98;
                }
                float size=.84f+2.7f*q;
                Glow(vh,x,y,size*3,size*3,new Color(1,.48f,.14f,.19f*alpha));
                Glow(vh,x,y,size,size*1.64f,new Color(1,.86f,.49f,.99f*alpha));
            }
        }
    }
}
