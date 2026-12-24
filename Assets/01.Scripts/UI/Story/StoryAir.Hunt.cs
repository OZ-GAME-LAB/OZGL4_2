using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;
using Gesture=GameLab.UI.BagStory.Gesture;

namespace GameLab.UI
{
    public sealed partial class StoryAir
    {
        Gesture action;
        float spoken,impactAt,approach;
        bool nicked;
        bool closingLid,held,heardTap;
        internal void Hunt(string frame,float elapsed,bool still,Gesture signal,float lineTime,bool close,bool gripped,float impact,float patrol,bool cut,bool heard=false)
        {
            if(key==frame && heardTap==heard && reduced==still && nicked==cut && approach==patrol && action==signal && closingLid==close && held==gripped &&
                (still || (time==elapsed && lineTime==spoken && impactAt==impact)))return;
            nicked=cut;approach=patrol;heardTap=heard;
            time=still?4:elapsed;
            reduced=still;
            key=frame;action=signal;
            closingLid=close;held=gripped;
            spoken=still?4:lineTime;impactAt=impact;
            SetVerticesDirty();
        }

        // 전경의 손과 같은 화면 좌표를 쓴다. 선분 너비는 진행 방향에 수직으로 잰다.
        static void Segment(VertexHelper v,Vector2 a,Vector2 b,float r,float s,Color near,Color far)
        {
            Vector2 d=b-a;
            float sq=d.sqrMagnitude;
            if(sq<.001f)return;
            var n=new Vector2(-d.y,d.x)/Sqrt(sq);
            a=new Vector2(a.x-960,540-a.y);b=new Vector2(b.x-960,540-b.y);
            n.y=-n.y;
            int i=v.currentVertCount;
            v.AddVert(a-n*r,near,Vector2.zero);v.AddVert(a+n*r,near,Vector2.zero);
            v.AddVert(b+n*s,far,Vector2.zero);v.AddVert(b-n*s,far,Vector2.zero);
            v.AddTriangle(i,i+1,i+2);v.AddTriangle(i,i+2,i+3);
        }

        static void InkSpot(VertexHelper v,Vector2 a,float r,float tall,Color c)
        {
            float sn=0,cs=1;
            int i=v.currentVertCount;
            v.AddVert(new Vector3(a.x-960,540-a.y),c,Vector2.zero);
            for(int k=0;k<=10;k++){
                v.AddVert(new Vector3(a.x-960+cs*r,540-a.y+sn*tall),c,Vector2.zero);
                if(k>0)v.AddTriangle(i,i+k,i+k+1);
                (sn,cs)=(sn*.809017f+cs*.587785f,cs*.809017f-sn*.587785f);
            }
        }

        // 상처는 표면에, 튀는 핏방울은 처음 쏟아진 방향으로, 고인 피는 아래로 흐른다.
        static void SeepFromCut(VertexHelper v,Vector2 root,float a,float size,float time,int seed)
        {
            if(time<=0)return;
            var dark=new Color(.102f,.002f,.009f,.91f);
            var wet=new Color(.42f,.006f,.015f,.82f);
            var shine=new Color(.996f,.49f,.22f,.64f);
            float length=size*HuntShot.Up(time,0,.074f);
            var line=new Vector2(Cos(a),Sin(a));
            var normal=new Vector2(-line.y,line.x);
            for(int i=0;i<12;i++){
                float u=i/12f;
                var p=root+line*(length*(u-.46f))+normal*((Seed(seed+i)-.5f)*.089f*length);
                float wide=length*(.04f+.097f*Seed(i+31+seed))*Sin(PI*u);
                var q=p+line*(length*.133f);
                Segment(v,p,q,wide,wide*.32f,dark,wet);
                Segment(v,p,q,wide*.52f,wide*.24f,Color.black,dark);
                if(i%3!=0){
                    var glint=p+normal*wide*.83f;
                    Segment(v,glint,glint+line*wide*.73f,wide*.068f,.08f,shine,wet);
                    continue;
                }
                float duration=Max(0,time-.025f*i);
                float distance=size*(.33f+.82f*Seed(i*36+seed))*HuntShot.Up(duration,0,1.66f);
                float width=wide*.32f;
                for(int j=1;j<=10;j++){
                    float k=j*.1f;
                    var next=p+new Vector2(2.1f*Sin(3.2f*j+seed),distance*.1f);
                    Segment(v,p,next,width*(1.34f-k),width*(1.24f-k),dark,dark);
                    Segment(v,p,next,width*.22f,width*.18f,wet,wet);
                    p=next;
                }
                InkSpot(v,p,width*.66f,width,dark);
                InkSpot(v,p-new Vector2(width*.33f,0),width*.11f,width*.22f,shine);
            }
        }

        static void TornEye(VertexHelper v,string key,float t,bool still)
        {
            var b=new HuntShot.Struggle(key,t,still);
            if(b.cuts==0)return;
            for(int i=0;i<b.cuts;i++){
                float dt=b.age-(HuntShot.Strokes[i]-HuntShot.Stab);
                var cut=b.Local(2*i-4,i==4?1.3f:i%2==0?-.7f:1.6f);
                if(!still && dt<.69f){
                    Scatter(v,cut,dt,false,i==4?1.52f:i==0?1.27f:.92f,i*31+6,46);
                    if(i==0||i==4)Spatter(v,cut,dt,667,.71f);
                }
            }
            if(still)return;
            if(key=="predFinishEye"){
                Scatter(v,b.eye,t-HuntShot.Thrust,false,.91f,56);
                Spatter(v,b.eye,t-HuntShot.Thrust,516,.64f);
            }
            if(key=="predBlind")Scatter(v,b.eye,t-.313f,false,1.25f,67);
            Iris(v,.24f*HuntShot.Lurch(key,t));
        }

        static void ShadeRim(VertexHelper v,float alpha,float blood)
        {
            var inner=new Color(.021f,.006f,.025f,0);
            var outer=new Color(.021f+.17f*blood,.006f,.023f,alpha);
            int i=v.currentVertCount;
            for(int k=0;k<=36;k++){
                float theta=k*PI/18;
                Vector2 ray=new Vector2(Cos(theta),Sin(theta));
                v.AddVert(Vector2.Scale(ray,new Vector2(665,327)),inner,Vector2.zero);
                v.AddVert(Vector2.Scale(ray,new Vector2(1440,807)),outer,Vector2.zero);
                if(k>0){int j=i+2*k;v.AddTriangle(j-2,j-1,j);v.AddTriangle(j,j-1,j+1);}
            }
        }

        static void Iris(VertexHelper v,float q,float a=1)
        {
            if(q<=.005f)return;
            var shade=new Color(.005f,.001f,.007f,a);
            var fade=new Color(.03f,.001f,.007f,0);
            for(int j=-1;j<=1;j+=2){
                int n=v.currentVertCount;
                for(int k=0;k<37;k++){
                    float x=k/18f-1;
                    float y=540*(1-q)*(1-.43f*x*x)+34-83*q;
                    v.AddVert(new Vector3(963*x,j*544),shade,Vector2.zero);
                    v.AddVert(new Vector3(963*x,j*y),shade,Vector2.zero);
                    v.AddVert(new Vector3(963*x,j*(y-117)),fade,Vector2.zero);
                    if(k==0)continue;
                    for(int h=0;h<2;h++){
                        int f=n+k*3+h;
                        v.AddTriangle(f-3,f,f+1);v.AddTriangle(f-3,f+1,f-2);
                    }
                }
            }
        }

        static void RainStreaks(VertexHelper v,float t,float strength)
        {
            for(int i=0;i<142;i++){
                float z=Seed(i+51);
                float y=Repeat(Seed(i+97)*1200+t*(827+800*z),1180)-78;
                float x=Repeat(Seed(i+83)*2090-.22f*y,2010)-14;
                float len=27+z*z*71;
                Color c=new Color(.63f,.81f,1,(.11f+z*.23f)*strength);
                var g=c;g.a=0;
                Segment(v,new Vector2(x+.21f*len,y-len),new Vector2(x,y),.1f,.51f+.68f*z,g,c);
            }
        }

        // 시야에 맺힌 물방울은 화면에, 튕겨 나오는 나무 조각과 피는 충돌 지점에 붙는다.
        static void Scatter(VertexHelper v,Vector2 origin,float t,bool splinter,float size,int seed=0,int count=0)
        {
            if(t<0 || t>1.6f)return;
            int end=seed+(count>0?count:splinter?33:64);
            for(int i=seed;i<end;i++){
                float a=Seed(i+341),b=Seed(i+207);
                float dt=t-.04f*Seed(i+15);
                float life=dt/(.33f+.96f*b);
                if(life<0 || life>1)continue;
                float vx=(2*a-1)*1180,vy=-280-1350*b;
                float radius=.88f+Seed(i+674)*Seed(i+755)*6;
                float dx=dt*vx,dy=dt*(vy+1560*dt);
                float alpha=1-Ease((life-.49f)*1.96f);
                var p=origin+new Vector2(dx,dy)*size;
                if(p.x< -39 || p.x>1960 || p.y>1103 || p.y< -41)continue;
                if(splinter){
                    float angle=dt*(14+38*b)+45*a;
                    Vector2 e=new Vector2(Cos(angle),Sin(angle))*(9+18*b);
                    var ridge=p+e*.44f;
                    var face=new Color(.58f,.18f,.048f,alpha);
                    var dry=new Color(.25f,.037f,.01f,alpha);
                    var edge=new Color(.96f,.49f,.147f,alpha);
                    Segment(v,p-e,ridge,.2f,radius,dry,face);
                    Segment(v,ridge,p+e,radius,.03f,face,dry);
                    if(radius>2){
                        var n=new Vector2(-e.y,e.x).normalized*radius*.71f;
                        Segment(v,p-e*.63f,ridge+n,.09f,.24f*radius,edge,edge);
                        Segment(v,ridge+n,p+e,.24f*radius,.06f,edge,face);
                    }
                }else{
                    var head=new Color(.36f+.24f*b,.009f,.023f,alpha);
                    var tip=new Color(.079f,.003f,.013f,alpha*.34f);
                    Segment(v,p-new Vector2(vx,vy+dt*3120)*.026f,p,.11f,radius,tip,head);
                    InkSpot(v,p,radius,radius,head);
                    if(radius>3.4f)InkSpot(v,p-new Vector2(radius*.24f,radius*.52f),.49f*radius,.16f*radius,new Color(.97f,.37f,.26f,.47f*alpha));
                }
            }
        }

        static void Spatter(VertexHelper v,Vector2 origin,float t,float radius,float alpha)
        {
            if(t<0 || alpha<=0)return;
            for(int i=0;i<25;i++){
                float z=Seed(i+301),spread=Seed(i+480);
                float angle=6.283f*Seed(i+769);
                float dt=t-.13f*spread;
                if(dt<=0)continue;
                var a=origin+new Vector2(Cos(angle),Sin(angle)*.8f)*spread*radius;
                float s=(z*z*z*9+1.1f)*Ease(dt*17);
                float slip=(1-Exp(-dt*.92f))*z*z*z*91;
                Color c=new Color(.33f+.09f*z,.014f,.024f,alpha*.91f);
                Vector2 b=a+new Vector2(.06f,1)*slip;
                if(s>3)Segment(v,a,b,s*.33f,s*.72f,new Color(.23f,.007f,.011f,alpha*.37f),c);
                InkSpot(v,b,s,s*1.16f,c);
                if(s>5)InkSpot(v,b-new Vector2(.25f*s,-.52f*s),.23f*s,.3f*s,new Color(.77f,.13f,.09f,.46f*alpha));
            }
        }

        float stainStart,polished;
        internal void WornLetter(float start,float clean)
        {
            if(stainStart==start && polished==clean)return;
            stainStart=start;polished=clean;
            SetVerticesDirty();
        }

        void Tarnish(VertexHelper v)
        {
            if(polished>=1 || stainStart<=0)return;
            // 가로로 문질러진 금속의 결. 글자 끝만 흐린 상태로 남긴다.
            float left=stainStart-12+polished*63;
            for(int i=0;i<36;i++){
                float f=Seed(101+i);
                float y=433+(f-.5f)*87;
                float x=left+14*Seed(i+25);
                var bronze=new Color(.39f,.182f,.043f,(1-polished)*(.08f+.18f*Seed(i+84)));
                Segment(v,new Vector2(x-14,y+6),new Vector2(x+23+54*Seed(41+i),y-3),
                    .26f+Seed(i+21),1+5*Seed(i+9),bronze,bronze);
            }
        }

