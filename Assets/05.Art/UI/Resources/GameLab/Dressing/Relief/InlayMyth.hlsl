float3 lithos(float3 n,float2 uv,float k){
 float stripe=sin((uv.x*14.+.25)*TAU);
 float shine=pow(max(0.,stripe),4.);
 float detail=fractal(float2(uv.x*31.,uv.y*7.)+1.83*fractal(uv*4.5));
 float epi=noiseAt(float2(uv.x*32.,uv.y*6.)+3.7*detail);
 float v=.65+.34*dot(n,normalize(float3(-.51,.315,.99)))+.038*stripe+.051*shine;
 float3 m=float3(1.,.892,.789)*(v+.104*(detail-.5)+.036*epi);
 m-=float3(.03,.044,.049)*(1.-smoothstep(.0,.052,abs(epi-.49)));
 m*=.72+.28*smoothstep(0.,.16,min(uv.y,1.-uv.y));
 float center=abs(uv.y-.5)*2.;
 m+=.031*float3(1.,.718,.427)*pow(max(0.,n.z),6.);
 return m;
}
float3 droplet(float3 n,float2 uv,float mode){
 float fresnel=pow(saturate(1.-abs(n.z)),2.1);
 float a=smoothstep(-.86,.29,n.y);
 float peak=pow(max(.0,dot(n,normalize(float3(-.4,.45,.72)))),27.);
 float b=pow(max(.0,dot(n,normalize(float3(.49,-.33,.71)))),19.);
 float wave=.5+.5*sin(13.*uv.y+3.*n.z+2.*sin(uv.x*6.+clock.x*1.7));
 float3 c=lerp(float3(.73,.414,.138),float3(.99,.82,.593),a);
 c+=.064*float3(.98,1.,1.)*(.67-.46*wave);
 c+=float3(.113,.208,.307)*fresnel+float3(.87,.88,.95)*(peak+.58*b);
 if(mode>0.)c=lerp(c,float3(.91,.97,1.)*(.84+.18*wave)+((float3).46)*peak,.35);
 float cool=pow(max(0.,dot(n,normalize(float3(.52,.48,.66)))),23.);
  float edge=pow(saturate(1.-abs(n.z)),1.86);
  float height=smoothstep(.12,.86,uv.y);
  float deep=.5+.5*cos(16.*uv.y+6.*n.x+sin(23.*uv.y+n.y*2.14+clock.x*2.77)*1.24);
  float mirror=pow(max(dot(n,normalize(float3(.14,-.79,.63))),0.),15.);
  float3 aurum=lerp(float3(.468,.138,.036),float3(1.,.818,.309),.26+.51*deep+.22*height);
  float3 sea=lerp(float3(.016,.207,.197),float3(.113,.831,.747),.48*deep+.48*height);
  float wake=smoothstep(.57,.943,travel);
  float3 prism=lerp(aurum,sea,.19+.75*wake);
  float3 ink=lerp(prism,float3(.957,.748,.432),edge);
  float filament=pow(max(0.,1.-abs(n.x-.112*sin(uv.y*11.+clock.x*2.76))),4.)*smoothstep(.19,.55,uv.y);
  ink+=float3(.64,.438,.111)*filament+.417*pow(deep,8.)*float3(.231,.59,.48);
  ink+=float3(.99,.961,.99)*(.93*peak+.651*b+.33*mirror+.22*cool);
  ink+=float3(.796,.696,.408)*light*(.194*height+.37*edge+.131*wave);
  if(mode<.5)return ink;
 return c+.107*cool+.07*light*float3(.77,.88,1.)*(1.-fresnel)*(.64+.36*wave)+light*stream.y*.26;
}

