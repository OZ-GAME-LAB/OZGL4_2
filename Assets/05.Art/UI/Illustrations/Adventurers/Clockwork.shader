Shader "Hidden/GameLab/Illustration/Clockwork" {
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
 if(k==1){box=float4(104,453,397,580);slot=float2(224,0);}
 if(k==2){box=float4(351,556,467,472);slot=float2(1015,0);}
 if(k==3){box=float4(420,677,224,859);slot=float2(0,0);}
 if(k==4){box=float4(393,504,394,473);slot=float2(621,0);}
 if(k==5){box=float4(472,245,198,312);slot=float2(1482,0);}
 if(k==6){box=float4(504,239,86,82);slot=float2(1960,330);}
 if(k==7){box=float4(623,298,136,305);slot=float2(1680,0);}
 if(k==8){box=float4(606,579,170,191);slot=float2(1511,574);}
 if(k==9){box=float4(392,512,263,231);slot=float2(621,473);}
 if(k==10){box=float4(617,555,103,113);slot=float2(884,473);}
 if(k==11){box=float4(613,699,78,197);slot=float2(1960,0);}
 if(k==12){box=float4(370,6,272,262);slot=float2(1015,472);}
 if(k==13){box=float4(451,105,158,148);slot=float2(224,580);}
 if(k==14){box=float4(408,38,232,176);slot=float2(1681,574);}
 if(k==15){box=float4(275,270,280,269);slot=float2(1680,305);}
 if(k==16){box=float4(351,313,224,249);slot=float2(1287,472);}
 if(k==17){box=float4(430,297,68,133);slot=float2(1960,197);}
}
static const float2 sheetSize=float2(2048,896);

float2 rotateDir(float2 d,float a){
    float c=cos(a),s=sin(a);return float2(c*d.x-s*d.y,s*d.x+c*d.y);
}
float ramp(float a,float b,float x){float v=saturate((x-a)/(b-a));return v*v*(3-2*v);}
float patchTime(float a,float b,float c,float d,float s){return ramp(a,b,s)*(1-ramp(c,d,s));}
float hit(float v){return exp2(-v*v);}
float around(float2 a,float2 b,float2 radius){float2 r=(a-b)/radius;return exp2(-dot(r,r));}
float2 perp(float2 v){return float2(-v.y,v.x);}
// The ribcage rides above a supported pelvis. A single shoulder transform
// carries a whole arm, preserving the elbow angle in the original drawing.
static const float2 ROOT=float2(559,560);
static const float2 JAW=float2(531,231);
static const float4 FIRST=float4(0.41,1.78,2.33,3.97), SECOND=float4(5.27,6.69,7.49,9.72), THIRD=float4(9.72,10.59,10.91,11.89);
float softStep(float a,float b,float x){
    float u=saturate((x-a)/(b-a));return u*u*u*(10+u*(6*u-15));
}
float phrase(float t,float4 t0){return softStep(t0.x,t0.y,t)*(1-softStep(t0.z,t0.w,t));}
float windAt(float t){
    float a=t*.5235987755983;
    return 1.475*(.32*sin(3*a+.55)+.26*sin(5*a-.75)+.21*sin(2*a-.31)
        +.94*phrase(t,float4(.29,1.71,2.05,3.67))+.93*phrase(t,float4(5.29,6.99,7.59,9.26)));
}
struct Stance{
    float f,g,j,b,angle,nod,wind;
    float2 hip,rise;
};
Stance pose(){
    Stance s;
    s.f=phrase(tm,FIRST);s.g=phrase(tm,SECOND);s.j=phrase(tm,THIRD);
    float3 impulse=float3(s.f,s.g,s.j);
    s.b=.78*sin(3*turn-.54)+.115*sin(6*turn-.71)+.142*sin(2*turn+.64);
    s.wind=windAt(tm);
    float x=dot(float3(9.1,-14.76,4.488),impulse)+6.4*sin(turn+.18)+5.7*sin(2*turn-.4);
    float y=dot(float3(-3.27,5.355,-2.4157),impulse)-3.648*s.b;
    s.hip=float2(.43*x+2.4*sin(2*turn-.68),.28*y+1.65*sin(3*turn-1.28));
    s.rise=float2(x,y);
    s.angle=dot(float3(0.016,-0.022,0.012),impulse)+.005*s.b;
    s.nod=dot(float3(0.05152,-0.04816,0.0168),impulse)+.012*sin(3*turn-1.7)+.008*sin(2*turn-.5);
    return s;
}
float2 torso(float2 p,Stance s){
    float v=ramp(ROOT.y+24,ROOT.y-146,p.y);
    float2 refPt=float2(ROOT.x,ROOT.y-158);
    float2 top=refPt+s.rise+rotateDir(p-refPt,s.angle);
    return lerp(p+s.hip,top,v);
}
float2 skull(float2 p,Stance s){
    return torso(JAW,s)+rotateDir(p-JAW,s.angle+s.nod);
}
float2 lower(float2 p,Stance s){
    float w=ramp(1250,ROOT.y+55,p.y);
    return p+w*s.hip+float2(1.64*s.b+.72*s.f,.5*s.j)*ramp(ROOT.y+103,970,p.y)*ramp(1225,990,p.y);
}
float2 rigid(float2 p,float2 joint,float angle,Stance s){
    return torso(joint,s)+rotateDir(p-joint,s.angle+angle);
}
float2 grip(float2 p,float2 joint,float2 wrist,float shoulder,float hand,Stance s){
    return rigid(wrist,joint,shoulder,s)+rotateDir(p-wrist,s.angle+shoulder+hand);
}
float fineStar(float2 q){
    float star=hit(length(q)*7.1)*1.26+.17*hit(length(q)*2.87);
    float horizontal=hit(q.y*53)*hit(q.x*2.4);
    float vertical=hit(q.x*61)*hit(q.y*2);
    return (star+.89*max(horizontal,vertical))*ramp(1,.8,length(q));
}
float3 bandLight(float2 p,float2 root,float2 end,float u,float strength,float3 color,float spread){
    float2 axis=normalize(end-root);
    float d=dot(p-root,axis)/length(end-root);
    float off=dot(p-root,perp(axis));
    float a=hit((d-u+.0015*off)/.032),b=hit((d-u)/.124);
    return color*strength*(.52*a+.23*b)*ramp(-.06,.05,d)*ramp(1.03,.97,d)*hit(off/spread);
}

