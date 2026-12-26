// All glass and sand positions are evaluated after composed, interpolated 3-D transforms.
sampler2D _HourSilhouette; // alpha of the cutout. All RGB comes from the chosen painting.
float4 _HourAxis;      // centre in art space and current unit right vector
float4 _HourLevel;     // apparent gravity, surface height for local y+ and y-
float4 _HourFlow;      // flow, continuous circulation phase, fill of lower bulb, spin
float3 hourGlass(float3 n){
    float2 w=(world.xy-_HourAxis.xy)/max(.01,_HourCloth.w);
    float2 ax=_HourAxis.zw;
    float2 loc=float2(dot(w,ax),dot(w,float2(-ax.y,ax.x)));
    float y=abs(loc.y);
    float r=y<11.?5.+20.*pow(y/11.,1.68):y<55.?25.+55.*sin((y-11.)*.035699917):4.+76.*sqrt(max(0.,1.-sq((y-55.)/35.)));
    float X=clamp(loc.x/max(r,.5),-1.,1.);
    float rightSide=sign(loc.y);
    float2 down=_HourLevel.xy;
    float u=dot(w,float2(down.y,-down.x)),v=dot(w,down);
    float height=loc.y>0.?_HourLevel.z:_HourLevel.w;
    float grainTime=_HourFlow.y;
    float f=_HourFlow.x;
    float h=hash(floor(w*.79));
    float grain=noiseAt(w*.46);
    float dust=noiseAt(w*1.26);
    float zm=pow(max(0.,1.-abs(X)),.42);
    float front=smoothstep(.12,.99,abs(ax.x));
    float wavy=sin(1.63*grainTime+.032*u)+.32*sin(.122*u+.93*grainTime);
    float pile=(11.6*exp(-sq((u+1.4*wavy)/28.))+1.95*wavy)*front*sign(height);
    // Sloping cone, with a dark hollow in the upper bank. Both sides keep the same volume ledger.
    float surface=v-height+pile+8.*(zm-.56)+1.65*(grain-.55)+.9*(dust-.5);
    float rim=pow(saturate(1.-n.z),1.1);
    float farEdge=saturate(.11+pow(abs(X),7.)+.41*rim);
    float3 deep=float3(.188,.137,.177);
    float3 hair=float3(.96,.78,.50);
    float3 color=lerp(deep,float3(.43,.254,.182),.46+.43*n.y);
    color+=(.091*grain+.041*dust)*float3(.69,.82,.99);
    color+=.146*float3(.13,.48,.66)*smoothstep(.49,.89,abs(X));
    float silicate=hash(floor(w*.68));
    float spark=pow(silicate,14.)*(.47+.53*cos(5.*clock.x+21.*h));
    float3 sand=lerp(float3(.53,.213,.027),float3(1.,.695,.194),
                   saturate(.24+.52*zm+.78*(h-.5)+.52*(grain-.5)+.32*(dust-.5)));
    float layer=.73+.165*sin(.224*surface+.027*u+grain*.93)+.106*sin(.458*surface-.039*u+grain*1.6);
    float pour=smoothstep(.4,1.,front)*saturate(f*1.3);
    float cascade=exp(-abs(surface)*.13)*(.41+.59*noiseAt(float2((abs(u)-grainTime*62.)*.29,v*.54)));
    sand*=.58+.266*zm+.19*n.y+.14*layer;
    sand+=float3(.57,.36,.09)*pour*cascade;
    sand+=float3(1.,.642,.171)*exp(-abs(surface-3.)/16.)*.61;
    sand+=float3(1.,.923,.57)*(spark*.72+exp(-sq((surface-1.5)/3.6))*.32);
    sand+=light*float3(.17,.12,.03)*sequence.w;
    float fall=w.y;
    float path=w.x+.72*sin(.115*fall-8.7*grainTime)+.48*sin(.21*fall-5.*grainTime);
    float width=(1.49+1.31*pow(saturate(fall/69.),2.))*f;
    float gRain=hash(floor(float2(path,fall-grainTime*243.)*.45));
    float jet=(.67+gRain*.52)*exp(-sq(path/max(.10,width)));
    jet+=step(.89,gRain)*exp(-sq(path/(3.2+.104*max(fall,0.))))*.87;
    float showing=f*smoothstep(-9.,-2.,fall)*smoothstep(-7.,3.,height);
    if(abs(loc.y)<7.)showing=f;
    color+=float3(1.,.686,.25)*(1.14*jet+.33*exp(-sq(path/13.)))*showing;
    float bounceY=abs(u)*.73-sq(abs(u)*.135f);
    float arcing=exp(-sq((v-height+14.+bounceY)*.36))*exp(-sq(u/25.));
    color+=float3(1.,.691,.28)*pow(gRain,3.)*arcing*showing;
    float flutter=hash(floor(float2(w.x*.45,w.y*.57-grainTime*4.)));
    color+=float3(1.,.728,.23)*pow(flutter,29.)*(.25+.24*front+.61*sequence.z);
    // A miniature city in the glass rises out of the lower dune after the reversal.
    float city=smoothstep(.44,.887,sequence.x);
    float2 mirage=float2(512.+w.x+.08*w.y,244.+w.y-38.-(1.-city)*36.);
    float imageGate=smoothstep(211.,226.,mirage.y)*(1.-smoothstep(257.,268.,mirage.y))*
                       (1.-smoothstep(24.,53.,abs(w.x)))*city;
    color=lerp(color,sampleArt(mirage),imageGate*.97);
    color+=float3(1.,.46,.17)*exp(-sq((w.y-58.)/30.)-sq(w.x/43.))*(.28+.41*city);
    color=lerp(color,sand,smoothstep(-1.45,1.64,surface));
    color=lerp(color,sampleArt(mirage),imageGate*city*.72);
    // Moving reflection, two window bars, a warm interior reflection and a cool glass edge.
    // A single bright grain reaches the hill as the first bell rings. Its reflection spreads across the bowl.
    float drop=saturate((sequence.x-.672)/.187);
    float2 comet=w-float2(.63*sin(drop*6.),-5.+54.*drop*drop);
    float life=smoothstep(.655,.728,sequence.x)*(1.-smoothstep(.851,.914,sequence.x));
    float spill=exp(-sq((length((w-float2(0,48))*float2(.61,2.1))-saturate((sequence.x-.849)/.14)*47.)/4.8));
    float heat=smoothstep(.806,.863,sequence.x)*(1.-smoothstep(.886,.984,sequence.x));
    color+=float3(1.27,.817,.306)*life*(1.65*exp(-dot(comet,comet)/18.)+.48*exp(-dot(comet,comet)/194.));
    color+=float3(.91,.513,.142)*heat*(.45*spill+.53*exp(-dot(comet,comet)/677.));
    float slide=.065*sin(1.22*clock.x)+.095*_HourFlow.w;
    float shine=dot(n,normalize(float3(-.534+slide,.431,1.13)));
    float flare=dot(n,normalize(float3(.72,.32+slide,.95)));
    float sheenLeft=pow(saturate(shine),14.);
    float pane=smoothstep(.16,.31,abs(sin(.08*(w.x-.25*w.y)+.46)))*
                smoothstep(.18,.36,abs(sin(.112*(w.y+.32*w.x)+.09)));
    color=lerp(color,float3(.945,.912,.98),(.13+.82*pane)*sheenLeft);
    color+=float3(.978,.839,.79)*pow(saturate(shine),132.)*.55;
    color+=float3(.46,.73,.94)*pow(saturate(flare),44.)*.58;
    color+=float3(.424,.657,.698)*pow(abs(n.x),8.)*.61;
    // The slim second rim moves with the view direction, behind the first pane.
    float reflected=abs(X+.036*n.y)-.848+.041*sin(3.*n.y+.86*clock.x);
    float edgeGlint=exp(-sq(reflected/.027))*smoothstep(.17,.72,abs(n.x));
    color+=float3(.64,.78,.874)*edgeGlint*(.24+.1*sin(clock.x*1.7));
    color+=float3(.166,.209,.34)*exp(-sq((X+.59+.14*n.y)/.13))*saturate(n.y+.17);
    color=lerp(color,hair,saturate(.66*farEdge*farEdge-.019));
    color+=float3(.89,.834,.758)*exp(-sq((abs(X)-.938)/.033))*(.13+.44*saturate(.54+n.y));
    color+=float3(1.,.693,.325)*exp(-sq(length(w)/19.))*(.16+f*.39);
    return color;
}



