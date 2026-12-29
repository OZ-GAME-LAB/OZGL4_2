// Depth order: plate, two cloud planes, branching discharge, cloth, oak, cast and kit.
// The grid uses 1672 x 941 design coordinates with gravity along positive Y.
float4 lampAt(int k)
{
    if(k==40)return float4(188,338,77,0);
    if(k==41)return float4(451,358,57,0);
    if(k==42)return float4(453,426,53,0);
    return float4(1519,238,88,39);
}

float wind(float t)
{
    // Gusts arrive at the canopy and pass the traveller before reaching the pass.
    return .66*sin(1.53*t)+.38*sin(2.36*t+.7)+.16*sin(3.71*t+.41)+.35*sin(t*.693);
}
float clearingLight(float t)
{
    return .51+.228*sin(1.13*t-1.1)+.145*sin(2.09*t+.321)+.104*cos(3.043*t);
}
float2 oakWind(float2 p)
{
    float reach=saturate((p.x-47)*.00131);
    float top=1-smoothstep(72,467,p.y);
    float tip=top*smoothstep(.08,.81,reach);
    float t=tm-.00093*p.x-.00092*p.y;
    float g=wind(t);
    float rattle=sin(t*4.31-.047*p.x+.037*p.y)*sin(t*1.9+.049*p.y);
    float2 hinge=float2((2.7+4.6*reach)*g,reach*10.4*wind(t-.11))*top;
    float2 foliage=float2(1.76*rattle+2.7*sin(t*2.68-.035*p.y),2.29*rattle+2.34*cos(2.36*t+p.x*.029));
    return hinge+tip*foliage;
}

