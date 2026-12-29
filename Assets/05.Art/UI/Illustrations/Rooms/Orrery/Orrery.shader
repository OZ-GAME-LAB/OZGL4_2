Shader "Hidden/GameLab/Illustration/Orrery" {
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

float3 masks(float2 p){float2 u=(p-float2(0,0))/float2(672,648);return sqrt(saturate(ink(_StencilArt,u).rgb));}
static const float2 zenith=float2(406.5,173);
float rise(float t){return mark(t,2.4,1.43)+.66*mark(t,8.8,1.86);}
float swingArm(){
 return .019*sin(turn*4-.3)+.009*sin(turn*7+.8)-.037*gust(tm);
}
float2 pinTassel(){return pivotV(float2(18.4,344),float2(44,-9),swingArm());}
float2 linkAt(float u){
 float d=u*58; float b=.047*sin(turn*4-.96*u-.6)-gust(tm-.62*u)*.085;
 return pinTassel()+rotateV(float2(0,d),b+swingArm()*.84);
}
float2 orbitP(int j,float s,out float depth){
 float az=j==0?0:(j==1?-.15+.17*sin(turn):j==2?-.79+.55*sin(turn):.8+.34*cos(turn));
 float m=j==0?1:(j==1?.109+.08*cos(turn):j==2?.54*cos(turn+.72):.71*sin(turn*2.0+.34));
 float r=j==0?39.1:(j==1?43.:j==2?35.4:28.0);
 float c=cos(s),h=sin(s);
 depth=h*sqrt(saturate(1.-m*m));
 return zenith+rotateV(float2(c,h*m),az)*r;
}
float2 meridianV(int j,bool front,float2 uv,out float4 a){
 float d,z;
 float t=TA*.5*(uv.x+(front?0:1));
 float2 c=orbitP(j,t,d);
 float2 seg=orbitP(j,t+.024,z)-orbitP(j,t-.024,z);
 float2 n=normalize(float2(-seg.y,seg.x)+float2(.0001,0));
 float thick=j==0?2.76:(j==1?2.08:1.67);
 a=float4(uv.y*2-1,t,d,j);
 return c+n*(uv.y*2-1)*(thick+.35*d);
}
float2 placeArt(int k,float2 uv,out float4 a){
 a=0;
 if(k==0)return uv*ART;
 else if(k==1)return artPoint(localRect(uv,float4(0,0,110,624)));
 else if(k==2)return artPoint(localRect(uv,float4(105,0,565,635)));
 else if(k==3||k==4){
   float2 q=k==3?localRect(uv,float4(162,1,588,224)):localRect(uv,float4(194,352,631,578));a.xy=q;
   float s=uv.y,drift=(k==3?17:23)*sin(turn+.005*q.y+(k==3?1.73:0.));
   q+=float2(drift,4*cos(turn*2-uv.x*4))*ramp(0,.29,edgeRoom(uv));
   return artPoint(q);
 }
 else if(k<=8)return artPoint(meridianV(k-5,false,uv,a));
 else if(k==9)return artPoint(zenith+float2(0,2)+(uv-.5)*144);
 else if(k==10)return artPoint(zenith+(uv-.5)*float2(6,85));
 else if(k<=14)return artPoint(meridianV(k-11,true,uv,a));
 else if(k<=18){
   float2 v[4]={float2(-43,-3),float2(0,-43),float2(43,-2),float2(0,38)};
   return artPoint(zenith+v[k-15]+(uv-.5)*float2(7,9));
 }
 else if(k<=21){
   float q=turn*(k==19?1:2)+(k-19)*2.13;
   float d=0;
   float2 pos=orbitP(k-18,q,d);
   a.xy=float2(d,q);
   return artPoint(pos+rotateV((uv-.5)*(16+6*d),q));
 }
 else if(k<24){
    float2 c=k==22?float2(355,226):float2(448,225);
    return artPoint(c+(uv-.5)*41);
 }
 else if(k==24){
   float2 q=localRect(uv,float4(98,-15,477,628));a.xy=q;
   float h=q.x*.005+q.y*.016;
   float stem=saturate((q.x-119)/156)*ramp(626,572,q.y);
   float v=gust(tm-.0021*q.y);
   float u=(.36+.65*stem)*ramp(125,206,q.x);
   float2 b=float2(7.*sin(turn*4-h)+7.*v,6*sin(turn*3-h*1.12)+3.1*sin(turn*6.-h*2.));
   u*=.62+.65*sqf(sin(q.x*.021-h));
   u*=1.-.72*spot(q,float2(228,73),float2(44,48));
   return artPoint(q+u*v*b);
 }
 else if(k==25)return artPoint(localRect(uv,float4(0,0,238,799)));
 else if(k==26){
   float2 q=localRect(uv,float4(-27,-9,89,348));a.xy=q;
   return artPoint(pivotV(q,float2(44,-9),swingArm()));
 }
 else if(k==27){
   float2 q=localRect(uv,float4(1,342,37,406));a.xy=q;
   return artPoint(lerp(linkAt(0),linkAt(1),(q.y-344.)/58.)+float2(q.x-18.,0.));
 }
 else if(k==28){
   float2 q=localRect(uv,float4(-21,396,45,589));a.xy=q;
   float v=uv.y;
   float b=.094*sin(4*turn-1.25-.89*v)+.043*sin(turn*6-3*v)+.018*cos(9*turn-2*v)-.075*gust(tm-.88-.65*v);
   float2 d=q-float2(18,402);
   d.x+=v*v*(5.*sin(turn*7-uv.x*3.-v*2)+.18*d.x);
   return artPoint(linkAt(1)+rotateV(d,b));
 }
 else if(k==29)return artPoint(pinTassel()+float2(0,-138)+(uv-.5)*244.);
 else if(k==30)return artPoint(localRect(uv,float4(0,750,590,941)));
 else if(k==31)return artPoint(localRect(uv,float4(0,860,1298,922)));
 else if(k==32)return artPoint(localRect(uv,float4(1256,577,1672,936)));
 else if(k<37){
   float2 at[4]={float2(1420,849),float2(1512,803),float2(1609,716),float2(268,902)};
   float offset[4]={4.77,5.26,5.62,1.54};
   a.x=mark(tm,offset[k-33],.41)+.63*mark(tm,offset[k-33]+6.,.36);
   return artPoint(at[k-33]+rotateV((uv-.5)*45,.34));
 }
 else return artPoint(speckV(k,uv,float4(3,167,671,908),33,float2(4,12),a));
}
float4 gilt(float4 v){
 float a=v.x,t=v.y,d=v.z;
 float j=v.w;
 float gloss=bell(a*3+.78);
 float mirror=saturate(.46+.56*cos(t*2-.65+j*.58)+.1*sin(turn*2+t*3.));
 float tick=bell((frac(t*(j==0?7.64:5.093)+.5)-.5)*9)*ramp(0,1.,a);
 float3 brass=lerp(float3(.044,.026,.018),float3(.57,.268,.07),mirror);
 float3 col=brass*(1.-.56*abs(a))+float3(1.,.71,.35)*gloss*(.14+.62*mirror)+float3(.48,.21,.063)*tick;
 col=col*(.59+.16*d+.26*rise(tm))+float3(.025,.032,.089);
 float face=saturate(.45+.36*cos(9*t+turn)+.21*cos(38*t));
 col+=float3(.09,.053,.018)*face*mirror;
 return pigment(col,ramp(1,.5,abs(a))*(.88+.11*d));
}
float4 observatory(Layer f){
 int k=f.part;float2 uv=f.uv,p=f.at*sheet/ART,q=f.aux.xy;
 float lamp=flutter(.82),hot=rise(tm);
 if(k==0)return original(uv);
 else if(k==1)return pigment(under(p),ramp(103,83,p.x)*ramp(604,580,p.y));
 else if(k==2){
    float top=ramp(299,257,p.y)*ramp(543,477,p.x);
    float bot=ramp(283,257,p.x)*ramp(265,324,p.y)*ramp(634,623,p.y);
    return pigment(under(p),max(top,bot)*ramp(106,121,p.x));
 }
 else if(k==3||k==4){
   float3 c=k==3?under(q):sourceAt(q);
   float m=k==3?spot(q,float2(329,113),float2(152,95))*ramp(212,276,q.x)*ramp(200,149,q.y):spot(q,float2(367,472),float2(190,80))*ramp(229,275,q.x);
   return pigment(c*(.89+.13*hot),saturate(m*1.42)*ramp(0,.16,edgeRoom(uv)));
 }
 else if(k<=8)return gilt(f.aux);
 else if(k==9){
   float2 b=uv*2-1;
   float dd=dot(b,b);
   float m=exp2(-6.9*dd),c=exp2(-50*dd),inner=exp2(-433*dd);
   float sun=spark4(b*2.29,1.2);
   return pigment(float3(1.,.37,.073)+float3(.34,.36,.26)*(inner+sun),(.084+.183*hot)*m+(.26+.27*hot)*c+.77*inner+sun*(.38+.55*hot));
 }
 else if(k==10){
   return pigment(float3(.59,.31,.081),bell((uv.x-.5)*6.)*(.41+.26*cos(uv.y*6.28)));
 }
 else if(k<=14)return gilt(f.aux);
 else if(k<=18){
    float2 d=uv*2-1;
    float3 c=lerp(float3(.046,.021,.02),float3(.86,.45,.18),spot(d,float2(-.34,-.35),float2(.37,.33)));
    return pigment(c,ramp(.94,.44,dot(d,d)));
 }
 else if(k<=21){
   float2 v=uv*2-1;
   float h=exp2(-9.*dot(v,v));
   return pigment(float3(1.12,.67,.27),(.57+.37*q.x)*(.69*h+.62*spark4(v.xy,1.23)));
 }
 else if(k<24)return pigment(float3(1,.398,.061),(.13+.16*lamp+.12*hot)*bell(length(uv*2-1)*1.82));
 else if(k==24){
   float3 c=sourceAt(q),b=under(q);
   float red=ramp(-.002,.018,c.r*1.5-c.b);
   float occl=ramp(.001,.039,b.b-c.b);
   float shape=masks(q).b*saturate(.51*red+.69*occl)*ramp(.004,.036,abs(b.b-c.b)+abs(b.r-c.r)*1.7);
   float wall=masks(q).b*ramp(148,128,q.x)*ramp(116,121,q.x)*ramp(310,330,q.y);
   shape=max(shape,wall);
   float w=(.92+.33*lamp+.29*sin(turn*4-q.y*.018+.011*q.x)*gust(tm));
   return pigment(c*w,shape*ramp(0,.024,edgeRoom(uv))*ramp(109,115,q.x));
 }
 else if(k==25){
   float h=spot(p,float2(0,227),float2(160,325))+.22*spot(p,float2(31,595),float2(91,164));
   float2 hook=linkAt(1)+float2(17,86);
   float shadow=spot(p,hook,float2(35,137));
   return pigment(lerp(float3(.88,.329,.035),float3(.029,.009,.004),ramp(.06,.44,shadow)),.42*shadow+(.049+.165*lamp-.54*swingArm())*h*ramp(228,135,p.x));
 }
 else if(k<=28){
    float2 backSide=float2(q.x<0?(-.81*q.x+.35):q.x,q.y);
    float3 c=sourceAt(backSide);
    float3 m=masks(backSide);
    if(q.x<0&&k==26)m.r*=ramp(330,314,q.y);
    if(q.x<0&&k==28)m.g*=ramp(-17,-4,q.x);
    float lit=spot(q,float2(17,206),float2(66,89));
    if(k==26)return pigment(c*(.79+.38*lamp)+c*lit*(lamp-.35)*.73,m.r);
    if(k==27)return pigment(c*(.94+.36*lamp),m.g*trap(q.y,346,400,3));
    return pigment(c*(.71+.73*lamp+.14*cos(turn*4+uv.y*4)),m.g*ramp(397,404,q.y));
 }
 else if(k==29)return pigment(float3(.98,.33,.04),(.041+.127*lamp)*bell(length((uv*2-1)*1.55)));
 else if(k==30){
   float3 c=sourceAt(p);
   float m=spot(p,float2(42,843),float2(170,64))+.68*spot(p,float2(253,879),float2(61,97));
   return pigment(c*(.61+.88*lamp),m*ramp(749,779,p.y));
 }
 else if(k==31||k==32){
   float3 c=sourceAt(p);
   float s=frac(cycle*2.-.108);
   float m=bell((p.x-1850*s+.11*(p.y-814))/72.)*trap(s,.09,.9,.09);
   float gold=smoothstep(.02,.24,c.g)*ramp(1.38,2.08,c.r/max(.002,c.b));
   float w=k==32?bell((p.x+uv.y*24.-1627.-17*sin(turn*4.))/12.)*.64:0;
   return pigment(c*2.12+float3(.39,.176,.038),gold*(m+w)*ramp(0,.13,edgeRoom(uv)));
 }
 else if(k<37)return pigment(float3(1.2,.91,.47),q.x*spark4(2*uv-1,.94));
 else return speckP(uv,f.aux,float3(.58,.34,.112));
}
float4 paintArt(Layer f){return observatory(f);}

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
