Shader "Hidden/GameLab/Illustration/Summit" {
  Properties {
     _Source ("Source", 2D) = "white" {}
     _Seconds ("Time", Float) = 0
     _Period ("Period", Float) = 12
     _Tile ("Source UV", Vector) = (0,0,1,1)

 _Back ("_Back", 2D) = "white" {}
 _Cut ("_Cut", 2D) = "white" {}
 _Breeze ("_Breeze", 2D) = "white" {}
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
sampler2D _Breeze;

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

float windA(float s){
    return .55*sin(2.*turn-s)+.27*cos(5.*turn-1.39*s)+.19*sin(7.*turn-2.1*s);
}
float dawnA(){return .59*flash2(tm,2.4,1.8)+.67*flash2(tm,9.3,2.76)+.12*sin(3.*turn);}
float2 walkA(float2 p){
    float w=1.-smoothstep(410.,704.,p.y);
    float b=.79*sin(3.*turn-.53)+.21*cos(6.*turn-.7);
    float heave=sin(2.*turn)-2.2*flash2(tm,2.14,1.65);
    float bend=1.-smoothstep(260.,470.,p.y);
    float2 q=p+w*float2(1.55*sin(2.*turn)+2.4*windA(p.y*.005),-4.8*b+1.1*heave);
    q+=bend*float2(1.86*sin(turn),.78*cos(4.*turn));
    float edge=cover2(p,float2(1346.,510.),float2(48,64));
    q+=edge*float2(3.4,-4.5)*windA(p.x*.024);
    return q;
}
float2 bladeA(float2 p){
    float2 joint=float2(1296.,308.);
    float arm=.041*sin(2.*turn-.51)+.026*sin(3.*turn+.36)-.071*flash2(tm,2.33,1.94)+.044*flash2(tm,8.3,1.47);
    float wrist=.028*sin(turn*3.-1.)+.021*windA(.43);
    float2 q=swing2(p,float2(1390,207),wrist*(1.-smoothstep(213.,250.,p.y)));
    q=swing2(q,joint,arm*smoothstep(1295.,1351.,p.x));
    return q+walkA(joint)-joint;
}
float2 bucklerA(float2 p){
    float2 grip=float2(1191.,425.);
    float a=.05*sin(turn*3.-.93)+.023*cos(4.*turn-.48);
    float2 q=swing2(p,grip,a);
    q.x+=.061*cos(3.*turn-.47)*(p.x-1174.);
    return q+walkA(grip)-grip+float2(-1.3,1.1)*windA(.4);
}
float2 bagA(float2 p){
    float hang=smoothstep(325.,439.,p.y);
    float2 q=walkA(p);
    return q+hang*float2(.82*sin(turn*3.-.6),1.22*sin(turn*3.-1.26));
}
float2 hairA(float2 p,float stray){
    float f=saturate((1249.-p.x)/177.);
    float tight=smoothstep(0.,.43,f);
    float2 q=walkA(p);
    float h=(p.y-267.)*.026;
    float s=4.77*f-.48*h;
    float air=windA(s+.25*stray);
    float gust=flash2(tm,2.25+f*.68,2.01)+.63*flash2(tm,7.1+f*.66,1.6);
    float wave=(15.*air-10.7*gust+4.6*sin(turn*4.-3.*f+h));
    float loose=smoothstep(.38,1.,f);
    q.y+=f*tight*wave + stray*loose*4.4*sin(turn*6.0+2.*h-3.4*f);
    q.x+=f*tight*(6.4*windA(2.4*f+h*.4)-5.5*gust-.08*wave)+stray*loose*1.72*sin(turn*6.-f);
    return q;
}
float2 bannerA(float2 p){
    float along=saturate((.51*(p.x-1163.)+.85*(p.y-735.))/338.);
    float pole=clamp((1629.-p.x-.5*(p.y-671.))*.0038,0.,1.);
    float cloth=pow(saturate(pole*1.04),1.15);
    float end=1.-smoothstep(1210.,1515.,p.x);
    float wave=windA(6.26*along+.003*p.x-5.5);
    float gust=flash2(tm,3.+1.1*cloth,1.73)+.74*flash2(tm,7.87+cloth,1.37);
    float lift=cloth*(11.7*wave-16.1*gust)+end*(3.8*sin(turn*7.-7.*cloth));
    return p+float2(cloth*(3.4*sin(3.*turn-5.*cloth)+.21*lift),lift);
}
float2 birdA(float2 p,int k){
    float size=k==3?1.:.72;
    float phase=k==3?0.:k==4?.42:.61;
    float t=turn+phase;
    float2 path=k==3?float2(111.*sin(t),38.*cos(t)-24.):float2(89.*sin(t),30.*cos(t)-19.);
    float s=(k==3?59.:21.);
    float bend=smoothstep(.04,.46,abs(p.x)/s);
    float wing=sin(6.*t+.2*sin(t*3.))*smoothstep(.12,.96,.5+.49*cos(2.*t+.2));
    p.y+=s*.217*bend*wing;
    p.x*=1.-.17*abs(wing)*bend;
    return path+roll2(p,.28*sin(t+.55)-.13*cos(3.*t))*(.89+.16*cos(t)) +float2(0,4.6*size*sin(3.*t));
}
float2 lidA(float x){
    float t=clamp((x-1284.)/25.,-1.,1.);
    float up=341.-6.*t+7.*t*t+4.*t*t*t;
    float lo=357.+.3*t-9.*t*t-1.5*t*t*t;
    return float2(up,max(lo,up+.5));
}
float2 pose(int k,float2 u,out float4 d){
    d=0;float2 p=0;
    if(k==0){
        p=u*paperSize;d.xy=p;
        float cloud=panel2(p,float4(308,-4,1672,442),93.)*(1.-smoothstep(213.,319.,p.y));
        p+=cloud*float2(13.6*sin(turn+p.y*.006),3.4*cos(turn-p.x*.004));
        float mist=cover2(p,float2(898,418),float2(642,71));
        p.x+=4.55*mist*sin(2.*turn+.006*p.y);
        return p;
    }else if(k==1){d.x=.13+.19*dawnA();return rect2(u,float2(1009,298),float2(670,275));}
    else if(k==2){d.x=.077+.055*dawnA();return rect2(u,float2(1058,342),float2(830,287));}
    else if(k<=5){
        float2 c=k==3?float2(802,177):k==4?float2(1086,138):float2(1110,145);
        float2 wh=k==3?float2(67,39):k==4?float2(22,14):float2(31,17);
        p=rect2(u,c,wh);d.xy=p;
        return birdA(p-c,k)+c;
    }else if(k==6){
        p=mattePt(u,float4(303,422,734,941));d.xy=p;return p;
    }else if(k==7){
        p=mattePt(u,float4(466,621,707,767));d.xy=p;
        return p+float2(3.*windA(.01*p.x),-4.8*windA(.021*p.x))*cover2(p,float2(671,660),float2(80,43));
    }else if(k==8){p=mattePt(u,float4(1399,632,1664,944));d.xy=p;return p;}
    else if(k==9){return mattePt(u,float4(1053,763,1493,870));}
    else if(k==10){p=mattePt(u,float4(1151,672,1621,937));d.xy=p;return bannerA(p);}
    else if(k==11){p=mattePt(u,float4(1112,268,1412,824));d.xy=p;return walkA(p);}
    else if(k==12){p=mattePt(u,float4(1283,21,1449,344));d.xy=p;return bladeA(p);}
    else if(k==13){
        float s=.48+.35*flash2(tm,2.17,.69)+.18*cos(3.*turn);
        d.x=.55+.22*flash2(tm,2.36,.47)+.23*flash2(tm,8.42,.72);
        return rect2(u,bladeA(float2(1435,39)),float2(202,150)*s*1.16);
    }else if(k==14){
        float t=frac(2.*cycle+.15);
        d.x=sin(3.14159*t)*.365;
        return rect2(u,bladeA(lerp(float2(1394,182),float2(1435,38),t)),float2(83,49));
    }else if(k==15){p=mattePt(u,float4(1094,380,1210,579));d.xy=p;return bucklerA(p);}
    else if(k==16){d.x=.12+.6*flash2(tm,4.13,.9)+.53*flash2(tm,10.3,.82);return rect2(u,bucklerA(float2(1140,467)),float2(89,72));}
    else if(k==17){p=mattePt(u,float4(1206,285,1358,460));d.xy=p;return bagA(p);}
    else if(k==18||k==19){
        float x=lerp(1259.,1309.,u.x);
        float2 lid=lidA(x);
        bool above=k==18;
        p=float2(x,above?lid.x+.9-u.y*16.:lid.y-.7+u.y*8.);
        d.xy=p;
        float close=blink2(tm,3.61)+blink2(tm,8.14)+.69*blink2(tm,8.57);
        d.z=1.-smoothstep(.72,1.,u.y);
        p.y+=close*(above?.77:-.25)*(lid.y-lid.x)*(1.-smoothstep(0.,1.,u.y));
        return bagA(p);
    }else if(k==20){d.x=(.23+.36*flash2(tm,5.18,.58))*(1.-saturate(blink2(tm,3.61)+blink2(tm,8.14)+blink2(tm,8.57)));return rect2(u,bagA(float2(1289,344)),float2(15,11));}
    else if(k==21||k==22){
        p=mattePt(u,k==21?float4(1073,195,1311,354):float4(1048,219,1255,398));d.xy=p;
        return hairA(p,k==22?1.:0.);
    }else if(k<70){return dust2(u,k,float4(535,379,1692,894),1.98,d);}
    else {
        float s=hash2(k),t=frac(cycle+(k-70.)/6.),g=hash2(k*9);
        float2 pt=float2(1610.-910.*t+85.*cos(8.*t+s*12.),409.+450.*g+66.*sin(8.*t+s*6.));
        d.z=.86*smoothstep(0.,.21,t)*smoothstep(0.,.22,1.-t);
        float2 q=(u-.5)*float2(30.,26.)*(.41+.62*s);
        q.y*=.73+.28*cos(t*19.+s*14.);
        q.y+=2.*sin(4.*u.x+19.*t);
        return pt+roll2(q,18.*t+7.4*g);
    }
}
float3 sunA(float2 p,float3 c){
    float a=dawnA();
    float glow=blur2(p,float2(998,309),float2(308,224));
    return c*(1.+.066*a)+float3(.09,.039,.009)*glow*a;
}
float4 shade2(int k,float2 u,float2 pos,float4 d){
    float2 p=d.xy;
    if(k==0){
        float center=panel2(p,float4(981,-87,1799,981),78.);
        float birds=panel2(p,float4(727,128,890,240),26.);
        float3 c=lerp(paper(p),velvet(p),max(center,birds));
        c*=1.-.36*blur2(p,float2(1292,799),float2(166,22));
        c*=1.-.25*blur2(p,float2(1408,865),float2(143,52));
        return float4(sunA(p,c),1.);
    }else if(k==1){
        float2 x=(u-.5)*2;
        float t=saturate(1.-dot(x,x));
        return rgba2(float3(1.27,.68,.23),d.x*t*t*.56);
    }else if(k==2){
        float2 x=(u-.5)*2;
        float a=atan2(x.y+.21,x.x+.11);
        float b=.49+.25*sin(a*22.+turn)+.17*cos(a*41.-turn);
        float falloff=saturate(1.-dot(x,x));
        return rgba2(float3(1.19,.68,.24),d.x*falloff*falloff*b);
    }else if(k<=5){
        float3 c=paper(p),sky=velvet(p);
        float diff=abs(c.g-sky.g)+.51*abs(c.r-sky.r);
        float a=smoothstep(.009,.048,diff)*panel2(u,float4(0,0,1,1),.07);
        return rgba2(sunA(p,c),a);
    }else if(k==6){
        float a=panel2(p,float4(307,424,728,1066),34.);
        return rgba2(sunA(p,paper(p)),a);
    }else if(k==7){
        float3 c=paper(p);
        float a=smoothstep(.049,.13,c.r-c.g)*panel2(p,float4(470,622,705,755),11.);
        return rgba2(sunA(pos,c),a);
    }else if(k==8){
        return rgba2(sunA(p,paper(p)),ink(_Breeze,uvAt(p)).a);
    }else if(k==9){
        float a=.74*blur2(pos,float2(1161,805),float2(47,6.8))+.59*blur2(pos,float2(1384,800),float2(43,7.));
        return rgba2(float3(.012,.005,.009),a);
    }else if(k==10){
        float cloth=ink(_Breeze,uvAt(p)).b;
        float sway=(pos.y-p.y)*.009;
        float border=1.-smoothstep(.00,.13,paper(p).b-paper(p).r);
        return rgba2(sunA(p,paper(p))*(1.-sway),cloth*border);
    }else if(k==11){
        return rgba2(sunA(pos,paper(p)),ink(_Cut,uvAt(p)).r);
    }else if(k==12){
        float3 c=paper(p);
        float t=frac(2.*cycle+.15);
        float sparkle=blur2(p,lerp(float2(1394,182),float2(1435,38),t),float2(10,16))*sin(3.14159*t);
        c+=sparkle*float3(.49,.353,.194);
        return rgba2(sunA(pos,c),ink(_Cut,uvAt(p)).g);
    }else if(k==13){
        float2 v=(u-.5)*2;
        float r=dot(v,v);
        float a=1.08*exp2(-r*210.)+.31*exp2(-r*10.)+.19*exp2(-r*3.);
        float4 b=glint2(u,d.x,.03);
        b.a=saturate(b.a+d.x*(a+.31*exp2(-abs(v.y)*99.-v.x*v.x*3.))*saturate(1.-r));
        return b;
    }else if(k==14){return glint2(u,d.x,.23);}
    else if(k==15){
        float3 c=paper(p);
        float shine=flash2(tm,4.26,.97)+.84*flash2(tm,10.51,.78);
        c+=float3(.23,.177,.089)*shine*blur2(p,float2(1148,465),float2(34,22))*saturate(c.r*4.);
        return rgba2(sunA(pos,c),ink(_Cut,uvAt(p)).b);
    }else if(k==16){return glint2(u,d.x,-.19);}
    else if(k==17){return rgba2(sunA(pos,paper(p)),ink(_Cut,uvAt(p)).a);}
    else if(k==18||k==19){return rgba2(sunA(pos,paper(p)),d.z*band2(p.x,1260.,1308.,1.));}
    else if(k==20){return glint2(u,d.x,.28);}
    else if(k==21){
        return rgba2(sunA(pos,paper(p)),ink(_Breeze,uvAt(p)).r);
    }else if(k==22){
        float3 c=paper(p);
        float strands=ink(_Breeze,uvAt(p)).g;
        c+=float3(.068,.035,.014)*dawnA()*saturate(c.r);
        return rgba2(sunA(pos,c),strands*(1.-smoothstep(1207.,1240.,p.x)));
    }else if(k<70){return speck2(u,d,.67);}
    else {
        float2 s=mattePt(u,float4(671,653,702,685));
        float3 c=paper(s);
        float2 leaf=(u-.5)*2.;
        float theta=atan2(leaf.y+.002,leaf.x);
        float r=.72+.18*cos(5.*theta)+.06*cos(theta*8.);
        float a=(1.-smoothstep(r-.12,r,length(leaf*float2(.93,1.28))))*panel2(u,float4(0,0,1,1),.12);
        float3 autumn=lerp(float3(.24,.024,.006),float3(.93,.305,.036),saturate(.75*c.r+.11+.32*leaf.y));
        return rgba2(sunA(pos,autumn),d.z*a);
    }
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
