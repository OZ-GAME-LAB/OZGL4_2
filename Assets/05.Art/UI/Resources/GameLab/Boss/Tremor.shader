Shader "Hidden/GameLab/Boss/Ripple"{
 SubShader{
  Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent"}
  Pass{
   Tags{"LightMode"="SRPDefaultUnlit"}
   ZWrite Off Cull Off ZTest LEqual Blend One OneMinusSrcAlpha
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma target 3.5
   #pragma editor_sync_compilation
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
   CBUFFER_START(UnityPerMaterial)
    float4 _Pulse;
    float4 _Flow;
   CBUFFER_END
   struct V{float4 p:SV_POSITION;float2 offset:TEXCOORD0;};
   V vert(float3 world:POSITION,float2 delta:TEXCOORD0){
     V o;o.p=TransformWorldToHClip(world);o.offset=delta;return o;
   }
   float gauss90(float v){return exp2(-v*v);}
   half4 frag(V i):SV_Target{
    float2 uv=GetNormalizedScreenSpaceUV(i.p);
    float2 local=i.offset;
    float d=length(local);
    float2 radial=local/max(.015,d);
    float sway=sin(6.44*local.x+.92*local.y)*.028+sin(4.2*local.y+1.17*local.x)*.059;
    sway+=.053*sin(4.76*radial.y+3*radial.x)+.057*cos(2.17*local.x-1.56*local.y);
    float delta=(d-_Pulse.x+sway)/(.69+.47*_Pulse.z);
    float push=gauss90(1.71*delta);
    float pull=gauss90(1.91*(delta+.66));
    float intensity=_Pulse.y*smoothstep(.22,.81,d)*(1-smoothstep(5.1,6.19,d));
    float energy=saturate((push+pull)*intensity*1.361);
    float2 shift=float2(.256*radial.x,.92+.31*radial.y)*(.0141*push-.0078*pull)*intensity;
    if(energy<.002 || _Flow.x<.5)return 0;
    float3 disturbed=SampleSceneColor(saturate(uv+shift));
    disturbed*=1.+(.051*push-.092*pull)*_Pulse.w;
    return half4(disturbed*energy,energy);
   }
   ENDHLSL
  }
 }
}