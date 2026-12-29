Shader "Hidden/GameLab/Illustration/Fight" {
  Properties {
     _Source ("Source", 2D) = "white" {}
     _Seconds ("Time", Float) = 0
     _Period ("Period", Float) = 12
     _Tile ("Source UV", Vector) = (0,0,1,1)
     
 _Woods ("_Woods", 2D) = "white" {}
 _Ranger ("_Ranger", 2D) = "white" {}
 _Pike ("_Pike", 2D) = "white" {}
 _Gill ("_Gill", 2D) = "white" {}
 _Arm ("_Arm", 2D) = "white" {}
 _Blade ("_Blade", 2D) = "white" {}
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
    sampler2D _Woods;
sampler2D _Ranger;
sampler2D _Pike;
sampler2D _Gill;
sampler2D _Arm;
sampler2D _Blade;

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

    // The parry in Wayfarer. Screen coordinates, x right and y down.
// Separate rigid weapon grips and two-bone arms. No part of either weapon
// is parented to the wind, the cloth or the other fighter's body.
static const float D_TAU=6.283185307179586;
float dSq(float x){return x*x;}
float2 dRot(float2 v,float a) {
    float s=sin(a),c=cos(a);
    return float2(c*v.x-s*v.y,s*v.x+c*v.y);
}
float dPulse(float x,float a,float b,float c,float d) {
    return smoothstep(a,b,x)*(1.0-smoothstep(c,d,x));
}
float dCross(float2 a,float2 b) {return a.x*b.y-a.y*b.x;}
float dHash(float v){return frac(sin(v*173.813+52.935)*21719.38);}
float dTime() {return frac(cycle)*_Period;}
float dAngle() {return frac(cycle)*D_TAU;}
float dVignette(float2 p) {
    float sides=dPulse(p.x,25.0,84.0,994.0,1069.0);
    float rim=1.6*sin(p.x*.071)+2.2*sin(p.x*.211)+1.35*cos(p.x*.581);
    return sides*dPulse(p.y,7.0,48.0,568.0+rim,582.6+rim);
}
float2 dIntersect(float2 grip,float sa,float2 gauntlet,float pa) {
    float2 s=dRot(float2(617,-777),sa);
    float2 p=dRot(float2(1,0),pa);
    float x=dCross(gauntlet-grip,p)/dCross(s,p);
    return grip+s*x;
}
// Mesh skinning uses the same joint for the last point of one bone
// and the first point of the next. The distal joint is the weapon grip.
float2 dElbow(float2 start,float2 endPt,float l0,float l1,float side) {
    float2 d=endPt-start;
    float w=max(.0001,length(d));
    float2 axis=d/w;
    float h=clamp(.5*(l0*l0-l1*l1+w*w)/w,0.0,l0);
    float r=sqrt(max(.0,l0*l0-h*h));
    return start+axis*h+side*float2(-axis.y,axis.x)*r;
}
float2 dLimb(float2 px,float2 p0,float2 p1,float2 a,float2 b,float scale) {
    float2 axis=p1-p0;
    float2 delta=px-p0;
    float2 seg=b-a;
    float u=dot(axis,delta)/dot(axis,axis);
    float v=dCross(axis,delta)/length(axis);
    return a+u*seg+float2(-seg.y,seg.x)*(v*scale/max(.001,length(seg)));
}
struct DBeat {
    float t;
    float code;
    float age;
    float closeIn;
    float draw;
    float bounce;
    float rebound;
    float strength;
    float angleS;
    float angleP;
    float2 hilt;
    float2 palm;
    float2 shiftH;
    float2 shiftM;
    float2 centre;
    float2 hit;
    float flash;
};
DBeat dBeat(float t) {
    DBeat b;
    b.t=t;
    b.code=t<3.14?0.0:(t<6.29?1.0:(t<8.75?2.0:3.0));
    float beat=b.code==0.0?1.60:(b.code==1.0?4.62:(b.code==2.0?7.92:9.58));
    b.age=t-beat;
    float accent=b.code==0.0?.0:(b.code==1.0?1.0:(b.code==2.0?-.74:.55));
    b.strength=b.code==0.0?1.0:(b.code==1.0?.82:(b.code==2.0?.66:1.08));
    float speed=b.code==0.0?1.0:(b.code==1.0?1.12:(b.code==2.0?1.25:.93));
    float x=b.age*speed;
    float z=t/_Period*D_TAU;
    float hitAge=max(.0,x);
    float intake=sin(z*5.0-.61);
    float guard=.66*sin(z*4.0)+.34*cos(z*7.0+.62);
    float attack=dPulse(x,-.32,.0,.04,.54);
    float retract=dPulse(x,.21,.50,.55,.84);
    float tension=dPulse(x,-.79,-.44,-.37,-.17);
    float feedback=sin(37.0*hitAge)*exp2(-hitAge*6.8)*b.strength;
    b.closeIn=attack; b.draw=tension; b.bounce=feedback; b.rebound=retract;
    float slide=smoothstep(.015,.27,x)*attack;
    float2 h0=float2(537,363)+float2(-7,14)*accent;
    float2 p0=float2(777,297)+float2(9,12)*accent;
    float a0=-.101+.093*accent;
    float a1=.295-.053*accent;
    b.angleS=lerp(-.620+.047*guard-.076*tension-.064*retract,a0,attack)-.057*feedback+.084*slide;
    b.angleP=lerp(.397+.040*guard+.050*tension+.037*retract,a1,attack)+.019*feedback-.083*slide;
    b.hilt=lerp(float2(507+6.4*guard,357+6.7*intake)+float2(-6,9)*tension+float2(-7,1)*retract,h0,attack)
        +float2(-4.1,4.2)*feedback+float2(1.4,9.0)*slide;
    b.palm=lerp(float2(823+4.1*intake,306+5.0*guard)+float2(11,8)*tension+float2(5,-1)*retract,p0,attack)
        +float2(5.9,-3.0)*feedback+float2(7.0,3.1)*slide;
    b.shiftH=lerp(float2(-22.2+3.0*intake,-3.8+5.4*guard)+float2(-5.5,7.5)*tension,float2(-2,4)*accent,attack)
        +float2(-5.2,1.6)*feedback+float2(-4.2,3.2)*retract;
    b.shiftM=lerp(float2(20+3.0*guard,-6.7+3.4*intake)+float2(7,3)*tension,float2(6,7)*accent,attack)
        +float2(5.2,-.7)*feedback+float2(2.0,1.3)*retract;
    b.hit=dIntersect(h0,a0,p0,a1);
    b.centre=dIntersect(b.hilt,b.angleS,b.palm,b.angleP);
    // Projection of each finite edge onto the contact point. The first
    // part of the parry slides along steel before the guard stops it.
    float alongP=dot(b.palm-b.centre,dRot(float2(1,0),b.angleP));
    float alongS=dot(b.centre-b.hilt,normalize(dRot(float2(617,-777),b.angleS)));
    float overlap=dPulse(alongP,100.0,145.0,280.0,290.0)*dPulse(alongS,29.0,46.0,242.0,250.0);
    float scrape=.195*overlap*dPulse(x,-.229,-.129,-.045,.015);
    float hammer=step(.0,b.age)*exp2(-max(.0,b.age)*15.0)*(1.0-smoothstep(.24,.33,b.age));
    b.flash=b.strength*max(scrape,hammer);
    return b;
}

// Hero's right glove, hilt, crossguard, pommel and blade share one basis.
// The two blend zones are limited to the sleeve bend and leather cuff.
float2 dSword(float2 tx,DBeat b) {
    float2 shoulder=float2(452,292)+b.shiftH;
    float2 grip=float2(847,797);
    float2 wristPx=float2(778,806);
    float2 elbowPx=float2(421,766);
    float2 wrist=b.hilt+dRot((wristPx-grip)*.252,b.angleS);
    float2 elbow=dElbow(shoulder,wrist,68.0,57.0,1.0);
    float2 upper=dLimb(tx,float2(220,539),elbowPx,shoulder,elbow,.202);
    // Skin the cuff about the forearm centre line. Only the cross-section
    // rotates near the wrist, keeping the edge from doubling back on itself.
    float u=(tx.x-elbowPx.x)/(wristPx.x-elbowPx.x);
    float2 axisPx=lerp(elbowPx,wristPx,u);
    float2 joint=lerp(elbow,wrist,u);
    float2 offL=dLimb(tx,elbowPx,wristPx,elbow,wrist,.220)-joint;
    float2 offR=dRot((tx-axisPx)*.252,b.angleS);
    float2 lower=joint+lerp(offL,offR,smoothstep(.36,.99,u)*.57);
    float2 hilt=b.hilt+dRot((tx-grip)*.252,b.angleS);
    float elbowSkin=smoothstep(328.0,500.0,tx.x);
    float gripSkin=smoothstep(697.0,777.0,tx.x);
    float pommelSkin=smoothstep(642.0,680.0,tx.x)*smoothstep(857.0,894.0,tx.y);
    return lerp(lerp(upper,lower,elbowSkin),hilt,max(gripSkin,pommelSkin));
}
float2 dPike(float2 tx,DBeat b) {
    return b.palm+dRot((tx-float2(1064,361))*float2(.280,.268),b.angleP);
}
float2 dEnemyArm(int k,float2 uv,DBeat b,out float2 tx) {
    bool front=k==10 || k==11;
    bool upper=k==10 || k==12;
    float2 shoulder=(front?float2(835,299):float2(925,279))+b.shiftM;
    float2 hand=front ? b.palm : dPike(float2(1769,361),b);
    float2 elbow=dElbow(shoulder,hand,front?54.0:74.0,front?49.0:73.0,-1.0);
    if(upper) {
        tx=lerp(float2(119,9),float2(1334,502),uv);
        return dLimb(tx,float2(329,254),float2(1115,333),shoulder,elbow,front?.093:.107);
    }
    tx=lerp(float2(123,587),float2(1394,1014),uv);
    return dLimb(tx,float2(313,795),float2(1343,806),elbow,hand,front?.084:.095);
}
float2 dWarrior(float2 tx,DBeat b) {
    float2 p=float2(685.4,173.0)+tx*float2(.270,.326);
    float weight=1.0-smoothstep(354.0,523.0,p.y);
    float z=dAngle();
    float fin=1.0-smoothstep(193.0,252.0,p.y);
    float chin=(1.0-smoothstep(808.0,845.0,p.x))*dPulse(p.y,245.0,263.0,281.0,293.0);
    float skirt=dPulse(p.x,822.0,862.0,921.0,964.0)*smoothstep(365.0,472.0,p.y);
    float snarl=(.45+.51*sin(z*6.0+1.8)+.67*b.draw-.60*b.closeIn);
    float tilt=.045*sin(z*4.0)+.055*b.draw-.043*b.closeIn+.049*b.bounce;
    float2 neck=float2(869,274);
    float neckWeight=(1.0-smoothstep(251.0,287.0,p.y))*(1.0-smoothstep(876.0,924.0,p.x));
    p=lerp(p,neck+dRot(p-neck,tilt),neckWeight);
    p.y-=4.6*chin*snarl;
    p.x+=fin*(2.2*sin(z*7.0-.04*p.x)+3.8*b.bounce+5.3*b.closeIn);
    p+=weight*b.shiftM;
    float lag=dPulse(b.age,-.16,.145,.185,.63);
    float skirtWave=sin(z*4.0-.056*p.y)+.46*sin(z*7.0+.049*p.x);
    p.x+=skirt*(3.7*skirtWave+8.6*(b.closeIn-lag)-2.75*b.draw);
    return p;
}
float2 dRanger(float2 tx,DBeat b) {
    float2 p=float2(23.7,154.5)+tx*float2(.414,.428);
    float z=dAngle();
    float back=1.0-smoothstep(337.0,572.0,p.y);
    float loose=(1.0-smoothstep(115.0,378.0,p.x))*dPulse(p.y,193.0,269.0,507.0,564.0);
    float head=smoothstep(325.0,378.0,p.x)*(1.0-smoothstep(211.0,255.0,p.y));
    float belt=dPulse(p.x,221.0,252.0,360.0,391.0)*dPulse(p.y,365.0,396.0,461.0,489.0);
    float hem=dPulse(p.x,156.0,211.0,309.0,375.0)*smoothstep(452.0,531.0,p.y);
    float2 collar=float2(404,242);
    float dip=.029*sin(z*5.0)+.074*b.draw+.047*b.rebound-.029*b.closeIn+.031*b.bounce;
    p=lerp(p,collar+dRot(p-collar,dip),head);
    float delay=saturate((381.0-p.x)/319.0);
    float a=b.age-.26*delay;
    float gust=dPulse(a,-.36,.04,.13,.73);
    float flutter=sin(z*4.0-5.5*delay-.009*p.y)+.47*sin(z*7.0-7.1*delay+.032*p.y);
    float tips=loose*(1.0-belt);
    float wave=.55+.45*sin(z*2.0-1.0);
    float lag=dPulse(b.age,-.21,.16,.19,.67);
    float2 flight=float2(-12.0*gust-4.7*flutter, -21.5*gust+(9.7+7.4*wave)*flutter+6.0*b.draw);
    p+=b.shiftH*back+flight*tips;
    p.y-=17.0*smoothstep(330.0,516.0,p.x)*dPulse(p.y,402.0,525.0,545.0,591.0);
    // Only free, torn fabric continues past the waist. The rolled leather
    // moves with the belt, lagging the faster shoulder by a few frames.
    p.y+=hem*(6.0*sin(z*5.0-p.x*.02)-9.8*lag);
    p+=belt*float2(3.1*(lag-b.closeIn),1.4*sin(z*5.0-.94)+2.8*(lag-b.closeIn));
    return p;
}

float2 dSpark(int k,float2 uv,DBeat b,out float4 extra) {
    float i=k-60;
    float s=dHash(i+13.0*b.code);
    float a=i*2.39996323+.74*s+.24*b.code;
    float delay=.048*dHash(i+.625);
    bool early=k<66;
    float elapsed=b.age+(early?.114:.0);
    float age=max(.0,elapsed-delay);
    float life=(.174+.185*dHash(i+.15))*(early?.55:1.0);
    float2 direction=float2(cos(a),sin(a));
    float speed=(245.0+754.0*s)*(.63+.37*b.strength);
    float2 v=direction*speed;
    float2 accel=float2(-54.0,761.0);
    float2 velocity=v*exp(-3.1*age)+accel*age;
    float2 origin=early?lerp(b.centre,b.hit,.18):b.hit;
    float2 pos=origin+v*((1.0-exp(-3.1*age))/3.1)+accel*(.5*age*age);
    float2 axis=velocity/max(.1,length(velocity));
    float fade=(early?.62:1.0)*step(delay,elapsed)*(1.0-smoothstep(.04,life,age));
    float radius=1.25+1.29*dHash(i+6.31);
    float streak=(6.2+19.5*s)*(.34+.66*fade);
    float2 local=(uv-.5)*float2(streak,radius*2.0);
    extra=float4(s,fade,age/life,b.strength);
    return pos+axis*local.x+float2(-axis.y,axis.x)*local.y;
}
float2 placeArt(int k,float2 uv,out float4 aux) {
    aux=0;
    if(k==0) return uv*ART;
    DBeat b=dBeat(dTime());
    aux=float4(b.centre,b.flash,0);
    if(k==1 || k==2) {
        float2 frontPosition=float2(743,547);
        float2 backPosition=float2(996,517);
        float2 anchor=k==1?frontPosition:backPosition;
        return anchor+(uv-.5)*float2(204.0,64.0);
    }
    if(k==3 || k==4) {
        float age=b.age+(k==3?.17:.045);
        float t=saturate(age/.79);
        float rise=dPulse(t,.0,.17,.25,1.0);
        aux=float4(t,rise,b.code,k==3?1.0:.7);
        float2 foot=k==3?float2(738,544):float2(998,517);
        float2 drift=k==3?float2(-62,-30):float2(33,-26);
        return foot+t*drift+(uv-.5)*float2(163.0,94.0)*(.45+.68*t);
    }
    if(k<=13) {
        float2 tx;
        float2 p=dEnemyArm(k,uv,b,tx);
        aux=float4(tx/float2(1536,1024),b.flash,k<=11?.69:.91);
        return p;
    }
    if(k==14) return dWarrior(uv*float2(1325,1187),b);
    if(k==20) {
        float2 tx=lerp(float2(0,257),float2(2172,456),uv);
        aux.w=sin(b.angleP*5.0-.7);
        return dPike(tx,b);
    }
    if(k==30) {
        aux.w=b.angleS;
        return dSword(uv*float2(1536,1024),b);
    }
    if(k==40) return dRanger(uv*float2(1536,1024),b);
    if(k==50) {
        aux.w=b.age;
        return b.centre+(uv-.5)*float2(242.0,212.0);
    }
    return dSpark(k,uv,b,aux);
}
float4 dFleck(Layer f) {
    float2 p=(f.uv-.5)*2.0;
    float v=dSq(p.y)*11.0+dSq(p.x)*2.75;
    float fall=exp2(-v);
    float value=(fall+.20*exp2(-v*.45))*f.aux.y;
    float3 heat=lerp(float3(2.8,1.38,.41),float3(1.25,.26,.024),saturate(f.aux.z*1.85));
    return float4(heat,saturate(value*(.76+.48*f.aux.x))*dVignette(f.at));
}
float4 dFlash(Layer f) {
    float2 delta=f.at-f.aux.xy;
    float2 streak=dRot(delta,1.02);
    float2 ray=dRot(delta,-.27);
    float hot=exp2(-dot(delta,delta)/25.0);
    float core=exp2(-dot(delta,delta)/102.0);
    float amber=exp2(-dot(delta,delta)/1092.0);
    float flares=exp2(-dSq(streak.x/52.0)-dSq(streak.y/1.55))+
                 .67*exp2(-dSq(ray.x/49.0)-dSq(ray.y/1.85));
    float edge=1.0-smoothstep(.76,.995,max(abs(f.uv.x-.5),abs(f.uv.y-.5))*2.0);
    float opacity=edge*(.27*amber+.72*core+1.26*hot+1.62*flares)*f.aux.z;
    float3 rgb=lerp(float3(1.52,.44,.045),float3(3.1,1.95,.85),saturate(core+hot+flares*.96));
    return float4(rgb,saturate(opacity));
}
float4 dFloor(Layer f) {
    float2 r=(f.uv-.5)*2.0;
    float shape=exp2(-4.0*dSq(r.x)-8.0*dSq(r.y+.17*r.x));
    float4 rgb=float4(.013,.006,.01,.72*shape);
    if(f.part>=3) {
        float2 st=float2(.46,.78)+(f.uv-.5)*.13+float2(.052*f.aux.x,.036*f.aux.z);
        float3 grain=inkLod(_Woods,st,1.2).rgb;
        rgb=float4(.58,.37,.21,shape*f.aux.y*(.26+grain.r*.58)*f.aux.w);
    }
    rgb.a*=dVignette(f.at);
    return rgb;
}
// The same physical contact brightens the steel, leather and scales.
// Strongest in nearby highlights, only the lit side of the guard reacts.
float3 dWarm(float3 rgb,float2 p,float2 src,float intensity,float facing) {
    float2 q=p-src;
    float d=dot(q,q);
    float refl=saturate(.039+rgb.r*.91+rgb.g*.94);
    float bright=exp2(-d/2140.0)*.92+exp2(-d/28800.0)*.36;
    return rgb+intensity*bright*refl*facing*float3(1.67,.68,.174);
}

float4 paintArt(Layer f) {
    float4 rgba=0;
    int k=f.part;
    if(k==0) {
        float3 bg=inkLod(_Woods,f.uv,.62).rgb;
        // Retain the original band of trees and ink along the top of the map.
        float top=1.0-smoothstep(62.0,135.0,f.at.y);
        float trunk=(1.0-smoothstep(140.0,187.0,f.at.x))*(1.0-smoothstep(155.0,278.0,f.at.y));
        bg=lerp(bg*float3(.97,.95,.95),original(f.uv).rgb,max(top,trunk));
        rgba=float4(bg,1);
    } else if(k<10) {
        rgba=dFloor(f);
    } else if(k<50) {
        if(k<14) {
            rgba=inkLod(_Arm,f.aux.xy,3.50);
            if(k==10 || k==12) {
                rgba.a*=1.0-smoothstep(.656,.731,f.aux.x);
                rgba.rgb*=.78+.22*smoothstep(.23,.48,f.aux.x);
            }
            rgba.rgb*=float3(.70,.72,.77)*f.aux.w;
            rgba.rgb*=1.0+.35*f.aux.z;
        } else if(k==14) {
            rgba=inkLod(_Gill,f.uv,1.62);
            rgba.rgb*=float3(.59,.68,.78);
            rgba.rgb=dWarm(rgba.rgb,f.at,f.aux.xy,f.aux.z,1.0-smoothstep(799.0,998.0,f.at.x));
        } else if(k==20) {
            float2 st=lerp(float2(0,257),float2(2172,456),f.uv)/float2(2172,724);
            rgba=inkLod(_Pike,st,1.74);
            rgba.rgb*=float3(.80,.86,.91);
            rgba.rgb=dWarm(rgba.rgb,f.at,f.aux.xy,f.aux.z,1.5);
        } else if(k==30) {
            float gauntlet=dPulse(f.uv.x,.479,.505,.596,.62)*dPulse(f.uv.y,.695,.731,.843,.87);
            rgba=inkLod(_Blade,f.uv,1.92-.39*gauntlet);
            float3 gloveShade=inkLod(_Blade,f.uv,4.35).rgb;
            rgba.rgb=max(rgba.rgb*.63,rgba.rgb+.31*gauntlet*(rgba.rgb-gloveShade));
            float blade=smoothstep(.583,.621,f.uv.x)*(1.0-smoothstep(.638,.672,f.uv.y));
            float glint=exp2(-dSq((f.uv.x-.924-f.aux.w*.305)/.043))*blade;
            rgba.rgb*=lerp(float3(.76,.77,.83),float3(.82,.91,1.01),blade);
            rgba.rgb+=glint*float3(.245,.186,.109);
            rgba.rgb=dWarm(rgba.rgb,f.at,f.aux.xy,f.aux.z,1.44);
        } else {
            rgba=inkLod(_Ranger,f.uv,1.15);
            rgba.rgb*=float3(.76,.77,.79);
            rgba.rgb=dWarm(rgba.rgb,f.at,f.aux.xy,f.aux.z,smoothstep(318.0,467.0,f.at.x));
        }
        rgba.a=saturate((rgba.a-.046)*1.174)*dVignette(f.at);
    } else if(k==50) {
        rgba=dFlash(f);
    } else {
        rgba=dFleck(f);
    }
    return rgba;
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