        static void FineThread(VertexHelper v,Vector2 a,Vector2 b,Vector2 c,Vector2 d,float w,float alpha)
        {
            var p=a;
            for(int i=1;i<=22;i++){
                float t=i/22f,s=1-t;
                var q=s*s*s*a+3*s*s*t*b+3*t*t*s*c+t*t*t*d;
                var low=new Color(.28f,.088f,.021f,alpha);
                var bright=new Color(1,.69f,.29f,alpha);
                Segment(v,p,q,w,w,low,low);
                Segment(v,p-Vector2.up,q-Vector2.up,w*.37f,w*.33f,bright,bright);
                p=q;
            }
        }

        static void Link(VertexHelper v,Vector2 at,float heading,float roll,float scale,float alpha)
        {
            // 90도씩 비틀린 링크에 시야각과 법선에 맞춰 반사를 준다.
            float s=Sin(heading),c=Cos(heading);
            var right=new Vector2(c,s);var down=new Vector2(-s,c);
            Vector2 prev=default;
            for(int j=0;j<=16;j++){
                float r=j*PI/8;
                float ca=Cos(r),sa=Sin(r);
                Vector2 here=at+scale*(right*(ca*25f+Sign(ca)*7)+down*sa*14*roll);
                if(j>0){
                    float light=Clamp01(-sa*.69f-ca*.34f);
                    var iron=Color.Lerp(new Color(.119f,.071f,.062f,alpha),new Color(.67f,.47f,.26f,alpha),light);
                    var edge=new Color(.028f,.015f,.016f,alpha*.94f);
                    Segment(v,prev,here,7*scale,7*scale,edge,edge);
                    Segment(v,prev,here,4.3f*scale,4.3f*scale,iron,iron);
                    if(light>.38f){
                        var spec=new Color(1,.84f,.56f,alpha*light);
                        Segment(v,prev-Vector2.up*2,here-Vector2.up*2,scale,scale,spec,spec);
                    }
                }
                prev=here;
            }
        }

        // 양손의 금속 고리와 쇠사슬은 같은 원근을 쓴다. 뒤에 손가락만 펼 때 쇠사슬은 다시 감기지 않는다.
        static void WristLinks(VertexHelper v,string key,float t,bool still)
        {
            bool locking=key=="predChain";
            float time=still?0:t;
            float zoom=HuntShot.CuffLens(key,time);
            float scale=1/(1-zoom);
            float close=still || !locking?1:HuntShot.Up(t,.11f,.525f);
            float jerk=still?0:locking?HuntShot.Hit(t,.54f,.157f):.43f*HuntShot.Hit(t,key=="predReopen"?.62f:.39f,.08f);
            float kick=jerk*Sin(t*42);
            Vector2 At(float x,float y)=>new Vector2(960+(x-960)*scale,540+(y-540)*scale);
            for(int side=-1;side<=1;side+=2){
                bool left=side<0;
                var a=left?At(233,783):At(1696,787);
                var b=left?At(391,817):At(1529,816);
                Vector2 pt=a;
                for(int i=1;i<=16;i++){
                    float u=Min(i/16f,close);
                    if(u<.001f)break;
                    var q=Vector2.Lerp(a,b,u)+new Vector2(0,-7*Sin(PI*u)*scale);
                    float glint=HuntShot.Hit(u,close-.24f,.19f)*(.14f+.76f*jerk+.4f*(1-close));
                    var metal=Color.Lerp(new Color(.218f,.103f,.052f),new Color(.563f,.333f,.134f),glint);
                    var dawn=Color.Lerp(new Color(.45f,.219f,.079f),new Color(.94f,.713f,.419f),glint);
                    var shade=new Color(.012f,.007f,.015f,.69f);
                    var edge=new Color(.083f,.037f,.023f);
                    Segment(v,pt+Vector2.up*9,q+Vector2.up*9,18*scale,18*scale,shade,shade);
                    Segment(v,pt,q,15*scale,15*scale,edge,edge);
                    Segment(v,pt-Vector2.up*5,q-Vector2.up*5,10*scale,10*scale,metal,metal);
                    Segment(v,pt-Vector2.up*12,q-Vector2.up*12,1.65f*scale,1.65f*scale,dawn,dawn);
                    pt=q;
                    if(u>=close)break;
                }
            }
            var from=At(482,844);
            var to=At(1435,843);
            Lash(v,from,to,1,17+(1-close)*399+23*kick,17*kick,1);
            Link(v,from,.77f,1,scale*1.06f,1);
            Link(v,to,-.77f,1,scale*1.06f,1);
        }

        static void Lash(VertexHelper v,Vector2 from,Vector2 to,float progress,float droop,float swing,float alpha)
        {
            float dist=(to-from).magnitude;
            int count=Clamp(RoundToInt(dist/39),6,36);
            float scale=dist/count/39f;
            for(int j=0;j<=count;j++){
                float u=j/(float)count;
                if(u>progress)break;
                float arc=u*PI;
                float y=droop*Sin(arc)+swing*Sin(arc*2);
                Vector2 p=Vector2.Lerp(from,to,u)+new Vector2(0,y);
                float heading=Atan2(to.y-from.y+PI*(droop*Cos(arc)+2*swing*Cos(arc*2)),to.x-from.x);
                Link(v,p,heading,j%2==0?1:.24f+.12f*Sin(u*9+swing*.04f),scale,alpha);
            }
        }

        // 구겨지는 가죽의 봉제선을 따라 두 금속 고리에서 검붉은 실이 돋아난다.
        // 양쪽 버클 쪽으로부터 한 땀씩 잠긴다. 눈을 깜빡이는 동안 외형이 바뀐다.
        void TakeGrip(VertexHelper v)
        {
            float t=time;
            float draw=HuntShot.Up(t,0,.39f)*(1-HuntShot.Up(t,.61f,1));
            float shut=HuntShot.Hit(t,.495f,.058f);
            float recoil=HuntShot.Hit(t,.576f,.069f);
            float swell=Clamp01(draw*.69f+shut*.35f);
            float vanish=1-HuntShot.Up(t,.65f,.89f);
            float s=scale*(1+(final?.136f:.074f)*draw);
            Vector2 origin=new Vector2(960+hem.x,540-hem.y);
            Color dark=new Color(.017f,.006f,.023f,.43f*swell);
            Band(v,0,-540,0,1080,964,dark,dark);
            ShadeRim(v,.84f*swell,.34f*draw);
            for(int side=-1;side<=1;side+=2){
                float lag=side>0?0:.058f;
                for(int row=0;row<(final?4:2);row++){
                    float start=.032f+.059f*row+lag;
                    float pull=HuntShot.Up(t,start,start+.24f);
                    float fade=vanish*HuntShot.Up(t,start,start+.08f);
                    if(fade<.008f)continue;
                    var baseAt=origin+new Vector2(156*side,-199)*s;
                    var last=baseAt;
                    var end=last;
                    float width=0;
                    for(int i=1;i<=28;i++){
                        float k=Min(pull,i/28f);
                        float arc=Sin(k*PI);
                        float run=216*k;
                        float x=side*(156+(row-1.91f)*(26+8*row)*arc+15*Sin(k*5.17f+row)*arc-run*.46f);
                        float y=-199+run*.49f+23*Sin(k*6.14f+row)*arc+(row>1?-65:43)*arc;
                        if(row==3)y-=106*k;
                        if(row==2)y-=32*k;
                        float nick=Seed(i+41*(row+2)+side)*2-1;
                        end=origin+new Vector2(x+2.8f*nick*arc,y+2.4f*nick*arc)*s;
                        float w=(1-k*.72f)*s*(4.3f+1.13f*nick)*(1-.47f*recoil);
                        Color furrow=new Color(.09f,.009f,.019f,.94f*fade);
                        Color wet=new Color(.54f,.051f,.032f,.79f*fade);
                        Color edge=new Color(.98f,.39f,.17f,.58f*fade);
                        Segment(v,last,end,width,w,furrow,furrow);
                        Segment(v,last-.27f*width*Vector2.up,end-.27f*w*Vector2.up,width*.48f,w*.49f,wet,wet);
                        if(nick>.01f)Segment(v,last-.76f*width*Vector2.up,end-.76f*w*Vector2.up,.37f*width,.06f*w,edge,edge);
                        if(i%4==3 && k<pull && row<2){
                            Vector2 dir=new Vector2(side*(6.4f-1.4f*nick),5.3f+2.8f*nick)*s;
                            var cord=new Color(.81f,.39f,.092f,.86f*fade);
                            Segment(v,end-dir,end+dir,w*.48f,w*.67f,furrow,furrow);
                            Segment(v,end-dir*.83f,end+dir*.74f,.72f*s,.65f*s,cord,cord);
                        }
                        width=w;last=end;
                        if(k>=pull)break;
                    }
                    if(pull<1)InkSpot(v,end,2.3f*s,2.7f*s,new Color(.75f,.14f,.049f,fade));
                    if(row==0){
                        float d=HuntShot.Up(t,.27f+lag,.72f+lag);
                        Vector2 at=baseAt+new Vector2(11*side*d,11+162*d*d)*s;
                        if(d<1 && d>0){
                            var shade=new Color(.29f,.003f,.008f,fade);
                            var tail=at-new Vector2(0,s*(6+20*d));
                            Segment(v,tail,at,.28f*s,3.3f*s,shade,shade);
                            InkSpot(v,at,3.42f*s,4.72f*s,shade);
                            InkSpot(v,at-new Vector2(2,1),1.03f*s,2.2f*s,new Color(.99f,.55f,.23f,.76f*fade));
                        }
                    }
                }
            }
            if(shut>.002f)Iris(v,.99f*shut,shut);
            if(recoil>.003f){
                var eye=origin-Vector2.up*198*s;
                Glow(v,eye.x-960,540-eye.y,58*s,21*s,new Color(.86f,.087f,.013f,.5f*recoil));
            }
        }

        void BindClasp(VertexHelper v)
        {
            float t=time*2.68f;
            float open=HuntShot.Up(t,.60f,1.15f),close=HuntShot.Up(t,1.43f,1.96f);
            float fall=HuntShot.Up(t,1.87f,2.62f);
            float snap=Sin(37*t)*HuntShot.Hit(t,1.52f,.23f);
            var basePoint=new Vector2(960+hem.x,540-hem.y);
            var from=basePoint+new Vector2(163,-163)*scale;
            if(open>0)Lash(v,from,new Vector2(2060,820+370*fall),open,156*(1-close)+129*fall+20*snap,
                83*(1-open)+21*snap,1-fall);
            float other=HuntShot.Up(t,1.02f,1.47f);
            if(other>0)Lash(v,basePoint+new Vector2(-172,-174)*scale,new Vector2(-240,980+291*fall),other,
                115*(1-close)+35*fall,36*snap,1-fall);
        }

