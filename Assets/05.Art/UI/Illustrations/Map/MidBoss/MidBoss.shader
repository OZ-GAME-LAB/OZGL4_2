Shader "Hidden/GameLab/Illustration/MidBoss" {
  Properties {
     _Source ("Source", 2D) = "white" {}
     _Seconds ("Time", Float) = 0
     _Period ("Period", Float) = 12
     _Tile ("Source UV", Vector) = (0,0,1,1)
     
 _Forest ("_Forest", 2D) = "white" {}
 _Litter ("_Litter", 2D) = "white" {}
 _Powder ("_Powder", 2D) = "white" {}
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
    sampler2D _Forest;
sampler2D _Litter;
sampler2D _Powder;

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

    float oakTime(){ return frac(cycle)*_Period; }
float oakPhase(){ return frac(cycle)*6.28318530718; }
// MidBoss. Coordinates are in the same 1080 x 600 plate as the map entry.
// The first fingertip lands at 2.23 s. Body weight, boughs, dust and cloth follow.
float oakGauss(float x) { return exp2(-1.442695*x*x); }
float oakBell(float t,float when,float width) {return oakGauss((t-when)/width);}
float oakSoft(float2 d,float2 size) {d/=size;return exp2(-1.442695*dot(d,d));}
float oakBand(float x,float a,float b,float c,float d) {
    return smoothstep(a,b,x)*(1-smoothstep(c,d,x));
}
float oakLinear(float x,float a,float b) {return saturate((x-a)/(b-a));}
float2 oakRot(float2 offset,float a) {
    float sn,cs; sincos(a,sn,cs);
    return float2(cs*offset.x-sn*offset.y,sn*offset.x+cs*offset.y);
}
float oakHash(float n) {
    float q=frac(.1031*n); q*=q+33.33; q*=q+q; return frac(q);
}
float oakTwig(float2 p,float2 a,float2 b,float w1,float w2) {
    float2 axis=b-a;
    float f=saturate(dot(p-a,axis)/dot(axis,axis));
    return lerp(w1,w2,f)-length(p-lerp(a,b,f));
}
float oakPulse(float t) {
    return .65*sin(t*1.04719755-.59)+.27*sin(t*2.0943951+.33)+.21*sin(t*1.57079633-2.46);
}
float oakLift(float t) {
    float q=oakLinear(t,1.65,2.23);
    return smoothstep(.41,1.61,t)*(1-q*q);
}
float oakSettle(float t) {
    float dt=max(0,t-2.23);
    return sin(11.2*dt)*exp(-3.5*dt);
}
float oakPush(float t) {return oakBand(t,1.92,2.47,3.07,5.48)+.38*oakBell(t,7.61,1.02);}
float2 oakTrunk(float2 p,float t) {
    float base=oakPulse(t),heave=oakLift(t),weight=oakPush(t);
    float reach=1-smoothstep(247,497,p.y);
    float a=-.025*base+.026*heave-.04*weight;
    float2 hips=float2(568,353);
    float2 drive=float2(6.5*base+4*heave-8*weight,-4.8*base-13*heave+17*weight+15*oakSettle(t));
    return lerp(p,hips+oakRot(p-hips,a)+drive,reach);
}
float2 oakFace(float2 p,float t) {
    const float2 joint=float2(626,186);
    float look=oakBell(t,5.95,.91)-.8*oakBell(t,8.68,.69);
    float nod=oakPush(t-.13)+.62*oakSettle(t-.14);
    float pitch=.047*oakLift(t-.11)-.069*nod+.032*look;
    float2 q=oakTrunk(joint+oakRot(p-joint,pitch),t);
    q+=float2(-6*nod+6*look,10*nod-3*oakLift(t));
    return lerp(p,q,smoothstep(-13,68,p.y));
}
float2 oakBough(float2 p,bool left) {
    float2 root=left?float2(457,112):float2(745,110);
    float tip=saturate(length(p-root)/(left?363:293));
    float t=oakTime()-tip*.34-.075;
    float kick=oakSettle(t)+.31*oakSettle(t-.19);
    float sway=.7*oakPulse(t)+.53*sin(2.61799388*t+p.x*.013);
    float2 q=left?oakTrunk(root,t):oakFace(root,t);
    float2 limb=oakRot(p-root,(left?-1:1)*(.016*sway+.045*kick-.021*oakLift(t)));
    q+=limb+float2(sway*6,4.7*sway+8.1*kick)*tip;
    float lock=smoothstep(0,76,p.y)*smoothstep(69,241,min(p.x,1080-p.x));
    return lerp(p,q,lock);
}
float2 oakRearArm(float2 p) {
    const float2 pivot=float2(742,142);
    float t=oakTime()-.11;
    float force=oakPush(t);
    float roll=.037*oakPulse(t)+.081*oakLift(t)-.047*force;
    float2 shoulder=oakTrunk(pivot,t);
    float2 q=shoulder+oakRot(p-pivot,roll);
    float follow=oakSettle(t-.079)*oakSoft(p-float2(850,282),float2(81,86));
    q+=float2(8,7)*follow;
    return lerp(q,p,smoothstep(278,458,p.y));
}
float2 oakHand(float2 p) {
    const float2 root=float2(494,150),elbow=float2(289,241);
    float t=oakTime();
    float h=oakLift(t),shock=oakSettle(t);
    float reach=smoothstep(186,298,p.y);
    float2 shoulder=oakTrunk(root,t);
    float roll=.131*h-.029*oakPush(t)+.017*oakPulse(t);
    float2 elbowAt=shoulder+oakRot(elbow-root,roll);
    float2 arm=shoulder+oakRot(p-root,roll);
    float wrist=-.109*h+.021*oakPush(t)-.012*oakPulse(t);
    float2 palm=elbowAt+oakRot(p-elbow,wrist);
    palm+=float2(-2,-17)*h*reach;
    float2 travel=lerp(arm,palm,reach);
    float tips=smoothstep(345,529,p.y);
    float splay=h*(p.x-360)*.095;
    float load=saturate(oakPush(t)+.64*shock);
    // Fingers curl up during the lift, then plant in order from left to right.
    float digit=oakLinear(p.x,217,504);
    float delay=.057*digit;
    float knuckle=oakLift(t-delay);
    float2 lock=float2(splay+13*knuckle+(p.x-368)*.023*load,
                       -(46+28*digit)*knuckle+2.8*load);
    float2 hit=lerp(travel,p+lock,tips);
    hit.x+=tips*knuckle*(sin(p.x*.043+.3)*5.3+2*cos(.03*p.x));
    float bind=smoothstep(419,541,p.x)*(1-smoothstep(194,322,p.y));
    return lerp(hit,oakTrunk(p,t),bind);
}
float oakGuard(float t) {
    return oakBand(t,1.08,1.98,2.97,4.86)+.26*oakBell(t,8.23,1.0);
}
float2 oakHero(float2 p,float t) {
    float upper=1-smoothstep(494,566,p.y);
    float ready=oakGuard(t);
    float shock=oakBell(t,2.48,.203)-.31*oakBell(t,2.81,.201);
    float2 shift=float2(-4.6*ready+7.8*shock+1.8*oakPulse(t),3.8*ready+5.8*shock-1.3*oakPulse(t));
    float a=.029*ready-.068*shock;
    float2 feet=float2(583,550);
    return lerp(p,feet+oakRot(p-feet,a)+shift,upper);
}
float oakBladeLift(float t) {
    return -.69*oakGuard(t)+.117*oakBell(t,2.58,.17)-.064*oakBell(t,2.91,.26)+.047*oakPulse(t-.16);
}
float2 oakWrist(float t) {
    const float2 elbow=float2(607,478),palm=float2(620,503);
    float a=.31*oakBladeLift(t);
    return oakHero(elbow,t)+oakRot(palm-elbow,a);
}
float2 oakSword(float2 p) {
    return oakWrist(oakTime())+oakRot(p-float2(620,503),oakBladeLift(oakTime()));
}
float2 oakCape(float2 p) {
    float d=saturate(length(p-float2(581,447))/123);
    float hem=smoothstep(452,546,p.y);
    float t=oakTime()-.28*d;
    float gust=.41*sin(2.0943951*t+.012*p.x)+.31*sin(3.66519143*t-.017*p.y)
              +.28*sin(1.04719755*t+1.96);
    float flutter=sin(5.23598776*t+p.x*.043-p.y*.063);
    float shock=oakBell(t,2.45,.28)-.39*oakBell(t,2.92,.41);
    float2 delta=float2(-14*gust+24*shock,-8.3*gust-16*shock)*d*d;
    delta+=float2(2.5,4.2)*hem*flutter;
    return oakHero(p,oakTime())+delta;
}

float2 oakFall(float2 st,int k,out float4 extra) {
    float id=k-42;
    float a=oakHash(id+5),b=oakHash(id+45),c=oakHash(id+84),d=oakHash(id+115);
    bool nearLeaf=k>=72;
    bool jolt=k>=64 && k<69 || k>=75;
    float start=jolt?2.15+.48*b:12*a;
    float span=jolt?2.72+2.27*d:5.27+2.06*d;
    float u=frac((oakTime()-start+12)/12)*(12/span);
    float2 origin=jolt?float2(218+496*c,60+122*a):float2(112+823*c,5);
    float distance=538-origin.y;
    float rot=6.2831853*(a+u*(.73+.79*b));
    float2 center=origin+float2((-105+174*b)*u+34*sin(rot)+9*cos(16*u+5*d),
                                distance*(1.32*u-.32*u*u)+18*sin(rot*.93));
    float size=(nearLeaf?29:15)*(1+c*.69);
    float2 offset=(st-.5)*size;
    offset.x*=.18+.82*abs(cos(12*u+16*a));
    offset.y+=sin(st.x*3.14159265)*1.67*sin(rot);
    float opacity=oakBand(u,0,.064,.81,1)*(nearLeaf?.98:.82);
    extra=float4(opacity,(k&3),clamp(log2(640/size),2.9,6.8),a);
    return u<1?center+oakRot(offset,rot):float2(-4,-4);
}
float2 oakPowder(float2 st,int k,out float4 extra) {
    float id=k-20;
    float d=oakHash(id+3),b=oakHash(id+47);
    float t=oakTime()-2.22-.025*id;
    float u=saturate(t/(1.27+d*.45));
    float extent=1-pow(1-u,3);
    float left=k<=22?1:-1;
    float2 source=float2(252+58*id,501+39*oakGauss((id-2.56)/1.33));
    float2 size=float2(234+59*b,98+36*d)*(.24+extent*.92);
    float2 p=(st-float2(.87,.88))*size;
    p.y+=sin(st.x*6.1+b*7.2+u*4.15)*size.y*.072+sin(st.x*12.3+u*5)*size.y*.033;
    p.x*=left;
    p+=float2(-left*91,-37)*u;
    extra=float4(oakBand(u,0,.105,.23,1),b,id,0);
    return t>0 && u<1?source+p:float2(-5,-5);
}
float2 oakChip(float2 st,int k,out float4 extra) {
    float a=oakHash(k),b=oakHash(k+31),c=oakHash(k+62);
    float t=oakTime()-2.226-.122*b;
    float duration=.37+.45*a;
    float u=saturate(t/duration);
    float2 p=float2(239+251*c,518+16*a);
    p+=float2(243*(b-.5)*u,-3.9*u*(1-u)*(21+76*a));
    float2 q=(st-.5)*float2(5.6+3.2*c,3.2+5.36*b);
    extra=float4(oakBand(u,0,.06,.72,1),a,b,c);
    return t>0 && u<1?p+oakRot(q,14*u+6*a):float2(-5,-5);
}
float2 placeArt(int k,float2 uv,out float4 aux) {
    float2 p=uv*ART;
    aux=0;
    if(k==2 || k==3) {
        aux.xy=k==2?float2(64,0)+uv*float2(476,187):float2(667,0)+uv*float2(372,206);
        p=oakBough(aux.xy,k==2);
    } else if(k==4) {
        aux.xy=float2(677,75)+uv*float2(267,415);
        p=oakRearArm(aux.xy);
    } else if(k==5) {
        aux.xy=float2(364,20)+uv*float2(445,519);
        p=oakTrunk(aux.xy,oakTime());
    } else if(k==6) {
        aux.xy=float2(445,0)+uv*float2(393,304);
        p=oakFace(aux.xy,oakTime());
    } else if(k==7 || k==8) {
        float2 center=k==7?float2(636.35,124.25):float2(684.24,136.27);
        p=oakFace(center,oakTime())+(uv-.5)*float2(74,69);
    } else if(k==9) {
        p=float2(116,400)+uv*float2(530,182);
    } else if(k==10) {
        aux.xy=float2(154,46)+uv*float2(460,519);
        p=oakHand(aux.xy);
    } else if(k==11) p=float2(447,537)+uv*float2(290,60);
    else if(k==12) {
        aux.xy=float2(601,484)+uv*float2(82,79);
        p=oakSword(aux.xy);
    } else if(k==13) {
        aux.xy=float2(521,404)+uv*float2(126,179);
        p=oakHero(aux.xy,oakTime());
    } else if(k==14) {
        aux.xy=float2(590,456)+uv*float2(46,60);
        const float2 elbow=float2(607,478);
        p=oakHero(elbow,oakTime())+oakRot(aux.xy-elbow,.31*oakBladeLift(oakTime()));
    } else if(k==15) {
        aux.xy=float2(478,433)+uv*float2(138,132);
        p=oakCape(aux.xy);
    } else if(k==16) {
        aux.xy=float2(0,217)+uv*float2(1080,383);
        float bend=oakSoft(aux.xy-float2(84,381),float2(79,109));
        float gust=oakPulse(oakTime()-.004*aux.x)+1.82*oakSettle(oakTime()-.43);
        p=aux.xy+float2(4,2)*gust*bend;
    } else if(k>=20 && k<25) p=oakPowder(uv,k,aux);
    else if(k>=30 && k<44) p=oakChip(uv,k,aux);
    else if(k>=60) p=oakFall(uv,k,aux);
    return p;
}
float2 oakKey(float3 c) {
    float dusk=1-smoothstep(.137,.356,c.g);
    float dark=1-smoothstep(.192,.543,c.r);
    return float2(max(dusk*.92,dark),min(dusk,dark));
}
float oakCut(float inside,float pigment,float feather) {
    return smoothstep(-2,1,inside)*lerp(pigment,1,smoothstep(1,feather,inside));
}
float4 oakBranchInk(float2 p,bool left) {
    float3 c=original(p/ART).rgb;
    float2 key=oakKey(c);
    float trunk,twigs;
    if(left) {
        trunk=max(oakTwig(p,float2(501,93),float2(344,98),25,23),
                  oakTwig(p,float2(344,98),float2(177,55),22,15));
        trunk=max(trunk,oakTwig(p,float2(211,64),float2(94,32),17,6));
        twigs=max(oakTwig(p,float2(347,88),float2(291,27),18,3),
                  oakTwig(p,float2(298,81),float2(192,104),17,4));
    } else {
        trunk=max(oakTwig(p,float2(701,124),float2(823,104),31,20),
                  oakTwig(p,float2(816,104),float2(918,55),18,12));
        trunk=max(trunk,oakTwig(p,float2(900,63),float2(1027,53),14,4));
        twigs=max(oakTwig(p,float2(834,98),float2(871,158),10,3),
                  oakTwig(p,float2(935,65),float2(1022,118),11,6));
    }
    float a=oakCut(max(trunk,twigs),key.y,19);
    float moss=oakBand(p.y,10,39,107,176)*key.y;
    float fade=left?oakBand(p.x,82,133,487,537):oakBand(p.x,667,739,962,1035);
    return float4(c,max(a,moss)*fade);
}
float4 oakFarInk(float2 p) {
    float3 c=original(p/ART).rgb;
    float upper=oakTwig(p,float2(743,151),float2(855,297),55,56);
    float fore=oakTwig(p,float2(855,294),float2(878,356),62,43);
    fore=max(fore,oakTwig(p,float2(874,343),float2(829,446),41,30));
    fore=max(fore,oakTwig(p,float2(849,414),float2(788,457),26,9));
    float a=oakCut(max(upper,fore),oakKey(c).y,39);
    a*=1-smoothstep(.365,.613,c.g)*smoothstep(694,733,p.x);
    a*=1-smoothstep(401,465,p.y);
    a*=1-smoothstep(898,919,p.x)*smoothstep(334,367,p.y);
    return float4(c,a);
}
float4 oakTrunkInk(float2 p) {
    float3 c=original(p/ART).rgb;
    float2 key=oakKey(c);
    float trunk=oakTwig(p,float2(620,157),float2(563,315),116,89);
    float hips=oakTwig(p,float2(488,357),float2(676,390),74,64);
    float root=oakTwig(p,float2(670,386),float2(747,441),73,49);
    root=max(root,oakTwig(p,float2(737,445),float2(678,518),55,30));
    float a=oakCut(max(max(trunk,hips),root),key.y,37);
    float center=oakSoft(p-float2(594,391),float2(179,76));
    float bodyShade=oakSoft(p-oakFace(float2(631,237),oakTime()),float2(83,89));
    c*=1-.17*oakPush(oakTime())*bodyShade;
    float faceGap=oakSoft(p-float2(587,450),float2(45,64));
    float heroMask=smoothstep(.19,.75,faceGap);
    heroMask=max(heroMask,oakBand(p.x,474,504,672,703)*smoothstep(429,464,p.y));
    float palm=oakBand(p.x,351,385,472,516)*smoothstep(327,392,p.y);
    palm=max(palm,oakBand(p.x,406,434,489,506)*smoothstep(371,385,p.y));
    a*=1-heroMask;
    a*=1-palm;
    a*=1-smoothstep(452,529,p.y);
    float skullInside=oakSoft(p-float2(655,141),float2(99,97));
    a*=1-smoothstep(.43,.77,skullInside)*(1-smoothstep(152,216,p.y));
    a*=1-oakBand(p.x,551,558,621,639)*smoothstep(398,416,p.y);
    c*=1-.112*center;
    return float4(c,a);
}
float4 oakFaceInk(float2 p) {
    float3 c=original(p/ART).rgb;
    float top=oakTwig(p,float2(635,4),float2(653,149),154,92);
    float chin=oakTwig(p,float2(653,137),float2(632,220),97,58);
    float left=oakTwig(p,float2(557,118),float2(496,52),48,21);
    float edge=max(max(top,chin),left);
    float a=oakCut(edge,oakKey(c).x,28);
    a*=smoothstep(465,586,p.x)*(1-smoothstep(748,823,p.x));
    a*=1-smoothstep(214,276,p.y);
    float key=oakSoft(p-float2(651,143),float2(80,55));
    c+=float3(.038,.012,.001)*key*oakPush(oakTime());
    return float4(c,a);
}

float4 oakHandInk(float2 p) {
    float x=p.x,y=p.y;
    float tip1=oakBand(x,184,211,244,275)*smoothstep(451,481,y);
    float tip2=oakBand(x,269,297,354,366)*smoothstep(489,505,y);
    float3 c=original(p/ART).rgb;
    float3 pinky=original((p+float2(21,-26))/ART).rgb;
    float3 centre=original((p+float2(85,9))/ART).rgb;
    c=lerp(c,pinky*.84,tip1);
    c=lerp(c,centre*.79,tip2);
    float2 key=oakKey(c);
    float top=213-51*oakLinear(x,226,345)-57*oakLinear(x,352,420)-27*oakLinear(x,438,538);
    top+=9*sin(x*.063)-29*oakBell(x,294,6);
    float low=252+28*oakLinear(x,282,389)-26*oakLinear(x,389,458)-35*oakLinear(x,455,553);
    float arm=min(min(y-top,low-y),min(x-255,594-x));
    float upper=oakCut(arm,key.x,24)*(1-smoothstep(512,597,x));
    float fore=oakTwig(p,float2(284,258),float2(335,345),74,93);
    float palm=oakTwig(p,float2(263,364),float2(361,368),78,70);
    float moss=oakTwig(p,float2(225,298),float2(202,408),28,24);
    float wrist=max(max(fore,palm),moss);
    float joint=oakCut(wrist,key.y,25);
    // Four separate knuckles, with the two gaps between roots cut back to the shadow.
    float d1=oakTwig(p,float2(286,371),float2(220,474),36,17);
    float d2=oakTwig(p,float2(283,380),float2(307,468),42,28);
    d2=max(d2,oakTwig(p,float2(307,466),float2(328,517),28,20));
    float d3=oakTwig(p,float2(342,361),float2(395,454),44,30);
    d3=max(d3,oakTwig(p,float2(395,452),float2(415,535),30,21));
    float d4=oakTwig(p,float2(361,379),float2(458,411),33,25);
    d4=max(d4,oakTwig(p,float2(456,410),float2(498,481),25,23));
    float fingers=max(max(d1,d2),max(d3,d4));
    float bark=max(key.x,smoothstep(.02,.16,c.g-c.b*1.65));
    float digits=oakCut(fingers+1.16*sin(.18*x-.12*y)+.64*cos(.47*y),bark,9);
    float feetFade=1-smoothstep(533,550,y);
    digits*=feetFade;
    float shadow=oakSoft(p-float2(343,419),float2(103,82));
    float a=max(max(upper,joint),digits);
    float shoulder=oakBand(x,358,393,484,516)*oakBand(y,228,244,287,315);
    a*=1-shoulder*smoothstep(.137,.346,c.g);
    float green=oakBand(x,195,225,418,453)*oakBand(y,227,287,337,358);
    a=max(a,green*key.x*(1-smoothstep(370,417,x)));
    a*=1-smoothstep(481,510,x)*smoothstep(490,511,y);
    a*=1-smoothstep(487,501,y)*(1-smoothstep(271,295,x));
    float light=oakLift(oakTime())*smoothstep(.108,.309,c.r);
    c*=1-.12*shadow;
    c+=float3(.113,.058,.013)*light;
    return float4(c,a);
}
float4 oakRune(float2 uv,int k) {
    float2 d=(uv-.5)*float2(74,69);
    d=oakRot(d,k==7?-.51:.31);
    float ember=oakSoft(d,float2(5.18,2.91)),halo=oakSoft(d,float2(16,12));
    float glare=.19+.57*oakLift(oakTime()+.28)+.84*oakPush(oakTime()+.08)+.3*oakBell(oakTime(),6.87,.38);
    return float4(1.57,.271+.48*ember,.022+.105*ember,saturate(glare*(ember+.46*halo)));
}
float oakDrape(float2 p,float3 c) {
    float x=p.x,y=p.y;
    float edge=565-27*oakLinear(y,442,479)-17*oakLinear(y,477,490)-31*oakLinear(y,486,510);
    float right=608-4*oakLinear(y,453,465)-16*oakLinear(y,465,505)-1*oakLinear(y,507,549);
    float taper=oakBand(y,435,442,550,557);
    float key=1-smoothstep(.055,.13,c.g);
    float silhouette=min(x-edge,right-x);
    float hem=oakBand(y,513,524,551,559);
    float a=smoothstep(-7,2,silhouette)*taper*lerp(key,1,smoothstep(2,13,silhouette)*(1-hem));
    float torn=1-smoothstep(.023,.069,c.g);
    a=max(a,oakBand(x,486,493,571,583)*hem*torn);
    a*=1-oakBand(x,548,552,562,565)*smoothstep(535,543,y);
    a*=1-smoothstep(544,553,y);
    a*=1-smoothstep(590,606,x)*smoothstep(463,481,y);
    a*=1-smoothstep(.039,.082,c.g)*smoothstep(505,532,y);
    return a;
}
float4 oakHeroInk(float2 p,int k) {
    float x=p.x,y=p.y;
    float3 c=original(p/ART).rgb;
    float soil=1-smoothstep(.028,.112,c.g);
    float a=0;
    if(k==13) {
        float hair=oakTwig(p,float2(585,429),float2(588,435),15,14);
        float torso=oakTwig(p,float2(582,464),float2(586,508),30,34);
        float boot1=oakTwig(p,float2(577,504),float2(554,565),24,11);
        float boot2=oakTwig(p,float2(601,506),float2(616,564),22,9);
        float toe=oakTwig(p,float2(612,569),float2(629,568),7,5);
        float inside=max(max(hair,torso),max(max(boot1,boot2),toe));
        a=oakCut(inside,soil,12);
        a*=1-smoothstep(570,576,y);
        a*=1-smoothstep(606,615,x)*(1-smoothstep(518,531,y));
        a*=1-smoothstep(610,619,x)*oakBand(y,492,501,520,535);
        a*=1-smoothstep(.077,.166,c.g)*smoothstep(513,540,y);
    } else if(k==14) {
        float lower=oakTwig(p,float2(606,472),float2(619,502),9,6.6);
        float fist=oakTwig(p,float2(619,501),float2(622,506),6.5,5);
        a=oakCut(max(lower,fist),soil,6)*(1-smoothstep(502,507,y));
    } else if(k==15) {
        a=oakDrape(p,c);
        float fold=sin(p.x*.113+p.y*.074+oakPhase()*6);
        c*=1+.078*fold*smoothstep(449,501,p.y);
    } else {
        float blade=oakTwig(p,float2(623,507),float2(675.4,557.8),4.5,1.2);
        float guard=oakTwig(p,float2(622.6,516.2),float2(634.3,499.5),2.1,2.18);
        float leather=oakTwig(p,float2(611,495),float2(627,511),4,4);
        a=oakCut(max(max(blade,guard),leather),soil,5);
        float bridge=smoothstep(-.45,.75,guard);
        c=lerp(c,min(c,float3(.068,.037,.022)),.79*bridge);
        a=max(a,bridge);
        float edge=oakBand(blade,-1,.5,1.1,2.7)*smoothstep(634,641,x);
        float flash=oakBell(oakTime(),1.71,.26)*oakBell(x,633+99*(oakTime()-1.54),12);
        c+=float3(1,.71,.32)*flash*(.22+.54*edge);
    }
    return float4(c,a);
}
float4 oakForeground(float2 p) {
    float x=p.x,y=p.y;
    float3 c=original(p/ART).rgb;
    float left=154+31*oakLinear(y,354,438)+65*oakLinear(y,431,498)+52*oakLinear(y,490,547);
    float wall=978-76*oakLinear(y,337,360)-15*oakLinear(y,430,470)
        -90*oakLinear(y,448,494)-76*oakLinear(y,487,549);
    float shrub=min(left-x,y-263);
    float arch=oakTwig(p,float2(788,461),float2(788,507),15,13);
    float stone=max(max(x-wall,arch),min(y-479,x-817));
    float forest=max(shrub,stone);
    float pigment=oakKey(c).x;
    float a=oakCut(forest,pigment,24)*smoothstep(294,364,y);
    float rim=smoothstep(563,590,y);
    float gravel=oakBand(x,139,203,405,495)*smoothstep(537,555,y);
    float warmLeaves=smoothstep(.15,.36,c.r-c.g*1.4);
    gravel=max(gravel,warmLeaves*oakBand(x,167,182,255,278)*smoothstep(443,488,y));
    a=max(max(a,rim),gravel);
    return float4(c,a);
}
float4 paintArt(Layer f) {
    int k=f.part;
    float4 result=0;
    if(k==0) {
        float2 at=f.at;
        float3 c=inkLod(_Forest,f.uv,.75).rgb;
        float glow=oakSoft(at-float2(624,387),float2(232,235));
        float dapple=.5+.5*sin(at.x*.017+at.y*.007+sin(oakPhase()*2));
        float shadow=oakSoft(at-float2(392,423),float2(209,124));
        c*=1-.39*shadow+.063*glow*dapple;
        result=float4(c,1);
    }
    else if(k==2 || k==3) result=oakBranchInk(f.aux.xy,k==2);
    else if(k==4) result=oakFarInk(f.aux.xy);
    else if(k==5) result=oakTrunkInk(f.aux.xy);
    else if(k==6) result=oakFaceInk(f.aux.xy);
    else if(k==7 || k==8) result=oakRune(f.uv,k);
    else if(k==9) {
        float2 p=f.at;
        float hand=oakSoft(p-float2(357,519),float2(173,33));
        float contact=oakSoft(p-float2(416,539),float2(42,10))
                    +oakSoft(p-float2(318,521),float2(43,11))
                    +oakSoft(p-float2(218,477),float2(43,10))
                    +oakSoft(p-float2(493,491),float2(32,12));
        float a=(.58*hand+.62*contact)*(1-.81*oakLift(oakTime()));
        result=float4(.028,.014,.012,saturate(a));
    }
    else if(k==10) result=oakHandInk(f.aux.xy);
    else if(k==11) {
        float2 at=f.at;
        float a=oakSoft(at-float2(581,568),float2(78,11));
        result=float4(.017,.009,.007,.69*a);
    }
    else if(k>=12 && k<=15) result=oakHeroInk(f.aux.xy,k);
    else if(k==16) result=oakForeground(f.aux.xy);
    else if(k>=20 && k<25) {
        float4 dust=inkLod(_Powder,f.uv,2.8);
        float3 colour=dust.rgb*float3(.91,.70,.49);
        result=float4(colour,saturate(dust.a*f.aux.x*(.50+.23*f.aux.y)));
    }
    else if(k>=30 && k<44) {
        float2 q=f.uv-.5;
        float edge=abs(q.x)+.83*abs(q.y);
        float3 soil=lerp(float3(.049,.023,.014),float3(.29,.116,.042),f.aux.y);
        result=float4(soil*(1-smoothstep(-.21,.31,q.y)*.47),f.aux.x*(1-smoothstep(.35,.49,edge)));
    }
    else if(k>=60) {
        float2 grid=float2(fmod(f.aux.y,2),floor(.5*f.aux.y));
        float2 st=(grid+.036+.928*f.uv)*.5;
        float4 leaf=inkLod(_Litter,st,f.aux.z-.49);
        result=float4(leaf.rgb*(1.17+.33*f.aux.w),saturate(leaf.a*1.61)*f.aux.x);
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
