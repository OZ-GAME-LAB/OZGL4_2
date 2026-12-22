// Three arms at separate densities and speeds. The dust lanes never cross the face.
float starsIn(float2 uv,float scale,float bias){
 float2 q=uv*scale;
 float2 id=floor(q),cell=frac(q)-.5;
 float key=hash3(float3(id,12.17)),drip=hash3(float3(id,80.45));
 cell-=float2(hash3(float3(id,43.)),hash3(float3(id,67.)))*.6-.3;
 float d=length(cell);
 float flicker=lerp(.88,.475+.475*sin(2.3*clock.x+drip*46.),light);
 return (1.-smoothstep(.001,.1+.13*key,d))*smoothstep(bias,1.,key)*(.41+.72*flicker);
}
float3 starfield(float2 uv,float radio){
 float r=length(uv);
 float2 p=rotate(uv,sequence.y);
 float a=atan2(p.y+.00001,p.x);
 float2 twist=rotate(p,4.91*sqrt(r+.007));
 float rolling=fractal(twist*float2(9.,22.)+1.5*fractal(p*3.1));
 float grain=fractal(twist*float2(79.,43.));
 float dust=fractal(p*68.+2.27*rolling);
 float braid=cos(a*3.+14.73*sqrt(r+.007)+rolling*1.78);
 float wake=cos(5.*a+22.41*sqrt(r+.007)+.96*grain);
 float spiral=.5+.5*braid;
 float broad=pow(spiral,3.);
 float lane=.38+.66*broad+.16*wake;
 float fat=.68*rolling+.27*grain+.34*dust-.239;
 float glow=lane*fat*(1.-smoothstep(.42,1.17,r));
 float3 hue=lerp(float3(.35,.361,.91),float3(.66,.804,1.),smoothstep(.38,.782,dust));
 hue=lerp(hue,float3(.93,.51,.83),smoothstep(.636,.84,rolling));
 float3 cold=float3(.026,.029,.091)+(.313+.37*rolling+glow)*hue*(.14+glow*1.37);
 cold*=1.-.55*pow(.5-.5*braid,5.);
 float cluster=.86*starsIn(p,31.,.74)+.9*starsIn(twist,61.,.66)+1.*starsIn(p,106.,.46);
 float ignition=exp(-sq(r/.324));
 float3 amber=lerp(float3(.51,.228,.332),float3(1.,.642,.308),smoothstep(-.1,.83,glow+.54*grain));
 float3 sky=cold+amber*ignition*(.49+glow*1.2)+float3(1.4,1.16,1.09)*exp(-sq(r/.113));
 sky+=float3(1.,.915,.78)*exp(-sq((r-.112-.017*rolling)/.013))*.55;
 sky+=lerp(float3(1.,.979,.92),float3(.616,.763,1.),dust)*cluster*(.29+glow*1.76);
 sky+=float3(.594,.296,.17)*light*stream.w*exp(-sq((r-stream.z)/.084));
 return sky*radio*float3(1.,.956,.901);
}
// Continuous latitudes without a pole seam.
float worldNoise(float3 p){
  float3 i=floor(p),z=frac(p);
  z=z*z*(3.-2.*z);
  float3 stepX=float3(1.,0.,0.),stepY=float3(0.,1.,0.),stepZ=float3(0.,0.,1.);
  float2 low=lerp(float2(hash3(i),hash3(i+stepZ)),float2(hash3(i+stepX),hash3(i+stepZ+stepX)),z.x);
  i+=stepY;
  float2 high=lerp(float2(hash3(i),hash3(i+stepZ)),float2(hash3(i+stepX),hash3(i+stepX+stepZ)),z.x);
  float2 f=lerp(low,high,z.y);
  return lerp(f.x,f.y,z.z);
}
float cloudband(float3 p){
   return .57*worldNoise(p)+.29*worldNoise(p.yzx*2.004+1.13)+.14*worldNoise(p.zxy*4.11+6.);
}
// A single sun lights every globe; turbulence is attached to the sphere, not the camera.
float3 globe(float3 n,float2 uv,float kind){
 float3 L=normalize(float3(-.735,.554,.475));
 float lit=clamp(dot(n,L),0.,1.);
 float2 lon=float2(cos(TAU*uv.x),sin(TAU*uv.x))*sin(uv.y*TAU*.5);
 float2 map=lon*float2(5.,4.)+float2(uv.y*2.5,uv.y*7.);
 float detail=fractal(map*3.);
 float winds=fractal(float2(1.53*map.x+map.y*.44,uv.y*45.+.54*detail));
 float v=fractal(map+2.*detail),u=fractal(map*17.);
 float veins=fractal(map*8.+v*.87),rock=.15*detail+.25*veins+.59*v;
 float spec=pow(max(.0,dot(n,normalize(float3(-.6,.407,.725)))),24.);
 float3 atmosphere=float3(.61,.794,1.);
 float3 albedo;
 if(kind<22.5){
   float saturn=fractal(float2(uv.y*29.+.422*detail,map.x*.61));
   float eddy=clamp(.28*saturn+.182*sin(uv.y*38.51+1.19*saturn)+winds*.79,0.,1.);
   albedo=lerp(float3(.39,.189,.071),float3(.98,.698,.397),smoothstep(.095,.61,eddy));
   albedo=lerp(albedo,float3(1.,.968,.914),smoothstep(.419,.94,eddy));
   albedo+=float3(.207,.227,.235)*smoothstep(.69,.9,winds)+.106*(u-.4);
   atmosphere=float3(1.,.764,.494);
 }else if(kind<23.5){
   float3 waves=float3(lon.x,lon.y,cos(uv.y*TAU*.5));
   float3 vortex=waves*float3(2.2,3.1,4.11);
   float whorl=cloudband(vortex+3.15);
   float island=cloudband(vortex*1.83+2.*whorl);
   float delta=cloudband(waves*float3(5.1,5.1,9.8)+whorl*3.77);
   float plume=cloudband(waves*float3(9.1,10.7,19.0)+3.02*delta);
   float storm=smoothstep(.559,.795,.723*plume+.391*delta);
   float shore=1.-smoothstep(.003,.023,abs(.503*whorl+.552*island-.59));
   float3 north=lerp(float3(.042,.109,.17),float3(.082,.456,.527),smoothstep(.401,.673,.64*whorl+.42*island));
   north+=float3(.073,.143,.156)*shore;
   north=lerp(north,float3(.48,.619,.541),smoothstep(.61,.732,.41*whorl+.681*island)*.58);
   albedo=lerp(north,float3(.952,.978,1.),storm*.961);
   albedo+=.171*(worldNoise(waves*81.)-.42);
   atmosphere=float3(.59,.801,1.);
 }else if(kind<24.5){
   albedo=lerp(float3(.155,.012,.049),float3(.92,.321,.11),smoothstep(.2,.7,rock))+.165*veins;
   atmosphere=float3(1.,.59,.34);
 }else{
   albedo=lerp(float3(.28,.264,.296),float3(.972,.909,.857),smoothstep(.22,.693,rock))+.24*(u-.49);
   float crater=smoothstep(.53,.75,fractal(map*.86))*smoothstep(.372,.62,detail);
   albedo*=1.-.32*crater;
 }
 float rim=pow(saturate(1.-abs(n.z)),2.88);
 float3 terminator=float3(.036,.026,.069)+albedo*float3(.116,.085,.146);
 float3 sun=albedo*(.293+.969*sqrt(max(0.,lit)))+.061*spec;
 float3 c=lerp(terminator,sun,smoothstep(-.29,.26,dot(L,n)));
 c+=atmosphere*(rim*(.19+.83*sqrt(max(0.,lit)))+.179*spec)+float3(.025,.023,.05)*rim;
 return c+light*rim*atmosphere*(.13+.32*air.z);
}