        // 숲길의 원근을 따라 두 사람의 속도와 보폭을 다르게 잡는다. 대사가 바뀌어도 되돌아가지 않는다.
        static void Patrol(VertexHelper v,float road,float time,bool leaving,bool still,bool heard)
        {
            for(int k=1;k>=0;k--){
                float along=HuntShot.Up(road,.1f+.5f*k,4.16f+1.19f*k);
                // 앞사람은 불을 끄고 남는다. 생환 때 나침반 소리를 들을 수 있는 거리다.
                float lag=k==0?1.76f:.04f;
                float back=leaving?HuntShot.Up(time,lag,lag+1.87f):0;
                float step=still?0:Min(road,4.05f+1.06f*k)*(.94f+.071f*k)+.33f*k;
                step+=leaving&&!still?Clamp(time-lag,0,1.85f)*1.27f:0;
                float drive=still?0:leaving?Sin(PI*back):Sin(PI*along);
                float phase=step*2*PI;
                float sway=still?0:Sin(phase)*drive;
                float jog=still?0:Abs(Cos(phase))*drive;
                float glance=k==0&&leaving&&!still?HuntShot.Hit(time,1.29f,.47f):0;
                float x=1075+42*k-along*(206-35*k)+back*(k==0?-79:209)+7*sway-11*glance;
                float y=292-21*k+along*(98-18*k)-back*(k==0?4:86);
                float scale=(.62f+.78f*along-.12f*k)*(1-(k==0?.025f:.44f)*back);
                float alpha=(.63f+.35f*along)*(k==0?1-HuntShot.Up(back,.82f,.92f):1-HuntShot.Up(back,.45f,.96f));
                // 달려 내려가는 불빛은 작아지고 나무 뒤에 선 사람의 불빛은 제자리에서 꺼진다.
                if(k==0 && leaving && !still){
                    alpha*=1-HuntShot.Up(time,3.012f,3.154f);
                    x+=12*HuntShot.Up(time,2.72f,3.015f);
                }
                // 소리를 들은 대원은 불을 감춘다. 젖은 돌 위의 마지막 반사만 조금 늦게 사라진다.
                if(heard && k==0 && leaving && !still && time>2.94f && time<3.62f){
                    float last=HuntShot.Up(time,2.94f,3.08f)*(1-HuntShot.Up(time,3.18f,3.62f));
                    for(int i=0;i<6;i++){
                        float band=last*(1-i*.142f);
                        Glow(v,775-960-4*i+(Seed(i+39)-.5f)*17,540-386-(i+1)*5.9f,
                            (13+18*Seed(i+39))*band,1.73f,new Color(1,.59f,.24f,.42f*band));
                    }
                    Glow(v,775-960,540-387,63,8,new Color(.96f,.47f,.17f,.23f*last));
                }
                if(alpha<.012f)continue;
                var dusk=new Color(.011f,.041f,.079f,alpha);
                var fold=new Color(.031f,.098f,.154f,alpha);
                var gold=new Color(.78f,.3f,.072f,alpha*.92f);
                var feet=new Vector2(x,y);
                var shoulder=feet+new Vector2(-1+3*sway,-60-3*jog)*scale;
                float facing=k==0?-1:1;
                var hand=shoulder+new Vector2((19+3*sway)*facing,-6+5*sway-11*glance)*scale;
                Vector2 flame=hand+new Vector2((5*sway+3*glance)*facing,16-2*jog)*scale;
                float flare=alpha*(still?1:.92f+.065f*Sin(23*step+12)+.034f*Sin(37*step));
                Glow(v,flame.x-960,540-y,49*scale,7*scale,new Color(.96f,.47f,.17f,.39f*flare));
                for(int j=-1;j<=1;j+=2){
                    Vector2 toe=feet+new Vector2(j*(6+3*sway),-6*Max(0,j*sway))*scale;
                    Vector2 knee=feet+new Vector2(j*4-5*sway,-19+2*jog)*scale;
                    Segment(v,toe,knee,3.3f*scale,4*scale,dusk,dusk);
                    Segment(v,knee,shoulder,4*scale,7*scale,dusk,dusk);
                }
                var hood=shoulder+new Vector2(-1,-8)*scale;
                InkSpot(v,hood,8*scale,10*scale,dusk);
                var lap=feet+new Vector2(5*sway,-18)*scale;
                Segment(v,shoulder,lap,9*scale,18*scale,dusk,dusk);
                Segment(v,hood,lap+Vector2.right*(9*scale),6*scale,5*scale,fold,dusk);
                Segment(v,shoulder,hand,6*scale,3*scale,dusk,dusk);
                Segment(v,shoulder+new Vector2(7*facing,0)*scale,lap+new Vector2(16*facing,0)*scale,1.52f*scale,.2f,gold,dusk);
                Segment(v,hand,flame,1.1f*scale,1.4f*scale,dusk,gold);
                Glow(v,flame.x-960,540-flame.y,31*scale,39*scale,new Color(1,.47f,.13f,.19f*flare));
                Glow(v,flame.x-960,540-flame.y,12*scale,13*scale,new Color(1,.49f,.14f,.69f*flare));
                InkSpot(v,flame,3.3f*scale,5.8f*scale,new Color(1,.91f,.58f,flare));
                // 젖은 오솔길의 반사광은 발치에만 끊어져 비친다.
                for(int z=0;z<7;z++){
                    float d=Seed(z+39);
                    float shimmer=still?1:.72f+.28f*Sin(7*step+13*z);
                    Glow(v,flame.x-960+(d-.5f)*17-4*z,540-y-(z+1)*5.9f,
                        (10+13*d)*scale,1.63f,new Color(1,.64f,.3f,flare*.38f*(1-z/8f)*shimmer));
                }
            }
        }

        // 고리 사이의 길이를 유지한다. 앞 고리가 돌에 걸릴 때 뒤쪽부터 흔들림이 죽는다.
        // 끝 고리가 돌 위에 먼저 닿고, 위의 고리는 한 박자 늦게 떨어진다.
        static void WalkChain(VertexHelper v,float t,bool next)
        {
            var stride=new HuntStride(next,t);
            float along=next?.247f+.31f*stride.step:.247f*stride.step;
            float jerk=stride.pull;
            Vector2 prev=default;
            const int count=19;
            for(int j=0;j<=count;j++){
                float k=j/(float)count;
                float release=1-HuntShot.Up(t,(next?.31f:.54f)+.13f*(1-k),(next?.66f:.76f)+.14f*(1-k));
                float tug=HuntShot.Up(t,.047f+.133f*k,.239f+.144f*k)*release;
                float bounce=HuntShot.Hit(t,(next?.699f:.804f)+.11f*(1-k),.107f);
                float x=.417f+.096f*(1-k)+.057f*Sin(PI*k*1.64f)+.11f*tug+.02f*bounce;
                float z=along-.437f+.731f*k-.079f*tug-.056f*Sin(k*PI);
                float high=.021f+.58f*Pow(1-k,3.4f)+.36f*tug+.018f*bounce;
                var p=stride.Pixel(x,high,z);
                if(j>0){
                    float angle=Atan2(p.y-prev.y,p.x-prev.x);
                    float scale=Min(1.91f,(p-prev).magnitude/41);
                    if(p.x<2060 && p.y<1300){
                        float roll=j%2==0?.86f:.27f+.18f*Sin(k*19+jerk*7);
                        Vector2 mid=(p+prev)*.5f;
                        if(high<.13f)InkSpot(v,mid+new Vector2(7,13+high*111),23*scale,14*scale,new Color(.018f,.014f,.029f,.51f));
                        Link(v,mid,angle,roll,scale,1);
                    }
                }
                prev=p;
            }
        }

        static void LooseChain(VertexHelper v,float t,bool lay,bool still)
        {
            float travel=still?.61f:Repeat(t,1.28f);
            float snag=HuntShot.Hit(travel,.41f,.12f);
            float slide=HuntShot.Up(travel,.48f,1.09f);
            float release=lay?(still?1:HuntShot.Up(t,.025f,.62f)):0;
            float tilt=lay?1.05f:.79f;
            float alpha=lay?1-HuntShot.Up(t,.21f,.66f):1;
            if(alpha<=0)return;
            Vector2 p=lay?new Vector2(363,385+739*release):new Vector2(591+18*snag+38*slide,414-71*snag);
            for(int i=0;i<32;i++){
                float h=i/31f;
                float phase=still?0:Sin(10*t-8*h);
                float a=lay?
                    .46f*Cos(PI*h)+(.26f*(1-h))*phase+release*.44f:
                    .15f+.12f*phase+(.33f+.41f*(1-snag))*Sin(10.21f*h+.42f)+.19f*snag;
                float span=tilt*(1+.82f*h);
                float y=lay?0:h*((1-snag)*42+11*phase);
                float bounce=still?0:Max(0,Sin(t*15-6*h))*24*HuntShot.Hit(travel,.58f,.25f);
                Vector2 loc=p+new Vector2(0,y-bounce);
                if(loc.y<1158 && loc.x<2030){
                    Glow(v,loc.x-960,524-loc.y-bounce,58*span,15*span,new Color(.03f,.01f,.04f,.74f*alpha));
                    Link(v,loc,a,i%2!=0?.29f+phase*.17f:1,span,alpha);
                }
                p+=new Vector2(Cos(a),Sin(a))*42*span;
            }
            if(!lay&&!still){
                float dt=travel-.48f;
                for(int j=0;j<13;j++){
                    float x=Seed(j+10),age=dt/(.12f+.25f*x);
                    if(age<0||age>=1)continue;
                    Vector2 tip=new Vector2(592+age*(320*x-177),344-(1-age)*age*197*x);
                    Segment(v,tip,tip+new Vector2(7-14*x,3),.15f,1.44f,
                        new Color(1,.34f,.05f,0),new Color(1,.68f,.24f,(1-age)*.82f));
                }
            }
        }

        static void Splash(VertexHelper v,Vector2 p,float dt,float scale)
        {
            if(dt<0 || dt>=1.46f)return;
            for(int j=0;j<20;j++){
                float x=Seed(136+j),s=Seed(197+j);
                float a=dt/(.24f+.51f*s);
                if(a>=1)continue;
                Vector2 at=p+new Vector2((x-.5f)*a*365,(-327*s*(1-a)+35*(x-.5f))*a)*scale;
                Segment(v,at,at+new Vector2(5.4f-10.8f*x,6.8f-12.1f*a)*scale,
                    2.3f*s*scale,.38f*scale,new Color(.71f,.87f,1,.8f*(1-a)),new Color(.38f,.48f,.62f,0));
            }
            for(int i=0;i<3;i++){
                float f=dt-.15f*i;
                if(f<=0 || f>1)continue;
                float rad=(18+156*Sqrt(f))*scale;
                var c=new Color(.54f,.79f,1,.59f*(1-f));
                var a=p+new Vector2(rad,0);
                for(int k=1;k<=22;k++){
                    float angle=PI*k/11;
                    var b=p+new Vector2(rad*Cos(angle),rad*.084f*Sin(angle));
                    if(k%5!=2)Segment(v,a,b,1.4f*(1-f)*scale,.64f*scale,c,c);
                    a=b;
                }
            }
        }

        void AfterShock(VertexHelper v)
        {
            float t=time;
            if(key=="predPocket"){
                // 13층에 멎은 피를 보여 주고, 지퍼가 다시 열릴 때까지 떨어뜨리지 않는다.
                float strain=reduced?0:2.1f*Sin(t*2.64f);
                float load=1/(1-.061f*HuntShot.Up(reduced?0:t,.56f,6.89f));
                var hem=new Vector2(960-218*load,540+405*load+strain);
                Glow(v,hem.x-960,540-hem.y,12,17,new Color(.62f,.008f,.006f,.42f));
                if(!reduced)Iris(v,.88f*(1-HuntShot.Up(t,0,.87f))+.088f*HuntShot.Hit(t,1.62f,.36f),.98f);
                return;
            }
            if(reduced)return;
            float beat=HuntShot.Hit(t,.11f,.19f)+.68f*HuntShot.Hit(t,.78f,.13f)+.34f*HuntShot.Hit(t,1.54f,.15f);
            if(key=="predSpill"){
                if(t<HuntShot.Reveal){
                    JoinWater(v,t);
                    return;
                }
                t-=HuntShot.Reveal;
                Splash(v,new Vector2(1135,843),t-.125f,1.3f);
                Splash(v,new Vector2(782,767),t-.83f,.91f);
                Splash(v,new Vector2(1756,519),t-1.29f,.78f);
                Iris(v,.21f+.4f*(1-HuntShot.Up(t,.03f,.83f))+.088f*beat,.86f);
            }else if(key=="predEmpty"){
                Iris(v,.29f+.15f*beat,.97f);
                HemDrip(v,t,.28f,.779f,.721f,5.3f);
                HemDrip(v,t,.318f,.765f,.981f,4.6f);
                HemDrip(v,t,.351f,.862f,1.124f,6.2f);
                Splash(v,new Vector2(1269,914),t-1.416f,.84f);
                Spatter(v,new Vector2(1244,839),t-1.425f,171,.87f);
            }else{
                Splash(v,new Vector2(782,782),Repeat(t+.62f,2.38f),.29f);
                Splash(v,new Vector2(1121,900),Repeat(t,1.74f),.4f);
                Iris(v,.27f+.05f*Sin(t*3.53f),.94f);
            }
        }

