Shader "Hidden/GameLab/Illustration/Afterglow" {
  Properties {
     _Source ("Source", 2D) = "white" {}
     _Seconds ("Time", Float) = 0
     _Period ("Period", Float) = 12
     _Tile ("Source UV", Vector) = (0,0,1,1)

 _Behind ("_Behind", 2D) = "white" {}
 _Moth ("_Moth", 2D) = "white" {}
 _Cut ("_Cut", 2D) = "white" {}
 _Fold ("_Fold", 2D) = "white" {}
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
    sampler2D _Moth;
    sampler2D _Cut;
    sampler2D _Fold;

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

float3 maskCut(float2 p){float2 u=(p-float2(0,0))/float2(404,781);return sqrt(saturate(ink(_Cut,u).rgb))*step(0,edgeRoom(u));}
float3 maskFold(float2 p){float2 u=(p-float2(101,0))/float2(293,693);return sqrt(saturate(ink(_Fold,u).rgb))*step(0,edgeRoom(u));}

// A draught crosses the high window, travels down the leather and lifts the loose thread.
float breeze(float t){
 return mark(t,1.37,1.15)+.33*mark(t,3.86,1.43)+.91*mark(t,7.17,1.42)+.13*sin(t*1.570796327);
}
float recoil(float t){return mark(t,1.91,.82)-.23*mark(t,2.96,.38)+.83*mark(t,7.88,1.05)-.19*mark(t,9.13,.51);}
float hot(){return .38+.61*flutter(1.4)+.23*mark(tm,2.04,.67)-.24*mark(tm,1.32,.54)+.16*mark(tm,8.51,.55);}
float2 hanger(float2 p,bool right){
 float2 pin=right?float2(66,152):float2(26,139);
 float u=right?.48:0;
 float wind=breeze(tm-.28-u*.46);
 float phase=turn*(right?5:6)-u;
 float theta=-(.013+.026*wind)*sin(phase)-.035*wind+.004*cos(2*phase+.9);
 return pivotV(p,pin,theta);
}
float2 flyAt(float t){
 float2 origin=float2(130,654),p=origin;
 if(t>.46&&t<2.02)p=bezierV(origin,float2(179,628),float2(53,561),float2(102,479),ramp(.46,2.02,t));
 else if(t>=2.02&&t<4.18)p=bezierV(float2(102,479),float2(142,410),float2(295,541),float2(317,344),ramp(2.02,4.18,t));
 else if(t>=4.18&&t<6.5)p=bezierV(float2(317,344),float2(330,222),float2(97,194),float2(160,385),ramp(4.18,6.5,t));
 else if(t>=6.5&&t<7.88)p=bezierV(float2(160,385),float2(200,461),float2(154,533),float2(98,498),ramp(6.5,7.88,t));
 else if(t>=7.88&&t<9.37)p=bezierV(float2(98,498),float2(150,423),float2(261,567),origin,ramp(7.88,9.37,t));
 float u=t*.5235987756;
 return p+trap(t,1.11,8.78,.57)*float2(11*sin(8*u+.71)+4*cos(17*u),9*cos(12*u)+4*sin(19*u));
}
float2 flyingMoth(int k,float2 uv,out float4 a){
 float2 pivot=flyAt(tm);
 float travel=trap(tm,1.,8.92,.52);
 float beat=.5+.5*sin(turn*57+1.23*sin(7*turn)-.72*cos(3*turn));
 float flex=mark(tm,.38,.34)+.41*mark(tm,10.44,.58);
 float wing=lerp(.56+.28*flex,.22+.78*beat,travel);
 float tilt=.23+(sin(turn*2-.72)*.95-.45*cos(3*turn))*travel;
 float2 st=uv;
 if(k==33)st.x*=.49;else if(k==34)st.x=.51+.49*uv.x;else if(k==35)st.x=.397+.206*uv.x;
 float2 d=(st-float2(.50,.632))*float2(73,36.5);
 float side=abs(d.x);
 float height=ramp(2,16,side);
 d.x*=lerp(1,wing,ramp(1,5,side));
 d.y-=height*(1-wing)*14.4+2.11*travel*beat;
 float near=spot(pivot,float2(32,520),float2(158,161));
 float depth=1-.255*ramp(533,288,pivot.y)+.055*near;
 float2 xy=pivot+rotateV(d,tilt)*depth;
 a=float4(st,near,wing);
 if(k==31)xy=float2(128+.27*(pivot.x-128),738)+d*float2(1.39,.49);
 if(k==32)xy=float2(35+.17*(pivot.x-95),512+.33*(pivot.y-496))+d*float2(-.41,.36);
 return xy;
}
float2 reel(float2 q){float s=recoil(tm-.06);return pivotV(q,float2(143,742),.031*s-.012*mark(tm,9.45,.22));}
float2 gThread(int j,float u,float v,bool shadow,out float4 a){
 float2 p0,p1,p2,p3;
 if(j==0){p0=float2(155,722);p1=float2(173,726);p2=float2(168,738);p3=float2(186,740);}
 else if(j==1){p0=float2(186,740);p1=float2(210,743);p2=float2(226,747);p3=float2(209,754);}
 else if(j==2){p0=float2(209,754);p1=float2(184,760);p2=float2(135,765);p3=float2(124,757);}
 else{p0=float2(124,757);p1=float2(117,748);p2=float2(194,756);p3=float2(197,743);}
 float z=(j+u)*.25;float w=sin(3.14159265*z);
 float kink=recoil(tm-.64*z);
 float2 at=bezierV(p0,p1,p2,p3,u);
 float height=(16+10*sin(z*7.9-3*turn))*kink*w;
 at+=float2(w*30*kink,w*3.6*kink)+(reel(p0)-p0)*ramp(.252,0,z);
 float width=shadow?2.7+.13*height:2.28;
 at+=v*width*curveNormal(p0,p1,p2,p3,u);
 at.y+=shadow?2.13+.31*height:-height;
 a=float4(z,v,height,kink);
 return at;
}
float2 placeArt(int k,float2 uv,out float4 a){
 a=0;float2 p=0;
 if(k==0)p=uv*sheet;
 else if(k==1)p=localRect(uv,float4(109,0,449,434));
 else if(k<4){
  p=localRect(uv,k==2?float4(111,0,314,232):float4(111,175,232,421));a.xy=p;
  float w=ramp(0,297,p.y)*ramp(122,163,p.x);
  float g=breeze(tm-.0019*p.y);
  p+=w*float2(11.64*g+3.7*sin(4*turn-.023*p.y),3.23*sin(4*turn+.042*p.x-.029*p.y)-3.21*g);
 }
 else if(k<8){
  bool right=(k==5||k==7);
  float2 q=localRect(uv,right?float4(47,142,92,349):float4(9,125,45,320));a.xy=q;
  p=hanger(q,right);if(k<6)p+=float2(4.8+2.2*hot(),5.6);
 }
 else if(k<10){
  p=localRect(uv,k==8?float4(153,412,393,687):float4(100,412,294,630));a.xy=p;
  float u=ramp(454,602,p.y);
  float g=breeze(tm-.005*(p.y-361)-(k==9?.21:0));
  p+=u*float2(6.51*g+2.31*sin(3*turn+.047*p.x),-5.24*g+1.9*cos(4*turn-p.x*.04));
 }
 else if(k==10)p=localRect(uv,float4(50,0,888,706));
 else if(k==11)p=uv*float2(181,773);
 else if(k==12)p=localRect(uv,float4(0,686,550,879));
 else if(k==13)p=localRect(uv,float4(0,363,99,577));
 else if(k==14){
  float v=1-uv.y;float s=2*uv.x-1;
  float gust0=breeze(tm-.23);
  float wriggle=5.1*sin(turn*9-v*4.2)+1.7*sin(16*turn-v*7.64);
  float tilt=v*v*(9.1*gust0+wriggle);
  float height=46+28*hot()-8*gust0+3.2*sin(19*turn);
  float radius=(15.1+2.9*cos(turn*13-v*4.9))*(1-.67*v);
  p=float2(17+tilt+s*radius,553.1-height*v);
  a=float4(v,s,tilt,height);
 }
 else if(k==15)p=localRect(uv,float4(0,399,139,648));
 else if(k==16)p=localRect(uv,float4(30,711,252,774));
 else if(k==17){a.xy=localRect(uv,float4(88,650,169,752));p=reel(a.xy);}
 else if(k>=20&&k<28)p=gThread((k-20)&3,uv.x,uv.y*2-1,k<24,a);
 else if(k==28){
  float e=frac(2*cycle-.211);float4 temp;
  p=gThread(int(4*e),frac(4*e),0,false,temp)+rotateV((uv-.5)*57,.25);
  a.x=.81*trap(e,.11,.50,.11);
 }
 else if(k<=35)p=flyingMoth(k,uv,a);
 else if(k<96)p=speckV(k,uv,float4(123,101,580,574),57,float2(4.7,12),a);
 else p=speckV(k,uv,float4(12,305,246,708),19,float2(6.1,13.7),a);
 return artPoint(p);
}
float3 tableRoom(float2 p){
 float3 init=sourceAt(p);
 if(p.x>719)return init;
 float3 empty=under(p);
 float erase=inBox(p,float4(89,644,177,765),5)*ramp(695,690,p.y)+inBox(p,float4(128,414,397,694),22);
 erase=max(erase,inBox(p,float4(78,0,319,448),21));
 erase=max(erase,inBox(p,float4(-2,115,98,361),13));
 erase=max(erase,inBox(p,float4(-21,361,134,771),17));
 erase=max(erase,inBox(p,float4(-11,682,620,895),9)*ramp(614,303,p.x));
 return lerp(init,empty,saturate(erase));
}
float4 paintArt(Layer f){
 int k=f.part;
 float2 p=f.at*sheet/ART,uv=f.uv,q=f.aux.xy;
 float h=hot();float3 fireTint=float3(1,.392,.058);
 float4 c=0;
 if(k==0)c=pigment(tableRoom(p),1);
 else if(k==1){
  float3 glass=under(p);float skyPulse=sin(2*turn-.012*p.x+.008*p.y);
  float light=smoothstep(.018,.11,glass.b);
  c=pigment(glass*float3(.84,.92,1.13)*(.88+.18*skyPulse+.37*breeze(tm)),light*inBox(p,float4(112,3,426,411),18));
 }
 else if(k<4){
  float3 ivy=sourceAt(q);
  float lit=ramp(.04,.0018,ivy.b-ivy.r*.55);
  float alpha=maskFold(q).b*lit*ramp(116,143,q.x);
  c=pigment(ivy*(.89+.12*sin(3*turn-.036*q.y)),1.1*alpha*(k==2?ramp(229,199,q.y):ramp(188,211,q.y)));
 }
 else if(k<8){
  float mask=maskCut(q).r;
  float shine=bell((q.y-238-80*frac(cycle*2-.187))/17)*ramp(260,293,q.y)*trap(frac(cycle*2-.187),.07,.9,.07);
  float3 tool=sourceAt(q)*(1+.54*(h-.66))+float3(.38,.158,.026)*shine*smoothstep(.016,.17,sourceAt(q).r);
  c=k<6?pigment(float3(.004,.002,.001),mask*.74):pigment(tool,mask);
 }
 else if(k<10){
  float3 masks=maskFold(q);
  float value=k==8?masks.g:masks.r;
  float3 col=sourceAt(q)*(.76+.35*h+.11*sin(turn*3-.05*q.x)*ramp(487,630,q.y));
  c=pigment(col,value);
 }
 else if(k==10){
  float b=p.x-.601*p.y-32*sin(turn)-15*sin(2*turn);
  float shaft=.61*bell((b-205)/97)+.24*bell((b-126)/21)+.36*bell((b-332)/35);
  float beam=shaft*(.034+.027*breeze(tm)+.011*cos(turn*2))*ramp(67,258,p.y)*ramp(701,394,p.y);
  float noise=frac(52.982*frac(dot(p,float2(.06711,.005836))))-.5;
  c=pigment(float3(.46,.49,.47),beam+.004*noise*ramp(0,.013,beam));
 }
 else if(k==11){
  float3 lit=sourceAt(p),empty=under(p);
  float3 gain=max(0,lit-empty);
  float keep=maskCut(p).b;
  float glass=inBox(p,float4(-12,399,84,559),13);
  float3 lamp=lerp(empty,lit,.85+.55*(h-.55));
  lamp=lerp(lamp,empty+gain*(.29+.15*h),glass);
  lamp=lerp(lamp,empty,glass*spot(p,float2(17,515),float2(24,68)));
  c=pigment(lamp,keep);
 }
 else if(k==12){
  float3 lit=sourceAt(p),empty=under(p);
  float shadow=ramp(704,684,p.y);
  float clean=inBox(p,float4(70,669,185,768),14)+inBox(p,float4(96,709,247,788),21);
  float x=p.x;
  float3 exposed=lerp(lit,empty*(1+float3(2.63,3.55,2.13)*ramp(111,245,p.x)),saturate(clean));
  float3 value=empty+max(0,exposed-empty)*(.34+1.08*h+.08*sin(11*turn+.023*p.x));
  c=pigment(value,ramp(689,703,p.y)*ramp(873,856,p.y)*lerp(ramp(85,121,x),ramp(1,32,x),ramp(750,789,p.y))*ramp(548,342,x));
 }
 else if(k==13){
  float3 col=sourceAt(p);
  float shell=spot(p,float2(27,510),float2(55,108))*maskCut(p).b;
  float halo=spot(p,float2(17,523),float2(44,51));
  float3 glass=under(p)+float3(1,.295,.024)*(halo*(.53+.43*h)+shell*.27);
  float glint=saturate(ramp(33,41,p.x)*ramp(.021,.41,col.g)+ramp(482,461,p.y)*ramp(.05,.45,col.g));
  glass+=col*glint*.8;
  c=pigment(glass,shell*1.32*ramp(558,549,p.y));
 }
 else if(k==14){
  float v=f.aux.x,x=f.aux.y;
  float radius=pow(saturate(1-v),.8)*(.39+.41*bell((v-.268)/.231))+.04;
  float heat=abs(x)/radius;
  float flame=ramp(1.15,.9,heat)*ramp(.02,.121,v)*ramp(.99,.92,v);
  float core=ramp(1.06,.22,heat)*ramp(.22,.44,v)+.82*ramp(1,.18,heat)*ramp(.1,.19,v);
  float wick=bell(x*4.3)*ramp(.30,.13,v);float3 heatColor=lerp(float3(1.5,.64,.058),float3(1.6,1.34,.92),saturate(core));c=pigment(lerp(heatColor,float3(.24,.038,.002),wick),max(flame,wick));
 }
 else if(k==15){
  float warm=spot(p,float2(18,521),float2(58,72));
  float wick=spot(p,float2(16.7,540),float2(22,24));
  c=pigment(float3(1,.492,.05),warm*(.091+.084*h)+wick*.082);
 }
 else if(k==16){
  c=pigment(float3(.001,.0008,.0001),.84*spot(p,float2(127,744),float2(55,8))+.48*spot(p,float2(143,744),float2(81,16)));
 }
 else if(k==17){
  float3 spool=sourceAt(q);float spec=bell((q.x-137-6*sin(3*turn)-4*recoil(tm))/13);
  c=pigment(spool*(.72+.43*h+.44*spec+.43*recoil(tm)),maskCut(q).g);
 }
 else if(k>=20&&k<28){
  float d=abs(q.y);
  float pulse=bell((q.x-frac(2*cycle-.143))*12)*trap(frac(cycle*2-.143),.14,.83,.14);
  float v=.41+.43*cos(q.x*21-1.3)+.24*pulse+.34*h;
  float3 col=lerp(float3(.172,.048,.009),float3(1,.57,.18),saturate(v))*(.42+.77*bell((q.y+.17)*3.8));
  c=k<24?pigment(float3(.012,.002,.001),.74*bell(d*1.31)*ramp(.11,.26,q.x)):pigment(col+float3(.7,.5,.13)*pulse,ramp(.81,.27,d));
 }
 else if(k==28)c=pigment(float3(1,.843,.35),.89*q.x*spark4(uv*2-1,1.1));
 else if(k>=31&&k<=35){
  float4 fur=inkLod(_Moth,q,4.82);
  float alpha=smoothstep(.09,.81,fur.a);
  if(k==31)c=pigment(float3(.006,.003,.003),alpha*.50*ramp(550,648,flyAt(tm).y));
  else if(k==32)c=pigment(fur.rgb*.67,alpha*f.aux.z*.51*maskCut(p).b);
  else {
   float center=ramp(.111,.035,abs(q.x-.5));
   float hairline=ramp(.3,.2,q.y);
   float split=saturate(center+hairline*ramp(.121,.085,abs(q.x-.5)));
   float3 tone=lerp(float3(.41,.51,.81),float3(1.12,.88,.51),ramp(350,579,p.y));
   tone+=float3(.44,.37,.23)*f.aux.z*h;
   c=pigment(fur.rgb*tone*(.74+.32*f.aux.w),alpha*(k==35?split:1.-split*.32));
  }
 }else{
   c=speckP(uv,f.aux,k<96?float3(.74,.77,.81):float3(1,.52,.138));
   c.a*=k<96?.52:.64;
 }
 return c;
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
