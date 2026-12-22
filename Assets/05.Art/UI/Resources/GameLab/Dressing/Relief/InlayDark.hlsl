float3 ore(float2 p,float3 n){
 float2 u=p-float2(517.,140.);
 float2 colorAt=p; if(u.x>10.&&u.y>-80.&&u.y<30.)colorAt.x=517.-u.x;float3 c=sampleArt(colorAt);
 float offset=sin(.89*clock.x)*.45+sequence.y*2.;
 float noise=fractal(u*.04+float2(-offset,clock.x*.27));
 float mist=.5+.5*cos(noise*9.-clock.x*1.3+.029*(u.y+u.x));
 float vein=abs(noise-.488-.13*cos(.067*u.y+.058*u.x+1.89*clock.x));
 float3 cold=float3(.38,.062,.58);
 float flash=exp(-sq((u.y-128.+260.*sequence.z+7.*sin(u.x*.075))*.029));
 float lens=smoothstep(0.,.25,c.r+.16)*smoothstep(.1,.8,1.-abs(u.x)/49.);
 c=lerp(c,c*float3(.47,.37,.67)+cold*.53*mist*noise,light*lens*(.48+.5*sin(u.x*.077+noise*8.)));
 c+=light*lens*(.047+.39*flash+.34*air.z)*(.24+.86*mist)*GLIMMER;
 c+=light*lens*exp(-115.*vein)*float3(.57,.237,.72)*(.33+flash+.64*air.z);
 c*=.7+.46*abs(dot(n,normalize(float3(.51,.33,.7))));
 float bevel=pow(max(0.,dot(n,normalize(float3(.35*cos(offset+.42),.37,.83)))),12.);
 return c+(.074+.31*air.z*light)*bevel*float3(.69,.42,.83);
}

