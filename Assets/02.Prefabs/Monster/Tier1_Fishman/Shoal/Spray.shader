Shader "CHA/Fishman Spray" {
 Properties { _MainTex("Image",2D)="white"{} _Radiance("Emission",Vector)=(1,1,1,1) }
 SubShader {
 Tags {"RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline"}
 Pass {
 Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_instancing
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
 CBUFFER_START(UnityPerMaterial)
 float4 _MainTex_ST, _Radiance;
 CBUFFER_END
 struct A{float3 p:POSITION;float2 uv:TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
 struct B{float4 pos:SV_POSITION;float2 uv:TEXCOORD0;};
 B vert(A i){B o;UNITY_SETUP_INSTANCE_ID(i);o.pos=TransformObjectToHClip(i.p);o.uv=TRANSFORM_TEX(i.uv,_MainTex);return o;}
 half4 frag(B i):SV_Target{
  half4 tex=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv);
  return half4(_Radiance.rgb, saturate(_Radiance.a*tex.a));
 }
 ENDHLSL
 }
 }
}