        // 갈라진 뿌리에 깊이 박힌 검. 진액이 늘어지다 끊기고, 손이 안으로 꺾일 때 얇은 가지가 다시 튄다.
        static void CatchRoot(VertexHelper v,Vector2 wound,float t)
        {
            float rise=HuntShot.RaiseBlade(t);
            if(t<HuntShot.Rebound+.24f && rise>.015f){
                HuntShot.CutPose("predStrain",t,out var edge,out float a);
                var along=HuntShot.Steel(a);
                var dull=new Color(.23f,.014f,.009f);
                var resin=new Color(.69f,.097f,.019f,.99f);
                for(int k=0;k<3;k++){
                    float snap=.569f+.102f*k;
                    float rip=HuntShot.Up(t,snap,snap+.143f);
                    float high=HuntShot.Up(t,snap+.03f,snap+.2f);
                    float r=(1.7f+k)*(.8f-.5f*rise);
                    Vector2 anchor=wound+new Vector2((k-1)*26,11*k-7);
                    Vector2 under=edge+along*Max(16+37*k,HuntShot.HiddenSteel(edge,along))+new Vector2(5,11+8*k);
                    Vector2 join=Vector2.Lerp(under,anchor,.56f)+new Vector2(11*rise,26*rise);
                    Vector2 upper=Vector2.Lerp(join,under,rip);
                    Vector2 lower=Vector2.Lerp(join,anchor,high);
                    Segment(v,under,upper,4+r,r,resin,dull);
                    Segment(v,lower,anchor,r,9+r,dull,resin);
                    Segment(v,under,upper,.81f,.16f,new Color(.99f,.42f,.13f),resin);
                    if(rip>=.1f && high<1)InkSpot(v,lower,3.1f,3+12*high,resin);
                    InkSpot(v,under,r*3.57f,r*2.13f,dull);
                }
            }
            float dt=t-HuntShot.Rebound;
            Scatter(v,wound,dt,true,.39f);
            Scatter(v,wound,dt,false,.39f);
        }

        // 칼등 아래로 끌려 올라온 진액은 다시 내리쳐도 남아 있다.
        static void SapOnEdge(VertexHelper v,string shot,float t,int cuts)
        {
            if(cuts==0)return;
            HuntShot.CutPose(shot,t,out Vector2 edge,out float a);
            var axis=HuntShot.Steel(a);
            float hidden=HuntShot.HiddenSteel(edge,axis);
            var side=new Vector2(-axis.y,axis.x);
            var dark=new Color(.145f,.006f,.012f,.97f);
            var wet=new Color(.54f,.019f,.024f,.88f);
            var shine=new Color(1,.39f,.18f,.88f);
            for(int i=0;i<cuts;i++){
                float from=17+i*13,span=47+27*i+Seed(i+71)*61;
                if(span<hidden)continue;
                from=Max(from,hidden);
                float l=Seed(i+32)*.109f-.045f;
                Vector2 p=edge+axis*from+side*(from*l);
                Vector2 q=edge+axis*span+side*(span*l);
                Segment(v,p,q,2+i*.72f,.23f,dark,wet);
                Segment(v,p,p+(q-p)*.43f,1.4f,.16f,wet,shine);
                float r=2.2f+2.5f*Seed(i+48);
                InkSpot(v,q,r,r*.69f,dark);
                InkSpot(v,q-new Vector2(1,1),r*.56f,.82f,wet);
            }
            // 빛을 받는 잘린 섬유 몇 올만 칼날 앞으로 나오게 한다.
            if(hidden<1)return;
            var lip=edge+axis*hidden;
            float wetness=HuntShot.Up(hidden,0,45);
            float r0=hidden*.126f;
            Segment(v,lip-side*(r0+7),lip+side*(r0+8),3.7f,5.2f,dark,dark);
            for(int i=0;i<6;i++){
                var w=lip+side*((i-2.5f)*r0*.53f);
                float len=(12+26*Seed(i+51))*wetness;
                var end=w+new Vector2(.87f*len,.39f*len-4);
                Segment(v,w-axis*6,end,1.8f+3*Seed(i+39),.06f,dark,wet);
                Segment(v,w,w+(end-w)*.7f,.85f,.08f,wet,shine);
            }
        }

        // 칼에 묻어 따라 나온 진액. 길이가 한계에 이르면 양 끝이 서로 다른 속도로 튕겨 나간다.
        static void DrawResin(VertexHelper v,Vector2 anchor,Vector2 steel,float age,float strength,int index)
        {
            if(age<0 || age>.25f)return;
            float stretch=(steel-anchor).magnitude;
            if(stretch<16)return;
            float span=96+strength*92+43*Seed(index*13+2);
            float snap=HuntShot.Up(stretch,span,span+102);
            float tail=HuntShot.Up(age,.151f,.246f);
            float parted=Max(tail,snap);
            if(parted>=1)return;
            float r=Lerp(6.8f,1.12f,Clamp01(stretch/span))*(.69f+.41f*strength);
            var dark=new Color(.14f,.003f,.009f);
            var wine=new Color(.51f,.018f,.021f);
            var shine=new Color(.97f,.38f,.17f,.81f);
            for(int side=0;side<2;side++){
                var at=side==0?anchor:steel;
                float thick=r*2.35f;
                for(int j=1;j<=6;j++){
                    float f=j/6f;
                    float u=side==0?.61f*f*(1-parted):1-.39f*f*(1-Sqrt(parted));
                    float sag=Sin(PI*u);
                    var b=Vector2.Lerp(anchor,steel,u)+new Vector2((6+4*index)*sag,(29+parted*67)*sag);
                    float width=r*(.65f+1.7f*Pow(1-f,3)+parted*f*f);
                    Segment(v,at,b,thick+.47f,width+.47f,dark,dark);
                    Segment(v,at,b,thick*.68f,width*.68f,wine,dark);
                    Vector2 rail=new Vector2(-.62f,-.34f);
                    Segment(v,at+rail*thick,b+rail*width,thick*.147f,width*.104f,shine,wine);
                    if(j==6 && parted>.04f){
                        InkSpot(v,b,width*1.14f,width*1.69f,wine);
                        InkSpot(v,b-Vector2.one*.31f,width*.44f,width*.51f,shine);
                    }
                    at=b;thick=width;
                }
            }
        }

        // 18개의 짧은 갈라짐이 칼의 진행 방향을 따라 생긴다.
        // 타격이 끝나면 관성도 사라지고 찢긴 올만 남는다.
        static void RivenHeart(VertexHelper v,float t)
        {
            var grain=new Vector2(.8346f,.5508f);
            var inward=new Vector2(-grain.y,grain.x);
            var core=new Vector2(730,806);
            float last=HuntShot.Up(t,HuntShot.LastBlow,HuntShot.LastBlow+.19f);
            var inner=new Color(.067f,.002f,.007f,.87f);
            for(int n=0;n<HuntShot.Blows.Length;n++){
                var b=HuntShot.Blows[n];
                float age=t-b.at;
                if(age<=0)break;
                float growth=HuntShot.Up(age,0,.108f);
                float strike=HuntShot.Hit(age,.04f,.04f)*b.force;
                float wave=Exp(-age*11)*Sin(age*49);
                var hit=HuntShot.BitePoint(b.point,18+b.turn)+new Vector2(2,8*strike);
                float darken=.46f+.23f*last;
                Dot(v,hit.x-960,540-hit.y,69+27*growth,26+16*growth,new Color(.075f,.001f,.008f,darken));
                for(int j=0;j<(n is 2 or 6?4:2);j++){
                    float direction=j%2==0?1:-1;
                    float part=Seed(131+5*n+j);
                    var p=hit+grain*((part-.5f)*61)+inward*4;
                    float len=(24+55*Seed(4*n+j+8)+14*last)*growth;
                    var rim=p+grain*len*direction+inward*(10+19*part+9*wave);
                    var end=rim+grain*(14+27*part)*direction*growth-inward*(4+14*wave);
                    var red=new Color(.32f+.24f*part,.011f+.023f*part,.019f,.92f);
                    var fire=new Color(.88f,.23f+.18f*part,.084f,.64f+.32f*strike);
                    float w=(3+5*part)*growth;
                    Segment(v,p,rim,w*1.33f,w,inner,inner);
                    Segment(v,rim,end,w,.2f,inner,inner);
                    Segment(v,p-inward*w,rim-inward*w*.7f,.31f,w*.38f,inner,red);
                    Segment(v,rim-inward*w*.7f,end,w*.36f,.16f,red,red);
                    Segment(v,Vector2.Lerp(p,rim,.63f)-inward*w,rim-inward*w,.26f,1.08f,red,fire);
                    Segment(v,rim-inward*w,Vector2.Lerp(rim,end,.53f)-inward*w*.45f,1.08f,.19f,fire,red);
                }
            }
            if(t<HuntShot.RootOpens)return;
            // 속살이 벌어지면 단단한 껍질 밑에 이어져 있던 섬유도 차례로 끊어진다.
            float growth0=HuntShot.Up(t,HuntShot.RootOpens,HuntShot.RootOpens+.141f);
            for(int j=0;j<5;j++){
                float offset=-69+35*j;
                float at=HuntShot.Blows[j<3?3+j:6].at+.017f*j;
                float cut=HuntShot.Up(t,at,at+.113f);
                var top=core+grain*offset-inward*(40+21*Seed(j+3))*growth0;
                var bottom=core+grain*(offset-13)+inward*(29+14*last+9*Seed(j))*growth0;
                var knot=Vector2.Lerp(top,bottom,.58f)+new Vector2(3,6+8*Sin(j*3));
                var snapped=Vector2.Lerp(knot,bottom,cut*.91f)-grain*(cut*15);
                var baseRed=new Color(.195f,.004f,.014f);
                var red=new Color(.6f,.034f,.019f,.88f);
                var gleam=new Color(.91f,.316f,.102f,.76f);
                var a=Vector2.Lerp(knot,top,cut*.85f);
                Segment(v,top,a,4,.9f,baseRed,red);
                Segment(v,snapped,bottom,1,6,red,baseRed);
                Segment(v,top-grain*2,a,.74f,.16f,gleam,baseRed);
                Segment(v,snapped,bottom-grain*3,.42f,.9f,gleam,red);
            }
        }

        static Vector2 RootImpacts(VertexHelper v,float t)
        {
            var mark=new Vector2(726,882);
            int cuts=0;
            foreach(var b in HuntShot.Blows){
                float dt=t-b.at;
                if(dt<0)break;
                mark=HuntShot.BitePoint(b.point,18+b.turn);
                cuts++;
                if(dt>1.32f)continue;
                // 나무가 쪼개지고 조금 늦게 붉은 수액이 튄다.
                bool tear=cuts==3 || cuts==HuntShot.Blows.Length;
                Scatter(v,mark,dt,true,b.force*.91f,53*cuts,tear?28:cuts<=2?18:8);
                Scatter(v,mark,dt-.018f,false,b.force*(tear?1.19f:.88f),87*cuts,tear?42:15);
                // 큰 방울과 섬유는 가는 비산물보다 늦게 떨어진다.
                if(dt<.66f){
                    float scale=tear?1.28f:.85f;
                    for(int i=0;i<(tear?12:5);i++){
                        float k=Seed(i+cuts*31);
                        float dx=(k-.36f)*1180,dy=-710-990*Seed(i+cuts*23);
                        Vector2 p=mark+new Vector2(dx,dy+1720*dt)*(dt*scale);
                        float r=scale*(3+7*Seed(103+i*5+cuts))*(1-HuntShot.Up(dt,.29f,.66f));
                        Vector2 tail=p-new Vector2(dx,dy+3440*dt)*.049f;
                        var red=new Color(.58f,.024f,.03f);
                        var dark=new Color(.21f,.001f,.012f);
                        Segment(v,tail,p,.22f,r,dark,red);
                        InkSpot(v,p,r,r*.91f,dark);
                        InkSpot(v,p-new Vector2(r*.22f,r*.28f),r*.81f,r*.57f,red);
                        InkSpot(v,p-new Vector2(0,r*.64f),r*.43f,r*.145f,new Color(1,.38f,.16f));
                    }
                }
                float liftAge=dt-(cuts==6?.283f:.054f);
                if(liftAge>0 && liftAge<.25f && cuts<HuntShot.Blows.Length && t<HuntShot.Blows[cuts].at-HuntShot.Blows[cuts].fall){
                    HuntShot.CutPose("predChop",t,out var edge,out float a);
                    if(edge.y>=mark.y-6)continue;
                    var axis=HuntShot.Steel(a);
                    var side=new Vector2(-axis.y,axis.x);
                    for(int j=0;j<(cuts<3?1:3);j++){
                        Vector2 from=mark+new Vector2(23*j-12,14*j-7);
                        float dist=Max(26+39*j,HuntShot.HiddenSteel(edge,axis));
                        DrawResin(v,from,edge+axis*dist+side*(.082f*dist),liftAge,b.force,j);
                    }
                }
            }
            SapOnEdge(v,"predChop",t,cuts);
            return mark;
        }

