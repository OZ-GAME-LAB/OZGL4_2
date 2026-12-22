// Eyelashes follow the painted perspective of the face. The upper lash rolls over a warm lower cheek.
float3 lashLine(float3 src,float2 uv,float2 a,float2 b,float side,float blink){
 float2 axis=b-a;
 float span=length(axis);
 float2 x=axis/span,y=float2(-x.y,x.x);
 float2 local=float2(dot(uv-a,x),dot(uv-a,y));
 float t=local.x/span, clipT=clamp(t,0.,1.);
 float shape=4.*clipT*(1.-clipT);
 float depth=side<0.?1.:.892;
 float lo=(10.3*shape+1.8*clipT)*depth,hi=(-5.92*shape-1.)*depth;
 float sideT=side<0.?t:1.-t;
 float mask=smoothstep(-.139,.055,t)*(1.-smoothstep(.94,1.15,t));
 mask*=smoothstep(hi-8.,hi-4.,local.y)*(1.-smoothstep(lo+1.4,lo+5.3,local.y));
 if(mask<.001)return src;
 float slide=bell(.12,.293,.698,travel);
 float flush=stream.w;
 float2 paint=uv+float2(.5,-2.16)*slide*shape;
 float3 look=lerp(src,sampleArt(paint),smoothstep(hi+1.,hi+5.,local.y)*(1.-smoothstep(lo-3.,lo,local.y)));
 if(blink<.006)return lerp(src,look,mask);
 float top=lerp(hi,lo-1.31,blink);
 float edge=top-local.y;
 float blush=clamp(.27+local.y*.015+(1.-sideT)*.027+.11*flush,0.,1.);
 float3 flesh=lerp(float3(1.,.823,.771),float3(.906,.46,.42),blush);
 flesh+=.046*float3(1.,.82,.84)*(1.-abs(shape-.61));
 flesh-=float3(.026,.098,.074)*exp(-sq((edge-2.)/4.61));
 flesh-=float3(.042,.121,.123)*exp(-sq((edge-8.1)/1.92));
 float3 c=lerp(look,flesh,smoothstep(-1.6,.61,edge));
 float f=clamp((sideT+.171)/.171,0.,1.);
 float wing=clamp((1.-sideT+.61)*.91,0.,1.);
 float z=top-1.49;
 z-=1.14*pow(max(0.,-sideT)*12.,1.83);
 float liner=abs(local.y-z);
 float ink=1.-smoothstep(1.14*wing*f,1.13+2.11*wing*f,liner);
 float flick=frac(sideT*8.0+.161);
 float lead=min(max(0.,1.-sideT*3.),1.);
 float spur=abs(flick-.51+.031*(local.y-z))*8.;
 ink=max(ink,lead*(1.-smoothstep(.21,1.26,spur))*smoothstep(z-5.,z-1.,local.y)*(1.-smoothstep(z+1.,z+2.,local.y)));
 c=lerp(c,float3(.192,.037,.068)+float3(.027,.009,.011)*shape,ink);
 return lerp(src,c,mask*smoothstep(.003,.115,blink));
}
float3 vellum(float3 n,float2 uv,float turn){
 float edge=min(min(uv.x,1.-uv.x),min(uv.y,1.-uv.y));
 float ink=fractal(float2(uv.x*11.,uv.y*4.6));
 float grain=noiseAt(uv*147.)-.5;
 float tint=clamp(.61+.41*max(0.,dot(n,normalize(float3(n.x*.45,.391,.9))))+.123*ink+.047*grain,.3,1.14);
 float3 c=float3(1.,.892,.753)*tint;
 c*=.739+.24*smoothstep(0.,.146,uv.x);
 float2 z=uv-.5;
 float key=min(abs(edge-.054),abs(edge-.077)*1.73);
 float gild=1.-smoothstep(.002,.0106,key);
 float d=length(z),angle=atan2(z.y+.0001,z.x);
 float petal=.159+.111*cos(4.*angle);
 float mark=1.-smoothstep(.002,.014,min(abs(d-.291),abs(d-petal)));
 float letters=smoothstep(.57,.91,.5+.5*cos(uv.y*74.))*smoothstep(.284,.794,fractal(uv*float2(37.,13.)));
 float alpha=max(gild*.83,max(mark*.89,letters*.47*smoothstep(.102,.21,edge)));
 c=lerp(c,c*float3(.77,.446,.268),alpha);
 c+=float3(.255,.147,.091)*alpha*light*smoothstep(.34,.88,air.x+.24);
 c=lerp(c,float3(.566,.292,.118),1.-smoothstep(.002,.012,edge));
 return c;
}

