Shader "Hidden/GameLab/Illustration/Predator" {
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

// Only the leather yields. The charms hang from two separate fittings.
// The glove is behind the edges of the open zipper, not attached to its teeth.
float breatheH(){return .72*sin(turn*3-.46)+.28*sin(turn*5+.86);}
float hushH(){return flash2(tm,2.07,.87)+.74*flash2(tm,8.38,1.18);}
float bellH(float t){return flash2(t,1.76,.82)+.67*flash2(t,8.1,.87);}
float strikeH(float t){
    return .64*sin((t-1.4)*6.283)*flash2(t,1.67,1.45)+.43*sin((t-7.65)*6.283)*flash2(t,7.9,1.62);
}
float2 tremorH(float2 p){
    float b=breatheH(),pulse=hushH(),shrink=1.-smoothstep(530.,985.,p.y);
    float w=panel2(p,float4(476,0,1672,941),116.)*shrink;
    float move=(1.-smoothstep(510.,716.,p.y))*smoothstep(165.,410.,p.y)*cover2(p,float2(1092,534),float2(372,244));
    float up=1.-smoothstep(528.,570.,p.y);
    return (float2(-5.*pulse+3.7*sin(2.*turn+.4)+.007*b*(p.x-1110.),-7.*b-5.1*pulse)*w
       +float2(-4.2*pulse,lerp(-11.,19.,up)*pulse-4.*sin(5.*turn)*up)*move);
}
float2 skinH(float2 p){return p+tremorH(p);}
float2 lidsH(float x){
    float t=clamp((x-1210.)/210.,-1.,1.);
    float y0=328.0673+t*(-64.2696+t*(-2.9872+t*(28.6898+t*7.1271)));
    float y1=386.6462+t*(-29.2259+t*(-54.8705+t*(-7.6862-t*1.6169)));
    return float2(y0,max(y0+.08,y1));
}
float slitH(){
    float b=blink2(tm,3.94)+blink2(tm,9.86)+.66*blink2(tm,10.23);
    return saturate(b+.15*hushH()+.026+.024*sin(turn*4.));
}
float2 lookH(){
    float side=band2(tm,1.39,3.87,.254),right=band2(tm,6.27,7.59,.28),down=band2(tm,8.0,9.83,.184);
    return float2(-88.*side+48.*right-67.*down+3.5*sin(turn*3.),40.*side-1.*right+42.*down+2.8*cos(turn*2.));
}
float2 lipH(float x){
    float t=(x-1085.)/328.;
    float bot=632.-120.*t*t-16.*t;
    float top=496.-31.*exp2(-pow(abs((x-1000.)/113.),2))+8.*sin((x-1120.)*.011);
    return float2(top,max(bot,top+1.));
}
float2 pendH(float2 p,int side){
    float2 pivot=side==0?float2(750,434):float2(1568,447);
    float w=smoothstep(0.,164.,p.y-pivot.y);
    float s=side==0?1.:-.74;
    float swing=.033*sin(turn*5-.36*w)+.115*s*strikeH(tm-.08*w-(side==0?.06:.26))+.018*cos(9.*turn-.6*w);
    float2 at=swing2(p,pivot,swing);
    return at+tremorH(pivot)+float2(2.8*sin(6.*turn)*w,0);
}
float2 pose(int k,float2 u,out float4 d){
    d=0;
    float2 p=0;
    if(k==0){
        p=u*paperSize;
        float w=cover2(p,float2(682,340),float2(115,253));
        float b=bellH(tm);
        d.xy=p;
        return skinH(p)+w*float2(.6*sin(turn*2),.4*b);
    }
    else if(k==1){
        p=mattePt(u,float4(731,200,747,229));
        d.xy=p;float2 ctr=float2(739,202);
        return swing2(p,ctr,.224*strikeH(tm+.12)+.028*sin(5.*turn))+float2(.4,0);
    }
    else if(k==2){
        p=mattePt(u,float4(922,468,1280,662));d.xy=p;
        float tuck=flash2(tm,2.42,.56)+.55*flash2(tm,8.81,.86);
        float finger=smoothstep(518.,610.,p.y);
        float trem=sin(14.*turn+(p.x-996.)*.04)*tuck;
        // Pressure shifts an intact gloved hand deeper in the lining; the gold mend stays in view.
        float2 aim=float2(-6.*tuck+2.3*breatheH()+3.*trem,finger*(3.2*trem-5.4*tuck)-4.*hushH()+1.6*cos(3.*turn));
        return p+aim+tremorH(float2(1125.,502.))*.65;
    }
    else if(k==3||k==4){
        p=mattePt(u,k==3?float4(795,397,1383,541):float4(788,490,1390,726));d.xy=p;
        return skinH(p);
    }
    else if(k>=5&&k<=7){
        float x=lerp(1001.,1418.,u.x);float2 lid=lidsH(x);
        float shut=slitH(), amount=(lid.y-lid.x)*shut;
        if(k==5){
            p=float2(x,lerp(lid.x-1.4,lid.y+1.6,u.y));
            d.zw=lookH();d.xy=p;return skinH(p);
        }
        else {
        bool above=k==6;
        float h=u.y*(above?110.:61.);
        p=float2(x,above?lid.x+1.2-h:lid.y-1.1+h);
        d.xy=p;d.z=1.-smoothstep(.81,1.,u.y);
        float2 moved=p;
        moved.y+=amount*(above?.768:-.255)*(1.-smoothstep(0.,1.,u.y));
        return skinH(moved);
        }
    }
    else if(k==8||k==9){
        p=mattePt(u,k==8?float4(615,390,795,719):float4(1465,400,1672,859)); d.xy=p;
        return pendH(p,k-8);
    }
    else if(k==10){p=pendH(float2(690,589),0);d.x=.26+.38*bellH(tm-.25);return rect2(u,p,float2(89,55));}
    else if(k==11){p=pendH(float2(1528,681),1);d.x=.06+.46*flash2(tm,8.51,.32);return rect2(u,p,float2(94,80));}
    else if(k==12){p=skinH(float2(1421,484));d.x=.09+.31*flash2(tm,3.58,.64);return rect2(u,p,float2(76,67));}
    else return dust2(u,k,float4(497,118,966,698),2.36,d);
}
float3 bloodIris(float2 p,float2 sight){
    float2 lid=lidsH(p.x);
    float span=max(.05,lid.y-lid.x);
    float f=saturate((p.y-lid.x)/span);
    float2 dc=(p-float2(1252.7,324.4)-sight)/float2(65.,65.);
    float r=length(dc);float2 n=dc/max(r,.002);
    float light=.68+.3*saturate(f*1.7);
    float2 u=float2(1253.,324.)+dc*float2(65.,65.);
    float2 sl=lidsH(u.x);
    float landing=smoothstep(-.5,5.,u.y-sl.x)*(1.-smoothstep(-5.,0.,u.y-sl.y));
    float3 dark=lerp(float3(.0075,.00038,.0006),float3(.33,.019,.004),saturate(.25+n.y));
    float veins=.82+.13*sin(atan2(n.y,n.x+.000012)*42.+r*4.)+.071*sin(275.*n.x+37.*n.y);
    float3 iris=dark*veins*light*(1.-.86*smoothstep(.69,1.,r));
    iris=lerp(float3(.001,.0004,.0008),iris,smoothstep(.306,.353,r));
    iris=lerp(iris,paper(u),landing*.82);
    float xs=lerp(1083.,1174.,saturate((p.x-1126.)/242.));
    float2 baseY=lidsH(xs);
    float3 whites=paper(float2(xs,lerp(baseY.x,baseY.y,f)));
    float fld=pow(saturate(1.-abs((p.x-1210.)/221.)),.78);
    whites*=.41+.81*fld;
    float keepOriginal=smoothstep(69.,137.,abs(p.x-1253.));
    whites=lerp(whites,paper(p),keepOriginal);
    whites*=1.-.32*(1.-smoothstep(.0,.62,f));
    float3 color=lerp(iris,whites,smoothstep(.968,1.016,r));
    float2 litPt=float2(1270.,319.3)+sight*float2(1.,1.);
    float spark=blur2(p,litPt,float2(5.8,4.8))+.16*blur2(p,litPt,float2(10.4,7.6));
    color+=float3(1.07,.82,.60)*spark*.28;
    return lerp(paper(p),color,smoothstep(.0,7.,min(p.x-1001.,1418.-p.x)));
}
float lightH(float2 p){
    return 1.+.032*breatheH()+(.127*bellH(tm)+.053*sin(turn*2.))*cover2(p,float2(741,365),float2(507,703));
}
float4 shade2(int k,float2 u,float2 pos,float4 d) {
    float2 p=d.xy;
    if(k==0){
        float3 rgb=paper(p);
        float bell=panel2(p,float4(616,459,764,725),21.)*smoothstep(0.,12.,p.y-443.);
        float chain=panel2(p,float4(1463,468,1684,863),20.);
        float hand=panel2(p,float4(874,490,1295,684),22.);
        float mouth=panel2(p,float4(795,447,1380,680),30.);
        float2 lip=lipH(p.x);
        float openM=band2(p.y,lip.x+1.,lip.y-1.,5.)*mouth;
        float restore=max(bell,chain);
        rgb=lerp(rgb,velvet(p)*.84,restore);
        rgb=lerp(rgb,velvet(p)*.73,openM);
        // Cast soft moving shadows behind the pendants.
        float2 center=pendH(float2(695,647),0)+float2(12,14);
        rgb*=1.-.58*blur2(pos,center,float2(69,59))-.51*blur2(pos,pendH(float2(1557,753),1)+float2(15,10),float2(82,124));
        float hide=panel2(p,float4(732,201,746,228),1.35);
        float3 gap=paper(float2(733.2,lerp(212.,227.,saturate((p.y-201.)/22.))));
        rgb=lerp(rgb,gap,hide);
        rgb+=float3(.047,.014,.005)*bellH(tm)*blur2(p,float2(704,226),float2(169,127));
        return float4(rgb*lightH(p),1);
    }
    else if(k==1){float3 c=paper(p);return rgba2(c,(1.-smoothstep(.14,.5,c.r))*panel2(p,float4(734,201,745,227),1.22)*(1.-smoothstep(.1,1.,max(0.,abs(p.x-739.)-.27*(p.y-194.)))));}
    else if(k==2){
        float a=ink(_Cut,uvAt(p)).r;
        float glow=blur2(p,float2(1142,569),float2(119,80))*(.18+.27*hushH());
        return rgba2(paper(p)*(1.+glow)*lightH(p),a);
    }
    else if(k==3||k==4){
        float2 lip=lipH(p.x);
        float a=k==3?smoothstep(422.,453.,p.y)*(1.-smoothstep(lip.x-3.,lip.x+2.,p.y)):smoothstep(lip.y-3.,lip.y+2.,p.y)*(1.-smoothstep(670.,710.,p.y));
        return rgba2(paper(p)*lightH(p),a*band2(p.x,850.,1330.,40.));
    }
    else if(k==5)return rgba2(bloodIris(p,d.zw)*lightH(p),1.);
    else if(k==6||k==7)return rgba2(paper(p)*lightH(p),d.z*band2(p.x,1006.,1414.,4.));
    else if(k==8||k==9){
        float4 cut=ink(_Cut,uvAt(p));
        float3 c=paper(p);float a=k==8?cut.g:cut.b;
        float sq=p.x-.36*p.y+87.*strikeH(tm-.086);
        c+=smoothstep(.04,.45,c.r)*float3(.24,.139,.055)*pow(saturate(1.-abs(sq-(k==8?470.:1267.))*.028),2.);
        return rgba2(c*lightH(p),a);
    }
    else if(k<13)return glint2(u,d.x,.12);
    else return speck2(u,d,.57);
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
