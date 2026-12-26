Shader "OZGL4/Lucia/Dissolve" {
Properties{
 [MainTexture] _BaseMap("Albedo",2D)="white"{}
 [MainColor] _BaseColor("Color",Color)=(1,1,1,1)
 _Metallic("Metal",Range(0,1))=0
 _Smoothness("Smooth",Range(0,1))=.4
 _BumpScale("Strength",Float)=1
 _BumpMap("Normal",2D)="bump"{}
 _MetallicGlossMap("MetalMask",2D)="white"{}
 _Cutoff("Cut",Range(0,1))=.5
 _Phase("Phase",Range(0,1))=0
 [HDR] _Vein("Rim",Color)=(.68,.54,.86,1)
 _VeilSpace("Facing and scale",Vector)=(0,1,1,0)
 _Root("Root",Vector)=(0,0,0,0)
}
SubShader{
 Tags{"RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry"}
 HLSLINCLUDE
 #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
 float _Phase;
 float4 _Root, _VeilSpace;
 half4 _Vein;
 float hash3(float3 x){
 x=frac(x*.1031);
 x+=dot(x,x.yzx+33.33);
 return frac((x.x+x.y)*x.z);
 }
 float n3(float3 x){
 float3 j=floor(x),v=frac(x);v=v*v*(3-2*v);
 float4 a=float4(hash3(j),hash3(j+float3(1,0,0)),hash3(j+float3(0,1,0)),hash3(j+float3(1,1,0)));
 float4 b=float4(hash3(j+float3(0,0,1)),hash3(j+float3(1,0,1)),hash3(j+float3(0,1,1)),hash3(j+1));
 float4 c=lerp(a,b,v.z);
 return lerp(lerp(c.x,c.y,v.x),lerp(c.z,c.w,v.x),v.y);
 }
 // A single field in character space spans the hair, clothing, wings and shadow.
 float erosion(float3 positionWS, out float grains)
 {
     float3 d = (positionWS - _Root.xyz) * _VeilSpace.z;
     float3 p = float3(dot(d.xz, float2(_VeilSpace.y,-_VeilSpace.x)), d.y, dot(d.xz, _VeilSpace.xy));
     float flow = _Root.w > 0 ? _Phase : 1 - _Phase;
     float3 q = p * float3(2.95,1.65,2.95) - float3(.14,.46,.08)*flow;
     float cloud = n3(q);
     grains = n3(q * float3(3.7,2.8,3.7) + cloud*1.4);
     float rise = clamp((p.y-.88)*.226 + .118*p.z - .085*p.x, -.25, .25);
     float field = .50 + _Root.w*rise + .69*(cloud-.5) + .35*(grains-.5);
     // Keep a short, completely empty interval across the change of position.
     float distanceToEdge = clamp(field,.035,.965) - _Phase;
     clip(distanceToEdge);
     return distanceToEdge;
 }
 ENDHLSL
 Pass {
 Tags {"LightMode"="UniversalForwardOnly"}
 HLSLPROGRAM
 #pragma editor_sync_compilation
 #pragma target 3.5
 #pragma vertex LitPassVertex
 #pragma fragment VeilFrag
 #pragma multi_compile_local_fragment _ _ALPHATEST_ON
 #pragma shader_feature_local _NORMALMAP
 #pragma shader_feature_local_fragment _METALLICSPECGLOSSMAP
 #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
 #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
 #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
 #pragma multi_compile _ EVALUATE_SH_MIXED EVALUATE_SH_VERTEX
 #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
 #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
 #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
 #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
 #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
 #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"
 half4 VeilFrag(Varyings i) : SV_Target
 {
     float grains;
     float k = erosion(i.positionWS,grains);
     half4 col;
     LitPassFragment(i,col);
     // Fade the edge into the fabric. Leave the intact silhouette in scene lighting.
     half strength = smoothstep(.04,.26,_Phase) * (1 - smoothstep(.74,.96,_Phase));
     half shade = 1 - smoothstep(.0,.145,k);
     half edge = 1 - smoothstep(.003,.051,k);
     half light = strength * (.09*shade + .82*edge) * lerp(.58,1,grains);
     // Let silver hair sink into the smoke before the last fragments disappear.
     half dusk = smoothstep(.29,.88,_Phase);
     half3 surface = lerp(col.rgb, min(col.rgb,.12h)*.46h, dusk);
     col.rgb = surface * (1 - .58*strength*shade) + _Vein.rgb*light;
     return col;
 }
 ENDHLSL
 }
 Pass {
 Tags {"LightMode"="ShadowCaster"}
 ZWrite On ColorMask 0
 HLSLPROGRAM
 #pragma vertex shadowV
 #pragma fragment shadowF
 #pragma editor_sync_compilation
 #pragma target 3.5
 #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
 #pragma multi_compile_local_fragment _ _ALPHATEST_ON
 #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
 struct OutV { float4 p:SV_POSITION; float3 pos:TEXCOORD0; float2 uv:TEXCOORD1; };
 OutV shadowV(Attributes input)
 {
     OutV o;
     o.pos=TransformObjectToWorld(input.positionOS.xyz);
     o.uv=TRANSFORM_TEX(input.texcoord,_BaseMap);
     o.p=GetShadowPositionHClip(input);
     return o;
 }
 half4 shadowF(OutV i) : SV_Target
 {
     #if defined(_ALPHATEST_ON)
         Alpha(SampleAlbedoAlpha(i.uv,TEXTURE2D_ARGS(_BaseMap,sampler_BaseMap)).a,_BaseColor,_Cutoff);
     #endif
     float grains;
     erosion(i.pos,grains);
     return 0;
 }
 ENDHLSL
 }
}
}