// One discharge and one dim return stroke. The interval and the route change between storms.
float3 storm()
{
    float t=fmod(tm,38.7);
    float eventId=step(10,t)+step(24,t);
    float dt=t-(eventId<.5?4.61:eventId<1.5?16.18:31.92);
    float inside=.42*bell((dt+.196)/.122)+.73*bell((dt-.098)/.213)+.18*bell((dt-.431)/.52);
    float strike=bell(dt/.067)+(eventId==1?.22:.47)*bell((dt-.168)/.048);
    return float3(inside,strike,eventId);
}
float2 dischargeOrigin(float seed)
{
    return float2(seed==0?1277:seed==1?1196:1311,seed==0?50:seed==1?87:39);
}
float jagged(float t,float id)
{
    // Deterministic displacement keeps the bolt still while its emission fades.
    return 11*sin(t*12.1+id)+6.7*sin(t*33.6-id*2)+3.6*sin(t*87.7+id*4)+2.27*sin(t*197.6-id*11.3);
}
float2 trunkArc(float t,float id)
{
    return dischargeOrigin(id)+float2((id==1?54:-89)*t+jagged(t,3.3*id),264*t);
}
float2 discharge(int k,float2 uv,out float4 light)
{
    float3 f=storm();
    float n=k-2,t=uv.y;
    float2 pos=trunkArc(t,f.z);
    if(k>2)
    {
        float mark=(k==3?14:k==4?36:k==5?48:24)/87.;
        float signX=(k&1)==0?1:-1;
        float span=k==3?69:k==4?101:k==5?52:47;
        pos=trunkArc(mark,f.z)+float2(signX*span*t+min(t*7,1)*.49*jagged(t,f.z+n),span*t*1.02);
    }
    float gate=smoothstep(.01,.12,t)*(1-smoothstep(.71,.95,t));
    light=float4(f.y*gate*(k==2?1:.6651),k==2?1:.6,0,0);
    // Collapse unused strips until the next strike.
    return f.y>.001 ? pos+float2((uv.x-.5)*24,0):float2(-5,-5);
}
float skyCut(float2 p,float3 c)
{
    // The fire and the crenellations are in front of the new sky.
    float x=p.x,y=p.y;
    float tower=lerp(322,278,saturate((x-1159)/37))-17*smoothstep(1205,1232,x)
              -28*smoothstep(1261,1276,x)-21*smoothstep(1295,1309,x)
              +64*smoothstep(1351,1359,x)-39*smoothstep(1366,1375,x)
              +35*smoothstep(1393,1444,x)-12*smoothstep(1462,1501,x)
              -113*smoothstep(1542,1549,x)-23*smoothstep(1548,1573,x)+26*smoothstep(1618,1672,x);
    float wall=1-smoothstep(tower-8,tower+2,y);
    float hue=smoothstep(-.002,.026,c.b-c.r*.89);
    float clearSky=smoothstep(1141,1190,x)*(1-smoothstep(tower-28,tower-17,y));
    // Let the clouds show through the smoke without cutting a hard silhouette into the sky.
    float halo=soft(p-float2(1519,231),float2(30,36));
    float hot=smoothstep(.022,.271,c.r-c.b);
    float above=band(x,1477,1489,1542,1547)*band(y,144,174,224,238);
    hue=lerp(hue,1,clearSky);
    hue=lerp(hue,1-max(.34*halo,hot),above);
    float staffFoot=(1-smoothstep(6.2,9.3,abs(x-1432.8-y*.186)))*(1-smoothstep(261,267,y));
    hue=max(hue,staffFoot);
    float distant=smoothstep(934,1115,x)*(1-smoothstep(172,331,y)*(1-smoothstep(1165,1233,x)));
    return wall*distant*hue;
}
float3 backScene(float2 p)
{
    float3 original=art(p);
    float slope=band(p.x,653,691,1023,1072)*band(p.y,188,216,724,769);
    float trunk=1-smoothstep(124,175,p.x);
    trunk=max(trunk,band(p.y,221,258,295,321)*(1-smoothstep(205,238,p.x)));
    float canopy=1-smoothstep(614,824,p.x);
    float high=(1-smoothstep(153,226,p.y))*canopy;
    float clearing=max(high,trunk*(1-smoothstep(392,502,p.y)));
    float pole=band(p.x,1381,1407,1495,1504)*band(p.y,16,36,258,268);
    float blend=max(max(slope,clearing),pole);
    float3 ground=cleanPlate(p);
    float weeds=soft(p-float2(865,414),float2(235,196));
    ground=lerp(ground,float3(.052,.047,.045),.34*weeds);
    ground*=1-.20*clearing-.30*weeds-.32*soft(p-float2(69,421),float2(101,41))-.39*soft(p-float2(849,709),float2(275,92));
    return lerp(original,ground,blend);
}
float4 overcast(float2 p)
{
    float2 q=(p-float2(890,0))/float2(805,380);
    float2 baseUv=float2(q.x*.735+.134,q.y*.878+.025);
    float phase=.132*tm;
    float2 farUv=baseUv+float2(-.12*sin(phase),.031*sin(.82*phase));
    float3 farCloud=samplePage(_SkyLayer,farUv,.85).rgb;
    float2 closeUv=float2(.825-q.x*.64+.147*cos(phase*1.86+1.4),.23+q.y*.69+.051*sin(phase*1.31));
    float3 nearCloud=samplePage(_SkyLayer,closeUv,1.18).rgb;
    float shadow=1-smoothstep(.034,.26,nearCloud.r);
    float3 color=lerp(farCloud,nearCloud,.48*shadow)*float3(.943,.96,.99);
    float3 f=storm();
    float2 epicentre=dischargeOrigin(f.z);
    float cloud=soft(p-epicentre,float2(153,101));
    float spine=soft(p-epicentre-float2(-24,65),float2(52,149));
    color+=float3(.36,.483,.94)*(.32*cloud*f.x+.83*f.y*spine)*(.24+2*farCloud.g);
    color+=float3(.036,.053,.1)*soft(p-float2(1215,283),float2(202,94));
    color*=1-.481*soft(p-float2(1483,86),float2(127,59));
    return float4(color,skyCut(p,backScene(p)));
}

