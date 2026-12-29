Shader "Hidden/GameLab/Illustration/Zenith" {
  Properties {
     _Source ("Source", 2D) = "white" {}
     _Seconds ("Time", Float) = 0
     _Period ("Period", Float) = 12
     _Tile ("Source UV", Vector) = (0,0,1,1)

 _Behind ("_Behind", 2D) = "white" {}
 _Maple ("_Maple", 2D) = "white" {}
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
sampler2D _Maple;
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

float3 masks(float2 p){float2 u=(p-float2(512,0))/float2(1160,356);return sqrt(saturate(ink(_StencilArt,u).rgb));}
// Distance is in pixels on the artist's sheet, never in Game View pixels.
// A gust reaches the canopy, the clock catches the travelling star, then the
// lower water and the stone lip pick up the same light in succession.
static const float2 axle=float2(1144.7,194.3);
static const float2 core=float2(1187.8,175.4);
static const float2 sun=float2(773.2,382.7);
float chime(float t){return mark(t,2.53,1.14)+.66*mark(t,8.97,1.52);}
float wind(float t){
 return .51+.46*mark(t,1.94,1.56)+.25*mark(t,6.1,1.87)+.47*mark(t,9.53,1.57);
}
float2 polarV(float a){float s,c;sincos(a,s,c);return float2(c,s);}
float2 orbit(int id,float theta,out float z){
 // A circular brass rail in a rotating plane. The projected major axis and
 // depth are shared by rails, light-catchers and the little travelling stones.
 float ph=turn+(id==0?.24:2.2);
 float2 sc=polarV(theta);
 float axis=id==0?-.56+.46*sin(ph):.65+.35*cos(ph);
 float tilt=id==0?.48+.34*cos(ph):.37+.22*sin(ph);
 float size=id==0?122.7:96.2;
 z=sc.y*sqrt(1.-tilt*tilt);
 return axle+size*rotateV(sc*float2(1,tilt),axis)*(1.+.029*z);
}
float2 rail(int id,bool forward,float2 uv,out float4 a){
 float phi=(uv.x+(forward?0.:1.))*TA*.5;
 float motion=phi+(id==0?-turn:turn);
 float centerZ,prevZ,postZ;
 float2 c=orbit(id,phi,centerZ);
 float2 tangent=orbit(id,phi+.009,postZ)-orbit(id,phi-.009,prevZ);
 float2 n=normalize(float2(-tangent.y,tangent.x)+.00001);
 float w=(id==0?4.21:2.65)*(1+.15*centerZ);
 a=float4(uv.y*2-1,phi,centerZ,motion);
 return c+n*(uv.y*2-1)*w;
}
float2 arch(float u){
 // Travel along the irregular, stationary hoop on the summit.
 return bezierV(float2(958,208),float2(978,-20),float2(1258,-2),float2(1295,200),u);
}
float2 starPath(int j,float t){
 if(j==0)return bezierV(float2(709,162),float2(801,82),float2(953,78),float2(1187,175),t);
 if(j==1)return bezierV(float2(811,28),float2(926,134),float2(1040,-129),float2(1187,175),t);
 return bezierV(float2(1568,33),float2(1433,86),float2(1403,18),float2(1187,175),t);
}
float2 starV(int id,bool trail,float2 uv,out float4 a){
 float s=frac(2*cycle+(id==0?.604:id==1?.498:.546));
 float t=1-pow(abs(1-s),1.26);
 float pos=t-(trail?(1.-uv.x)*.34:0);
 float2 c=starPath(id,pos);
 float d=trap(s,.12,.91,.09)*ramp(.0,.07,pos);
 float z=(.72+.28*sin(12*turn+id))*(id==0?1:.63);
 a=float4(d,z,s,pos);
 if(!trail)return c+(uv-.5)*(id==0?61:38);
 float2 q=starPath(id,pos+.005)-starPath(id,pos-.005);
 return c+(uv.y*2-1)*normalize(float2(q.y,-q.x)+.0001)*(id==0?2.6:1.83);
}
float2 brook(int j,float2 v){
 float s=v.y;
 // Distinct heads and tails for the falls, hidden by the rim and the spray.
 float4 e=j==0?float4(969,406,953.5,520):
          j==1?float4(1079.4,322,1071.4,382):
          j==2?float4(1040.7,328.2,1036,383):
          j==3?float4(1194.1,320,1192.7,356):float4(1091,322,1086,372);
 float w=j==0?28.:j==1?16.:j==2?8.:j==3?10.3:5.6;
 float v2=frac(v.x*6.)*.18;
 float2 c=lerp(e.xy,e.zw,s);
 c.x-=(j==0?3.:1.69)*sin(3.14*s);
 c.x+=.93*sin(17*s-8*turn+j)*s;
 c+=float2((2*v.x-1)*w*(.74+.26*s),-2.8*(v.x-.5));
 return c;
}
float2 windSkin(int k,float2 uv,out float4 a){
 a=0;
 float4 area=k==56?float4(549,-8,669,301):k==57?float4(560,-13,865,150):
             k==58?float4(1316,-19,1709,217):k==59?float4(1491,149,1714,311):float4(1481,604,1710,808);
 float2 q=localRect(uv,area);
 float h=q.x*.018+q.y*.026;
 a.xy=q;
 float t=turn;
 float2 p=q;
 if(k==56){
  float trail=saturate((q.y-46.)/237.);
  float amp=wind(tm-.45*trail);
  float rate=(.067*sin(3*t-1.89*trail-.64)-.088*amp+.025*sin(5*t-2.71*trail+.9));
  p=pivotV(q,float2(634,38),rate*ramp(42,139,q.y));
  p.x+=(1.54*sin(7*t-h)+1.65*sin(4*t-2*h))*trail;
  p.y+=trail*(1.62*cos(5*t-h)-1.4*amp);
 }else if(k==57){
  float flex=ramp(603,715,q.x)*ramp(-11,62,q.y+max(0,q.x-706)*.31);
  float amp=wind(tm-.0011*(q.x-596));
  p+=flex*float2(5.1*sin(4*t-h)+4.5*amp,6.1*cos(3*t-.82*h)-2.3*amp+1.7*sin(8*t+2*h));
 }else if(k==58||k==59){
  bool upper=k==58;
  float2 pivot=upper?float2(1674,81):float2(1683,225);
  float2 delta=q-pivot;
  float flex=ramp(0,upper?271:118,length(delta));
  float flow=wind(tm-.0024*length(delta)-(upper?0:.48));
  float tw=(upper?.024:.042)*sin(3*t+.6*flex+(upper?.4:1.2))-.033*flow;
  float toss=ramp(26,145,q.y)*(upper?1:.9);
  float delay=h*1.21+flex*2.1;
  p=pivotV(q,pivot,tw*(.45+.55*flex));
  p+=flex*float2(3.8*sin(4*t-delay)+flow*(3.+4*toss),1.5*toss+2.7*cos(6*t+.88*delay)+1.17*sin(9*t-h));
 }else{
  float flex=ramp(746,622,q.y)*ramp(1530,1592,q.x);
  p+=flex*float2((5.2*sin(4*t-h)+8.7*wind(tm-.9)),(1.9*sin(6*t-h)+2.7*wind(tm-.9)));
 }
 p.y=lerp(q.y,p.y,ramp(0.,26.,q.y));p.x=lerp(q.x,p.x,ramp(1672,1623,q.x));
 a.z=.974+.043*sin(4*t+h)+.072*chime(tm-.3);
 return p;
}
// Project a curling leaf onto the picture plane. Its own spin, the pressure of
// the gust and gravity are independent, and its back darkens when it turns.
float2 leafV(int id,float2 uv,out float4 a){
 float seed=chip(id+13.36);
 float start=chip(id+39.62);
 float phase=frac(cycle+start);
 float nearV=id<3?1.:id<8?.56:.23;
 float dist=lerp(16.,46.,nearV)*(.76+.44*seed);
 float2 s,e;
 if(id==0){s=float2(1461,69); e=float2(987,663);phase=frac(cycle+.06);}
 else if(id==1){s=float2(597,224); e=float2(1097,827);phase=frac(cycle+.622);}
 else if(id==2){s=float2(1605,192); e=float2(1319,767);phase=frac(cycle+.387);}
 else if(id<8){
  s=float2(660+seed*119,42+seed*59);
  e=float2(826+seed*482,644+seed*152);
 }else{
  s=float2(1490+seed*165,115+seed*130);
  e=float2(918+seed*388,675+seed*65);
 }
 float p=ramp(.03,.95,phase),h=TA*(phase*(2+floor(seed*2))+seed);
 float2 offset=lerp(s,e,phase);
 float direction=(e.x-s.x)>0?1:-1;
 float breeze=wind(tm-.58*seed);
 offset.x+=direction*(39+38*seed)*sin(h)*(.52+.48*nearV)+16*nearV*sin(2*h+seed);
 offset.y+=17*cos(h*2.+1.6*seed)+9*sin(h+seed)+10*breeze;
 float spin=sin(h+1)*1.12+.41*cos(h*2+2.7*seed)+direction*.24;
 float tilt=cos(h*2-1.31);
 float2 v=uv-.5;
 float fold=1.-abs(2*v.x);
 v.y*=.20+.77*abs(tilt);
 v.y+=.23*v.x*v.x+.128*fold*sin(h*2)+.052*sin(h*2+v.x*4.7);
 float lit=lerp(.76,1.2,.52+.48*tilt)+.31*chime(tm-.4);
 float fade=trap(phase,.15,.82,.139);
 float i=fmod((float)id+1.,4.);
 a=float4((uv+float2(fmod(i,2.),floor(i*.5)))*.5,lit,fade*lerp(.63,1.,nearV));
 return offset+rotateV(v*dist,spin);
}


float2 worldV(int k,float2 uv,out float4 a){
 a=0;
 if(k==0)return uv*sheet;
 if(k==1)return localRect(uv,float4(516,0,899,339));
 if(k==2)return localRect(uv,float4(1290,0,1672,328));
 if(k==3)return localRect(uv,float4(823,88,984,302));
 if(k==4)return localRect(uv,float4(1094,599,1300,700));
 if(k<=8){
   float4 r=k==5?float4(547,126,864,371):k==6?float4(702,398,1734,748):
            k==7?float4(672,652,1124,918):float4(918,499,1483,699);
   float2 q=localRect(uv,r);a.xy=q;
   float slow=turn+q.y*.0037;
   float sway=(k==5?9.:k==6?19.:k==7?13.:25.)*sin(slow+(k-5)*1.7);
   float2 d=float2(sway+4*sin(2*turn+q.y*.03),3*cos(2*turn+.011*q.x)+3*sin(slow-1.1*uv.x));
   return q+d*ramp(.0,.22,edgeRoom(uv));
 }
 if(k==9)return sun+(uv-.5)*float2(417,247);
 if(k==10)return core+(uv-.5)*float2(732,492);
 if(k<=16)return starV(k<=13?k-11:k-14,k<=13,uv,a);
 if(k<=26){
   float2 hub[10]={float2(745,178),float2(787,147),float2(857,125),float2(839,69),float2(938,94),float2(1011,26),float2(1077,9),float2(1231,38),float2(1399,134),float2(1525,61)};
   a.x=sqf(.5+.5*cos(turn*4+k*1.473))*(.61+.3*sin(turn*3+k*3.43));
   return hub[k-17]+(uv-.5)*(28+33*chip(k+.49));
 }
 if(k==27){
   float2 q=localRect(uv,float4(853,118,979,263));
   a.xy=q;
   float arm=ramp(949,866,q.x);
   float phi=turn+.34;
   float dx=arm*(-15.1*sin(phi)+6.6*sin(phi*2-.72));
   float dy=arm*(14.5*sin(phi*2-.36)+2.3*cos(phi));
   float2 j=q+float2(dx,dy+(q.y-185)*.11*arm*sin(phi));
   a.z=sin(phi*2.0-.36);
   return j;
 }
 if(k==28||k==29)return rail(k-28,false,uv,a);
 if(k==30)return axle+(uv-.5)*float2(205,176);
 if(k==31)return core+(uv-.5)*245.;
 if(k==32||k==33)return rail(k-32,true,uv,a);
 if(k==34||k==35){
   float z;
   float theta=turn*(k==34?1:2)+(k==34?.71:4.34);
   float2 c=orbit(k-34,theta,z);
   a=float4(z,theta,0,0);
   return c+rotateV((uv-.5)*(29+z*8.4),theta*.5);
 }
 if(k==36||k==37){
   float t=frac(cycle*2+(k==36?.2:.66));
   a.x=trap(t,.21,.79,.19);
   return arch(k==36?t:1.-t)+(uv-.5)*(k==36?81:41);
 }
 if(k==38)return core+(uv-.5)*float2(453,154);
 if(k==39)return localRect(uv,float4(902,19,1353,330));
 if(k<=44)return brook(k-40,uv);
 if(k<=49){
   int j=k-45;
   return brook(j,float2(.47,.95))+(uv-.5)*(j==0?float2(133,48):float2(67,25));
 }
 if(k==50)return localRect(uv,float4(786,305,1248,437));
 if(k==51)return localRect(uv,float4(990,397,1339,548));
 if(k<=54){
   float4 v=k==52?float4(771,464,1070,572):k==53?float4(946,427,1421,589):float4(1012,329,1304,425);
   float2 q=localRect(uv,v);a.xy=q;
   float t=turn+(k-51)*1.77;
   float d=ramp(0,.17,edgeRoom(uv));
   return q+d*float2(8*cos(2*t+.45*uv.x)+3*sin(t*3+uv.y*5.4),3.7*sin(2*t+uv.x*7.1));
 }
 if(k==55)return localRect(uv,float4(662,556,1646,761));
 if(k<=60)return windSkin(k,uv,a);
 if(k<=73)return leafV(k-61,uv,a);
 if(k<=93){
   int j=k-74;
   float2 c=speckV(j+2,uv,j<11?float4(576,91,1130,858):float4(1033,456,1642,824),26,float2(6,20),a);
   a.x*=.56+.34*chime(tm-.41);
   return c;
 }
 if(k==94)return localRect(uv,float4(939,641,1672,941));
 float s=frac(cycle*2+.68);
 a.x=trap(s,.28,.61,.26);
 return float2(1063+484*s,737-12*sin(s*3.19))+(uv-.5)*float2(126,42);
}
float2 placeArt(int k,float2 uv,out float4 a){return artPoint(worldV(k,uv,a));}


float canopy(float2 p){
 float vine=ramp(647,636,p.x-.17*max(0,p.y-113))+ramp(110,116,p.y);
 return saturate(vine);
}
float spurMask(float2 p){
 return ramp(174,191,p.y-.144*(p.x-1547));
}
float cutBranch(float2 q){
 return masks(q).r*ramp(532,575,q.x)*ramp(306,294,q.y);
}
float railCut(float2 q){
 float3 w=masks(q);
 return w.b*(1-w.g)*ramp(978,959,q.x)*ramp(257,242,q.y);
}
float tower(float2 q){return masks(q).g;}
float flying(float2 q){
 // Three detached leaves in the original painting have their own motion now.
 float a=spot(q,float2(1124,629),float2(20,11));
 float b=spot(q,float2(1157,657),float2(32,16));
 float c=spot(q,float2(1264,651),float2(19,12));
 return ramp(.055,.43,max(a,max(b,c)));
}
float stoneLine(float2 p){
 float x=p.x;
 float shelf=721.+12.*sqf((x-1370.)/360.)+86*ramp(1136,988,x);
 float keep=ramp(shelf-4,shelf-32,p.y);
 return keep;
}
float3 skyLeft(float2 q){
 float s=ramp(582,781,q.x);
 float l=ramp(86,178,q.y);
 return under(q)*lerp(lerp(float3(.62,.60,.58),float3(.36,.40,.48),l),float3(.97,.91,.83),s);
}
float cloudy(float2 p){
 float tx=ramp(763,898,p.x);
 float y=566-119*ramp(1195,1520,p.x);
 float low=lerp(582,717,ramp(769,1004,p.x));
 return ramp(y-21,y+32,p.y)*ramp(low,low-27,p.y)*ramp(1669,1522,p.x)*tx;
}
float4 vapor(int k,float2 p,float2 q,float2 uv) {
 float visible=0;
 float3 c=sourceAt(q);
 float vignette=ramp(.0,.158,edgeRoom(uv));
 if(k==5){
  float a=ramp(566,616,p.x)*ramp(820,762,p.x)*ramp(354,311,p.y);
  c=skyLeft(q);visible=a*ramp(555,600,p.x)*.57;
 }else if(k==6){
  float l=ramp(768,1034,p.x);
  float top=lerp(548,443,ramp(1191,1520,p.x));
  visible=ramp(top,top+52,p.y)*ramp(715,684,p.y)*l*ramp(1669,1536,p.x);
  visible=cloudy(p)*cloudy(q)*.98;
 }else if(k==7){
  float d=lerp(740.,788.,ramp(699,988,p.x));
  visible=ramp(d+7,d+36,p.y)*ramp(852,819,p.y)*ramp(787,827,p.x)*ramp(992,934,p.x);
 }else{
  float y=555-55*ramp(1191,1502,p.x);
  visible=ramp(y,y+55,p.y)*ramp(700,669,p.y)*.77*cloudy(p)*cloudy(q);
 }
 if(k!=5)c=lerp(c,under(q),flying(q));
 float sunlit=.985+.03*cos(turn+.008*q.x)+.066*chime(tm-.58);
 return pigment(c*sunlit,vignette*visible);
}
float4 shafts(int k,float2 b){
 float edge=dot(b,b),fall=saturate(1-edge);float t=turn;
 float phase=k==9?.7+sin(t)*.08:.26;
 float2 d=b*float2(k==9?1.71:1.55,1);
 float angle=atan2(d.y,d.x+.00001);
 float glint=k==9?.42+.33*sin(t*2-.3)+.38*chime(tm+.5):chime(tm);
 float u=12*angle+.79*sin(4*angle)+.71*sin(t+phase)+.21*sin(t*2+angle);
 float rays=pow(.5+.5*cos(u),8.)+.52*pow(.5+.5*cos(u*3+3*angle),5.);
 float lumen=pow(fall,2.4)*(.27+.63*rays);
 if(k==9){
  float r=exp2(-dot(d,d)*95.);
  return pigment(float3(1.,.508,.151)+r*float3(.21,.34,.24),.14*lumen*(.49+glint)+r*(.13+.27*glint));
 }
 return pigment(float3(1.,.497,.169),(.022+.088*glint)*lumen);
}
float4 polished(Layer f,float2 p){
 int k=f.part;
 float4 a=f.aux;
 float3 metal=float3(.52,.237,.054);
 float orbSurface=length((p-float2(1141.6,201.1))/float2(83.9,80));
 float depth=a.z;
 float cover=ramp(.94,1.012,orbSurface);
 float fixedBrass=tower(p);
 float back=(k==28||k==29)?cover:1.;
 float low=1.-fixedBrass;
 low*=ramp(286.,270.,p.y-.18*abs(p.x-1141.));
 float exposure=spot(p,core,float2(55,50));
 float blade=a.x;
 float tick=pow(abs(cos(a.w*29.)),9.);
 float stud=pow(abs(cos(a.w*9.)),46.);
 float rim=ramp(.37,.68,abs(blade));
 float gloss=pow(.5+.5*sin(a.y*3.+turn*2+.8),6.);
 float g=bell((blade+.49)*4.5)*(.67+.42*gloss);
 float3 wood=sourceAt(float2(878.3+blade*7.,192.+4.*sin(a.w*46.)));
 float3 c=lerp(float3(.126,.05,.033),.74*wood,.5+.5*depth);
 c+=float3(1,.605,.208)*(.039+g*.31+tick*.091+stud*.19+.39*gloss+.096*rim);
 c*=lerp(.87,1.15,depth*.5+.5);
 c+=float3(.53,.23,.07)*spot(p,core,float2(63,74));
 float op=ramp(1.,.44,abs(blade))*back*low*(1.-exposure*.41)*(k==29||k==33?.65:.95);
 return pigment(c,op);
}
float4 flowV(int i,float2 p,float2 uv){
 float y=uv.y,x=uv.x;
 float r=(i==0?112.:i==1?60.:42.);
 // Acceleration with height, independent streams, directional texture transport.
 float fall=sqrt(.042+y)-.204;
 float lanes=(x+.026*sin(y*8.-turn*7.+i)*y)*8.;
 float small=sin(lanes*3.8+.81*sin(lanes*2.1));
 float theta=fall*(i==0?30:19)-(i==0?9:10)*turn+1.9*sin(3.5*x+i);
 float glimmer=pow(.5+.5*cos(theta+1.16*small),3.);
 float band=pow(.50+.50*sin(2.91*lanes+.7*glimmer),2.);
 float broad=.5+.5*sin(17*x+i-.8*glimmer);
 float veil=.34+.43*band+.32*glimmer+.21*broad;
 float trans=trap(y,.087,.867,.093)*ramp(1.,.58,abs(2*x-1));
 float lineV=(x-.5)*1.9;
 float2 pt=p+float2(.43*sin(lanes*3.6+theta),-3.7*glimmer-1.7*small);
 float3 color=sourceAt(lerp(p,pt,ramp(.03,.23,y)*ramp(.98,.74,y)));
 float3 cool=float3(.42,.49,.81);
 float3 warm=float3(.86,.61,.383);
 float3 lit=lerp(cool,warm,ramp(.77,1.,y)*.42+.32*ramp(.5,.06,y));
 color=lerp(color,lit,.067+.24*band*glimmer+.14*glimmer);
 color*=.76+.26*veil+.28*glimmer+.11*chime(tm-.35-y*.48);
 float l=saturate(.35+.73*veil);
 return pigment(color,trans*l);
}
float4 breakWater(int j,float2 uv){
 float2 q=uv*2.-1;
 float pulse=.54+.22*sin(8*turn+j)+.15*sin(11*turn+j+q.x*9)+.19*chime(tm-.85);
 float fog=exp2(-4*dot(q,q))*ramp(1.,.65,length(q));
 float head=exp2(-8.*q.x*q.x-78.*sqf(q.y-.12+.1*sin(q.x*12+turn*5)));
 return pigment(float3(.907,.769,.81),pulse*(.30*fog+.31*head));
}
float4 cloudEdge(int k,float2 p,float2 q,float2 v){
 float edge=ramp(.012,.205,edgeRoom(v));
 float mass=.54+.23*sin(q.x*.055+1.53*sin(q.y*.06)+turn)+.12*cos(turn*2-q.x*.084);
 float h=v.y-(.52+.18*cos(v.x*4.9+turn)*.53+.037*sin(5*turn+v.x*15));
 float f=bell(4.04*h);
 float weight=mass*f*edge;
 float3 tint=k==52?float3(.39,.28,.44):k==53?float3(.82,.58,.53):float3(.88,.68,.69);
 float3 color=lerp(under(q),tint,.36);
 if(k==52)weight*=ramp(967,918,p.x)*.43;
 if(k==53)weight*=ramp(1042,1206,p.x)*.48;
 if(k==54)weight*=ramp(1108,1161,p.x)*.47;
 return pigment(color,weight*(.9+.12*chime(tm-.72)));
}


void shadeSummit(Layer f,out float4 result){
 result=0;
 int k=f.part;
 float2 p=f.at*sheet/ART,uv=f.uv,q=f.aux.xy,b=uv*2.-1.;
 float d=dot(b,b),e=chime(tm);
 if(k==0){result=original(uv);return;}
 if(k==1){
   float y=288-149*ramp(615,659,p.x)-91*ramp(721,810,p.x);
   float x=552+.00375*sqf(max(0.,174.-p.y))+13*ramp(160,187,p.y);
   float cut=ramp(x-12,x+10,p.x)*ramp(885,843,p.x)*ramp(y+45,y,p.y);
   {result=pigment(skyLeft(p),cut);return;}
 }
 if(k==2){
   float y=82.+75*ramp(1348,1448,p.x)+116*ramp(1453,1509,p.x)+26*ramp(1521,1604,p.x);
   float cut=ramp(1298,1331,p.x)*ramp(y+28,y,p.y);
   float3 sky=under(p)*float3(1.13,1.06,.99);
   float heat=ramp(1377,1698,p.x)*ramp(38,218,p.y);
   sky=lerp(sky,lerp(float3(.74,.36,.364),float3(1.,.71,.44),ramp(1590,1684,p.x)),heat*.86);
   {result=pigment(sky,cut);return;}
 }
 if(k==3){
   float left=968-.24*(p.y-132)+.0008*sqf(p.y-132);
   float feather=ramp(830,869,p.x)*ramp(104,135,p.y)*ramp(279,248,p.y);
   float cut=ramp(left+9,left,p.x)*feather*(1.-tower(p));
   float3 sky=under(p)*float3(1.11,.978,.81)+float3(.062,.019,0)*ramp(155,227,p.y);
   {result=pigment(sky,cut);return;}
 }
 if(k==4){result=pigment(under(p),flying(p));return;}
 if(k<=8){result=vapor(k,p,q,uv);return;}
 if(k<=10){result=shafts(k,b);return;}
 if(k<=13){
   float w=exp2(-11*b.y*b.y);
   float s=pow(uv.x,2.)*(.78+.22*cos(uv.x*43+turn*5));
   {result=pigment(float3(1.,.67,.26),w*q.x*q.y*s*.87);return;}
 }
 if(k<=16){
   float lights=spark4(b,.86)+.27*exp2(-6.*d);
   {result=pigment(float3(1.35,1.02,.55),q.x*q.y*lights);return;}
 }
 if(k<=26){result=pigment(float3(1.21,.93,.57),q.x*(spark4(b,.92)+.09*exp2(-6*d)));return;}
 if(k==27){
   float3 c=sourceAt(q);
   float track=sin((q.y+.08*(q.x-934))*1.22-turn*12);
   float glint=bell((q.y-(187+41*sin(turn*2)))/9.5);
   c*=.99+.07*track+.28*glint+.11*f.aux.z;
   c+=float3(.48,.23,.044)*glint;
   {result=pigment(c,railCut(q)*(1-tower(p)));return;}
 }
 if(k==28||k==29||k==32||k==33){result=polished(f,p);return;}
 if(k==30){
   float ang=atan2(b.y,b.x+.0001);
   float a=.47+.19*cos(ang*3-turn)+.26*cos(ang*9.+10*length(b)-turn*2.);
   {result=pigment(float3(1,.547,.155),exp2(-3.5*d)*(.09+.36*e)*a);return;}
 }
 if(k==31){
   float halo=exp2(-4.6*d),beam=exp2(-33*d);
   {result=pigment(float3(1.2,.863,.39)+float3(.14,.29,.41)*beam,(.047+.161*e)*halo+(.083+.29*e)*beam);return;}
 }
 if(k==34||k==35){
   float r=length(b);
   float exposed=lerp(ramp(82,90,length(p-axle)),1.,ramp(-.05,.1,q.x))*(1.-tower(p));
   float3 gem=lerp(float3(.47,.17,.022),float3(1.21,.94,.54),ramp(.22,.13,r));
   float g=.83*ramp(.31,.173,r)+.24*exp2(-4.6*d);
   {result=pigment(gem,g*exposed*ramp(275,249,p.y));return;}
 }
 if(k==36||k==37){
   float ray=spark4(rotateV(b,.21+turn*.5),1.)+.21*exp2(-6*d);
   {result=pigment(float3(1.22,1.07,.62),ray*q.x);return;}
 }
 if(k==38){
   float2 v=rotateV(b*float2(1.3,.49),.08);
   float bars=exp2(-6.*v.x*v.x-10070.*v.y*v.y)*ramp(1.,.3,abs(v.x));
   float lens=exp2(-6.2*d);
   {result=pigment(float3(1.15,.907,.57),(.47*bars+.25*lens)*e);return;}
 }
 if(k==39){
   float3 c=sourceAt(p);
   float metal=tower(p)*ramp(.14,.54,c.r);
   float2 delta=(p-axle)/float2(198,163);
   float t=(delta.x-.74*sin(2.*turn-.54))+.12*delta.y;
   float pulse=bell(t/.09);
   {result=pigment(c*(1.08+.76*pulse+.28*e),metal*ramp(305,278,p.y));return;}
 }
 if(k<=44){result=flowV(k-40,p,uv);return;}
 if(k<=49){result=breakWater(k-45,uv);return;}
 if(k<52){
   float3 c=sourceAt(p);
   float d0=(uv.x-(.5+.4*sin(2*turn-(k==50?1.85:2.26))))+.21*b.y;
   float shine=bell(6*d0)*(.6+.69*chime(tm-.62));
   {result=pigment(c+float3(.37,.173,.052)*shine,ramp(.24,.61,c.r)*ramp(0,.23,edgeRoom(uv)));return;}
 }
 if(k<=54){result=cloudEdge(k,p,q,uv);return;}
 if(k==55){
   float3 c=sourceAt(p);
   float v=chime(tm-.91);
   {result=pigment(c*float3(1.16,1.12,1.04),.61*v*ramp(0,.37,edgeRoom(uv))*ramp(.3,.82,c.r)*(1-flying(p)));return;}
 }
 if(k<=60){
   float3 c=sourceAt(q);
   float w=cutBranch(q);
   if(k==56||k==57)w*=k==56?canopy(q):1.-canopy(q);
   if(k==58||k==59)w*=k==59?spurMask(q):1.-spurMask(q);
   if(k==60){
     w=ramp(614,642,q.y)*ramp(766,731,q.y)*ramp(1495,1548,q.x);
   }
   {result=pigment(c*f.aux.z,w);return;}
 }
 if(k<=73){
   float4 leaf=inkLod(_Maple,q,k<64?2.9:k<69?3.7:4.34);
   float3 c=leaf.rgb*float3(1.55,1.06,.77)+float3(.092,.014,.003);
   {result=pigment(c*f.aux.z,leaf.a*f.aux.w*ramp(.015,.079,edgeRoom(uv)));return;}
 }
 if(k<=93){result=speckP(uv,f.aux,float3(.8,.48,.192));return;}
 if(k==94){
   float3 c=sourceAt(p);
   float rim=bell((p.y-733.)/39.)*ramp(1021,1127,p.x);
   float flash=chime(tm-.79);
   float gleam=.084*sin(2.*turn-p.x*.021)+.28*flash;
   {result=pigment(c*(1.+gleam),rim*ramp(.112,.47,c.r)*ramp(1523,1457,p.x));return;}
 }
 {result=pigment(float3(1.,.79,.4),.35*q.x*(exp2(-9*d)+.69*exp2(-3*b.x*b.x-266*b.y*b.y)));return;}
}

float4 paintArt(Layer f){float4 value=0;shadeSummit(f,value);return value;}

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
