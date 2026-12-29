Shader "Hidden/GameLab/Illustration/Random" {
  Properties {
     _Source ("Source", 2D) = "white" {}
     _Seconds ("Time", Float) = 0
     _Period ("Period", Float) = 12
     _Tile ("Source UV", Vector) = (0,0,1,1)
     
 _Valley ("_Valley", 2D) = "white" {}
 _Corvid ("_Corvid", 2D) = "white" {}
 _Turning ("_Turning", 2D) = "white" {}
 _Autumn ("_Autumn", 2D) = "white" {}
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
    sampler2D _Valley;
sampler2D _Corvid;
sampler2D _Turning;
sampler2D _Autumn;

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

    // Wayfarer, map slot 1. Coordinates are pixels in the 1080 x 600 painting.
// Preserve the paper edge, road, arch and both boards in the original atlas.
static const float2 CR_HIGH = float2(536.0,144.6);
static const float2 CR_LOW  = float2(638.0,218.5);
static const float CR_TAU = 6.28318530718;
float crSeconds() {return frac(cycle)*_Period;}
float crCycle() {return frac(cycle)*CR_TAU;}
float2 crRot(float2 r, float a) {
    float s = sin(a), c = cos(a);
    return float2(c*r.x-s*r.y, s*r.x+c*r.y);
}
float crBell(float t, float a, float b, float c, float d) {
    return smoothstep(a,b,t)*(1.0-smoothstep(c,d,t));
}
float crSq(float t) {return t*t;}
// The bird can stand on either the crown of the post or the sloped top of the board.
float crTimber(float2 p) {
    float top = 142.6 + 0.50*max(0.0,abs(p.x-537.5)-5.0);
    float pole = min(29.5-abs(p.x-540.0), min(p.y-top,446.0-p.y));
    float left = min(33.0-abs(p.y-230.0+0.118*(p.x-403.0)),min(535.0-p.x,p.x-374.0-1.18*abs(p.y-235.0)));
    float right = min(32.6-abs(p.y-261.0+0.103*(p.x-538.0)),min(p.x-535.0,716.0-p.x-1.36*abs(p.y-243.0)));
    return smoothstep(-1.1,1.0,max(pole,max(left,right)));
}
float crDist(float2 p,float2 a,float2 b) {
    float2 d=b-a;
    return length(p-a-d*saturate(dot(p-a,d)/dot(d,d)));
}
float3 crOriginal(float2 p) {
    float3 rgb=original(p/ART).rgb;
    // Rebuild only the sky behind the original silhouette. Bound the left
    // corner of the crown separately so the tail does not smear over wood.
    if (p.x>447.0 && p.x<619.0 && p.y>35.0 && p.y<195.0) {
        float tail=1.0-smoothstep(13.0,25.0,crDist(p,float2(488,154),float2(522,121)));
        float chest=1.0-smoothstep(25.0,41.0,crDist(p,float2(522,120),float2(548,96)));
        float bill=1.0-smoothstep(13.0,27.0,crDist(p,float2(549,90),float2(574,87)));
        float m=max(tail,max(chest,bill));
        float roof = 143.3 + clamp((525.0-p.x)*.72,0.0,11.5);
        roof+=35.0*(1.0-smoothstep(498.0,511.0,p.x));
        m *= 1.0-smoothstep(roof-1.6,roof+.5,p.y);
        float2 q = (p-float2(535,90))*float2(1.48,1.53)+float2(780,109);
        float3 fresh = inkLod(_Valley,q/float2(1672,941),.59).rgb;
        rgb=lerp(rgb,fresh*float3(.985,.985,1.01),m);
    }
    return rgb;
}
// Moving, low-opacity light in the valley. The shape is broken by the grain
// in the original painting, and the post and the road in front stay clear.
float4 crAir(float2 p) {
    float w=sin(crCycle()-.52)*.54+sin(crCycle()*2.0-1.24)*.46;
    float x=p.x-.33*p.y-390.0-110.0*w;
    float u=p.x+.13*p.y+54.0*sin(crCycle()*2.0);
    float shafts=exp2(-crSq(x/77.0))+.61*exp2(-crSq((x-115.0)/29.0));
    float beam=shafts*crBell(p.y,43.0,112.0,343.0,501.0);
    float fog=exp2(-crSq((p.y-278.0+16.0*sin(u*.015)+7.0*sin(u*.039))/48.0));
    float brush=inkLod(_Valley,float2(.44+.00028*u,.16+p.y*.00027),1.5).g;
    float mask=crBell(p.x,180.0,307.0,672.0,822.0)*(1.0-crTimber(p));
    float haze = (.038+.019*cos(crCycle()-.26))*fog;
    float sun = (.054+.031*w)*beam;
    return float4(lerp(float3(.82,.58,.45),float3(1.0,.59,.23),saturate(beam)),mask*(sun+haze)*(.60+.93*brush));
}

// Pose is shared by all bones. The time of the return and the height of
// its arc differ from the outward hop. No frame-to-frame integration.
struct CrPose {
    float2 feet;
    float across;
    float airborne;
    float crouch;
    float turnFrame;
    float facing;
    float pitch;
    float neck;
    float open;
    float wave;
    float lift;
    float breath;
    float2 hip;
};
CrPose crPoseAt(float t) {
    CrPose r;
    float a=saturate((t-1.53)/.65), b=saturate((t-7.38)/.71);
    float f=a*(1.0-a), g=b*(1.0-b);
    r.across=lerp(a-b,smoothstep(0.0,1.0,a)-smoothstep(0.0,1.0,b),.24);
    float pivotA=saturate((t-5.33)/.26), pivotB=saturate((t-9.285)/.25);
    float pivot=pivotA*(1.0-pivotA)+pivotB*(1.0-pivotB);
    r.turnFrame=4.0*pivot;
    r.facing=1.0-2.0*(step(.5,pivotA)-step(.5,pivotB));
    r.airborne=crBell(t,1.53,1.65,2.04,2.17)+crBell(t,7.38,7.49,7.94,8.08);
    r.feet=lerp(CR_HIGH,CR_LOW,r.across)-float2(0,154.0*f+172.0*g+47.0*pivot);
    r.crouch = crBell(t,1.17,1.40,1.43,1.57)+crBell(t,7.00,7.25,7.28,7.43)
             + .88*crBell(t,2.14,2.25,2.27,2.51)+.87*crBell(t,8.05,8.16,8.18,8.39)
             + .47*crBell(t,5.12,5.29,5.32,5.43)+.44*crBell(t,9.10,9.25,9.28,9.37)
             + .41*crBell(t,5.56,5.65,5.67,5.83)+.38*crBell(t,9.51,9.60,9.62,9.78);
    float seek = crBell(t,.24,.53,.91,1.20)+.76*crBell(t,3.0,3.24,3.61,3.8)
               + .80*crBell(t,5.93,6.16,6.43,6.63)+.78*crBell(t,10.07,10.32,10.87,11.09);
    float liftHead=crBell(t,2.51,2.75,2.88,3.09)+crBell(t,6.53,6.75,7.21,7.43)+crBell(t,8.49,8.62,8.99,9.21);
    float dip=crBell(t,3.94,4.16,4.20,4.39)+.985*crBell(t,4.43,4.58,4.61,4.82);
    r.breath=sin(crCycle()*6.0-.73)*.75+sin(crCycle()*11.0)*.25;
    r.pitch=.16*seek+.16*r.crouch+.693*dip-.071*liftHead+.020*r.breath
           +.39*crBell(t,1.46,1.67,1.93,2.15)+.15*crBell(t,7.32,7.65,7.86,8.06);
    r.neck=.51*seek+.72*dip-.31*liftHead+.077*sin(crCycle()*4.0-.35)
          +.13*crBell(t,.66,.74,.79,.89)-.19*crBell(t,10.47,10.58,10.73,10.87);
    r.hip=float2(2.6*r.crouch+1.45*seek+1.6*dip,6.65*r.crouch+4.5*dip+.8*r.breath-1.2*r.airborne);
    r.open=crBell(t,1.41,1.68,2.09,2.39)+crBell(t,7.23,7.47,7.99,8.32);
    // Each wrist trails its shoulder. Offset the left and right wing
    // slightly in depth to keep both fans visible in the same silhouette.
    r.wave=CR_TAU*((t-1.69)*2.67+step(5.0,t)*((t-7.47)*2.91-(t-1.69)*2.67));
    r.lift=cos(r.wave);
    return r;
}
float2 crBone(float2 loc, CrPose r) {
    float2 fulcrum=float2(-6.4,-14.2);
    return fulcrum+crRot(loc-fulcrum,r.pitch)+r.hip;
}
float2 crOnBoard(float2 v,CrPose r) {
    v.x*=r.facing;
    return r.feet+v;
}
float2 crWing(float2 texel, CrPose r, bool farSide, out float sunlit) {
    float2 shoulder=float2(1422,884);
    float2 wrist=float2(1220,724);
    float2 delta=(texel-shoulder)*float2(.112,.113);
    float blade=1.0-smoothstep(1177.0,1368.0,texel.x);
    float wave=r.wave+(farSide?.21:.0);
    float peak=cos(wave);
    float spread=smoothstep(0.0,1.0,r.open);
    float ascent=saturate(-sin(wave));
    float tip=saturate((1220.0-texel.x)/570.0);
    float sweep=.67*peak-.25;
    float roll=(cos(wave-.48-.27*tip)-peak)*.62-.05;
    float2 arm=(wrist-shoulder)*float2(.112,.113);
    delta=lerp(delta,arm+crRot(delta-arm,roll*r.open),blade);
    // A feather plane twists about its leading edge. The return stroke
    // gathers the primaries and pitches them away from the viewer.
    float2 shaft=normalize(float2(-.87,-.46));
    float2 across=float2(-shaft.y,shaft.x);
    float along=dot(shaft,delta);
    float width=dot(across,delta);
    float pitch=spread*(.71*sin(wave+.17-.24*tip)-.36*ascent*blade);
    float depth=width*sin(pitch);
    delta=shaft*(along*(1.0-.16*ascent*blade))+across*(width*cos(pitch));
    delta=crRot(delta,lerp(-1.12,sweep,spread));
    delta*=lerp(float2(.54,.46),float2(.89,.95),spread);
    delta.x+=.32*depth;
    delta.y+=.14*depth;
    float2 root=float2(7.8,-32.0);
    if(farSide) {
        // Recede behind the nape. Never pass through a zero-width wing.
        float retreat=.405+.158*smoothstep(.47,.85,peak);
        delta.x=-retreat*delta.x+.138*max(.0,-delta.y-4.0)-.31*depth;
        delta.x-=8.0*tip*exp2(-crSq((delta.y+9.0)/19.0));
        delta.y*=.99;
        root=float2(-5.9,-27.5);
    }
    sunlit=.89+.20*cos(wave-.59*tip)+.13*sin(pitch)+.09*blade;
    return crBone(root,r)+crRot(delta,r.pitch*(1.0-spread));
}
float2 crBird(int k,float2 uv,CrPose r,out float4 aux) {
    float2 tx=0.0, v=0.0;
    float opacity=1.0, lod=2.68;
    float skirt=smoothstep(.09,.36,r.open);
    if(k==36) {
        // Six in-between cels: 3/4 and front are purpose-painted views.
        float a=abs(crSeconds()-5.46)/.13, b=abs(crSeconds()-9.41)/.125;
        float d=min(a,b);
        float dir=r.facing;
        if(d>.56) {
            tx=lerp(float2(33,38),float2(851,689),uv);
            v=(tx-float2(442,627))*float2(.114,.105);
        } else if(d>.19) {
            tx=lerp(float2(857,31),float2(1480,688),uv);
            v=(tx-float2(1208,632))*float2(.111,.103);
        } else {
            tx=lerp(float2(1660,30),float2(2090,689),uv);
            v=(tx-float2(1869,633))*float2(.104,.104);
            dir=1.0;
        }
        float toes=smoothstep(-14.0,-3.0,v.y);
        v.y-=toes*(3.2+2.0*clamp(v.x*dir*.16,-1.0,1.0))*r.turnFrame;
        aux=float4(tx/float2(2172,724),2.90,step(d,.82));
        return r.feet+float2(dir*v.x,v.y);
    }
    if(k==30 || k==35) {
        tx=lerp(float2(622,452),float2(1512,1001),uv);
        v=crWing(tx,r,k==30,lod);
        opacity=k==30?smoothstep(.61,.88,r.open)*(1.0-smoothstep(1355.0,1467.0,tx.x)):skirt;
    } else if (k==31) {
        tx=lerp(float2(1116,65),float2(1506,451),uv);
        float2 quill=(tx-float2(1402,162))*float2(.124,.107);
        float wave=.05*sin(crCycle()*7.0)+.08*sin(crCycle()*3.0+.45)+.31*r.crouch;
        float fan=.25*crBell(crSeconds(),2.18,2.38,2.52,2.79)+.28*crBell(crSeconds(),8.09,8.25,8.34,8.54);
        float yaw=-.094+wave+.52*r.airborne+fan;
        float2 along=float2(-.792,.611);
        float2 extension=dot(quill,along)*along;
        quill=lerp(1.22*extension+.62*(quill-extension),quill,saturate(r.airborne+fan*2.0));
        quill.y+=.030*quill.x*sqrt(saturate(-quill.x/32.0))*sin(crCycle()*11.0);
        v=crBone(float2(-16,-18.1),r)+crRot(quill,yaw+r.pitch);
    } else if(k==32) {
        tx=lerp(float2(63,21),float2(573,491),uv);
        float2 body=(tx-float2(345,432))*float2(.115,.120);
        float2 claws=body+float2(-12.0,-4.8)*r.airborne;
        // Ankle flex absorbs the landing. Do not move toes after touchdown.
        claws.y+=claws.x*(.125-.105*r.across*r.facing);
        v=lerp(crBone(body,r),claws,smoothstep(293.0,412.0,tx.y));
    } else if(k==33) {
        tx=lerp(float2(652,50),float2(1092,392),uv);
        float2 skull=(tx-float2(824,259))*float2(.110,.111);
        float2 neck=float2(10.9,-42.7)+float2(.3,-1.1)*r.breath;
        v=crBone(neck,r)+crRot(skull,r.neck+r.pitch);
    } else if(k==34) {
        tx=lerp(float2(30,559),float2(581,1016),uv);
        float2 hand=(tx-float2(441,685))*float2(.109,.101);
        float flit=.19*crBell(crSeconds(),2.43,2.57,2.58,2.76)+.15*crBell(crSeconds(),8.40,8.54,8.55,8.77);
        v=crBone(float2(6.8,-32.2)+crRot(hand,.047+.021*r.breath+flit+.22*r.open),r);
        opacity=1.0-smoothstep(.22,.67,r.open);
    }
    opacity*=1.0-step(.3276,r.turnFrame);
    aux=float4(tx/float2(1536,1024),lod,opacity);
    return crOnBoard(v,r);
}
float2 crShade(int k,float2 uv,CrPose r,out float4 aux) {
    float2 anchor=k==20?CR_HIGH:CR_LOW;
    float2 d=r.feet-anchor;
    float proximity=exp2(-crSq(d.x/40.0)-crSq(d.y/46.0));
    float contact=exp2(-crSq(d.x/17.0)-crSq(d.y/10.5));
    float2 p=(uv-.5)*float2(122,83);
    aux=float4(proximity,contact,d.x*.23,1.0+.22*r.open);
    return anchor+p+float2(5.0,19.0);
}
float4 crShadeInk(Layer f) {
    float2 anchor=f.part==20?CR_HIGH:CR_LOW;
    float2 d=f.at-anchor;
    float y=d.y+d.x*(f.part==20?.014:.102);
    float toes=exp2(-crSq((abs(d.x)-6.7)/4.4)-crSq(y/2.4));
    float nearFoot=exp2(-crSq(d.x/15.0)-crSq((y-.75)/3.5));
    float penumbra=exp2(-crSq((d.x-f.aux.z-4.0)/(16.0*f.aux.w))-crSq((y-8.0)/18.5));
    float board=max(crTimber(f.at),smoothstep(-1.4,.7,y+1.4)*(1.0-smoothstep(12.0,16.0,abs(d.x))));
    float mask=board*saturate((.53*nearFoot+.20*toes)*f.aux.y+.47*penumbra*f.aux.x);
    return float4(.008,.003,.008,mask);
}

float crGust(float lag) {
    float a=crCycle()-lag*.523598776;
    float w=.35*sin(3.0*a-.55)+.17*sin(5.0*a-.24)+.11*cos(8.0*a+.72);
    float gust=pow(.5+.5*cos(2.0*a-1.15),4.0);
    return w+.87*gust;
}
float2 crTwig(int k,float2 uv,out float4 aux) {
    float2 atlas=lerp(float2(0,6),float2(876,422),uv);
    float2 hinge=k==40 ? float2(156,38) : float2(1001,23);
    float l=uv.x;
    float g=crGust(.33*l+(k==40?.0:.46));
    float2 twig=(atlas-float2(10,162))*float2(.21,.197);
    float twirl=sin(crCycle()*9.0-4.8*l+uv.y*2.7);
    twig.y+=(1.65*twirl-5.8*g)*l*l;
    if(k==40) {
        twig=crRot(twig,.167-.049*g*l);
    } else {
        twig=crRot(twig,.173+.044*g*l)*float2(-.88,.86);
    }
    aux=float4(atlas/float2(1774,887),.58+.105*g,.985*smoothstep(.0,.21,l));
    return hinge+twig;
}
// Each card tumbles about its own stem. The distant row is seen behind
// the sign. Foreground leaves drift farther and roll over more slowly.
float2 crLeaf(int k,float2 uv,out float4 aux) {
    bool nearLeaf=k>=50;
    int ix=nearLeaf?k-50:k-10;
    float4 seed; // release time, x, travel in x, time to ground
    if(nearLeaf) {
        if(ix==0) seed=float4(-.35,309,507,5.22);
        else if(ix==1) seed=float4(1.28,242,336,4.58);
        else if(ix==2) seed=float4(1.62,859,196,3.67);
        else if(ix==3) seed=float4(4.41,145,317,5.69);
        else if(ix==4) seed=float4(6.36,323,535,4.19);
        else if(ix==5) seed=float4(7.06,263,308,5.68);
        else seed=float4(9.13,830,156,5.01);
    } else {
        if(ix==0) seed=float4(.44,247,432,5.83);
        else if(ix==1) seed=float4(2.30,332,362,6.27);
        else if(ix==2) seed=float4(5.86,81,346,5.33);
        else if(ix==3) seed=float4(6.50,295,384,6.24);
        else seed=float4(9.24,186,377,5.39);
    }
    float age=frac((crSeconds()-seed.x)/_Period)*_Period;
    float t=saturate(age/seed.w);
    float offset=ix*2.27+(nearLeaf?.0:1.45);
    float phase=age*(4.12+.44*sin(offset))+offset;
    float bank=sin(phase)*.73+.29*cos(phase*1.81-offset);
    float travel=t+.038*sin(phase)+.055*sin(phase*.39-offset);
    float2 center=float2(seed.y+seed.z*travel,72.0+448.0*t);
    center.y+=24.0*bank+8.0*cos(phase*.83+.4);
    center.x+=14.0*crGust(.3*ix);
    float width=(nearLeaf?29.0:15.5)*(1.0+.21*sin(offset+.31));
    float roll=phase*.59+1.04*sin(phase*.42);
    float scaleZ=.28+.72*abs(cos(roll));
    float2 blade=uv-.5;
    blade.y=(blade.y+.197*(1.0-4.0*blade.x*blade.x)*sin(roll))*scaleZ;
    blade*=float2(width,width*.55);
    blade=crRot(blade,.83*bank+.46*cos(phase*.61)+.31*t);
    uint kind=uint(ix)%3u;
    float2 px=lerp(float2(1035,57),float2(1696,411),uv);
    if(kind==1) px=lerp(float2(101,447),float2(794,880),uv);
    if(kind==2) px=lerp(float2(976,477),float2(1704,854),uv);
    float light=.68+.38*cos(roll-.5)+.23*sin(phase+.42);
    float fade=crBell(t,.02,.095,.84,.99)*(nearLeaf?1.0:.81);
    aux=float4(px/float2(1774,887),light,fade);
    return center+blade;
}
float2 placeArt(int k,float2 uv,out float4 aux) {
    aux=0;
    if(k<2) return uv*ART;
    if(k<20 || k>=50) return crLeaf(k,uv,aux);
    if(k>=40) return crTwig(k,uv,aux);
    CrPose r=crPoseAt(crSeconds());
    if(k<30) return crShade(k,uv,r,aux);
    return crBird(k,uv,r,aux);
}
float4 paintArt(Layer f) {
    int k=f.part;
    float4 rgba=0;
    if(k==0) {
        rgba=float4(crOriginal(f.at),1.0);
    } else if(k==1) {
        rgba=crAir(f.at);
    } else if(k<20 || k>=40) {
        bool branch=k==40 || k==41;
        float lod=branch ? 2.16 : (k>=50?4.12:4.83);
        rgba=inkLod(_Autumn,f.aux.xy,lod);
        rgba.rgb*=f.aux.z;
        // Trim near-empty coloured edge pixels from transparent source art.
        rgba.a=saturate((rgba.a-.033)*1.18)*f.aux.w;
        if(k<20) rgba.a*=1.0-crTimber(f.at);
        if(branch) rgba.rgb*=float3(.67,.73,.83);
    } else if(k<30) {
        rgba=crShadeInk(f);
    } else {
        if(k==36) rgba=inkLod(_Turning,f.aux.xy,f.aux.z);
        else rgba=inkLod(_Corvid,f.aux.xy,(k==30 || k==35)?2.80:f.aux.z);
        rgba.a=saturate((rgba.a-.045)*1.31)*f.aux.w;
        float sunshine=.033*sin(crCycle()*2.0-.87);
        float tone=k==30?.59*f.aux.z:(k==35?1.06*f.aux.z:.95);
        rgba.rgb=rgba.rgb*float3(.90,.94,.99)*(tone+sunshine);
    }
    return rgba;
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
