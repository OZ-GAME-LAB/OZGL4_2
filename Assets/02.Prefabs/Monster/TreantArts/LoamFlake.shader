Shader "OZGL4/Treant/LoamFlake"
{
 SubShader {
 Tags {"RenderType"="Transparent" "Queue"="Transparent-6" "RenderPipeline"="UniversalPipeline"}
 Pass {
 Cull Off
 ZWrite Off
 Blend SrcAlpha OneMinusSrcAlpha
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
 struct I { float4 p:POSITION; float4 c:COLOR; float3 uv:TEXCOORD0; };
 struct O { float height:TEXCOORD1; float4 p:SV_POSITION; float4 c:COLOR; float3 uv:TEXCOORD0; };
 O vert(I v) { O o; o.p=TransformObjectToHClip(v.p.xyz); o.height=v.p.y; o.c=v.c; o.uv=v.uv; return o; }
 sampler2D _Debris, _Dirt, _Leaf, _Dust, _Trail;
 half4 frag(O i):SV_Target{
  float t=i.uv.z;
  float2 u=i.uv.xy;
  float a;
  if(t<.5) a=tex2D(_Dirt,u).r;
  else if(t<1.5) a=tex2D(_Debris,u).r*1.66;
  else if(t<2.5) a=tex2D(_Leaf,u).r;
  else if(t<3.5) a=tex2D(_Dust,u).a*tex2D(_Dust,u).r;
  else a=tex2D(_Trail,u).r;
  if (t>2.5) a*=smoothstep(.012,.25,i.height);
  return half4(SRGBToLinear(i.c.rgb),saturate(a)*i.c.a);
 }
 ENDHLSL
 }
 }
}
