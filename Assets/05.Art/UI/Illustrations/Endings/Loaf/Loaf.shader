Shader "Hidden/GameLab/Illustration/Loaf" {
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

float offeringB(){return band2(tm,2.19,5.99,1.78)+.43*band2(tm,9.4,10.44,1.29);}
float grinB(){return .83*flash2(tm,3.63,1.67)+.86*flash2(tm,8.47,1.02)+.33*flash2(tm,9.25,.61);}
float bobB(){return .58*sin(3.*turn-.87)+.35*cos(5.*turn+.53)+.17*sin(6.*turn);}
float2 offerB(float2 p){
    float offer=offeringB();
    float2 anchor=float2(1629.,881.);
    float2 q=swing2(p,anchor,.063*offer+.013*sin(3.*turn-.74));
    float flex=cover2(p,float2(910,572),float2(223,103));
    q.y+=flex*(3.*sin(4.*turn-p.x*.008)-5.*offer);
    q+=float2(-94.*offer+8.*sin(2.*turn-.42),-24.*offer+7.4*bobB());
    return lerp(p,q,1.-smoothstep(1261.,1671.,p.x)*.9);
}
float2 faceB(float2 p){
    float local=cover2(p,float2(585.,339.),float2(400.,304.));
    float pulse=flash2(tm,1.75,.58)+flash2(tm,5.48,.69);
    float2 delta=float2(6.2*offeringB()-5.*grinB()+2.6*bobB(),-8.3*bobB()-9.4*pulse-6.2*grinB());
    float cheek=cover2(p,float2(635,487),float2(294,66));
    return p+delta*local+cheek*float2(0,8.*grinB()+2.*bobB());
}
float2 lidsB(float x){
    float t=1.-2.*sqrt(saturate((752.-x)/264.));
    float top=(285.3025+t*(-10.5226+t*(64.9554+t*(-30.4100+t*(30.6293+t*(88.9443+t*(-41.5685+t*-53.3205)))))));
    float low=(399.9451+t*(-27.3257+t*(-48.7615+t*(42.3654+t*(-26.7472+t*(-97.7246+t*(16.8165+t*75.4418)))))));
    return float2(top,max(top+.5,low));
}
float closeB(){
    return saturate(blink2(tm,.88)+blink2(tm,4.33)+.67*blink2(tm,4.68)+blink2(tm,8.06)+.21*grinB());
}
float2 gazeB(){
    float follow=offeringB();
    float blinkUp=band2(tm,.47,1.49,.24)+band2(tm,6.3,7.95,.22);
    float crumb=band2(tm,5.19,6.16,.23);
    float check=band2(tm,8.23,9.75,.18);
    return float2(-19.*follow-3.1*sin(turn*4.)*follow-41.*crumb-13.*blinkUp-74.*check,
       -39.*blinkUp-4.2*follow-10.*check+4.3*crumb+1.55*sin(4.*turn));
}
float2 pullB(float2 p){
    float2 pivot=float2(851.,430.);
    float w=.092*sin(turn*5.-.43)+.14*grinB()-.31*flash2(tm,4.97,.38)+.07*sin(turn*8.-.77);
    return swing2(p,pivot,w)+faceB(pivot)-pivot;
}
float2 fallB(){
    float drop=saturate((tm-4.93)/.55);
    float bounce=saturate((tm-5.48)/.29);
    float rest=saturate((tm-5.77)/.147);
    float2 q=faceB(float2(741.,495.));
    q=lerp(q,float2(849.,762.),float2(drop,drop*drop));
    return q+float2(29.*bounce+12.*rest,-32.*4.*bounce*(1.-bounce)-9.*4.*rest*(1.-rest));
}
float2 pose(int k,float2 u,out float4 d){
    d=0;float2 p=0;
    if(k==0){return u*paperSize;}
    else if(k==1){d.x=.12+.064*sin(3.*turn)+.076*flash2(tm,8.3,.84);return rect2(u,float2(1342,430),float2(200,180));}
    else if(k==2){d.x=.16+.072*sin(4.*turn)+.021*sin(11.*turn);return rect2(u,float2(1143,130),float2(531,259));}
    else if(k==3){
        p=mattePt(u,float4(1114,204,1227,370));d.xy=p;
        float s=1.-u.y;
        return p+float2(s*13.3*sin(3.*turn-7.6*s),s*7.1*sin(2.*turn-5.*s));
    }else if(k==4){p=mattePt(u,float4(36,17,998,743));d.xy=p;return faceB(p);}
    else if(k>=5&&k<=7){
        float x=k==5?488.+264.*(1.-pow(saturate(1.-u.x),1.44)):lerp(429.,793.,u.x);
        float2 lid=lidsB(x);
        float shut=closeB();
        if(k==5){p=float2(x,lerp(lid.x-2.,lid.y+1.,u.y));d.xy=p;d.zw=gazeB();return faceB(p);}
        else{
            bool top=k==6;
            p=float2(x,top?lid.x+2.-u.y*118.:lid.y-1.64+u.y*62.);
            d.xy=p;d.z=1.-smoothstep(.81,1.,u.y);
            float uEye=saturate((x-488.)/264.);
            float seam=344.-9.9*uEye+18.*sin(3.14159*uEye);
            float target=top?seam-lid.x+1.1:seam-lid.y-1.;
            float contour=band2(x,531.,684.,86.);
            float arc=top?55.*contour:-24.*contour;
            float blend=smoothstep(.06,.58,u.y);
            p.y+=shut*lerp(target*band2(x,489.,751.,12.),arc,blend)*(1.-smoothstep(.045,1.,u.y));
            return faceB(p);
        }
    }else if(k==8){
        p=mattePt(u,float4(350,385,890,555));d.xy=p;return faceB(p);
    }else if(k==9){
        p=mattePt(u,float4(830,409,884,506));d.xy=p;return pullB(p);
    }else if(k==10){
        p=mattePt(u,float4(779,745,925,799));d.xy=p;return p;
    }else if(k==11||k==12){
        float2 c=fallB();float s=saturate((tm-4.93)/1.1);
        d.z=(1.-smoothstep(9.8,11.48,tm))*(.98+.02*cos(turn));d.w=s;
        p=rect2(u,float2(741,495),float2(39,32));d.xy=p;
        float2 anchor=k==12?c:c+float2(3.,11.-s*8.);
        return anchor+roll2(p-float2(741,495),-s*5.3)*(1.-.35*s);
    }else if(k==13){p=mattePt(u,float4(718,478,762,516));d.xy=p;return faceB(p);}
    else if(k==14){d.x=offeringB();return rect2(u,offerB(float2(1326,856))+float2(34,61),float2(992,155));}
    else if(k==15){p=mattePt(u,float4(817,421,1824,1055));d.xy=p;return offerB(p);}
    else if(k==16||k==17){
        p=mattePt(u,k==16?float4(982,541,1149,665):float4(1149,578,1297,704));d.xy=p;
        float2 c=k==16?float2(1061,638):float2(1210,678);
        p=swing2(p,c,(k==16?-.023:.019)*sin(4.*turn-.74)+(k==16?.04:-.043)*offeringB());
        return offerB(p);
    }else if(k==18){d.x=.05+.47*flash2(tm,2.81,.64);return rect2(u,pullB(float2(847,431)),float2(64,67));}
    else if(k==19){d.x=.04+.47*flash2(tm,7.27,.67);return rect2(u,float2(903,306),float2(71,77));}
    else return dust2(u,k,float4(609,89,1320,685),2.33,d);
}
float3 gazeColorB(float2 p,float2 offset){
    float2 lid=lidsB(p.x);
    float f=saturate((p.y-lid.x)/max(.5,lid.y-lid.x));
    float2 v=p-float2(682.,383.)-offset;
    float2 iris=float2((v.x+.27*v.y)/46.88,v.y/59.8);
    float r=length(iris);
    float2 black=(v-float2(12.,-.6))/float2(20.9,26.);
    black.x+=black.y*.31;
    float3 dark=float3(.11,.018,.002),amber=float3(.843,.212,.003);
    float3 honey=lerp(dark,amber,saturate(.775+iris.y*.74-iris.x*.11));
    float ray=atan2(iris.y+.001,iris.x);
    honey*=.96+.075*sin(ray*18.+1.)+.057*sin(33.*ray+.15);
    honey=lerp(honey,dark,smoothstep(.88,.982,r));
    honey=lerp(honey,float3(.036,.006,.002),smoothstep(.96,1.01,r));
    honey=lerp(honey,float3(.0005,.0002,.0004),1.-smoothstep(.961,1.05,length(black)));
    float dotR=length((v-float2(18.5,-32.))/float2(10.5,10.5));
    honey=lerp(honey,float3(1.14,.744,.245),1.-smoothstep(.926,1.035,dotR));
    float3 ivory=lerp(float3(.843,.255,.106),float3(1.,.545,.132),f);
    float rim=pow(1.-saturate(abs((p.x-649.)/205.)),.48);
    ivory*=.73+.31*rim;
    float shadow=1.-smoothstep(.19,.215,f);
    ivory*=lerp(float3(1.,1.,1.),float3(.54,.37,.4),shadow);
    float3 result=lerp(honey,ivory,smoothstep(1.008,1.044,r));
    float nearEdge=1.-smoothstep(1.5,4.2,min(p.y-lid.x,lid.y-p.y));
    return lerp(result,paper(p),nearEdge);
}
float3 bakeB(float2 p,float3 c){
    float a=.032*sin(turn*2.-.21)+.03*offeringB();
    return c*(1.+a*blur2(p,float2(1044,344),float2(755,559)));
}
float4 shade2(int k,float2 u,float2 pos,float4 d){
    float2 p=d.xy;
    if(k==0){
        float3 c=paper(pos);
        float area=max(panel2(pos,float4(636,350,1862,1087),72.),smoothstep(572.,914.,pos.x)*smoothstep(208.,421.,pos.y));
        float3 clean=velvet(pos);
        c=lerp(c,clean,area);
        c+=float3(.086,.035,.007)*blur2(pos,float2(128.,104.),float2(92,110))*(1.+.21*sin(turn*6.)+.13*cos(11.*turn));
        return rgba2(bakeB(pos,c),1.);
    }else if(k<3){
        float2 x=(u-.5)*2.;
        return rgba2(float3(1.06,.432,.045),d.x*exp2(-5.9*dot(x,x))*saturate(1.-dot(x,x)));
    }else if(k==3){
        float3 c=paper(p);
        return rgba2(bakeB(pos,c),panel2(u,float4(0,0,1,1),.23));
    }else if(k==4){
        float3 c=lerp(paper(p),velvet(p),max(panel2(p,float4(686,343,1103,920),38.),panel2(p,float4(665,459,1006,549),20.)));
        float4 mask=ink(_Cut,uvAt(p));
        float2 grip=offerB(float2(962,602))+float2(12,17);
        c*=1.-.43*blur2(pos,grip,float2(121,62));
        return rgba2(bakeB(pos,c),mask.a);
    }else if(k==5){return rgba2(bakeB(pos,gazeColorB(p,d.zw)),band2(p.x,492.,749.,3.));}
    else if(k==6||k==7){
        float3 c=paper(p);
        if(k==7)c=lerp(c,velvet(p),panel2(p,float4(710,380,812,539),18.));
        c=lerp(c,min(c,float3(.028,.006,.002)),(1.-smoothstep(.007,.032,u.y))*closeB()*band2(p.x,496.,745.,4.));
        return rgba2(bakeB(pos,c),d.z*band2(p.x,474.,762.,28.));
    }else if(k==8){
        float3 c=velvet(p);
        float topBound=439.-58.*pow(saturate((p.x-665.)/192.),2.);
        float a=panel2(p,float4(357,topBound,883,545),17.);
        return rgba2(bakeB(pos,c),a);
    }else if(k==9){return rgba2(bakeB(pos,paper(p)),ink(_Cut,uvAt(p)).g);}
    else if(k==10){return rgba2(paper(p),ink(_Cut,uvAt(p)).b);}
    else if(k==11){return rgba2(float3(.049,.007,.001),d.z*.76*ink(_Cut,uvAt(p)).b);}
    else if(k==12){return rgba2(paper(p),d.z*ink(_Cut,uvAt(p)).b);}
    else if(k==13){return rgba2(paper(p),smoothstep(10.65,11.94,tm)*ink(_Cut,uvAt(p)).b);}
    else if(k==14){
        float2 v=(u-.5)*2.;
        return rgba2(float3(.022,.004,.003),(.54-d.x*.12)*(1.-smoothstep(.48,1.,dot(v,v))));
    }else if(k==15){
        float4 cut=ink(_Cut,uvAt(p));
        float3 c=paper(p);
        float3 leather=lerp(float3(.072,.009,.004),float3(.016,.002,.001),u.y*.7);
        c=lerp(c,leather,cut.g*.993);
        return rgba2(bakeB(pos,c),cut.r);
    }else if(k==16||k==17){
        float3 c=paper(p);
        c+=float3(.121,.054,.012)*offeringB()*saturate(c.g*2.);
        return rgba2(bakeB(pos,c),ink(_Cut,uvAt(p)).g);
    }else if(k<20){return glint2(u,d.x,.04);}
    else return speck2(u,d,.46);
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
