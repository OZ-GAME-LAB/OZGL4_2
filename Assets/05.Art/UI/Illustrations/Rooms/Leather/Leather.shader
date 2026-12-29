Shader "Hidden/GameLab/Illustration/Leather" {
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

float3 masks(float2 p){float2 u=(p-float2(802,204))/float2(581,272);return sqrt(saturate(ink(_StencilArt,u).rgb));}
float tug(float t){return mark(t,2.42,.98)+.57*mark(t,8.21,1.31);}
float2 ringOffset(){return float2(-8,1.3)*(tug(tm)-.12*mark(tm,3.47,.34));}
float2 cordV(int j,float t,float side,int layer,out float4 attr){
 float2 p0,p1,p2,p3;
 if(j==0){p0=float2(975,252);p1=float2(925,246);p2=float2(901,272);p3=float2(873,296);}
 else if(j==1){p0=float2(873,296);p1=float2(824,338);p2=float2(878,358);p3=float2(944,360);}
 else if(j==2){p0=float2(944,360);p1=float2(989,362);p2=float2(1035,347);p3=float2(1081,350);}
 else if(j==3){p0=float2(1081,350);p1=float2(1118,350);p2=float2(1144,365);p3=float2(1162,378);}
 else if(j==4){p0=float2(1162,378);p1=float2(1183,394);p2=float2(1202,403);p3=float2(1224,400);}
 else{p0=float2(1224,400);p1=float2(1246,398);p2=float2(1258,397);p3=float2(1273,389);}
 float s=(j+t)/6.;
 float jump=sin(3.14159*s)*tug(tm-.36*s);
 float2 xy=bezierV(p0,p1,p2,p3,t)+ringOffset()*s*s;
 xy+=float2(-3.*jump,(-6.-10.*sin(s*7.4-3*turn))*jump);
 float height=(14*jump+10*mark(6*s,6*frac(cycle*2-.057),.9)*sin(s*3.14159)*trap(frac(cycle*2-.057),.16,.84,.16));
 float radius=layer==0?2.8+.11*height:2.82;
 xy+=curveNormal(p0,p1,p2,p3,t)*side*radius;
 xy.y+=layer==0?3+height*.31:-height;
 attr=float4(s,side,height,j);
 return xy;
}
float2 highThread(float t,float side){
 // The same pull travels through the spool into the loose end above the worktable.
 float pull=tug(tm-.68*t);
 float2 p0=float2(1217,142),p1=float2(1310,14+39*pull),p2=float2(1359,62-19*pull),p3=float2(1467,135);
 float2 c=bezierV(p0,p1,p2,p3,t);
 float wave=sin(3.14159265*t);
 c.y+=wave*(7.*sin(turn*3-9.*t)+4.*cos(turn*5-3.*t)+10.*pull*sin(turn*3+8.*t));
 return c+curveNormal(p0,p1,p2,p3,t)*side;
}
float2 placeArt(int k,float2 uv,out float4 a){
 a=0;
 if(k==0)return uv*ART;
 else if(k==1)return artPoint(localRect(uv,float4(803,210,1354,456)));
 else if(k==2)return artPoint(localRect(uv,float4(1427,0,1523,81)));
 else if(k==3){
  float2 q=localRect(uv,float4(608,0,884,169));a.xy=q;
  q+=float2(12*sin(9*turn-q.y*.039),16*sin(13*turn+.03*q.x))*spot(q,float2(742,83),float2(79,44));
  return artPoint(q);
 }
 else if(k<10)return artPoint(blazeV(uv,2.1*k,float2(739,133),float2(97,89),a));
 else if(k<20)return artPoint(cinderV(uv,k,float2(733,122),float2(91,129),a));
 else if(k==20){
   float2 q=localRect(uv,float4(1456,0,1496,47));
   a.xy=q;float w=1-uv.y;
   q+=float2(w*w*(7*sin(7*turn)+2*cos(16*turn)+5*tug(tm)),w*(3.6+6*sin(turn*15)+2*sin(turn*23)));
   return artPoint(q);
 }
 else if(k==21)return artPoint(localRect(uv,float4(1340,0,1659,186)));
 else if(k==22)return artPoint(localRect(uv,float4(1218,65,1672,416)));
 else if(k==23)return artPoint(localRect(uv,float4(668,127,892,368)));
 else if(k==24)return artPoint(localRect(uv,float4(895,38,1267,354)));
 else if(k==25)return artPoint(localRect(uv,float4(1162,222,1450,379)));
 else if(k<38){
  int j=k<32?k-26:k-32;
  float2 pos=cordV(j,uv.x,uv.y*2-1,k<32?0:1,a);
  return artPoint(pos);
 }
 else if(k<41){
  float2 q=localRect(uv,float4(1224,327,1338,405));
  a.xy=q;
  return artPoint(pivotV(q,float2(1276,363),-.085*tug(tm))+ringOffset()+(k==38?float2(2,4):0));
 }
 else if(k==41){
    float s=6.*frac(cycle*2-.057);
    float4 att;
    float2 pos=cordV((int)s,frac(s),0,1,att);
    a.x=trap(s,.69,5.26,.64);
    return artPoint(pos+rotateV((uv-.5)*51,.34));
 }
 else if(k<44){
    a.x=k==42?mark(tm,3.28,.57)+.72*mark(tm,9.32,.48):mark(tm,1.19,.48)+.5*mark(tm,6.64,.56);
    return artPoint((k==42?float2(1275,259):float2(1153,144))+rotateV((uv-.5)*59,.3));
 }
 else if(k<=45){
    a.xy=uv;
    return artPoint(highThread(uv.x,(uv.y*2.-1)*(k==44?2.74:1.47))+float2(0,k==44?1.8:0));
 }
 else if(k==46){
    float t=frac(2*cycle-.14);
    a.x=trap(t,.22,.6,.18);
    return artPoint(highThread(t,0)+rotateV((uv-.5)*30.,-.22));
 }
 else return artPoint(speckV(k,uv,float4(479,0,1655,314),32,float2(4,11),a));
}
float4 workLight(Layer f){
 int k=f.part;float2 uv=f.uv,p=f.at*sheet/ART,q=f.aux.xy;
 float candle=flutter(.32),fire=flutter(3.);
 if(k==0)return original(uv);
 else if(k==1){
   float w=masks(p).g;
   w=max(w,smoothstep(0,.38,uv.y)*trap(p.x,847,918,11)*trap(p.y,264,352,8));
   w=max(w,trap(p.y,345,404,9)*trap(p.x,913,1333,9));
   w=max(w,trap(p.x,1231,1328,4)*trap(p.y,341,394,3));
   return pigment(under(p),w);
 }
 else if(k==2)return pigment(under(p),trap(p.x,1462,1489,11)*ramp(49,42,p.y));
 else if(k==3){
    float3 c=sourceAt(q);
    float power=.7+fire*.73;
    return pigment(c*power+float3(.16,.038,.003)*spot(q,float2(746,98),float2(55,49))*fire,smoothstep(0,.23,edgeRoom(uv)));
 }
 else if(k<10){
    float4 c=blazeP(uv,f.aux,1.);
    c.a*=.22;return c;
 }
 else if(k<20){
    float4 c=cinderP(uv,f.aux);c.a*=.21;return c;
 }
 else if(k==20){
   float3 c=sourceAt(q);
   return pigment(c*(.93+.21*candle),smoothstep(.018,.14,c.g)*smoothstep(.0,.21,edgeRoom(uv)));
 }
 else if(k==21){
    return pigment(float3(1.,.32,.031),spot(p,float2(1476,31),float2(67,57))*(.06+.13*candle));
 }
 else if(k==22||k==23||k==24||k==25){
    float3 c=sourceAt(p);
    float flash=bell((p.x+.28*p.y-927.-924*frac(2*cycle+.01))/34.)*trap(frac(2*cycle+.01),.12,.88,.12);
    float glint=smoothstep(.009,.14,c.g);
    float glow=1.+(fire-.42)*(k==23?.91:.35)+(candle-.47)*(k==22?.84:.28);
    if(k==24){
       float spool=bell((p.x+.25*p.y-1188.-22*sin(turn*2+.89))/22.);
       glow+=.42*spool*glint+.28*tug(tm-p.x*.0004);
    }
    float3 rgb=c*glow+float3(.43,.23,.04)*flash*glint;
    float room=1.-max(trap(p.x,838,950,9)*trap(p.y,249,359,7),trap(p.x,1219,1338,4)*ramp(334,341,p.y));
    room*=1.-trap(p.x,930,1221,7)*ramp(340,345,p.y);
    return pigment(rgb,smoothstep(.0,.14,edgeRoom(uv))*room);
 }
 else if(k<32)return pigment(float3(.003,.001,0),.55*bell(q.y*1.31)*ramp(.145,.27,q.x));
 else if(k<38){
    float lit=bell((q.x-frac(2*cycle-.057))*20.)*trap(frac(2*cycle-.057),.09,.91,.09);
    float shine=smoothstep(.03,.93,.42+.55*sin(q.x*26+1.1)+lit);
    float3 brass=lerp(float3(.19,.053,.009),float3(1.44,.63,.123),shine);
    float3 col=brass*(.29+.81*bell((q.y+.13)*3.8))+float3(.69,.42,.17)*lit;
    return pigment(col,ramp(.67,.2,abs(q.y)));
 }
 else if(k==38)return pigment(float3(.005,.001,0),.92*masks(q).r);
 else if(k==39){
    float3 c=sourceAt(q);
    return pigment(c*(.8+.51*candle+.67*tug(tm)),masks(q).r);
 }
 else if(k==40)return pigment(float3(.86,.31,.02),.071*tug(tm)*spot(q,float2(1266,361),float2(26,12)));
 else if(k<44)return pigment(float3(1.21,.78,.3),q.x*spark4(uv*2.-1,1.12));
 else if(k<46){
   float s=uv.x;
   float lip=115.3+.076*(p.x-1361.);
   float fall=ramp(.018,.057,s)*lerp(1.,ramp(lip+1.,lip-1.,p.y),ramp(1272,1325,p.x));
   float width=abs(uv.y*2-1);
   if(k==44)return pigment(float3(.074,.022,.002),.29*fall*bell(width*1.38));
   float pulse=bell((s-frac(2*cycle-.14))*12);
   float intensity=.22+.17*sin(18.*s+1.17)+.38*tug(tm-.62*s)+.72*pulse;
   return pigment(float3(1.26,.55,.12)*(.27+intensity)+float3(.29,.23,.05)*pulse,fall*bell(width*1.84)*.69);
 }
 else if(k==46)return pigment(float3(1.17,.86,.39),.65*q.x*spark4(2*uv-1,.79));
 else return speckP(uv,f.aux,float3(.64,.269,.034));
}
float4 paintArt(Layer f){return workLight(f);}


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
