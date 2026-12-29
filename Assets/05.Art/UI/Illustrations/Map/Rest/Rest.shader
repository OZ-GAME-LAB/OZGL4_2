Shader "Hidden/GameLab/Illustration/Rest" {
  Properties {
     _Source ("Source", 2D) = "white" {}
     _Seconds ("Time", Float) = 0
     _Period ("Period", Float) = 12
     _Tile ("Source UV", Vector) = (0,0,1,1)
     
 _Plate ("_Plate", 2D) = "white" {}
 _Kettle ("_Kettle", 2D) = "white" {}
 _Details ("_Details", 2D) = "white" {}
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
    sampler2D _Plate;
sampler2D _Kettle;
sampler2D _Details;

    sampler2D _Source;
float4 _InspectView;
float _Seconds, _Period;
float4 _Tile;
#define tm (_Seconds)
#define cycle (_Seconds / _Period)
#define turn (6.283185307179586 * cycle)
static const float2 ART = float2(1080.0, 600.0);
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

    // Rest, positions in the 1080 x 600 RunMapVista tile, positive y down.
// Tripod, stake and stones are planted. A plate restores the path formerly
// hidden by the iron, the steam and the upper fire. The original crossed
// logs are drawn back over moving flames. Wind reaches foliage before smoke.
// The same fire pulse reaches the iron, embers, stone faces and tent.
static const float2 hearthEye = float2(582.9,276.4);

float2 hearthRoll(float2 q, float a) {
    float c=cos(a), s=sin(a);
    return float2(c*q.x-s*q.y,s*q.x+c*q.y);
}
float hearthOval(float2 p, float2 center, float2 radius) {
    float2 q=(p-center)/radius;
    return saturate(1-dot(q,q));
}
float hearthPuff(float t, float startT, float widthT) {
    float d=abs(frac((t-startT)/12+.5)-.5)*12;
    return 1-smoothstep(0,widthT,d);
}
float hearthGust(float t) {
    return hearthPuff(t,1.85,1.36)+.74*hearthPuff(t,7.48,1.67);
}
float hearthWind(float t) {
    return .24+.14*sin(t*1.570796)+.2*cos(t*1.04719755)+.82*hearthGust(t);
}
float hearthHeat() {
    return .43+.27*hearthGust(tm-.1)+.12*sin(turn*9+.6*sin(turn*5))+
        .075*sin(turn*19+.28)+.086*sin(turn*29+sin(turn*3))+.048*cos(turn*43);
}
float kettleAngle() {
    // A small heavy pendulum. It lags, then travels back past equilibrium.
    return -.032*hearthGust(tm-.38) + sin(turn*7-1.25)*(.018+.036*hearthGust(tm-1.22))+.008*sin(turn*4);
}
float hearthBell() {
    return -.14*hearthGust(tm+.1)+(.048+.155*hearthGust(tm-.48))*sin(turn*13+.5)
           +.022*sin(turn*17);
}
float2 quietCamp(float2 q) {
    // Leaf clusters blow out from the branch, never the trunk or the edge.
    float2 p=q*ART;
    float upper = hearthOval(p,float2(655,64),float2(184,73));
    float leftBough = hearthOval(p,float2(302,65),float2(80,69));
    float rightBough = hearthOval(p,float2(883,200),float2(97,128));
    float bush = hearthOval(p,float2(276,336),float2(69,85));
    float b=hearthWind(tm-.0012*(p.x-540));
    float flutter=sin(turn*5-p.x*.041+p.y*.036);
    float2 sway=float2(7.4*b+1.6*flutter,2.8*b+1.7*sin(turn*4-p.x*.017));
    float2 shift=sway*(upper*1.19+leftBough*1.17+rightBough*1.25+bush*.91);
    float flap=hearthOval(p,float2(349,251),float2(45,106));
    shift+=flap*float2(4.9*hearthWind(tm)+2.2*sin(turn*6-p.y*.043),-.68*b);
    return p + shift*smoothstep(0,36,p.y);
}
float2 hearthFlames(int k,float2 uv,out float4 aux) {
    // Each sheet has a root fixed to a particular split in the crossed logs.
    float n=k-10;
    float footX=584, footY=469, heightF=70, widthF=53;
    if(k==10){footX=553;footY=464;heightF=64;widthF=56;}
    if(k==11){footX=613;footY=463;heightF=72;widthF=60;}
    if(k==12){footX=589;footY=467;heightF=101;widthF=76;}
    if(k==13){footX=534;footY=475;heightF=49;widthF=44;}
    if(k==14){footX=629;footY=474;heightF=51;widthF=47;}
    if(k==15){footX=562;footY=465;heightF=63;widthF=46;}
    if(k==16){footX=604;footY=468;heightF=58;widthF=44;}
    if(k==17){footX=582;footY=466;heightF=84;widthF=65;}
    if(k==18){footX=579;footY=461;heightF=52;widthF=57;}
    if(k==19){footX=581;footY=504;heightF=37;widthF=39;}
    float h=1-uv.y;
    float r=n*2.576+turn*(13+2*fmod(n,7.0))+sin(turn*3+n);
    float heat=hearthHeat(), breeze=hearthWind(tm-.24*h);
    float stretch=.75+.33*heat+.147*sin(r)+.083*sin(turn*35+n*1.67)+.098*cos(turn*9+.7*n);
    float lateral=.098*sin(turn*18+n*1.62-h*6.6)+.039*cos(turn*32+3*n-11*h);
    float side=(footX-584)*.28;
    float x=footX+h*(side*.59+heightF*(lateral+.213*breeze*h));
    x+=(uv.x-.5)*widthF*.72*(1+.27*cos(r-h*7)+.13*heat);
    float up=heightF*h*stretch;
    aux=float4(heat,fmod(n,2.0),n,h);
    return float2(x,footY-up);
}
float2 steamCurve(int k,float2 uv,out float4 aux) {
    // Continuous base stays at the moving opening. Steam is advected in
    // short curls and expands as it rises, leaving the right pole visible.
    float n=k-20;
    float u=1-uv.y;
    float v=frac(cycle*5+n*.2);
    float side=sin(n*3.7);
    float phase0=turn*3+n*1.22;
    float h=lerp(139,180,.5+.5*side);
    float z=(u-.27)*h+v*159;
    float f=saturate(z/267);
    float2 mouth=hearthEye+hearthRoll(float2(13*side,60),kettleAngle());
    float widthF=(.36+.78*f)*lerp(112,139,.5+.5*side);
    float x=mouth.x+sin(phase0-u*5.6+v*2.56)*(3+10*f);
    x+=f*(63+84*hearthWind(tm-1.48*f)+16*sin(n+turn*2));
    x+=13*f*sin(12*f+turn*-3+n*.5);
    x+=(uv.x-.5)*widthF;
    float y=mouth.y-z;
    if(k>=25){
        float a=k-25;
        float up=(u-.08)*115;
        float swirl=.6*sin(turn*4-7*u+a*2)+.75*sin(turn*2-5*u+a*1.4);
        x=mouth.x+(a-.5)*16+u*(22*hearthWind(tm-u*.58)+15*swirl)+(uv.x-.5)*(49+19*u);
        y=mouth.y-up;
        v=.33+.09*sin(turn*4+a*2.4);
        f=0;
    }
    aux=float4(v,f,n,0);
    return float2(x,y);
}

float2 hearthSparks(int k,float2 uv,out float4 aux) {
    float n=k-30;
    float seed0=frac(n*.7548777);
    float side=sin(n*2.397);
    float age=frac(cycle*(5+floor(seed0*6))+seed0*4.7);
    float surge=hearthGust(tm-.25-.94*age);
    float reach=lerp(56,172,seed0)+65*surge;
    float scale=lerp(.61,1.21,frac(.38+n*.579));
    float z=age*reach;
    float lean=hearthWind(tm-age*.65);
    float x=582+side*(38+42*age)+z*(.10+.45*lean)*age;
    x+=5*age*sin(n+age*15);
    float y=461-z;
    float shine=smoothstep(.01,.14,age)*(1-smoothstep(.48,.96,age));
    shine*=.84+.16*cos(turn*21+n);
    if(k>=38) shine*=surge;
    aux=float4(shine,age,scale,0);
    float2 q=(uv-.5)*float2(4.5,10)*scale;
    return float2(x,y)+hearthRoll(q,.23*side+.58*lean*age+.48*cos(n+age*15));
}
float2 windLeaf(int k,float2 uv,out float4 aux) {
    float n=k-60;
    float dropped=.2,root=283,top0=54,widthF=24,reach=237,duration=5.8,end0=460;
    if(k==61){dropped=1.35;root=635;top0=41;widthF=32;reach=263;duration=5.1;end0=489;}
    if(k==62){dropped=6.26;root=495;top0=98;widthF=18;reach=274;duration=4.24;end0=391;}
    if(k==63){dropped=7.96;root=236;top0=292;widthF=27;reach=158;duration=2.8;end0=498;}
    if(k==64){dropped=10.68;root=844;top0=215;widthF=17;reach=147;duration=3.95;end0=392;}
    if(k==65){dropped=6.9;root=882;top0=139;widthF=21;reach=77;duration=4.33;end0=484;}
    float a=saturate(frac((tm-dropped)/12)*12/duration);
    float drift=6.2831853*a*(1.4+frac(n*.36));
    float rise=sin(drift+n)*sin(3.14159265*a);
    float2 q=float2(root+reach*(.78*a+.22*(a*(2-a)))+rise*(53+7*n),
                    lerp(top0,end0,a)+23*sin(2*drift)*sin(3.14159265*a));
    float angle0=.66*drift+1.22*cos(drift)+.88*n;
    float twist=sin(drift*1.6+n);
    float2 cell=uv-.5;
    cell.y+=.27*cell.x*cell.x*cos(drift*2);
    cell.x*=.18+abs(twist)*.82;
    float shade=.82+.31*twist+.048*n;
    float fade=smoothstep(0,.12,a)*(1-smoothstep(.82,1,a));
    aux=float4(fade,shade,fmod(n,2.0),n);
    return q+1.36*widthF*hearthRoll(cell,angle0);
}

float2 placeArt(int k,float2 uv,out float4 aux) {
    float2 atPos=0;
    aux=0;
    if(k==0) atPos=quietCamp(uv);
    else if(k==1) {
        float2 local=float2(-21,-2)+uv*float2(42,53);
        atPos=float2(425,184)+hearthRoll(local,hearthBell());
    }
    else if(k==2) atPos=float2(470,440)+uv*float2(217,74);
    else if(k==3) atPos=float2(568,248)+uv*float2(32,40);
    else if(k==4) {
        // Flatten the bail in the static pose to match the old hanging height.
        // After fitting, both handle and iron share a single rotation.
        float py=lerp(22,1227,uv.y);
        float2 local=float2((uv.x-.5)*146,(py-78)*.113+.042*max(0,py-559));
        atPos=hearthEye+hearthRoll(local,kettleAngle());
    }
    else if(k<20) atPos=hearthFlames(k,uv,aux);
    else if(k<30) atPos=steamCurve(k,uv,aux);
    else if(k<60) atPos=hearthSparks(k,uv,aux);
    else atPos=windLeaf(k,uv,aux);
    return atPos;
}

float bellCut(float2 p) {
    float q=p.y-184;
    float r=lerp(4.7,9.4,smoothstep(0,17,q))+lerp(0,4.7,smoothstep(25,39,q));
    r+=1.6*smoothstep(36,39,q);
    float side=abs(p.x-425+.07*cos(q*.4));
    return (1-smoothstep(r-.7,r+.5,side))*smoothstep(-1,1,q)*(1-smoothstep(42,44,q));
}

float2 hearthStone(float2 p,float2 center,float2 radius,float2 light0) {
    float2 q=(p-center)/radius;
    float2 dir=normalize(light0-center);
    float w=saturate(1-dot(q,q));
    float weight=smoothstep(0,.25,w);
    float face=saturate(dot(q,dir)+.19);
    float sunbreak=weight*face*face*(.76+.24*saturate(-q.y));
    float2 back=(p-center+dir*float2(4,8))/radius;
    float hill=saturate(1-dot(back,back));
    float rear=hill*(1-smoothstep(-.69,.04,dot(q,dir)));
    return float2(sunbreak,rear);
}

float3 heatOnGround(float3 rgb,float2 p,float powerF) {
    float2 d=p-float2(580+12*hearthWind(tm),438);
    float fire=hearthOval(d,0,float2(216,147));
    float stones=hearthOval(d,float2(0,36),float2(169,67));
    float heat=powerF-.28;
    float near0=fire*fire+stones*.44;
    float recess=1-smoothstep(475,509,p.y)*smoothstep(31,72,abs(d.x));
    float shine=near0*(.15+heat)*recess;
    rgb*=1+float3(1.19,.46,.07)*shine;
    rgb+=float3(.052,.011,.0009)*near0*powerF*recess;
    if(p.y>448 && p.y<552 && p.x>404 && p.x<771) {
        float2 ember=float2(582+17*hearthWind(tm)+11*sin(turn*12),455-18*powerF);
        float2 n=hearthStone(p,float2(468,490),float2(39,27),ember)
                +hearthStone(p,float2(537,514),float2(46,32),ember)
                +hearthStone(p,float2(608,515),float2(37,27),ember)
                +hearthStone(p,float2(690,499),float2(47,32),ember);
        float strength=(.20+powerF)*(.78+.22*hearthWind(tm));
        rgb*=1-.43*n.y;
        rgb+=n.x*strength*float3(.37,.107,.012)*(.44+1.2*rgb.r);
    }
    return rgb;
}

float4 forestFloor(Layer f) {
    float2 p=f.uv*ART;
    float3 rgb=original(f.uv).rgb;
    if(p.x>455 && p.x<785 && p.y>60 && p.y<470) {
        // Reconstruct only the occluded area. The original ropes and poles
        // stay in their exact positions including both feet of the tripod.
        float arm=590.5+.421*(p.y-201);
        float innerL=569-.58*(p.y-208);
        float interior=smoothstep(innerL+1,innerL+5,p.x)*(1-smoothstep(arm-5,arm,p.x));
        float hanging=smoothstep(213,261,p.y)*interior*smoothstep(455,481,p.x);
        float hanger=1-smoothstep(7.8,10,abs(p.x-581.3));
        hanging*=1-hanger*(1-smoothstep(260,273,p.y));
        float floorY=426+15*saturate(1-abs(p.x-582)*.018);
        hanging*=1-smoothstep(floorY,floorY+9,p.y);
        float3 cover=inkLod(_Plate,(p+float2(17,0))/ART,1.43).rgb;
        float plume=hearthOval(p,float2(675,210),float2(82,145));
        plume=smoothstep(0,.52,plume)*smoothstep(arm+24,arm+35,p.x)*smoothstep(98,162,p.y);
        float m=max(hanging,plume);
        float veil=.15*hearthOval(p,float2(610,254),float2(144,156));
        rgb=lerp(rgb,lerp(cover*float3(.91,.99,1.07),float3(.53,.368,.245),veil),m);
        // The old painted fire and the pale veil over the right pole would
        // otherwise remain in the background when those layers are hidden.
        float veilOnPole=hearthOval(p,float2(639,273),float2(40,58));
        rgb*=1-.41*veilOnPole*smoothstep(arm-5,arm+3,p.x)*(1-smoothstep(arm+19,arm+27,p.x));
    }
    if(p.x>496 && p.x<674 && p.y>416 && p.y<504) {
        float zone=hearthOval(p,float2(581,458),float2(82,43));
        float coalMask=smoothstep(.014,.32,zone);
        float3 cooled=inkLod(_Plate,(p-float2(24,4))/ART,1.48).rgb;
        float3 light0=float3(.164,.035,.003)*hearthHeat()*zone;
        rgb=lerp(rgb,cooled*.98+light0,coalMask);
    }
    if(abs(p.x-425)<18 && p.y>182 && p.y<230) {
        float bellGap=(1-smoothstep(15,17,abs(p.x-425)))*smoothstep(183,188,p.y)*(1-smoothstep(226,230,p.y));
        rgb=lerp(rgb,original((p+float2(0,52))/ART).rgb,saturate(bellGap*1.5));
    }
    float b=hearthWind(tm);
    float light0=hearthOval(p,float2(314,183),float2(142,140));
    float2 g=p+float2(-15*b,9*b);
    float dappling=sin(.068*g.x+.042*g.y)+.63*sin(.11*g.y-.039*g.x)+.38*sin(.157*g.x);
    rgb*=1+light0*(smoothstep(.19,1.7,dappling)-.56)*float3(.28,.22,.13);
    return float4(heatOnGround(rgb,p,hearthHeat()),1);
}

float4 kettleShade(Layer f) {
    float2 texel=float2(625+(f.uv.x-.5)*866,lerp(22,1227,f.uv.y));
    float4 col=inkLod(_Kettle,texel/1254,3.17);
    if(texel.y<585){
        float2 normal=normalize((texel-float2(625,563))*float2(1.42,1));
        float4 plus0=inkLod(_Kettle,(texel+normal*6.1)/1254,2.6);
        float4 minus0=inkLod(_Kettle,(texel-normal*6.1)/1254,2.6);
        float4 wider=plus0.a>minus0.a?plus0:minus0;
        col=lerp(col,wider*(float4(.83,.71,.62,1)),saturate(wider.a-col.a));
    }
    col.a=saturate(col.a*1.33);
    float heat=hearthHeat();
    float hot=smoothstep(875,1178,texel.y);
    float rim=hearthOval(texel,float2(618,635),float2(376,35));
    float under=hearthOval(f.at,float2(580+11*hearthWind(tm),432),float2(65,47));
    float3 baseShade=float3(1.25,.98,.81);
    col.rgb*=baseShade*(1+float3(1.69,1.20,.61)*hot*(heat-.29));
    col.rgb+=float3(.67,.163,.023)*under*under*(heat+.14);
    float ripple=.52*cos(texel.x*.082-turn*8+sin(turn*3));
    col.rgb+=float3(.21,.121,.043)*rim*heat*(1+ripple);
    return col;
}

float4 overWood(float2 p) {
    // Top silhouettes of two charred logs with a glowing wedge in between.
    float x=p.x-585;
    float upperY=451+.22*abs(x)+.82*sin(x*.22)+.45*sin(x*.61);
    float lowY=474+.22*abs(x)-10*smoothstep(0,20,abs(x));
    float wood=(1-smoothstep(66,86,abs(x)))*smoothstep(upperY-1,upperY+1,p.y);
    wood*=1-smoothstep(lowY-3,lowY+5,p.y);
    float3 rgb=heatOnGround(original(p/ART).rgb,p,hearthHeat());
    float line0=1-smoothstep(0,6,abs(p.y-upperY));
    rgb+=float3(.39,.093,.012)*hearthHeat()*line0;
    return float4(rgb,wood);
}

float4 frontFlame(Layer f) {
    float2 st=f.uv;
    st.x=lerp(st.x,1-st.x,f.aux.y);
    float edge=min(min(st.x,1-st.x),min(st.y,1-st.y));
    float4 col=inkLod(_Details,(float2(149,4)+st*float2(333,600))/1254,3.15);
    float t=f.aux.x;
    float n=f.aux.z;
    float intensity=.95+.30*t+.17*cos(turn*16+n*4.7);
    col.rgb*=float3(1.35,1.35,1.07)*intensity;
    float base0=hearthOval(st,float2(.5,.68),float2(.36,.30));
    float body=.43*base0*base0;
    col.rgb=lerp(col.rgb,float3(1.8,1.01,.33),body);
    col.a=saturate(col.a*1.19+body)*smoothstep(0,.054,edge);
    // The central orange core rises through the painted outer tongues.
    // The narrow tips pinch off at different heights, then fade to amber.
    float h=1-st.y;
    float phase0=turn*(10+fmod(n,5.0))+2.413*n;
    float curl=.067*sin(phase0-9*h)+.036*sin(turn*17-13*h+n);
    float bend=(.38+h)*curl;
    float narrow=saturate(1-h/.95);
    float w=(.11+.12*narrow)*sqrt(narrow)*(.81+.22*sin(phase0-11*h));
    float dist=abs(st.x-.5-bend);
    float seed=(1-smoothstep(w*.33,w+.034,dist))*smoothstep(.075,.24,h)*(1-smoothstep(.69,.94,h));
    float3 fireGold=lerp(float3(1.6,.85,.25),float3(1.12,.17,.011),smoothstep(.39,.83,h));
    col.rgb=lerp(col.rgb,fireGold,.65*seed);
    col.a=saturate(col.a*(.79-.23*h)+.71*seed);
    if(f.part==19) col.a*=.33;
    if(f.part==17) col.a*=.95;
    return col;
}

float4 stewMist(Layer f) {
    float2 st=f.uv;
    if(fmod(f.aux.z,2.0)>.5) st.x=1-st.x;
    float v=f.aux.x;
    float4 w=inkLod(_Details,(float2(666,1)+st*float2(501,613))/1254,2.22);
    float a=w.a*smoothstep(.01,.24,v)*(1-smoothstep(.58,.99,v));
    a*=smoothstep(0,.17,st.y)*(1-smoothstep(.89,1,st.y));
    a*=1-smoothstep(.70,1,f.aux.y);
    a*=.237+.059*cos(turn*4+f.aux.z);
    if(f.part>=25) a*=.87+.27*sin(turn*6+f.aux.z*2.5);
    w.rgb=lerp(w.rgb,float3(.945,.72,.51),.49);
    return float4(w.rgb,a);
}
float4 paintArt(Layer f) {
    float4 shading=0;
    int k=f.part;
    float2 p=f.at;
    if(k==0) shading=forestFloor(f);
    else if(k==1) {
        float2 rest=float2(404,182)+f.uv*float2(42,53);
        float3 rgb=original(rest/ART).rgb;
        float glint=hearthOval(rest,float2(425+38*hearthBell(),217),float2(4,7));
        shading=float4(rgb+float3(.31,.19,.057)*glint,bellCut(rest));
    }
    else if(k==2) shading=overWood(p);
    else if(k==3) {
        float hook=1-smoothstep(4,6,abs(p.x-584.7));
        hook*=1-smoothstep(280,283,p.y);
        shading=float4(original(p/ART).rgb,hook);
    }
    else if(k==4) shading=kettleShade(f);
    else if(k<20) shading=frontFlame(f);
    else if(k<30) shading=stewMist(f);
    else if(k<60) {
        float2 d=(f.uv-.5)*2;
        float fade=saturate(1-dot(d,d));
        shading=float4(float3(1.85,.68,.100)*lerp(1.38,.74,f.aux.y),fade*fade*f.aux.x);
    }
    else {
    float2 st=lerp(float2(34,635)+f.uv*float2(576,584),
                   float2(620,622)+f.uv*float2(600,601),f.aux.z);
    float4 leaf=inkLod(_Details,st/1254,3.75);
    leaf.rgb*=f.aux.y*float3(1.27,1.19,1.08);
    leaf.a*=f.aux.x;
    shading=leaf;
    }
    return shading;
}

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
