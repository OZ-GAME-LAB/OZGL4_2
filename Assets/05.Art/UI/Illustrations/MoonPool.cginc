float4 _Lamps, _Lift;
float2 moon() {return float2(557,233)+float2(1.92*sin(tm*.136),1.87*cos(tm*.18));}
float cloudCover()
{
    return .83+.097*sin(.583*tm-.4)+.059*sin(.882*tm);
}
float2 lampPos(int n)
{
    return float2(797+191.56*n,354-_Lift[n]);
}
float2 drip()
{
    float t=fmod(tm+1.94,13.4);
    return t<6.7?float2(739,t-3.39):float2(1399,t-10.21);
}
float4 lampAt(int k)
{
    if(k==40)return float4(110,747,92,34);
    if(k==41)return float4(149,773,71,24);
    if(k==42)return float4(78,517,65,22);
    if(k==43)return float4(111,503,78,29);
    if(k==44)return float4(332,553,57,17);
    if(k==45)return float4(379,605,49,13);
    if(k==46)return float4(603,712,82,21);
    if(k==47)return float4(1470,524,58,16);
    if(k==48)return float4(1498,510,64,22);
    return float4(354,566,46,12);
}

float2 place(int k,float2 uv,out float4 light)
{
    light=0;
    float2 p=0;
    if(k==1)
    {
        p=moon()+(uv-.5)*116;
        light.xy=(float2(321,287)+(uv-.5)*576)/1254;
    }
    else if(k<=4)
    {
        // A silver cloud veil in front, two ribbons of low mist on the far ridge.
        float t=tm*(k==2?.187:k==3?.148:.108);
        float2 origin=k==2?float2(535+187*sin(t-1.85),235+16*sin(t*.91)):
                      k==3?float2(851+130*sin(t+.32),399+8*cos(t)):float2(1076-174*sin(t),463+7*sin(t*.73));
        float2 extent=k==2?float2(609,106):k==3?float2(644,68):float2(991,62);
        p=origin+(uv-.5)*extent;
        p.y+=3.2*sin(uv.x*9.72-t*2.82);
        light.xy=float2(uv.x,k==2?uv.y*.607:.679+uv.y*.321);
        light.z=k==2?.41+.094*sin(t*2):.245;
    }
    else if(k<=7)
    {
        // The oak hinge stays at the outside of the frame. Long and short tips lag.
        bool large=k==5;
        bool left=k==6;
        float u=left?uv.x:1-uv.x;
        float2 v=(uv-float2(left?0:1,.5))*(large?float2(1016,229):left?float2(516,145):float2(654,132));
        if(k==7)v.x*=1.21;
        float t=tm-.84*u+k*.665;
        float gust=.66*sin(1.57*t)+.376*sin(2.29*t+.37)+.225*sin(.63*t);
        float leaf=sin(4.42*t+11*uv.x-6*uv.y)*sin(14*uv.x+k);
        float flex=(large?.024:left?.053:.046)*gust;
        float2 origin=large?float2(1691,113):left?float2(-27,67):float2(1747,125);
        float bias=large?-.014:left?-.069:-.149;
        p=origin+rot(v,bias+flex);
        p+=float2(7.21*gust+3.12*leaf,2.7*leaf+2.2*sin(5*t+4*uv.y))*u;
        float x=k==7?1-uv.x:uv.x;
        light.xy=large?float2(x,uv.y*.579):float2(.838*x,.593+.407*uv.y);
        light.z=.8+.236*gust+.169*leaf;
        if(left)
        {
            p=lerp(float2(-41,-26),float2(638,424),uv);
            float bend=uv.x*(1-smoothstep(.21,.49,uv.y));
            p+=float2(4.4*gust+2.86*leaf,18.27*gust+4.41*leaf)*bend;
            light.xy=uv;
        }
    }
    else if(k==8)p=lerp(float2(618,540),float2(1546,689),uv);
    else if(k<=12)
    {
        p=lampPos(k-9)+(uv-.5)*float2(201,263);
        light.z=_Lamps[k-9];
    }
    else if(k<=22)
    {
        float4 lamp=lampAt(k+27);
        float height=k==13?64:k==14?37:k==15?29:k==16?46:k==17?26:k==18?14:k==19?29:k==20?16:k==21?32:15;
        float2 a=lerp(float2(90,687),float2(551,1194),uv);
        light.xy=a/1254;
        light.z=flicker((k+27)*3.7);
        p=lamp.xy+(a-float2(321,726))*float2(height*.001515,height*.00214);
    }
    else if(k==23 || k==24)
    {
        bool first=k==23;
        float2 coin=first?float2(1287,661):float2(1245,668);
        p=coin+(uv-.5)*(first?float2(57,25):float2(41,11));
        light.xy=first?(float2(926,933)+(uv-.5)*float2(574,380))/1254:
                         (float2(938,293)+(uv-.5)*531)/1254;
        light.z=sin(2.14*tm+k);
    }
    else if(k==25 || k==26)p=(k==25?float2(1281,650):float2(1243,661))+(uv-.5)*39;
    else if(k==27)
    {
        float2 drop=drip();
        float a=saturate(1+drop.y/.85);
        float x=drop.x+7*sin(a*4.21)*(1-a);
        p=float2(x,200+411*a*a)+(uv-.5)*float2(9,16);
        light.z=band(drop.y,-.85,-.67,-.045,0);
    }
    else if(k==28)p=float2(_Action.y,522)+(uv-.5)*float2(248,231);
    return p;
}
float3 landscape(float2 p)
{
    float3 c=art(p);
    // Replace the original branches, moon, candles and water; retain the stonework.
    float above=1-smoothstep(293,354,p.y);
    float3 plate=cleanPlate(p);
    float3 sky=plate+float3(.0031,.0076,.021)*(.55+.34*saturate(p.y/389.));
    c=lerp(c,sky,above);

    float pool=soft(p-float2(1090,612),float2(419,63));
    c=lerp(c,plate,smoothstep(.54,.72,pool));
    // A flame illuminates the new candle body and the stone it stands on.
    float statuette=band(p.x,1196,1217,1318,1351)*band(p.y,632,642,673,686);
    c=lerp(c,plate,.95*statuette);
    float alcove=(1-smoothstep(149,179,p.x))*band(p.y,448,473,548,573);
    alcove=max(alcove,band(p.x,294,320,403,438)*band(p.y,508,535,615,634));
    alcove=max(alcove,(1-smoothstep(164,193,p.x))*band(p.y,682,705,807,829));
    alcove=max(alcove,band(p.x,548,576,625,663)*band(p.y,669,699,740,775));
    alcove=max(alcove,band(p.x,1421,1454,1529,1550)*band(p.y,458,477,550,573));
    c=lerp(c,plate,alcove);
    float north=soft(p-float2(95,519),float2(66,88))*flicker(3.1);
    float south=soft(p-float2(106,779),float2(87,84))*flicker(4.18);
    float arch=soft(p-float2(341,561),float2(64,68))*flicker(5.2);
    float basin=soft(p-float2(595,735),float2(52,62))*flicker(4.26);
    float east=soft(p-float2(1491,526),float2(74,68))*flicker(3.2);
    float heat=north+south+arch+basin+east;
    c+=float3(.866,.31,.059)*(.092+min(.463,c.g*2.9))*heat;
    float2 d=p-moon();
    float beam=d.x-.468*d.y+3*sin(tm*.52+p.y*.01);
    float shafts=bell(beam/41)+.43*bell((beam+36)/8);
    float fall=band(d.y,0,30,133,347);
    c+=float3(.044,.085,.202)*cloudCover()*(soft(d,float2(99,105))+.418*shafts*fall);
    c+=float3(.17,.36,.52)*cloudCover()*soft(d,float2(43,42));

    // Wet flagstones break up the reflected light along existing dark joints.
    float wave=sin(.047*p.x+.233*p.y+tm*2.51)+.38*sin(.086*p.x+.365*p.y-tm*1.78);
    float water=soft(p-float2(1010,858),float2(283,59));
    float stone=soft(p-float2(458,727),float2(61,119));
    float gold=soft(p-float2(596,791),float2(38,76));
    float cool=saturate(9*(c.b-c.r));
    c+=float3(.019,.137,.183)*cool*(water+stone)*(.6+.371*wave+.61*pulse);
    c*=1+gold*(.49*flicker(5)-.21)+.37*pulse*water;
    c+=float3(.027,.126,.155)*soft(p-float2(1115,671),float2(289,24))*(.37+.26*sin(tm*1.51)+pulse);
    return c;
}
float4 waterPlane(float2 p)
{
    // Perspective flattens the rear half of the circular surface. Reflections live
    // on the water coordinates, never the stone rim or the loose coins.
    float2 rel=p-float2(1073,615);
    float2 world=float2(rel.x,rel.y*7.28)/(1+rel.y*.00171);
    float r=length(world);
    float edge=(1-smoothstep(406,433,r))*band(p.y,557,563,666,675);
    float2 drop=drip();
    float2 d=world-float2(drop.x-1073,-23);
    float2 thrown=world-float2(_Action.y-1073,0);
    float wake=length(d)-drop.y*229;
    float rim=bell(wake/65)*smoothstep(-.024,.058,drop.y)*exp2(-max(0,drop.y)*.86);
    float ripple=sin(.067*r-2.47*tm)+.34*sin(.085*r+1.92*tm);
    float impact=bell((length(thrown)-245*_Action.x)/86)*_Action.z*exp2(-_Action.x*.736);
    float foam=cos(wake*.139)*rim;
    float crest=cos((length(thrown)-233*_Action.x)*.121)*impact;
    float drift=sin(p.x*.092+tm*1.19+p.y*.31)+.73*cos(p.x*.034-p.y*.53-tm*.78);
    float wind=sin(.931*p.y+.91*drift-tm*2.17)+.36*sin(.06*p.x+tm*1.47+.55*world.y);
    float2 slope=world/max(1,r)*ripple+d/max(1,length(d))*(foam*2.9)+thrown/max(1,length(thrown))*crest*4.3;
    slope+=float2(wind,.39*wind);
    float2 proj=rot((world+5*slope)/966,.068*tm);
    float3 deep=samplePage(_Actor,proj+.5,2.12).rgb;
    float3 sheen=samplePage(_Actor,.5+rot((world-3.15*slope)/1056,-.048*tm-.952),2.47).rgb;
    float3 c=lerp(deep,sheen,.357);
    c*=float3(.65,1.41,1.53);
    float2 refraction=float2(2.27,.43)*slope+float2(1.16*drift,.36*wind);
    float3 original=art(p+refraction);
    float print=1-soft(p-float2(901,603),float2(75,36));
    c=lerp(c,original,.52*print*(1-smoothstep(339,422,r)));
    float hot=pow(saturate(.59+.41*cos(.074*r-2.65*tm+.4*wind)),12);
    float spark=pow(saturate(.435+.381*wind),9);
    float little=bell((.42+.52*sin(.172*world.x+.26*world.y+2.6*drift+2.41*tm))/.062);
    c+=float3(.061,.59,.71)*(.136*little*spark+.113*hot*little);
    c+=float3(.136,.757,1)*(hot*.122*(.33+spark)+.038*rim*rim+.149*max(0,foam)+.25*max(0,crest)+.15*impact+.036*pulse);
    float2 reflection=p-float2(860,609);
    float2 reflected=saturate(.5+(reflection+float2(2.86,1.17)*slope)/float2(103,-47));
    float4 crescent=samplePage(_Objects,(float2(321,288)+(reflected-.5)*617)/1254,3.63);
    c+=float3(1,.893,.53)*(.77*crescent.a+.289*soft(reflection,float2(48,14)))*cloudCover();
    // Reflected live lamps. Their brightness comes from the four visible controls.
    [unroll] for(int h=0;h<4;h++)
    {
        float2 dist=p-lampPos(h)-float2(0,251+.39*_Lift[h]);
        float core=soft(dist+float2(11.61*slope.x,2*slope.y),float2(9.3,43));
        float fill=soft(dist,float2(61,62));
        c+=float3(.045,.862,1)*_Lamps[h]*(.094*fill+.39*core*(.27+spark));
    }
    float base=soft(rel,float2(393,58));
    c*=.556+.483*base;
    // Ivy leans over the front lip. Retain the unwarped leaves where their hues
    // separate from the blue of the spring, even when a drop lands beside them.
    float ivy=band(p.y,620,632,671,678)*(1-band(p.x,770,816,1363,1423));
    float3 coping=art(p);
    float silhouette=1-smoothstep(.001,.019,coping.b-coping.g+.006);
    c=lerp(c,coping,ivy*silhouette);
    return float4(c,edge);
}
float4 detail(Layer i)
{
    float4 result=0;
    int k=i.part;
    float2 p=i.at,a=i.light.xy;
    if(k==1)
    {
        result=samplePage(_Objects,a,2.32);
        result.rgb=(result.rgb*.49+float3(.62,.75,.895))*cloudCover();
    }
    else if(k<=4)
    {
        result=samplePage(_SkyLayer,a,2.041);
        result.rgb*=k==2?float3(.31,.465,.68):float3(.136,.268,.531);
        result.a*=i.light.z*feather(i.uv)*(k==2?smoothstep(296,392,p.x):1);
    }
    else if(k<=7)
    {
        result=k==6?samplePage(_Accent,a,1.18):samplePage(_Canopy,a,1.21);
        result.rgb*=float3(.48,.71,.94)*i.light.z;
        float rim=1-(k==6?samplePage(_Accent,a-float2(.004,.003),1.71).a:samplePage(_Canopy,a-float2(.001,.004),1.71).a);
        if(k==6) result.a*=1-smoothstep(.748,.94,i.uv.y);
        result.rgb+=float3(.018,.043,.068)*rim*cloudCover();
        result.rgb*=1-.36*soft(p-float2(254,92),float2(191,80));
    }
    else if(k==8)result=waterPlane(p);
    else if(k<=12)
    {
        float2 q=i.uv*2-1;
        float halo=exp2(-dot(q,q)*4.28)*(.081+.023*sin(1.97*tm+2.1*k))*i.light.z*feather(i.uv);
        result=float4(.027,.648,.975,halo);
    }
    else if(k<=22)
    {
        result=samplePage(_Objects,a,3.27);
        result.rgb*=float3(.82,.71,.61)*(.519+.56*i.light.z);
        result.rgb+=float3(.423,.151,.023)*i.light.z*bell((i.uv.y-.156)/.257);
    }
    else if(k==23||k==24)
    {
        result=samplePage(_Objects,a,3.71);
        result.rgb*=float3(.832,.918,.95)*(.91+.21*i.light.z);
    }
    else if(k==25||k==26)
    {
        float flare=bell((frac(tm/7.64+.141)-.58-.052*(k-25))/.035);
        result=glint(i.uv,float3(1,.912,.553),flare*.71+pulse*.62,-.311);
    }
    else if(k==27)
    {
        float2 q=(i.uv-.5)*2;
        float fall=soft(q,float2(.319,.621))+.3*soft(q,float2(.819,.93));
        result=float4(.39,.814,1,fall*i.light.z);
    }
    else if(k==28)
    {
        float2 q=i.uv*2-1;
        float v=saturate(.5+.5*q.y);
        float sway=sin(6*v-4*tm);
        float stripe=.42*bell((q.x-.19*sway)/.094)+.68*bell((q.x+.23*sway)/.22);
        float sweep=bell((v-.71+_Action.x*.89)/.316);
        float alpha=bell(q.x/.55)*band(v,0,.22,.79,1)*(.07+.24*stripe+.41*stripe*sweep);
        result=float4(.072,.756,1,alpha*pulse);
    }
    return result;
}
