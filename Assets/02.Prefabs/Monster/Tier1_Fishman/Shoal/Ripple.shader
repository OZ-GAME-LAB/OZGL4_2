Shader "CHA/Fishman Droplet" {
 SubShader {
 Tags {"RenderType"="Transparent" "Queue"="Transparent-40" "RenderPipeline"="UniversalPipeline"}
 Pass {
 Cull Back Zwrite Off Blend SrcAlpha OneMinusSrcAlpha
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
 struct A{float3 p:POSITION;float3 n:NORMAL;};
 struct B{float4 pos:SV_POSITION;float3 n:TEXCOORD0;float3 w:TEXCOORD1;float3 q:TEXCOORD2;};
 B vert(A i){B o;o.pos=TransformObjectToHClip(i.p);o.n=TransformObjectToWorldNormal(i.n);o.w=TransformObjectToWorld(i.p);o.q=i.p;return o;}
 half4 frag(B i):SV_Target{
  float3 V=normalize(GetWorldSpaceViewDir(i.w));
  float3 wave=sin(i.q.yzx*45.+i.q.zxy*31.)*.055+cos(i.q.zxy*87.+i.q*15.)*.048;
  float3 N=normalize(i.n+wave);
  float3 R=reflect(-V,N);
  float fres=pow(1.-saturate(dot(V,N)),2.2);
  float2 uv=GetNormalizedScreenSpaceUV(i.pos);
  float3 ground=SampleSceneColor(uv+TransformWorldToViewDir(N).xy*.013);
  float3 edge=float3(.56,.88,.95);
  float3 base=lerp(float3(.007,.044,.060),float3(.053,.29,.324),.5+.5*sin(dot(N,float3(2,3,2))));
  float3 light=lerp(ground*float3(.25,.52,.6),base,.57);
  light+=edge*(fres*.94+pow(saturate(R.y),6.)*.66+pow(saturate(R.y),42.)*2.8);
  light+=float3(.18,.40,.5)*pow(saturate(1.-abs(R.y+.47)),14.);
  return half4(light,.96);
 }
 ENDHLSL
 }
 }
}