float inhale(float t) {return sin(1.763*t)+.16*sin(3.526*t+.76);}
float choice(float t)
{
    // Long looks down each road, a pause at centre and very restrained input tracking.
    float gaze=smoothstep(.22,.78,sin(.682*t-.513))-smoothstep(.23,.87,-sin(.682*t-.513));
    return .74*gaze+.51*focus;
}
float2 torso(float2 a)
{
    float breath=inhale(tm);
    float lean=choice(tm);
    float body=1-smoothstep(514,1350,a.y);
    float shoulder=1-smoothstep(230,686,a.y);
    float iris=1-smoothstep(64,246,a.y);
    float hip=.92*sin(tm*.903)+3.33*lean;
    float2 p=float2(823,709)+(a-float2(509,1500))*float2(.328,.33);
    p+=float2(body*hip+shoulder*(3.11*lean+.94*sin(1.55*tm)), -shoulder*(2.76*breath+.91*abs(lean)));
    p.x+=iris*4.4*choice(tm-.19);
    p.x+=shoulder*.041*lean*(p.x-823);
    float hem=band(a.y,536,705,743,794)*smoothstep(10,169,abs(a.x-508));
    p+=hem*float2(3.3,2.15)*wind(tm-.41-.0026*a.x);
    return p;
}
float2 arm(float2 a,bool right)
{
    float lookAt=choice(tm-.184);
    float breath=inhale(tm-.28);
    float2 pivot=right?float2(753,276):float2(216,276);
    float2 armBase=torso(right?float2(617,276):float2(402,276));
    float2 elbow=right?float2(788,493):float2(211,505);
    float swing=.028*breath-.024*lookAt;
    float upper=right?-.163+swing:.121-.97*swing;
    float fore=.046*sin(tm*1.357+(right?.54:1.5))+.033*lookAt;
    float hold=band(fmod(tm,12.6),5.18,5.67,6.04,6.91);
    fore+=hold*(right?-.124:.084);
    float2 v=a;
    if(right)
    {
        // The weapon and its glint share the same wrist, so its blade remains rigid.
        float2 wrist=float2(854,683);
        float flick=.071*sin(1.453*tm-.41)-.03*lookAt-.065*hold;
        v=lerp(a,wrist+rot(a-wrist,flick),smoothstep(614,693,a.y));
    }
    float bend=right?smoothstep(408,525,a.y):smoothstep(367,471,a.y);
    v=lerp(v,elbow+rot(v-elbow,fore),bend);
    return armBase+rot((v-pivot)*(right?.377:.348),upper);
}

// Preserve the geometry of a forged blade. Only the hand supplies a translation and rotation.
// The blade, quillons, grip, pommel and moving highlight all use this one local frame.
float2 sword(float2 v)
{
    float2 grip=arm(float2(855,716),true);
    float2 axis=normalize(arm(float2(885,786),true)-grip);
    return grip + axis*v.y + float2(axis.y,-axis.x)*v.x;
}
float handMask(float2 a)
{
    // The thumb goes behind the grip. The four fingers close over it.
    float x=a.x,y=a.y;
    float wrist=lerp(830,847,saturate((y-620)/38));
    wrist+=1.9*smoothstep(657,689,y);
    float opening=clamp(692+1.83*(x-833),690,705)-1.12*max(0,x-841);
    float finger=max(x-wrist,y-opening);
    float under=749-.825*(x-856)+1.98*max(0,x-875);
    float right=892-.46*max(0,y-722);
    return smoothstep(-1.42,1.42,min(min(under-y,right-x),max(finger,619-y)));
}

float4 swordInk(float2 v,float3 flash)
{
    float h=342+min(21.35,v.y)/.113+max(v.y-21.35,0)/.0925;
    float2 page=float2(362+v.x/.105,h)/float2(724,2172);
    float4 metal=samplePage(_Steel,page,3.04);
    float t=saturate((h-535)/1591);
    float ridge=abs(v.x);
    float width=(5.1-1.98*t-1.19*t*t*t)*(1-smoothstep(.927,1,t));
    float softEdge=clamp(fwidth(v.x)*.5625,.41,1.3);
    float blade=1-smoothstep(width-softEdge,width+softEdge,ridge);
    float mixIn=smoothstep(542,594,h);
    metal.a=lerp(metal.a,blade*(1-smoothstep(2114,2127,h)),mixIn);
    float contact=1-.69*bell((v.y-7.2)/8.4);
    float ambient=.795+.047*sin(tm*1.36+.71);
    metal.rgb*=float3(.923,.875,.844)*contact*ambient;
    float sheen=(.058+.39*flash.y+.09*flash.x)*(.26+.74*bell(v.x/.62));
    float bevel=(1-smoothstep(.16,.97,abs(width-ridge)))*(.17+.09*clearingLight(tm));
    metal.rgb+=(float3(.38,.62,.98)*sheen+float3(1,.84,.67)*bevel)*mixIn;
    return metal;
}

