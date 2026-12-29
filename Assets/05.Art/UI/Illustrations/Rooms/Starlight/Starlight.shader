Shader "Hidden/GameLab/Illustration/Starlight" {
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

float3 masks(float2 p){float2 u=(p-float2(997,0))/float2(675,390);return sqrt(saturate(ink(_StencilArt,u).rgb));}
float wake(float t){return mark(t,2.09,1.04)+.74*mark(t,8.34,1.57);}
float2 northWind(float2 q){
 float s=saturate((1669.-q.x)*.00265)+q.y*.0031;
 float w=gust(tm-.94*s);
 float h=turn*3.-3.7*s;
 float2 a=float2(6.6*sin(h+.6)+3*sin(turn*7-4*s)-6*w, 3.3*cos(h*2+1.9*s)+7*w-4);
 return a*w*s*ramp(1681,1600,q.x);
}
float2 placeArt(int k,float2 uv,out float4 a){
 a=0;
 if(k==0)return uv*ART;
 else if(k==1)return artPoint(localRect(uv,float4(989,0,1672,399)));
 else if(k<18){
    float2 pointList[16]={float2(1034,131),float2(1175,129),float2(1080,75),float2(925,159),float2(1057,234),float2(1092,51),float2(1216,190),float2(970,86),float2(1178,260),float2(1302,218),float2(970,219),float2(930,310),float2(1078,326),float2(1140,94),float2(1132,198),float2(1267,268)};
    float s=chip(k+.07);float g=pow(saturate(.5+.5*cos((2+floor(s*4))*turn+2.8*k)),5);
    a.x=g*(.24+.33*chip(72.+k));
    return artPoint(pointList[k-2]+rotateV((uv-.5)*(8+12*g),.23));
 }
 else if(k<22){
   bool first=k<20;
   float u=(tm-(first?.83:6.68))/(first?1.34:1.78);
   float z=first?.29:.40;
   float2 head=(first?float2(1338,141):float2(1232,49))+float2(-1,z)*(first?447.:340.)*saturate(u);
   a.x=trap(u,.28,.73,.26);
   if(k==19||k==21)return artPoint(head+rotateV((uv-.5)*39,.32));
   float s=uv.x;
   float2 d=float2(s*171.,(uv.y-.5)*(20.-13.*s));
   return artPoint(head+float2(d.x,-d.x*z+d.y));
 }
 else if(k<28){
   float2 bulbs[6]={float2(1250,578),float2(1290,565),float2(1312,557),float2(1380,553),float2(1410,549),float2(1190,583)};
   a.x=.29+.31*flutter(k*2.38)+.15*cos(2*turn+k*3.);
   return artPoint(bulbs[k-22]+(uv-.5)*float2(39,23));
 }
 else if(k==28)return artPoint(localRect(uv,float4(1517,404,1672,754)));
 else if(k==29)return artPoint(localRect(uv,float4(1191,615,1672,825)));
 else if(k==30)return artPoint(localRect(uv,float4(693,674,1559,806)));
 else if(k==31)return artPoint(localRect(uv,float4(1001,690,1254,851)));
 else if(k<35){
   a.x=k==32?wake(tm-.55):(k==33?mark(tm,2.2,.44)+mark(tm,6.17,.68):mark(tm,4.67,.71)+mark(tm,10.1,.55));
   float2 c=k==32?float2(1136,765):(k==33?float2(1450,733):float2(1571,641));
   return artPoint(c+rotateV((uv-.5)*(k==32?70:47),.23));
 }
 else if(k<38){
   float j=k-35;
   float s=frac(cycle+.28+.353*j);
   float h=s*TA+j*2.01;
   float2 q=localRect(uv,float4(1442,110,1593,244));
   a.xy=q;
   a.z=trap(s,.16,.62,.15);a.w=.72+.26*sin(h*2);
   float2 t=q-float2(1527,171);
   t.y=t.y*(.61+.37*cos(h*3.))+.0017*t.x*t.x;
   t=rotateV(t,s*6.2+j*2+1.3*sin(h*2));
   float2 pos=float2((k==36?1127:1443)-s*263+77*sin(h*2-.5),41+757*s+16*sin(3*h));
   if(k==37)pos.x+=178;
   return artPoint(pos+t*(k==36?.15:(k==35?.28:.21)));
 }
 else if(k==38){
   float2 q=localRect(uv,float4(1015,-22,1692,335));a.xy=q;
   return artPoint(q+northWind(q));
 }
 else if(k==39||k==40){
    float2 q=k==39?localRect(uv,float4(1452,114,1591,239)):localRect(uv,float4(1584,270,1684,358));
    float2 pivot=k==39?float2(1534,131):float2(1637,287);
    float s=uv.y;
    a.xy=q;
    float b=(.088*sin(3*turn+k*.59-1.65*s)+.035*sin(8*turn-k+s)+.087)*gust(tm-.23*s);
    return artPoint(pivotV(q,pivot,b)+northWind(pivot)+float2(-2,5)*s*s*b*4);
 }
 else return artPoint(speckV(k,uv,float4(700,281,1660,790),44,float2(4,10),a));
}
float4 glass(Layer f){
 float2 uv=f.uv,p=f.at*sheet/ART,q=f.aux.xy;
 int k=f.part;
 float fl=flutter(.37);
 if(k==0)return original(uv);
 else if(k==1){
    float b=max(ramp(98,73,p.y),max(ramp(1301,1354,p.x)*ramp(170,143,p.y),ramp(1421,1454,p.x)*ramp(278,231,p.y)));
    b=max(b,ramp(1515,1558,p.x)*ramp(372,349,p.y));
    return pigment(under(p),b*ramp(987,1049,p.x));
 }
 else if(k<18)return pigment(float3(.63,.81,1.2),q.x*spark4(uv*2-1,1));
 else if(k<22){
   if(k==19||k==21)return pigment(float3(.72,.91,1.34),q.x*spark4(2*uv-1,1.3));
   float l=bell((uv.y-.5)*4.1),w=bell((uv.y-.5)*23.);
   return pigment(float3(.44,.67,1.1),q.x*(l*.18+.74*w)*sqf(1-uv.x)*ramp(0,.06,uv.x));
 }
 else if(k<28)return pigment(float3(1,.39,.072),q.x*bell(length(uv*2-1)*2.8)*.75);
 else if(k==28){
   float3 c=sourceAt(p);
   float light=spot(p,float2(1668,580),float2(76,104));
   return pigment(c*(.65+.72*fl)+float3(.45,.16,.027)*fl,light);
 }
 else if(k==29){
   float3 c=sourceAt(p);
   float fall=spot(p,float2(1448,672),float2(135,46))+.7*spot(p,float2(1577,694),float2(38,67))+.79*spot(p,float2(1633,784),float2(110,29));
   float streak=bell((p.x+uv.y*28.-1587.-15*sin(turn*3))/7.)*ramp(.034,.24,c.g);
   return pigment(c*(.71+.64*fl)+float3(.41,.18,.05)*streak,fall*ramp(0,.14,edgeRoom(uv)));
 }
 else if(k==30){
   float3 c=sourceAt(p);
   float s=frac(cycle*2.-.052);
   float wave=bell((p.x-1577+930*s)/58)*trap(s,.13,.9,.095);
   float d=length((p-float2(1120,696))/float2(416,52));
   float sheen=wave*ramp(.021,.23,c.g)*bell((d-1.)*5);
   return pigment(c*1.85+float3(.4,.2,.056),sheen*ramp(0,.09,edgeRoom(uv)));
 }
 else if(k==31){
   float c=wake(tm-.56);
   float n=spot(p,float2(1135,766),float2(23,20));
   float gem=spot(p,float2(1135,766),float2(6,6));
   return pigment(float3(1,.183,.037),c*(.31*n+.72*gem));
 }
 else if(k<35)return pigment(float3(1.27,.86,.46),q.x*spark4(2*uv-1,.78));
 else if(k<38){
   float3 c=sourceAt(q);
   return pigment(c*float3(2.2,3.5,3.6)+float3(.023,.015,.033),masks(q).r*f.aux.z*f.aux.w*ramp(.007,.05,c.r-1.1*c.b));
 }
 else if(k<=40){
   float3 c=sourceAt(q); float3 m=masks(q);
   float red=ramp(.0002,.0075,c.r-c.b*1.55)*ramp(.0004,.004,c.r-c.g*1.65);
   float warm=ramp(0,.016,c.r-c.g*2.)*ramp(.006,.027,c.r-c.b*2.25);
   float branch=max(ramp(1297.,1185.,q.x),ramp(1449.,1504.,q.x));
   float wood=m.b*ramp(.005,.028,under(q).b-c.b)*ramp(-.02,.002,c.r-c.b)*branch;
   wood=max(wood,m.b*ramp(.0004,.005,c.r-c.b*1.12));
   float window=max(ramp(89,59,q.y),max(ramp(1323,1348,q.x)*ramp(171,154,q.y),ramp(1444,1461,q.x)*ramp(238,228,q.y)));
   window=max(window,ramp(1535,1557,q.x)*ramp(319,302,q.y));
   float key=k==38?max(red,wood)*(1.-max(m.r,m.g))*window:(k==39?m.r*warm:m.g*warm*ramp(.04,.107,c.r));
   float w=gust(tm-.32*uv.y);
   float light=sin(turn*3-uv.y*2.6+q.x*.013)*w;
   return pigment(c*(1.+(k==38?.21:.46)*light),key*ramp(0,.026,edgeRoom(uv)));
 }
 else return speckP(uv,f.aux,float3(.58,.38,.19));
}
float4 paintArt(Layer f){return glass(f);}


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
