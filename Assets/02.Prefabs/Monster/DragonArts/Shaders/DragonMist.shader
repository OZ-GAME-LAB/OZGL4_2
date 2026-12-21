Shader "CHA/Dragon/DragonMist" {
Properties{_MainTex("Flow",2D)="white"{}}
SubShader { Tags{"Queue"="Transparent+15" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline"}
 Pass {
  Blend One One
  ZWrite Off Cull Off
  HLSLPROGRAM
  #pragma vertex vert
  #pragma fragment frag
  #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
  TEXTURE2D(_MainTex);SAMPLER(sampler_MainTex);
  struct I{float4 pos:POSITION;float4 color:COLOR;float4 uv:TEXCOORD0;float4 detail:TEXCOORD1;};
  struct O{float4 pos:SV_POSITION;float4 color:COLOR;float4 uv:TEXCOORD0;float4 detail:TEXCOORD1;};
  O vert(I i){O o;o.pos=TransformObjectToHClip(i.pos.xyz);o.uv=i.uv;o.color=i.color;o.detail=i.detail;return o;}
  float4 frag(O i):SV_Target{
   float2 v=i.uv.xy;
   float3 rgb=i.color.rgb*i.color.a;
   float4 tap=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv.xy);
   if(i.detail.y>0)tap=lerp(tap,SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv.zw),i.detail.y);
   float f=smoothstep(0,.12,min(min(i.detail.z,1-i.detail.z),min(i.detail.w,1-i.detail.w)));
   return float4(tap.aaa*rgb*f,0);
  }
  ENDHLSL
 }
}
}
