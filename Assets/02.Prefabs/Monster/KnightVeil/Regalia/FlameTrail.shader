Shader "OZGL4/Knights/FlameTrail"
{
 Properties{_MainTex("Mask",2D)="white"{}}
 SubShader{Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Transparent+41" "RenderType"="Transparent"}
 Pass{
 ZWrite Off ZTest LEqual Cull Off Blend One One ColorMask RGB
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
 struct v2f{float4 pos:SV_POSITION;float4 uv:TEXCOORD0;float4 tint:COLOR;float2 mask:TEXCOORD1;};
 v2f vert(float4 p:POSITION,float4 uv:TEXCOORD0,float4 tint:COLOR,float3 tangent:NORMAL,float2 span:TEXCOORD1){
   v2f o;
   float3 aim=GetCameraPositionWS()-p.xyz;
   float3 side=cross(tangent,aim);
   float3 pos=p.xyz+side*rsqrt(max(1e-7,dot(side,side)))*uv.z;
   o.pos=TransformWorldToHClip(pos);
   o.uv=uv;o.tint=tint;o.mask=span;
   return o;
 }
 half4 frag(v2f i):SV_Target{
   float2 t=i.uv.xy;
   half4 tex=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,t);
   float across=saturate(1-abs(t.y*2-1));
   float fade=saturate((1-abs(2*t.x-1))*8);
   float mask=tex.a;
   if(i.uv.w<.5)mask=tex.r;
   if(i.uv.w>1.5)mask=pow(across,2.5);
   if(i.uv.w>2.5)mask=pow(saturate(1-length((t-.5)*2)),3);
   if(i.uv.w>3.5)mask=tex.r*tex.a+.15*tex.r;
   float along=saturate(1-abs(i.mask.x*2-1));
   fade*=smoothstep(0,.44,along);
   if (i.mask.y>0.5) fade=smoothstep(.0,.16,1-i.mask.x)*smoothstep(.0,.12,i.mask.x+.04);
   return half4(i.tint.rgb*i.tint.a*mask*fade*smoothstep(0,.32,across),0);
 }
 ENDHLSL
 }
 }
}