float occlusion(float kind){
return kind>18.?.26:.87;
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

if(kind>19.5 && kind<20.5){col=ore(tex,n);}
 if(kind>20.5 && kind<21.5){
  float f=.31+.52*max(.0,dot(n,normalize(float3(.44,.63,.75))));
  col=lerp(float3(.045,.004,.068),float3(.49,.05,.62),f*f)+light*float3(.4,.166,.6)*air.z;
  col+=float3(.28,.14,.31)*pow(max(.0,n.z),51.);
 }
 if(kind>21.5&&kind<22.5){
  float2 p=pig.xy-((float2).5);
  float t=.22+.78*abs(dot(n,normalize(float3(-.47,.22,.74))));col=lerp(float3(.045,.008,.046),float3(.306,.028,.155),pow(t,2.8));col+=.018*noiseAt(125.*pig.xy);
  col+=float3(.061,.063,.059)*noiseAt(float2(90.,650.)*pig.xy);
 }
 if(kind>22.5&&kind<23.5){
  col=sampleArt(tex);
  col+=light*sequence.x*GLIMMER*.235*smoothstep(.22,.56,col.r);
 }
 if(kind>23.5&&kind<24.5){
  col=sampleArt(tex)*(.63+.37*abs(n.z));
  col+=.04*noiseAt(float2(tex.x,tex.y)*.62);
 }
 if(kind>24.5 && kind<25.5){
    // Flint facets, oil-dark enamel. A hairline of light follows the hinge.
    float2 d=pig.xy;
    float spine=exp(-sq((d.x-.47)*27.));
    float grain=noiseAt(d*float2(187.,23.));
    float gleam=pow(abs(dot(n,normalize(float3(.69,-.11,.857)))),9.);
    float edge=smoothstep(.41,.485,abs(d.x-.5));
    float3 steel=lerp(float3(.04,.023,.059),float3(.157,.111,.164),abs(n.z));
    steel+=.059*grain+float3(.25,.187,.204)*gleam+float3(.137,.12,.15)*spine;
    float ribs=1.-smoothstep(.04,.187,abs(sin((d.y-abs(d.x-.49)*.22)*28.13)));
    col=lerp(steel*.91,float3(.521,.372,.312)+.338*gleam,edge)+.047*ribs;
    col+=light*float3(.31,.15,.443)*exp(-sq((d.y-1.02+.17*sin(clock.x*1.31))/ .231))*(.33+.52*air.z);
 }
 if(kind>25.5&&kind<26.5){
   // Violet glass, leaded at the centre and darker toward the frame.
   float2 uv=pig.xy;
   float mica=fractal(uv*float2(11.,18.)+1.77*fractal(uv*2.));
   float soot=fractal(uv*float2(2.,7.)+float2(.26*sin(.6*clock.x),.61*clock.x));
   float night=exp(-sq((uv.x-.5)*2.65)-sq((uv.y-.591)*1.77));
   float iris=.365+.44*abs(dot(n,normalize(float3(.41,.36,.89))));
   float glint=1.-smoothstep(.003,.049,abs(mica-.67));
   float rays=.268+.49*pow(1.-abs(cos(uv.y*17.32+uv.x*11.7+.88*soot)),3.);
   col=lerp(float3(.054,.028,.054),float3(.24,.071,.311),(.4+.53*iris)*night*(mica+.3))+.07*float3(.79,.41,.54)*rays;
   col+=float3(.248,.124,.397)*light*night*(glint*.28+.874*soot*soot+rays*.36);
   col+=float3(.288,.087,.388)*night*air.z*light+.084*pow(iris,6.);
 }
 if(kind>26.5&&kind<27.5){
   float2 uv=pig.xy;
   float shade=.387+.58*pow(abs(dot(n,normalize(float3(-.67,.16,.84)))),4.);
   float glint=.13*pow(abs(dot(n,normalize(float3(.51,.36,.78)))),12.);
   float dye=.58+.29*cos(uv.x*22.81+uv.y*3.4)+.27*cos(uv.x*44.-uv.y*2.08);
   float3 cloth=lerp(float3(.057,.022,.06),float3(.347,.035,.158),dye);
   float selvage=smoothstep(.44,.494,abs(uv.x-.5));
   float velvet=fractal(uv*float2(41.,69.));
   col=lerp(cloth*(.74*shade+.33*velvet),float3(.45,.257,.241)*shade,.87*selvage)+glint*float3(.98,.527,.776);
   col+=float3(.097,.035,.161)*light*air.z*dye;
 }
 if(kind>27.5&&kind<28.5){
   float2 uv=pig.xy;
   float key=pow(abs(dot(n,normalize(float3(.543,.35,.43)))),5.);
   float rim=pow(saturate(1.-abs(n.z)),2.12);
   float vane=.43+.57*sin(uv.y*111.+14.*abs(uv.x-.5));
   col=float3(.061,.039,.107)+float3(.157,.114,.189)*key+vane*.026+float3(.511,.369,.726)*rim;
   float tip=smoothstep(.694,.997,uv.y);
   col+=light*float3(.36,.23,.493)*(.25+.68*tip)*(.28+rim*.7+air.z);
 }

 if(kind>28.5&&kind<29.5){
   float3 eyeDir=normalize(float3(.08,.04,1.));
   float3 halfLight=normalize(float3(-.45,.617,.703));
   float lambert=abs(dot(n,halfLight));
   float spark=pow(lambert,23.);
   float2 p=(world.xy-float2(517.,1453.))/float2(40.,54.);
   float facet=abs(n.x+.73*n.y);
   float vein=fractal(rotate(p*3.7,.094*clock.x)+n.xy*2.45);
   float c=.37+.39*vein+.18*sin(6.*facet+4.*vein+1.22*clock.x);
   float root=.5+.5*cos(1.63*clock.x);
   float3 mauve=lerp(float3(.073,.006,.113),float3(.417,.071,.634),c*c+.169*root);
   float3 fire=float3(.134,.022,.219)*(1.-smoothstep(.16,.83,length(p*float2(1.1,1.))))*(.731+root);
   float caustic=exp(-sq((p.y+p.x*.32+cos(.71*clock.x)*.445)*8.3));
   col=mauve*(.62+.37*lambert)+float3(.649,.431,.689)*spark+.133*float3(.421,.369,.714)*vein;
   float2 grainP=float2(516.,141.)+float2(24.,68.)*p+n.xy*7.;
   float3 core=sampleArt(grainP);
   float streak=abs(vein-.5+.124*sin(4.12*p.x+3.*p.y+.63*clock.x));
   col=lerp(col,core*.754+.113*col,.425+.31*abs(n.x));
   col+=float3(.47,.265,.55)*exp(-streak*76.)*light*(.38+.61*caustic);
   col+=light*(fire+.19*caustic*float3(.677,.417,.589)+float3(.117,.053,.24)*air.z);
 }

 float occ=shadow(meshInfo.clip.xy*_Frame.xy,world.z)*occlusion(kind);
 col*=pig.w*(1.-occ);

if(kind<.5 && abs(tex.x-517.)<17. && tex.y>=230.&&tex.y<=280.){
  float d=tex.y-249.;
  if(tex.y<247.)discard;
  float3 a=sampleArt(float2(517.+(1.)*(18.+.14*abs(tex.x-517.)),tex.y+1.65));
  col=lerp(a,col,smoothstep(10.,17.,abs(tex.x-517.)));
 }
 if((kind<.5 || kind>11.5&&kind<12.5) && tex.y<305. && tex.y>265.&& X>136.&&X<218.&&tex.y<253.+(X-107.)*.322)discard;
 if(light>.01){
  float pulse0=.54+.29*sin(.96*clock.x)+.15*sin(1.43*clock.x);
  float plume=exp(-sq((Y-129.)/203.)-sq(X/178.));
  float travelRay=exp(-sq((Y-1474.+1300.*smoothstep(.05,.709,travel)+42.*sin((world.x+world.y)*.021))/88.));
  float hi=smoothstep(.2,.72,col.r+.14*col.b);
  if(kind<19.)col+=plume*GLIMMER*(.073+.105*pulse0+.39*air.z)*(.39+.89*hi);
  col+=travelRay*float3(.44,.203,.86)*air.x*(.13+.77*hi)*smoothstep(297.,470.,X);
  float bottom=exp(-sq(X/42.)-sq((Y-1457.)/57.));col+=bottom*sequence.x*float3(.34,.115,.53);
  float u=(Y-251.)*.018;
  float ripple=fractal(float2((X-.45*Y)*.016,clock.x*.33-2.*u));
  float penumbra=exp(-sq((Y-247.-207.*smoothstep(1.093,1.691,clock.y)+77.*ripple)/58.)-sq((X-90.*u)/(128.+98.*ripple)))*step(.2,clock.z);
  col=lerp(col,col*float3(.28,.158,.48)+float3(.036,.0,.067)*ripple,penumbra*bell(1.038,1.39,1.789,clock.y));
  col+=float3(.15,.04,.26)*exp(-sq((Y-347.)/43.)-sq(X/45.))*air.z;
 }

 return float4(saturate(col)*a,a);
}
