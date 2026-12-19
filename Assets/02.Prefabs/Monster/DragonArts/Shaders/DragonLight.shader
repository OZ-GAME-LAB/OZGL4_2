Shader "CHA/Dragon/DragonLight" {
 SubShader{
  Tags{"Queue"="Transparent+27" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline"}
  Pass{
   Tags{"LightMode"="SRPDefaultUnlit"}
   Blend One One
   ColorMask RGB
   Cull Off ZWrite Off ZTest LEqual
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   struct Input{float4 positionOS:POSITION; float4 color:COLOR;};
   struct PassData{float4 positionCS:SV_POSITION; float3 radiance:COLOR;};
   PassData vert(Input v){PassData o;o.positionCS=TransformObjectToHClip(v.positionOS.xyz);o.radiance=v.color.rgb*v.color.a;return o;}
   half4 frag(PassData i):SV_TARGET{return half4(i.radiance,0);}
   ENDHLSL
  }
 }
}
