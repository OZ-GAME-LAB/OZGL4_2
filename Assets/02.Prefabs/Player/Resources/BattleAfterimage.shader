Shader "Hidden/GameLab/BattleAfterimage"
{
 SubShader
 {
  Tags { "Queue"="Transparent-150" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
  Pass
  {
   Tags { "LightMode"="SRPDefaultUnlit" }
   ZWrite Off ZTest LEqual Cull Back
   Blend SrcAlpha OneMinusSrcAlpha
   ColorMask RGB
   HLSLPROGRAM
   #pragma editor_sync_compilation
   #pragma target 3.0
   #pragma vertex motionVertex
   #pragma fragment motionFrag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   CBUFFER_START(UnityPerMaterial)
    float4 _Ink, _Spine, _Reach, _Drift;
   CBUFFER_END
   struct appdataMotion { float3 positionOS:POSITION; float3 normalOS:NORMAL; };
   struct v2fMotion { float4 positionCS:SV_POSITION; float3 normalWS:TEXCOORD0; float3 world:TEXCOORD1; };
   v2fMotion motionVertex(appdataMotion a) {
    v2fMotion o;
    float3 p=TransformObjectToWorld(a.positionOS);
    if(_Spine.w>1.5)p+=TransformObjectToWorldNormal(a.normalOS)*.006;
    o.world=p;
    // 현재 캐릭터에 겹치지 않도록 시선 방향으로 조금 물린다.
    o.positionCS=TransformWorldToHClip(p-SafeNormalize(GetWorldSpaceViewDir(p))*0.18);
    o.normalWS=TransformObjectToWorldNormal(a.normalOS);
    return o;
   }
   half4 motionFrag(v2fMotion i) : SV_Target {
    float3 V=SafeNormalize(GetWorldSpaceViewDir(i.world));
    float3 N=SafeNormalize(i.normalWS);
    float3 local=i.world-_Spine.xyz;
    float v=local.y;
    float edge=pow(max(0.001,1.0-saturate(dot(V,N))), 1.85);
    float rel=dot(_Drift.xyz,local);
    float behind=1-smoothstep(-.55, .42,rel);
    float weight=smoothstep(-.94,-.56,v)*(1-.52*smoothstep(.33,.85,v));
    float arms=lerp(.19,1,smoothstep(.035,.24,length(local.xz)))*(.58+.42*(1-smoothstep(.26,.93,distance(i.world,_Reach.xyz))))*smoothstep(-.33,-.038,v)*(1-smoothstep(.25,.56,v));
    if(_Spine.w>1.5)return half4(_Ink.rgb*(1.18+.38*edge),_Ink.a*(.91+.085*edge));
    float w=lerp(weight*(.76+.24*behind),arms,_Spine.w);
    float visible=lerp(.49+.13*_Spine.w,1,edge);
    float directional=.92+.08*saturate(N.y);
    float3 pigment=_Ink.rgb*(1.20+.32*edge);
    return half4(pigment,saturate(w*visible*directional*_Ink.a));
   }
   ENDHLSL
  }
 }
 Fallback Off
}
