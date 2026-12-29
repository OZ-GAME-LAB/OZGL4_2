Shader "Hidden/GameLab/Illustration/Supper" {
  Properties {
     _Source ("Source", 2D) = "white" {}
     _Seconds ("Time", Float) = 0
     _Period ("Period", Float) = 12
     _Tile ("Source UV", Vector) = (0,0,1,1)

 _Behind ("_Behind", 2D) = "white" {}
 _StencilArt ("_StencilArt", 2D) = "white" {}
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
sampler2D _StencilArt;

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

// Independent tongues lean and narrow at the tip. All roots stay on the fuel bed.
float2 blazeV(float2 uv,int j,float2 bed,float2 scaleV,out float4 a){
 float r=chip(j+1.42),sw=chip(j+6.33),v=1-uv.y;
 float q=turn*(7+floor(sw*6.0))+j*8;
 float pulse=.5+.38*sin(q)+.12*sin(q*2);
 float len=(.63+.37*chip(j+21.))*(.73+pulse*.39);
 float bend=(.13+.12*sin(q-v*5.1)+.08*sin(turn*3))*v*v;
 float2 d=float2(.76*(r-.5)+bend+(uv.x-.5)*(.32+.21*sw)*(1-.59*v),.08*sw-v*len);
 a=float4(r,sw,q,pulse);
 return bed+scaleV*d;
}
float4 blazeP(float2 uv,float4 a,float focus){
 float t=1-uv.y;
 float x=uv.x*2.-1.;
 float vein=.25*sin(11*t-a.z)+.19*sin(23*t-a.z*2);
 float heat=1.0-abs(x+vein*(.42+.52*t))-t*t-.10*sin(17.*x-a.z);
 float glow=smoothstep(-.18,.61,heat)*ramp(1,.32,t);
 float f=lerp(smoothstep(.01,.19,heat),smoothstep(-.58,.92,heat),focus)*trap(uv.x,.21,.79,.21)*trap(t,.15,.78,.16);
 float3 col=lerp(float3(1,.087,.004),float3(1.7,.85,.16),glow*(1.-.66*focus));
 return pigment(col,f*(.46+.32*a.w));
}
float2 cinderV(float2 uv,float n,float2 root,float2 span,out float4 a){
 float z=chip(n+7.61),u=frac(cycle*(4.+floor(4.99*z))+chip(n+8.83)),d=chip(n+3.15);
 float2 pt=root+float2((d-.5)*span.x+u*(32+37*sin(4*u+z*13)+18*sin(4*turn)), -span.y*u*(.38+.62*z));
 float phi=.3+.52*cos(turn*8.+n+u*5.);
 a=float4(ramp(0,.12,u)*ramp(.94,.55,u)*(.58+.38*sin(11*turn+2*n)),z,u,d);
 return pt+rotateV((uv-.5)*float2(13+8*z,24+12*d),phi);
}
float4 cinderP(float2 uv,float4 a){
 float2 q=uv*2.-1;
 float h=exp2(-5.*dot(q,q)),f=exp2(-65*q.x*q.x-17*q.y*q.y);
 return pigment(float3(1.6,.27+.38*f,.047),a.x*(.22*h+f));
}

float3 masks(float2 p){float2 u=(p-float2(412,380))/float2(268,392);return sqrt(saturate(ink(_StencilArt,u).rgb));}
static const float2 hook=float2(544,550);
float boiling(float t){return mark(t,2.31,.245)+.58*mark(t,2.65,.16)+.8*mark(t,6.78,.3)+mark(t,10.46,.23);}
float kettleAngle(){return .034*sin(turn*5)+.042*sin(turn*4+.45)*gust(tm)+.014*sin(turn*9);}
float2 kettle(float2 p){return pivotV(p,hook,kettleAngle());}
float2 placeArt(int k,float2 uv,out float4 a){
 a=0;
 if(k==0)return uv*ART;
 if(k==1)return artPoint(localRect(uv,float4(50,217,922,921)));
 if(k==2)return artPoint(localRect(uv,float4(1238,592,1672,885)));
 else if(k==3){
    float2 p=localRect(uv,float4(456,648,631,760));
    a.xy=p;
    float v=ramp(739,649,p.y);
    p.x+=v*(4*sin(turn*17-v*6.)+6*sin(turn*7-v*4.5));
    p.y+=v*(6*sin(turn*21+p.x*.055)+4*cos(turn*11));
    return artPoint(p);
 }
 if(k<10)return artPoint(blazeV(uv,k*1.313,float2(542,741),float2(159,118),a));
 else if(k==10)return artPoint(localRect(uv,float4(525,519,564,560)));
 else if(k==11)return artPoint(kettle(localRect(uv,float4(509,593,580,605))));
 else if(k==12||k==13){
    float2 p=localRect(uv,float4(486,544,604,673));a.xy=p;
    if(k==13)p=pivotV(p,float2(576,599),.096*boiling(tm))-float2(0,.5*boiling(tm));
    return artPoint(kettle(p));
 }
 else if(k<20){
    float j=k-14,r=uv.y,off=j*.39;
    float q=turn*3+off*7.3-r*9;
    float steam=mark(tm-r*.95,2.43,.86)+mark(tm-r*.97,6.82,.86)+mark(tm-r*.87,10.55,.73);
    float2 p=kettle(float2(515+fmod(j,2.)*53,597));
    p+=float2(r*(36+18*sin(q+off)+9*cos(turn*2-r*12.))+8*sin(r*3.4+off),-r*(171+j*14));
    p.x+=(uv.x-.5)*(10+78*r)*(1+steam*.38);
    a=float4(q,steam,r,j);
    return artPoint(p);
 }
 return artPoint(cinderV(uv,k,float2(551,719),float2(121,334),a));
}
float4 supperShader(Layer f){
 int k=f.part;float2 uv=f.uv,p=f.at*sheet/ART;
 float g=flutter(.42);
 if(k==0)return float4(original(uv).rgb,1);
 else if(k==1){
   float3 c=sourceAt(p);
   float clear=trap(p.x,475,614,15)*trap(p.y,421,720,18);
   clear=max(clear,spot(p,float2(625,430),float2(12,14)));
   clear*=ramp(757,724,p.y);
   c=lerp(c,under(p),clear);
   float bounce=spot(p,float2(542,707),float2(284,154));
   float sail=spot(p,float2(216,522),float2(173,173));
   float flicker=g*.81+.19*flutter(3.);
   c*=1.+(flicker-.4)*(.97*bounce+.8*sail);
   c+=float3(.129,.025,.002)*spot(p,float2(541,690),float2(116,76))*(.4+g);
   c+=float3(.058,.013,.002)*sail*max(.02,flicker)*smoothstep(.017,.25,c.r);
   return pigment(c,inBox(p,float4(50,217,922,921),70));
 }
 else if(k==2){
   float3 c=sourceAt(p);
   return pigment(c*(.72+.72*g)+float3(.058,.011,.002)*g*smoothstep(.03,.26,c.r),smoothstep(0,.2,edgeRoom(uv)));
 }
 else if(k==3){
    float2 q=f.aux.xy;
    float3 c=sourceAt(q);
    float w=smoothstep(.14,.69,c.r)*ramp(751,717,q.y)*ramp(666,677,q.y)*smoothstep(.0,.18,edgeRoom(uv));
    return pigment(c*(.9+.39*g),w*.92);
 }
 else if(k<10){float4 h=blazeP(uv,f.aux,.05);h.a*=.59*ramp(736.,714.,p.y);return h;}
 else if(k==10)return pigment(sourceAt(p),masks(p).b);
 else if(k==11)return float4(.023,.008,.003,1);
 else if(k==12||k==13){
    float2 q=f.aux.xy;
    float3 c=sourceAt(q);
    float w=k==12?masks(q).r:masks(q).g;
    float lower=ramp(603,668,q.y);
    c*=1+(g-.45)*(.37+1.32*lower);
    c+=float3(.49,.117,.003)*spot(q,float2(545-48*kettleAngle(),666),float2(24,9))*(.2+g);
    return pigment(c,w);
 }
 else if(k<20){
   float r=uv.y, x=uv.x*2-1;
   float wave=sin(f.aux.x+2.3*x+2.*r);
   float steam=.023+.066*f.aux.y+.014*sin(f.aux.x+f.aux.w);
   float flow=exp2(-6.*sqf(x+.13*wave))+.39*exp2(-24.*sqf(x-.28*wave));
   float cover=ramp(0,.12,r)*ramp(1,.27,r)*ramp(1,.56,abs(x));
   return pigment(lerp(float3(.92,.59,.32),float3(.52,.58,.66),saturate(r*2.7)),steam*flow*cover);
 }
 else {
 float4 c=cinderP(uv,f.aux);
 c.a*=1.-.9*spot(p,kettle(float2(544,627)),float2(65,44));
 c.a*=.69; return c;
 }
}
float4 paintArt(Layer f){return supperShader(f);}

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
