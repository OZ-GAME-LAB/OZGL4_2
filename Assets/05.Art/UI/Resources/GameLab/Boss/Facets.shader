Shader "Hidden/GameLab/Boss/Lamella"{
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
    float4 _Chime;
    float4 _Energy;
   CBUFFER_END
   struct V{float4 p:SV_POSITION;float3 world:TEXCOORD0;float4 a:TEXCOORD1;float4 n:TEXCOORD2;float3 s:TEXCOORD3;};
   V vert(float3 world:POSITION,float4 uv:TEXCOORD0,float4 facet:TEXCOORD1,float3 shard:TEXCOORD2){
    V o;o.p=TransformWorldToHClip(world);o.world=world;o.a=uv;o.n=facet;o.s=shard;return o;
   }
   float key(float r){return exp2(-r*r);}
   half4 frag(V i):SV_Target{
    float3 eye=normalize(_WorldSpaceCameraPos.xyz-i.world);
    float3 n=normalize(i.n.xyz);
    float t=_Chime.x, fracture=_Chime.y, flash=_Chime.z, release=_Chime.w;
    float x=i.a.x,y=i.a.y,bevel=i.a.z,gain=i.a.w;
    float seed=i.n.w;
    float2 uv=GetNormalizedScreenSpaceUV(i.p);
    float3 sc=mul((float3x3)UNITY_MATRIX_V,reflect(-eye,n));
    float facing=abs(dot(n,eye));
    float2 bend=float2(sc.x*.114,sc.y*.086);
    float3 tint=lerp(float3(.355,.179,.92),float3(.92,.406,.074),fracture);
    float3 rim=lerp(float3(.669,.844,1.65),float3(1.56,.901,.28),fracture);
    float3 reflected=0;
    if(_Energy.x>.5){
      float2 look=saturate(float2(1-uv.x,uv.y)+bend);
      reflected.r=SampleSceneColor(look+.017*bend).r;
      reflected.g=SampleSceneColor(look).g;
      reflected.b=SampleSceneColor(look-.023*bend).b;
    }
    float prismatic=dot(reflected,float3(.246,.624,.13));
    float sky=saturate(.54+sc.y*.61);
    float skyband=.046+.15*sky+.33*key((sc.y-.22-.34*sc.x)*7);
    float glint=key((sc.x+.553*sc.y-.31+.17*sin(1.23*t+seed)) * 9.7);
    float gleam=key((sc.x+.597*sc.y-.374+.17*sin(1.23*t+seed))*44);
    float fillet=key((abs(x)-.87)*19);
    float v=sin(1.82*t+seed+.72*y);
    float cut=key((y+.19*x-v*.87)*15)*saturate(.12+.86*cos(1.93*t+.72*seed));
    float gloss=.099+.69*prismatic+.45*skyband+.071*cos(y*7+x+seed);
    float3 base=(.51*tint+.25*rim)*gloss+reflected*.197;
    base+=rim*(.038*fillet+.38*gleam+.279*glint+.27*cut);
    float border=smoothstep(.72,.984,abs(x));
    float3 metal=lerp(rim,tint*.47+.6*rim,saturate(.78+.45*sc.x));
    float brightSide=saturate(.57+.44*sc.y-.26*sc.x);
    base+=metal*(.771*bevel+.342*border)*(.53+.34*sky+.61*brightSide+.97*cut);
    float2 f=i.s.xy;
    float fold=abs(frac(f.x*2.9+f.y*2.23+.079*sin(f.y*19+seed)+.14*cos(f.x*6.1))-.5);
    float cut1=saturate(1.-fold/(.021+.37*fwidth(fold)));
    float crack=saturate(cut1*fracture*1.98)*saturate(1.18-dot(f,f)*.56)*saturate(1.-y);
    base+=rim*(crack*.94+flash*(.31+.94*cut+.78*bevel+.29*glint));
    float shade=lerp(1,.668,fracture);
    float a=saturate(.603+.16*bevel+.19*border+.16*glint+.146*flash+.36*crack)*gain*shade;
    return half4(gain*shade*base,a);
   }
   ENDHLSL
  }
 }
}