float2 pack(float2 a)
{
    float2 p=(a-float2(566,561))*float2(.1125,.116);
    float2 base=torso(float2(550,433));
    float tilt=-.042+.025*sin(1.26*tm-.33)+.032*choice(tm-.25);
    return base+rot(p,tilt)+float2(.89*sin(tm*1.69-.56),-1.38*inhale(tm-.19));
}
float2 locks(float2 a,float n,out float shine)
{
    float2 scalp=torso(float2(509,26));
    float2 v=(a-float2(300,25))*float2(.179,.171);
    float extension=saturate((a.x-261)/761);
    float lengthwise=saturate((a.y-144)/572);
    float w=saturate(.94*extension+.41*lengthwise);
    float t=tm-.69-1.05*w-.00051*a.y;
    float lift=wind(t);
    float wave=sin(2.73*t-.0051*a.x+.0036*a.y);
    v.y+=w*(-8.1-17.32*lift+6.6*wave)+n*w*5.81*sin(t*3.15+n);
    v.x+=w*(8.1*lift+3.3*wave+4.34*choice(t));
    v.y+=lengthwise*2.65*sin(2.07*t+a.x*.024);
    v.x+=lengthwise*2.69*cos(2.63*t+a.y*.021);
    shine=.956+.115*w*wave+.087*sin(.91*tm-.009*a.x);
    v.x+=lengthwise*3.1*choice(tm-.43);
    return scalp+rot(v,.017*inhale(tm)+.056*choice(tm-.22));
}


// The flagstaff is placed behind the parapet. The cloth uses the same crossbar.
// Keeping the whole assembly off the upper-right corner leaves space for the shared BackLink.
float2 standardBase(float2 coord)
{
    return float2(1385,253) + (coord-float2(1482,268))*.90;
}
float4 staff(float2 p,float3 flash)
{
    float3 c=cleanPlate(p);
    float warm=1-smoothstep(-.012,.009,c.b-c.r*.86);
    float trunk=1-smoothstep(3.52,5.85,abs(p.x-(1432.8+p.y*.186)));
    float crossbar=(1-smoothstep(3.74,5.2,abs(p.y-74.2+(p.x-1451)*.372)))*band(p.x,1401,1405,1493,1499);
    float wire=band(p.x,1415,1422,1480,1490)*band(p.y,49,52,104,122);
    float keep=max(max(trunk,crossbar),wire);
    float base=1-smoothstep(250.5,252.5,p.y+.32*(p.x-1478));
    float a=min(keep,warm)*base*smoothstep(35,39,p.y);
    return float4(c+float3(.058,.092,.17)*flash.y,a);
}

