float4 shadeRelief(Polished meshInfo) : SV_Target {
 pig=meshInfo.pigment; world=meshInfo.pos; normalView=meshInfo.norm;
 float kind=pig.z;
 float3 n=normalize(normalView);if(n.z<0.)n=-n;
 float2 tex=float2(pig.x,1.-pig.y)*artExtent;
 float3 col=0.;float a=1.;
 float X=abs(world.x-522.5);float Y=world.y;
 float amber=light*crown;
 float nearGate=exp(-sq(X/126.)-sq((Y-197.)/116.));
 float focus=exp(-sq((Y-ray)/68.))*light;
 if(kind<.5 || (kind>11.5&&kind<12.5)){
  if(any(pig.xy<0.)||any(pig.xy>1.))discard;
  float4 src=readPlate(pig.xy);
  if(src.a<.14)discard;
  a=smoothstep(.12,.82,src.a);
  col=kind>11.5?src.rgb*float3(.63,.49,.34):speak(gaze(src.rgb,tex),tex);
  col*=.68+.32*clamp(n.z,0.,1.);
  col+=float3(.29,.165,.063)*amber*nearGate*(.22+.65*col.r);
  float kiss=exp(-sq((Y-305.)/70.)-sq((X-252.)/90.));
  col+=light*float3(.245,.141,.028)*kiss*smoothstep(.45,.77,src.r)*exp(-sq((travel-.582)/.091));
  float spec=smoothstep(.15,.55,col.r-col.b)*smoothstep(.32,.75,col.r);
  col+=float3(.3,.225,.105)*spec*focus*smoothstep(325.,445.,X);
 }else{
  float norm=dot(n,normalize(float3(-.37,.64,.72)));
  float2 q=tex+float2(337.,900.);
  float grain=noiseAt(q*.58)-.5;
  float mottling=noiseAt(.072*q)-.5;
  float ripple=.5+.5*sin(world.x*.031+world.y*.025+n.x*5.+n.y*2.);
  float specular=pow(max(0.,dot(normalize(float3(-.37,.62,1.46)),n)),11.);
  float filigree=pow(max(0.,dot(normalize(float3(.58,.42,1.35)),n)),26.);
  float strip=exp(-sq(2.3*sin(.0117*world.x-.009*world.y+.036*world.z+.8*n.x-.3*n.y)));
  float metal=.24+.49*norm+.105*ripple+.25*strip+.19*specular+.065*grain+.05*mottling;
  float3 gold=lerp(float3(.124,.052,.017),float3(.924,.609,.25),clamp(metal,0.,1.));
  gold+=float3(.32,.39,.37)*smoothstep(.84,1.18,metal)+float3(.08,.101,.095)*ripple*specular;
  gold+=float3(.34,.29,.19)*filigree+float3(.26,.153,.051)*smoothstep(.93,1.,strip)*smoothstep(.5,1.,ripple);
  if(kind<1.5)col=gold;
  else if(kind<2.5)col=float3(.105,.052,.029)+gold*.13+grain*.028;
  else if(kind<3.5)col=gold*float3(.68,.52,.41)+float3(.005,.009,.012);
  else if(kind<4.5)col=float3(.045,.129,.16)*(.76+.5*norm+grain*.42+mottling*.20)+float3(.15,.2,.19)*strip*.31;
  else if(kind<5.5){
   float marble=noiseAt(q*.058+float2(.26*noiseAt(q*.17),0.));
   col=float3(1.,.875,.69)*(.65+.33*norm+.075*ripple+.032*grain+.05*(marble-.5))+.017*specular;
   col-=float3(.023,.036,.049)*(1.-smoothstep(0.,.07,abs(marble-.56)));
  }else if(kind<6.5)col=gold*float3(1.1,1.19,1.37);
  else if(kind<7.5)col=float3(.033,.023,.022)*(.92+.25*norm);
  else if(kind<8.5)col=float3(.78,.88,.98)*metal;
  else if(kind<9.5)col=float3(.32,.043,.008)+float3(.71,.42,.03)*(metal+.35*strip-.26)+amber*float3(.26,.15,.05);
  else if(kind<10.5)col=float3(.105,.185,.18)*(.64+.21*grain+.62*norm+.11*mottling);
  else col=lerp(float3(.79,.48,.16),float3(1.,.987,.8),light);
  if(kind>16.5){
   float2 f=pig.xy;
   float o=abs(f.x-.5)*2.;
   float t=smoothstep(.25,.92,f.y);
   float grain0=noiseAt(121.*float2(f.x+.11*sin(14.*f.y),f.y*2.));
   float fleck=noiseAt(float2(f.x*33.+cos(f.y*32.)*1.41,f.y*94.+4.*grain0));
   float rip=(.5+.5*sin(29.*f.x+3.*cos(f.y*17.)));
   float3 bone=float3(1.,.898,.733);
   float accent=.5+.5*sin(5.*f.x+f.y*2.);
   float edge=.7+.3*smoothstep(.04,.36,min(f.x,1.-f.x));
   float3 marble=bone*(.88+.21*norm+.044*rip-.068*(fleck-.38)-.057*(grain0-.3));
   marble-=float3(.055,.104,.123)*smoothstep(.84,1.,o);
   marble-=float3(.074,.086,.095)*(1.-smoothstep(.0,.052,abs(fleck-.41)));
   marble+=float3(.1,.086,.081)*exp(-sq((f.x-.42)*12.));
   float3 jade=float3(.032,.095,.146)+float3(.048,.132,.151)*(.5+.5*norm)+float3(.056,.137,.12)*rip;
   jade+=float3(.14,.09,.04)*smoothstep(.41,.93,grain0);
   jade+=float3(.11,.11,.10)*exp(-sq((f.x-.45)*13.));
   col=(kind<17.5?marble:jade)*edge*(.71+.31*t);
   float engraving=.48+.08*sin(f.y*3.14);
   col=lerp(col,gold,smoothstep(.94,.98,o));
   col=lerp(col,gold, .93*(1.-smoothstep(.006,.02,abs(f.x-engraving)))*(1.-smoothstep(.69,.93,f.y)));
   col+=float3(.16,.105,.04)*focus;
  }else if(kind>12.5){
   float2 p=float2(world.x-522.5,Y);
   float h=(Y-128.)/90.;
   float up=225.-dawn*45.;
   float haze=exp(-sq(p.x/39.)-sq((p.y-up)/28.));
   float lake=exp(-sq(p.x/12.))*smoothstep(220.,230.,p.y);
   if(kind<13.5){
    float3 sky=lerp(float3(.061,.142,.219),float3(.26,.29,.37),smoothstep(0.,.54,h));
    sky=lerp(sky,float3(.69,.395,.243),smoothstep(.33,1.,h));
    float cloud=.42*noiseAt(p*float2(.042,.36))+.39*noiseAt(p*float2(.086,.55))+.19*noiseAt(p*float2(.11,.67));
    sky+=float3(.34,.208,.134)*smoothstep(.48,.82,cloud)*smoothstep(.15,.53,h);
    float shaft=.5+.5*cos(atan2(p.x,p.y-up)*24.+.4);
    col=lerp(float3(.125,.177,.182)+mottling*.074,sky,light)+haze*float3(.88,.57,.155)*light*(.79+.21*shaft);
   }else if(kind<14.5)col=float3(.204,.237,.28)+float3(.48,.22,.063)*(.33+haze)*light+mottling*.05;
   else if(kind<15.5)col=float3(.096,.154,.187)+float3(.41,.165,.047)*(.25+.94*haze)*light+grain*.02;
   else col=float3(.054,.105,.124)+float3(.13,.129,.142)*smoothstep(221.,244.,p.y)+float3(.24,.10,.03)*light*(haze+lake)+mottling*.036;
  }else{
   col+=amber*float3(.26,.17,.08)*nearGate;
   if(world.z< -99.){
    float sweep=exp(-sq((abs(world.x-522.5)-250.*(travel-.855)*6.8)/39.))*smoothstep(.82,.88,travel);
    col+=light*(.25*sweep+.08*nearGate)*float3(1.,.69,.37);
   }
  }
  col+=smoothstep(.45,.88,col.r)*float3(.27,.21,.13)*focus;
 }
 float burnish=light*beam;
 if(burnish>.0005||sheen>.001){
  float onGold=smoothstep(.32,.94,col.r)*smoothstep(.28,.72,col.g);
  float castLight=nearGate*.52+.34*exp(-sq((Y-33.)/154.)-sq(X/264.))+.29*exp(-sq((Y-278.)/102.)-sq((X-238.)/147.));
  float reflection=exp(-sq((X-276.-(travel-.919)*993.)/36.)-sq((Y-191.)/217.));
  col+=float3(1.,.605,.277)*burnish*castLight*(.178+.79*onGold)+float3(.64,.481,.301)*burnish*reflection*onGold;
  col+=light*float3(.165,.107,.045)*sheen*onGold*smoothstep(278.,512.,X);
  if(kind<.5){
   float2 lensP=tex-float2(521.5,331.)-eye.xy;
   float focus=exp(-sq((lensP.x+6.)/18.)-sq((lensP.y+14.)/3.25));
   col+=float3(.6,.426,.085)*burnish*focus*(1.-eye.z);
  }
 }
 col*=pig.w*(1.-shadow(meshInfo.clip.xy*_Frame.xy,world.z)*(kind>12.5?.54:.94));
 if(world.z< -94.&&X<305.&&Y<200.)col*=.86+.14*smoothstep(0.,.54,cos(atan2(X,190.-Y)*36.));
 return float4(saturate(col)*a,a);
}
