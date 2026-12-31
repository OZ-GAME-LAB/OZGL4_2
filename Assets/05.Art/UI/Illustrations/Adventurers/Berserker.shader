Shader "Hidden/GameLab/Illustration/Berserker" {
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
 if(k==1){box=float4(220,624,310,566);slot=float2(1465,0);}
 if(k==2){box=float4(596,634,376,404);slot=float2(1465,566);}
 if(k==3){box=float4(626,669,287,489);slot=float2(0,461);}
 if(k==4){box=float4(235,706,509,821);slot=float2(956,0);}
 if(k==5){box=float4(292,697,194,300);slot=float2(1841,497);}
 if(k==6){box=float4(531,720,237,497);slot=float2(1775,0);}
 if(k==7){box=float4(186,393,238,218);slot=float2(1216,821);}
 if(k==8){box=float4(38,4,956,461);slot=float2(0,0);}
 if(k==9){box=float4(181,320,104,112);slot=float2(124,950);}
 if(k==10){box=float4(340,374,313,256);slot=float2(626,800);}
 if(k==11){box=float4(445,228,158,112);slot=float2(1841,797);}
 if(k==12){box=float4(323,227,408,239);slot=float2(287,461);}
 if(k==13){box=float4(610,462,171,339);slot=float2(695,461);}
 if(k==14){box=float4(541,284,255,249);slot=float2(287,878);}
 if(k==15){box=float4(358,550,277,106);slot=float2(939,821);}
 if(k==16){box=float4(310,609,339,178);slot=float2(287,700);}
 if(k==17){box=float4(595,760,124,131);slot=float2(0,950);}
 if(k==18){box=float4(445,156,153,133);slot=float2(1841,909);}
 if(k==19){box=float4(409,75,208,173);slot=float2(939,927);}
}
static const float2 sheetSize=float2(2048,1152);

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
static const float2 ROOT=float2(510,626);
static const float2 JAW=float2(527,258);
static const float4 FIRST=float4(0.32,1.74,2.48,4.37), SECOND=float4(5.17,6.93,7.38,9.52), THIRD=float4(9.61,10.64,10.88,11.88);
float softStep(float a,float b,float x){
    float u=saturate((x-a)/(b-a));return u*u*u*(10+u*(6*u-15));
}
float phrase(float t,float4 t0){return softStep(t0.x,t0.y,t)*(1-softStep(t0.z,t0.w,t));}
float windAt(float t){
    float a=t*.5235987755983;
    return 1.298*(.32*sin(3*a+.55)+.26*sin(5*a-.75)+.21*sin(2*a-.31)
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
    float x=dot(float3(-16.1,12.995,-7.9925),impulse)+6.4*sin(turn+.18)+5.7*sin(2*turn-.4);
    float y=dot(float3(-4.0992,12.0176,-2.464),impulse)-9.0288*s.b;
    s.hip=float2(.43*x+2.4*sin(2*turn-.68),.28*y+1.65*sin(3*turn-1.28));
    s.rise=float2(x,y);
    s.angle=dot(float3(-0.009,0.014,-0.007),impulse)+.005*s.b;
    s.nod=dot(float3(-0.0253,0.0352,-0.0132),impulse)+.012*sin(3*turn-1.7)+.008*sin(2*turn-.5);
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
    float u=local.x/length(b-a),v=local.y/0.91;
    float arc=saturate(4*u*(1-u));
    float mask=ramp(-.09,.065,u)*ramp(1.08,.97,u)*ramp(6.1,3.65,v)*ramp(-10.5,-6.4,v);
    float top=-6.18*arc+.25*(u-.5),bottom=2.05*arc;
    float lid=lerp(top,2.15*arc,close);
    float2 delta=float2(1.54*look+.31*offsetX,.71*look+.18*offsetX);
    float zone=ramp(.08,.26,u)*ramp(.95,.8,u)*ramp(top-.5,top+1.88,v)*ramp(bottom+.87,bottom-1.25,v);
    float3 iris=original((p-delta*zone)/ART).rgb;
    float3 col=lerp(initial,iris,mask);
    float2 center=a+(b-a)*saturate(u);
    float3 lidUpper=original((center+perp(axis)*((top-3.75)*0.91))/ART).rgb;
    float3 lidLower=original((center+perp(axis)*(5.95*0.91))/ART).rgb;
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
 float blink=max(max(max(max(0.0,blinkAt(tm,0.63,0.106)),blinkAt(tm,3.82,0.106)),blinkAt(tm,6.33,0.127)),blinkAt(tm,9.92,0.114));
 float look=-.69*phrase(tm,float4(.43,.84,2.27,2.86))+.67*phrase(tm,float4(5.86,6.41,7.81,8.44));
 float glance=.62*sin(2*turn+.41)-1.19*phrase(tm,float4(9.52,9.94,10.59,11.37));
 if(p.x>469&&p.x<501&&p.y>203&&p.y<231)col=eyeSurface(p,col,float2(473.2,221.7),float2(497,217.7),blink,look,glance);
 if(p.x>517&&p.x<555&&p.y>188&&p.y<221)col=eyeSurface(p,col,float2(521.3,211.4),float2(550.6,202.67),blink,look,glance);
 return col;
}
static const float2 REST=float2(438,308), GRIP=float2(238,372), PAULDRON=float2(667,409);
float2 sword(float2 p,Stance s){
    // Pivot the solid guard, edge and pommel on the same shoulder socket.
    // A counter-rotation cancels most of the tip's rise when the chest lifts.
    float2 socket=torso(REST,s);
    float a=-(socket.y-REST.y)*.00162+.0026*sin(turn*3-.72)-.0009*s.f+.0013*s.g;
    return socket+rotateDir(p-REST,a);
}
float2 freeArm(float2 p,Stance s){
    float a=-.007*sin(3*turn-1.41)+.006*s.f-.007*s.g;
    return rigid(p,PAULDRON,a,s);
}
float2 beltTail(float2 p,Stance s,bool upper){
    float distance=ramp(636,upper?949:903,p.x)*.57+ramp(704,upper?973:1104,p.y)*.43;
    float t=tm-.57*distance-(upper?0:.14*ramp(825,883,p.y));
    float a=turn-.13*distance-(upper?0:.08*ramp(825,883,p.y));
    float w=windAt(t);
    float split=ramp(831,906,p.y);
    float width=upper?1:1-.09*split;
    float2 ripple=float2(14.5*w+5.3*sin(4*a-.014*p.y),-23.4*w+7.7*sin(3*a-.018*p.x));
    if(!upper)ripple+=split*float2(6*sin(4*turn-.013*p.x),6.15*sin(3*a-.016*p.y));
    float2 v=torso(p,s)+ripple*width*distance*ramp(695,796,p.x);
    float2 cloth=lerp(v,freeArm(p,s),ramp(602,648,p.x)*ramp(795,716,p.x)*ramp(874,798,p.y));
    return cloth;
}
float2 bodyPart(int k,float2 p,Stance s){
    float2 base=torso(p,s),outPos=base;
    if(k==1||k==6){
        float edge=k==1?ramp(346,226,p.x):ramp(647,751,p.x);
        float t=ramp(706,1165,p.y);
        float w=windAt(tm-.11-.46*t);
        float2 curl=float2(9.67*w+4.24*sin(3*turn-.014*p.y),-8.02*w+4.1*sin(4*turn-.013*p.x));
        outPos=lower(p,s)+edge*t*curl;
        if(k==6)outPos=lerp(outPos,freeArm(p,s),ramp(564,647,p.x)*ramp(970,857,p.y));
    }
    if(k==2||k==3)outPos=beltTail(p,s,k==2);
    if(k==4||k==5){
        outPos=lower(p,s);
        float u=ramp(763,984,p.y)*ramp(1034,993,p.y)*ramp(481,377,p.x)*ramp(293,319,p.x);
        outPos+=u*float2(4.51*s.wind+2.22*sin(4*turn-.031*p.y),-4.34*s.wind);
    }
    if(k==7){
        // The arm keeps the painted elbow angle. Its glove always seats on the grip.
        float a=s.angle-.006*s.f+.004*s.g;
        float2 arm=sword(GRIP,s)+rotateDir(p-GRIP,a);
        outPos=lerp(arm,base,ramp(319,416,p.x));
    }
    if(k==8||k==9)outPos=sword(p,s);
    if(k==11)outPos=lerp(base,skull(p,s),ramp(310,242,p.y));
    if(k==12){
        float edge=ramp(486,326,p.x)*ramp(279,366,p.y)*ramp(456,399,p.y);
        float w=windAt(tm-.21*edge);
        outPos=base+edge*float2(2.45*w,-3.56*w+1.38*sin(4*turn-.048*p.x));
        outPos.y+=ramp(600,712,p.x)*1.83*sin(4*turn-.027*p.x);
    }
    if(k==13||k==14||k==17){
        float2 arm=freeArm(p,s);
        if(k==14)outPos=lerp(base,arm,ramp(370,504,p.y));
        if(k==13)outPos=arm;
        if(k==17){
            float2 joint=float2(685,773);
            float angle=s.angle+.005*sin(3*turn-1.65)+.01*s.f-.012*s.g;
            outPos=lerp(freeArm(p,s),freeArm(joint,s)+rotateDir(p-joint,angle),ramp(772,875,p.y)*.59);
        }
    }
    if(k==16||k==6){outPos=lerp(outPos,freeArm(p,s),ramp(535,625,p.x)*ramp(639,726,p.y)*ramp(959,861,p.y));}
    if(k==18||k==19){
        outPos=skull(p,s);
        if(k==19){
            float u=ramp(195,92,p.y);
            outPos+=float2(4.28*s.wind+1.88*sin(4*turn-.025*p.x),-2.9*s.wind+1.32*cos(4*turn-.032*p.x))*u;
        }
    }
    return outPos;
}
float gleam(){return patchTime(.61,1.27,2.56,3.07,tm);}
float reflection(){return phrase(tm,float4(5.32,6.67,7.13,8.62));}
float shift(){return ramp(.82,2.9,tm);}
float2 lights(int k,float2 q,Stance s,out float4 aux){
    float2 pos=0;aux=0;
    if(k==30){
        float u=shift();
        float intensity=.79*gleam()*ramp(.97,.84,u);
        aux=float4(intensity,.97,1.04,1.21);
        pos=sword(lerp(float2(606,169),float2(966,23),u),s)+rotateDir(q*float2(49,42),-.41);
    }
    if(k==31){
        aux=float4(.68*hit((tm-1.06)/.33)+.34*hit((tm-7.07)/.35),1.45,.64,.28);
        pos=sword(float2(334,260),s)+rotateDir(q*42,-.27);
    }
    if(k==32){
        aux=float4(.09+.72*hit((tm-6.68)/.38),.84,.92,1.33);
        pos=bodyPart(14,float2(682,331),s)+rotateDir(q*39,-.27);
    }
    if(k==33){
        aux=float4(.49*hit((tm-2.72)/.35)+.55*hit((tm-6.43)/.32),1.32,.82,.36);
        pos=torso(float2(520,422),s)+rotateDir(q*37,-.27);
    }
    return pos;
}
float3 shine(int k,float2 p,float3 c){
    if(k==18)c=expression(p,c);
    if(k==8){
       c+=bandLight(p,float2(602,192),float2(977,15),shift(),gleam(),float3(.61,.71,.91),41);
       c+=bandLight(p,float2(645,210),float2(907,79),ramp(5.46,8.12,tm),reflection(),float3(.84,.38,.17),22);
    }
    if(k==14){
       float streak=hit((p.x+.39*p.y-747-102*ramp(5.81,7.56,tm))/14);
       c+=float3(.38,.57,.86)*reflection()*streak*(.073+.69*c.b);
    }
    if(k==19||k==12||k==2||k==3){
       float u=sin(3*turn-.019*p.x-.013*p.y);
       c*=1+.087*u;
       c+=float3(.055,.009,.003)*reflection()*c.r;
    }
    return c;
}
// Anchor the highlight and its orbiting sparks on the same transformed joint as the artwork.
float2 markAt(int k,float2 q,Stance s,out float4 aux){
   float j=k-61;
   float u=frac(cycle*4+.618033989*j);
   float a=j*2.39996+2*turn+u*1.41;
   float seed=frac(17.38+.381969*j);
   float pulse=max(gleam()*(1-ramp(.59,.86,shift())),.75*reflection());
   float2 origin=sword(lerp(float2(604,180),float2(867,69),max(shift()*(1-ramp(3,4,tm)),ramp(5.57,7.76,tm))),s);
   float2 reach=float2(126,79);
   float2 uv=q*reach;
   float2 local=uv;
   aux=float4(pulse,0,0,0);
   if(k>60){
      float life=sin(3.14159265*u);
      float2 radial=float2(cos(a),sin(a));
      float2 drift=0;
      float2 flake=float2(1,1);
      drift=float2(-37-123*u*seed,(seed*58-47)*u+21*u*u+9*seed);flake=float2(1.3,.64);
      aux=float4(pulse*life*life,seed,u,1);
      local=drift+rotateDir(q*flake*(11.2+seed*9.7),.24*cos(a)+.21);
   }
   return origin+local;
}
float4 markLight(Layer f){
   float2 q=f.uv*2-1;
   float on=f.aux.x;
   if(on<.0001)return 0;
   float3 warm=float3(1.32,.105,.012),bright=float3(1.66,.85,.35);
   if(f.part>60){
      float v=fineStar(q);
      float z=hit(length(q)*3.7);
      return float4(lerp(warm,bright,.4+.46*f.aux.y)*(1+1.35*v),saturate(on*(1.15*v+.35*z)));
   }
   float d=length(q),a=atan2(q.y,q.x+.00001);
   float soft=0,sharp=0;
   // A moving hot edge sheds a short spray of cooling sparks.
   float2 p=float2(q.x,q.y+.62*q.x);
   float tip=hit(p.x/.13)*hit(p.y/.19);
   float t=ramp(.35,0,p.x);
   float back=hit((p.x+.24)/.68);
   float bladeLine=hit(p.y/.031)*back;
   float glint=hit((q.x-.21*q.y)*63)*hit(q.y*1.9);
   float fan=hit((p.y+.18*p.x)/.021)*back*t;
   soft=.42*hit(length(p*float2(.76,1.42))/.45)+.31*hit(p.y/.12)*back;
   sharp=tip+.91*bladeLine+.5*glint+.46*fan+.36*hit((p.y-.075)/.02)*back*t;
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
