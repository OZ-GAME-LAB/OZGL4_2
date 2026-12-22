Shader "OZGL4/Knights/Oath"{
 Properties{_MainTex("Mask",2D)="white"{}}
 SubShader{Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Transparent+41" "RenderType"="Transparent"}
 Pass{
 ZWrite Off ZTest LEqual Cull Off Blend SrcAlpha OneMinusSrcAlpha ColorMask RGB
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
 struct Out{float4 pos:SV_POSITION;float4 uv:TEXCOORD0;float4 tint:COLOR;};
 Out vert(float4 p:POSITION,float4 uv:TEXCOORD0,float4 tint:COLOR,float3 tangent:NORMAL){
   Out o;
   float3 eye=GetCameraPositionWS()-p.xyz;
   float3 side=cross(tangent,eye);
   o.pos=TransformWorldToHClip(p.xyz+side*rsqrt(max(1e-7,dot(side,side)))*uv.z);
   o.uv=uv;o.tint=tint;return o;
 }
 half4 frag(Out i):SV_Target{
   float2 t=i.uv.xy;
   float2 edge=saturate(1-abs(t*2-1));
   float mask=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,t).r;
   if(i.uv.w>1.5) mask=pow(edge.y,2.4);
   if(i.uv.w>2.5) mask=pow(saturate(1-length((t-.5)*2)),2);
   if(i.uv.w<-.5&&i.uv.w>-1.5)mask=smoothstep(.012,.63,mask);
   return half4(i.tint.rgb,(i.uv.w<-.5?.80:1.0)*saturate(i.tint.a*mask*smoothstep(.0,.16,edge.x)*smoothstep(.0,.18,edge.y)));
 }
 ENDHLSL
 }
 }
}
