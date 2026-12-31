Shader "Hidden/GameLab/Illustration/Kunoichi" {
  Properties {
     _Source ("Source", 2D) = "white" {}
     _Seconds ("Time", Float) = 0
     _Period ("Period", Float) = 12
     _Tile ("Source UV", Vector) = (0,0,1,1)
     
 _Joints ("_Joints", 2D) = "white" {}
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
    sampler2D _Joints;

    sampler2D _Source;
float4 _InspectView;
float _Seconds, _Period;
float4 _Tile;
#define tm (_Seconds)
#define cycle (_Seconds / _Period)
#define turn (6.283185307179586 * cycle)
static const float2 ART = float2(1024.0, 1536.0);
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

    // Original drawing in pixels, followed by the corresponding atlas origin.
void section(int k,out float4 box,out float2 slot){
 box=0;slot=0;
 if(k==1){box=float4(30,2,457,534);slot=float2(583,0);}
 if(k==2){box=float4(595,262,312,97);slot=float2(1624,703);}
 if(k==3){box=float4(556,138,452,181);slot=float2(583,534);}
 if(k==4){box=float4(180,746,583,787);slot=float2(0,0);}
 if(k==5){box=float4(361,582,140,200);slot=float2(1272,410);}
 if(k==6){box=float4(416,535,235,247);slot=float2(1457,358);}
 if(k==7){box=float4(378,256,261,358);slot=float2(1457,0);}
 if(k==8){box=float4(588,298,95,169);slot=float2(1901,513);}
 if(k==9){box=float4(476,454,156,90);slot=float2(583,715);}
 if(k==10){box=float4(266,291,185,410);slot=float2(1272,0);}
 if(k==11){box=float4(52,667,318,261);slot=float2(1718,0);}
 if(k==12){box=float4(345,291,102,135);slot=float2(1262,610);}
 if(k==13){box=float4(511,259,232,433);slot=float2(1040,0);}
 if(k==14){box=float4(651,678,322,252);slot=float2(1718,261);}
 if(k==15){box=float4(411,567,141,81);slot=float2(739,715);}
 if(k==16){box=float4(524,598,121,133);slot=float2(1035,636);}
 if(k==17){box=float4(394,197,212,136);slot=float2(1412,605);}
 if(k==18){box=float4(402,65,209,190);slot=float2(1692,513);}
 if(k==19){box=float4(402,26,222,203);slot=float2(1040,433);}
}
static const float2 sheetSize=float2(2048,896);
static const float curveY=867.5;

float2 rotateDir(float2 d,float a){
    float c=cos(a),s=sin(a);return float2(c*d.x-s*d.y,s*d.x+c*d.y);
}
float ramp(float a,float b,float x){float v=saturate((x-a)/(b-a));return v*v*(3-2*v);}
float patchTime(float a,float b,float c,float d,float s){return ramp(a,b,s)*(1-ramp(c,d,s));}
float hit(float v){return exp2(-v*v);}
float around(float2 a,float2 b,float2 radius){float2 r=(a-b)/radius;return exp2(-dot(r,r));}
float2 perp(float2 v){return float2(-v.y,v.x);}
static const float2 ROOT=float2(512,609), JAW=float2(507,223);
static const float4 FIRST=float4(0.27,1.73,2.16,4.34), SECOND=float4(5.01,6.49,6.77,8.78), THIRD=float4(9.03,10.24,10.46,11.76);
float softStep(float a,float b,float x){
    float u=saturate((x-a)/(b-a));return u*u*u*(10+u*(6*u-15));
}
float phrase(float t,float4 a){return softStep(a.x,a.y,t)*(1-softStep(a.z,a.w,t));}
float windAt(float t){
    float a=t*.5235987756;
    return .37*sin(3*a+.37)+.24*sin(5*a-.73)+.19*sin(2*a-.4)
        +.98*phrase(t,float4(.34,1.43,2.17,3.65))+1.01*phrase(t,float4(5.45,6.76,7.33,9.73));
}
struct Stance{
    float f,g,j,b,angle,nod,tilt,wind;
    float2 hip,rise;
};
Stance pose(){
    Stance s;
    float a=turn;
    s.f=phrase(tm,FIRST);s.g=phrase(tm,SECOND);s.j=phrase(tm,THIRD);
    s.b=.78*sin(3*a-.54)+.115*sin(6*a-.71)+.142*sin(2*a+.64);
    s.hip=float2(-11.7*s.f+14.8*s.g-4.8*s.j+7.65*sin(a+.16)+1.65*sin(2*a-.7),2.65*s.f+11.75*s.g+3*s.j+2.3*sin(2*a+.4)+.7*sin(3*a-.4));
    float x=s.hip.x-9.45*s.f+6.87*sin(2*a-.44)+7.1*s.j+2.87*s.g;
    float y=-8.64*s.b+19.7*s.g+3.8*s.f+4.1*s.j+1.8;
    s.rise=float2(x,.5*(y-4+sqrt((y+4)*(y+4)+2)));
    s.angle=.0036*s.b-.007*s.f+.012*s.g-.008*s.j;
    s.tilt=.011*sin(2*a-.04)-.023*s.f+.029*s.g-.015*s.j;
    s.nod=.029*phrase(tm-.08,FIRST)-.036*phrase(tm-.11,SECOND)+.022*phrase(tm-.14,THIRD)+.009*sin(3*a-1.6);
    s.wind=windAt(tm);
    return s;
}
// The whole pelvis rolls on the supporting leg. Both soles stay in bind position.
float2 pelvis(float2 p,Stance s){
    return ROOT+s.hip+rotateDir(p-ROOT,s.tilt);
}
float2 torso(float2 p,Stance s){
    float2 rib=float2(527,386);
    return lerp(pelvis(p,s),rib+s.rise+rotateDir(p-rib,s.angle),ramp(589,412,p.y));
}
float2 skull(float2 p,Stance s){
    float yaw=-.044*s.f+.058*s.g-.027*s.j+.015*sin(2*turn-.27);
    float depth=35*around(p,float2(551,173),float2(60,50));
    float2 q=p-JAW;
    q.x=q.x*cos(yaw)+depth*sin(yaw);
    return torso(JAW,s)+rotateDir(q,s.angle+s.nod);
}
float2 legs(float2 p,Stance s){
    float z=ramp(744,1012,p.y);
    float side=ramp(438,551,p.x);
    float2 support=s.hip+float2((1-side)*1.8*s.g,0);
    float2 bend=float2((.6-5*side)*s.g-.74*s.b+2.16*s.f,2.3*s.g-1.7*s.f);
    float2 knee=p+.44*support+bend;
    return lerp(lerp(pelvis(p,s),knee,z),p,ramp(976,1253,p.y));
}
float2 armJoint(float2 p,float2 shoulder,float angle,Stance s){
    return torso(shoulder,s)+rotateDir(p-shoulder,angle);
}
float fineStar(float2 q){
    float v=hit(length(q)*6.8)*1.18+.14*hit(length(q)*2.69);
    float horizontal=hit(q.y*52)*hit(q.x*2.4);
    float vertical=hit(q.x*61)*hit(q.y*2);
    return (v+.92*max(horizontal,vertical))*ramp(1,.81,length(q));
}
float3 bandLight(float2 p,float2 origin,float2 end,float u,float strength,float3 color,float spread){
    float2 axis=normalize(end-origin);
    float d=dot(p-origin,axis)/length(end-origin);
    float off=dot(p-origin,perp(axis));
    return color*strength*(.65*hit((d-u+.0015*off)/.042)+.25*hit((d-u)/.148))*ramp(-.08,.08,d)*ramp(1.03,.97,d)*hit(off/spread);
}

float blinkAt(float t,float peak,float span){
   float v=(t-peak)/span;
   return patchTime(-.82,-.12,.13,1.45,v);
}

float3 eyeSurface(float2 p,float3 initial,float2 a,float2 b,float close,float look,float offsetX){
    float2 axis=normalize(b-a);
    float2 local=float2(dot(p-a,axis),dot(p-a,perp(axis)));
    float u=local.x/length(b-a),v=local.y/1.26;
    float arc=saturate(4*u*(1-u));
    float mask=ramp(-.09,.065,u)*ramp(1.08,.97,u)*ramp(6.1,3.65,v)*ramp(-10.5,-6.4,v);
    float top=-6.18*arc+.25*(u-.5),bottom=2.05*arc;
    float lid=lerp(top,2.15*arc,close);
    float2 delta=float2(1.54*look+.31*offsetX,.71*look+.18*offsetX);
    float zone=ramp(.08,.26,u)*ramp(.95,.8,u)*ramp(top-.5,top+1.88,v)*ramp(bottom+.87,bottom-1.25,v);
    float3 iris=original((p-delta*zone)/ART).rgb;
    float3 col=lerp(initial,iris,mask);
    float2 center=a+(b-a)*saturate(u);
    float3 lidUpper=original((center+perp(axis)*((top-3.75)*1.26))/ART).rgb;
    float3 lidLower=original((center+perp(axis)*(5.95*1.26))/ART).rgb;
    float3 skin=lerp(lidUpper,lidLower,ramp(-6,2,v)*.64)*float3(1.02,.958,.949);
    float cover=ramp(lid+1.1,lid-.44,v)*ramp(top-4.5,top-1.45,v)*saturate(close*4.32);
    col=lerp(col,skin,mask*cover);
    float lineWidth=.69+.61*arc;
    float lash=ramp(lineWidth+.58,lineWidth-.57,abs(v-lid))*(.38+.61*sqrt(arc));
    float3 lashColor=float3(.035,.009,.012);
    col=lerp(col,lashColor,lash*mask*saturate(close*4));
    col*=1-.17*hit((v-lid+3.43)/.78)*mask*arc*close;
    return col;
}
float3 expression(float2 p,float3 col){
 float blink=max(max(max(max(max(0.0,blinkAt(tm,0.43,0.111)),blinkAt(tm,3.69,0.134)),blinkAt(tm,5.217,0.096)),blinkAt(tm,8.31,0.12)),blinkAt(tm,10.74,0.109));
 float look=-.86*phrase(tm,float4(.14,.69,2.03,2.96))+.62*phrase(tm,float4(4.9,5.63,7.43,8.13))-.41*phrase(tm,float4(9.24,9.95,10.72,11.43));
 float glance=.62*sin(2*turn+.41)-1.19*phrase(tm,float4(9.52,9.94,10.59,11.37));
 if(p.x>507&&p.x<544&&p.y>166&&p.y<193)col=eyeSurface(p,col,float2(511.3,183.6),float2(539.4,180.1),blink,look,glance);
 if(p.x>561&&p.x<589&&p.y>153&&p.y<184)col=eyeSurface(p,col,float2(565.8,174.7),float2(584.2,167.4),blink,look,glance);
 return col;
}
// The six displacement channels are periodic samples of three damped two-axis masses.
float2 responseAt(float c){
    float2 where=float2(16.5+720*frac(cycle),curveY+4*c);
    float x=inkLod(_Joints,where/sheetSize,0).a;
    float y=inkLod(_Joints,(where+float2(0,4))/sheetSize,0).a;
    return (float2(x,y)-.5)*15;
}
float2 bust(float2 p,Stance s){
    // Keep the upper seam and the underarm anchored. Lateral travel drops
    // near the rib cage, with more vertical freedom along the bottom arc.
    float2 q=(p-float2(636,392))/float2(47,55);
    float fulcrum=ramp(300,371,p.y)*ramp(478,434,p.y)*ramp(584,627,p.x);
    float2 u=responseAt(0);
    float lag=3*turn-.94;
    float lung=.74*sin(lag)+.105*sin(2*lag+.22)+.142*sin(2*turn+.36);
    float lift=lung+.27*s.f-.22*s.g+.13*s.j;
    float2 carry=float2(2.02*u.x+.44*u.y,2.96*u.y-.31*u.x);
    float2 volume=float2((6.62+1.63*q.x-1.71*q.y)*lift,(-7.48+2.19*q.y-.68*q.x)*lift);
    // Recover some volume horizontally during the vertical deceleration.
    float2 compression=float2(1.14*q.x,-1.30*q.y)*(.45*u.y+.28*lift);
    float2 upperShift=fulcrum*(carry+volume+compression);
    return torso(p,s)+upperShift;
}
float2 hipCloth(float2 p,Stance s){
    // Both volumes share the seam, but release the load at different times.
    float t=ramp(420,530,p.x+.09*(p.y-649));
    float2 u=lerp(responseAt(2),responseAt(4),t);
    float start=574+.13*(p.x-443);
    float end=644+.064*(p.x-443);
    float rise=ramp(start,end,p.y)*ramp(800,721,p.y);
    float2 q=float2((p.x-499)/133,(p.y-676)/91);
    float lag=tm-.18-.124*t;
    float f=phrase(lag,FIRST),g=phrase(lag,SECOND),j=phrase(lag,THIRD);
    float sway=4.03*f-4.87*g+2.12*j+2.64*sin(2*turn-.55);
    float dip=3.33*g-1.3*f+2.32*sin(3*turn-1.73-.49*t);
    float weight=(2*t-1)*(3.41*f-4.14*g+1.87*j+1.16*sin(2*turn-.62));
    float2 carry=float2(3.04*u.x+.46*u.y,3.65*u.y-.38*u.x);
    float2 pressure=float2((.90-.53*q.y)*sway+.91*q.x*dip,weight+(.93-.76*q.y)*dip+.65*q.x*sway);
    // The hanging weight damps movement directly underneath the pouch.
    float contact=ramp(502,551,p.x)*ramp(587,637,p.y)*ramp(758,712,p.y);
    float2 lowerShift=rise*(carry+pressure)*(1-.59*contact);
    return legs(p,s)+lowerShift;
}

static const float2 PLATE=float2(394,356),BARE=float2(560,306);
static const float2 CUFF0=float2(295,690),CUFF1=float2(710,697);
float swing(int side,Stance s){
    float pendulum=(s.rise.x-s.hip.x)*.00176+.0088*sin(3*turn-1.1)+.004*cos(2*turn-.08);
    return pendulum+(side==0?.011-.005*s.f+.016*s.g:-.013-.014*s.f+.004*s.g);
}
// The wrist inherits its rigid arm's rotation. There is no separate elbow deformation.
float2 arm(float2 p,int side,Stance s){
    return armJoint(p,side==0?PLATE:BARE,swing(side,s),s);
}
float2 dagger(float2 p,int side,Stance s){
    float2 wrist=side==0?CUFF0:CUFF1;
    float grip=swing(side,s)+.021*sin(turn*3-2.34)+.011*cos(turn*2-1.71);
    grip+=side==0?.042*phrase(tm-.15,FIRST)-.027*phrase(tm-.17,SECOND):-.034*phrase(tm-.22,FIRST)+.017*phrase(tm-.2,SECOND);
    return arm(wrist,side,s)+rotateDir(p-wrist,grip);
}
float2 tailHair(float2 p,Stance s){
    float2 root=float2(437,76);
    float u=saturate((p.y-69)/630+(432-p.x)/790);
    float f=ramp(.08,.97,u);
    float a=turn-.395*u;
    float wind=windAt(tm-.55*u);
    float angle=.038*sin(2*a-.88)+.028*sin(3*a-1.2)+.034*wind;
    float2 shift=float2(10.41*sin(3*a-.013*p.y)-12.1*wind,-21*wind+6.8*cos(4*a-.017*p.x-.011*p.y));
    float2 anchored=skull(p,s);
    float2 orbit=skull(root,s)+rotateDir(p-root,.41*s.nod+angle);
    float2 v=lerp(anchored,orbit,f*.76)+shift*f;
    v.x+=f*10*(phrase(tm-.53*u,SECOND)-s.g);
    // Smoothly ease the tips back inside the available transparent margin.
    v.x+=ramp(93,33,p.x)*max(0,17-v.x);
    return v;
}
float2 scarf(float2 p,int k,Stance s){
    float2 anchor=torso(float2(555,263),s);
    float u=ramp(631,984,p.x);
    float lag= .67*u+(k==2?.29:0);
    float w=windAt(tm-lag);
    float ph=turn-lag*.52359878;
    float overlap=ramp(724,833,p.x);
    float div=(k==2?1:-1)*(.35+.65*overlap);
    float a=.022*sin(3*ph-.42)+.021*div*sin(2*turn-1.14)-.029*w;
    float2 wave=float2(7.3*w+3.61*sin(4*ph-.02*p.x),-19.2*w+10.72*sin(4*ph-.015*p.x-.003*p.y)+6.23*div*cos(5*ph-.013*p.x));
    float2 v=lerp(torso(p,s),anchor+rotateDir(p-float2(555,263),a),u)+u*wave;
    v.x-=ramp(891,992,p.x)*max(0,v.x-1011);
    return v;
}
float pocketYaw(Stance s){
    return s.tilt+.023*sin(3*turn-1.74)+.018*sin(2*turn-.7)-.025*s.g;
}
float2 pouch(float2 p,Stance s){
    float2 center=float2(563,616);
    float2 seat=float2(568,668);
    float2 drift=.51*(hipCloth(seat,s)-legs(seat,s));
    return pelvis(center,s)+drift+rotateDir(p-center,pocketYaw(s));
}
float2 bodyPart(int k,float2 p,Stance s){
    float2 base=torso(p,s),v=base;
    if(k==1)v=tailHair(p,s);
    if(k==2||k==3)v=scarf(p,k,s);
    if(k==4||k==5||k==6)v=hipCloth(p,s);
    if(k==8)v=bust(p,s);
    if(k==10||k==13){
       int side=k==10?0:1;
       float2 limb=arm(p,side,s);
       float2 held=dagger(p,side,s);
       v=lerp(base,limb,ramp(side==0?359:316,side==0?467:422,p.y));
       v=lerp(v,held,ramp(654,718,p.y));
    }
    if(k==11||k==14){
       int side=k==11?0:1;
       v=lerp(arm(p,side,s),dagger(p,side,s),ramp(654,718,p.y));
    }
    if(k==12)v=lerp(base,arm(p,0,s),ramp(354,477,p.y));
    if(k==15)v=pelvis(p,s);
    if(k==16)v=lerp(pelvis(p,s),pouch(p,s),ramp(594,635,p.y));
    if(k==17){
        v=lerp(skull(p,s),base,ramp(198,258,p.y));
        v+=ramp(580,536,p.x)*ramp(306,232,p.y)*float2(-1.1*s.wind,-.83*s.b)*ramp(220,264,p.y);
    }
    if(k==18||k==19){
        v=skull(p,s);
        if(k==19){
            float strand=ramp(527,445,p.x)*ramp(111,188,p.y)*ramp(232,184,p.y);
            v+=strand*float2(-3.46*s.wind+1.17*cos(5*turn-.036*p.y),-2.52*s.wind);
        }
    }
    return v;
}
float gleamTime(int side){
    return side==0?max(ramp(.73,2.29,tm)*(1-ramp(3,4,tm)),ramp(7.05,8.44,tm))
                  :max(ramp(1.18,2.81,tm)*(1-ramp(3.6,4.41,tm)),ramp(6.16,7.64,tm));
}
float gleamOn(int side){
    return side==0?phrase(tm,float4(.69,1.28,1.89,2.35))+.65*phrase(tm,float4(7.02,7.5,8.06,8.47)):
                   .87*phrase(tm,float4(1.15,1.67,2.35,2.93))+phrase(tm,float4(6.11,6.57,7.25,7.73));
}
float2 bladePoint(int side,float t){
   float2 a=side==0?float2(218,812):float2(802,809);
   float2 b=side==0?float2(133,904):float2(889,903);
   float2 c=side==0?float2(60,920):float2(965,922);
   return lerp(lerp(a,b,t),lerp(b,c,t),t);
}
float2 lights(int k,float2 q,Stance s,out float4 aux){
    int side=k==30?0:1;
    float2 v=dagger(bladePoint(side,gleamTime(side)),side,s)+rotateDir(q*51,.35);
    aux=float4(.37*gleamOn(side),.57,1.17,.86);
    if(k==32){
        v=pouch(float2(591,658),s)+rotateDir(q*37,.4);
        aux=float4(.82*hit((tm-3.29)/.29)+.63*hit((tm-9.16)/.42),1.37,.91,.36);
    }
    return v;
}
float3 shine(int k,float2 p,float3 c){
    if(k==18)c=expression(p,c);
    if(k==1||k==19)c*=1+.065*sin(3*turn-.011*p.x-.014*p.y);
    if(k==2||k==3)c*=1+.107*ramp(592,848,p.x)*sin(turn*4-.018*p.x-.008*p.y);
    if(k==5||k==6)c*=1+.032*around(p,float2(436,658),float2(111,67))*sin(2*turn+.63);
    if(k==11||k==14){
        int side=k==11?0:1;
        float u=gleamTime(side);
        float2 a=bladePoint(side,0),b=bladePoint(side,1);
        c+=bandLight(p,a,b,u,gleamOn(side),float3(.18,1.16,.75),38);
        c+=float3(.07,.48,.27)*gleamOn(side)*around(p,bladePoint(side,u),float2(24,19));
    }
    if(k==12||k==15||k==16)c+=float3(.081,.049,.009)*max(0,sin(3*turn-.021*p.x-.012*p.y))*max(.0,c.g-.04);
    return c;
}
float2 markAt(int k,float2 q,Stance s,out float4 aux){
    int side=k>=66?1:0;
    float j=k-(side==0?60:66);
    float u=gleamTime(side);
    float d=side==0?-1:1;
    float power=gleamOn(side);
    float2 anchor=dagger(bladePoint(side,u),side,s);
    float2 v=anchor;
    if(j==0){
        aux=float4(power,0,0,d);
        v+=rotateDir(q*float2(72,55),d*(.84-.57*u));
    }else{
        float life=frac(cycle*6+.381966*j);
        float r=sin(3.14159265*life);
        float t=max(.0,u-.29*life);
        float2 drift=float2(-d*(17+4*j)*life,-(26+9.7*j)*life+9*life*life);
        aux=float4(power*r*r,.71,life,d);
        v=dagger(bladePoint(side,t),side,s)+drift+rotateDir(q*float2(15,19),d*.38);
    }
    return v;
}
float4 markLight(Layer f){
    float2 q=f.uv*2-1;
    float beam=hit(q.y/.022)*hit(q.x*1.46);
    float glow=hit(length(q*float2(1,1.43))/.41);
    float core=fineStar(rotateDir(q,-f.aux.w*.51));
    float strength=f.aux.y>0?core+.12*glow:.71*beam+.36*glow+core;
    float edge=ramp(1,.83,length(q));
    float3 c=lerp(float3(.023,.83,.46),float3(.97,1.44,1.15),saturate(core+.51*beam));
    return float4(c*(1.04+.84*core),saturate(f.aux.x*strength*edge));
}

float2 placeArt(int k,float2 uv,out float4 aux){
    Stance s=pose(); float2 pos=0; aux=0;
    if(k>=60){pos=markAt(k,uv*2-1,s,aux);}
    else if(k>=30){pos=lights(k,uv*2-1,s,aux);}
    else{
        float4 box;float2 slot;section(k,box,slot);
        float2 p=box.xy+uv*box.zw;
        aux=float4(p,slot+uv*box.zw);
        pos=bodyPart(k,p,s);
        if(k==6)aux.xy=rotateDir(pos-pouch(float2(583,668),s),-pocketYaw(s)-.207);
    }
    return pos;
}
float4 paintArt(Layer f){
    float4 color=0;
    if(f.part>=60){color=markLight(f);}
    else if(f.part>=30){
        float glow=fineStar(f.uv*2-1);
        color=float4(f.aux.yzw*(1+.79*glow),saturate(glow*f.aux.x));
    }else{
        float2 uv=f.aux.zw;
        float2 p=f.aux.xy;
        color=ink(_Joints,uv/sheetSize);
        if(f.part==6){
            float2 box=max(abs(p-float2(1.8,3.5))-float2(44.5,44.5),0);
            float shade=ramp(21,4,length(box));
            color.rgb*=1-.31*shade;
            float4 rect;float2 slot;section(6,rect,slot);
            p=rect.xy+f.uv*rect.zw;
        }
        color.rgb=shine(f.part,p,color.rgb);
    }
    return color;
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