float2 place(int k,float2 uv,out float4 light)
{
    float2 result=0;
    light=0;
    if(k==1)result=lerp(float2(922,0),float2(1672,351),uv);
    else if(k<7)result=discharge(k,uv,light);
    else if(k==7)
    {
        float2 a=lerp(float2(1106,0),float2(1468,1024),uv);
        float s=(a.x-1178)/247;
        float v=saturate((a.y-29)/967);
        float2 rail=lerp(float2(1421,86),float2(1482,64),s);
        float t=tm-1.46-v*.89;
        float pressure=wind(t);
        float crease=sin(7.1*s-4.83*v+tm*2.83);
        float billow=sin(2.49*t-2.76*v+.86*s);
        float3 cloth=float3(rail+float2(0,.191*(a.y-23)),0);
        cloth+=float3(-13.8+17.6*pressure+13.2*billow+3.72*crease,-5.7*abs(pressure)-3.2*crease,
                      16.2*billow+8.6*crease)*v;
        cloth.x+=2.8*v*sin(4.82*t+9.3*s);
        light.xy=a/float2(1536,1024);
        light.z=1+v*(.25*crease+.124*cos(4.17*t+s));
        result=standardBase(rail+(cloth.xy-rail)*(727/(727-cloth.z)));
    }
    else if(k==25)
    {
        light.xy=lerp(float2(1398,31),float2(1500,259),uv);
        result=standardBase(light.xy);
    }
    else if(k==8)
    {
        float2 p=lerp(float2(-25,-21),float2(949,518),uv);
        result=p+oakWind(p);
        light.xy=uv;
    }
    else if(k<12)
    {
        bool shade=k==10;
        float2 a=float2(uv.x*1536,shade?lerp(519,1024,uv.y):uv.y*473);
        float2 v=a-float2(32,shade?932:413);
        float2 origin=k==9?float2(91,164):shade?float2(213,32):float2(438,27);
        float span=k==9?.232:shade?.335:.254;
        float t=tm-uv.x*.68-origin.x*.00126;
        float leaf=sin(4.43*t+6*uv.y+2.63*k)*sin(14.5*uv.x+.51*k);
        float drift=wind(t);
        float angle=(k==9?.236:shade?.315:.411)+.048*drift+.012*leaf;
        v=rot(v*span,angle);
        v+=float2(2.9*leaf+6.1*drift,3.99*leaf)*uv.x;
        result=origin+oakWind(origin)+v;
        light=float4(a/float2(1536,1024),.75+.15*drift+.122*leaf,0);
    }
    else if(k==12)
    {
        // Shadows on the path are made by the same canopy, in a different projection.
        float2 p=uv*float2(788,218)+float2(71,455);
        result=p+float2(.88,.38)*oakWind(float2(p.x,(p.y-455)*1.62));
        light.xy=uv;
    }
    else if(k==13)
    {
        float2 a=lerp(float2(237,0),float2(786,1536),uv);
        light.xy=a;
        result=torso(a);
    }
    else if(k==14||k==15)
    {
        float2 a=k==14?lerp(float2(12,250),float2(280,839),uv):lerp(float2(694,250),float2(954,770),uv);
        light.xy=a;
        result=arm(a,k==15);
    }
    else if(k==24)
    {
        light.xy=lerp(float2(-21,-36),float2(21,172),uv);
        result=sword(light.xy);
    }
    else if(k==16)
    {
        float2 a=lerp(float2(43,4),float2(1062,755),uv);
        result=locks(a,0,light.z);
        light.xy=a/float2(1536,1024);
    }
    else if(k==17)
    {
        float2 a=lerp(float2(29,0),float2(1081,1122),uv);
        light.xy=a;
        result=pack(a);
    }
    else if(k==18)
    {
        float2 a=lerp(float2(1131,309),float2(1362,975),uv);
        float2 anchor=pack(float2(945,574));
        float t=tm-.88-uv.y*.18;
        float swing=-.18-.218*wind(t)+.066*sin(t*4.5);
        result=anchor+rot((a-float2(1243,373))*.085,swing);
        light.xy=a/float2(1402,1122);
    }
    else if(k==19||k==20)
    {
        float2 a=k==19?lerp(float2(78,755),float2(953,858),uv):lerp(float2(62,858),float2(993,998),uv);
        light.xy=a/float2(1536,1024);
        float2 base=float2(298+uv.x*(k==19?731:628),lerp(k==19?184:242,k==19?468:572,1-(1-uv.x)*(1-uv.x)));
        base.y+=(a.y-(k==19?805:920))*.71;
        result=locks(base,k-18,light.z);
    }
    else if(k==21)
    {
        float u=frac(tm/6.8+.835);
        light.x=band(u,0,.04,.198,.266)*(.51+.67*clearingLight(tm-.33));
        float span=saturate(u/.257);
        result=sword(float2(-2.6+1.7*span,lerp(26,159,span)))+(uv-.5)*53;
    }
    else if(k==22)
    {
        light.x=bell((frac(tm/8.53+.13)-.88)/.044)+.11*saturate(-focus);
        result=arm(float2(82,604),false)+(uv-.5)*48;
    }
    else if(k==23)
    {
        // A cutout of the actual moving bough occludes the shafts.
        float2 p=lerp(float2(110,24),float2(818,598),uv);
        float offset=p.x-.615*p.y+64;
        float2 canopyPoint=float2(offset,117+.014*p.y);
        float2 slide=oakWind(canopyPoint);
        light.xy=(canopyPoint-slide+float2(25,21))/float2(974,539);
        light.z=clearingLight(tm);
        result=p;
    }
    else
    {
        float n=k-200;
        float age=frac(.36+n*.2361+tm/(9.7+1.58*fmod(n,3)));
        float h=sin(1.72*tm+n*2.86);
        float nearLeaf=fmod(n,3)==1?1:.52;
        float centre=33+frac(n*.639)*562;
        float2 p=float2(centre+172*age+32*h+13*wind(tm-n),age*660-56+14*sin(2.3*tm+n));
        float2 q=(uv-.5)*(k<203?30:43)*nearLeaf;
        float3 folded=float3(q,.26*abs(q.x)+.012*q.y*q.y);
        folded.xz=rot(folded.xz,.76*sin(tm*2.21+n)+tm*1.37+n);
        folded.yz=rot(folded.yz,.68*sin(1.78*tm+n));
        folded.xy=rot(folded.xy,2.35*n+1.1*h);
        light.xy=float2(.62+.3*cos(tm*1.8+n),band(age,0,.09,.75,.95)*(.42+.41*nearLeaf));
        result=p+folded.xy*370/(370-folded.z);
    }
    return result;
}