float3 underGlass(float2 uv,float3 n){
    float t=_HourFlow.y,d=uv.x-.5;
    float path=sin(uv.y*20.-t*.7)*.211;
    float p=smoothstep(0.,.8,sequence.x);
    float fine=noiseAt(float2(uv.x*78.,uv.y*318.-t*93.));
    float c=exp(-sq((d-path)*10.));
    float edge=pow(saturate(abs(d)*2.),5.);
    float3 base=float3(.087,.056,.061)+.11*fine;
    base+=float3(.96,.58,.18)*(c*(.36+.73*fine)+.17*pow(fine,9.))*(.43+.57*p);
    base+=float3(.59,.78,.91)*(edge*.5+.46*exp(-sq((d+.34)*26.)));
    return base;
}
float3 passage(float2 pt){
    float e=stream.x;
    float fade=exp(-sq((pt.x-512.)/41.)-sq((pt.y-1444.)/40.));
    float3 night=float3(.65,.263,.047)*(.84+.16*sin(4.*clock.x));
    float3 day=lerp(float3(.89,.422,.107),float3(1.,.978,.681),fade);
    float3 col=lerp(night,day,e);
    float2 xy=pt-float2(512.,1460.);
    float gate=abs(xy.x)-34.+max(0.,exp(-sq((xy.y+60.)/22.))*12.);
    col*=.38+.62*(1.-smoothstep(-4.,5.,gate));
    col*=.86+.125*noiseAt(pt*.235);
    return col;
}
float3 silk(float2 uv,float3 n){
    float b=.54+.46*dot(n,normalize(float3(-.51,.54,.82)));
    float hem=smoothstep(.41,.48,abs(uv.y-.5));
    float stamp=exp(-sq((abs(uv.x-.32)+abs(uv.y-.49)*.4-.12)*46.));
    return lerp(float3(.78,.151,.042),float3(1.,.73,.261),saturate(hem+stamp))*(.36+.69*b);
}
float3 cityLight(float3 col,float2 xy,float3 n){
    float t=clock.x;
    float side=abs(xy.x-512.);
    float edge=smoothstep(337.,395.,side);
    float v=xy.y;
    float grain=noiseAt(xy*.53);
    float2 cold=float2(saturate(col.r-col.b),saturate(col.g-col.b));
    float amber=smoothstep(.09,.63,cold.x)*smoothstep(.196,.68,col.g);
    float stucco=saturate((side-107.)*.02)*smoothstep(315.,225.,v);
    float tower=max(stucco,edge);
    float high=smoothstep(266.,140.,v);
    // Each facade has its own window timing. A dark house holds the reflection of its neighbour.
    float pane=hash(floor(xy/float2(32.,49.)));
    float shape=exp(-sq((v-1290.)*.029))*smoothstep(209.,409.,side);
    float town=saturate(tower+shape+smoothstep(1345.,1402.,v));
    float roll=saturate((v+24.)/1420.);
    float alt=step(512.,xy.x);
    float moment=.336+.484*roll+.043*alt+.043*pane+.17*edge*high;
    float awaken=smoothstep(moment-.14,moment+.068,travel);
    float afterglow=.5+.5*sin(t*1.86+17.*pane+v*.005);
    float flicker=.18*sin(3.36*t+25.*pane)+.04*sin(16.*t);
    float off=1.-smoothstep(.44,.88,afterglow);
    float pulse=smoothstep(.41,.96,col.r)*smoothstep(.20,.58,col.r-col.b);
    float win=saturate(amber*1.23)*town;
    float amount=lerp(.29+.15*flicker,.93+.12*afterglow,awaken);
    // Chased stone is cool in evening light, leather stays visible.
    float darken=(1.-awaken)*town;
    float3 dusk=lerp(col,col*float3(.721,.747,.867)+float3(.014,.021,.039),darken);
    float3 result=lerp(dusk,dusk*amount,win*.73);
    result+=float3(1.,.612,.24)*win*(.089*awaken+.082*afterglow+.18*sequence.w);
    float fly=exp(-sq((v-(119.+1293.*sequence.x))*.0108))*saturate(4.2*sequence.x*(1.-sequence.x));
    float luster=.5+.5*sin(.025*xy.x-.017*v+1.45*t);
    result+=light*float3(.941,.526,.172)*pulse*(fly*town*.77+pow(luster,7.)*.111);
    result*=.77+.23*saturate(n.z);
    // Tiny grains follow the twisted watercourses rather than crossing rooflines.
    float gold=smoothstep(.05,.44,col.r-col.g)*smoothstep(.04,.31,col.g-col.b)*saturate(col.r*1.33);
    float2 p=float2((side-440.)*.75,(v-_HourFlow.y*101.)*.55);
    float fleck=pow(hash(floor(p)),9.)+.39*noiseAt(p*.12);
    float river=smoothstep(444.,570.,v)*smoothstep(1437.,1270.,v)*edge;
    float flow=sin(v*.049-5.45*t+.057*side);
    result+=light*float3(1.,.694,.281)*gold*river*(.13+.36*fleck+.089*flow)*(awaken+1.7*fly);
    return result;
}
float3 harbour(float2 pt){
    float u=abs(pt.x-512.), t=clock.x;
    float v=pt.y-1412.;
    float band=noiseAt(float2((u-t*18.)*.032,(v-5*t)*.31));
    float ripple=.61*band+.39*noiseAt(float2((u+t*22.)*.066,v*.44));
    float gold=smoothstep(.38,.91,ripple)*(.28+.55*stream.x);
    float3 river=lerp(float3(.036,.099,.125),float3(.135,.262,.29),band);
    float caustic=sin(u*.13+noiseAt(float2(u*.03,t*.9))*6.+t*2.1+v*.31);
    float glitter=pow(saturate(.5*caustic+.5),4.)*(.35+.65*stream.x);
    return lerp(river,float3(.942,.522,.18),gold)+glitter*float3(.244,.159,.089);
}
float4 shadeRelief(Polished h):SV_Target{
    pig=h.pigment;world=h.pos;normalView=h.norm;
    float kind=pig.z;
    float3 n=normalize(normalView);if(n.z<0.)n=-n;
    float2 at=float2(pig.x,1.-pig.y)*artExtent;
    float3 col=float3(.13,.083,.068);float a=1.;
    if(kind<.5 || (kind>11.5&&kind<12.5)){
        if(any(pig.xy<0.)||any(pig.xy>1.))discard;
        float4 src=readPlate(pig.xy);
        src.a=tex2D(_HourSilhouette,pig.xy).a;
        if(src.a<.16)discard;
        a=smoothstep(.145,.82,src.a);
        col=kind>11.5?src.rgb*.533:speak(gaze(src.rgb,at),at);
        col=cityLight(col,at,n);
        float dx=abs(at.x-512.);
        if(world.z<56.&&at.y>1335.&&at.y<1412.&&dx>80.&&dx<199.){
            float a1=1.-smoothstep(72.,94.,abs(at.y-1362.)+.58*abs(dx-147.));
            float w1=smoothstep(5.,13.,1412.-at.y)*smoothstep(.2,11.,at.y-1335.);
            float protect=smoothstep(245.,145.,dx);
            float3 pad=sampleArt(float2(214.,1285.)+12.*sin(at*.078));
            col=lerp(col,pad,.957*protect*a1*w1);
        }
    }else if(kind<12.5){
        col=hammered(n,at+float2(517.,901.),kind);
        if(kind>3.5&&kind<4.5)col=lerp(col,sampleArt(float2(512.+10.*n.x,76.-10.*n.y)),.74);
    }else if(kind<21.5){
        col=hourGlass(n);
    }else if(kind<30.5){
        col=lerp(float3(.084,.055,.045),float3(.225,.126,.063),.16+.48*noiseAt(world.xy*.12));
    }else if(kind<31.5){
        col=sampleArt(float2(233.,1270.)+float2(11.,26.)*sin(world.xy*.082))*.87;
    }else if(kind<32.5){
        col=float3(.381,.172,.097);
    }else if(kind<33.5){
        col=float3(1.,.61+.34*travel,.17+.4*travel)*(.86+.13*n.z);
    }else if(kind<34.5){
        col=silk(pig.xy,n);
    }else if(kind<35.5){
        col=float3(.094,.049,.053)+float3(.871,.326,.066)*pow(saturate(1.-n.z),4.);
    }else if(kind<36.5){
        col=underGlass(pig.xy,n);
    }else if(kind<39.5) col=passage(world.xy);else if(kind<40.5)col=harbour(world.xy);else if(kind>45.5){
        float2 wallPos=world.xy;
        float2 door=float2(abs(wallPos.x-512.)-407.,wallPos.y-(wallPos.y<836. ? 647.:956.));
        float sidewall=abs(door.x);
        float archDist=max(sidewall,length(float2(door.x,min(0.,door.y))));
        float textureHint=noiseAt(wallPos*.091)+.23*noiseAt(wallPos*.391);
        float candle=exp(-sq((door.y-9.)/24.)-sq(sidewall/10.));
        float3 masonry=float3(.096,.047,.042)+textureHint*float3(.321,.162,.092);
        float3 chamber=lerp(float3(.115,.067,.049),float3(.421,.147,.023),travel);
        chamber+=float3(.991,.68,.155)*candle*(.35+.92*travel+.11*sin(3.1*clock.x));
        col=lerp(chamber,masonry,smoothstep(11.,15.,archDist));
        col+=float3(.612,.387,.201)*exp(-sq((archDist-15.)*1.18));
        col*=.97-.43*exp(-sq(1.1*(sidewall-.45)))*smoothstep(-16.,-14.,door.y);
        col+=float3(.24,.10,.03)*exp(-sq((archDist-20.)*.46));
    }else if(kind>42.5){
        if(kind<43.5){
            float2 uv=n.xy;
            float arc=abs(length(uv+float2(.0,.078))-.251);
            float dark=lerp(.22,1.,smoothstep(-.45,.33,n.y));
            col=lerp(float3(.221,.034,.068),float3(.983,.319,.041),dark);
            col=lerp(col,float3(.999,.702,.214),exp(-sq(arc*77.)));
            col+=float3(.983,.827,.569)*exp(-sq((n.x+.14)*10.)-sq((n.y-.167)*13.));
        }else if(kind<44.5){
            float hourStarGlint=.36+.56*pow(.5+.5*sin(atan2(world.x-512.,22.-world.y)*4.+clock.x*4.),2.);
            col=lerp(float3(.89,.231,.073),float3(1.,.881,.477),hourStarGlint);
        }else{
            float milk=.76+.24*saturate(dot(n,normalize(float3(.35,.19,.92))));
            col=milk*lerp(float3(.884,.488,.219),float3(1.,.956,.745),smoothstep(.0,.93,n.z));
            col+=float3(.09,.078,.044)*pow(saturate(dot(n,normalize(float3(-.37,.25,.9)))),17.);
        }
    }else if(kind>41.5){
        float2 xy=world.xy;
        float2 wheel=xy-(xy.x>512.?float2(691.,229.):float2(309.,245.));
        float pane=exp(-sq(wheel.x/26.)-sq((wheel.y-12.)/34.));
        float ember=smoothstep(.28,.55,travel)*(.82+.18*sin(clock.x*3.+xy.x*.017));
        float facet=.82+.18*abs(sin((wheel.x+wheel.y)*.208)*sin((wheel.x-wheel.y)*.208));
        col=lerp(float3(.067,.082,.134),float3(.242,.115,.046),ember);
        col+=(float3(.092,.128,.214)+ember*float3(.997,.563,.143))*pane*facet;
    }else col=sampleArt(float2(155.,358.)+float2(6.,13.)*sin(world.xy*.07))*.49;
    float oc=shadow(h.clip.xy*_Frame.xy,world.z);
    col*=pig.w*(1.-oc*(kind>20.5?.37:.68));
    float warm=exp(-sq((world.y-182.)/104.)-sq((world.x-512.)/142.));
    col+=float3(.291,.139,.03)*warm*light*(.27*sequence.w+.41*sequence.z);
    return float4(saturate(col)*a,a);
}
