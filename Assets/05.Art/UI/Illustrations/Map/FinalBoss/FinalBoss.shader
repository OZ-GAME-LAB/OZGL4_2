Shader "Hidden/GameLab/Illustration/FinalBoss" {
  Properties {
     _Source ("Source", 2D) = "white" {}
     _Seconds ("Time", Float) = 0
     _Period ("Period", Float) = 12
     _Tile ("Source UV", Vector) = (0,0,1,1)
     
 _AshSky ("_AshSky", 2D) = "white" {}
 _Breath ("_Breath", 2D) = "white" {}
 _Mist ("_Mist", 2D) = "white" {}
  }
  SubShader { Tags { "Queue"="Transparent" "RenderType"="Transparent" }
   Pass {
    Cull Off ZTest Always ZWrite Off Lighting Off
    Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
    CGPROGRAM
    #pragma target 4.0
    #pragma vertex RenderVista
    #pragma fragment PaintVista
    #include "UnityCG.cginc"
    sampler2D _AshSky;
sampler2D _Breath;
sampler2D _Mist;

    sampler2D _Source;
float4 _InspectView;
float _Seconds, _Period;
float4 _Tile;
#define tm (_Seconds)
#define cycle (_Seconds / _Period)
#define turn (6.283185307179586 * cycle)
static const float2 ART = float2(1080.0, 600.0);
struct Layer {
    float4 position:SV_POSITION;
    float2 uv:TEXCOORD0;
    float2 at:TEXCOORD1;
    float4 aux:TEXCOORD2;
    nointerpolation int part:TEXCOORD3;
};
float4 inkLod(sampler2D tex, float2 st, float lod) {
    return tex2Dlod(tex,float4(st.x,1-st.y,0,max(0,lod-_InspectView.w)));
}
float4 ink(sampler2D tex,float2 st) {return inkLod(tex,st,0);}
float4 original(float2 st) {
    return tex2Dlod(_Source,float4(_Tile.xy+_Tile.zw*float2(saturate(st.x),1-saturate(st.y)),0,0));
}

    // FinalBoss. Rig and masks use the unscaled 1080 x 600 RunMapVista tile.
// The shoulder girdle is planted. The jaw hinge inherits the skull transform,
// and the breath has a finite flight time from that transformed hinge.
float drPeak(float q) { return exp2(-1.442695*q*q); }
float dragonClock() { return frac(cycle)*_Period; }
float dragonAngle() { return 6.28318530718*frac(cycle); }
float drBeat(float dt,float width) {
    dt-=_Period*floor(dt/_Period+.5);
    return drPeak(dt/width);
}
float drSpot(float2 d,float2 radii) { d/=radii; return exp2(-1.442695*dot(d,d)); }
float drBand(float q,float a,float b,float c,float d) {
    return smoothstep(a,b,q)*(1-smoothstep(c,d,q));
}
float drRand(float n) {
    float v=frac(n*.1031); v*=v+33.33; v*=v+v;
    return frac(v);
}
float2 drRotate(float2 d,float a) {
    float sn,cs; sincos(a,sn,cs);
    return float2(cs*d.x-sn*d.y,sn*d.x+cs*d.y);
}
float drIdle(float t) {
    return .75*sin(1.57079633*t-.69)+.2*sin(3.14159265*t-.56)+.3*sin(1.04719755*t-.73);
}
float drDraw(float t) {return drBeat(t-1.19,.53)+.48*drBeat(t-7.38,.78);}
float drBlast(float t) {
    return drBand(t,1.26,1.85,2.78,3.86)+.12*drBeat(t-2.13,.35);
}
float drBurn(float t) {
    return drBand(t,1.57,1.79,2.88,3.32)*(.94+.057*sin(15.4*t)+.047*sin(23.7*t));
}
float drCoal(float t) {
    return .09+.05*drIdle(t)+.71*drBeat(t-1.49,.46)+drBurn(t)
        +.39*drBeat(t-3.35,.58)+.43*drBeat(t-7.62,.52);
}
float drPitch(float t) {
    return .026*drIdle(t-.06)+.052*drDraw(t)-.086*drBlast(t)
         -.013*drBeat(t-3.35,.3)+.02*sin(.52359878*t-.64);
}
float2 drHead(float2 p,float t) {
    float inhale=drDraw(t), force=drBlast(t), base=drIdle(t);
    float2 move=float2(17*inhale-23*force+4.3*base, -7.2*inhale+16*force-5.5*base);
    const float2 hinge=float2(565,202);
    return hinge+move+drRotate(p-hinge,drPitch(t));
}
float2 drBody(float2 p,float t) {
    float lean=(1-smoothstep(256,491,p.y))*(1-.45*smoothstep(652,827,p.x)*smoothstep(80,270,p.y));
    float rib=drSpot(p-float2(560,390),float2(151,95));
    float swell=drIdle(t+.21)+1.1*drDraw(t+.14)-.68*drBlast(t-.12);
    return lerp(p,drHead(p,t),lean)+rib*float2(-7,-4)*swell;
}
float2 drJaw(float2 p,float t) {
    const float2 hinge=float2(490,203);
    float clench=.237+.055*drIdle(t+.1)+.17*drDraw(t+.13)-.27*drBand(t,1.20,1.74,3.47,4.36)
                 -.13*drBeat(t-7.82,.57);
    float weight=1-smoothstep(474,516,p.x);
    return drHead(hinge+drRotate(p-hinge,weight*clench),t);
}
float2 drThroat(float t) {return drHead(float2(455,202),t);}
float drAim(float t) {return .483-drPitch(t)+.046*sin(3.14159265*t+.34);}
float2 drWing(float2 p, bool farSide) {
    // Wrist lift leads the change of camber along the trailing edge.
    float2 wrist=farSide?float2(284,38):float2(921,42);
    float2 root=farSide?float2(457,434):float2(730,407);
    float reach=1-saturate(dot(p-wrist,root-wrist)/dot(root-wrist,root-wrist));
    float side=farSide?1:-1;
    float trail=saturate((p.y-wrist.y)/390);
    float t=dragonClock()-(farSide?.04:.31)-.28*trail;
    float flex=.36*sin(1.04719755*t+1.12)+.25*sin(1.57079633*t+.63)
              +.74*drDraw(t-.05)-.77*drBlast(t-.22)+.33*drBeat(t-4.44,.55);
    float sway=sin(1.57079633*t-1.11)+.25*sin(3.14159265*t+.52);
    float2 bone=lerp(root+drRotate(p-root,side*.071*flex),p,1-reach);
    float web=sin(3.141593*trail);
    bone+=float2(11*side*flex+4*sway, -7*flex-4.2*sway)*reach;
    bone+=float2(side*7,10)*web*(.68*flex+.35*sin(2.0943951*t+side*p.x*.024));
    float collar=smoothstep(41,131,p.y);
    float2 lock=lerp(float2(.57,.26),float2(1,1),collar);
    return lerp(p,bone,lock*smoothstep(0,81,min(p.x,1080-p.x)));
}
float2 drStream(float2 st, int k, out float4 info) {
    float n=k-31;
    float u=st.x,v=st.y-.5;
    float t=dragonClock()-.39*u;
    float heat=drBurn(t);
    float dist=u*(n==0?381:n==1?399:334);
    float a=drAim(t)+.015*n;
    float2 dir=float2(-cos(a),sin(a)), up=float2(dir.y,-dir.x);
    float wave=sin(16.2*t-u*8.1+n*1.5)+.48*sin(25.6*t-u*14.5+n*3.46);
    float drift=wave*(.93+4.2*u)+sin(6.7*t-u*3+n)*u*6.7;
    float core=(n==0?1:n==1?1.48:.87);
    float spread=(181+47*u)*core*(.93+.077*wave);
    float2 p=drThroat(t)+dir*dist+up*(drift+v*spread+(n==2?-7:0)*u);
    info=float4(heat,u,v,wave);
    return dragonClock()>1.55 && dragonClock()<3.74?p:float2(-5,-5);
}
float2 drCoalTrail(float2 st,int k,out float4 info) {
    float seed=k-91;
    float a=drRand(seed),b=drRand(seed+77),c=drRand(seed+98),d=drRand(seed+139);
    bool late=k>=131;
    float birth=late?7.6+.76*a:1.45+1.74*a;
    float life=late?.87+.56*c:.91+.77*c;
    float u=(dragonClock()-birth)/life;
    float r=drAim(birth)+.41*(b-.49);
    float2 dir=float2(-cos(r),sin(r));
    float2 p=drThroat(birth)+dir*((415+160*d)*u*(1-.34*u));
    p.y-=u*u*(37+159*a);
    p+=float2(7*sin(17*u+11*b),12*sin(13*u+27*c))*u;
    if(late) {
        p=drThroat(birth)+float2(-121-49*d,42+57*c)*u;
        p.y-=u*u*(126+31*d);
        p.x+=6.8*u*sin(10*u+b*11);
    }
    float radius=(1.07+1.31*a)*(late?.58:1);
    float2 local=(st-.5)*float2(19+16*b,10+8*d);
    info=float4(local/radius,drBand(u,0,.12,.46,1),c);
    return u>0 && u<1?p+drRotate(local,-r+.86*u):float2(-5,-5);
}
// A thin veil in the valley, plus two different breaths. Apparent motion comes
// from advecting individual strips, without displacing the silhouettes behind them.
float2 drWisp(float2 st,int k,out float4 data) {
    float u=1-st.x;
    float now=dragonClock();
    bool nose=k==35;
    float life=now-(nose?7.49:3.03);
    float t=now-(nose?.53:.77)*u;
    float gate=nose?drBand(t,7.49,7.75,8.31,8.91):drBand(t,3.03,3.43,4.13,5.04);
    float2 start=nose?drHead(float2(380,143),t):drThroat(t);
    float lengthX=nose?147:215;
    float arc=nose?18*u-64*u*u:75*u-107*u*u;
    float curl=sin(u*8.74-5.73*life+1.27*k);
    float width=(nose?73:106)*(.62+.93*u+.14*curl);
    float2 offset=float2(-u*lengthX,arc+curl*(1.03+5.4*u));
    offset+=float2(-19,-24)*u*life;
    offset.y+=(st.y-.604)*width;
    data=float4(gate,u,life,nose?.529:.427);
    return life>-.02 && life<3.08?start+offset:float2(-5,-5);
}
float2 drValley(float2 st,int k,out float4 data) {
    float t=dragonAngle(),u=st.x;
    bool farBank=k==60;
    float drift=sin(t+.37)+.37*sin(2*t+1.21);
    float wave=sin(7*u+2*t+.9)+.45*sin(16*u+3*t);
    float swell=drBeat(dragonClock()-3.48,.74);
    float x=farBank?12+664*u+44*drift:430+603*u+59*cos(t+.62);
    float y=farBank?478+wave*7+15*u:490-45*u+wave*9;
    y+=farBank?6*cos(t*2.0+.48):7*sin(t*2.0+.41);
    y-=swell*(farBank?16:5)*(1-u);
    y+=(st.y-.58)*(farBank?153:218);
    data=float4(u,farBank?.31:.24,swell,0);
    return float2(x,y);
}
float4 drHaze(Layer f) {
    float2 st=f.uv;
    if(f.part==61) st.x=1-st.x;
    bool wisp=f.part<=35;
    float u=f.aux.y,age=f.aux.z;
    float now=age-.4*u;
    float2 along=st;
    if(wisp) {
        along.x=.118+.776*st.x+.052*sin(6.37*now-5.4*u);
        along.y+=.034*cos(4.11*now-6.73*u);
    }
    float4 wash=inkLod(_Mist,along,wisp?3.39:1.57);
    float edge=drBand(st.x,.006,.075,.926,.997);
    float fade=wash.a*edge;
    float3 shade=wash.rgb;
    if(wisp) {
        // Rolled and drifting strands share the wind, then thin out in the sky.
        float2 curl=float2(.071+.82*st.x+.085*sin(4*now-u*9),
                          .602+(st.y-.60)*.81+.053*sin(6.2*now-13*u));
        float4 secondary=inkLod(_Mist,curl,3.98);
        float3 soot=lerp(wash.rgb,secondary.rgb,.32);
        float ember=drPeak((age-.38-u*.5)/.46);
        float ash=smoothstep(.2,.87,u);
        float3 cool=lerp(float3(.169,.131,.152),float3(.65,.54,.56),ash);
        float3 warm=f.part==35?float3(.125,.031,.009):float3(.39,.094,.014);
        shade=soot*(cool+warm*ember);
        fade=(wash.a*.74+secondary.a*.43)*edge;
        fade*=f.aux.x*f.aux.w*(1-smoothstep(.28,.93,u));
    } else {
        float3 paint=original(f.at/ART).rgb;
        float behind=smoothstep(.012,.076,paint.r);
        float rim=drBand(f.at.x,14,91,952,1062)*drBand(f.at.y,383,423,518,564);
        shade*=float3(.58,.535,.61);
        shade+=float3(.138,.047,.009)*f.aux.z*(1-f.aux.x);
        fade*=behind*rim*f.aux.y;
    }
    return float4(shade,saturate(fade));
}
float4 drLids(float2 uv) {
    float time=dragonClock();
    float2 raw=(uv-.5)*float2(96,71);
    float2 d=drRotate(raw,.37);
    float closeEye=drBand(time,5.46,5.602,5.64,5.841)+drBand(time,10.414,10.556,10.575,10.78);
    float openEye=1-closeEye;
    float gaze=-1.35*drBeat(time-7.87,.62)+.93*drBeat(time-4.42,.44);
    float core=drSpot(d-float2(gaze,0),float2(5.02,1.98));
    float halo=drSpot(d,float2(14.5,8.4));
    float energy=(.24+.43*drDraw(time+.19)+.43*drBurn(time)+.15*sin(dragonAngle()*3))*openEye;
    float4 iris=float4(1.42,.353+.34*core,.042+.13*core,(.37*halo+.91*core)*energy);
    // The leading scale is longer than its counterpart under the eye.
    // The corners turn upward as the two painted lips meet on a short crease.
    float x=d.x;
    float arch=1.24-.0128*x*x;
    float span=sqrt(saturate(1-x*x/156.25));
    float crown=arch-openEye*(6.8*span+1.25);
    float cheek=arch+openEye*(5.67*span+1.0);
    float upper=1-smoothstep(crown-.67,crown+.67,d.y);
    float lower=smoothstep(cheek-.66,cheek+.66,d.y);
    float envelope=(1-smoothstep(.77,1.16,length(d/float2(13.3,8.2))))*smoothstep(.003,.27,closeEye);
    float cap=saturate(upper+lower)*envelope;
    float2 center=float2(457.87,132.94);
    float above=-13.6+.53*(d.y-crown)+.027*x;
    float below=8.3+.74*(d.y-cheek)-.05*x;
    float3 plate=original((center+drRotate(float2(.935*x,above),-.37))/ART).rgb;
    float3 cheekScale=original((center+drRotate(float2(x,below),-.37))/ART).rgb;
    float ridge=drPeak((d.y-crown+1.66)/1.07);
    float lineInk=drPeak((d.y-crown+.04)/.85);
    float light=drPeak((d.y-cheek-1.09)/.87);
    plate+=float3(.102,.051,.016)*ridge*span;
    cheekScale+=float3(.045,.018,.006)*light*span;
    float3 scale=lerp(plate,cheekScale,lower)*(1-.82*lineInk*span);
    float vis=iris.a*(1-cap);
    return float4((scale*cap+iris.rgb*vis)/max(.0001,cap+vis),saturate(cap+vis));
}
float2 placeArt(int k,float2 uv,out float4 aux) {
    aux=0;
    float2 p=uv*ART;
    if(k==10 || k==11) {
        p=k==10?uv*float2(475,499):float2(621,0)+uv*float2(459,459);
        aux.xy=p;
        p=drWing(p,k==10);
    }
    else if(k==20) {
        p=float2(288,0)+uv*float2(555,545);
        aux.xy=p;
        p=drBody(p,dragonClock());
    }
    else if(k==21) {
        p=float2(384,160)+uv*float2(137,159);
        aux.xy=p;
        p=drJaw(p,dragonClock());
    }
    else if(k==22) p=drHead(float2(457.87,132.94)+(uv-.5)*float2(96,71),dragonClock());
    else if(k==23) p=drThroat(dragonClock())+(uv-.5)*float2(208,188);
    else if(k==30) {
        // The full-screen flare is identically transparent outside this burn.
        float t=dragonClock()-.19;
        if(t<=1.57 || t>=3.32) p=float2(-5,-5);
    }
    else if(k>=31 && k<34) {
        // At u=1 the last lit point of the jet is delayed by .39 seconds.
        float t=dragonClock();
        [branch] if(t>1.57 && t-.39<3.32) p=drStream(uv,k,aux);
        else p=float2(-5,-5);
    }
    else if(k==34 || k==35) {
        float t=dragonClock();
        bool alive=k==35?(t>7.49 && t-.53<8.91):(t>3.03 && t-.77<5.04);
        [branch] if(alive) p=drWisp(uv,k,aux);
        else p=float2(-5,-5);
    }
    else if(k>=50 && k<=55) {
        // Keep the original coordinate field over the cropped quads. Binary
        // fractions give exact shared vertices. No two strips overlap.
        // k50's lowest possible threshold is 504 - 43 - 61 - 29 - 18 = 353.
        // k51's matte is the union of the 27px rim, y>508, and x>852 & y>402.
        float2 lo=0, hi=1;
        if(k==50) lo.y=.5625;                                    // y >= 337.5
        if(k==51) lo.y=.8125;                                    // y >= 487.5
        if(k==52) hi.y=.0625;                                    // y <= 37.5
        if(k==53) { lo.y=.0625; hi=float2(.03125,.8125); }        // left
        if(k==54) { lo=float2(.96875,.0625); hi.y=.8125; }        // right
        if(k==55) { lo=float2(.78125,.625); hi=float2(.96875,.8125); } // pines
        aux.xy=lerp(lo,hi,uv);
        p=aux.xy*ART;
    }
    else if(k==60 || k==61) p=drValley(uv,k,aux);
    else if(k>=100) p=drCoalTrail(uv,k,aux);
    return p;
}

// Travelling matte for the painted wing. Negative space below each bat finger
// is shaped first. The original pigments only refine the four-pixel contour.
float drRamp(float x,float a,float b) {return saturate((x-a)/(b-a));}
float drCanopy(float x,float x0,float x1,float h) {
    float w=drRamp(x,x0,x1);
    return h*sqrt(saturate(4*w*(1-w)));
}
float drSail(float2 p,float3 c,bool left) {
    float x=left?p.x:1080-p.x, y=p.y;
    float leading,trailing;
    if(left) {
        leading=292-19*drRamp(y,34,46)-19*drRamp(y,46,76)
             -5*drRamp(y,76,94)-29*drRamp(y,88,136)-7*drRamp(y,136,169)
             +8*drRamp(y,170,232)+23*drRamp(y,233,273)+40*drRamp(y,273,311)
             +48*drRamp(y,311,338)+24*drRamp(y,338,359)+84*drRamp(y,359,417)+30*drRamp(y,416,445);
        leading+=6*drPeak((y-329)/6)+8*drPeak((y-283)/11);
        float webA=321+55*drRamp(x,34,124)-drCanopy(x,2,126,84);
        float webB=345+59*drRamp(x,145,187)-drCanopy(x,127,186,55);
        float webC=447+27*drRamp(x,195,275)-drCanopy(x,191,285,77);
        float webD=472-drCanopy(x,285,353,38)-61*drRamp(x,350,470);
        trailing=x<127?webA:x<188?webB:x<285?webC:webD;
        trailing+=3.7*sin(.198*x)+4.3*sin(.307*x+1.51);
        trailing-=3.6*drPeak((x-77)/22);
    } else {
        leading=157-11*drRamp(y,42,54)-21*drRamp(y,54,89)-7*drRamp(y,89,121)
             +8*drRamp(y,153,205)+36*drRamp(y,203,252)+65*drRamp(y,250,301)
             +149*drRamp(y,300,383)+52*drRamp(y,382,450);
        leading+=12*drPeak((y-324)/11)+23*drPeak((y-347)/10);
        trailing=404+24*drRamp(x,33,169)+12*drRamp(x,165,230)
             -drCanopy(x,12,50,46)-drCanopy(x,54,174,79)
             -42*drRamp(x,183,355)-23*drRamp(x,355,450);
    }
    float inside=min(leading-x,trailing-y);
    float pigment=1-smoothstep(.105,.258,c.g);
    float red=smoothstep(.006,.072,c.r-1.22*c.g);
    float hideStone=smoothstep(.013,.066,c.r-c.b*1.14);
    float bound=lerp(max(pigment,red),pigment*hideStone,smoothstep(240,387,y)*.86);
    float top=left?max(6,103-.315*x):max(13,55-.263*x);
    float edge=drBand(x,0,13,left?450:429,left?474:457);
    float silhouette=smoothstep(-4,1,inside)*lerp(bound,1,smoothstep(3,17,inside));
    if(!left) {
        float leadingPigment=1-smoothstep(.097,.195,c.g);
        float lineArt=1-smoothstep(3,21,leading-x);
        silhouette*=1-lineArt*(1-leadingPigment)*drBand(y,248,286,345,380);
        silhouette*=smoothstep(16,36,y+36*(1-smoothstep(147,164,x)));
    }
    // Preserve the two free hooks at the knuckles and the small tears in the membrane.
    float hook=left?drBand(x,260,279,318,322)*drBand(y,7,14,59,63)
                   :drBand(x,139,150,194,197)*drBand(y,12,19,80,84);
    float tip=1-smoothstep(.044,.125,c.g);
    silhouette=lerp(silhouette,tip,hook);
    float holes=smoothstep(.098,.211,c.g)*smoothstep(.235,.436,c.r);
    float membrane=smoothstep(93,275,y)*(1-smoothstep(325,412,y));
    silhouette*=1-holes*membrane;
    return edge*smoothstep(-4,3,y-top)*silhouette;
}
float4 drPaintWing(float2 p,float2 at,bool left) {
    float3 c=original(p/ART).rgb;
    float coverage=drSail(p,c,left);
    float t=dragonClock()-(left?.24:.39);
    float glow=drBurn(t)+.13*drCoal(t);
    float2 center=left?float2(219,295):float2(863,334);
    float shine=drSpot(at-center,left?float2(195,138):float2(133,83));
    float membrane=smoothstep(.005,.13,c.r-1.3*c.g);
    float warm=glow*shine*lerp(.13,1,membrane)*(left?1:.28);
    c*=1+.093*drIdle(t+.05);
    c+=warm*float3(.79,.128,.017)*(.32+1.97*c.r);
    c*=1-.46*drSpot(at-float2(660,360),float2(157,120));
    return float4(c,coverage);
}
float drBeard(float2 p) {
    float cut=p.y-203+(p.x-454)*.304;
    return (1-smoothstep(480,515,p.x))*smoothstep(-8,1,cut)*(1-smoothstep(307,316,p.y));
}
float drDragonInk(float2 p,float3 c) {
    float x=p.x,y=p.y;
    float dark=1-smoothstep(.305,.61,c.r);
    float brown=1-smoothstep(.118,.287,c.g);
    float inked=dark*lerp(1,brown,.41);
    // Subtle gradients of golden ridge light stay opaque inside the travelling matte.
    float crest=157-35*drRamp(x,350,385)-28*drRamp(x,405,451)
            -49*drRamp(x,464,534)-9*drRamp(x,531,589);
    crest-=10*drPeak((x-364)/6)+11*drPeak((x-390)/8)+17*drPeak((x-458)/9);
    float jawEnd=196+5*drRamp(x,354,396)+56*drRamp(x,397,403)
                  +46*drRamp(x,404,414)-32*drRamp(x,429,444)
                  -16*drRamp(x,447,481)+10*drRamp(x,485,543)+17*drRamp(x,544,587);
    jawEnd+=8*drPeak((x-509)/4)+7*drPeak((x-548)/6);
    float outline=min(min(x-354.2,y-crest),jawEnd-y);
    float head=smoothstep(-4,1,outline)*(1-smoothstep(590,614,x));
    // The notch between snout and chin is sky, whereas the rear of the mouth is luminous.
    float oral=smoothstep(410,436,x)*drBand(y,166,179,235,252);
    float throat=drSpot(p-float2(452,202),float2(25,25));
    float face=drBand(y,129,149,163,170)*smoothstep(363,398,x);
    float muzzle=max(max(oral,smoothstep(.41,.87,throat)),face);
    head*=max(inked,muzzle);
    float hornLine=142-.232*(x-463)-9*drPeak((x-688)/45);
    float horn=drBand(y-hornLine,-23,-12,9,17)*drBand(x,463,506,729,776);
    float crown=max(inked,horn*max(dark,1-smoothstep(.139,.314,c.g)));
    float arc=drBand(x,484,506,818,822)*(1-smoothstep(99,107,y));
    arc*=smoothstep(-3,3,y-(x<616?max(32,87-.59*(x-469)):9));
    arc*=1-smoothstep(0,13,y-((x>722)?100:107));
    arc*=smoothstep(11,26,y+18*drBand(x,648,668,757,795));
    float hornTop=64-12*drRamp(x,635,654)-25*drRamp(x,654,673)-14*drRamp(x,673,701)
        +10*drRamp(x,716,749)+7*drRamp(x,763,817);
    arc*=smoothstep(-3,1,y-hornTop)*.98+.02;
    float lower=104-.127*(x-661)+13*drRamp(x,716,760)-13*drRamp(x,773,802)
             -26*drRamp(x,801,820);
    arc*=1-smoothstep(0,4,y-lower);
    float darkHorn=1-smoothstep(.057,.147,c.g);
    float hookTop=63-8*drRamp(x,606,651)-27*drRamp(x,648,676)
        -13*drRamp(x,675,704)+9*drRamp(x,714,760)+6*drRamp(x,789,817);
    float oldHorn=drBand(x,595,625,814,821)*drBand(y,0,4,58,74);
    arc*=1-oldHorn*(1-smoothstep(-3,1,y-hookTop));
    arc*=1-drBand(x,605,617,668,689)*(1-smoothstep(24,39,y));
    float paintMask=drBand(y,57,77,95,104)*drBand(x,492,567,777,801);
    float tipMask=drBand(x,661,697,789,807)*drBand(y,5,13,71,82);
    arc*=lerp(1,darkHorn,tipMask);
    crown=max(lerp(crown,darkHorn,smoothstep(613,739,x)),paintMask);
    float litHorn=drBand(x,474,516,689,745)*drBand(y-hornLine,-11,-7,6,16);
    crown=max(crown,litHorn);
    float right=725-45*drRamp(y,115,133)+86*drRamp(y,133,157)
          +17*drRamp(y,157,177)-59*drRamp(y,176,179)
          +83*drRamp(y,180,229)-49*drRamp(y,228,233)
          +53*drRamp(y,233,278)-36*drRamp(y,273,281)+37*drRamp(y,280,328)
          -33*drRamp(y,330,353)-45*drRamp(y,353,424);
    float inner=544+34*drRamp(y,222,270)+16*drRamp(y,268,290)-30*drRamp(y,296,330)
          -38*drRamp(y,330,352)-44*drRamp(y,344,393)-73*drRamp(y,391,426)
          -124*drRamp(y,423,489);
    inner-=19*drPeak((y-347)/9)+9*drPeak((y-307)/4);
    float neck=min(min(right-x,x-inner),y-98);
    float spine = 1-smoothstep(.064,.194,c.g);
    float limits=lerp(inked,spine,smoothstep(697,743,x));
    float ragged=smoothstep(718,763,x);
    float scales=smoothstep(-6,0,neck)*lerp(limits,1,smoothstep(9,34+17*ragged,neck));
    float collar=drBand(x,574,593,688,729)*drBand(y,83,101,147,172);
    scales=max(scales,collar*crown);
    float body=max(max(scales,head),arc*crown);
    float dorsal=drBand(y,89,126,320,360)*smoothstep(716,752,x);
    float bronze=1-smoothstep(.086,.208,c.g);
    body*=1-dorsal*(1-bronze);
    float hornGap=drBand(x,500,516,590,613)*drBand(y,37,48,80,87);
    body*=1-hornGap*smoothstep(.211,.371,c.g);
    float goldLine=118-.302*(x-542)+9*drRamp(x,660,714);
    body=max(body,drBand(x,489,548,706,769)*drBand(y-goldLine,-16,-7,4,11));
    float hornAir=drBand(x,640,664,779,799)*drBand(y,35,48,74,83);
    body*=1-smoothstep(.205,.396,c.g)*hornAir;
    body*=1-smoothstep(.157,.285,c.g)*drBand(x,681,705,753,775)*drBand(y,143,153,175,184);
    float dusk=smoothstep(580,628,x)*(1-smoothstep(52,67,y));
    body*=1-dusk*smoothstep(.068,.166,c.g);
    body*=smoothstep(289,321,x)*(1-smoothstep(461,538,y));
    return body;
}

float4 drPaintHead(float2 p,float2 at,bool lower) {
    float3 c=original(p/ART).rgb;
    float a=drDragonInk(p,c);
    float jaw=drBeard(p);
    if(lower) a*=smoothstep(.001,.22,jaw);
    else a*=1-smoothstep(.36,.77,jaw);
    float heat=drCoal(dragonClock());
    float2 v=at-drThroat(dragonClock());
    float ember=drSpot(v,float2(82,58));
    float eye=drSpot(p-float2(457.87,132.94),float2(6.72,4.33));
    float flare=drSpot(p-float2(449,202),float2(26,28));
    float neck=drSpot(p-float2(589,315),float2(104,113));
    float facing=smoothstep(.052,.43,c.r);
    float shine=drBurn(dragonClock()-.06)*neck*facing;
    float shadow=drSpot(at-drHead(float2(588,248),dragonClock()),float2(76,51));
    c*=1-.27*shadow;
    c*=1-.72*saturate(1-heat)*flare;
    c+=float3(1,.294,.027)*(heat*ember*(.065+.427*facing)+.37*shine);
    float shut=drBand(dragonClock(),5.46,5.602,5.64,5.841)+drBand(dragonClock(),10.414,10.556,10.575,10.78);
    c+=float3(1,.23,.02)*eye*(.155+.37*heat)*(1-shut);
    c*=1-.093*shut*eye;
    return float4(c,a);
}
float4 drJet(Layer f) {
    float u=f.aux.y,v=f.aux.z;
    float heat=f.aux.x;
    float n=f.part-31;
    float flight=dragonClock()-.47*u;
    float curl=sin(12.94*flight-8.61*u+2*n)+.41*sin(31.5*flight-17.6*u);
    float s=.871-.865*u+.028*curl*drBand(u,0,.15,.72,.963);
    float t=.517+(n==2?-v:v)+.017*curl*sqrt(saturate(u));
    float4 flame=inkLod(_Breath,float2(s,t),n==0?2.41:2.93);
    float glow=drPeak(5.36*v);
    float gate=smoothstep(.002,.062,u)*(1-smoothstep(.84,.998,u));
    float burn=heat*gate;
    float3 hot=float3(1.54,.528,.057);
    if(f.part==31) return float4(hot,.255*glow*burn);
    float energy=.87+.135*f.aux.w+.18*(1-u);
    float3 col=flame.rgb*float3(1.27,.926,.697)*energy+float3(.25,.065,.006)*glow;
    if(f.part==33) col+=float3(.67,.43,.14)*glow;
    float mixValue=f.part==32?.92:.66;
    return float4(col,saturate(flame.a*burn*mixValue));
}
float4 drPlate(float2 p) {
    float2 uv=p/ART;
    float drift=drSpot(p-float2(476,166),float2(300,107))*(1-smoothstep(235,267,p.y));
    float2 shift=float2(12*sin(dragonAngle()+.66),1.8*cos(2*dragonAngle()))*drift;
    shift*=drBand(p.x,194,306,706,795);
    float3 sky=inkLod(_AshSky,uv+shift/ART,.73).rgb;
    float light=drBurn(dragonClock()-.27);
    float2 hit=float2(167,361);
    float intensity=drSpot(p-hit,float2(164,96));
    sky*=float3(.93,.92,.963);
    // Directional scatter lights the edges facing the jet and leaves the keep in shadow.
    float3 next=inkLod(_AshSky,(p+float2(2.2,-1.1))/ART,.99).rgb;
    float bevel=smoothstep(.013,.237,next.r-sky.r);
    float bank=drSpot(p-float2(354,341),float2(84,89));
    float soot=1-smoothstep(.142,.513,sky.r);
    float wall=bevel*soot*drBand(p.y,258,306,428,492);
    float direct=light*intensity;
    sky+=direct*float3(.218,.074,.016)*(.29+sky.r);
    sky+=float3(.35,.116,.014)*wall*(direct+.53*bank*drBurn(dragonClock()-.12));
    float warm=drBeat(dragonClock()-3.28,.78);
    sky+=float3(.096,.024,.004)*warm*intensity*(.23+.77*wall);
    return float4(sky,1);
}
float4 paintArt(Layer f) {
    int k=f.part;
    float2 at=f.at;
    float4 outputColor=0;
    if(k==0) outputColor=drPlate(at);
    else if(k==10 || k==11) outputColor=drPaintWing(f.aux.xy,at,k==10);
    else if(k==20 || k==21) outputColor=drPaintHead(f.aux.xy,at,k==21);
    else if(k==22) outputColor=drLids(f.uv);
    else if(k==34 || k==35 || k==60 || k==61) outputColor=drHaze(f);
    else if(k==23) {
        float2 d=(f.uv-.5)*float2(208,188);
        float glow=drSpot(d,float2(35,26)), spark=drSpot(d,float2(9,9));
        float heat=drCoal(dragonClock());
        outputColor=float4(1.38,.277+.53*spark,.014+.19*spark,saturate((.35*glow+.52*spark)*heat));
    }
    else if(k==30) {
        float2 d=at-drThroat(dragonClock());
        float a=drAim(dragonClock());
        d=drRotate(float2(-d.x,d.y),-a);
        float g=drSpot(d-float2(173,0),float2(161,62));
        outputColor=float4(.96,.219,.014,.19*g*drBurn(dragonClock()-.19));
    }
    else if(k>=31 && k<=33) outputColor=drJet(f);
    else if(k==50) {
        // Original foreground rock and atmospheric haze conceal the planted chest.
        float3 c=original(f.aux.xy).rgb;
        float y=504-43*drRamp(at.x,296,497)-61*drRamp(at.x,627,775)
                 +42*drRamp(at.x,813,950);
        y-=29*drPeak((at.x-742)/94);
        float q=smoothstep(y-18,y+35,at.y)*drBand(at.x,205,291,889,945);
        float pine=(1-smoothstep(.013,.069,c.r))*smoothstep(392,468,at.y);
        float fog=drSpot(at-float2(465,515),float2(242,35));
        c+=float3(.048,.019,.012)*fog*drBurn(dragonClock()-.37);
        outputColor=float4(c,max(pine,q));
    }
    else if(k>=51 && k<=55) {
        float3 c=original(f.aux.xy).rgb;
        float rim=1-smoothstep(2,27,min(min(at.x,ART.x-at.x),min(at.y,ART.y-at.y)));
        float edge=1-smoothstep(.01,.055,c.r);
        float base=smoothstep(508,577,at.y);
        float trees=smoothstep(402,459,at.y)*smoothstep(852,982,at.x);
        outputColor=float4(c,max(max(rim*edge,base),trees));
    }
    else {
        float core=drSpot(f.aux.xy,float2(2.41,.72));
        float glow=drSpot(f.aux.xy,float2(3.4,1.62));
        outputColor=float4(1.67,.28+.44*core,.037+.091*core,saturate((core+.26*glow)*f.aux.z));
    }
    return outputColor;
}

    Layer RenderVista(float3 vertex:POSITION) {
        Layer v;
        v.part = (int)vertex.z;
        v.uv = vertex.xy;
        v.aux = 0;
        v.at = placeArt(v.part,v.uv,v.aux);
        v.position = float4(v.at.x/ART.x*2-1,1-v.at.y/ART.y*2,0,1);
        if(_InspectView.z>1.00001) v.position.xy=(v.position.xy-_InspectView.xy)*_InspectView.z;
       #if UNITY_UV_STARTS_AT_TOP
          v.position.y = -v.position.y;
        #endif
        return v;
    }
    float4 PaintVista(Layer f) : SV_Target {
        return paintArt(f);
    }
    ENDCG
   }
  }
}