float headingShade(float2 p)
{
    return 1-.59*soft(p-float2(256,88),float2(219,80));
}
float3 landscape(float2 p)
{
    float3 c=backScene(p);
    float left=saturate(-focus),right=saturate(focus);
    float canopy=soft(p-float2(341,292),float2(293,339));
    float beam=p.x-.55*p.y-17*wind(tm-.5+p.y*.001);
    float d=bell((beam-216)/69)+.37*bell((beam-135)/12)+.31*bell((beam-259)/11);
    float sun=.416+.51*clearingLight(tm)+left*.37;
    c*=1+canopy*(-.035+.14*left+.081*sin(.92*tm+p.x*.014));
    c+=float3(.11,.067,.026)*canopy*d*sun;
    float fire=soft(p-float2(1518,238),float2(103,96));
    c+=float3(.137,.033,.008)*fire*(flicker(2.7)-.5+.52*right);
    float ridge=soft(p-float2(1307,273),float2(294,207));
    c+=float3(.014,.024,.049)*right*ridge;
    float3 f=storm();
    float diffuse=.114*f.x+.58*f.y;
    float stone=soft(p-float2(1295,277),float2(275,119));
    float ledge=soft(p-float2(1241,385),float2(231,104));
    c+=float3(.34,.53,1)*diffuse*(.039+c.g*2.93)*(stone+.3*ledge);

    // Soft contact at both soles, hardening towards the front, angled away from the sun.
    float2 shoe=p-float2(755,708);
    float2 shoeR=p-float2(891,708);
    float shadow=max(soft(shoe,float2(28,6)),soft(shoeR,float2(28,6)));
    shoe.y-=shoe.x*.234;
    shoeR.y-=shoeR.x*.234;
    float trail=soft(shoe-float2(104,0),float2(109,11))*smoothstep(-5,15,shoe.x);
    trail+=soft(shoeR-float2(104,0),float2(109,11))*smoothstep(-5,15,shoeR.x);
    float longShade=soft(p-float2(1016,754),float2(134,30));
    float shade=saturate(.88*shadow+.71*trail+.51*longShade);
    c=lerp(c,float3(.009,.005,.008),.936*shade);
    return c*headingShade(p);
}