        static void BladeWash(VertexHelper v,string key,float t)
        {
            HuntShot.CutPose(key,t,out Vector2 end,out float tilt);
            end=HuntShot.BitePoint(end,tilt);
            for(int i=1;i<=6;i++){
                float ago=t-.011f*i;
                if(ago<0)break;
                HuntShot.CutPose(key,ago,out var tip,out float a);
                tip=HuntShot.BitePoint(tip,a);
                float speed=Clamp01((end.y-tip.y)/210);
                if(speed<.06f)continue;
                Vector2 axis=new Vector2(Cos((a-43)*Deg2Rad),Sin((a-43)*Deg2Rad));
                float fade=(1-i/7f)*speed;
                var steel=new Color(1,.67f,.43f,.113f*fade);
                Segment(v,tip,tip+axis*623,2,44,steel,new Color(.83f,.71f,.74f,.019f*fade));
                Segment(v,tip,tip+axis*572,.65f,4.9f,new Color(.97f,.84f,.7f,.18f*fade),new Color(.94f,.84f,.77f,0));
            }
        }

        // 안감이 보이는 쪽에서 본 지퍼. 손잡이가 먼저 닿은 줄만 서로 물려서 빛이 사라진다.
        internal static float SliderX(float t)
        {
            float q=HuntShot.Up(t,.098f,.934f);
            return 1775-1850*q+6*Sin(t*49)*Sin(PI*q);
        }
        static float Ridge(float x)=>431+25*Sin(PI*Clamp01(x/1817));
        static float Gap(float x)=>1+104*Sin(PI*Clamp01(x/1797));

        internal static Vector2 SliderPos(float t)
        {
            float x=SliderX(t);
            return new Vector2(x,Ridge(x)+3*Sin(t*69)*HuntShot.Hit(t,.53f,.24f));
        }
        // 첫 획이 빗나가도 그 자국은 남는다. 손 아래의 종이에 그린다.
        internal static void MissedStroke(VertexHelper v,float t)
        {
            float end=HuntShot.Skid(t);
            if(end<=0)return;
            var ink=new Color(.147f,.071f,.031f,.93f);
            Vector2 a=HuntShot.SlipPoint(0);
            InkSpot(v,a,3.2f,2.7f,ink);
            float old=3.2f;
            for(int j=1;j<=26;j++){
                float u=Min(end,j/26f);
                var b=HuntShot.SlipPoint(u);
                float w=2.82f-1.98f*u+.53f*Sin(u*18);
                Segment(v,a,b,old,w,ink,ink);
                if(j%3==0 && u>.6f)InkSpot(v,b+new Vector2(-4,3+2*Seed(j)),.99f,.65f,ink);
                a=b;old=w;
                if(u>=end)break;
            }
            float wet=HuntShot.Up(t,.354f,.528f);
            if(wet<=0)return;
            InkSpot(v,a,4.1f*wet,2.39f*wet,ink);
            InkSpot(v,a+new Vector2(13,4),2.3f*wet,1.33f*wet,ink);
            InkSpot(v,a+new Vector2(17,9),1.4f*wet,.88f*wet,ink);
        }

        internal static void SealTeeth(VertexHelper v,float t)
        {
            float head=SliderX(t);
            var black=new Color(.009f,.004f,.018f,1);
            var crease=new Color(.063f,.021f,.022f,1);
            var silk=new Color(.094f,.027f,.018f,1);
            float start=Max(-52,head-426);
            // 원래 천의 어두운 부분까지만 덮어서 손과 지퍼가 붙어 보이지 않게 한다.
            for(int side=-1;side<=1;side+=2){
                Vector2 prev=default;
                int first=FloorToInt(start/12f);
                for(int j=first;j<163;j++){
                    float x=j*12f;
                    float draw=HuntShot.Up(x,head-421,head-19);
                    float center=Ridge(x);
                    float open=Gap(x)*(1-draw);
                    float seam=center+side*(open+2);
                    float end=center+side*(Gap(x)+58);
                    var high=new Color(.024f,.006f,.018f,HuntShot.Up(x,head-425,head-336));
                    var shade=new Color(.009f,.002f,.007f,1);
                    if(x<1820||side<0){
                        Band(v,x-960,540-seam+side*6,0,-side*(Abs(end-seam)+8),6.61f,shade,high);
                        Band(v,x-960,540-end,0,-54*side,6.61f,high,Color.clear);
                    }else{
                        Band(v,x-960,540-seam+6,0,-113,6.62f,shade,high);
                    }
                    Vector2 at=new Vector2(x,seam+side*15);
                    if(j>first){
                        Segment(v,prev,at,9,9,black,black);
                        Segment(v,prev,at,5,5,crease,crease);
                        Segment(v,prev,at,1.7f,1.7f,silk,silk);
                    }
                    prev=at;
                }
            }
            // 원화의 고리가 남지 않도록 이동 전 자리의 안감 주름과 금속 그림자를 같이 그린다.
            InkSpot(v,new Vector2(1793,505),113,129,black);
            InkSpot(v,new Vector2(1828,579),76,79,black);
            var oil=new Color(.15f,.047f,.012f,1);
            for(int side=-1;side<=1;side+=2){
                for(int j=-2;j<75;j++){
                    float x=j*26.5f+side*6.53f;
                    if(x<start)continue;
                    float cinch=HuntShot.Up(x,head-421,head-20);
                    float h=Gap(x)*(1-cinch);
                    float y=Ridge(x)+side*(h+2);
                    Vector2 a=new Vector2(x,y+side*13);
                    Vector2 b=new Vector2(x-.45f,y-side*(4+cinch));
                    float glint=HuntShot.Hit(x,head+60,69);
                    float f=(.55f+.4f*(1-cinch)+.14f*side)*(.83f+.17f*Cos(x*.017f));
                    var light=new Color(.86f*f+.17f*glint,.41f*f+.17f*glint,.069f+.13f*glint,1);
                    var edge=new Color(.91f*f+.14f*glint,.57f*f+.15f*glint,.19f*f+.12f*glint,1);
                    Segment(v,a+Vector2.down*side,b-Vector2.down*side,7,6,black,black);
                    Segment(v,a,b,5.8f,5.2f,oil,light);
                    Segment(v,b-Vector2.right*4,b+Vector2.right*4,1.2f,1.05f,edge,edge);
                }
            }
        }

        static void Lever(VertexHelper v,float t,bool wet,bool still)
        {
            if(!wet){
                // 두 번째 기회는 장부 앞으로 가져온 끈이다. 펜촉이 뚫은 자리 옆에서 다시 금실이 걸린다.
                float glint=still?.51f:HuntShot.Hit(t,.301f,.123f);
                Glow(v,219,-43,94,49,new Color(1,.47f,.11f,.53f*glint));
                return;
            }
            var a=new Vector2(1245,611);
            float pull=still?1:HuntShot.Up(t,.13f,.52f);
            if(pull<.02f)return;
            float sag=still?0:11*Sin(t*47)*HuntShot.Hit(t,.6f,.18f);
            var b=a+new Vector2(-156*pull,-33*pull);
            var c=Vector2.Lerp(a,b,.5f)+new Vector2(0,24+sag-43*pull);
            FineThread(v,a,c,c,b,3.7f,1);
            FineThread(v,b,b+new Vector2(-13,41),c+new Vector2(-9,68),a+new Vector2(-17,41),3.7f,pull);
            var edge=new Color(.91f,.43f,.091f,.76f*HuntShot.Hit(t,.46f,.14f));
            Glow(v,b.x-960,540-b.y,86,62,edge);
            if(still || t<.36f)return;
            float fall=Clamp01((t-.36f)*1.8f);
            var droplet=new Vector2(1231-20*fall,530+587*fall*fall);
            InkSpot(v,droplet,4.4f,6+8*fall,new Color(.75f,.86f,1,.81f));
        }

        static void Torn(VertexHelper v,float t,bool still)
        {
            if(still)return;
            // 당겨지는 쪽으로 한 땀씩 터지고 장력을 잃은 두 실 끝은 따로 튕긴다.
            for(int i=0;i<5;i++){
                float age=t-.062f-i*.079f;
                Vector2 top=i switch{
                    0=>new Vector2(1112,403),1=>new Vector2(928,466),2=>new Vector2(674,563),
                    3=>new Vector2(620,575),_=>new Vector2(527,625)
                };
                Vector2 low=new Vector2(821-i*77,789-i*31);
                if(age<0){
                    FineThread(v,top,top+Vector2.down*75,low-Vector2.down*57,low,3.9f,1);
                    continue;
                }
                float pull=HuntShot.Up(age,0,.28f);
                if(pull<1){
                    float w=Sin(PI*pull);
                    var p=(top+low)*.5f;
                    var knot=Vector2.Lerp(p,top,pull)+new Vector2(-191*w,-31*w);
                    FineThread(v,top,Vector2.Lerp(top,knot,.3f)+Vector2.up*61*w,
                        knot+new Vector2(-23*w,80*w),knot,4.2f,1-pull);
                    var b=Vector2.Lerp(p,low,pull)+new Vector2(114*w,171*w);
                    FineThread(v,low,low+Vector2.right*55,b-Vector2.up*76*w,b,3.9f,1-pull);
                }
            }
            Scatter(v,new Vector2(747,627),t-.18f,false,.92f);
            Scatter(v,new Vector2(469,681),t-.46f,false,.53f);
            Spatter(v,new Vector2(271,757),t-.21f,491,.89f);
            Iris(v,.23f*HuntShot.Hit(t,.61f,.13f));
        }

        // 손등을 감은 천의 결을 따라 번진다. 대원이 손을 뿌리칠 때는 번진 모양을 유지한다.
        static void Seep(VertexHelper v,float age,bool still)
        {
            float spread=Sqrt(HuntShot.Up(age,.04f,2.8f));
            if(spread<.001f)return;
            var heart=new Vector2(922,516);
            for(int i=0;i<94;i++){
                float depth=Seed(347+i),strand=Seed(i+219);
                float r=spread*(1-depth*.56f);
                float d=2*PI*strand;
                float x=159*r*Cos(d),y=82*r*Sin(d)+.24f*x;
                var p=heart+new Vector2(x,y);
                float wet=spread*(.21f+.32f*depth);
                var c=new Color(.28f+.08f*strand,.006f,.021f,wet);
                float w=4+depth*spread*38;
                InkSpot(v,p,w,.57f*w,c);
                Segment(v,p,p+new Vector2(71,15)*(strand-.5f),3+1.6f*depth,.43f,c,new Color(.28f,.007f,.031f,0));
            }
            float run=HuntShot.Up(age,1.16f,2.86f);
            var edge=heart+new Vector2(23,20);
            for(int j=1;j<=21;j++){
                var p=new Vector2(945+24*Sin(j*.14f)+4*Sin(j*.85f),536+j*run*8.3f);
                var red=new Color(.25f,.004f,.017f,run*.87f);
                Segment(v,edge,p,5.2f,3.8f+Sin(j*1.56f),red,red);
                edge=p;
            }
            InkSpot(v,edge,7*run,8.9f*run,new Color(.33f,.002f,.011f,.92f));
            InkSpot(v,edge-new Vector2(1,-3),3*run,1.59f*run,new Color(.89f,.26f,.18f,.73f));
            if(still || age>2.5f)return;
            for(int j=0;j<2;j++){
                float dt=age-.635f-.775f*j;
                if(dt<-.59f || dt>.88f)continue;
                float form=HuntShot.Up(dt,-.59f,-.19f);
                float q=Clamp01(1+dt*3.76f);
                var tip=new Vector2(1352,309);
                if(dt<0){
                    var p=tip+new Vector2(-8*q,19*form+308*q*q);
                    var drop=new Color(.66f,.79f,.95f,.78f*form);
                    if(q<.18f)Segment(v,tip,p,3.4f-q*18,2.7f,drop,drop);
                    InkSpot(v,p,4.3f,6.1f+9*q,drop);
                    InkSpot(v,p+new Vector2(1,-1.8f),2.2f,2.1f,Color.white);
                }else Splash(v,new Vector2(1344,636),dt,.93f);
            }
        }

