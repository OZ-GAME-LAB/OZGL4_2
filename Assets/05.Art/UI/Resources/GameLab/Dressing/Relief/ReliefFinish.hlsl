#if !defined(RELIC_THEATRE) && !defined(RELIC_HOUR) && !defined(RELIC_WITCH) && !defined(RELIC_MYTH) && !defined(RELIC_DARK) && !defined(RELIC_COSMOS) && !defined(RELIC_LIGHT)
// Unity also parses the shared vertex stage without fragment keywords.
#define RELIC_LIGHT 1
#endif
#if defined(RELIC_LIGHT)
static const float4 ZIP=float4(522,419,0.0019,92);
static const float2 artExtent=float2(1045.,1505.);
#elif defined(RELIC_THEATRE)
static const float4 ZIP=float4(513.,445.5,.00189,86.);
static const float2 artExtent=float2(1024.,1536.);
static const float2 IRIS=float2(511.,353.);
static const float4 GAP=float4(379.,648.,352.,347.);
static const float4 RIM=float4(33.4,45.5,6.,-1.);
static const float2 RADIUS=float2(48.5,48.5);
static const float3 LID=float3(.485,.083,.054);
static const float3 GLIMMER=float3(.993,.554,.146);
static const float3 ALLOY0=float3(.162,.054,.014);
static const float3 ALLOY1=float3(.986,.655,.282);
static const float3 WEAVE=float3(.25,.029,.042);
#elif defined(RELIC_HOUR)
static const float4 ZIP=float4(488.,428.,.00223,103.);
static const float2 artExtent=float2(1024.,1536.);
static const float2 IRIS=float2(511.5,344.);
static const float4 GAP=float4(373.,653.,346.,340.);
static const float4 RIM=float4(29.2,39.4,6.,-1.);
static const float2 RADIUS=float2(47.2,47.);
static const float3 LID=float3(.565,.132,.037);
static const float3 GLIMMER=float3(.982,.49,.088);
static const float3 ALLOY0=float3(.173,.062,.012);
static const float3 ALLOY1=float3(.982,.642,.286);
static const float3 WEAVE=float3(.026,.197,.21);
#elif defined(RELIC_DARK)
static const float4 ZIP=float4(516,446.9,0.00196,98);
static const float2 artExtent=float2(1034.,1520.);
static const float2 IRIS=float2(516.5,348.);
static const float4 GAP=float4(382.,657.,350.,340.);
static const float4 RIM=float4(29.,45.,-4.,0.);
static const float2 RADIUS=float2(50.,51.);
static const float3 LID=float3(0.46,0.264,0.49);
static const float3 GLIMMER=float3(0.83,0.26,1.);
static const float3 ALLOY0=float3(0.115,0.068,0.06);
static const float3 ALLOY1=float3(0.77,0.608,0.489);
static const float3 WEAVE=float3(0.128,0.048,0.132);
#elif defined(RELIC_MYTH)
static const float4 ZIP=float4(515.52,443.2,0.001364,92);
static const float2 artExtent=float2(1035.,1520.);
#define AMBROSIA
static const float2 IRIS=float2(519.,349.);
static const float4 GAP=float4(367.,660.,357.,347.);
static const float4 RIM=float4(26.,43.,35.,17.);
static const float2 RADIUS=float2(53.,49.1);
static const float3 LID=float3(.49,.087,.132);
static const float3 GLIMMER=float3(.21,.96,.853);
static const float3 ALLOY0=float3(0.155,0.057,0.016);
static const float3 ALLOY1=float3(1.,0.71,0.294);
static const float3 WEAVE=float3(0.38,0.015,0.061);
#elif defined(RELIC_WITCH)
static const float4 ZIP=float4(550.5,590.42,0.00268,75.2);
static const float2 artExtent=float2(1045.,1505.);
static const float2 IRIS=float2(555.,503.);
static const float4 GAP=float4(432.,685.,505.,500.);
static const float4 RIM=float4(35.9,40.5,1.,-5.);
static const float2 RADIUS=float2(44.75,44.75);
static const float3 LID=float3(0.41,0.26,0.27);
static const float3 GLIMMER=float3(1.,0.46,0.59);
static const float3 ALLOY0=float3(0.164,0.069,0.016);
static const float3 ALLOY1=float3(1.,0.687,0.325);
static const float3 WEAVE=float3(0.38,0.071,0.122);
#elif defined(RELIC_COSMOS)
static const float4 ZIP=float4(507.8,485.26,0.001782,94);
static const float2 artExtent=float2(1024.,1536.);
static const float2 IRIS=float2(516.,401.);
static const float4 GAP=float4(367.,662.,404.,400.);
static const float4 RIM=float4(39.,39.,.5,4.);
static const float2 RADIUS=float2(53.,53.);
static const float3 LID=float3(0.234,0.208,0.4);
static const float3 GLIMMER=float3(0.57,0.71,1.);
static const float3 ALLOY0=float3(0.11,0.061,0.032);
static const float3 ALLOY1=float3(0.94,0.702,0.477);
static const float3 WEAVE=float3(0.064,0.099,0.193);
#endif
float3 sampleArt(float2 p){return readPlate(float2(p.x/artExtent.x,1.-p.y/artExtent.y)).rgb;}