float4 detail(Layer i)
{
    int k=i.part;
    float2 uv=i.uv,p=i.at,a=i.light.xy;
    float4 result=0;
    float3 flash=storm();
    [branch] if(k==1)result=overcast(p);
    else if(k<7)
    {
        float across=(uv.x-.5)*24;
        float x=across/(i.light.y*clamp(length(float2(ddx(across),ddy(across))),1,3.85));
        float hot=bell(x/.97);
        float shape=(hot+.33*bell(x/2.54)+.11*bell(across/6))*(1-smoothstep(9,12,abs(across)));
        float visible=skyCut(p,backScene(p));
        result=float4(lerp(float3(.51,.648,1),float3(.969,.993,1),hot),i.light.x*shape*visible);
    }
    else if(k==7)
    {
        result=samplePage(_Cloth,a,1.95);
        result.rgb*=i.light.z*1.2;
        float selvage=1-samplePage(_Cloth,a-float2(.009,.002),2.35).a;
        result.rgb+=float3(.22,.36,.784)*(.82*flash.y+.185*flash.x)*(.086+.75*selvage+.061*i.light.z);
    }
    else if(k==25)result=staff(a,flash);
    else if(k==8)
    {
        result=samplePage(_Canopy,a,.68);
        result.rgb*=headingShade(p)*lerp(.713,.422,smoothstep(97,502,p.y));
        result.rgb*=1+.081*sin(tm*1.21+.02*p.x);
        float baseY=p.y+8*sin(p.x*.064)+6*cos(p.x*.117);
        result.a*=1-smoothstep(378,493,baseY);
    }
    else if(k<=11)
    {
        result=samplePage(_Accent,a,k==10?1.21:1.69);
        result.rgb*=i.light.z*headingShade(p)*(k==10?.87:.81);
        result.a*=smoothstep(.025,.124,uv.x);
    }
    else if(k==12)
    {
        float opacity=samplePage(_Canopy,float2(.16+.842*uv.x,.045+.355*uv.y),4.01).a;
        result=float4(.029,.012,.023,opacity*feather(uv)*.32);
    }
    else if(k<=15)
    {
        result=samplePage(_Actor,a/float2(1024,1536),1.25);
        if(k==13 && (a.x<289 && a.y<831 || a.x>689 && a.y<734)) result=0;
        if(k==15)result.a*=handMask(a);
        float exposed=1-samplePage(_Actor,(a-float2(5,2))/float2(1024,1536),1.5).a;
        result.rgb*=float3(.91,.799,.768)*lerp(1,.681,smoothstep(1024,1500,a.y));
        result.rgb+=float3(.58,.26,.05)*exposed*lerp(1,.44,smoothstep(530,1500,a.y));
        if(k==13)
        {
            float coat=soft(a-float2(561,499),float2(208,189));
            result.rgb*=1-.67*coat;
        }
        result.rgb+=float3(.026,.051,.105)*flash.y*smoothstep(800,929,p.x);
    }
    else if(k==24)result=swordInk(a,flash);
    else if(k==17)
    {
        result=samplePage(_Objects,a/float2(1402,1122),2.64);
        [branch] if(a.y>189 && a.y<508 && a.x>461 && a.x<822)result.rgb=leatherEye(a,result.rgb);
        result.rgb*=float3(.872,.811,.773);
        result.rgb*=.64+.36*smoothstep(98,424,a.y);
    }
    else if(k==18)result=samplePage(_Objects,a,3.06);
    else if(k==16 || k==19 || k==20)
    {
        result=samplePage(_Cloth,a,2.12);
        float rim=1-samplePage(_Cloth,a-float2(.005,.002),2.6).a;
        result.rgb*=float3(1.123,.94,.891)*i.light.z;
        result.rgb+=float3(.49,.22,.087)*rim*(.7+.88*clearingLight(tm-.38));
        result.rgb+=float3(.156,.081,.036)*clearingLight(tm-.38)*bell((p.y-236-24*sin(tm*1.21)-.43*(p.x-830))/13);
        result.rgb+=float3(.085,.13,.22)*flash.y*smoothstep(814,933,p.x);
    }
    else if(k==23)
    {
        float open=1-samplePage(_Canopy,a,3.5+uv.y).a;
        float edge=p.x-.615*p.y;
        float scatter=soft(p-float2(363,169),float2(173,141));
        float reach=soft(p-float2(459,307),float2(220,212));
        float shaft=bell((edge-222)/98);
        float ray=.46*bell((edge-227)/15)+.72*bell((edge-278)/8)+.97*bell((edge-183)/34);
        float illum=scatter*(.108+.061*i.light.z)
             +(.045*shaft+.169*ray*reach)*open*(.39+.75*i.light.z);
        result=float4(float3(1,.674,.303),illum*feather(uv));
    }
    else if(k==22)result=glint(uv,float3(.46,.893,1),.74*i.light.x,.36);
    else if(k==21)result=glint(uv,float3(.91,.95,1),.93*i.light.x,-.455);
    else
    {
        float4 leaf=tex2Dlod(_Leaves,float4(float2(uv.x,1-uv.y)*.5+float2((k&1)==1?.5:0,0),0,1.45));
        leaf.rgb=float3(1,.477,.041)*max(.1,leaf.r)*i.light.x;
        leaf.a*=i.light.y;
        result=leaf;
    }
    return result;
}
