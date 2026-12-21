Shader "OZGL4/Knights/DrawSlash" {
 Properties { _MainTex("Soft wrap",2D)="white"{} }
 SubShader { Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Transparent+42" "RenderType"="Transparent"}
 Pass{
 ZWrite Off ZTest LEqual Cull Off Blend SrcAlpha OneMinusSrcAlpha ColorMask RGB
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);

 struct Out {float4 clip:SV_POSITION;float4 uv:TEXCOORD0;float2 power:TEXCOORD1;};
 Out vert(float4 p:POSITION, float4 uv:TEXCOORD0, float3 axis:NORMAL,float2 power:TEXCOORD1){
  Out o;
  float3 side=cross(axis,GetCameraPositionWS()-p.xyz);
  float3 d=side*rsqrt(max(.000001,dot(side,side)));
  o.clip=TransformWorldToHClip(p.xyz+d*uv.z);
  o.uv=uv;o.power=power;return o;
 }
 half4 frag(Out i):SV_Target {
  float x=i.uv.x, y=i.uv.y;
  float end=smoothstep(.0,.12,x)*smoothstep(.0,.14,1-x);
  float side=saturate(1-abs(2*y-1));
  float clock=i.power.y;
  float3 jets=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,float2(x,y)).rgb;
  float3 feather=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,float2(.5+.34*(2*x-1)+.125*sin(clock*.69),saturate(.5+(y-.5)*1.2+.07*sin(x*6-clock)))).rgb;
  float mask=0;
  if(i.uv.w<.5){
    float r=y+.018*(jets.g-.25)+.009*sin(10*x+clock);
    float width=smoothstep(0,.067,r)*smoothstep(0,.09,1-r);
    float density=.24+.35*jets.r+.55*feather.g+.16*jets.b;
    float ridges=.05+.10*sin(31*r+3*jets.g+clock*.38);
    float tail=smoothstep(.0,.98,x)*smoothstep(0,.42,x+.41*jets.g-.07);
    mask=width*(density+ridges)*tail*smoothstep(0,.055,1-x);
  }
  else if(i.uv.w<1.5)mask=(.41*jets.r+.64*feather.g+.45*jets.b)*end;
  else if(i.uv.w<2.5)mask=end*(.28*feather.g+.74*pow(side,2.1)+.39*jets.r);
  else if(i.uv.w<3.5)mask=end*(.79*jets.g+.28*feather.r+.12*jets.b);
  else mask=end*(.55*jets.b+.45*pow(side,2)+.3*feather.r);
  return half4(.00019,.00023,.00032,min(.94,mask*i.power.x));
 }
 ENDHLSL
 }
 }
}
