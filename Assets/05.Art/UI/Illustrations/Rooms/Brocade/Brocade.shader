Shader "Hidden/GameLab/Illustration/Brocade" {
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

float3 masks(float2 p){float2 u=(p-float2(222,0))/float2(662,810);return sqrt(saturate(ink(_StencilArt,u).rgb));}
float lampAngle(){return .045*sin(4*turn+.64)+gust(tm)*.03*sin(5*turn-.5);}
float2 lampV(float2 p){return pivotV(p,float2(414,9),lampAngle());}
float2 folds(float2 p){
 float fall=saturate(p.y/753.);
 float anchor=sin(3.14159*fall)*ramp(846,583,p.x);
 float breeze=gust(tm-.93*fall);
 float lean=sin(turn*3-4.2*fall+1.2)+.42*sin(turn*5.+p.x*.018-5*fall);
 return p+anchor*breeze*float2(12*lean,4.1*cos(turn*3-4*fall));
}
float2 placeArt(int k,float2 uv,out float4 a){
 a=0;
 if(k==0)return uv*ART;
 else if(k==1)return artPoint(localRect(uv,float4(222,0,751,766)));
 else if(k==2)return artPoint(localRect(uv,float4(106,50,524,634)));
 else if(k==3){a.xy=localRect(uv,float4(346,8,478,311));return artPoint(lampV(a.xy));}
 else if(k==4)return artPoint(lampV(float2(412,201))+(uv-.5)*float2(236,306));
 else if(k==5){
    a.xy=localRect(uv,float4(217,0,861,773));
    return artPoint(folds(a.xy));
 }
 else if(k<=8){
    float2 pointA=k==6?float2(552,393):k==7?float2(515,553):float2(648,140);
    a.x=k==6?mark(tm,2.06,.65):k==7?mark(tm,2.91,.58):mark(tm,.69,.38);
    return artPoint(folds(pointA)+rotateV((uv-.5)*63,turn*1.));
 }
 else if(k==9)return artPoint(localRect(uv,float4(988,690,1672,938)));
 else if(k==10)return artPoint(localRect(uv,float4(574,786,979,930)));
 else if(k==11||k==12){
    float2 q=k==11?float2(1551,808):float2(714,831);
    a.x=k==11?mark(tm,4.21,.61)+mark(tm,9.53,.45):mark(tm,6.13,.39);
    return artPoint(q+rotateV((uv-.5)*62,.49));
 }
 else return artPoint(speckV(k,uv,float4(180,57,571,549),30,float2(5,15),a));
}
float4 brocade(Layer f){
 float2 uv=f.uv,p=f.at*sheet/ART,q=f.aux.xy;int k=f.part;
 float lamp=.76+.49*flutter(.93);
 if(k==0)return original(uv);
 else if(k==1){
   float3 c=sourceAt(p);
   float wall=trap(p.x,353,475,14)*ramp(329,303,p.y);
   float cloth=masks(p+float2(17,0)).g*ramp(723,501,p.x)*trap(p.y,115,617,128);
   float w=max(wall,cloth);
   c=lerp(c,under(p),w);
   float light=spot(p,lampV(float2(414,197)),float2(128,238));
   c*=1.+light*(lamp-.9+lampAngle()*2);
   return pigment(c,ramp(222,335,p.x)*ramp(764,718,p.y)*ramp(751,701,p.x));
 }
 else if(k==2){
   float3 c=sourceAt(p);float windows=spot(p,float2(283,468),float2(74,162));
   float lights=windows*smoothstep(.03,.42,c.r)*ramp(361,339,p.x);
   return pigment(c*(.94+.61*flutter(3.8+p.y*.022)),lights);
 }
 else if(k==3){
    float3 c=sourceAt(q);
    float glass=spot(q,float2(412,198),float2(53,52))*smoothstep(.16,.8,c.r);
    c*=1.+glass*(lamp-.77)*1.7;
    c+=float3(.61,.275,.04)*glass*bell((q.x-415-lampAngle()*280)/6.);
    return pigment(c,masks(q).r);
 }
 else if(k==4){
   float2 s=uv*2.-1;
   return pigment(float3(1.,.339,.061),.15*lamp*exp2(-dot(s,s)*5.)*smoothstep(0,.11,edgeRoom(uv)));
 }
 else if(k==5){
    float3 c=sourceAt(q);
    float w=masks(q).g*ramp(859,731,q.x)*ramp(762,711,q.y);
    float ripple=gust(tm)*.22*sin(3*turn+q.x*.037-q.y*.005);
    float shine=bell((q.y-(-180+1120*frac(cycle*2+.17)))/65.);
    float thread=smoothstep(.013,.29,c.r)*smoothstep(.005,.11,c.g);
    c=c*(1+sin(turn*3-q.y*.017)*.045+ripple)+float3(.018,.015,.029)*max(ripple,0.);
    c+=thread*shine*float3(.97,.44,.075);
    return pigment(c,w);
 }
 else if(k<=8||k==11||k==12)return pigment(float3(1.5,.84,.37),spark4(uv*2-1,1.)*q.x);
 else if(k==9||k==10){
   float3 c=sourceAt(p);
   float thread=smoothstep(.026,.18,c.r)*smoothstep(.021,.142,c.g);
   float gold=bell((p.x-1830+1120*frac(cycle*2-.077))/78.);
   if(k==10)gold=bell((p.x-380-770*frac(cycle*2+.47))/66.);
   float3 r=c*(1.+thread*.37*sin(4*turn+p.x*.04))+gold*thread*float3(1.13,.57,.096);
   return pigment(r,smoothstep(0,.09,edgeRoom(uv)));
 }
 else return speckP(uv,f.aux,float3(.69,.306,.072));
}
float4 paintArt(Layer f){return brocade(f);}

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