        static void ThreadSlips(VertexHelper v,float t)
        {
            // 검지에서 빠진 실이 다음 컷의 기운 엄지에 걸린다.
            float pull=HuntShot.Up(t,.09f,.46f),catchUp=HuntShot.Up(t,.4f,.66f);
            float shake=Sin(t*46)*HuntShot.Hit(t,.38f,.19f);
            float zoom=HuntShot.SlipLens(t);
            Vector2 At(float x,float y)=>new Vector2(960+(x-960)/(1-zoom),540+(y-540)/(1-zoom));
            var a=At(1194,565);
            var b=At(1120+(934-1120)*pull,545+222*pull+12*shake);
            float slack=99*Sin(pull*PI);
            FineThread(v,a,At(1170,544+slack+15*shake),b+new Vector2(66,slack),b,3.97f,1);
            var end=b+new Vector2(-49+62*catchUp,48*(1-catchUp));
            FineThread(v,b,b+new Vector2(-42,2),end+new Vector2(-6,46),end,3.44f,1-catchUp);
            Glow(v,b.x-960,540-b.y,43,23,new Color(.98f,.51f,.15f,.58f*catchUp));
        }

        // 지퍼가 손 앞을 지날 때 안감이 아래에서 말려 올라온다.
        // 손은 끝까지 그대로 두고 솔기 앞에 드리우는 그림자와 접힌 천을 따로 그린다.
        static void DrawLining(VertexHelper v,float t)
        {
            if(t<.23f)return;
            if(t>1.32f){
                Band(v,0,-540,0,1080,962,Color.black,Color.black);
                return;
            }
            float shut=HuntShot.Up(t,.23f,.99f);
            float drag=HuntShot.Up(t,.45f,.93f);
            float dim=HuntShot.Up(t,.755f,1.235f);
            float tension=Sin(PI*drag);
            float idle=1-dim;
            float At(float x)
            {
                float a=x/1920;
                float slack=Sin(PI*a);
                float gather=HuntShot.Up(t-(1-a)*.14f,.22f,.876f);
                float wrinkle=38*Sin(2*PI*a+shut)+15*Sin(5*PI*a+2*shut);
                return Lerp(1202,515+41*slack,gather)+83*slack*tension+wrinkle*(1-.73f*drag)
                    +90*HuntShot.Hit(a,.18f,.135f)*tension;
            }
            // y는 감긴 천의 바깥 끝에서 잰 거리다. 윗단의 반사광만 지퍼의 빛을 받는다.
            const int stride=13;
            int start=v.currentVertCount;
            for(int j=0;j<=72;j++){
                float x=-12+j*27;
                float y=At(x);
                float w=1-.1f*shut+.15f*Sin(.008f*x+2*drag);
                float crease=.75f+.16f*Sin(.021f*x+drag)+.09f*Cos(.013f*x);
                float light=idle*crease*(.39f+.61f*HuntShot.Hit(x,SliderX(t)+140,643));
                float bite=idle*HuntShot.Hit(x,307+330*shut,200);
                void Strip(float away,float r,float g,float b,float a=1){
                    var tint=new Color(r*light,g*light,b*light,a);
                    v.AddVert(new Vector3(x-960,540-y-away*w),tint,Vector2.zero);
                }
                Strip(-103,0,0,0,0);
                Strip(-29,0,0,.008f,.28f);
                Strip(-5,0,0,.008f,.87f);
                Strip(0,.032f,.008f,.016f);
                Strip(3,.412f,.122f,.102f);
                Strip(8,.209f,.033f,.046f);
                Strip(14,.125f,.018f,.047f);
                Strip(33,.028f,.004f,.024f);
                Strip(43,.059f,.015f,.031f);
                Strip(73,.098f+.09f*bite,.02f,.058f);
                Strip(128+33*crease,.025f,.005f,.026f);
                Strip(235+66*crease,.066f,.019f,.039f);
                Strip(1170,0,0,.009f);
                if(j==0)continue;
                for(int k=0;k<stride-1;k++){
                    int a=start+(j-1)*stride+k,b=a+stride;
                    v.AddTriangle(a,b,a+1);v.AddTriangle(a+1,b,b+1);
                }
            }
            // 가죽을 따라 비스듬히 박힌 바느질. 오른쪽부터 빛이 사라진다.
            for(int j=0;j<51;j++){
                float x=j*39+8*drag,dx=18+3*Sin(j);
                float f=(1-HuntShot.Up(x,SliderX(t)-120,SliderX(t)+960))*idle;
                if(f<=.02f)continue;
                var a=new Vector2(x,At(x)+20);
                var b=new Vector2(x+dx,At(x+dx)+16);
                var shade=new Color(.017f,.004f,.004f,.86f*f);
                var c=new Color(.57f,.284f,.171f,.6f*f);
                Segment(v,a,b,2.9f,2.7f,shade,shade);
                Segment(v,a,b,1.25f,.96f,c,c);
            }
            var cinder=new Color(0,0,.004f,dim);
            Band(v,0,-540,0,1080,962,cinder,cinder);
        }

        static void Saliva(VertexHelper v,float t,float closed)
        {
            float lens=HuntShot.MawLens(t,closed);
            Vector2 At(float x,float y)=>new Vector2(960+(x-960)/(1-lens),540+(y-540)/(1-lens));
            float wet=1-HuntShot.Up(closed,.024f,.41f);
            if(wet<.001f)return;
            // 화면 좌측 송곳니에서 늘어지는 타액. 턱을 닫을 때 가는 쪽부터 끊어진다.
            for(int j=0;j<2;j++){
                float age=t-.36f*j;
                if(age<0)continue;
                float press=Clamp01(age/1.12f);
                float loose=Sin(age*5.8f+j)*9;
                Vector2 p=j==0?At(72,617):At(337,311);
                var last=p;
                float length=press*press*(j==0?325:378);
                for(int i=1;i<=16;i++){
                    float k=i/16f;
                    var at=p+new Vector2((j==0?25:38)*k+loose*Sin(k*PI),12*k+length*k);
                    float w=.79f+2.3f*(1-Sin(PI*k));
                    float alpha=wet*HuntShot.Up(age,.04f,.5f)*(.29f+.07f*Cos(i*.9f))*(1-HuntShot.Up(closed,.016f,.16f)*k);
                    Color near=new Color(.49f,.14f,.084f,alpha+.08f*wet);
                    Segment(v,last,at,w,w,near,near);
                    var reflection=new Color(1,.76f,.5f,alpha);
                    Segment(v,last+Vector2.right*w*.57f,at+Vector2.right*w*.57f,.6f,.79f,reflection,reflection);
                    last=at;
                }
                float q=Repeat(Max(0,age-1.08f),1.34f);
                if(q>.83f)continue;
                var drop=last+new Vector2(4*q,419*q*q);
                InkSpot(v,drop,5+2*q,8+15*q,new Color(.47f,.053f,.02f,.8f*wet));
                InkSpot(v,drop-new Vector2(1.52f,2),1.7f,3.5f,new Color(1,.8f,.66f,.56f*wet));
            }
        }

        // 가시는 검을 쥔 새끼손가락에서 처음 보인다. 다음 컷에서는 접촉한 손끝을 따라 나온다.
        static void Barb(VertexHelper v,Vector2 skin,Vector2 grip,float scale,float exposed)
        {
            Vector2 direction=(grip-skin).normalized;
            Vector2 crest=new Vector2(-direction.y,direction.x);
            var dark=new Color(.103f,.037f,.019f);
            var warm=new Color(.76f,.313f,.103f);
            var end=skin-direction*(52*exposed*scale);
            var stub=grip+direction*(6*scale);
            // 손가락 안쪽의 젖은 끝부터 가는 나뭇결과 위쪽 반사광까지 같은 곡선을 따른다.
            const int steps=12;
            int first=v.currentVertCount;
            for(int j=0;j<=steps;j++){
                float p=j/(float)steps;
                float arch=4*p*(1-p);
                var mid=Vector2.Lerp(end,stub,p)+crest*(scale*5*arch);
                float radius=scale*(1.2f+5.2f*arch+1.8f*p-.97f*exposed*(1-p));
                float glint=arch*(1-.47f*p);
                var heart=Color.Lerp(new Color(.23f,.032f,.017f),new Color(.42f,.134f,.043f),glint);
                var beam=Color.Lerp(warm,new Color(1,.71f,.38f),glint);
                void Band(float y,Color c){
                    Vector2 a=mid+crest*(radius*y);
                    v.AddVert(new Vector2(a.x-960,540-a.y),c,Vector2.zero);
                }
                Band(-1,dark);Band(-.4f,heart);Band(.4f,heart);Band(.74f,beam);Band(1,dark);
                if(j==0)continue;
                for(int k=first+(j-1)*5;k<first+(j-1)*5+4;k++){
                    v.AddTriangle(k,k+1,k+6);v.AddTriangle(k,k+6,k+5);
                }
            }
            var barb=Vector2.Lerp(end,stub,.42f);
            var point=barb+(direction*11-crest*9)*scale;
            Segment(v,barb,point,3.4f*scale,0,dark,dark);
            Segment(v,barb+crest*2*scale,point,1.1f*scale,0,warm,dark);
            if(exposed>0)InkSpot(v,end+direction*5*scale,3.7f*scale,6*scale,new Color(.5f,.012f,.023f,exposed));
        }
        static void Splinter(VertexHelper v,float t,bool still,bool remove)
        {
            var point=HuntShot.CaughtRight(remove && !still?t:0,out _);
            var at=point+new Vector2(-62,-39);
            if(!remove){Barb(v,point,at,1,0);return;}
            float free=HuntShot.Up(t,1.047f,1.157f);
            if(!still && t<2.24f){
                var pinch=HuntShot.PullThorn(t,out _);
                float rock=HuntShot.Hit(t,.602f,.111f)*.122f;
                var gripped=Vector2.LerpUnclamped(at,pinch,rock+HuntShot.Up(t,.867f,1.031f));
                float lean=HuntShot.Hit(t,1.24f,.172f);
                var slit=Vector2.Lerp(point,gripped+new Vector2(62-9*lean,39+11*lean),free);
                Barb(v,slit,gripped,1,free);
            }
            float bead=HuntShot.Up(t,HuntShot.Extract,1.39f);
            if(bead<=0)return;
            var dark=new Color(.235f,.013f,.021f,.95f);
            var wet=new Color(.59f,.018f,.028f,.94f);
            float drip=HuntShot.Up(t,1.183f,1.63f);
            var tail=point+new Vector2(13*drip,59*drip);
            InkSpot(v,point,16*bead,10*bead,dark);
            Segment(v,point,tail,7*bead,4*drip,wet,dark);
            InkSpot(v,tail,7*bead,10*bead,wet);
            InkSpot(v,tail-new Vector2(2.1f,3),2.7f*bead,1.7f*bead,new Color(1,.6f,.41f,.81f));
            if(!still){
                float fall=Max(0,t-1.548f);
                if(fall>0 && fall<.57f){
                    var drop=tail+new Vector2(fall*14,2779*fall*fall);
                    InkSpot(v,drop,6-4*fall,8+33*fall,wet);
                    if(fall>.066f)InkSpot(v,drop-new Vector2(4,147*fall),3,8f,wet);
                }
            }
        }

