Shader "Hidden/GameLab/Illustration/Balance" {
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

float3 masks(float2 p){float2 u=(p-float2(0,0))/float2(460,224);return sqrt(saturate(ink(_StencilArt,u).rgb));}
// Each suspended pan has a short secondary arc about its own moving end of the beam.
float weigh(float t){
 float q=6.2831853*t/12;
 return .62*sin(2*q-.35)+.28*sin(4*q-.92)+.11*sin(9*q-.54)+.37*mark(t,1.88,.72)-.41*mark(t,7.4,.65);
}
float2 panV(float2 p,int right){
 float dir=right==1?-1:1;
 float2 joint=float2(right==1?342:86,-39);
 float roll=.018*sin(6*turn+dir)*(.34+abs(weigh(tm-.28)))+.012*weigh(tm-.43)*dir;
 float v=saturate(.5+weigh(tm)*dir*.46);
 return pivotV(p,joint,roll)+float2(dir*2.5*sqf(weigh(tm))+1.8,-4.-24*v);
}
float2 placeArt(int k,float2 uv,out float4 a){
 a=0;
 if(k==0)return uv*ART;
 else if(k==1)return artPoint(uv*float2(482,237));
 else if(k<=7){
   int j=(k&1);
   float2 q=localRect(uv,j==0?float4(0,0,206,213):float4(249,0,455,104));
   a.xy=q;
   float2 v=panV(q,j);
   if(k<=3)v+=float2(5,17+7*weigh(tm)*(j==0?1:-1));
   return artPoint(v);
 }
 else if(k==8)return artPoint(localRect(uv,float4(1190,714,1665,941)));
 else if(k<=12){
   float2 pos=k==9?float2(1397,761):k==10?float2(1510,781):k==11?float2(1554,827):float2(1297,844);
   float t=k==9?1.84:k==10?2.23:k==11?2.66:6.38;
   a.x=mark(tm,t,k==9?.61:.39)+.57*mark(tm,t+4.43,.42);
   return artPoint(pos+rotateV((uv-.5)*(k==9?83.:65.),-.55+.38*sin(turn*2)));
 }
 else if(k==13)return artPoint(localRect(uv,float4(1453,626,1672,784)));
 else if(k==14)return artPoint(localRect(uv,float4(1026,777,1475,941)));
 else return artPoint(localRect(uv,float4(44,218,239,375)));
}
float4 balanceShader(Layer f){
 int k=f.part;float2 p=f.at*sheet/ART,q=f.aux.xy,uv=f.uv;
 if(k==0)return original(uv);
 else if(k==1){
   float w=(1-smoothstep(202,221,p.y))*ramp(481,448,p.x);
   return pigment(under(p),w);
 }
 else if(k<8){
   float3 m=masks(q);
   float3 c=sourceAt(q);
   if(k==2||k==3){
     float b=spot(q,k==2?float2(92,157):float2(361,45),float2(105,64));
     return pigment(float3(.006,.0007,.0007),.67*b*smoothstep(0.,.052,edgeRoom(uv)));
   }
   float h=weigh(tm-.09);
   float side=(k&1)==0?1.:-1.;
   float2 r=q-((k&1)==0?float2(97,131):float2(351,30));
   float fac=bell((r.x-h*83+side*r.y*.6)/15.);
   float3 reflection=sqrt(c)*float3(.92,.66,.38);
   float crystals=saturate((c.b+c.g)*15.);
   float3 rgb=c*(1.+.32*h*side)+fac*(reflection*.8+c*crystals*.89);
   float gold=smoothstep(.01,.076,c.r)*ramp(.017,.0,c.b-.35*c.g);
   float chain=m.g*(1.-m.r)*(.68+.32*gold);
   if(k>=6)return pigment(rgb,chain);
   else return pigment(rgb,m.r);
 }
 else if(k==8){
    float3 c=sourceAt(p);
    float3 v=sqrt(c);
    float l=frac((tm-.44)/4.);
    float r=bell((p.x-1184.-l*637.+.32*(p.y-782))/26.);
    float jewel=saturate((c.g+c.b)*26.)*smoothstep(.004,.059,max(c.r,max(c.g,c.b)));
    float3 d=c*(.96+.07*sin(3*turn+p.x*.027))+jewel*r*(v*.71+c*1.15);
    return pigment(d,smoothstep(0,.076,edgeRoom(uv)));
 }
 else if(k<=12){
    float3 tint=k==9?float3(.65,1.24,.98):k==10?float3(.71,.89,1.32):float3(1.39,.86,.71);
    return pigment(tint,q.x*(spark4(uv*2.-1,1.23)*.89+.056*spot(uv,.5,.225)*smoothstep(0,.2,edgeRoom(uv))));
 }
 else if(k==13||k==15){
    float3 c=sourceAt(p);
    float2 pos=(p-(k==13?float2(1534,701):float2(188,267)))/(k==13?float2(56,38):float2(35,25));
    float r2=dot(pos,pos);
    float sweep=bell((pos.x+.33*pos.y-1.52*sin(turn*2+.71))/.29);
    float life=smoothstep(.1,1.,max(abs(weigh(tm)),.35+.58*sin(turn*4)));
    float3 rim=c*bell((r2-1.25)/.42)*life*.48;
    float3 lift=float3(.53,.32,.2)*sweep*ramp(1.,.72,r2)*(.18+.61*life);
    return pigment(c+rim+lift,smoothstep(0,.07,edgeRoom(uv)));
 }
 else{
   float3 c=sourceAt(p);
   float v=bell((p.x-1010-520*frac(2*cycle+.32)+.27*(p.y-890))/29.);
   return pigment(c*(1.+1.34*v*smoothstep(.02,.18,c.g)),smoothstep(0,.083,edgeRoom(uv)));
 }
}
float4 paintArt(Layer f){return balanceShader(f);}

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
