Shader "Hidden/GameLab/Illustration/Elite" {
  Properties {
     _Source ("Source", 2D) = "white" {}
     _Seconds ("Time", Float) = 0
     _Period ("Period", Float) = 12
     _Tile ("Source UV", Vector) = (0,0,1,1)
     
 _Summits ("_Summits", 2D) = "white" {}
 _Maple ("_Maple", 2D) = "white" {}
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
    sampler2D _Summits;
sampler2D _Maple;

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

    // The pose is authored in EliteVista's exact runtime crop. A single rigid
// transform holds the knuckles, wooden shaft, collars and crescent blade.
float knightTime() {return frac(cycle)*_Period;}
float knightPhase() {return 6.28318530718*frac(cycle);}
float kGauss(float q) {return exp2(-1.442695*q*q);}
float kPulse(float t,float x,float r) {
    float dt=t-x;
    dt-=_Period*floor(.5+dt/_Period);
    return kGauss(dt/r);
}
float kSoft(float2 d,float2 r) { d/=r;return exp2(-1.442695*dot(d,d));}
float kRamp(float x,float a,float b) {return saturate((x-a)/(b-a));}
float kBand(float x,float a,float b,float c,float d) {
    return smoothstep(a,b,x)*(1-smoothstep(c,d,x));
}
float2 kSpin(float2 offset,float angle) {
    float sn,cs;sincos(angle,sn,cs);
    return float2(offset.x*cs-offset.y*sn,offset.x*sn+offset.y*cs);
}
float kStroke(float2 p,float2 a,float2 b,float r1,float r2) {
    float2 ab=b-a;
    float t=saturate(dot(p-a,ab)/dot(ab,ab));
    return lerp(r1,r2,t)-length(p-lerp(a,b,t));
}
float kHash(float seed) {
    float d=frac(.1031*seed);d*=d+33.33;d*=d+d;return frac(d);
}
float kBreath(float t) {
    return .74*sin(1.57079633*t-.76)+.213*sin(3.14159265*t+.08)+.28*sin(.52359878*t+1.24);
}
float kRaise(float t) {
    return kBand(t,.68,1.84,3.17,5.23)+.072*kPulse(t,1.67,.21)
           -.073*kPulse(t,.59,.29)+.26*kPulse(t,7.7,.81);
}
float kBrace(float t) {
    return kBand(t,.81,2.23,2.65,4.61)+.41*kPulse(t,7.89,.63);
}
float2 kBody(float2 p) {
    float t=knightTime();
    float pull=kRaise(t+.086), lean=kBrace(t-.12), base=kBreath(t);
    float rise=1-smoothstep(223,548,p.y);
    float2 pivot=float2(493,490);
    float2 q=pivot+kSpin(p-pivot,-.023*pull+.014*lean-.006*base);
    q+=float2(-6.7*pull+3.1*base,-5.9*base-7.2*pull+8.1*lean);
    return lerp(p,q,rise);
}
float2 kHelm(float2 p) {
    float t=knightTime();
    float tilt=kPulse(t,.83,.69)+.42*kPulse(t,6.98,.75);
    float watch=kBand(t,1.38,2.31,3.39,5.88)+.49*kPulse(t,8.01,.62);
    float angle=.11*tilt-.058*watch+.017*kBreath(t-.19);
    const float2 pivot=float2(534,185);
    float2 q=kBody(pivot)+kSpin(p-pivot,angle);
    q+=float2(-13.4*tilt+6.5*watch,11.3*tilt+4.9*watch+2.7*kBreath(t-.09)+4.2*kRaise(t));
    return q;
}
float kGripAngle(float t) {
    return .021*kBreath(t-.11)+.133*kRaise(t)-.038*kPulse(t,.82,.26)
            -.033*kPulse(t,2.43,.4)+.025*kPulse(t,4.69,.47);
}
float2 kGrip(float2 p) {
    const float2 palm=float2(201,399);
    float t=knightTime();
    float lift=kRaise(t);
    float2 shift=float2(9*lift-5.7*kBrace(t)+2.6*kBreath(t-.34),
                          -38.6*lift+3.74*kBreath(t-.02)+2.7*kBrace(t));
    return palm+kSpin(p-palm,kGripAngle(t))+shift;
}
float2 kVambrace(float2 p) {
    // Two-bone interpolation. The wrist and elbow inherit separate end transforms.
    float t=knightTime();
    float2 elbow=float2(318,465);
    float2 base=kBody(elbow)+float2(-6.4,-12.6)*kRaise(t-.093);
    float2 wrist=float2(230,441);
    float2 newWrist=kGrip(wrist);
    float2 axis=normalize(base-newWrist);
    float2 first=normalize(elbow-wrist);
    float2 q=p-wrist;
    float reach=dot(q,first);
    float height=dot(q,float2(-first.y,first.x));
    float2 bent=newWrist+(base-newWrist)*(reach/length(elbow-wrist))+float2(-axis.y,axis.x)*height;
    float ease=smoothstep(226,277,p.x);
    bent=lerp(kGrip(p),bent,ease);
    return lerp(bent,kBody(p),smoothstep(311,394,p.x));
}
float2 kCape(float2 p,int k) {
    // Waves propagate from the clasp; the split ends have different inertia.
    float longSide=saturate((p.x-579)/461);
    float low=saturate((p.y-216)/380);
    float reach=saturate(longSide+.21*low);
    float t=knightTime()-.87*reach-.36*low;
    float g=.44*sin(2.0943951*t+.53)+.39*sin(1.04719755*t-.26)
            +.31*sin(3.14159265*t+1.3)+.68*kPulse(t,1.45,.49)-.36*kPulse(t,2.72,.59);
    float billow=sin(2.61799388*t-p.x*.017+.009*p.y);
    float flutter=sin(5.23598776*t-.032*p.x+.007*p.y);
    float2 wind=float2(13*g+5.5*billow,-32*g-12*billow+4.9*flutter);
    float loose=k==3?1.13:k==4?.95:k==5?.65:.36;
    float2 delta=wind*loose*reach;
    delta+=float2(-3.6,6.4)*sin(3.14159265*t+.026*p.y+k*.43)*longSide;
    delta*=smoothstep(636,829,p.x)*(1-smoothstep(516,600,p.y));
    delta.x*=1-smoothstep(944,1080,p.x);
    delta.y*=1-.25*smoothstep(970,1080,p.x);
    return lerp(kBody(p),p,smoothstep(692,1011,p.x))+delta;
}
float2 kLeaf(float2 uv,int k,out float4 data) {
    float a=kHash(k+21),b=kHash(k+71),d=kHash(k+171);
    bool nearPlane=k>47;
    float begin=12*a;
    if(k==51 || k==53) begin=.98+.86*d;
    float duration=nearPlane?3.52+2.46*b:5.66+2.91*d;
    float u=frac((knightTime()+12-begin)/12)*(12/duration);
    float spin=6.2831853*(b+u*(.56+1.04*d));
    float x=(nearPlane? -51:107)+kHash(k+11)*(nearPlane?720:790);
    float2 origin=float2(x,51+365*d);
    float2 travel=float2((nearPlane?462:188)*u,121*u-49*sin(4*u)+18*sin(spin));
    travel.x+=36*cos(spin*.65)+18*sin(17*u+d);
    float size=(nearPlane?26.6:15.6)*(.8+.81*b);
    float2 q=(uv-.5)*size;
    q.y*=.17+.83*abs(sin(a*4+14*u));
    q.x+=sin(3.14159265*uv.y)*1.83*sin(spin);
    float opacity=kBand(u,0,.116,.78,1)*(nearPlane?.89:.67);
    float2 center=origin+travel;
    float noFace=kSoft(center-float2(531,118),float2(118,88));
    data=float4(opacity*(1-noFace),k&3,clamp(log2(640/size),3.1,6.3),d);
    return u<1?center+kSpin(q,spin):float2(-5,-5);
}
float2 placeArt(int k,float2 uv,out float4 aux) {
    float2 p=uv*ART;
    aux=0;
    if(k==1) p=float2(199,248)+uv*float2(126,192);
    else if(k>=2 && k<=5) {
        aux.xy=k==2?float2(573,133)+uv*float2(507,467):
               k==3?float2(517,104)+uv*float2(563,247):
               k==4?float2(603,185)+uv*float2(477,311):float2(694,272)+uv*float2(386,328);
        p=kCape(aux.xy,k);
    }
    else if(k==6) {
        aux.xy=float2(214,127)+uv*float2(619,473);
        p=kBody(aux.xy);
    }
    else if(k==7) {
        aux.xy=float2(445,113)+uv*float2(175,124);
        p=kBody(aux.xy);
    }
    else if(k==8) {
        aux.xy=float2(447,0)+uv*float2(172,211);
        p=kHelm(aux.xy);
    }
    else if(k==9 || k==10) {
        float2 eye=k==9?float2(529.9,106.3):float2(572.3,105.8);
        p=kHelm(eye+(uv-.5)*float2(66,46));
    }
    else if(k==11) {
        aux.xy=float2(194,368)+uv*float2(205,194);
        p=kVambrace(aux.xy);
    }
    else if(k==12) {
        aux.xy=float2(58,51)+uv*float2(207,624);
        p=kGrip(aux.xy);
    }
    else if(k>=40) p=kLeaf(uv,k,aux);
    return p;
}

float4 kLandscape(float2 p) {
    float3 c=inkLod(_Summits,p/ART,.78).rgb;
    float haze=kSoft(p-float2(501,172),float2(281,155));
    c*=.95+.06*haze*sin(knightPhase());
    return float4(c,1);
}
float4 kWater(float2 p) {
    float2 st=p/ART;
    float3 old=inkLod(_Summits,st,.77).rgb;
    float a=kStroke(p,float2(287,264),float2(256,321),15,10);
    float b=kStroke(p,float2(263,319),float2(280,383),9,13);
    float pour=kBand(p.y,265,274,387,399)*smoothstep(-9,3,max(a,b));
    float stream=sin(knightPhase()*13-p.y*.26+sin(.27*p.x));
    float3 c=inkLod(_Summits,st+float2(.65*stream,2.3*stream)/ART,.63).rgb;
    float wet=smoothstep(.057,.39,old.g);
    c+=float3(.221,.184,.153)*wet*(.5+.5*stream);
    return float4(c,pour*wet);
}
float4 kCloth(float2 p,int k) {
    float x=p.x,y=p.y;
    float3 c=original(p/ART).rgb;
    float pigment=smoothstep(.002,.033,c.r-2.44*c.g);
    float dark=1-smoothstep(.025,.067,c.g);
    float rust=max(pigment,dark*.93);
    float top=231-87*kRamp(x,528,620)-11*kRamp(x,619,682)+12*kRamp(x,680,718)
          +17*kRamp(x,726,760)+32*kRamp(x,760,792)+7*kRamp(x,792,842)
          -45*kRamp(x,844,935)+7*kRamp(x,960,1029)+27*kRamp(x,1022,1080);
    top+=3.7*sin(x*.059)+2.8*sin(x*.117);
    float second=232+25*kRamp(x,748,891)-12*kRamp(x,890,955)+52*kRamp(x,978,1040);
    second-=8*kRamp(x,1041,1080);
    float bottom=255+12*kRamp(x,618,797)-18*kRamp(x,852,899)
              -32*kRamp(x,905,952)-8*kRamp(x,957,977)+14*kRamp(x,1002,1072);
    bottom+=4*sin(x*.125)+2.5*sin(x*.21);
    float a=0;
    if(k==3) {
        float join=1-smoothstep(755,858,x);
        float shape=min(y-top,bottom+59*join-y);
        a=smoothstep(-5,2,shape)*lerp(rust,1,smoothstep(2,15,shape));
        a*=smoothstep(519,536,x);
    } else if(k==4) {
        float tip=272+61*kRamp(x,720,869)+102*kRamp(x,859,998)+30*kRamp(x,998,1076);
        tip+=8*sin(x*.064)+11*sin(x*.025);
        float shape=min(y-second,tip-y);
        a=smoothstep(-5,1,shape)*lerp(rust,1,smoothstep(0,19,shape));
        a*=smoothstep(610,684,x);
    } else if(k==5) {
        float cut=269+55*kRamp(x,668,827)+66*kRamp(x,830,932);
        float under=609-102*kRamp(x,938,1061);
        float shape=min(y-cut,under-y);
        a=smoothstep(-8,4,shape)*smoothstep(721,782,x);
        a*=lerp(rust,1,smoothstep(1,23,shape));
    } else {
        float cut=224+116*kRamp(x,765,988)+60*kRamp(x,989,1080);
        float edge=min(y-cut,609-y);
        a=smoothstep(-7,3,edge)*smoothstep(622,706,x);
        a*=1-smoothstep(1019,1076,x);
        c*=.69;
    }
    float fade=kBand(x,514,548,1055,1080);
    // The pauldron and vambrace belong to the harness, not the flapping fabric.
    float armour=741+33*kRamp(y,252,319)-13*kRamp(y,317,369)
                +48*kRamp(y,364,423)-19*kRamp(y,431,491)+11*kRamp(y,487,588);
    float fastener=229+11*kRamp(x,596,645)+15*kRamp(x,686,734);
    float occlusion=(1-smoothstep(armour-13,armour+5,x))*smoothstep(fastener-8,fastener+11,y);
    a*=1-occlusion;
    a*=1-kSoft(p-float2(581,226),float2(17,15));
    float shade=kSoft(p-float2(674,290),float2(138,76));
    float ripple=.13*sin(.031*x-.015*y-4*knightPhase())+.091*cos(.021*x+.013*y-3*knightPhase());
    c*=1+smoothstep(621,914,x)*ripple;
    c*=1-.21*shade;
    return float4(c,a*fade);
}
float4 kChest(float2 p) {
    float x=p.x,y=p.y;
    float3 c=original(p/ART).rgb;
    float left=493-45*kRamp(y,163,186)-41*kRamp(y,184,215)-53*kRamp(y,218,240)
            -29*kRamp(y,240,283)-25*kRamp(y,281,328)
            +2*kRamp(y,326,373)-23*kRamp(y,375,421)
            +59*kRamp(y,409,474)-15*kRamp(y,475,548);
    float right=584+81*kRamp(y,127,166)+89*kRamp(y,164,254)+23*kRamp(y,251,310)
              -17*kRamp(y,310,371)+52*kRamp(y,366,429)-20*kRamp(y,431,484)+6*kRamp(y,492,599);
    float top=187-26*kRamp(x,446,498)-9*kRamp(x,540,631)+44*kRamp(x,657,782);
    float front=min(min(x-left,right-x),y-top);
    float fold=smoothstep(.013,.054,c.r-2.3*c.g);
    float stone=1-smoothstep(.066,.193,c.g);
    float trim=smoothstep(.05,.203,c.g-c.b*2);
    float fabric=max(fold,max(stone,trim));
    float a=smoothstep(-6,2,front)*lerp(fabric,1,smoothstep(1,12,front));
    float tail=kBand(x,218,237,352,390)*smoothstep(554-.84*(x-225),575-.54*(x-225),y);
    tail*=max(fold,stone);
    a=max(a,tail);
    float2 maskShadow=kHelm(float2(513,189));
    float3 faceShade=kSoft(kBody(p)-maskShadow,float2(63,28))*float3(.32,.32,.29);
    c*=1-faceShade;
    float glintStrength=kPulse(knightTime(),1.59,.264)+.19*kPulse(knightTime(),3.94,.43);
    float gold=smoothstep(.051,.604,c.r)*smoothstep(.016,.09,c.r-c.g);
    float disc=kSoft(p-float2(405,252),float2(24,23));
    float ridge=kSoft(p-float2(414,306),float2(76,77));
    c+=glintStrength*gold*float3(.78,.327,.052)*(.48*ridge+.71*disc);
    return float4(c,a);
}
float4 kGorget(float2 p) {
    float3 c=original(p/ART).rgb;
    float a=kStroke(p,float2(513,160),float2(519,198),36,43);
    float cut=213-.27*(p.x-482);
    float shape=min(a,cut-p.y);
    float2 visor=kHelm(float2(512,169));
    float shade=kSoft(p-visor,float2(81,34));
    return float4(c*(.43-.21*shade),smoothstep(-2,2,shape));
}
float4 kMask(float2 p) {
    float x=p.x,y=p.y;
    float left=529-43*kRamp(y,12,46)-22*kRamp(y,45,75)+4*kRamp(y,79,114)
              +5*kRamp(y,128,143)-10*kRamp(y,145,164);
    float right=530+46*kRamp(y,12,41)+17*kRamp(y,43,62)+5*kRamp(y,61,108)
               -4*kRamp(y,109,126)+9*kRamp(y,127,154);
    float base=164+31*kRamp(x,467,548)-44*kRamp(x,552,608);
    float shape=min(min(x-left,right-x),min(y-11.8,base-y));
    shape=min(shape,y-(10.7+abs(x-530)*.66));
    float a=smoothstep(-1.4,1.1,shape);
    float3 c=original(p/ART).rgb;
    float2 q=kSpin(p-float2(488,94),-.09);
    float roll=kPulse(knightTime(),1.72,.434)*kGauss((q.x-62*(knightTime()-1.72))/19);
    c+=float3(.62,.273,.062)*roll*smoothstep(.051,.51,c.r);
    return float4(c,a);
}
float4 kEyes(float2 uv,bool left) {
    float2 d=kSpin((uv-.5)*float2(66,46),left?-.165:.4);
    float slit=kSoft(d,float2(4.15,1.56));
    float glint=kSoft(d,float2(13,4.93));
    float t=knightTime()-(left?0:.037);
    float heat=.108+.08*kBreath(t+.47)+.44*kPulse(t,.86,.294)+.611*kBrace(t+.25);
    return float4(1.84,.249+.34*slit,.006+.082*slit,saturate((.529*glint+.76*slit)*heat));
}

float4 kArmPaint(float2 p) {
    float x=p.x,y=p.y;
    float3 c=original(p/ART).rgb;
    float upper=418+6*kRamp(x,237,275)-30*kRamp(x,278,305)-18*kRamp(x,310,368);
    float lower=482+31*kRamp(x,226,258)+20*kRamp(x,250,282)
                +5*kRamp(x,280,314)-35*kRamp(x,317,365);
    float shape=min(min(y-upper,lower-y),x-210);
    float edge=1-smoothstep(.104,.269,c.g);
    float a=smoothstep(-4,1,shape)*lerp(edge,1,smoothstep(1,7,shape));
    a*=1-smoothstep(342,391,x);
    float band=kSoft(p-float2(261,435),float2(41,26));
    c+=float3(.31,.14,.036)*band*kPulse(knightTime(),1.72,.4)*smoothstep(.12,.33,c.r);
    return float4(c,a);
}
float kOuterCurve(float y) {
    float h=y<200?138.1:151.2;
    float d=(y-200)/h;
    return 222.9-148.65*sqrt(saturate(1-d*d));
}
float4 kIron(float2 p) {
    float x=p.x,y=p.y;
    float2 st=p;
    if(y>557) {
        st.y=557-(y-557)*.74;
        st.x+=(y-st.y)*.009;
    }
    float3 c=original(st/ART).rgb;
    // The outside of the crescent and both inside curves meet at their actual points.
    float spine=kOuterCurve(y);
    float d=(y-111)/49.1;
    float throat=222.9-47.81*sqrt(saturate(1-d*d));
    float q=(y-254)/83.6;
    float inside=y<248?175.3-60.72*sqrt(saturate(1-q*q)):114.6+.00247*(y-248)*(y-248);
    float cut=y<143?throat:y<171?208:inside;
    cut+=25*kRamp(y,132,147)*(1-kRamp(y,166,173));
    float metal=min(min(x-spine,cut-x),min(y-62.5,309.8-y));
    if(y<84) metal=min(metal,218-x);
    float shaft=217.8-11.5*kRamp(y,158,350)-2.72*kRamp(y,350,560);
    float stave=min(y-168,18.46-abs(x-shaft));
    float ferrule=kStroke(p,float2(220,143),float2(217,224),25,24);
    float crown=125.7+.0168*(x-220)*(x-220);
    ferrule=min(ferrule,min(y-crown,234.5-y));
    float rings=2.42*kGauss((y-137)/4.9)+2.67*kGauss((y-183)/4.2)+2.41*kGauss((y-224)/5);
    ferrule=min(ferrule+1.3,22.63+rings-abs(x-(220-.053*(y-141))));
    float glove=kStroke(p,float2(196,382),float2(199,433),42,40);
    glove=max(glove,kStroke(p,float2(182,377),float2(221,381),27,28));
    glove=max(glove,kStroke(p,float2(170,409),float2(213,435),20,33));
    glove=max(glove,kStroke(p,float2(223,401),float2(227,439),20,23));
    glove=min(glove,y-349);
    float thickness=max(max(stave,ferrule),max(metal,glove));
    float a=smoothstep(-1.18,.83,thickness);
    float t=knightTime();
    float aim=kGripAngle(t);
    float transition=kPulse(t,1.447,.34)+.51*kPulse(t,4.06,.49);
    float centre=183-638*(aim-.074);
    float glint=kGauss((y-centre+.52*(x-104))/24.1);
    float bevel=kBand(x-spine,-1,1.6,8.2,27.3);
    float steel=smoothstep(-4,2,metal);
    float light=transition*glint*steel*bevel;
    float tooth=smoothstep(.245,.861,c.r)*kSoft(p-float2(101,130),float2(30,46));
    c*=1-.32*tooth*(1-saturate(glint*transition));
    c*=1+(.23*kRaise(t)-.19)*bevel*steel;
    c+=float3(1.24,.903,.598)*light;
    float micro=kGauss((x-spine-3.7)/1.45);
    c+=float3(.917,.63,.232)*glint*micro*transition*steel;
    float trim=smoothstep(.08,.48,c.r);
    float stripe=kGauss((x-shaft-14+154*aim)/9);
    c+=float3(.58,.246,.064)*stripe*trim*transition*smoothstep(157,236,y);
    return float4(c,a);
}
float4 paintArt(Layer f) {
    int k=f.part;
    float4 result=0;
    if(k==0) result=kLandscape(f.at);
    else if(k==1) result=kWater(f.at);
    else if(k>=2 && k<=5) result=kCloth(f.aux.xy,k);
    else if(k==6) result=kChest(f.aux.xy);
    else if(k==7) result=kGorget(f.aux.xy);
    else if(k==8) result=kMask(f.aux.xy);
    else if(k==9 || k==10) result=kEyes(f.uv,k==9);
    else if(k==11) result=kArmPaint(f.aux.xy);
    else if(k==12) result=kIron(f.aux.xy);
    else if(k==15) {
        float3 c=original(f.uv).rgb;
        float rim=min(min(f.at.x,1080-f.at.x),min(f.at.y,600-f.at.y));
        float pigment=1-smoothstep(.008,.046,c.r);
        result=float4(c,(1-smoothstep(3,24,rim))*pigment);
    }
    else if(k>=40) {
        float2 grid=float2(fmod(f.aux.y,2),floor(.5*f.aux.y));
        float2 st=(grid+.028+.944*f.uv)*.5;
        float4 leaf=inkLod(_Maple,st,f.aux.z-.47);
        result=float4(leaf.rgb*float3(1.49,1.03,.84),f.aux.x*saturate(leaf.a*1.21));
    }
    return result;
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
