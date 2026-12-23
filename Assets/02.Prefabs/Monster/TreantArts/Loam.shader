Shader "OZGL4/Treant/Loam"
{
 SubShader {
 Tags {"RenderType"="Opaque" "Queue"="Geometry+7" "RenderPipeline"="UniversalPipeline"}
 Pass {
 Cull Off
 ZWrite On
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
 struct I { float4 p:POSITION; float4 c:COLOR; float3 uv:TEXCOORD0; };
 struct O { float4 p:SV_POSITION; float4 c:COLOR; float3 uv:TEXCOORD0; };
 O vert(I v) { O o; o.p=TransformObjectToHClip(v.p.xyz); o.c=v.c; o.uv=v.uv; return o; }
 sampler2D _Noise;
 half4 frag(O i):SV_Target{
  float d=LinearToSRGB(tex2D(_Noise,i.uv.xy).rgb).r;
  float3 c=i.c.rgb*(.59+.55*d+.33*LinearToSRGB(tex2D(_Noise,i.uv.xy*3.25).rgb).r);
  return half4(SRGBToLinear(c),1);
 }
 ENDHLSL
 }
 }
}