static const float2 BOSS=float2(468,326),LENS=float2(555,165),CORE=float2(582,384);
float2 pendant(float2 p,Stance s){
    float2 a=float2(650,714);
    float angle=.074*sin(6*turn+.41)+.017*sin(5*turn-1.07)+.013*sin(3*turn-.9)
           +.028*(phrase(tm-.24,SECOND)-s.g)-.015*s.f;
    float2 q=torso(a,s)+rotateDir(p-a,angle);
    // Attached ring first, tassel follows the bob a fraction of a beat later.
    q.x+=ramp(823,889,p.y)*3.13*cos(6*turn-.27);
    return q;
}
float2 bodyPart(int k,float2 p,Stance s){
    float2 base=torso(p,s),outPos=base;
    if(k==1){
        float t=ramp(353,984,p.y);
        float edge=ramp(456,109,p.x);
        float w=windAt(tm-.58*t-.21*edge);
        float2 curl=float2(-19.3*w+8.7*cos(4*turn-.014*p.y-.013*p.x),-18.2*w+4*sin(3*turn-.041*p.x-.012*p.y));
        float2 cover=lerp(base,p+s.hip,t);
        outPos=cover+t*(.31+.69*edge)*curl;
        outPos=lerp(outPos,base,ramp(353,440,p.x)*ramp(699,525,p.y));
    }
    if(k==2||k==4){
        float t=ramp(625,990,p.y),edge=ramp(549,708,p.x);
        float w=windAt(tm-.42*t-.17);
        float2 flutter=float2(-8.7*w+5.4*sin(4*turn-.014*p.y),-6.7*w+3.57*sin(3*turn-.023*p.x));
        float open=ramp(496,380,p.x);
        outPos=base+t*(1-.72*around(p,float2(659,829),float2(52,116)))*((.15+.71*edge+.49*open)*flutter+float2(1.5*s.b,0));
    }
    if(k==3)outPos=lower(p,s);
    if(k==2&&p.x<634&&p.x>460)outPos=lerp(outPos,lower(p,s),ramp(810,945,p.y));
    if(k==6)outPos=lerp(base,skull(p,s),ramp(285,232,p.y));
    if(k==7||k==10){
        float2 shortArm=rigid(p,float2(645,352),-.61*s.angle+.003*sin(turn*3-.27),s);
        outPos=lerp(base,shortArm,ramp(334,437,p.y)*ramp(659,521,p.y));
    }
    if(k==8){
        float a=.012*sin(4*turn-.83)-.022*s.f+.011*s.g;
        outPos=torso(float2(665,608),s)+rotateDir(p-float2(665,608),a);
    }
    if(k==11)outPos=pendant(p,s);
    if(k==12||k==13||k==14){
        outPos=skull(p,s);
        float ext=ramp(78,133,abs(p.x-506))+.54*ramp(86,18,p.y);
        if(k!=13)outPos+=ramp(253,212,p.y)*float2(-5.75*s.wind+1.7*cos(turn*4-.018*p.y),-4.1*sin(turn*3-.016*p.x))*ext;
    }
    if(k==15){
        float amount=ramp(427,287,p.x)*ramp(320,487,p.y);
        outPos+=amount*float2(-5*s.wind,4.1*sin(3*turn-.022*p.x));
    }
    if(k==16){
        // All fingers stay in the same local plane as the inset star.
        outPos=rigid(p,float2(493,405),0,s);
        outPos=lerp(outPos,base,ramp(426,548,p.y));
    }
    if(k==17)outPos.x+=ramp(357,421,p.y)*2.17*sin(turn*7-.71);
    return outPos;
}
float awaken(){return phrase(tm,float4(.43,1.67,2.12,3.14))+.79*phrase(tm,float4(5.32,6.48,7.32,8.37));}
float pulse(){return .46+.23*sin(6*turn-.46)+.08*sin(12*turn+.33)+.69*awaken();}
float2 lights(int k,float2 q,Stance s,out float4 aux){
   float2 outPos=0;aux=0;
   float a=awaken(),v=pulse();
   if(k==30){
      float2 at=LENS+float2(-6+10*a,-7+3.56*sin(3*turn-.2));
      aux=float4(.21+.91*a,.54,1.07,1.59);
      outPos=skull(at,s)+rotateDir(q*float2(47,51),-.42+.27*sin(turn*3));
   }
   if(k==31){
      aux=float4(.26+.64*v,1.51,.96,.32);
      outPos=torso(CORE,s)+rotateDir(q*float2(58,68)*(.86+.35*v),-.21+.07*sin(3*turn));
   }
   if(k==32){
      aux=float4(.1+.73*hit((tm-4.79)/.34)+.69*hit((tm-8.44)/.36),1.39,.79,.21);
      outPos=pendant(float2(660,753),s)+rotateDir(q*36,.78);
   }
   if(k==33){
      aux=float4(.08+.53*hit((tm-2.57)/.31)+.42*hit((tm-7.12)/.44),1.24,.72,.35);
      outPos=torso(BOSS,s)+rotateDir(q*34,.34*sin(2*turn));
   }
   return outPos;
}
float3 shine(int k,float2 p,float3 c){
    float a=awaken(),v=pulse();
    float3 warmth=float3(1.11,.51,.069);
    if(k==13){
       float2 q=p-LENS;
       float r=length(q),mask=ramp(20.1,18.5,r);
       float t=atan2(q.y,q.x+.00001);
       float scan=hit((q.x-.42*q.y+17-36*a)/3.84);
       float aperture=hit((r-13.6+3.53*a)/1.29)*(.63+.3*cos(9*t+3*turn));
       float pupil=hit(length(q-float2(-2.5+6*a,1.75*sin(3*turn)))*.127);
       c+=float3(.052,.57,1.04)*mask*(.19*scan+.46*pupil+.35*aperture)*(.53+.87*a);
       c+=warmth*(.07+.16*a)*around(p,float2(488,183),float2(14,12));
    }
    if(k==5||k==16){
       float2 q=p-CORE;
       float d=length(q);
       float spokes=.5+.5*cos(8*atan2(q.y,q.x+.00001)-turn*2);
       float glow=hit(d/43)*(.28+c.g);
       float edge=hit((d-41)/2.5)*spokes;
       c+=warmth*(glow+.37*edge)*v*(k==5?.89:.28);
    }
    if(k==1||k==4||k==15){
       float u=sin(3*turn-.009*p.y-.018*p.x);
       c*=1+.073*u;
       c+=warmth*.055*c.r*hit((p.y+.4*p.x-795-182*sin(2*turn))/47);
    }
    if(k==12||k==14)c*=1+.037*sin(3*turn-.021*p.x);
    if(k==4&&p.x>603&&p.x<729&&p.y>=728&&p.y<=927){
        float shift=-.074*sin(6*turn+.41)-.017*sin(5*turn-1.07)-.013*sin(3*turn-.9);
        float caster=661+(p.y-714)*shift;
        c*=1-.38*around(p,float2(caster+1.6,862),float2(25,37))-.31*around(p,float2(caster-4,785),float2(31,40));
    }
    if(k==11){
        float t=hit((p.x+.33*p.y-906+15*sin(6*turn))/6);
        c+=warmth*(.18*t)*(.31+c.r);
    }
    return c;
}
// Anchor the highlight and its orbiting sparks on the same transformed joint as the artwork.
float2 markAt(int k,float2 q,Stance s,out float4 aux){
   float j=k-61;
   float u=frac(cycle*4+.618033989*j);
   float a=j*2.39996+2*turn+u*1.41;
   float seed=frac(17.38+.381969*j);
   float pulse=awaken();
   float2 origin=skull(LENS,s);
   float2 reach=float2(78,78);
   float2 uv=q*reach;
   float2 local=uv;
   aux=float4(pulse,0,0,0);
   if(k>60){
      float life=sin(3.14159265*u);
      float2 radial=float2(cos(a),sin(a));
      float2 drift=0;
      float2 flake=float2(1,1);
      drift=radial*(34+15*seed)+float2(16*u,-8*u);flake=float2(.55,.74);
      aux=float4(pulse*life*life,seed,u,1);
      local=drift+rotateDir(q*flake*(11.2+seed*9.7),.24*cos(a)+.21);
   }
   return origin+local;
}
float4 markLight(Layer f){
   float2 q=f.uv*2-1;
   float on=f.aux.x;
   if(on<.0001)return 0;
   float3 warm=float3(.052,.63,.97),bright=float3(1.43,1.04,.52);
   if(f.part>60){
      float v=fineStar(q);
      float z=hit(length(q)*3.7);
      return float4(lerp(warm,bright,.4+.46*f.aux.y)*(1+1.35*v),saturate(on*(1.15*v+.35*z)));
   }
   float d=length(q),a=atan2(q.y,q.x+.00001);
   float soft=0,sharp=0;
   // An iris opens. Its index advances by a short sector while illuminated.
   float r=.45+.12*on;
   float spin=a+2*turn-.72*on;
   float index=pow(saturate(.5+.5*cos(12*spin)),8);
   float triad=pow(saturate(.5+.5*cos(3*spin)),2);
   float outer=hit((d-r-.042)/.009)*triad;
   float ticks=hit((d-r-.097)/.061)*index;
   float hand=hit((d-.38)/.29)*pow(saturate(.5+.5*cos(spin)),53);
   float flash=hit((q.y+.11*q.x)/.017)*hit(q.x*1.1);
   soft=.55*hit(d/.33)+.14*hit((d-r)/.12)+.17*hand;
   sharp=.91*hit((d-r)/.014)+.86*ticks+.78*outer+.65*hand+.68*flash+fineStar(q*2.4);
   float3 tint=lerp(warm,bright,saturate(sharp*1.43+soft*.41));
   float alpha=saturate(on*ramp(1,.86,d)*(soft+sharp));
   return float4(tint*(1+.71*sharp),alpha);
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
