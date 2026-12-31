Shader "Hidden/GameLab/Illustration/Adventurer" {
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
 if(k==1){box=float4(269,66,404,366);slot=float2(922,0);}
 if(k==2){box=float4(404,678,296,844);slot=float2(0,0);}
 if(k==3){box=float4(638,266,136,327);slot=float2(1326,0);}
 if(k==4){box=float4(419,233,282,285);slot=float2(1462,0);}
 if(k==5){box=float4(366,510,373,266);slot=float2(1462,285);}
 if(k==6){box=float4(482,283,221,212);slot=float2(1102,366);}
 if(k==7){box=float4(316,414,155,230);slot=float2(1835,235);}
 if(k==8){box=float4(39,608,353,624);slot=float2(296,0);}
 if(k==9){box=float4(361,252,181,235);slot=float2(1835,0);}
 if(k==10){box=float4(481,185,151,119);slot=float2(649,387);}
 if(k==11){box=float4(439,17,180,216);slot=float2(922,366);}
 if(k==12){box=float4(414,91,132,218);slot=float2(1326,327);}
 if(k==13){box=float4(493,459,176,88);slot=float2(1835,465);}
 if(k==14){box=float4(692,441,273,387);slot=float2(649,0);}
}
static const float2 sheetSize=float2(2048,896);
static const float curveY=880.5;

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
static const float2 ROOT=float2(583,533);
static const float2 JAW=float2(545,208);
static const float4 FIRST=float4(0.32,1.78,2.16,4.25), SECOND=float4(5.18,6.92,7.38,9.61), THIRD=float4(9.44,10.44,10.71,11.96);
float softStep(float a,float b,float x){
    float u=saturate((x-a)/(b-a));return u*u*u*(10+u*(6*u-15));
}
float phrase(float t,float4 t0){return softStep(t0.x,t0.y,t)*(1-softStep(t0.z,t0.w,t));}
float windAt(float t){
    float a=t*.5235987755983;
    return 1.2495*(.32*sin(3*a+.55)+.26*sin(5*a-.75)+.21*sin(2*a-.31)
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
    float x=dot(float3(-14.384,14.964,-5.916),impulse)+6.4*sin(turn+.18)+5.7*sin(2*turn-.4);
    float y=dot(float3(-5.244,7.41,-4.332),impulse)-8.2917*s.b;
    s.hip=float2(.43*x+2.4*sin(2*turn-.68),.28*y+1.65*sin(3*turn-1.28));
    s.rise=float2(x,y);
    s.angle=dot(float3(-0.013,0.014,-0.008),impulse)+.005*s.b;
    s.nod=dot(float3(-0.02688,0.02912,-0.01232),impulse)+.012*sin(3*turn-1.7)+.008*sin(2*turn-.5);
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

float blinkAt(float t,float peak,float span){
   float v=(t-peak)/span;
   return patchTime(-.82,-.12,.13,1.45,v);
}

float3 eyeSurface(float2 p,float3 initial,float2 a,float2 b,float close,float look,float offsetX){
    float2 axis=normalize(b-a);
    float2 local=float2(dot(p-a,axis),dot(p-a,perp(axis)));
    float u=local.x/length(b-a),v=local.y/1.29;
    float arc=saturate(4*u*(1-u));
    float mask=ramp(-.09,.065,u)*ramp(1.08,.97,u)*ramp(6.1,3.65,v)*ramp(-10.5,-6.4,v);
    float top=-6.18*arc+.25*(u-.5),bottom=2.05*arc;
    float lid=lerp(top,2.15*arc,close);
    float2 delta=float2(1.54*look+.31*offsetX,.71*look+.18*offsetX);
    float zone=ramp(.08,.26,u)*ramp(.95,.8,u)*ramp(top-.5,top+1.88,v)*ramp(bottom+.87,bottom-1.25,v);
    float3 iris=original((p-delta*zone)/ART).rgb;
    float3 col=lerp(initial,iris,mask);
    float2 center=a+(b-a)*saturate(u);
    float3 lidUpper=original((center+perp(axis)*((top-3.75)*1.29))/ART).rgb;
    float3 lidLower=original((center+perp(axis)*(5.95*1.29))/ART).rgb;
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
 float blink=max(max(max(max(max(0.0,blinkAt(tm,0.462,0.109)),blinkAt(tm,3.81,0.132)),blinkAt(tm,5.871,0.097)),blinkAt(tm,8.584,0.12)),blinkAt(tm,10.919,0.103));
 float look=-phrase(tm,float4(.22,.69,2.13,2.74))+.84*phrase(tm,float4(5.57,6.08,7.39,8.54));
 float glance=.62*sin(2*turn+.41)-1.19*phrase(tm,float4(9.52,9.94,10.59,11.37));
 if(p.x>476&&p.x<518&&p.y>145&&p.y<170)col=eyeSurface(p,col,float2(480.2,161),float2(513.5,159.3),blink,look,glance);
 if(p.x>538&&p.x<580&&p.y>127&&p.y<161)col=eyeSurface(p,col,float2(542.2,151.5),float2(575.1,141.1),blink,look,glance);
 return col;
}
// The fastenings stay attached. Only the fitted cloth between them can settle.
float2 clothOffset(float2 p,float4 edge,float2 center,float2 radius,float expansion,Stance s){
    float u=16.5+720*frac(cycle);
    float left=inkLod(_Joints,float2(u,curveY)/sheetSize,0).a;
    float right=inkLod(_Joints,float2(u,curveY+4)/sheetSize,0).a;
    float follow=inkLod(_Joints,float2(u,curveY+8)/sheetSize,0).a;
    float t=ramp(center.x-radius.x*.65,center.x+radius.x*.65,p.x);
    float2 softMotion=(float2(follow,lerp(left,right,t))-.5)*15;
    float2 q=(p-center)/radius;
    float w=ramp(edge.x,center.x-.48*radius.x,p.x)*ramp(edge.z,center.x+.64*radius.x,p.x)
           *ramp(edge.y,center.y-.19*radius.y,p.y)*ramp(edge.w,center.y+.22*radius.y,p.y);
    softMotion+=expansion*s.b*float2(1.65*q.x,1.53*q.y-1.84);
    return w*softMotion;
}
static const float2 SWORD_ARM=float2(465,321), WRIST=float2(333,643), SHIELD_ARM=float2(668,336);
float shoulder(Stance s){return .003+.0075*sin(3*turn-1.74)-.014*s.f+.018*s.g-.007*s.j;}
float2 hand(float2 p,Stance s){
    float bend=.014*phrase(tm-.12,FIRST)-.019*phrase(tm-.136,SECOND)+.006*sin(3*turn-2.03);
    return grip(p,SWORD_ARM,WRIST,shoulder(s),bend,s);
}
float2 guardArm(float2 p,Stance s){
    return rigid(p,SHIELD_ARM,-.024*s.f+.012*s.g-.007*sin(3*turn-.73),s);
}
float2 shield(float2 p,Stance s){
    float2 elbow=float2(748,549);
    float angle=-.018*s.f+.023*s.g-.008*sin(3*turn-.97);
    float2 centerP=guardArm(elbow,s);
    // The hidden hand takes the weight through a strap behind the boss.
    return centerP+rotateDir(p-elbow,s.angle+angle)+float2(-3.4,-11.35)*s.f;
}
float2 bodyPart(int k,float2 p,Stance s){
    float2 base=torso(p,s),outPos=base;
    if(k==1){
        float2 fixedHair=skull(p,s);
        float trail=saturate((521-p.x)/241+.28*ramp(185,398,p.y));
        float w=windAt(tm-.48*trail);
        float freeEnd=ramp(424,267,p.x)*ramp(111,243,p.y)*lerp(1,ramp(394,341,p.x),ramp(288,363,p.y));
        float2 flutter=float2(-10.7*w+4.87*sin(3*turn-2.62*trail),-20.8*w+5.7*sin(5*turn-.017*p.x-.009*p.y));
        float2 v=lerp(fixedHair,base,ramp(189,279,p.y)*ramp(317,477,p.x));
        v+=flutter*freeEnd;
        v.x+=6.17*ramp(598,662,p.x)*ramp(109,238,p.y)*sin(3*turn-.016*p.y);
        outPos=v;
    }
    if(k==3)outPos=lerp(base,guardArm(p,s),ramp(318,397,p.y));
    if(k==5||k==2){
        float along=ramp(568,762,p.y);
        float off=(p.x-578)/199;
        float w=windAt(tm-.17-.23*along);
        float2 flutter=float2(-6.7*w+2.5*sin(4*turn+.024*p.x),-4.8*abs(off)*w+2.9*sin(3*turn+.022*p.x));
        float2 hem=base+along*flutter;
        hem=lerp(hem,shield(p,s),ramp(619,697,p.x)*ramp(577,668,p.y));
        outPos=k==5?hem:lerp(lower(p,s),hem,ramp(867,770,p.y));
    }
    if(k==6)outPos=base+clothOffset(p,float4(498,315,709,478),float2(604,399),float2(99,68),1,s);
    if(k==7)outPos= rigid(p,SWORD_ARM,shoulder(s),s);
    if(k==8)outPos= hand(p,s);
    if(k==9){
        float2 v=rigid(p,SWORD_ARM,shoulder(s),s);
        outPos=lerp(base,v,ramp(291,416,p.y)*ramp(532,489,p.x));
    }
    if(k==10)outPos= lerp(base,skull(p,s),ramp(248,186,p.y));
    if(k==11)outPos= skull(p,s);
    if(k==12){
        float z=ramp(174,250,p.y);
        outPos=lerp(skull(p,s),base,z)+z*ramp(300,232,p.y)*float2(-1.73*s.wind+1.43*cos(4*turn-.03*p.y),-1.22*s.b);
    }
    if(k==14)outPos= shield(p,s);
    return outPos;
}
float bladeStep(){return ramp(6.19,7.92,tm);}
float swordCatch(){return patchTime(6.02,6.56,7.64,8.15,tm);}
float blueCatch(){return patchTime(.59,1.49,2.02,2.87,tm)+.57*patchTime(8.77,9.49,9.92,10.75,tm);}
float2 lights(int k,float2 q,Stance s,out float4 aux){
    float2 outPos=0;aux=0;
    if(k==30){
        aux=float4(.11+.68*blueCatch(),.47,1.15,1.54);
        outPos=shield(float2(870,602),s)+rotateDir(q*float2(43,54),.09+.23*sin(turn*2));
    }
    if(k==31){
        aux=float4(.93*swordCatch(),.77,1.05,1.24);
        outPos=hand(lerp(float2(292,790),float2(46,1216),bladeStep()),s)+rotateDir(q*float2(47,60),.21);
    }
    if(k==32){
        aux=float4(.78*hit((tm-6.23)/.39),1.22,.86,.44);
        outPos=hand(float2(313,787),s)+rotateDir(q*43,.44);
    }
    if(k==33){aux=float4(.52*hit((tm-4.07)/.41),1.45,.89,.35);
    outPos=torso(float2(590,471),s)+rotateDir(q*26,.52);}
    return outPos;
}
float3 shine(int k,float2 p,float3 rgb){
    if(k==11)rgb=expression(p,rgb);
    if(k==1||k==12)rgb*=1+.084*ramp(501,307,p.x)*sin(3*turn-.018*p.x-.017*p.y);
    if(k==8)rgb+=bandLight(p,float2(292,790),float2(44,1215),bladeStep(),swordCatch(),float3(.67,.91,1),23);
    if(k==14){
        float2 d=p-float2(870,602);
        float wave=hit((p.x+.32*p.y-912-242*ramp(.34,2.71,tm))/23.9);
        rgb+=float3(.034,.58,.98)*blueCatch()*hit(length(d)/16.6);
        rgb+=float3(.43,.74,.9)*wave*blueCatch()*(.12+.87*rgb.g);
    }
    if(k==5)rgb*=1+.039*sin(4*turn-.026*p.x-.008*p.y)*ramp(544,734,p.y);
    return rgb;
}
// Anchor the highlight and its orbiting sparks on the same transformed joint as the artwork.
float2 markAt(int k,float2 q,Stance s,out float4 aux){
   float j=k-61;
   float u=frac(cycle*4+.618033989*j);
   float a=j*2.39996+2*turn+u*1.41;
   float seed=frac(17.38+.381969*j);
   float pulse=blueCatch();
   float2 origin=shield(float2(870,602),s);
   float2 reach=float2(106,106);
   float2 uv=q*reach;
   float2 local=uv;
   aux=float4(pulse,0,0,0);
   if(k>60){
      float life=sin(3.14159265*u);
      float2 radial=float2(cos(a),sin(a));
      float2 drift=0;
      float2 flake=float2(1,1);
      drift=radial*(33+54*u)+float2(-5*u,-29*u*u);flake=float2(.87,1.13);
      aux=float4(pulse*life*life,seed,u,1);
      local=drift+rotateDir(q*flake*(11.2+seed*9.7),.24*cos(a)+.21);
   }
   return origin+local;
}
float4 markLight(Layer f){
   float2 q=f.uv*2-1;
   float on=f.aux.x;
   if(on<.0001)return 0;
   float3 warm=float3(.094,.54,.91),bright=float3(1.54,1.14,.47);
   if(f.part>60){
      float v=fineStar(q);
      float z=hit(length(q)*3.7);
      return float4(lerp(warm,bright,.4+.46*f.aux.y)*(1+1.35*v),saturate(on*(1.15*v+.35*z)));
   }
   float d=length(q),a=atan2(q.y,q.x+.00001);
   float soft=0,sharp=0;
   // A broken sunburst expands from the central gemstone.
   float r=.37+.28*on;
   float spin=a-turn*1.7-.43*on;
   float cuts=saturate(.37+.9*cos(4*spin));
   float spikes=pow(saturate(.5+.5*cos(4*(a+.15))),14);
   float inlay=hit((d-r)/.013)*(.58+.42*cuts);
   float arcs=hit((d-r-.057)/.008)*cuts;
   float ray=hit(d/(.17+.67*spikes))*(.25+.75*spikes);
   soft=.31*hit(d/.44)+.22*hit((d-r)/.068)+.29*ray;
   sharp=.86*inlay+.71*arcs+.64*ray+fineStar(rotateDir(q,.15)*1.13);
   sharp+=hit((d-r-.103)/.035)*pow(saturate(.5+.5*cos(8*spin)),36);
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
