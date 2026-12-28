Shader "GameLab/Unlock/Observatory"{
 Properties{[PerRendererData] _MainTex("Chamber",2D)="black"{}}
 SubShader{
 Tags{"Queue"="Transparent" "RenderType"="Transparent"}
 Cull Off ZWrite Off ZTest [unity_GUIZTestMode] Blend SrcAlpha OneMinusSrcAlpha
 Pass{
 CGPROGRAM
 #pragma target 3.5
 #pragma vertex vert
 #pragma fragment frag
 #include "UnityCG.cginc"
 struct app {float4 vertex:POSITION;float4 color:COLOR;float2 uv:TEXCOORD0;};
 struct pix {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;float a:COLOR;};
 pix vert(app v){pix o;o.pos=UnityObjectToClipPos(v.vertex);o.uv=v.uv;o.a=v.color.a;return o;}
 sampler2D _MainTex;
 float4 _Clock,_Open;
 float hash(float2 p){
    float3 q=frac(p.xyx*float3(.1031,.103,.0973));
    q+=dot(q,q.yzx+33.33);
    return frac((q.x+q.y)*q.z);
 }
 float dust(float2 sta,float t){
    float2 id=floor(sta);
    float r=hash(id+9.3);
    float2 v=frac(sta)-.5+.34*float2(sin(r*13+t*.37),cos(r*49+t*.3));
    float k=dot(v,v);
    float f=sin(r*4.1+t*(r+.4));
    return (.26+.74*f*f)*(.15*exp2(-110*k)+exp2(-k*(170.+3100.*r)));
 }
 float4 frag(pix i):SV_Target {
    float t=_Clock.x;
    float awake=smoothstep(.42,2.74,t);
    float2 p=(i.uv-.5)*float2(1920.,1080.);
    float2 uv=(i.uv-.5)*(.89-.048*awake-.003*t)+float2(.518,.482);
    float3 room=tex2D(_MainTex,uv).rgb;
    #ifndef UNITY_COLORSPACE_GAMMA
       room=LinearToGammaSpace(room);
    #endif
    float3 brass=float3(1.,.62,.26),ice=float3(.31,.63,1.);
    float2 a=abs(p);
    float edge=length(p/float2(1140.,810.));
    float rim=1.-smoothstep(.63,1.13,edge)*.84;
    float candle=1.+.055*sin(t*8.)+.035*cos(t*17.);
    float dx=p.x-93.-.42*p.y;
    float shaft=.34+.18*sin(dx*.045+.23*t)+.34*sin(dx*.0091-t*.62)+.14*cos(dx*.032-t*.23);
    float light=exp2(-abs(dx)/430.)*smoothstep(-395.,380.,p.y)*(.44+shaft*.52);
    float3 col=room*(.52+candle*.075)*float3(.98,1.,1.17);
    col+=ice*(.035+light*.16);
    col*=1.-.71*exp2(-length((p-float2(0,42))/float2(612.,411.)));
    col*=.98-.44*exp2(-length((p-float2(-349,157))/float2(135.,330.)));
    col+=brass*.19*candle*exp2(-abs(a.x-799.)*.009-abs(p.y-46.)*.008);
    col*=rim;
    float speck=dust((p-float2(6,18)*t)/92.,t)*.79+dust((p-float2(-18,37)*t)/169.,t)*.66;
    col+=lerp(brass,ice*.85,saturate(p.y/500.+.4))*speck*rim;
    col+=brass*exp2(-length((p-float2(0,-273))/float2(351.,145.)))*(.29+_Clock.w*.69);
    float lifting=smoothstep(.0,.53,t);
    float penumbra=length(float2(p.x/(412.+176.*awake),(p.y+395.-64.*lifting)/63.));
    col*=1.-.58*exp2(-penumbra*penumbra*1.67)*(1.-smoothstep(1.43,2.33,t));
    col+=(hash(floor(p))-.5)/196.;
    #ifndef UNITY_COLORSPACE_GAMMA
       col=GammaToLinearSpace(max(col,0.));
    #endif
    return float4(col,i.a);
 }
 ENDCG
 }
 }
}
