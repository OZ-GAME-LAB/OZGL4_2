Shader "OZGL4/MonsterBlade" {
 Properties { _Hue("Hue",Vector)=(1,1,1,1) _Charge("Glow",Float)=0 _Grip("Grip",Vector)=(0,0,0,0) _Phase("Pulse",Float)=0 }
 SubShader {
 Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
 Pass {
 Blend One One
 ZWrite Off
 ZTest LEqual
 Cull Off
 Offset -2,-2
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 struct OutData {float4 p:SV_POSITION;float3 world:TEXCOORD0; float3 norm:TEXCOORD1;};
 float4 _Grip; float4 _Hue;
 float _Charge;
 float _Phase;
 OutData vert(float4 v:POSITION,float3 n:NORMAL) {
 OutData o; o.world=TransformObjectToWorld(v.xyz); o.p=TransformWorldToHClip(o.world);
 o.norm=TransformObjectToWorldNormal(n);return o;}
 half4 frag(OutData i):SV_Target{
 float d=distance(i.world,_Grip.xyz);
 half rim=1-abs(dot(normalize(i.norm),GetWorldSpaceNormalizeViewDir(i.world)));
 half blade=smoothstep(.19,.30,d);
 half wave=1-smoothstep(.0,.26,abs(d-_Phase));
 return half4(blade*_Charge*(_Hue.rgb+half3(.13,.22,.27)*rim*rim+half3(.18,.28,.31)*wave),0);
 }
 ENDHLSL
 }
 }
}
