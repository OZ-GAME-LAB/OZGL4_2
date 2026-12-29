Shader "Hidden/GameLab/Illustration/Shop" {
  Properties {
     _Source ("Source", 2D) = "white" {}
     _Seconds ("Time", Float) = 0
     _Period ("Period", Float) = 12
     _Tile ("Source UV", Vector) = (0,0,1,1)
     
 _Stall ("_Stall", 2D) = "white" {}
 _Keeper ("_Keeper", 2D) = "white" {}
 _Moth ("_Moth", 2D) = "white" {}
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
    sampler2D _Stall;
sampler2D _Keeper;
sampler2D _Moth;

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

    // Merchant cart. The merchant rests on his palm and both elbows. A moth
// lifts off the lamp and returns to its brass shoulder. The draught reaches
// lamp, awning, herbs and tassels in that order. Warmth is local to the lamp.
// The generated empty stall only fills the footprints beneath moving objects.
static const float2 lampPivot=float2(267,56);
float2 shopRoll(float2 p,float a) {
    float c=cos(a),s=sin(a);
    return float2(c*p.x-s*p.y,s*p.x+c*p.y);
}
float shopOval(float2 p,float2 center,float2 r) {
    float2 q=(p-center)/r;
    return saturate(1-dot(q,q));
}
float shopRise(float a,float b,float c,float d,float t) {
    return smoothstep(a,b,t)*(1-smoothstep(c,d,t));
}
float shopShelf(float2 p,float4 box,float soft) {
    float2 v=min(p-box.xy,box.zw-p);
    return smoothstep(-soft,soft,min(v.x,v.y));
}
float shopGust(float t) {
    float a=abs(frac((t-1.72)/12+.5)-.5)*12;
    float b=abs(frac((t-7.13)/12+.5)-.5)*12;
    return 1-smoothstep(0,1.47,a)+.78*(1-smoothstep(0,1.13,b));
}
float shopWind(float t) {
    return .22*sin(1.57079633*t+.73)+.12*sin(2.61799388*t)+.93*shopGust(t);
}
float lampYaw() {
    return -.055*shopGust(tm-.18)+(.034+.076*shopGust(tm-.86))*sin(turn*7+.4)
          +.013*sin(turn*4);
}
float2 lampFlame() {
    return lampPivot+shopRoll(float2(-2,111),lampYaw());
}
float lampHeat() {
    return .77+.21*shopGust(tm-.2)+.078*sin(turn*11+.65*sin(turn*4))
          +.062*sin(turn*21+.38)+.035*sin(turn*33-.56);
}
float3 lampWash(float3 rgb,float2 p) {
    float2 v=p-lampFlame();
    float w=shopOval(v,0,float2(242,188));
    float warm=(.55+lampHeat())*w*w;
    float3 lightF=rgb*(1+warm*float3(.56,.25,.057));
    return lightF+float3(.042,.014,.0019)*warm;
}
float keeperFocus() {
    return shopRise(1.94,3.19,4.41,5.38,tm)+.58*shopRise(6.89,7.4,7.9,8.8,tm);
}
float keeperSmile() {
    return shopRise(3.12,3.97,5.74,7.65,tm);
}
float keeperBlink() {
    float a=shopRise(.57,.665,.702,.88,tm);
    float b=shopRise(4.67,4.79,4.98,5.22,tm);
    float c=shopRise(8.42,8.54,8.61,8.81,tm);
    float d=shopRise(10.92,11.06,11.12,11.36,tm);
    return a+b+c+d;
}
float2 keeperVertex(float2 uv,out float4 aux) {
    float2 q=float2(218,0)+uv*float2(1100,990);
    float2 p=float2(537,130)+(q-float2(764,0))*float2(.219,.218);
    float look=keeperFocus(), smile=keeperSmile();
    float closeEye=keeperBlink();
    float breath=sin(turn*3-.55)+.25*sin(turn*6+1.65);
    float nod=shopRise(4.41,4.95,5.04,5.65,tm)+.48*shopRise(10.25,11.04,11.2,11.94,tm);
    // Skull turns around the point where the cheek rests on the palm.
    float hand=shopOval(q,float2(970,365),float2(143,164));
    float face=(1-smoothstep(372,507,q.y))*smoothstep(560,677,q.x);
    face*=1-smoothstep(.23,.49,hand);
    float angle=.019*breath-.084*nod-.043*look+.065*smile;
    float2 neck=float2(573.7,200.2);
    float2 delta=(shopRoll(p-neck,angle)-(p-neck))*face;
    float shoulder=shopOval(q,float2(535,501),float2(336,323));
    float chest=shopOval(q,float2(749,540),float2(272,234));
    delta+=float2(-1.47,-2.26)*breath*shoulder+float2(-.83,-1.05)*breath*chest;
    float beard=shopOval(q,float2(753,387),float2(142,123));
    delta+=beard*float2(1.3*shopWind(tm-.45)+.65*sin(turn*4),-1.22*smile);
    delta.y-=shopOval(q,float2(730,315),float2(92,42))*2.24*smile;
    float brows=shopOval(q,float2(824,182),float2(148,49));
    delta.y+=brows*(.88*closeEye-1.37*look);
    aux=float4(q,look,closeEye);
    return p+delta;
}
float awningBeam(float x) {
    return min(88,13+(x-350)*.143);
}
float2 shopCloth(int k,float2 uv,out float4 aux) {
    float2 p=0,shift=0;
    float fold=0;
    if(k==4) {
        p=float2(327,0)+uv*float2(714,195);
        float w=saturate((p.y-awningBeam(p.x)+6)*.0135);
        float t=tm-(p.x-355)*.0011-w*.28;
        float gust=shopWind(t);
        float ripple=sin(2.61799388*t-p.x*.039);
        shift=float2(12.3*gust+2.9*ripple,-6*gust+2.3*sin(t*3.14159265-p.x*.032))*w*w;
        fold=(.14*ripple-.081*gust)*w;
    } else if(k<4) {
        float2 pin=(k==2)?float2(698,159):float2(741,165);
        float n=k-2;
        p=(k==2)?float2(660,148)+uv*float2(75,145):float2(713,147)+uv*float2(65,162);
        float depth=saturate((p.y-pin.y)/128);
        float t=tm-.32-n*.16-depth*.18;
        float a=-.112*shopWind(t)+(.032+.045*shopGust(t-.54))*sin(t*(3.14159265+n*.523598775)+n*1.8);
        shift=shopRoll(p-pin,a)-(p-pin);
        shift.x+=1.6*depth*sin(turn*8+n+p.y*.07);
        fold=-a*.56;
    } else {
        p=(k==5)?float2(398,345)+uv*float2(174,197):float2(536,343)+uv*float2(156,233);
        float n=k-5;
        float h=saturate((p.y-398)/(112+31*n));
        float t=tm-.47-n*.27-h*.43;
        float draught=shopWind(t);
        float fringe=smoothstep(456+45*n,503+31*n,p.y);
        float ripple=sin(turn*5-p.y*.041-p.x*.061);
        shift=float2(6.7*draught+2.24*ripple,-1.52*draught+1.6*sin(turn*4-p.x*.035))*h*h;
        shift.x+=fringe*(6*draught+.92*sin(turn*7-p.x*.2));
        fold=(.088*ripple+.053*draught)*h;
    }
    aux=float4(p,fold,0);
    return p+shift;
}

float2 mothRoute(float2 a,float2 b,float2 c,float2 d,float u) {
    float v=1-u;
    return v*v*v*a+3*u*v*v*b+3*u*u*v*c+u*u*u*d;
}
float2 lampMoth(float2 uv,out float4 aux) {
    float2 rest=lampPivot+shopRoll(float2(-32,48),lampYaw());
    float2 p=rest;
    float launch=shopRise(.41,1,7.45,8.8,tm);
    if(tm>.42 && tm<1.92) {
        p=mothRoute(rest,float2(166,43),float2(153,180),float2(229,204),(tm-.42)/1.5);
    } else if(tm>=1.92 && tm<3.42) {
        p=mothRoute(float2(229,204),float2(305,228),float2(326,91),float2(397,134),(tm-1.92)/1.5);
    } else if(tm>=3.42 && tm<4.95) {
        p=mothRoute(float2(397,134),float2(467,176),float2(368,210),float2(348,139),(tm-3.42)/1.53);
    } else if(tm>=4.95 && tm<6.55) {
        p=mothRoute(float2(348,139),float2(329,73),float2(236,89),float2(246,157),(tm-4.95)/1.60);
    } else if(tm>=6.55 && tm<8.56) {
        p=mothRoute(float2(246,157),float2(254,222),float2(146,111),rest,(tm-6.55)/2.01);
    }
    p+=launch*float2(5.3*sin(turn*12+.79),6.1*cos(turn*16)+2.9*sin(turn*24));
    float wiggle=shopRise(10.29,10.52,10.67,11.0,tm);
    float flap=sin(turn*68+.73*sin(turn*9)+.56*sin(turn*5));
    float lifted=.5+.5*flap;
    float f=lerp(.27,.26+.74*lifted,launch+.42*wiggle);
    float2 q=(uv-.5)*float2(42,21.5);
    float wing=smoothstep(.05,.44,abs(uv.x-.5));
    q.x*=lerp(1,f,smoothstep(.025,.26,abs(uv.x-.5)));
    q.y+=wing*(1-f)*6;
    float tilt=lerp(-.7,.89*sin(turn*2-1.31)+.35*cos(turn*5+.2),launch);
    float light0=shopOval(p,lampFlame(),float2(95,109));
    aux=float4(f,launch,light0,0);
    return p+shopRoll(q,tilt);
}
float2 placeArt(int k,float2 uv,out float4 aux) {
    float2 p=0;
    aux=0;
    if(k==0) p=uv*ART;
    else if(k==1) p=keeperVertex(uv,aux);
    else if(k<=6) p=shopCloth(k,uv,aux);
    else if(k==7) {
        float2 rest=float2(206,49)+uv*float2(119,196);
        p=lampPivot+shopRoll(rest-lampPivot,lampYaw());
        aux=float4(rest,lampHeat(),0);
    }
    else if(k==8) p=float2(305,214)+uv*float2(154,166);
    else if(k==9) p=lampMoth(uv,aux);
    else {
        float n=k-10;
        float v=frac(cycle*(1+floor(frac(n*.458)*3))+n*.7548);
        float2 q=float2(165+195*frac(n*.636)+29*v,278-208*v);
        q+=float2(17*sin(n*5.1+turn*2),13*cos(turn*3+n));
        p=q+(uv-.5)*float2(4.5,4.5);
        aux.x=shopRise(.03,.28,.66,.99,v)*shopOval(p,lampFlame(),float2(146,146))*(.4+.26*sin(turn*4+n));
    }
    return p;
}

float3 shopGround(float2 p) {
    float3 art=original(p/ART).rgb;
    float3 empty=inkLod(_Stall,p/ART,1.17).rgb;
    // The rack and wheel come from the real tile. The shadowy cavity behind
    // the moving figure and the wood beneath the lantern come from the plate.
    float lampBlank=shopShelf(p,float4(205,69,321,243),7);
    float bare=shopShelf(p,float4(443,87,662,333),8);
    bare=max(bare,shopShelf(p,float4(426,218,475,328),5));
    float bareHerbs=shopShelf(p,float4(660,126,778,301),5);
    float bareHem=shopShelf(p,float4(361,18,1005,170),5);
    bareHem*=1-smoothstep(awningBeam(p.x)+64,awningBeam(p.x)+94,p.y);
    bareHem*=1-smoothstep(902+1.39*p.y,916+1.39*p.y,p.x);
    float bareTapestry=shopShelf(p,float4(446,364,685,564),5);
    float mask0=max(max(lampBlank,bare),max(bareHem,max(bareTapestry,bareHerbs)));
    float3 base0=lerp(art,empty*float3(.97,.94,.96),mask0);
    // Return the full depth of the wooden rest, covering the old cuffs and
    // tassel before the new elbows settle over its polished front lip.
    if(p.x>=426 && p.x<658 && p.y>320 && p.y<383) {
        float shelfRight=lerp(651,616,smoothstep(328,344,p.y));
        float shelfLeft=lerp(429,447,smoothstep(336,354,p.y));
        float ledge=shopRise(shelfLeft-2,shelfLeft+3,shelfRight-3,shelfRight+3,p.x)
                   *shopRise(323,329,369,379,p.y);
        float2 woodAt=float2(444+.702*(p.x-429),377+.89*(p.y-329));
        float3 wood=inkLod(_Stall,woodAt/ART,.83).rgb;
        float3 darkWood=wood*float3(.74,.67,.62);
        base0=lerp(base0,darkWood,ledge);
    }
    float shade=.69*shopOval(p,float2(536,336),float2(112,15));
    shade+=.79*shopOval(p,float2(477,337),float2(56,7));
    shade+=.80*shopOval(p,float2(605,336),float2(48,8));
    shade+=.48*shopOval(p,float2(536,332),float2(53,5));
    float carpet=shopOval(p,float2(567+8*shopWind(tm-1),492),float2(151,97));
    base0*=max(.09,1-.72*shade-.53*carpet);
    return lampWash(base0,p);
}

// Coordinates inside the original, not the display, keep the eyelids on
// their respective eye axes while the merchant's head tilts.
float3 shopEye(float2 texel,float3 pigment,float2 eye,float blink,float watch) {
    float2 q=shopRoll(texel-eye,-.289);
    float mask0=shopOval(q,0,float2(37,18));
    float lid=5.3-q.x*q.x*.0068;
    float3 recolor=pigment;
    if(mask0>0) {
        float2 shift=shopRoll(float2(-9*watch,-3*watch),.289);
        float3 moved=inkLod(_Keeper,(texel+shift)/float2(1536,1024),2.19).rgb;
        float3 skin=inkLod(_Keeper,(eye+float2(q.x*.47,28+q.y*.18))/float2(1536,1024),3.08).rgb;
        skin*=float3(.63,.71,.76)*(.9+.18*saturate((6-q.y)*.1));
        float lidLine=1-smoothstep(2.45,5.38,abs(q.y-lid));
        skin=lerp(skin,float3(.036,.010,.003),lidLine);
        recolor=lerp(pigment,moved,smoothstep(0,.41,mask0));
        recolor=lerp(recolor,skin,smoothstep(.024,.36,mask0)*blink);
    }
    return recolor;
}
float4 keeperArt(Layer f) {
    float2 q=f.aux.xy;
    float4 col=inkLod(_Keeper,q/float2(1536,1024),2.43);
    col.rgb=shopEye(q,col.rgb,float2(773,209),f.aux.w,f.aux.z);
    col.rgb=shopEye(q,col.rgb,float2(878,236),f.aux.w,f.aux.z);
    float light0=lampHeat()+.016*(lampFlame().x-265);
    float skin=shopOval(q,float2(783,238),float2(220,260));
    col.rgb*=float3(.73,.74,.782)*(1+skin*(light0-.8)*float3(.34,.24,.17));
    col.a=smoothstep(.12,.89,col.a);
    return col;
}

float shopLampEdge(float2 p) {
    float r=3.25;
    r=lerp(r,11,smoothstep(72,79,p.y));
    r=lerp(r,17,smoothstep(78,81,p.y));
    r=lerp(r,13,smoothstep(87,90,p.y));
    r+=clamp(p.y-90,0,29)*1.20;
    r+=4.8*shopRise(115,119,123,127,p.y);
    r-=9*shopRise(122,135,146,161,p.y);
    r-=9*smoothstep(170,203,p.y);
    r+=4.5*shopRise(204,209,215,218,p.y);
    r*=1-.80*smoothstep(216,233,p.y);
    float x=abs(p.x-266+.006*(p.y-62));
    return (1-smoothstep(r-1.8,r+.3,x))*shopRise(53,56,228,234,p.y);
}
float4 shopLamp(Layer f) {
    float2 q=f.aux.xy;
    float3 rgb=original(q/ART).rgb;
    float shine=shopOval(q,float2(265,170),float2(47,59));
    float2 flame=float2(264+4*sin(turn*12)+2.5*sin(turn*23),170+4*sin(turn*17));
    float core=shopOval(q,flame,float2(15,25));
    float power=f.aux.z;
    rgb*=1+(power-.70)*float3(1.44,1.35,.84)*shine;
    rgb+=float3(.85,.59,.21)*power*core*core;
    return float4(rgb,shopLampEdge(q));
}
float4 shopGlass(float2 p) {
    float3 art=original(p/ART).rgb;
    float gleam=shopOval(p,float2(337,283),float2(21,51));
    gleam+=shopOval(p,float2(371,290),float2(17,73));
    gleam+=shopOval(p,float2(406,306),float2(21,66));
    float x=p.x+3.7*lampYaw()*10;
    float v=pow(saturate(.5+.5*cos(x*.341+p.y*.017)),6);
    float power=gleam*v*lampHeat()*smoothstep(.14,.53,art.r);
    return float4(float3(1.5,.81,.28),saturate(power)*.66);
}
float4 shopHerb(Layer f) {
    float2 q=f.aux.xy;
    float3 col=original(q/ART).rgb;
    float t=(f.part==2)?0:1;
    float u=saturate((q.y-162)/128);
    float r=lerp(9,31,smoothstep(0,.28,u))*(1-.55*smoothstep(.65,1,u));
    float xMid=lerp(697,739,t);
    float a=1-smoothstep(r-2,r+1,abs(q.x-xMid));
    a*=smoothstep(.025,.108,col.r);
    a*=shopRise(156,164,277+21*t,283+21*t,q.y);
    return float4(col*(1+f.aux.z),a);
}
float4 shopAwning(Layer f) {
    float2 q=f.aux.xy;
    float3 cloth=original(q/ART).rgb;
    float edge0=min(170,91+.148*(q.x-379));
    edge0+=8*smoothstep(620,665,q.x);
    edge0-=10*shopRise(810,839,867,901,q.x);
    float a=smoothstep(341+1.27*min(21,q.y),344+1.27*min(21,q.y),q.x);
    a*=1-smoothstep(1028,1032,q.x);
    a*=1-smoothstep(914+q.y*1.37,918+q.y*1.37,q.x);
    float keyed=smoothstep(.038,.097,cloth.r);
    a*=lerp(1,keyed,smoothstep(edge0-23,edge0-9,q.y));
    a*=1-smoothstep(edge0+5,edge0+11,q.y);
    return float4(cloth*(1+f.aux.z),a);
}
float4 shopBlanket(Layer f) {
    float2 q=f.aux.xy;
    float3 cloth=original(q/ART).rgb;
    float x=q.x, y=q.y;
    float a=0;
    if(f.part==5){
        float left=446+4*smoothstep(377,386,y);
        float right=552+.052*(y-375);
        float top0=363+8*(1-shopOval(q,float2(498,370),float2(54,31)))+2*cos(x*.151);
        float bottom=497+34*smoothstep(476,509,x)-20*smoothstep(515,557,x);
        a=shopRise(left-2,left+1,right-1,right+1,x)*shopRise(top0-1,top0+2,bottom,bottom+5,y);
        a*=lerp(1,smoothstep(.07,.28,cloth.r),smoothstep(453,472,y));
    } else {
        float left=551+16*smoothstep(377,392,y);
        float right=674+.031*(y-381);
        float top0=370+5*cos(.09*x)+6*smoothstep(634,678,x);
        float bottom=542+17*smoothstep(571,667,x);
        a=shopRise(left-2,left+2,right-1,right+1,x)*shopRise(top0-1,top0+3,bottom,bottom+5,y);
        a*=lerp(1,smoothstep(.045,.169,cloth.r),smoothstep(497,516,y));
    }
    return float4(cloth*(1+f.aux.z),a);
}
float4 paintArt(Layer f) {
    int k=f.part;
    float4 result=0;
    if(k==0) result=float4(shopGround(f.at),1);
    else if(k==1) result=keeperArt(f);
    else if(k<=3) result=shopHerb(f);
    else if(k==4) result=shopAwning(f);
    else if(k<=6) result=shopBlanket(f);
    else if(k==7) result=shopLamp(f);
    else if(k==8) result=shopGlass(f.at);
    else if(k==9){
        result=inkLod(_Moth,f.uv,5.19);
        result.rgb*=float3(1.03,.93,.82)*(.71+.41*f.aux.x+.31*f.aux.z);
        result.a=smoothstep(.11,.75,result.a);
    }
    else {
        float2 off=(f.uv-.5)*2;
        float fade=saturate(1-dot(off,off));
        result=float4(1.25,.83,.36,fade*fade*f.aux.x);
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
