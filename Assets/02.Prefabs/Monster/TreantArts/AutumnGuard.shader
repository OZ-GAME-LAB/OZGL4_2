Shader "CHA/Monster/AutumnGuard"{
Properties { _Hot("Edge",Color)=(1,1,1,1) _Cool("Depth",Color)=(1,1,1,1) }
SubShader{
Tags {"RenderType"="Transparent" "Queue"="Transparent+12" "RenderPipeline"="UniversalPipeline"}
Pass {
Blend One One
ZWrite Off
ZTest LEqual
Cull Off
HLSLPROGRAM
#pragma vertex vs
#pragma fragment ps
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
CBUFFER_START(UnityPerMaterial)
float4 _Hot, _Cool, _Left, _Right, _HandL, _HandR;
float _TimeFrame, _Gain, _PassFX;
CBUFFER_END
struct Input {float4 pos:POSITION;float3 n:NORMAL;float2 uv:TEXCOORD0;float4 m:COLOR;};
struct Output {float4 clip:SV_POSITION;float3 wp:TEXCOORD0;float2 uv:TEXCOORD1;float4 m:TEXCOORD2;float3 n:TEXCOORD3;};
Output vs(Input v){
 Output o;
 o.wp=TransformObjectToWorld(v.pos.xyz);o.n=TransformObjectToWorldNormal(v.n);
 if(_PassFX<.5) o.wp+=o.n*.012;
 o.clip=TransformWorldToHClip(o.wp);o.uv=v.uv;o.m=v.m;
 return o;
}
float hash21(float2 p){
 float3 p3=frac(float3(p.xyx)*.1031);
 p3+=dot(p3,p3.yzx+33.33);
 return frac((p3.x+p3.y)*p3.z);
}
float valueNoise(float2 p){
 float2 i=floor(p);float2 u=frac(p);u=u*u*(3-2*u);
 return lerp(lerp(hash21(i),hash21(i+float2(1,0)),u.x),lerp(hash21(i+float2(0,1)),hash21(i+1),u.x),u.y);
}
float river(float2 p){
 return valueNoise(p)*.55+valueNoise(float2(p.x+p.y,p.y-p.x)*1.77+7)*.29+valueNoise(p*5.17)*.16;
}
float sleeve(float3 p,float3 a,float3 b){
 float3 axis=b-a;
 float u=saturate(dot(p-a,axis)/max(.0001,dot(axis,axis)));
 float d=length(p-lerp(a,b,u));
 return (1-smoothstep(.27,.67,d))*(.35+.65*u);
}
half4 ps(Output o):SV_Target{
 float t=_TimeFrame/60.0;
 if(_PassFX>.5){
  float k=o.uv.y;float x=o.uv.x;
  float2 uv=float2(x*1.65+o.m.x*46,k*4.5-5*t);
  float w=river(uv+river(uv*1.41+float2(t,0))*1.56);
  float d=abs(x*2-1);float mask=pow(saturate(1-d*d),2.25)*smoothstep(0,.18,k)*(1-smoothstep(.19,.99,k));
  float veil=smoothstep(.26+k*.28,.76,w);
  float strength=mask*veil*o.m.y*_Gain;
  return half4(lerp(_Cool.rgb,_Hot.rgb,saturate(w*1.21-k*.71))*strength,0);
 }
 float amount=max(sleeve(o.wp,_Left.xyz,_HandL.xyz),sleeve(o.wp,_Right.xyz,_HandR.xyz));clip(amount-.01);
 float facing=abs(dot(normalize(o.n),normalize(GetCameraPositionWS()-o.wp)));
 float2 q=o.wp.xz*float2(2.7,3.1)+float2(o.wp.y*1.7,-o.wp.y*3.1+t*1.22);
 float n=river(q+river(q*1.34)*1.85);
 float rim=pow(1-saturate(facing),2);
 float a=smoothstep(.08,.98,amount+.33*(n-.5)-.39*(1-saturate(_Gain)));
 float noise=smoothstep(.20,.85,n);
 float power=(.15+.56*noise+.92*rim);
 float3 ink=lerp(_Cool.rgb,_Hot.rgb,saturate(.72*rim+.28*noise+.18*amount));
 return half4(ink*a*power*_Gain,0);
}
ENDHLSL
}
}
}