        static void AtHilt(VertexHelper v,float t,bool split)
        {
            if(!split && t<HuntShot.Tip)return;
            HuntShot.CutPose(split?"predSplit":"predPinky",t,out var tip,out float turn);
            float angle=turn*Deg2Rad,s=Sin(angle),c=Cos(angle);
            bool outstretched=split || t>=HuntShot.Open;
            // 가드 바로 위의 새끼손가락 끝. 손과 같은 칼끝 원점을 중심으로 회전한다.
            var at=StoryForeground.PinkyPrick;
            var nick=tip+new Vector2(at.x*c-at.y*s,at.x*s+at.y*c);
            var grip=nick+new Vector2(-21,-41);
            InkSpot(v,nick,7,5,new Color(.42f,.012f,.022f));
            Barb(v,nick,grip,.62f,0);
            if(split || !outstretched)return;
            float grow=HuntShot.Up(t,.47f,1.38f);
            var bead=nick+new Vector2(-7,15+12*grow);
            InkSpot(v,bead,6.4f*grow,10*grow,new Color(.39f,.001f,.021f,.99f));
            InkSpot(v,bead-new Vector2(2,2),2.2f*grow,3.5f*grow,new Color(1,.37f,.173f,.79f));
            Segment(v,nick,bead,3.2f*grow,2*grow,new Color(.29f,.002f,.004f),new Color(.41f,.011f,.009f));
        }

        void Downstream(VertexHelper v,float t)
        {
            bool hand=key=="predRinse";
            if(!hand || t<.66f){
                const float z=HuntShot.ScoutScale;
                var lamp=HuntShot.ScoutLamp;
                float x=lamp.x-960,y=540-lamp.y;
                float alpha=reduced?.93f:.92f+.04f*Sin(17*t)+.07f*Sin(t*6.19f);
                Glow(v,x,y,205*z,253*z,new Color(1,.43f,.043f,.27f*alpha));
                Glow(v,x,y,77*z,79*z,new Color(1,.612f,.09f,.64f*alpha));
                Glow(v,x,y,19*z,52*z,new Color(1,.93f,.52f,.91f*alpha));
                float contactY=HuntShot.ScoutFoot.y-7*z;
                Glow(v,HuntShot.ScoutFoot.x-960,540-contactY,146*z,29*z,new Color(.012f,.021f,.039f,.85f));
                Glow(v,x,540-contactY,211*z,49*z,new Color(1,.458f,.091f,.15f*alpha));
                for(int j=0;j<21;j++){
                    float k=Seed(29+j);
                    float b=Sin(t*7+j*2);
                    float l=lamp.x+z*((Seed(87+j)-.5f)*86+14*b-10*k);
                    float y0=contactY+z*(k*166-19);
                    float w=(1+.28f*b)*(31*Seed(j+14)+12*k)*z;
                    var c=new Color(1,.5f+.27f*k,.13f,.71f*alpha*(1-k));
                    Segment(v,new Vector2(l-w,y0),new Vector2(l+w,y0+.8f*b),2.47f*z,.21f,c,c);
                }
            }
            if(!reduced)RainStreaks(v,t,.48f);
            if(!hand || reduced)return;
            float fall=Clamp01((t-1.872f)/.485f);
            if(fall>0 && fall<1){
                var at=new Vector2(761-22*fall,376+698*fall*fall);
                InkSpot(v,at,5,9+14*fall,new Color(.348f,.013f,.027f));
                InkSpot(v,at-new Vector2(2,4),1.7f,4,new Color(.862f,.293f,.194f));
            }
        }

