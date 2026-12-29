Shader "Hidden/GameLab/Illustration/Linen" {
  Properties {
     _Source ("Source", 2D) = "white" {}
     _Seconds ("Time", Float) = 0
     _Period ("Period", Float) = 12
     _Tile ("Source UV", Vector) = (0,0,1,1)

 _Back ("_Back", 2D) = "white" {}
 _Cut ("_Cut", 2D) = "white" {}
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
    sampler2D _Back;
sampler2D _Cut;

    sampler2D _Source;
float4 _InspectView;
float _Seconds, _Period;
float4 _Tile;
#define tm (_Seconds)
#define cycle (_Seconds / _Period)
#define turn (6.283185307179586 * cycle)
static const float2 ART = float2(1920.0, 1080.0);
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

    #undef tm
#undef cycle
#define tm ((_Seconds >= _Period) ? 0.0 : _Seconds)
#define cycle (tm / _Period)
// Pixel coordinates on the original illustration, origin at upper left.
static const float2 paperSize = float2(1672,941);
static const float2 basis = float2(1,1);
float2 roll2(float2 d,float radians) {
    float a=sin(radians),b=cos(radians);
    return float2(b*d.x-a*d.y,a*d.x+b*d.y);
}
float2 swing2(float2 p,float2 pivot,float radians) { return pivot+roll2(p-pivot,radians); }
float2 uvAt(float2 p){return p/paperSize;}
float2 mattePt(float2 uv,float4 bounds){return lerp(bounds.xy,bounds.zw,uv);}
float3 paper(float2 p){return original(uvAt(p)).rgb;}
float3 velvet(float2 p){return ink(_Back,uvAt(p)).rgb;}
float4 rgba2(float3 rgb,float amount){return float4(rgb,saturate(amount));}
float cover2(float2 p,float2 c,float2 r){
    float2 u=(p-c)/r;
    return saturate(1.-dot(u,u));
}
float blur2(float2 p,float2 c,float2 r){
    float2 u=(p-c)/r;
    return exp2(-dot(u,u)*1.65);
}
float panel2(float2 p,float4 bounds,float space){
    float2 d=min(p-bounds.xy,bounds.zw-p);
    return smoothstep(0.,space,min(d.x,d.y));
}
float band2(float s,float a,float b,float w) {return smoothstep(a-w,a,s)*(1.-smoothstep(b,b+w,s));}
float flash2(float s,float at,float width){
    float d=abs(frac((s-at)/12.+.5)-.5)*12.;
    return 1.-smoothstep(0.,width,d);
}
float blink2(float t,float at){
    float f=t-at;
    return smoothstep(-.112,-.012,f)*(1.-smoothstep(.019,.207,f));
}
float2 rect2(float2 uv,float2 c,float2 size){return c+(uv-.5)*size;}
float hash2(int j){return frac((j+3.0)*.61803398875);}
float2 dust2(float2 u,int k,float4 box,float average,out float4 data){
    float s=hash2(k),w=hash2(k*3+11),b=hash2(k*7+2);
    float t=frac(s+cycle*(w>.79?2.:1.));
    float2 q=lerp(box.xy,box.zw,float2(b+.035*sin(turn*2+35*s)+.07*(t-.5),1-t));
    float rr=average*(.46+1.18*w*w);
    data=float4(q,smoothstep(0.,.18,t)*smoothstep(0.,.25,1.-t)*(.55+.40*sin(turn*3+33*w)),w);
    return rect2(u,q,rr*basis*4);
}
float4 speck2(float2 u,float4 d,float strength) {
    float2 r=(u-.5)*2;
    float r2=dot(r,r);
    return rgba2(float3(1.,.696,.314),strength*d.z*(.68*exp2(-r2*25.)+.24*exp2(-r2*6.))*saturate((1.-r2)*3.));
}
float4 glint2(float2 u,float power,float angle){
    float2 q=roll2((u-.5)*2,angle);
    float b=dot(q,q), t=abs(q.x*q.y);
    float alpha=exp2(-b*14)*.15+exp2(-b*180)*.96+
         exp2(-b*3.3-t*390.)*.71 + exp2(-b*9-abs(q.x*q.x-q.y*q.y)*182.)*.36;
    return rgba2(float3(1.48,1.14,.63),power*alpha*saturate((1.-b)*4.));
}

// The clasp is silent. Sunlight and air pass over the things that have been left behind.
float draftL(float phase){
    float gust=flash2(tm,2.59+phase*.23,2.36)+.63*flash2(tm,8.65+phase*.3,2.18);
    return gust*(.81+.2*sin(6.*turn-phase))+.075*sin(3.*turn-phase);
}
float2 threadL(float2 p,int k){
    float f=saturate((p.y-(k==11?555.:561.))/70.);
    float r=k==11?.17:1.7;
    float a=sin(7.*turn-.82*f-r)+.52*sin(12.*turn-1.57*f-.46*r);
    float drift=draftL(f*1.4+r);
    float t=(k==11?1.:.74);
    return p+float2(f*f*t*(4.1*a-21.*drift),-f*f*drift*(8.-1.45*a*t));
}
float springL(float phase){
    float s=tm-.07*phase;
    return .79*sin(5.13*(s-2.2))*flash2(s,2.84,1.73)+.56*sin(5.72*(s-8.3))*flash2(s,8.72,1.84);
}
float2 bellL(float2 p){
    float2 origin=float2(1202.,435.);
    float w=smoothstep(0.,49.,p.y-origin.y);
    return swing2(p,origin,w*(.038*springL(.31)+.011*sin(3.*turn)-.055*draftL(.96)));
}
float2 clapperL(float2 p){
    float cl=.19*springL(3.33)+.052*sin(turn*4.+.42);
    return bellL(swing2(p,float2(1217.,535.),cl));
}
float2 pullL(float2 p){
    float w=smoothstep(520.,559.,p.y);
    return swing2(p,float2(994.,537.),w*(.063*draftL(.51)+.029*springL(1.2)+.01*sin(3.*turn)));
}
float2 pose(int k,float2 u,out float4 d){
    d=0;float2 p=0;
    if(k==0){return u*paperSize;}
    else if(k<6){
        float s=hash2(k),t=frac(cycle*1.+s);
        float2 c=float2(1493.+s*212.-125.*t+29.*sin(9.*t+2.*s),-16.+t*194.);
        d=float4(c,s,smoothstep(0.,.08,t)*smoothstep(0.,.21,1.-t));
        return c+roll2((u-.5)*float2(34.-s*12.,24.+7.*sin(27.*t+s*7.)),s*12.+14.*t);
    }else if(k<9){
        float a=k-6.,y=1.-u.y;
        float w=11.+y*24.+4.*sin(a+12.*y+4.*turn);
        float h=92.+18.*cos(turn*2.+a*3.1)-a*3.;
        float x=1595.+a*11.+(u.x-.5)*w;
        x+=y*(13.*sin(a*2.2+turn*2.-9.*y)+9.*cos(a+turn-6.*y));
        x-=y*y*(25.*draftL(2.*y+a)-4.);
        d.z=.26+.058*sin(3.*turn-8.*y+a);d.w=a;
        return float2(x,266.-h*y);
    }else if(k==9){p=mattePt(u,float4(39,6,1317,827));d.xy=p;return p;}
    else if(k==10){
        p=mattePt(u,float4(0,483,1672,941));d.xy=p;
        float air=panel2(p,float4(211,488,1672,941),104.)*band2(p.y+p.x*.14,844.,952.,69.);
        float r=p.x*.009+p.y*.011;
        return p+float2(.9,-2.14)*(sin(2.*turn+r)+.48*sin(4.*turn+.57*r))*air;
    }else if(k==11||k==12){
        p=mattePt(u,k==11?float4(690,545,736,644):float4(737,551,791,646));d.xy=p;
        return threadL(p,k);
    }else if(k==13){p=mattePt(u,float4(952,509,1048,619));d.xy=p;return pullL(p);}
    else if(k==14){
        float t=frac(cycle+.1);
        p=float2(636.+341.*t,537.+23.*sin(t*3.141592));
        d.x=.42*sin(3.141592*t)*(.52+.4*cos(9.*turn));
        return rect2(u,p,float2(79,44));
    }else if(k==15){
        p=mattePt(u,float4(1141,421,1293,611));d.xy=p;return bellL(p);
    }else if(k==16){
        p=mattePt(u,float4(1198,537,1238,592));d.xy=p;return clapperL(p);
    }else if(k==17){
        d.x=.11+.37*flash2(tm,3.02,.65)+.22*flash2(tm,9.5,.7);
        return rect2(u,clapperL(float2(1218.,570.)),float2(30,26));
    }else if(k==18){
        d.x=.11+.37*flash2(tm,3.2,.75)+.28*flash2(tm,9.43,.67);
        return rect2(u,bellL(float2(1253,518)),float2(104,64));
    }else if(k==19){
        d.x=.08+.31*flash2(tm,2.4,1.01)+.27*flash2(tm,8.9,1.34);
        return rect2(u,float2(1221,346),float2(117,73));
    }else if(k==20){
        d.x=.097+.28*flash2(tm,5.33,1.01);
        return rect2(u,pullL(float2(1010,528)),float2(58,36));
    }else if(k==21){
        d.x=.069+.063*sin(2.*turn+.13);
        return rect2(u,float2(1410,92),float2(602,527));
    }else return dust2(u,k,float4(511,5,1643,845),2.74,d);
}
float3 sunL(float2 p,float3 c){
    float s=p.x+p.y*.62;
    float shift=82.*sin(turn-.46)+24.*sin(3.*turn+.005*p.y);
    float wedge=exp2(-pow(abs((s-1473.+shift)/283.),2.));
    float arch=exp2(-pow(abs((s-1280.+shift)/127.),2.));
    float bright=.52+.8*draftL(.2)+.265*sin(turn*2.)+.28*sin(.009*s+turn);
    float bough=.026+.074*smoothstep(.24,.84,sin(s*.029+shift*.037+.87*sin(2.*turn+.019*p.y)));
    float softness=smoothstep(471.,1307.,p.x)*smoothstep(-71.,551.,p.y);
    float shadow=.966+(.173*wedge+.071*arch-bough)*bright*softness;
    float3 glow=float3(.125,.059,.019)*wedge*bright*(.14+.86*saturate(c.r+.28))*softness;
    return c*shadow+glow;
}
float bellMaskL(float2 p){
    float2 q=(p-float2(1216.3,572.6))/float2(13.7,13.7);
    float ball=1.-smoothstep(.94,1.06,length(q));
    float stalk=band2(p.x,1213.,1219.,1.)*band2(p.y,544.,566.,2.);
    return max(ball,stalk);
}
float4 shade2(int k,float2 u,float2 pos,float4 d){
    float2 p=d.xy;
    if(k==0){
        float3 c=velvet(pos);
        float w=panel2(pos,float4(1344,-88,1758,202),48.);
        float3 glass=paper(pos);
        float sw=.93+.128*flash2(tm,2.36,2.1)+.076*flash2(tm,8.4,2.34);
        c=lerp(c,glass*sw,w);
        return rgba2(sunL(pos,c),1.);
    }else if(k<6){
        float2 q=(u-.5)*2.;
        float a=smoothstep(0.,.68,.76-length(q)-.098*cos(5.*atan2(q.y+.001,q.x)));
        float3 bg=paper(pos);
        float pane=band2(pos.x,1394.,1522.,4.)+band2(pos.x,1566.,1662.,4.);
        float alpha=a*d.w*pane*smoothstep(.34,.93,bg.r);
        return rgba2(float3(.92,.28,.029),.88*alpha);
    }else if(k<9){
        float t=1.-u.y;
        float s=exp2(-pow(abs(u.x-.5),2.)*41.)*smoothstep(0.,.11,t)*smoothstep(0.,.69,u.y);
        s*=.7+.29*sin(5.*turn-t*9.+d.w*.92);
        return rgba2(float3(1.,.841,.697),s*d.z*.41);
    }else if(k==9){
        float4 m=ink(_Cut,uvAt(p));
        float erase=max(panel2(p,float4(673,520,809,666),20.),panel2(p,float4(923,486,1074,661),24.));
        erase=max(erase,panel2(p,float4(1112,394,1330,657),27.));
        float3 c=lerp(paper(p),velvet(p),erase);
        float a=m.g;
        c*=1.-.42*blur2(p,bellL(float2(1217.,560.))+float2(-11.,9.),float2(71,47));
        c*=1.-.54*blur2(p,pullL(float2(1014.,574.))+float2(-5.,7.),float2(24,39));
        float2 s1=threadL(float2(718.,593.),11)-float2(3,0);
        float2 s2=threadL(float2(763.,595.),12)-float2(3,0);
        c*=1.-.26*blur2(pos,s1,float2(9.,26))-.26*blur2(pos,s2,float2(8.,24));
        return rgba2(sunL(p,c),a);
    }else if(k==10){
        float3 c=paper(p);
        float a=ink(_Cut,uvAt(p)).b*smoothstep(617.,667.,p.y);
        return rgba2(sunL(pos,c),a);
    }else if(k==11||k==12){
        float3 c=paper(p);
        float a=ink(_Cut,uvAt(p)).r;
        c*=1.+.26*draftL(1.);
        return rgba2(sunL(pos,c),a);
    }else if(k==13){return rgba2(sunL(pos,paper(p)),ink(_Cut,uvAt(p)).b);}
    else if(k==14){return glint2(u,d.x,.24);}
    else if(k==15){
        float3 c=paper(p);
        float a=ink(_Cut,uvAt(p)).a;
        float dark=bellMaskL(p);
        float3 under=paper(p+float2(22.,-4.));
        c=lerp(c,under*.81,dark);
        float delta=p.x-1217.-33.*sin(2.*turn-.62)-14.*draftL(.2);
        c+=float3(.199,.091,.026)*exp2(-delta*delta*.005)*saturate(c.r*5.)*band2(p.y,497.,541.,7.);
        return rgba2(sunL(pos,c),a);
    }else if(k==16){return rgba2(sunL(pos,paper(p)),bellMaskL(p));}
    else if(k<21){return glint2(u,d.x,.12);}
    else if(k==21){
        float2 v=(u-.5)*2.;
        return rgba2(float3(1.,.689,.329),d.x*exp2(-4.3*dot(v,v))*saturate(1.-dot(v,v)));
    }else return speck2(u,d,.64);
}

float2 placeArt(int k,float2 u,out float4 d){return pose(k,u,d)*(ART/paperSize);}
float4 paintArt(Layer z){return shade2(z.part,z.uv,z.at*paperSize/ART,z.aux);}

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