sampler2D _DepthRelief;
float4 _Frame;
float4 _Gate; // travel, crown, sunrise, vertical progress
float4 _Air;  // current, recoil, beam, wing spring
float4 _Timepiece;  // continuous time, local time, direction, impact
float4 _Sequence, _Stream;
float4 _Gaze;
float _Light, _Vowel;
static float3 world;
static float4 pig;
static float3 normalView;
#define travel _Gate.x
#define crown _Gate.y
#define dawn _Gate.z
#define ray _Gate.w
#define beam _Air.z
#define sheen _Air.x
#define light _Light
#define eye _Gaze.xyz
#define clock _Timepiece
#define air _Air
#define sequence _Sequence
#define stream _Stream
float shadow(float2 uv,float z){
    float o=0.;
    float2 r=float2(.71,.71);
    [unroll] for(int i=1;i<13;i++){
        float t=(i-.5)/12.;
        float2 stepPx=(r*float2(7.9,8.5)+float2(-4.7,7.8))*_Frame.z*t;
#if defined(UNITY_UV_STARTS_AT_TOP)
        stepPx.y=-stepPx.y;
#endif
        float h=1792.*(tex2D(_DepthRelief,uv+stepPx*_Frame.xy).r-.5)-z;
        o+=smoothstep(1.6,4.5,h-10.*t)*(.94-.39*t);
        r=float2(-.73737*r.x-.67549*r.y,.67549*r.x-.73737*r.y);
    }
    return min(.56,.056*o);
}

float sq(float f){return f*f;}
float hash(float2 x){return frac(sin(dot(x,float2(12.4385,78.713)))*538.12);}
float noiseAt(float2 p){
    float2 v=floor(p),f=frac(p);f=f*f*(3.-2.*f);
    return lerp(lerp(hash(v),hash(v+float2(1,0)),f.x),lerp(hash(v+float2(0,1)),hash(v+1.),f.x),f.y);
}
// Zipper centre x, quadratic depth, curvature and width measured on the source plate.
// The pull and end stops stay fixed. Each bank of teeth follows its own side of the fold.
float3 speak(float3 col,float2 p){
    if(_Vowel<=.001) return col;
    float t=(p.x-ZIP.x)/ZIP.w;
    if(abs(t)>=1.)return col;
    float bend=p.x-ZIP.x;
    float y=p.y-(ZIP.y-ZIP.z*bend*bend);
    if(abs(y)>41.)return col;
    float s=saturate(1.-t*t);
    float lift=pow(s,1.68)*_Vowel;
    float upper=-lift*6.8,lower=lift*13.9;
    float mask= 1.-smoothstep(24.,41.,abs(y));
    float d=min(y-upper,lower-y);
    float2 pick=p;
    pick.y-=lerp(upper,lower,smoothstep(-.3,.4,y-.25*lower))*mask;
    float3 rim=sampleArt(pick);
    float3 inside=float3(.044,.012,.015)+float3(.212,.037,.039)*exp(-sq((lower-y-2.5)/4.1)-sq((t+.133)*1.76));
    inside+=float3(.081,.047,.026)*exp(-sq((d-.12)/1.4));
    rim=lerp(rim,inside,smoothstep(-.6,.92,d)*smoothstep(.035,.21,lift));
    return lerp(col,rim,mask*smoothstep(.0,.064,lift));
}