        void HuntEffects(VertexHelper v)
        {
            if(key=="predMapInk"){BloodyRoad(v);return;}
            if(key is "predAbandoned" or "predStillLid"){
                if(!reduced)AfterRain(v,time,key=="predAbandoned");
                return;
            }
            float t=time;
            if(key=="predBlack"){
                Band(v,0,-540,0,1080,962,Color.black,Color.black);
                return;
            }
            float hit=HuntShot.Lurch(key,t);
            bool stabbed=key is "predPin" or "predFree";
            bool teeth=key is "predCrush" or "predHeld";
            bool pen=HuntShot.Writing(key)||HuntShot.Signing(key);
            float weight=teeth?.75f:stabbed?.71f:pen?.43f:.59f;
            float breath=reduced?0:Sin(t*4.4f);
            if(!pen)ShadeRim(v,weight+.054f*breath,teeth?.58f:stabbed?.32f:hit);
            if(HuntShot.Inscription(key)){Tarnish(v);return;}
            if(key=="predBleed"){ThroughStitches(v,t,reduced);return;}
            if(key=="predKnots"){Burial(v,t,reduced);return;}
            if(HuntShot.Downstream(key)){Downstream(v,t);return;}
            if(HuntShot.InRain(key) && !reduced)RainStreaks(v,t,.56f);
            if(key is "predRoadDrop" or "predRoadReturn" or "predKnot" or "predUntie" or "predShoulder"){
                if(!reduced)RainStreaks(v,t,.27f);
                if(key=="predRoadDrop" && !reduced){
                    float dt=t-HuntShot.OnRoad;
                    Splash(v,new Vector2(254,759),dt,.88f);
                    Splash(v,new Vector2(648,772),dt-.038f,.65f);
                    Splash(v,new Vector2(913,754),dt-.211f,.42f);
                }
                if(key=="predShoulder" && !reduced)Splash(v,new Vector2(972,756),t-.72f,.39f);
                return;
            }
            if(key is "predThorn" or "predPluck"){Splinter(v,t,reduced,key=="predPluck");return;}
            if(HuntShot.OnBridge(key)){
                if(key is "predPinky" or "predSplit")AtHilt(v,reduced?4:t,key=="predSplit");
                if(key!="predRoot"){
                    RivenHeart(v,key=="predChop" && !reduced?t:4);
                    int n=0;
                    foreach(var b in HuntShot.Blows){
                        float age=key=="predChop" && !reduced?t-b.at:5;
                        if(age<0)break;
                        var pos=HuntShot.BitePoint(b.point,18+b.turn);
                        SeepFromCut(v,pos,.66f,87+41*Seed(n*21+9),age,43+9*n++);
                        if(!reduced && age<.77f && n is 3 or 7)
                            Spatter(v,pos,age,n==3?423:683,n==3?.46f:.62f);
                    }
                }
                Glow(v,-852,313,212,256,new Color(1,.28f,.05f,.4f+.08f*breath));
                if(key is "predStrain" or "predPinky" or "predSplit")
                    SapOnEdge(v,key,t,HuntShot.Blows.Length);
                if(!reduced && key is "predChop" or "predStrain" or "predSplit"){
                    var center=HuntShot.BitePoint(new Vector2(726,882),18);
                    BladeWash(v,key,t);
                    if(key=="predChop"){
                        center=RootImpacts(v,t);
                    }else if(key=="predStrain"){
                        CatchRoot(v,center,t);
                    }else{
                        Scatter(v,center,t-HuntShot.Split,true,1.07f);
                        Scatter(v,center,t-HuntShot.Split,false,.82f);
                    }
                    Glow(v,center.x-960,540-center.y,133,108,new Color(.63f,.105f,.035f,hit*.33f));
                }
                return;
            }
            if(HuntShot.Patrol(key)){
                Patrol(v,approach,t,key=="predLights",reduced,heardTap);
                if(key=="predLights"){
                    float dark=reduced?1:HuntShot.Up(t,2.96f,3.37f);
                    Band(v,0,-540,0,1080,962,new Color(.002f,.009f,.023f,.14f*dark),
                        new Color(.001f,.011f,.03f,.355f*dark));
                }
            }
            if(key is "predStumble" or "predStep"){WalkChain(v,reduced?4:t,key=="predStep");return;}
            if(key is "predDrag" or "predLay")LooseChain(v,t,key=="predLay",reduced);
            if(key is "predEmpty" or "predPocket" or "predSpill" or "predSlack")AfterShock(v);
            if(key is "predKnock" or "predHold"){
                float age=t;
                float k=held?HuntShot.Up(age,.14f,.68f)*(1-HuntShot.Up(age,.91f,1.26f)):HuntShot.Knock(age);
                if(k>.003f)Glow(v,-511,-152,83,42,new Color(1,.63f,.19f,k*.92f));
            }
            if(stabbed && key=="predPin" && !reduced && t<HuntShot.Flash){
                // 수색대원의 손이 땅에 닿기 전 칼집을 떠나는 날만 빗속에서 번쩍인다.
                float run=HuntShot.Up(t,.007f,.173f);
                float flash=HuntShot.Hit(t,.114f,.053f);
                var at=Vector2.Lerp(new Vector2(1008,728),new Vector2(1240,441),run);
                var white=new Color(1,.87f,.61f,.83f*flash);
                var amber=new Color(1,.59f,.28f,.08f*flash);
                Segment(v,at-new Vector2(84,-112),at,1,4.3f,amber,white);
                Segment(v,at,at+new Vector2(47,-69),4.3f,0,white,amber);
                Glow(v,at.x-960,540-at.y,113,78,new Color(1,.57f,.24f,.47f*flash));
                return;
            }
            if(stabbed){
                float dt=key=="predFree"?t+1:t-HuntShot.Pin;
                float twist=!reduced && action==Gesture.Squeeze?HuntShot.Wrench(spoken):0;
                var gash=HuntShot.EntryPoint(key=="predPin",t,reduced,twist);
                if(!reduced)Scatter(v,gash,key=="predPin"?dt:t-HuntShot.Pull,false,key=="predPin"?1.13f:.73f);
                if(key=="predPin"){
                    float pool=HuntShot.Up(dt,.03f,2.79f);
                    if(!reduced)Splash(v,gash,dt,.74f);
                    Glow(v,gash.x-960,540-gash.y,117+92*pool,36+22*pool,new Color(.22f,.003f,.012f,.83f*pool));
                    if(dt>0){
                        // 흠집은 칼끝을 따라 이동하고 물에 닿은 피만 아래에 남는다.
                        var open=gash+new Vector2(-29-41*pool,-17-19*pool);
                        var side=gash+new Vector2(8+27*pool,4+12*pool);
                        float gap=4+4*pool+1.2f*Abs(twist);
                        InkSpot(v,gash,24+6*pool,8+gap,new Color(.16f,.004f,.016f,.94f));
                        Segment(v,open,gash+Vector2.up*6,1,gap,new Color(.8f,.114f,.07f,.68f),new Color(.22f,.006f,.015f));
                        Segment(v,gash+Vector2.up*6,side,gap,0,new Color(.25f,.001f,.013f),new Color(.57f,.029f,.04f));
                        Segment(v,gash+Vector2.up*3,side+Vector2.up*2,2,0,new Color(.96f,.186f,.061f,.84f),new Color(.86f,.06f,.044f));
                    }
                    if(action==Gesture.Squeeze && !reduced){
                        Scatter(v,gash,spoken-.2f,false,.48f);
                        Splash(v,gash,spoken-.43f,.64f);
                    }
                }
                Spatter(v,new Vector2(312,620),dt,371,.81f);
                Spatter(v,new Vector2(1472,118),dt,322,.49f);
                Glow(v,-751,133,214,162,new Color(1,.34f,.063f,.152f+.022f*breath));
                if(key=="predFree" && t>HuntShot.Pull && !reduced){
                    Splash(v,new Vector2(377,806),t-HuntShot.Pull,.6f);
                    Splash(v,new Vector2(141,879),t-HuntShot.Pull-.082f,.31f);
                }
            }
            if(key=="predCheck" && !reduced){
                float k=HuntShot.Hit(t,.456f,.087f);
                Glow(v,-115,-105,51,28,new Color(1,.83f,.35f,.29f*k));
                Glow(v,93,61,71,37,new Color(1,.63f,.18f,.46f*k));
            }
            if(key=="predCompass"){
                float c=HuntShot.Hit(t,.35f,.11f);
                Glow(v,153,111,99,43,new Color(.93f,.48f,.1f,c*.74f));
            }
            if(key=="predGuard" && nicked || key=="predYield"){
                float dt=key=="predYield"||action!=Gesture.BloodDrop?1:Clamp01(spoken*.86f);
                HuntShot.BladePose(key,t,reduced,out var origin,out float angle);
                float co=Cos(angle*Deg2Rad),si=Sin(angle*Deg2Rad);
                // 칼날 아래를 따라가는 가는 선과 볼록한 끝에만 불빛을 살짝 남긴다.
                Vector2 At(float u)
                {
                    var p=HuntShot.BladeRim(u);
                    return origin+new Vector2(p.x*co-p.y*si,p.y*co+p.x*si);
                }
                var tail=At(0);
                var wet=new Color(.26f,.012f,.021f,.97f);
                // 칼등에 맺힌 방울이 모여 비스듬한 날을 타고 흐른다.
                float width=3;
                for(int i=1;i<=24;i++){
                    float step=Min(dt,i/24f);
                    Vector2 tip=At(step);
                    float w=Max(1,4.6f+2.1f*Sin(31*step)+1.29f*Cos(64*step)+3*step);
                    Segment(v,tail,tip,width,w,wet,wet);
                    var reflect=new Color(.91f,.25f,.12f,.46f*Sin(step*PI));
                    Segment(v,tail-Vector2.up*width*.56f,tip-Vector2.up*w*.53f,.91f,1.41f,reflect,reflect);
                    if(i%4==2 && step<.77f && step>=i/24f)InkSpot(v,tip+new Vector2(-6*Seed(i),7+6*Seed(i+1)),1.6f,3.6f,wet);
                    tail=tip;width=w;
                    if(step>=dt)break;
                }
                InkSpot(v,tail,9,7.3f,wet);
                Dot(v,tail.x-960,540-tail.y,4,1.9f,new Color(1,.44f,.22f,.74f));
            }
            if(key is "predBreakNib" or "predMark"){
                float dt=key=="predMark"?1:t-.54f;
                if(dt>=0){
                    float q=Clamp01(dt/.38f),land=Clamp01(dt/.2f);
                    var ink=new Color(.028f,.017f,.019f);
                    var start=new Vector2(1067,649);
                    float flow=HuntShot.Up(dt,0,.28f);
                    InkSpot(v,start,32*flow,18*flow,ink);
                    Segment(v,start,start+new Vector2(-59,25)*flow,7*flow,1,ink,ink);
                    for(int j=0;j<23;j++){
                        float a=PI*(.36f+.96f*Seed(j+81)),d=24+114*Seed(j+15);
                        var offset=new Vector2(Cos(a),.68f*Sin(a))*d;
                        float size=1+4.6f*Seed(j+34);
                        InkSpot(v,start+offset*land,size,size*.78f,ink);
                    }
                    var shard=start+new Vector2(-160*q,96*q-82*Abs(Sin(PI*q))*Max(0,1.15f-q));
                    var spine=new Vector2(Cos(11*q),Sin(11*q));
                    Segment(v,shard-spine*13,shard+spine*19,8,0,ink,ink);
                    Segment(v,shard-spine*12,shard+spine*16,6,0,new Color(.45f,.15f,.04f),new Color(1,.78f,.23f));
                }
            }
            if(key=="predBlot"){
                float blot=HuntShot.Up(t,.16f,.34f);
                InkSpot(v,new Vector2(1065,653),24*blot,15*blot,new Color(.108f,.044f,.019f,.98f));
                for(int j=0;j<19;j++){
                    float n=Seed(j+1)*4*blot;
                    InkSpot(v,new Vector2(1064+Sin(j*11)*68*blot,649+Cos(j*81)*51*blot),n,n*.71f,new Color(.12f,.044f,.016f,.98f));
                }
            }
            if(key is "predChain" or "predFingerFree" or "predReopen"){
                WristLinks(v,key,t,reduced);
            }
            if(HuntShot.AtEye(key))TornEye(v,key,t,reduced);
            if(key=="predSever" && !reduced){
                var origin=new Vector2(1220,662);
                Scatter(v,origin,t,false,1.65f,178,76);
                Spatter(v,origin,t,753,.79f);
                Iris(v,.25f*HuntShot.Hit(t,.093f,.064f));
            }
            if(!reduced && key=="predDropSteel"){
                Splash(v,new Vector2(824,540),t-.15f,.85f);
                Splash(v,new Vector2(1487,301),t-.27f,.48f);
            }
            if(!reduced && key=="predBurst"){
                // 찢어진 틈 위아래에서 실이 각각 끊어져 가죽 쪽으로 튕긴다.
                for(int i=0;i<5;i++){
                    var hi=i switch{
                        0=>new Vector2(1710,167),1=>new Vector2(1371,294),2=>new Vector2(1056,385),
                        3=>new Vector2(836,444),_=>new Vector2(518,581)
                    };
                    var low=i switch{
                        0=>new Vector2(1491,751),1=>new Vector2(1303,733),2=>new Vector2(1085,763),
                        3=>new Vector2(904,754),_=>new Vector2(644,653)
                    };
                    float snap=HuntShot.Up(t,.09f+i*.091f,.31f+i*.091f);
                    if(snap>=1)continue;
                    var mid=(hi+low)*.5f;
                    var a=Vector2.Lerp(mid,hi,snap)+new Vector2(82*Sin(PI*snap),0);
                    var b=Vector2.Lerp(mid,low,snap)-new Vector2(98*Sin(PI*snap),0);
                    FineThread(v,hi,Vector2.Lerp(hi,a,.4f),a,a,4.7f,1-snap);
                    FineThread(v,low,Vector2.Lerp(low,b,.4f),b,b,4.7f,1-snap);
                }
                Scatter(v,new Vector2(885,650),t-.38f,false,.82f);
            }
            if(key is "predLoose" or "predMiss"){
                if(key=="predLoose"){
                    float pull=HuntShot.Up(t,.66f,1.04f);
                    var end=new Vector2(1174,717-29*pull);
                    FineThread(v,new Vector2(1336,760),new Vector2(1279,746),new Vector2(1188,760),end,5,1);
                    FineThread(v,end,new Vector2(1165,683-35*pull),new Vector2(1229,653-14*pull),new Vector2(1244,668),5,1);
                    FineThread(v,new Vector2(1244,668),new Vector2(1282,708),new Vector2(1252,756),new Vector2(1293,783),5,1);
                }
                Spatter(v,new Vector2(1583,162),3,430,.58f);
            }
            if(key is "predSeam" or "predFray" or "predHook"){
                Glow(v,124,-46,118,34,new Color(1,.61f,.19f,.46f*HuntShot.Hit(t,.37f,.11f)));
            }
            if(key=="predSnag" || key=="predRip"){
                float stretch=key=="predRip"?HuntShot.Up(t,.12f,.94f):HuntShot.Hit(t,.29f,.21f);
                Glow(v,170+28*stretch,81,76,44,new Color(.98f,.57f,.18f,.62f*stretch));
                if(key=="predRip" && !reduced){
                    Scatter(v,new Vector2(1171,423),t-HuntShot.Tear,false,1.14f);
                    Iris(v,HuntShot.Up(t,HuntShot.Tear,HuntShot.Tear+.32f));
                }
            }
            if(teeth && !reduced){
                Spatter(v,new Vector2(812,433),1,454,.56f);
                if(key=="predCrush"){
                    Scatter(v,new Vector2(971,568),t-.23f,false,1.25f);
                    Spatter(v,new Vector2(1295,467),t-.21f,641,.99f);
                }
            }
            if(key=="predSink" && !reduced){
                Scatter(v,new Vector2(680,720),t-.61f,false,1.2f);
                Iris(v,.76f*HuntShot.Up(t,.67f,1.06f)-.35f*HuntShot.Up(t,1.23f,1.73f));
            }
            if(key=="predTrace" && !reduced){
                // 첫 충격은 나침반의 고리, 다음 두 번은 케이스가 물 위에 닿는 순간이다.
                Splash(v,new Vector2(1104,804),t-.479f,.71f);
                Splash(v,new Vector2(1188,804),t-.713f,.35f);
                Splash(v,new Vector2(1223,804),t-.845f,.18f);
            }
            if(key=="predMaw" && !reduced){
                float closed=action==Gesture.HandClose?spoken:0;
                Saliva(v,t,closed);
                float clamp=HuntShot.Up(closed,.13f,.51f);
                float edge=.31f-.24f*HuntShot.Up(t,.04f,.58f)+.029f*Sin(t*3.8f);
                Iris(v,edge+.097f*clamp+.09f*HuntShot.Hit(t,.29f,.117f));
                Spatter(v,new Vector2(93,138),t-.167f,378,.85f);
                Spatter(v,new Vector2(1417,987),closed-.241f,474,.88f);
            }
            if(key=="predWound")Seep(v,reduced?4:t,reduced);
            if(key=="predRap" && !reduced){
                float dt=t-.485f;
                Glow(v,130,-17,46,23,new Color(.53f,.73f,1,.55f*HuntShot.Hit(dt,0,.08f)));
                if(dt>=0 && dt<.58f)Splash(v,new Vector2(1092,567),dt,.33f);
            }
            if(key=="predSlip" && !reduced)ThreadSlips(v,t);
            if(key=="predMute" && !reduced)Iris(v,.26f+.065f*breath+.47f*hit,.93f);
            if(key is "predGap" or "predSeal"){
                if(key=="predGap" && !reduced){
                    // 마지막 닫힘 전, 13층에 멎어 있던 물방울 하나만 떨어진다.
                    float form=HuntShot.Up(t,.08f,.61f);
                    float drop=Clamp01((t-.62f)/.45f);
                    Vector2 start=new Vector2(970,527);
                    var red=new Color(.42f,.001f,.009f,1);
                    var at=start+new Vector2(-26*drop,23*form+636*drop*drop);
                    float w=6+5*form+23*drop*drop;
                    if(drop<.09f)Segment(v,start,at,3.7f*(1-drop*9),w*.87f,red,red);
                    if(drop<1){
                        InkSpot(v,at,w,w+3+13*drop,red);
                        InkSpot(v,at+new Vector2(-3,3),w*.46f,w*.23f,new Color(.97f,.27f,.12f,.83f));
                    }
                    Iris(v,.87f*(1-HuntShot.Up(t,.03f,.47f)));
                }
                if(key=="predSeal")DrawLining(v,reduced?1.34f:t);
            }
            if(key=="predRend")Torn(v,t,reduced);
            if(key is "predWetSeam" or "predDeskSeam")Lever(v,t,key=="predWetSeam",reduced);
            if(key=="predMaster"){
                float flame=reduced?1:.89f+.06f*Sin(t*24)+.07f*Sin(t*7.03f);
                Glow(v,-868,-141,104,197,new Color(1,.38f,.034f,.43f*flame));
                Glow(v,-819,-162,304,352,new Color(1,.25f,.038f,.14f*flame));
            }
            if(key=="predFold" && !reduced){
                float dt=t-HuntShot.LastPress;
                Scatter(v,new Vector2(540,781),dt,false,.41f);
                Glow(v,-380,-264,162,66,new Color(.64f,.037f,.012f,.37f*HuntShot.Hit(dt,.05f,.117f)));
            }
            if(key=="predLow" || key=="predFound" || key=="predFall"){
                if(!reduced){
                    if(key=="predLow")Iris(v,.31f+.09f*breath+.49f*(1-HuntShot.Up(t,.07f,.93f)),.97f);
                    if(key=="predFall"){
                        float dt=t-.165f;
                        Scatter(v,new Vector2(1047,781),dt,false,1.07f);
                        Splash(v,new Vector2(1023,878),dt,.91f);
                        Spatter(v,new Vector2(855,498),dt,361,.72f);
                        Iris(v,.25f+.55f*hit+.19f*(1-HuntShot.Up(t,.34f,.86f)),.92f);
                    }
                    if(key=="predFound"){
                        float flare=HuntShot.Up(t,0,1.81f);
                        Glow(v,871-695*flare,412-181*flare,304+482*flare,150+478*flare,new Color(1,.51f,.21f,.82f*flare));
                        Iris(v,.34f+.66f*HuntShot.Up(t,1.75f,2.75f));
                    }
                }
                Spatter(v,new Vector2(317,740),3,498,.58f);
                if(impactAt>=0)Glow(v,-87,-96,183,53,new Color(1,.62f,.22f,HuntShot.Hit(t,impactAt,.063f)));
            }
            if(key=="predWard" && !reduced)Iris(v,1-HuntShot.Up(t,0,1.15f));
            if(key=="predOwn" && !reduced)Iris(v,HuntShot.Up(t,4.67f,6.2f));
        }
    }
}
