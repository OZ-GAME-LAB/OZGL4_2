Shader "Hidden/GameLab/Illustration/Quill" {
  Properties {
     _Source ("Source", 2D) = "white" {}
     _Seconds ("Time", Float) = 0
     _Period ("Period", Float) = 12
     _Tile ("Source UV", Vector) = (0,0,1,1)

 _Back ("_Back", 2D) = "white" {}
 _Cut ("_Cut", 2D) = "white" {}
 _Ink ("_Ink", 2D) = "white" {}
 _Moves ("_Moves", 2D) = "white" {}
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
sampler2D _Ink;
sampler2D _Moves;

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

// The pen track and wet ink share one hand-authored timeline in the coordinates of the paper.
static const float2 nibQ=float2(935.0,659.0);
float4 travelQ(){
    float4 s=ink(_Moves,float2((.5+1023.*cycle)/1024.,.5));
    return float4(s.xy*float2(184,67)+float2(912,627)-nibQ,s.z-.5,s.w);
}
float2 armQ(float2 p,float4 q){
    float influence=smoothstep(271.,802.,p.x+.20*(654.-p.y));
    float x=saturate((p.x-347.)/475.);
    float lift=sin(turn*3.-.55);
    float2 outp=swing2(p,nibQ,.066*q.z-.029*q.w+.008*lift);
    float2 elbow=float2(q.x*.77*x,q.y*.15*x+4.2*lift+.062*q.x);
    return lerp(p+elbow,outp+q.xy,influence);
}
float2 penQ(float2 p,float4 q){
    float a=.08*q.z-.035*q.w+.011*sin(turn*3.-.26)+.009*sin(turn*8.-.3)*q.w;

    float2 at=swing2(p,nibQ,a)+q.xy;
    float loose=pow(saturate((757.-p.x)/283.),2.);
    float w=loose*(6.9*sin(turn*4.-loose)+3.7*sin(turn*7.-loose)+4.*q.w);
    return at+float2(.51*w,-.85*w);
}
float2 hoodQ(float2 p){
    float edge=panel2(p,float4(-140,0,1160,941),82.);
    float head=cover2(p,float2(275,211),float2(492,424));
    float strand=cover2(p,float2(346,234),float2(74,171));
    float breath=sin(3.*turn-.24-.002*p.x);
    float dip=band2(tm,3.32,8.63,1.61);
    float2 shift=float2(3.7*breath+5.8*dip,4.6*breath+4.9*dip)*head;
    shift.x+=strand*(5.2*sin(4.*turn+.018*p.y)+2.*sin(6.*turn));
    float torso=cover2(p,float2(341,530),float2(340,390));
    shift+=torso*float2(2.7*sin(3.*turn-.4)+6.*dip,5.5*breath+1.76*dip);
    shift.y+=cover2(p,float2(741,846),float2(323,144))*2.82*sin(turn*3.-p.x*.005);
    return p+edge*shift;
}
float2 pairQ(float2 p){
    float l=1.-smoothstep(1287.,1323.,p.x);
    float pin=panel2(p,float4(1199,91,1398,310),31.)*(1.-smoothstep(178.,282.,p.y));
    return p+float2(3.6*sin(2.*turn+.43*l)+1.7*cos(turn*3.),1.86*sin(turn*4.-l)+.8*sin(2.*turn))*pin;
}
float2 pivotQ(){return float2(1381.4,705.8);}
float needleQ(){return .018*sin(4.*turn)+.121*sin((tm-1.12)*6.1)*flash2(tm,1.7,1.7)-.094*sin((tm-8.93)*5.9)*flash2(tm,9.14,1.86);}
float2 axisQ(float2 p,float s){
    return pivotQ()+roll2((p-pivotQ())*float2(1.,1.947),s)*float2(1.,.514);
}
float2 pose(int k,float2 u,out float4 d){
    d=0;
    float2 p=0;
    if(k==0){p=u*paperSize;d.xy=p;return p;}
    if(k==1){p=mattePt(u,float4(1195,93,1401,310));d.xy=p;return pairQ(p);}
    if(k<9){
        float w=hash2(k),t=frac(cycle*((k&1)==1?1.:2.)+hash2(k*5));
        float2 c=float2(1142.+197.*w+97.*t+23.*sin(14.*t+47.*w),-28.+345.*t);
        d=float4(c,sin(32.*w+16.*t)*.32+.69,.58*smoothstep(0.,.04,t)*smoothstep(0.,.17,1.-t));
        return c+roll2((u-.5)*float2(27.,24.*d.z)*(1.-w*.5),w*15.+t*13.);
    }
    if(k==9){return mattePt(u,float4(884,369,1236,721));}
    if(k==10||k==11){
        float4 q=travelQ();
        if(k==10){
            p=mattePt(u,float4(344,398,951,786));d.xy=p;
            return armQ(p,q)+float2(7.5,10.+4.2*q.w);
        }
        p=nibQ+q.xy;
        d.xy=p;d.z=q.w;
        return p+float2(0,q.w*14.)+(u-float2(.94,.5))*float2(215,69);
    }
    if(k==12){p=mattePt(u,float4(308,406,909,797));d.xy=p;return armQ(p,travelQ());}
    if(k==13||k==14){
        float4 q=travelQ();
        p=mattePt(u,k==13?float4(446,231,848,539):float4(865,568,952,669));
        d.xy=p;d.z=q.w;return penQ(p,q);
    }
    if(k==15){p=mattePt(u,float4(-1,-1,1121,943));d.xy=p;return hoodQ(p);}
    if(k==16){
        p=rect2(u,pivotQ(),float2(188,101));d.xy=p;
        return axisQ(p,needleQ());
    }
    if(k==17){d.x=.084+.43*flash2(tm,2.47,.96)+.34*flash2(tm,9.52,.74);return rect2(u,float2(1486,448),float2(90,64));}
    if(k==18){d.x=.05+.4*flash2(tm,8.97,.47);return rect2(u,penQ(float2(906,614),travelQ()),float2(52,43));}
    return dust2(u,k,float4(531,50,1500,580),2.03,d);
}
float3 noonQ(float2 p,float3 c){
    float lane=p.x+.55*p.y+43.*sin(turn*2.0+.002*p.y)+12.*cos(turn*3.0);
    float beam=blur2(float2(lane,0),float2(1363.,0),float2(153,2));
    float back=blur2(p,float2(1290,249),float2(215,224));
    c*=.987+.025*sin(2.*turn-.4+p.x*.004)+.058*beam;
    return c+float3(.108,.056,.023)*(.72+.28*cos(2.*turn))*back;
}
float needleMaskQ(float2 p){
    float2 v=p-pivotQ();
    float halfW=max(.24,min((p.x-1301.)*.106,(1456.-p.x)*.109));
    float mid=705.5-v.x*.443;
    float axis=smoothstep(-.72,.84,halfW-abs(p.y-mid))*band2(p.x,1303.,1453.,2.2);
    return max(axis,1.-smoothstep(11.5,13.,length((v+float2(0,2))*float2(1,1.68))));
}
float4 shade2(int k,float2 u,float2 pos,float4 d) {
    float2 p=d.xy;
    if(k==0){
        float3 c=paper(p);float4 mask=ink(_Cut,uvAt(p));
        float opening=saturate(mask.a*1.49);
        // Register the new blank paper to the spine and page edge in the approved painting.
        float f=saturate((p.y-374.)/399.);
        float spine=899.-157.*f;
        float book=smoothstep(334.,364.,p.y);
        float2 back=p;
        float join=1.-smoothstep(12.,370.,abs(p.x-spine));
        back.x+=book*lerp(-4.,-71.,f)*join;
        back.y+=book*(10.-24.*f)*join;
        float3 bg=velvet(back);
        float page=band2(p.y,370.,734.,16.)*(1.-smoothstep(898.,980.,p.x));
        bg*=1.+.011*page;
        float sub=mask.b*(1.-smoothstep(381.,422.,p.x));
        float cut=opening*band2(p.y,198.,741.,8.);
        c=lerp(c,bg,cut);
        c=lerp(c,velvet(float2(p.x-89.,p.y)),sub*(1.-smoothstep(335.,371.,p.y)));
        float pair=panel2(p,float4(1212,107,1381,288),16.);
        c=lerp(c,paper(float2(1213.,p.y)),pair*.16);
        float needle=needleMaskQ(p);
        float mid=705.5-(p.x-1381.4)*.443;
        float underMask=band2(p.x,1307.,1449.,6.)*band2(p.y-mid,-1.5,2.,2.);
        float restore=max(needle,max(needleMaskQ(p+float2(0,3.)),underMask));
        float2 underP=float2(p.x,1414.5-p.y);
        float2 rel=underP-float2(1381,707);
        underP=float2(1381,707)+rel*(1.-.19*smoothstep(69.,97.,length(rel*float2(1,1.89))));
        float3 under=paper(underP);
        c=lerp(c,under*.94,restore);
        c*=1.-needleMaskQ(axisQ(p-float2(0,3.1),-needleQ()))*.27;
        return float4(noonQ(p,c),1.);
    }
    else if(k==1){return rgba2(noonQ(p,paper(p)),panel2(p,float4(1196,94,1399,308),14.));}
    else if(k<9){
        float2 v=(u-.5)*2.;float f=length(v);
        float a=smoothstep(0.,.64,.77-f-.11*sin(5.*atan2(v.y+.001,v.x)));
        return rgba2(float3(.98,.381,.028),a*d.w*panel2(pos,float4(1136,-40,1410,312),13.));
    }
    else if(k==9){
        float4 a=ink(_Ink,u);
        float registerLine=1.-smoothstep(.19,.51,a.b);
        float progress=smoothstep(12.*a.g-.065,12.*a.g+.015,tm);
        float hand=progress*(1.-smoothstep(10.63,11.94,tm));
        float pressure=lerp(.90*hand,.862,registerLine);
        return rgba2(float3(.052,.013,.005),a.a*pressure);
    }
    else if(k==10){
        float2 v=uvAt(p);
        float blur=inkLod(_Cut,v,3.4).r*.38+inkLod(_Cut,v,4.34).r*.62;
        return rgba2(float3(.023,.004,.001),blur*.82);
    }
    else if(k==11){
        float tip=1.-smoothstep(.905,.97,u.x);
        float y=u.y-.50+(1.-u.x)*.22;
        float w=.037+.25*(1.-u.x)+.052*d.z;
        return rgba2(float3(.036,.009,.004),tip*.62*exp2(-y*y/(w*w))*smoothstep(0.,.31,u.x)*(1.-.47*d.z));
    }
    else if(k==12){
        return rgba2(noonQ(pos,paper(p)),ink(_Cut,uvAt(p)).r);
    }
    else if(k==13||k==14){
        float3 c=paper(p);
        float intensity=flash2(tm,3.,1.56)+flash2(tm,9.61,1.3);
        float shine=blur2(p,float2(729.+55.*sin(turn*3.),384.),float2(121,85));
        c+=float3(.21,.097,.015)*shine*intensity*saturate(c.r*2.);
        return rgba2(noonQ(pos,c),ink(_Cut,uvAt(p)).g);
    }
    else if(k==15){return rgba2(noonQ(pos,paper(p)),ink(_Cut,uvAt(p)).b);}
    else if(k==16)return rgba2(noonQ(p,paper(p)),needleMaskQ(p));
    else if(k<19)return glint2(u,d.x,-.36);
    else return speck2(u,d,.63);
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
