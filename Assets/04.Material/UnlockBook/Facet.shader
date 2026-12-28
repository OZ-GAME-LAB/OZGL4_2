Shader "GameLab/Unlock/Facet" {
 Properties { [PerRendererData] _MainTex("Empty",2D)="white"{} }
 SubShader{
 Tags{"Queue"="Transparent" "RenderType"="Transparent"}
 Cull Off ZWrite Off ZTest [unity_GUIZTestMode] Blend One One
 Pass{
 CGPROGRAM
 #pragma target 3.5
 #pragma vertex vert
 #pragma fragment frag
 #include "UnityCG.cginc"
 struct app {float4 vertex:POSITION;float4 color:COLOR;float2 uv:TEXCOORD0;};
 struct pix {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;float a:COLOR;};
 pix vert(app v){pix o;o.pos=UnityObjectToClipPos(v.vertex);o.uv=v.uv;o.a=v.color.a;return o;}
 float4 _Moment,_Lens,_Aura;
 float sq(float v){return v*v;}
 float hash(float2 p){float3 q=frac(p.xyx*float3(.1031,.103,.0973));q+=dot(q,q.yzx+33.33);return frac((q.x+q.y)*q.z);}
 float sparkle(float2 p,float amp){
    float2 v=abs(p);
    return amp*(.57*exp2(-length(v)*20.)+exp2(-length(v)*116.)+
       .82*exp2(-v.x*10.-v.y*320.)+.94*exp2(-v.y*8.-v.x*340.));
 }
 float4 frag(pix i):SV_Target {
    float2 p=(i.uv-.5)*5.6;
    float t=_Moment.x,impact=_Moment.y,age=_Moment.z,seed=_Lens.w;
    float3 light=_Aura.rgb, white=lerp(light,float3(1.,.95,.88),.71);
    float height=_Lens.z;
    float bottom=p.y+height;
    float y=saturate(bottom/height);
    float d=length(p), a=atan2(p.y,p.x);
    float edge=1.-smoothstep(1.93,2.76,d);
    if(_Moment.w>.5){
        // Shared champagne illumination with a small glint where the item came to rest.
        float focus=_Aura.w;
        float falloff=exp2(-sq(d)*1.82);
        float under=length(float2(p.x,bottom*5.6));
        float halo=exp2(-abs(p.x)*2.8)*smoothstep(.0,.28,bottom)*(1.-smoothstep(.03,.93,p.y));
        float3 result=light*((.27+.17*focus)*falloff+.078*halo+.20*exp2(-under*3.1));
        result+=white*(.30+.53*focus)*exp2(-abs(bottom)*200.-abs(p.x)*4.8);
        result+=white*impact*(.63*exp2(-d*1.96)+.42*exp2(-abs(p.x)*96.-abs(p.y)*1.77));
        float sparkleAt=.47+.21*cos(t*.77);
        result+=white*sparkle(p-float2(sparkleAt,.38),focus*.58);
        #ifndef UNITY_COLORSPACE_GAMMA
          result=GammaToLinearSpace(max(0.,result))+.074*result;
        #endif
        return float4(result*edge*i.a,0.);
    }
    float shaft=atan2(p.x,bottom+.15);
    float col=exp2(-abs(shaft)*4.)*smoothstep(-.02,.07,bottom)*(1.-smoothstep(-.39,1.37,p.y));
    float rays=pow(abs(sin(shaft*15.+.44*sin(t*2.+shaft*66.)+seed)),5.);
    float bloom=exp2(-d*d*1.9);
    float3 c=light*(.75*bloom+.15*exp2(-d*.94));
    c+=light*col*(.2+.21*rays+.11*cos(shaft*46.+t));
    float core=length(float2(p.x,bottom*4.28));
    c+=light*(.48*exp2(-core*2.91)+.34*exp2(-abs(core-.63)*68.)+.09*exp2(-abs(core-.79)*140.));
    c+=white*.56*exp2(-abs(bottom)*106.-abs(p.x)*2.58);
    float diffract=abs(cos(a*21.+sin(a*17.+t*.37)+t));
    c+=white*impact*(.29+.58*pow(diffract,8.))*exp2(-d*.93);
    c+=white*impact*(exp2(-abs(p.x)*87.-abs(p.y)*1.77)+.38*exp2(-abs(p.y)*119.-abs(p.x)*1.62));
    // Moving arcs wind up from the book and cradle each relic without a rigid frame.
    [unroll]for(int q=0;q<2;q++){
        float side=q==0?1.:-1.;
        float x=p.x*side;
        float turn=sin(t*1.41+seed+side*.66)*.18;
        float lean=turn+x*.37;
        float curve=(p.y+(1.-x*x)*(.41+turn)-lean);
        float m=exp2(-abs(curve)*120.)+.19*exp2(-abs(curve)*17.);
        float front=abs(x-.79+.21*cos(t*1.91+seed+side));
        c+=light*m*smoothstep(-.77,1.,x)*(1.-smoothstep(.78,1.13,x))*(.49+exp2(-front*8.));
        c+=white*sparkle(float2(front,curve),.31+.33*sq(cos(t*1.8+side)));
    }
    [unroll]for(int j=0;j<3;j++){
        float x=p.x*(7.+j*3.);
        float k=hash(float2(floor(x)+j,seed+73.44*j));
        float v=frac(k*20.+(t+3.)*(.16+.15*k));
        float2 z=float2((frac(x)-.5-.32*sin(k*18.+t))/(7.+j*3.),bottom-(height+1.25)*v);
        c+=white*sparkle(z,(1.-smoothstep(.49,1.28,abs(p.x)))*sq(sin(v*3.14159))*sq(cos(t*2.41+k*12.)));
    }
    #ifndef UNITY_COLORSPACE_GAMMA
      c=GammaToLinearSpace(max(0.,c))+c*.085;
    #endif
    return float4(c*edge*i.a,0.);
 }
 ENDCG
 }
 }
}
