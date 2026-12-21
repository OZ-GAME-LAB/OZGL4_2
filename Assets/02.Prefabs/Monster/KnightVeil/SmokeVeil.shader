Shader "OZGL4/Knights/SmokeVeil" {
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
 _Vein("Rim",Color)=(.12,.68,1,1)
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
 float veil(float3 pos){
 float3 d = (pos - _Root.xyz) * _VeilSpace.z;
 float3 p = float3(d.x * _VeilSpace.y - d.z * _VeilSpace.x, d.y, dot(d.xz, _VeilSpace.xy));
 float3 warp = p*float3(3.7,2.9,3.7);
 float fog=n3(warp+0.18*_Phase);
 float fine=n3(2.83*warp+fog*1.61)+.4*n3(9.16*warp+fog*2.8);
 float h=saturate((p.y+.17*p.z+.072*p.x)*.565);
 float dir=_Root.w>0?h:1-h;
 float k=.687*dir+.186*fog+.127*(fine*.715)-lerp(-.04,1.024,_Phase);
 clip(k);return k;
 }
 ENDHLSL
 Pass {
 Tags {"LightMode"="UniversalForwardOnly"}
 HLSLPROGRAM
 #pragma target 3.5
 #pragma vertex LitPassVertex
 #pragma fragment VeilFrag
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
 #define REQUIRES_WORLD_SPACE_POS_INTERPOLATOR 1
 #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"
 half4 VeilFrag(Varyings i):SV_Target{
 float k=veil(i.positionWS);
 half4 col;LitPassFragment(i,col);
 float3 N=normalize(i.normalWS); float3 V=normalize(GetWorldSpaceViewDir(i.positionWS));
 float view=saturate(dot(N,V));
 float diff=saturate(dot(N,normalize(float3(.55,.81,.23))));
 float3 alb=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb*_BaseColor.rgb;
 float spec=pow(saturate(dot(N,normalize(V+float3(.55,.81,.23)))),46);
 col.rgb=lerp(col.rgb,max(col.rgb,alb*(.22+.53*diff)+float3(.034,.065,.09)*(.22+pow(1-view,1.65))+.45*spec),smoothstep(.02,.23,_Phase));
 half rim=(1-smoothstep(.003,.072,k))*smoothstep(.01,.13,_Phase);
 half edge=1-smoothstep(.0003,.014,k);
 half3 c=lerp(half3(.115,.119,.255),_Vein.rgb,edge);
 col.rgb*=1-.28*(1-smoothstep(.025,.146,k))*smoothstep(.01,.13,_Phase);
 col.rgb=lerp(col.rgb,c+edge*half3(.19,.15,.17),rim);
 return col;}
 ENDHLSL
 }
 Pass {
 Tags {"LightMode"="ShadowCaster"}
 ZWrite On ColorMask 0
 HLSLPROGRAM
 #pragma vertex shadowV
 #pragma fragment shadowF
 struct OutV{float4 p:SV_POSITION;float3 pos:TEXCOORD0;};
 OutV shadowV(float4 p:POSITION){OutV o;o.pos=TransformObjectToWorld(p.xyz);o.p=TransformWorldToHClip(o.pos);return o;}
 half4 shadowF(OutV i):SV_Target{veil(i.pos);return 0;}
 ENDHLSL
 }
}
}