#if defined(RELIC_LIGHT)
float3 gaze(float3 col,float2 p){
 float2 e=p-float2(521.5,331.);
 if(abs(e.x)>141.||abs(e.y)>45.)return col;
 float x=e.x;
 float u=clamp((p.x-392.)/260.,0.,1.);
 float span=4.*u*(1.-u);
 float top=lerp(333.,325.,u)-30.*span-3.2*sin(6.283185*u-3.45);
 float low=lerp(333.,325.,u)+39.4*span+1.7*sin(u*6.283185);
 float alpha=smoothstep(-1.2,1.1,min(p.y-top,low-p.y));
 if(alpha<.001)return col;
 float2 pp=p-eye.xy;
 float d=length(pp-float2(521.5,331.));
 float l=length(e);
 float2 whiteP=float2((x<0.?469.:574.)+clamp(.16*x,-8.,8.),clamp(p.y,312.,348.));
 float3 sclera=lerp(sampleArt(whiteP),col,smoothstep(49.,55.,l));
 // Looking up exposes the part of the iris painted under the rim. Follow
 // the same radius into visible amber instead of dragging the rim along.
 float v=saturate((pp.x-392.)/260.);
 float arc=4.*v*(1.-v);
 float hi=lerp(333.,325.,v)-30.*arc-3.2*sin(6.283185*v-3.45);
 float lo=lerp(333.,325.,v)+38.4*arc+1.7*sin(v*6.283185);
 float2 at=pp-float2(521.5,331.);
 float2 radial=normalize(float2(at.x<0.?-1.:1.,(at.y<0.?-1.:1.)*(.38+.009*abs(at.x)+.042*sin(.63*at.x))));
 float3 amber=sampleArt(float2(521.5,331.)+radial*d);
 float3 iris=lerp(amber,sampleArt(pp),smoothstep(2.,6.,min(pp.y-hi,lo-pp.y)));
 float3 c=lerp(iris,sclera,smoothstep(46.5,48.5,d));
 c*=.83+.17*smoothstep(0.,13.,p.y-top);
 c+=float3(1.,.72,.32)*(.17*light*crown)*exp(-sq((pp.x-516.)/27.)-sq((pp.y-355.)/17.));
 c+=float3(1.,.78,.48)*(.57*light*crown)*exp(-sq((pp.x-508.)/2.8)-sq((pp.y-317.)/5.));
 // A curved lid occludes the cornea. Its seam is locked to both canthi.
 float close=eye.z;
 float lidEdge=lerp(top-6.,low+8.,close);
 float crease=smoothstep(-6.,3.,p.y-lidEdge);
 c*=.69+.31*crease;
 if(close>.001){
  // Sample leather grain in two dimensions, as on the other four lids.
  // Stretching a strip from the upper seam also stretched gold highlights.
  float2 uv=float2(x*.04,(p.y-top-.24*close*(low-top))*.11);
  float grain=.59*noiseAt(uv*3.15)+.29*noiseAt(uv*6.62)+.12*noiseAt(uv*15.4);
  float3 leather=float3(.129,.238,.247)*lerp(.59,1.32,grain);
  float s=max(.0,lidEdge-p.y);
  float3 lid=leather*(.71+.23*smoothstep(2.,11.,s));
  lid+=float3(.078,.098,.097)*exp(-sq((s-6.)/5.));
  lid*=.37+.63*smoothstep(.4,6.,p.y-top);
  lid*=.52+.48*smoothstep(.35,4.,abs(p.y-lidEdge));
  c=lerp(c,lid,1.-smoothstep(-.8,.8,p.y-lidEdge));
 }
 return lerp(col,c,alpha);
}
#else
// The cornea moves below a pair of fixed eyelid curves. Coordinates are from the approved eye rim.
float smoothcap(float x){return smoothstep(0.,1.,x);}
float2 oracleLid(float x){
  // Oak and goat leather have a different crown. Register the actual seam and bottom welt.
  float a=clamp((x-358.)/300.,0.,.99999)*6.;
  float2 e0=float2(359.,359.),e1=float2(354.,376.),e2=float2(342.,391.),e3=float2(330.,396.8),e4=float2(325.,393.2),e5=float2(333.,376.),e6=float2(347.,347.);
  float2 a0=(a<1.?e0:a<2.?e0:a<3.?e1:a<4.?e2:a<5.?e3:e4);
  float2 a1=(a<1.?e0:a<2.?e1:a<3.?e2:a<4.?e3:a<5.?e4:e5);
  float2 a2=(a<1.?e1:a<2.?e2:a<3.?e3:a<4.?e4:a<5.?e5:e6);
  float2 a3=(a<1.?e2:a<2.?e3:a<3.?e4:a<4.?e5:e6);
  float t=frac(a);
  return a1+.5*t*(a2-a0+t*(2.*a0-5.*a1+4.*a2-a3+t*(3.*(a1-a2)+a3-a0)));
}
float3 gaze(float3 col,float2 p){
 float2 d=p-IRIS;
 if(abs(d.x)>205.||abs(d.y)>73.)return col;
 float x=clamp((p.x-GAP.x)/(GAP.y-GAP.x),0.,1.);
 float f=4.*x*(1.-x);
 float edge=lerp(GAP.z,GAP.w,x);
 float top=edge-(RIM.x+RIM.z*(x-.5))*f;
 float low=edge+(RIM.y+RIM.w*(x-.5))*f;
#ifdef AMBROSIA
 float2 border=oracleLid(p.x);top=border.x;low=border.y;
#endif
 float vis=smoothstep(-1.,1.79,min(p.y-top,low-p.y));
 if(vis<.002)return col;
 float2 delta=eye.xy;
 float2 moving=d-delta;
 float tilt=0.;
 float2 radius=RADIUS;
 float rawLen=length(float2(d.x+d.y*tilt,d.y)/radius);
 float l=length(float2(moving.x+moving.y*tilt,moving.y)/radius);
 // Sample two clean strips of the whites, well inside both eyelids. Blend their tone and capillaries through the exposed crescent.
 float2 g=float2(sin(d.y*.184)*.85,clamp(d.y*.384,-9.3,10.1));
 float2 off=float2(RADIUS.x+14.+.015*abs(d.x),0.);
 float3 whitesL=sampleArt(IRIS-off+g),whitesR=sampleArt(IRIS+off+g);
 float3 enamel=lerp(whitesL,whitesR,smoothstep(-23.,23.,d.x));
 float depth=clamp(min(p.y-top,low-p.y)/18.,0.,1.);
 enamel*=lerp(float3(.867,.771,.75),float3(1.,1.,1.),sqrt(depth));
 float3 sclera=lerp(enamel,col,smoothstep(1.043,1.27,rawLen));
  float2 pp=IRIS+moving;
 float a=clamp((pp.x-GAP.x)/(GAP.y-GAP.x),0.,1.);
 float pa=4.*a*(1.-a);
 float b1=lerp(GAP.z,GAP.w,a)-(RIM.x+RIM.z*(a-.5))*pa+1.7;
 float b2=lerp(GAP.z,GAP.w,a)+(RIM.y+RIM.w*(a-.5))*pa-2.2;
#ifdef AMBROSIA
 float2 bs=oracleLid(pp.x);
 b1=bs.x+1.88;b2=bs.y-1.78;
#endif
 pp.y=clamp(pp.y,b1+1.28,b2-2.35);
 float3 iris=sampleArt(pp);
 float3 res=lerp(iris,sclera,smoothstep(.931,1.009,l));
 res*=.76+.24*smoothstep(-2.,9.,p.y-top);
 res=lerp(col,res,smoothstep(0.,1.4,length(delta)));
 float blink=eye.z;
 float lid=lerp(top-3.,low+6.,blink);
 if(blink>.001){
  float y=lid-p.y;
  float2 fiber=p*float2(.36,.61);
  float weave=.5*(noiseAt(fiber+.57*noiseAt(fiber.yx))-.5)+.27*(noiseAt(fiber*.46)-.5);
  float stretch=.39*clamp(y,0.,65.);
  float bend=sin(stretch*.418+.036*p.x)*2.36+2.93*sin(p.x*.077+y*.167);
  // The blink follows the painted seam; only smooth leather runs over the eye.
  float2 leatherUV=float2((p.x-IRIS.x)*.04,(p.y-top-.24*blink*(low-top))*.11);
  float grain=.59*noiseAt(leatherUV*3.15)+.29*noiseAt(leatherUV*6.62)+.12*noiseAt(leatherUV*15.4);
  float slant=clamp((p.x-IRIS.x)/159.,-1.,1.);
  float press=clamp((p.y-top)/max(1.,lid-top),0.,1.);
  float valley=1.-.47*exp(-.008*sq(y-18.+.5*bend));
  float ridge=exp(-sq((y-5.62-.09*bend)/4.29));
  float3 leatherColor=LID*.934*lerp(.67,1.19,grain);
  float3 shut=leatherColor*(.738+.28*f+.076*sin(leatherUV.x*1.5))*valley;
  shut+=lerp(float3(.18,.085,.031),LID,.871)*(.43*ridge+.125*weave+.142*exp(-sq((press-.33)/.3)));
  shut+=float3(.221,.143,.094)*(.49+grain)*ridge*exp(-sq(1.61*slant+.55));
  shut*=.31+.69*smoothstep(.52,5.1,p.y-top);
  shut*=.24+.76*smoothstep(.4,4.4,y);
   res*=.60+.40*smoothstep(0.,8.,-y);
  res=lerp(res,shut,smoothstep(-.7,1.,y));
 }
 res+=GLIMMER*(.16*air.x+.29*air.z)*light*(1.-blink)*exp(-sq((moving.x+4.)/(.7*RADIUS.x))-sq((moving.y-16.)/11.));
 return lerp(col,res,vis);
}
float hash3(float3 p){p=frac(p*.1031);p+=dot(p,p.zyx+31.32);return frac((p.x+p.y)*p.z);}
float fractal(float2 q){return .58*noiseAt(q)+.27*noiseAt(q*2.25+11.)+.11*noiseAt(q*5.08-7.)+.04*noiseAt(q*10.2);}
float2 rotate(float2 p,float a){float c=cos(a),s=sin(a);return float2(c*p.x-s*p.y,s*p.x+c*p.y);}
float bell(float a,float b,float c,float t){return smoothstep(a,b,t)*(1.-smoothstep(b,c,t));}
float stripe(float x,float width){return 1.-smoothstep(.0,width,abs(x));}
static const float TAU=6.28318530718;
float3 hammered(float3 n, float2 q,float kind){
 float norm=dot(n,normalize(float3(-.43,.62,.76)));
 float grain=noiseAt(q*.66)-.5;
 float mottling=noiseAt(q*.102)-.5;
 float ripple=.5+.5*sin(world.x*.031+world.y*.025+n.x*5.+n.y*2.);
 float s=pow(max(0.,dot(normalize(float3(-.37,.62,1.46)),n)),13.);
 float engraving=pow(max(0.,dot(normalize(float3(.58,.42,1.35)),n)),26.);
 float strip=exp(-sq(2.3*sin(.0117*world.x-.009*world.y+.036*world.z+.8*n.x-.3*n.y-.1*travel)));
 float metal=.166+.51*norm+.132*ripple+.28*strip+.19*s+.075*grain+.05*mottling;
 float3 gold=lerp(ALLOY0,ALLOY1,clamp(metal,0.,1.));
 gold+=float3(.32,.39,.37)*smoothstep(.84,1.18,metal)+float3(.08,.101,.095)*ripple*s;
 gold+=float3(.34,.29,.19)*engraving+float3(.26,.153,.051)*smoothstep(.93,1.,strip)*smoothstep(.5,1.,ripple);
 if(kind<1.5)return gold;
 if(kind<2.5)return lerp(float3(.078,.036,.022),WEAVE,.22)+gold*.095;
 if(kind<3.5)return gold*float3(.66,.51,.41)+float3(.005,.009,.012);
 if(kind<4.5)return WEAVE*(.84+.5*norm+grain*.42+mottling*.20)+float3(.15,.2,.19)*strip*.27;
 if(kind<5.5){
   float m=noiseAt(q*.047+float2(noiseAt(q*.09)+.56*sin(.042*q.y),0.));
   return float3(1.,.881,.765)*(.59+.42*norm+.08*ripple+.044*grain+.065*(m-.5))+.093*s-float3(.023,.036,.049)*(1.-smoothstep(0.,.07,abs(m-.56)));
 }
 if(kind<6.5)return gold*float3(1.1,1.19,1.37);
 if(kind<7.5)return float3(.038,.023,.022)*(.92+.25*norm);
 if(kind<8.5)return float3(.78,.86,.98)*metal+.17*engraving;
 if(kind<9.5)return lerp(WEAVE,GLIMMER,clamp(.63*metal+.26*strip-.21,0.,1.))+float3(1.,.96,.91)*s;
 if(kind<10.5)return WEAVE*(.86+.21*grain+.62*norm+.11*mottling);
 return lerp(GLIMMER,float3(1.,.965,.91),.12+.47*light+.55*s);
}
#endif

#if defined(RELIC_LIGHT)
#include "InlayLight.hlsl"
#elif defined(RELIC_THEATRE)
#include "InlayTheatre.hlsl"
#elif defined(RELIC_HOUR)
#include "InlayHour.hlsl"
#elif defined(RELIC_DARK)
#include "InlayDark.hlsl"
#elif defined(RELIC_MYTH)
#include "InlayMyth.hlsl"
#elif defined(RELIC_COSMOS)
#include "InlayCosmos.hlsl"
#elif defined(RELIC_WITCH)
#include "InlayWitch.hlsl"
#endif
