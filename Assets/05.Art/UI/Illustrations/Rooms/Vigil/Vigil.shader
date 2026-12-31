Shader "Hidden/GameLab/Illustration/Vigil" {
  Properties {
     _Source ("Source", 2D) = "white" {}
     _Seconds ("Time", Float) = 0
     _Period ("Period", Float) = 12
     _Tile ("Source UV", Vector) = (0,0,1,1)

 _Behind ("_Behind", 2D) = "white" {}
 _Joints ("_Joints", 2D) = "white" {}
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
    sampler2D _Behind;
    sampler2D _Joints;
    sampler2D _Breath;
    sampler2D _Mist;

    sampler2D _Source;
float4 _InspectView;
float _Seconds, _Period;
float4 _Tile;
#define tm (_Seconds)
#define cycle (_Seconds / _Period)
#define turn (6.283185307179586 * cycle)
static const float2 ART = float2(1920.0, 1080.0);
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

// Art space follows the 1672 x 941 originals, measured from the top left.
#undef tm
#undef cycle
#define tm ((_Seconds >= _Period) ? 0. : _Seconds)
#define cycle (tm / _Period)
static const float2 sheet=float2(1672,941);
static const float TA=6.28318530718;
float2 artPoint(float2 p){return p*ART/sheet;}
float2 coord(float2 p){return p/sheet;}
float3 sourceAt(float2 p){return original(coord(p)).rgb;}
float3 under(float2 p){return ink(_Behind,coord(p)).rgb;}
float4 pigment(float3 c,float w){return float4(max(0,c),saturate(w));}
float2 localRect(float2 uv,float4 area){return lerp(area.xy,area.zw,uv);}
float2 rotateV(float2 v,float a){float s,c;sincos(a,s,c);return float2(v.x*c-v.y*s,v.x*s+v.y*c);}
float2 pivotV(float2 p,float2 pin,float a){return pin+rotateV(p-pin,a);}
float sqf(float x){return x*x;}
float ramp(float a,float b,float x){return smoothstep(0,1,(x-a)/(b-a));}
float trap(float x,float a,float b,float fade){return ramp(a-fade,a,x)*ramp(b+fade,b,x);}
float inBox(float2 p,float4 rect,float feather){
 float2 delta=min(p-rect.xy,rect.zw-p);
 return smoothstep(0,feather,min(delta.x,delta.y));
}
float bell(float x){return exp2(-x*x*1.7);}
float spot(float2 p,float2 c,float2 rad){float2 q=(p-c)/rad;return exp2(-1.65*dot(q,q));}
float mark(float t,float center,float radius){float d=abs(frac((t-center)/12.+.5)-.5)*12.;return ramp(radius,0,d);}
float chip(float id){float j=frac(id*.1031);j*=j+33.33;return frac(j*(j+j));}
float gust(float t){return .32+.78*mark(t,2.24,1.67)+.42*mark(t,6.52,1.3)+.68*mark(t,9.72,1.8);}
float flutter(float a){
 return .5+.17*sin(13*turn+a)+.135*sin(23*turn+1.7*a)+.113*sin(37*turn+a+sin(6*turn))+.076*sin(52*turn+a*2.1);
}
float spark4(float2 v,float stretch){
 float2 d=abs(v);
 float core=exp2(-17.*dot(v,v));
 float rays=exp2(-37.*d.x-6.*d.y*stretch)+exp2(-39.*d.y-8.*d.x);
 return (core+.95*rays)*ramp(1.,.58,max(d.x,d.y));
}
float2 speckV(int id,float2 uv,float4 region,float rise,float2 sizes,out float4 aux){
 float h=chip(id+7.2),u=frac(cycle*(1+floor(h*2.9))+chip(2*id+71.6));
 float z=chip(3*id+13.41);
 float2 v=lerp(region.xy,region.zw,float2(chip(id+93.42),1-u));
 v.x+=rise*sin(u*5.4+z*12.)+8*sin(6*turn+id);
 float r=lerp(sizes.x,sizes.y,z);
 aux=float4(trap(u,.21,.68,.19)*(.71+.29*sin(turn*5+id*2.)),z,r,u);
 return v+(uv-.5)*r;
}
float4 speckP(float2 uv,float4 a,float3 tint){
 float2 d=uv*2-1;
 float b=dot(d,d);
 float core=exp2(-b*lerp(38,68,a.y));
 float halo=exp2(-b*5)*saturate(1-b);
 return pigment(tint*(.75+.84*core),a.x*(core*.91+.26*halo));
}
float2 bezierV(float2 a,float2 b,float2 c,float2 d,float t){
 float v=1.-t;return v*v*v*a+3*v*t*(v*b+t*c)+d*t*t*t;
}
float2 curveNormal(float2 a,float2 b,float2 c,float2 d,float t){
 float2 q=lerp(lerp(b-a,c-b,t),lerp(c-b,d-c,t),t);return float2(q.y,-q.x)*rsqrt(max(.00001,dot(q,q)));
}
float edgeRoom(float2 uv){float2 r=min(uv,1-uv);return min(r.x,r.y);}
float air(float2 p){
 float2 i=floor(p),u=frac(p);u=u*u*(3.-2.*u);
 float f=i.x+i.y*59.;
 return lerp(lerp(chip(f),chip(f+1.),u.x),lerp(chip(f+59.),chip(f+60.),u.x),u.y);
}

static const float2 sheetSize=float2(2048,896);
void section(int k,out float4 box,out float2 slot){box=0;slot=0;
 if(k==10){box=float4(845,127,95,277);slot=float2(216,561);}
 if(k==11){box=float4(581,262,132,388);slot=float2(1869,271);}
 if(k==12){box=float4(814,583,334,358);slot=float2(1273,0);}
 if(k==13){box=float4(803,597,236,344);slot=float2(1273,358);}
 if(k==14){box=float4(1377,414,161,238);slot=float2(1509,626);}
 if(k==15){box=float4(1401,561,191,244);slot=float2(537,590);}
 if(k==16){box=float4(1472,718,131,201);slot=float2(1670,626);}
 if(k==17){box=float4(1052,546,496,395);slot=float2(349,0);}
 if(k==18){box=float4(1190,645,188,295);slot=float2(349,395);}
 if(k==19){box=float4(1027,238,428,388);slot=float2(845,0);}
 if(k==20){box=float4(1276,197,262,355);slot=float2(1607,271);}
 if(k==21){box=float4(1185,338,233,158);slot=float2(728,642);}
 if(k==22){box=float4(1133,234,286,195);slot=float2(537,395);}
 if(k==23){box=float4(838,306,351,254);slot=float2(845,388);}
 if(k==24){box=float4(876,175,375,271);slot=float2(1607,0);}
 if(k==25){box=float4(818,420,216,229);slot=float2(0,561);}
 if(k==26){box=float4(899,477,235,152);slot=float2(961,642);}
 if(k==27){box=float4(869,380,349,561);slot=float2(0,0);}
 if(k==28){box=float4(949,488,160,121);slot=float2(311,690);}
 if(k==29){box=float4(1180,242,189,117);slot=float2(1801,659);}
}

// Planted blade, articulated cuirass and two-circle elbow. All dimensions are in the painting's native pixels.
float holdAt(float t,float4 a){return ramp(a.x,a.y,t)*ramp(a.w,a.z,t);}
float oath(float t){return holdAt(t,float4(.67,1.91,2.37,5.28))+.67*holdAt(t,float4(6.48,7.87,8.27,10.72));}
float fallIn(float t){return mark(t,.59,.58)+.71*mark(t,6.37,.64)+.32*mark(t,5.31,.84);}
float fireRise(float t){
 return .69*oath(t)+.62*mark(t,1.76,.88)+.42*mark(t,7.91,.81)+.14*mark(t,3.12,.68);
}
float wake(float t){
 return .67*mark(t,2.27,1.38)+.53*mark(t,8.11,1.18)+.42*oath(t-.18)+.19*sin(1.57079633*t)+.17*cos(1.04719755*t);
}
float life(){return .81*sin(turn*3-.92)+.19*sin(turn*6-1.23)+.13*cos(turn*2);}
float bladeAngle(){return .035*fallIn(tm+.07)-.037*oath(tm+.06)+.007*sin(2*turn+.24)+.009*mark(tm,2.53,.72);}
float2 blade(float2 p){return pivotV(p,float2(1051,938),bladeAngle());}
float2 bones(float2 p){
 float pull=oath(tm-.06),load=fallIn(tm);
 return pivotV(p,float2(1290,607),-.012*load+.01*pull+.005*sin(2*turn))+
        float2(-6.7*pull+4.8*load+2.71*sin(turn-.7),4.2*load-3.15*pull+1.31*life());
}
float2 chest(float2 p){
 float pull=oath(tm),load=fallIn(tm);
 float2 root=float2(1283,563);
 float tilt=.026*pull-.035*load+.011*sin(2*turn);
 float2 off=float2(-12.6*pull-11.1*load+3.64*cos(2*turn+.81),16.6*load-12.1*pull-5.9*life());
 return pivotV(p,root,tilt)+off;
}
float2 collar(float2 p){
 float2 pivot=float2(1278,350);
 return chest(pivotV(p,pivot,-.028*fallIn(tm+.066)+.017*oath(tm-.11)+.009*sin(3*turn)));
}
float2 shoulder(float2 p){
 float2 pin=float2(1042,339);
 float a=-.044*oath(tm-.08)+.042*fallIn(tm)+.009*sin(turn*3);
 return chest(pin)+float2(-1.7,4.5)*oath(tm)+rotateV(p-pin,a+.003);
}
float2 sideArm(float2 p,int k){
 float2 s=float2(1437,383),e=float2(1486,599),w=float2(1537,735);
 float a=-.036*oath(tm-.14)-.033*fallIn(tm)+.017*sin(3*turn-.93);
 float b=a+.059*oath(tm-.38)-.036*mark(tm,3.49,1.64)+.012*cos(2*turn);
 float2 e1=chest(s)+rotateV(e-s,a);
 float2 w1=e1+rotateV(w-e,b);
 float2 pos=chest(s)+rotateV(p-s,a);
 if(k==15)pos=e1+rotateV(p-e,b);
 if(k==16){
  float curl=mark(tm,2.06,.65)+.66*mark(tm,8.16,.65);
  float ang=b-.08*oath(tm-.59)+.023*sin(3*turn-1.3);
  float digits=ramp(767,858,p.y)*curl;
  float2 u=p+digits*float2(7*ramp(1540,1510,p.x)-3,-9.4);
  pos=w1+rotateV(u-w,ang);
 }
 return pos;
}
float2 ortho(float2 p){return float2(-p.y,p.x);}
float2 alignV(float2 p,float2 x,float2 y){
 float2 m=normalize(x),n=normalize(y);
 return dot(m,p)*n+dot(ortho(m),p)*ortho(n);
}
float2 reach(float2 p,int k){
 float2 a=float2(1042,339),b=float2(890,535),hand=float2(1050,548);
 float2 s=shoulder(a),target=blade(hand);
 float2 limb=target-s;
 float ab=length(b-a),bh=length(hand-b),span=length(limb);
 float dist=(ab*ab-bh*bh+span*span)/max(.01,2*span);
 float2 e=s+(limb*dist+ortho(limb)*sqrt(max(0.,ab*ab-dist*dist)))/span;
 float2 high=s+alignV(p-a,b-a,e-s);
 float2 low=e+alignV(p-b,hand-b,target-e);
 float2 at=k==23?high:low;
 if(k==26)at=lerp(low,blade(p),ramp(886,975,p.x));
 if(k==25)at=lerp(low,blade(p),ramp(890,1015,p.x));
 return at;
}
float2 mail(int k,float2 p){
 float2 q=p;
 if(k==10||k==11){
   float u=k==11?ramp(311,643,p.y):ramp(184,375,p.y);
   float t=tm-.72*u-(k==11?.29:0);
   float ripple=sin(3*turn-6*u+p.x*.034)+.37*cos(5*turn-7*u+p.x*.054);
   float amplitude=k==11?1:.68;
   q+=amplitude*u*float2(-29*wake(t)+10.96*ripple,5.82*cos(3*turn-5*u+.042*p.x)-7.9*wake(t));
 }else if(k==12||k==13){
   float h=ramp(622,941,p.y)*ramp(1112,929,p.x);
   float delay=(k==13?.52:.18)+h*.71;
   float pull=wake(tm-delay);
   q=bones(p)+h*float2(-(k==13?37:28)*pull+(k==13?8.5:6.2)*sin(turn*4-.014*p.y),-7*cos(3*turn-.014*p.x)*ramp(941,837,p.y));
   q.y=lerp(q.y,p.y,ramp(837,939,p.y));
 }else if(k<=16)q=sideArm(p,k);
 else if(k<=18){
   q=lerp(bones(p),p,ramp(683,931,p.y));
   if(k==18)q+=ramp(689,923,p.y)*float2(-6.4*wake(tm-.94)+3.7*sin(turn*3-.009*p.y),-3.16*oath(tm-.52));
 }
 else if(k==19)q=lerp(bones(p),chest(p),ramp(601,461,p.y));
 else if(k==20)q=lerp(collar(p),chest(pivotV(p,float2(1409,392),.024*oath(tm-.11))),ramp(1322,1392,p.x));
 else if(k==21)q=chest(p);
 else if(k==22||k==29)q=collar(p);
 else if(k==24)q=shoulder(p);
 else if(k>=27)q=blade(p);
 else q=reach(p,k);
 return q;
}
float rise(float t){return .77+.32*fireRise(t)+.07*sin(3.141593*t+.6)+.05*cos(5.235988*t-.77);}
float2 stream(int k,float2 uv,out float4 a){
 float n=k-31,u=1-uv.y,b=uv.x-.5;
 float q=turn*(5+n)+1.53*n;
 float r=fireRise(tm-.37*u);
 float height=rise(tm-.17*u);
 float wide=1+.115*cos(turn*5-u*7)+.18*r;
 float travel=sin(q-u*8.1)+.32*sin((9+2*n)*turn+.82*n-u*13.6+2.4*n);
 float lift=(k==31?246:k==32?241:k==33?182:137);
 float width=(k==31?194:k==32?134:k==33?116:104);
 float2 pos=float2(1263,307);
 float shift=pow(max(.0001,u),1.47)*(k==31?48:k==32?59:k==33?-34:89);
 pos.x+=shift+(11.6+7*u)*u*travel+u*17*r;
 pos.x+=b*width*wide*(.67+.41*u)+u*11*cos(2*turn+3*n);
 pos.y-=u*lift*height;
 pos.y+=b*17.9*wide+u*3.9*sin(q-6*u);
 a=float4(u,b,r,travel);
 return collar(pos);
}
float2 origin(int k,float2 uv,out float4 a){
 float2 p=0;a=0;
 if(k==0)p=uv*sheet;
 else if(k==1)p=localRect(uv,float4(870,0,1672,825));
 else if(k==2){
  p=localRect(uv,float4(633,42,890,173));a.xy=uv;
  p.y+=11*sin(2*turn-4*uv.x);p.x+=54*sin(turn+.25);
 }
 else if(k==3)p=localRect(uv,float4(457,28,1587,941));
 else if(k==4||k==5){
  float s=k==4?1:0;
  float2 wick=k==4?float2(822.5,756):float2(868,744);
  float t=1-uv.y;
  float heat=flutter(2.9*s);
  float2 d=float2((uv.x-.5)*11-t*t*(6*wake(tm-.83)+1.85*sin(11*turn+2*s)),-(12+10*heat)*t);
  p=wick+d;a=float4(t,uv.x-.5,heat,s);
 }
 else if(k==6)p=localRect(uv,float4(651,644,993,866));
 else if(k==7||k==8||k==72){
  float w=k==7?1.0:k==8?1.32:1.1;
  float x=k==7?464:k==8?1241:766;
  float y=k==7?725:k==8?781:887;
  p=float2(x,y)+(uv-.5)*float2(1293*w,k==72?187:209);
  p.x+=102*sin(turn+.57*k)+41*cos(turn*2+uv.y*4+.8*k);
  p.y+=18*sin(2*turn+6*uv.x+k)+12*cos(3*turn+9*uv.x-.8*k);
 }
 else if(k<30){
  float4 rect;float2 slot;section(k,rect,slot);float2 q=rect.xy+uv*rect.zw;
  a=float4(q,slot+uv*rect.zw);p=mail(k,q);
 }
 else if(k==30||k==35)p=collar(localRect(uv,float4(1064,0,1487,459)));
 else if(k<=34)p=stream(k,uv,a);
 else if(k==36){
  p=blade(localRect(uv,float4(1016,622,1082,950)));
 }
 else if(k<=39){
  float2 pt=k==37?float2(1055,606):k==38?float2(1200,607):float2(887,605);
  float h=(k==37?mark(tm,.78,.43):mark(tm,1.31,.58))+.81*mark(tm,k==37?6.62:7.21,.41);
  a.x=h;
  p=blade(pt+rotateV((uv-.5)*float2(135,112),.17));
 }
 else if(k<72){
  float h=chip(k+.63),r=chip(k+68.1);
  float t=frac(cycle*(3+floor(h*3.91))+chip(k+1.69)),seed=k*1.72;
  float phase=seed+(.8+.72*h)*t*5.1+turn;
  float span=26+t*83+17*r;
  float2 d=float2(cos(phase)*span+t*(21+30*oath(tm)), -t*(204+98*h));
  float w=.89+.47*fireRise(tm-.38*t);
  p=collar(float2(1266,279)+d+rotateV((uv-.5)*float2(8+8*r,18+13*h)*w,.44*sin(phase)));
  a=float4(trap(t,.13,.66,.17),r,t,w);
 }
 else p=speckV(k,uv,float4(835,390,1669,965),78,float2(9,19),a);
 return p;
}
float2 placeArt(int k,float2 uv,out float4 a){float2 pos=origin(k,uv,a);return artPoint(pos);}
float3 spectral(float f){return lerp(float3(.048,.21,.97),float3(.4,.886,1.32),saturate(f));}
float4 gilded(int k,float2 p,float2 q,float2 st){
 float4 c=ink(_Joints,st/sheetSize);
 float force=fireRise(tm-.08);
 float lightness=dot(c.rgb,float3(.26,.57,.17));
 float catching=smoothstep(.007,.27,lightness);
 if(k<=11){
   float v=ramp(k==10?171:295,k==10?357:602,q.y);
   float ridge=.39*sin(3*turn-5*v+.074*q.x)+.21*cos(5*turn-6*v+.16*q.x);
   c.rgb*=1+v*ridge+.4*fireRise(tm-.3)*ramp(565,956,p.x);
   c.rgb+=float3(.022,.057,.132)*(1.1+ridge)*v*force*.087;
 }
 else if(k<=13){
   float y=ramp(634,939,q.y);
   c.rgb*=1+.44*y*sin(.042*q.x+.019*q.y-3*turn)+.17*force;
 }
 else {
  float source=spot(q,float2(1252,277),float2(262,249));
  float spec=bell((q.x+.57*q.y-1251.-179*sin(2*turn-.85)-172*oath(tm))/26.);
  c.rgb*=1.+.17*spec+.118*force;
  c.rgb+=float3(.139,.397,1.1)*catching*(spec*.22+source*(.15+.33*force+.071*sin(7*turn)));
  float radius=length((q-float2(1275,321))*float2(.86,1.1));
  float sweep=bell((radius-(tm-1.17)*341)/53.)+.74*bell((radius-(tm-7.17)*326)/51.);
  c.rgb+=float3(.32,.67,1.1)*catching*sweep*.41;
  if(k==22){
    float2 throat=rotateV(q-float2(1279.4,281.8),-.304)/float2(77,22.6);
    float hole=ramp(1.08,.81,dot(throat,throat));
    float3 inner=float3(.012,.021,.068)+float3(.058,.14,.40)*(.24+force)*bell(throat.x*1.77);
    c.rgb=lerp(c.rgb,inner,hole);
  }
  if(k==19||k==21||k==24||k==25){
    float front=spot(q,float2(1056,414),float2(137,84));
    c.rgb+=float3(.17,.361,.81)*front*fallIn(tm-.08)*catching*.67;
  }
  if(k==16||k==15||k==18)c.rgb*=1+.103*cos(3*turn-.015*q.y);
  if(k==27){
    float path=bell((q.y-947+395*tm)/53)+.74*bell((q.y-947+395*(tm-5.81))/51);
    float crossLight=bell((abs(q.x-1053)-272*(tm-.79))/22)+.83*bell((abs(q.x-1053)-259*(tm-6.61))/20);
    float ridge=bell((q.x-1054-.008*(q.y-653))/3.11);
    c.rgb+=float3(.41,.79,1)*(path*(.29+.9*ridge)+crossLight*spot(q,float2(1055,606),float2(171,12)));
  }
 }
 return c;
}
float4 spectralFire(int k,float2 uv,float4 a){
 float u=a.x,v=a.y,n=k-31;
 float r=a.z,flow=a.w;
 float curl=.035*sin(9*turn-11.1*u+1.6*n)+.023*cos(15*turn-19.9*u-.75*n);
 float veil=trap(u,.072,.82,.124);
 float y=.508+v+.075*flow*sqrt(saturate(u))+curl;
 float f=bell(6.83*v);
 float4 tex=inkLod(_Breath,float2(.896-.874*u+curl*.54,k==33?1-y:y),k==32?2.24:2.83);
 float4 col=0;
 if(k==31){
   float2 q=float2(1261+44*pow(max(.0001,u),1.43)+(v+curl*.57)*198,304-u*247);
   float3 sampleArt=sourceAt(q),clean=under(q);
   float alpha=saturate(dot(max(0,sampleArt-clean),float3(.46,.89,.68))*1.41);
   float glow=1.13*bell(5.8*v)*ramp(.87,.31,u);
   float core=bell(10*v)*ramp(.56,.24,u);
   float inside=bell(5.7*v)*ramp(.83,.47,u);
   float3 fire=lerp(float3(.067,.392,1.26),sampleArt*(.85+.29*r),inside)+float3(.21,.33,.53)*glow;
   alpha*=ramp(.88,.42,u)*ramp(.43,.19,abs(v))*(.28+.72*inside);
   fire=lerp(fire,float3(1.23,1.08,.84),saturate(core));
   col=pigment(fire,max(alpha,glow)*ramp(1,.74,u)*ramp(.51,.38,abs(v))*ramp(-.04,.052,u));
 }else{
   float filament=tex.a*(.69+.45*tex.g);
   float peak=pow(saturate(tex.g*1.52),1.38);
   float3 heat=lerp(float3(.011,.189,.86),float3(.34,.81,1),peak)+float3(.28,.61,1)*tex.g;
   heat=lerp(heat,float3(1.16,.84,.5),ramp(.45,.06,u)*f);
   col=pigment(heat,filament*veil*(.31+.34*r)*ramp(.5,.37,abs(v)));
 }
 return col;
}
float4 paintArt(Layer f){
 int k=f.part;
 float2 p=f.at*sheet/ART,uv=f.uv,q=f.aux.xy;
 float power=fireRise(tm);
 float4 col=0;
 if(k==0){
  float replace=max(inBox(p,float4(522,227,724,674),24),inBox(p,float4(792,0,1659,1012),12));
  replace=max(replace,ramp(754,808,p.x)*ramp(890,932,p.y));
  float3 base=lerp(sourceAt(p),under(p),replace);
  float candle=spot(p,float2(822.6,746),float2(5.7,12))+spot(p,float2(868,735),float2(5.5,11));
  base*=1-.89*candle;
  col=pigment(base,1);
 }
 else if(k==1){
   float3 glass=under(p);
   float2 d=(p-float2(1376,105))/218.;
   float phi=atan2(d.y,d.x+.00001);
   float flare=pow(saturate(cos(2*phi-2*turn+.35*sin(3*turn))),8.);
   float pressure=power*bell((length(d)-.72)*2.);
   float lit=smoothstep(.062,.63,glass.b);
   float3 light=glass*(1.+lit*(.27*flare+.49*pressure))+.13*lit*float3(.24,.55,1)*pressure;
   col=pigment(light,inBox(p,float4(1034,-45,1655,571),36)*ramp(1.42,.62,length(d)));
 }
 else if(k==2){
   float4 haze=inkLod(_Mist,float2(.076+.874*q.x,.53+(q.y-.5)*.67),2.44);
   col=pigment(float3(.051,.124,.23),haze.a*.59*trap(p.x,710,779,42)*ramp(44,65,p.y)*ramp(158,112,p.y));
 }
 else if(k==3){
   float z=(p.x-1376)+.892*(p.y-106)+37*sin(turn);
   float light=(.33*bell(z/155)+.7*bell((z-137)/23)+.66*bell((z+25)/48));
   float halo=spot(p,float2(1156,376),float2(314,494));
   float twinkle=frac(52.982*frac(dot(p,float2(.06711,.005836))))-.5;
   float a=(.038+.067*power)*halo*(.37+light)*ramp(45,204,p.y);
   col=pigment(float3(.24,.56,1),a+twinkle*.00385*ramp(.001,.014,a));
 }
 else if(k==4||k==5){
   float t=q.x,x=q.y;
   float heat=bell(x*(5+7*t));
   col=pigment(lerp(float3(1,.28,.04),float3(1.38,1.1,.69),ramp(.09,.71,heat)*(1-t)),ramp(.033,.22,heat)*ramp(.99,.48,t)*ramp(.01,.16,t));
 }
 else if(k==6){
   float a=spot(p,float2(823,749),float2(41,45))*(.083+.134*flutter(2.9));
   a+=spot(p,float2(868,735),float2(46,51))*(.069+.092*flutter(0));
   col=pigment(float3(1,.432,.15),a);
 }
 else if(k==7||k==8||k==72){
   float2 st=float2(.1+.78*uv.x+.078*sin(turn+.39*k),.48+(uv.y-.5)*.95+.082*sin(2*turn+8*uv.x));
   float4 fog=inkLod(_Mist,st,k==72?1.64:2.41);
   float fade=trap(uv.x,.2,.85,.15)*trap(uv.y,.24,.85,.15);
   float3 tone=lerp(float3(.024,.047,.123),float3(.204,.401,.824),fog.b);
   col=pigment(tone,fog.a*fade*(k==72?.127:.246)*(.73+.32*power));
 }
 else if(k<30)col=gilded(k,p,q,f.aux.zw);
 else if(k==30||k==35){
   float r=spot(p,collar(float2(1271,199)),float2(105,119));
   float spill=spot(p,collar(float2(1268,309)),float2(128,46));
   float a=k==30?.49*r:.05*r+.12*spill;
   col=pigment(float3(.094,.436,1),a*(.58+.45*power+.092*sin(9*turn))*ramp(0,.11,edgeRoom(uv)));
 }
 else if(k<=34)col=spectralFire(k,uv,f.aux);
 else if(k==36){
  float glint=bell((uv.y-1+tm*1.22)*9)+.74*bell((uv.y-1+(tm-5.81)*1.22)*9);
  col=pigment(float3(.57,.857,1.18),glint*bell((uv.x-.57)*9)*ramp(.01,.13,uv.y));
 }
 else if(k<40)col=pigment(float3(.68,.873,1.12),spark4(uv*2-1,1.14)*f.aux.x);
 else if(k<72){
    float2 v=2*uv-1;
    float alpha=bell(v.x*7)*bell(v.y*3.6)+.185*bell(length(v)*2.29);
    col=pigment(spectral(.6+.51*q.y),f.aux.x*alpha*f.aux.w);
 }
 else col=speckP(uv,f.aux,float3(.226,.633,1));
 return col;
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