float occlusion(float kind){
if(kind>19.5&&kind<20.5)return .14;
 if(kind>21.5&&kind<27.5)return .48;
 return .88;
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

if(kind>19.5&&kind<20.5){
   float2 uv=pig.xy*2.-1.;
   float r=length(uv),dust=fractal(uv*15.);
   if(r>lerp(.811,1.08,dust))discard;
   col=starfield(uv,1.);
   a=1.-smoothstep(.721,.926,r-(dust-.56)*.21);
   if(a<.047)discard;
 }
 if(kind>20.5&&kind<21.5){
   float u=pig.y,grain=sin(u*71.)*.158+sin(u*17.91)*.15+.06*sin(u*139.3);
   float side=cos(pig.x*TAU-.75);
   float shadow=1.-.81*smoothstep(.07,.51,side)*(1.-smoothstep(.58,.94,side))*smoothstep(.52,.68,pig.x);
   col=(lerp(float3(.44,.307,.224),float3(.93,.837,.684),.69+.34*grain+.23*cos(u*17.))*shadow+
   float3(.2,.22,.34)*pow(.5+.5*cos(u*44.),2.))*float3(1.,.962,.935);
   col*=.78+.18*side+grain*.58;
 }
 if(kind>21.5&&kind<25.5)col=globe(n,pig.xy,kind);
 if(kind>25.5&&kind<26.5){
    float2 p=float2(world.x-511.,world.y-1417.);
    float2 q=p-float2(sequence.x,.85);
    float r=length(p),ecl=length(q),theta=atan2(q.y,q.x);
    float tt=clock.x;
    float2 mapUV=rotate(q,.041*tt);
    float density=fractal(mapUV*.126+.789*noiseAt(mapUV*.26+3.));
    float ridge=fractal(rotate(q,.071*tt)*.314);
    float maria=smoothstep(.31,.68,density+.148*ridge);
    float haze=smoothstep(.41,.97,ecl/42.6);
    float rim=exp(-sq((ecl-42.)/3.4));
    float corona=exp(-sq((ecl-42.1)/7.3));
    float angle=theta*7.-tt*.37;
    float grain=.65+.21*cos(theta*16.+.8*sin(angle))+.09*cos(theta*23.-tt);
    float rays=sequence.z*.84+.27*(1.-smoothstep(1.,17.,abs(sequence.x)));
    float glint=pow(max(cos(theta+.6-.52*tt),0.),37.);
    float3 lunar=lerp(float3(.031,.038,.086),float3(.213,.222,.341),maria);
    lunar*=(.63+.495*density+.26*ridge)*(.45+.55*max(0.,-q.y*.029))+.071;
    lunar+=float3(.137,.229,.316)*haze*grain*grain;
    float craters=noiseAt(mapUV*.661);
    lunar+=float3(.122,.096,.054)*pow(craters,3.)*haze;
    float3 sun=lerp(float3(1.,.48,.094),float3(1.,.96,.671),clamp(.234+.41*density+.58*corona,.0,1.));
    sun+=float3(.321,.227,.146)*fractal(p*.526+tt*.64);
    col=lerp(lunar,sun,smoothstep(41.2,42.4,ecl));
    col+=float3(.813,.551,.261)*light*(.47*rays+.24)*corona*grain;
    col+=float3(.781,.797,.83)*light*(.76*rim*glint+.154*rim)*(.13+rays);
    col*=.72+.28*(1.-smoothstep(42.,46.,r));
 }
 if(kind>26.5&&kind<27.5){
    col=starfield(float2(pig.x*1.1-.53,pig.y*.673+.21),.813);
    col+=float3(.113,.158,.236);
 }
 if(kind>30.5&&kind<31.5){
    float2 q=float2(world.x-512.,world.y-219.);
    float2 uv=float2((q.x-.05*q.y)*.00394,(q.y+.161*q.x)*.01113);
    float r=length(uv);
    float edge=smoothstep(.58,1.18,r);
    float3 deep=starfield(uv,.84);
    float3 dust=float3(.34,.49,1.)*starsIn(q*.0008+clock.x*.000414,71.,.46);
    float2 swirl=rotate(uv,-.16*sequence.y-.067*sin(length(uv)*17.-sequence.y));
    float lengthQ=length(swirl);
    float2 halo=float2(swirl.x*151.,swirl.y*57.-swirl.x*28.);
    float3 paint=sampleArt(float2(510.,217.)+halo);
    float luma=smoothstep(.63,.99,dot(paint,float3(.39,.53,.08)));
    float3 nebula=lerp(paint*(.931+.12*luma),deep,.23+.33*smoothstep(.23,.87,lengthQ));
    float3 velvet=float3(.077,.044,.130)+.08*fractal(q*.05)+dust;
    col=lerp(nebula,velvet,edge);
    col+=float3(.075,.141,.27)*exp(-sq((r-.854)/.1))*(.62+.38*air.z);
    col+=float3(.08,.07,.045)*exp(-sq(r/.28))*(.67+.31*cos(clock.x*1.65));
 }
 if(kind>31.5&&kind<32.5){
    float2 cc=float2(world.x<512.?263.:761.,world.x<512.?230.:248.);
    float2 p=(world.xy-cc)*.0165;
    float v=length(p);
    float2 axis=rotate(p,sequence.y*.8+(world.x>512.?2.:0.));
    float meridian=1.-smoothstep(.013,.051,abs(cos(v*18.93)));
    float inc=pow(abs(axis.x)*.9+.13,5.);
    float3 enamel=float3(.084,.04,.112)+float3(.05,.117,.327)*fractal(axis*8.21);
    float3 mist=float3(.772,.801,1.)*starsIn(axis,15.,.58);
    col=(enamel+mist+float3(.63,.39,.26)*meridian*(.21+inc)+float3(.118,.187,.31)*exp(-sq((v-.77)/.087)))*(1.-smoothstep(.94,1.36,v));
 }


 float occ=shadow(meshInfo.clip.xy*_Frame.xy,world.z)*occlusion(kind);
 col*=pig.w*(1.-occ);

if(kind>26.5&&kind<27.5)col+=float3(.104,.166,.331)*light*(.52+.4*cos(.058*X-3.18*clock.x));
 if(kind<.5&&X>361.&&Y>492.){
   float face=smoothstep(.03,.229,col.b-col.r)*smoothstep(.1,.43,col.b);
   float belt=exp(-sq((Y-stream.x)/103.));
   float tide=pow(.5+.5*cos(Y*.023-clock.x*1.4),3.);
   col+=face*float3(.23,.294,.535)*(.271*tide+.52*belt+.04)*(light*.681+.32);
   if(light>.5)col+=float3(.52,.46,.54)*face*starsIn(float2((world.x-Y*.1)*.009,Y*.005-clock.x*.38),10.,.61)*(.19+.42*tide);
 }
 if(light>.5){
   if(kind<.5&&Y>265.&&Y<551.)col+=float3(.164,.114,.23)*exp(-sq((Y-334.)/81.)-sq((X-174.)/148.))*(.45+.51*stream.w);
   if(Y>1281.)col+=float3(.5,.231,.086)*exp(-sq((Y-1417.)/54.)-sq(X/79.))*(.27+.69*sequence.z);
 }

 return float4(saturate(col)*a,a);
}
