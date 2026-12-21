Shader "OZGL4/Knights/DarkSteel" {
 Properties{ _Hue("Hue",Vector)=(0,0,0,1) _Charge("Cover",Float)=0 _Grip("Grip",Vector)=(0,0,0,0) _Phase("Travel",Float)=0 }
 SubShader{Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Transparent+30" "RenderType"="Transparent"}
 Pass{
 ZWrite Off ZTest LEqual Cull Back Offset -2,-2 Blend SrcAlpha OneMinusSrcAlpha ColorMask RGB
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 float4 _Grip;float _Charge,_Phase;
 struct Out{float4 p:SV_POSITION;float3 world:TEXCOORD0;float3 n:TEXCOORD1;};
 Out vert(float4 v:POSITION,float3 n:NORMAL){
   Out o;o.world=TransformObjectToWorld(v.xyz);o.p=TransformWorldToHClip(o.world);o.n=TransformObjectToWorldNormal(n);return o;
 }
 half4 frag(Out i):SV_Target{
   float d=distance(i.world,_Grip.xyz);
   float rim=pow(1-abs(dot(normalize(i.n),normalize(GetCameraPositionWS()-i.world))),3);
   float body=smoothstep(.2,.34,d);
   float cover=1-smoothstep(_Phase-.23,_Phase+.05,d);
   float3 coal=lerp(float3(.00055,.00061,.00069),float3(.0060,.0062,.0065),rim);
   return half4(coal,body*cover*saturate(_Charge*1.51)*(1-.084*rim));
 }
 ENDHLSL
 }
 }
}