float occlusion(float kind){
return .82;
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

if(kind>19.5&&kind<20.5)col=lithos(n,pig.xy,kind);
 if(kind>20.5&&kind<22.5)col=droplet(n,pig.xy,kind>21.5?1.:0.);
 if(kind>22.5&&kind<23.5){
  col=hammered(n,tex,1.);
  float dy=stream.x-world.y;
  float twinkle=.6+.4*sin(world.y*.089+5.*clock.x);
  col+=light*float3(.65,.68,.493)*(.28+.56*twinkle)*smoothstep(-42.,42.,dy);
  col+=light*float3(.9,.86,.8)*exp(-sq(dy/58.));
 }
 if(kind>23.5&&kind<24.5){
  col=sampleArt(tex);float r=length(pig.xy*2.-1.);col+=float3(.04,.03,.02)*r;
 }
 if(kind>24.5&&kind<25.5){
  float2 uv=pig.xy;
  float tv=abs(uv.x*2.-1.);
  float shade=.52+.37*max(.02,dot(n,normalize(float3(-.25,.61,.91))))+.054*(fractal(tex*.13)-.35);
  shade+=.15*exp(-sq((uv.x-.38)/.21));
  shade-=.12*pow(tv,3.)+.081*exp(-sq((uv.y-.085)/.093));
  float2 stone=uv*float2(6.1,9.1);
  float cloud=fractal(stone*.634+2.6*fractal(stone*.72));
  float vein=sin(uv.y*24.+uv.x*11.+cloud*23.3);
  shade+=.134*(cloud-.49)+.085*(fractal(stone*3.)-.446);
  shade-=.033*smoothstep(.67,.996,vein)*smoothstep(.38,.74,cloud);
  shade-=.104*exp(-sq((uv.x-.72-.061*sin(uv.y*6.))/.076))*(1.-uv.y);
  shade-=.206*exp(-sq((uv.y-.975)/.138));
  col=float3(1.,.904,.794)*shade+float3(.046,.018,.003);
  col+=float3(.126,.11,.107)*exp(-sq((uv.x-.315+.14*uv.y)/.052))*(.41+.42*cloud);
 }
 if(kind>25.5&&kind<26.5){
   float2 uv=pig.xy;
   float halfLeaf=abs(uv.x-.5);
   float vein=pow(.5+.5*sin(43.*(uv.y-.249*halfLeaf)),3.);
   float sun=clamp(.27+.71*dot(n,normalize(float3(-.45,.38,.92))),0.,1.);
   float edge=1.-smoothstep(.0,.08,min(uv.x,1.-uv.x));
   float spec=pow(max(0.,dot(n,normalize(float3(.13,.35,.93)))),11.);
   float backing=.7+.24*sin(4.*uv.y)+.16*vein;
   float3 leaf=lerp(float3(.422,.183,.026),float3(1.,.794,.333),sun);
   col=leaf*backing+float3(.42,.398,.33)*spec+float3(.27,.219,.154)*edge;
   col+=light*float3(.163,.062,.029)*pow(.52+.48*cos(world.x*.032-3.79*clock.x),3.);
 }
 if(kind>26.5&&kind<27.5){
   float2 uv=pig.xy;
   float fold=.68+.24*cos(uv.x*23.+uv.y*2.);
   float thread=.92+.073*noiseAt(uv*float2(173.,229.));
   float face=abs(dot(n,normalize(float3(.47,.38,.87))));
   float rim=1.-smoothstep(.0,.034,min(uv.x,1.-uv.x));
   float key=pow(max(0.,dot(n,normalize(float3(-.46,.51,.96)))),8.);
   float wave=.31+.54*pow(face,4.)+.31*key;
   float3 velvet=float3(.723,.035,.166)*fold*wave*thread+float3(.123,.012,.02)*key;
   float silk=sin(7.1*uv.y-17.1*uv.x-1.25*clock.x);
   velvet+=float3(.136,.029,.018)*pow(max(silk,0.),3.)*face;
   float edge=min(uv.x,1.-uv.x);
   float gilt=1.-smoothstep(.016,.035,abs(edge-.112));
   float reed=1.-smoothstep(.008,.017,abs(edge-.18));
   float band=frac(uv.y*15.);
   float2 gate=abs(float2((edge-.104)*4.6,band-.5));
   float keyline=1.-smoothstep(.031,.084,abs(max(gate.x,gate.y)-.195));
   float groove=(1.-smoothstep(.054,.127,gate.y))*step(.105,edge)*step(edge,.204);
   float filigree=max(gilt*.54,max(reed,max(groove,keyline)));
   float castTrim=rim+.81*filigree*smoothstep(.13,.28,uv.y)*(1.-smoothstep(.78,.99,uv.y));
   col=lerp(velvet,float3(.87,.57,.218)*(.54+.46*wave),min(1.,castTrim));
 }
 if(kind>27.5&&kind<28.5){
   float2 uv=pig.xy;
   float refraction=.5+.5*sin(uv.x*18.7+cos(uv.y*17.+clock.x*5.71)*1.79);
   float wave=frac(uv.y*.91-.624*clock.x);
   float bead=exp(-sq((wave-.577)/.181));
   float fresnel=pow(saturate(1.-abs(n.z)),2.1);
   float highlight=pow(abs(dot(n,normalize(float3(-.41,.47,.67)))),8.);
   col=lerp(float3(.741,.399,.109),float3(.954,.876,.683),fresnel*.42+refraction*.317);
   col+=float3(.67,.753,.896)*(highlight*.83+bead*.47*light);
   col+=.071*fractal(uv*9.4+clock.x)+float3(.178,.14,.137)*air.z*light;
 }
 if(kind>28.5&&kind<29.5){
   float2 uv=pig.xy;
   float crease=frac((uv.x+.161*uv.y)*24.);
   float groove=1.-smoothstep(.002,.068,min(crease,1.-crease));
   float spec=pow(abs(dot(n,normalize(float3(-.38,.56,.84)))),6.);
   float tone=.91+.09*cos(uv.y*31.4)+.061*noiseAt(uv*114.);
   col=float3(1.,.874,.728)*(.73+.17*n.z+.096*spec)*tone+float3(.09,.06,.032)*groove;
 }

 if(kind>29.5&&kind<30.5){
    float2 uv=pig.xy;
    float strip=abs(uv.y-.5);
    float edge=smoothstep(.31,.417,strip);
    float keel=pow(.51+.49*cos(uv.y*37.),3.);
    float shine=pow(max(dot(n,normalize(float3(-.31,.34,.89))),0.),6.);
    float patina=noiseAt(uv*float2(448.,33.));
    float modulate=.49+.41*max(0.,n.z)+.081*keel+.09*patina;
    float3 enamel=float3(.565,.034,.119)*(.64+.41*keel+.2*patina)+float3(.41,.16,.132)*shine;
    float3 casting=float3(.946,.631,.232)*(.79+.24*keel)+float3(.42,.386,.285)*shine;
    float2 grid=float2(uv.x*24.,uv.y*2.-1.);
    float2 flower=float2(frac(grid.x)-.47,abs(grid.y)-.322-.42*(frac(grid.x)-.47));
    float shoot=1.-smoothstep(.68,.97,length(flower*float2(2.51,4.24)));
    float stem=1.-smoothstep(.012,.156,abs(grid.y));
    col=modulate*lerp(enamel,casting,max(edge,max(stem,shoot)));
    col+=float3(.35,.24,.114)*light*exp(-sq((world.y-stream.x)/60.))*shine;
 }
 if(kind>30.5&&kind<31.5){
    float2 uv=pig.xy;
    float cut=pow(.5+.5*cos(12.*atan2(n.y,n.x)),3.);
    float face=max(0.,dot(n,normalize(float3(-.41,.38,.861))));
    float localSheen=pow(face,19.);
    float rim=1.-smoothstep(.16,.77,n.z);
    float3 lake=lerp(float3(.012,.184,.135),float3(.018,.768,.74),.28+.41*max(0.,n.z)+.21*cut+.13*sin(14.*uv.y+2.*clock.x)*light);
    col=lerp(lake,float3(.122,.688,.671),rim*.64)+float3(.866,.981,.855)*localSheen;
    col+=light*(.04+.044*sin(clock.x*2.-world.y*.006))*float3(.29,.89,.93);
 }
 if(kind>31.5&&kind<32.5){
    float2 uv=pig.xy;
    float flick=.6+.3*pow(max(dot(n,normalize(float3(-.52,.44,.835))),0.),3.);
    float vein=noiseAt(9.*uv+2.17*fractal(uv*4.));
    col=float3(.29,.036,.06)*(.89+.43*vein)*flick;
 }
 if(kind>32.5&&kind<34.5){
    float2 uv=pig.xy;
    float blade=abs(uv.x*2.-1.);
    float flank=smoothstep(.042,.526,blade);
    float groove=sin(TAU*(uv.y*5.-.87*blade))*.5+.5;
    float ridge=pow(groove,12.)*flank;
    float glow=.64+.36*sin(4.11*clock.x+5.12*uv.y+world.x*.043);
    float sampleBeam=pow(max(dot(n,normalize(float3(-.21,.385,.883))),0.),6.);
    float white=pow(max(0.,dot(n,normalize(float3(.38,.61,.837)))),21.);
    float3 goldEdge=hammered(n,tex,1.);
    float3 alabaster=lerp(float3(.835,.463,.186),float3(.997,.906,.725),.33+.464*sampleBeam+.2*uv.y);
    float3 emerald=lerp(float3(.004,.109,.109),float3(.024,.616,.529),.256+.35*sampleBeam+.258*groove);
    col=lerp((kind<33.5?alabaster:emerald),goldEdge,smoothstep(.6,.99,blade));
    col+=float3(.514,.351,.144)*ridge+float3(.59,.441,.311)*white;
    col+=float3(.47,.27,.058)*light*(glow*sampleBeam+.44*stream.y);
 }
 if(kind>34.5&&kind<36.5){
    float2 uv=pig.xy;
    float pearl=pow(saturate(1.-abs(n.z)),1.37);
    float caustic=.5+.5*sin(9.*uv.y+7.*uv.x+2.44*noiseAt(15.*uv)+clock.x*5.);
    float3 aqua=lerp(float3(.051,.513,.517),float3(.71,.972,.918),.42+.57*pearl);
    float3 nectar=lerp(float3(.644,.314,.031),float3(1.,.99,.729),.15+.47*caustic+.38*pearl);
    col=lerp(aqua,nectar,.845-.81*uv.y+.135*caustic)+.074*stream.y*light;
    col+=float3(.63,.54,.35)*pow(caustic,8.)*.426;
 }

 float occ=shadow(meshInfo.clip.xy*_Frame.xy,world.z)*occlusion(kind);
 col*=pig.w*(1.-occ);

 if(light>.001){
   // A small reflection in the inlaid stones carries the fall from the rim to the foot.
   float wave=fmod(clock.x+10.8,10.8);
   float local=smoothstep(.71,.947,travel)*bell(5.82,6.33,7.43,wave);
   float jet=bell(.644,.803,.996,travel);
   float living=exp(-sq((X-414.)/93.)-sq((Y-1261.)/94.));
   col+=float3(.424,.578,.493)*living*(.082+.38*local+.34*jet);
   float belt=exp(-sq((Y-1443.)/44.));
   float glint=exp(-sq((X-447.*(1.-smoothstep(6.12,7.84,wave)))/63.));
   col+=float3(1.,.746,.382)*belt*glint*smoothstep(.802,1.,travel)*bell(6.1,6.59,7.84,wave)*.454;
 }
if(light>.001){
   float day=sequence.w;
   float hit=stream.y;
   float ripple=.74+.26*sin(3.04*clock.x+Y*.16);
   float drop=(kind>20.5&&kind<22.5?.13:1.)*exp(-sq(X/129.)-sq((Y-sequence.x)/127.));
   float engraving=exp(-sq((Y-stream.x)/94.)-sq((X-404.)/114.));
   float calm=exp(-sq((Y-115.)/227.)-sq(X/260.));
   float gold=smoothstep(.43,.82,col.r)*smoothstep(.05,.4,col.r-col.b);
   col+=float3(1.,.685,.257)*(.118*drop+.132*hit*calm+(.135+.4*gold)*engraving+.08*calm*day);
   float water=exp(-sq((Y-1396.)/86.)-sq(X/136.));
   col+=float3(1.,.78,.408)*water*(.086*day*ripple+.189*air.z);
   float seam=exp(-sq((X-390.*smoothstep(.382,.579,travel))/57.)-sq((Y-256.-.31*X)/91.));
   col+=float3(.56,.386,.115)*seam*gold*stream.w;
   if(kind<.5&&X>380.&&Y>532.&&Y<1235.)col+=float3(.25,.204,.127)*gold*day*ripple;
 } // Rolled highlights on reflected water, with a separate blue-green depth to the skirts.
 if(kind>34.5&&kind<36.5){
   col*=float3(.69,.711,.751);
   col+=float3(.067,.153,.183)*smoothstep(.46,.98,pig.y);
 }
 if((Y<=234.&&X<213.)||(Y>1188.&&X<498.)||kind>32.5){
    float3 excess=max(col-.761,((float3).0));
    col=(col-excess)+.267*(1.-exp(-excess/.267));
 }


 return float4(saturate(col)*a,a);
}