float occlusion(float kind){
if(kind>19.5&&kind<20.5)return .47;return .781;
}
float4 shadeRelief(Polished meshInfo) : SV_Target {
 pig=meshInfo.pigment; world=meshInfo.pos; normalView=meshInfo.norm;
 float kind=pig.z;
 float3 n=normalize(normalView);if(n.z<0.)n=-n;
 float2 tex=float2(pig.x,1.-pig.y)*artExtent;
 float3 col=((float3)0.);float a=1.;
 float X=abs(world.x-artExtent.x*.5);float Y=world.y;
 if(kind<.5 || (kind>11.5&&kind<12.5)){
  if(any(pig.xy<0.)||any(pig.xy>1.))discard;
  float4 src=readPlate(pig.xy);
  if(src.a<.14)discard;
  a=smoothstep(.12,.82,src.a);
  col=kind>11.5?src.rgb*float3(.58,.44,.4):speak(gaze(src.rgb,tex),tex);
  col*=.66+.34*clamp(n.z,0.,1.);
 }else if(kind<12.5){
   col=hammered(n,tex+float2(337.,900.),kind);
 }

if(kind<.5){
    if(tex.x>346.&&tex.x<509.&&tex.y>181.&&tex.y<301.){
       col=lashLine(col,tex,float2(364.,270.),float2(417.,245.),-1.,sequence.x);
       col=lashLine(col,tex,float2(455.,227.),float2(493.,202.),1.,sequence.x);
       float2 d=tex-float2(457.,286.);
       float lips=exp(-sq(d.x/26.)-sq(d.y/15.));
       if(lips>.003)col=lerp(col,sampleArt(tex+float2(0.,2.8)*stream.w*lips*smoothstep(6.,24.,abs(d.x))),stream.w*lips);
       col+=float3(.06,.009,.019)*stream.w*exp(-sq((tex.x-407.)/20.)-sq((tex.y-281.)/11.));
    }
    // Restore the few covered pixels of velvet under the travelling cord.
    if(tex.y>268.&&tex.y<482.&&tex.x>703.&&tex.x<801.&&world.z<2.){
       float l=clamp((tex.y-270.)/210.,0.,1.);
       float sx=723.6+23.4*l+49.9*pow(l,2.31);
       float mask=(1.-smoothstep(5.4,9.68,abs(tex.x-sx)))*smoothstep(268.,279.,tex.y);
       float2 np=tex+float2(11.5,1.41);
       np.x=max(sx+7.8,np.x);
       col=lerp(col,sampleArt(np),mask);
    }
  }
  if(kind>19.5&&kind<20.5)col=vellum(n,pig.xy,sequence.w);
  if(kind>20.5&&kind<21.5){
    float strand=sin(pig.y*222.+pig.x*18.);
    col=hammered(n,tex,1.)*float3(.978,.796,.645)*(.93+.111*strand)+float3(.21,.092,.017);
  }
  if(kind>21.5&&kind<22.5){
    float2 uv=pig.xy;
    float rim=smoothstep(.61,.98,abs(uv.x*2.-1.));
    float glint=pow(max(0.,dot(n,normalize(float3(-.33,.56,.91)))),3.);
    col=lerp(float3(.26,.031,.098),float3(.881,.131,.254),clamp(.417+.45*n.z+.274*glint-.24*uv.y,0.,1.));
    col=lerp(col,float3(1.,.61,.344),rim);
    col*=.67+.32*uv.y;
    col+=float3(.442,.224,.192)*glint+.052*fractal(uv*11.);
  }
  if(kind>22.5&&kind<23.5){
   float r=length((world.xy-float2(611.,387.))/float2(142.,36.));
   float o=cos(atan2(world.y-387.,world.x-611.)*33.+.21*clock.x);
   col=float3(.212,.062,.061)*(.76+.22*o+.16*noiseAt(tex*.52))*(1.-.6*smoothstep(.48,.98,r));
  }
  if(kind>23.5&&kind<24.5){
    col=float3(.658,.012,.176)*(.525+.471*n.z+.264*n.y);
    col+=float3(.969,.878,.731)*pow(max(0.,dot(n,normalize(float3(-.351,.39,.834)))),32.);
  }
  if(kind>24.5&&kind<25.5){
    // Jacquard silk. The thin edge reads differently from the wide velvet face.
    float2 uv=pig.xy;
    float selvedge=smoothstep(.40,.485,abs(uv.x-.5));
    float hilo=pow(abs(dot(n,normalize(float3(-.39,.36,.88)))),4.);
    float satin=pow(abs(dot(n,normalize(float3(.74,.51,.46)))),9.);
    float3 shade=lerp(float3(.237,.021,.071),float3(.8,.18,.29),.77*hilo+.12*uv.y);
    shade+=float3(.48,.24,.17)*satin+.021*sin(uv.y*153.);
    col=lerp(shade,float3(1.,.724,.362)*(.54+.53*hilo),selvedge);
  }
  if(kind>25.5&&kind<26.5){
    float2 uv=pig.xy;
    float strand=.48+.52*cos((uv.x+.04*sin(uv.y*9.))*91.);
    float localSheen=pow(abs(dot(n,normalize(float3(-.38,.44,.77)))),3.);
    col=lerp(float3(.495,.132,.191),float3(1.,.727,.662),localSheen*.77+.175*strand+.055);
    col+=float3(.36,.24,.22)*pow(localSheen,8.);
  }
  if(kind>26.5&&kind<27.5){
    // Folded paper with rose-gold ink ridges and a thin translucent margin.
    float2 uv=pig.xy;
    float ribs=abs(sin(uv.y*15.708-.311*uv.x));
    float edge=smoothstep(.939,.998,uv.x);
    float lineV=1.-smoothstep(.045,.143,ribs);
    float ink=max(edge,lineV*smoothstep(.13,.92,uv.x));
    float backlight=.24+.76*abs(dot(n,normalize(float3(-.42,.28,.72))));
    float3 paper=lerp(float3(1.,.883,.684),float3(.781,.137,.248),smoothstep(.32,1.26,uv.x+.2*uv.y));
    col=lerp(paper,float3(1.,.663,.231),ink)*(.478+.603*backlight)+light*ink*float3(.293,.22,.15);
  }
  if(kind>27.5&&kind<28.5){
    float e=noiseAt(tex*.199);
    col=lerp(float3(.113,.031,.061),float3(.323,.061,.078),.36+.33*n.z+.133*e);
    col+=float3(.21,.072,.065)*pow(max(0.,dot(n,normalize(float3(-.44,.45,.85)))),8.);
  }
  if(kind>28.5&&kind<29.5){
    float lambert=clamp(.51+.46*dot(n,normalize(float3(-.36,.21,.864))),.28,1.);
    float localSheen=pow(abs(dot(n,normalize(float3(.67,.4,.58)))),4.);
    float grain=noiseAt(world.xy*1.63)-.5;
    float dye=.5+.5*cos(20.776*pig.x+pig.y*1.92+.36*sin(pig.y*6.28));
    float3 plum=lerp(float3(.147,.042,.078),float3(.43,.146,.184),.353+.49*dye);
    float gilt=abs(cos(12.1*pig.x+1.84*sin(pig.y*33.51)))+.42*abs(sin(8.66*pig.x+pig.y*53.61));
    float2 loom=float2(916.+26.*cos(pig.x*7.+pig.y*7.4),1186.+41.*sin(pig.y*9.41));
    float3 fabric=sampleArt(loom)*(.48+.69*lambert);
    col=lerp(plum*lambert,fabric,.77)+float3(.193,.11,.081)*localSheen+.067*grain+.031*gilt;
  }

  if(kind>29.5&&kind<30.5){
    float2 uv=pig.xy;
    float2 edgeA=lerp(float2(88.,895.),float2(134.,899.),uv.x);
    float2 edgeB=lerp(float2(71.,964.),float2(118.,974.),uv.x);
    col=sampleArt(lerp(edgeA,edgeB,uv.y))*(.85+.35*abs(dot(n,normalize(float3(-.42,.26,.7)))));
  }

  if(kind>30.5&&kind<31.5){
    float2 uv=pig.xy;
    float margin=min(min(uv.x,1.-uv.x),min(uv.y,1.-uv.y));
    float2 p=(uv-.5)*float2(.842,1.);
    float ink=(1.-smoothstep(.005,.016,abs(margin-.073)))+.6*(1.-smoothstep(.002,.009,abs(margin-.11)));
    float2 cord=p*float2(1.,1.166);
    float r=length(cord);
    float a=atan2(cord.y,cord.x)-.031;
    float band=1.-smoothstep(.003,.015,abs(r-.192));
    float rays=pow(.5+.5*cos(a*16.),5.);
    float starMark=(1.-smoothstep(.109,.119,r-.177*rays))*(1.-smoothstep(.196,.214,r));
    float circ=1.-smoothstep(.002,.009,abs(r-.249-.018*sin(a*8.)));
    float letters=1.-smoothstep(.065,.17,abs(frac((uv.y+.008*sin(uv.x*41.))*22.)-.4));
    letters*=smoothstep(.23,.268,abs(uv.y-.5))*(1.-smoothstep(.34,.37,max(abs(uv.x-.5),abs(uv.y-.5))));
    letters*=smoothstep(.18,.44,noiseAt(floor(uv*float2(43.,71.))));
    float graphic=max(max(letters,.66*ink),max(circ,max(band,starMark)));
    float grain=noiseAt(uv*float2(154.,196.));
    float3 stock=float3(.989,.855,.647)*(.9+grain*.113);
    float curl=.722+.241*sin(uv.x*1.92)+.082*sin(uv.x*8.);
    float gloss=pow(max(0.,dot(n,normalize(float3(-.167,.16,.964)))),9.);
    float3 foil=lerp(float3(.483,.137,.066),float3(.986,.661,.223),gloss);
    col=lerp(stock,foil,clamp(graphic,.0,1.))*(curl+.099*abs(n.z));
    col+=float3(.636,.394,.09)*band*gloss;
  }

 float occ=shadow(meshInfo.clip.xy*_Frame.xy,world.z)*occlusion(kind);
 col*=pig.w*(1.-occ);

if(light>.001){
   float j=sequence.y;
   float spark=stream.z;
   if(kind<.5){
    float shine=exp(-sq((world.x-706.-.311*(Y-257.))/26.)-sq((Y-226.-249.*stream.x)/67.));
    col+=float3(.83,.391,.121)*shine*j;
    float flare=exp(-sq((abs(world.x-534.)-278.)/78.)-sq((Y-524.)/78.));
    col+=float3(.62,.207,.091)*flare*(.18+.51*sequence.w);
    float swirl=exp(-sq((Y-602.-741.*stream.y)/84.)-sq((X-393.)/46.));
    col+=float3(.487,.113,.116)*swirl*spark;
    float hair=smoothstep(.422,.841,col.r)*smoothstep(.14,.265,col.r-col.g);
    if(world.x<312.&&Y>171.&&Y<986.)col+=float3(.118,.092,.147)*hair*exp(-sq((Y-395.-330.*stream.x)/48.));
    col+=float3(.24,.056,.033)*air.z*exp(-sq((Y-1421.)/42.)-sq(X/67.));
   }
   if(kind>20.5&&kind<21.5)col+=float3(.832,.758,.493)*exp(-sq((pig.y-stream.x)/.166))*j;
 }

 return float4(saturate(col)*a,a);
}
