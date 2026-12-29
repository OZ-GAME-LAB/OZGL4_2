Shader "CHA/Dragon/DragonScales" {
Properties {
 _Skin ("Skin",2D)="white"{}
 _DetailN ("Normal",2D)="bump"{}
}
SubShader{
 Tags{"Queue"="Transparent-65" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline"}
 Pass{
 Tags{"LightMode"="SRPDefaultUnlit"}
 Blend One One
 ColorMask RGB
 ZWrite Off Cull Back ZTest LEqual
 Offset -1,-1
 HLSLPROGRAM
 #pragma target 3.5
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 TEXTURE2D(_Skin); SAMPLER(sampler_Skin);
 TEXTURE2D(_DetailN); SAMPLER(sampler_DetailN);
 float4 _Pulse, _LightColorFX, _CoreFX, _OriginFX, _AxisFX, _LookFX;
 struct Attributes{float4 vertex:POSITION;float3 normal:NORMAL;float4 tangent:TANGENT;float2 uv:TEXCOORD0;};
 struct Data{float4 clip:SV_POSITION;float3 p:TEXCOORD0;float3 n:TEXCOORD1;float4 t:TEXCOORD2;float2 uv:TEXCOORD3;};
 Data vert(Attributes i){
  Data o;
  o.p=TransformObjectToWorld(i.vertex.xyz);
  o.clip=TransformWorldToHClip(o.p);
  o.n=TransformObjectToWorldNormal(i.normal);
  o.t=float4(TransformObjectToWorldDir(i.tangent.xyz),i.tangent.w*GetOddNegativeScale());
  o.uv=i.uv;
  return o;
 }
 float hash21(float2 p){float3 n=frac(p.xyx*float3(.1397,.1317,.1181));n+=dot(n,n.yzx+21.27);return frac((n.x+n.y)*n.z);}
 float cloud(float2 p){
  float2 f=frac(p);p=floor(p);f=f*f*(3-2*f);
  return lerp(lerp(hash21(p),hash21(p+float2(1,0)),f.x),lerp(hash21(p+float2(0,1)),hash21(p+1),f.x),f.y);
 }
 half4 frag(Data i):SV_Target{
  float3 surf=SAMPLE_TEXTURE2D(_Skin,sampler_Skin,i.uv).rgb;
  float3 normalT=UnpackNormal(SAMPLE_TEXTURE2D(_DetailN,sampler_DetailN,i.uv));
  float3 geo=normalize(i.n);
  float3 n=normalize(geo+1.35*(normalT.x*i.t.xyz+normalT.y*cross(geo,i.t.xyz)*i.t.w));
  float3 relWS=(i.p-_OriginFX.xyz)/_OriginFX.w;
  float axial=dot(relWS,_AxisFX.xyz);
  float v=_Pulse.y, phase=_Pulse.z, role=_Pulse.w;
  float sense=role>2.5&&role<3.5?-1:1;
  float wave=saturate(phase)*sense;
  float along=(axial-.07)*sense;
  float fine=cloud(i.uv*112);
  float f=cloud(i.uv*25+float2(phase*.29,-phase*.41));
  float shade=saturate(dot(surf,float3(.33,.42,.25))*2.8+.12);
  float support=smoothstep(-1.05,-.35,relWS.y);
  float amt=0, fire=0;
  float3 look=normalize(_LookFX.xyz);
  float3 l=normalize(float3(.0,.6,.0)+_AxisFX.xyz*(1.12-wave*2.15)+look*.46);
  float3 halfV=normalize(look+l);
  float shine=saturate(dot(n,halfV));
  float light=saturate(dot(l,n));
  float move=along-lerp(1.39,-1.63,phase)+.26*(f-.45);
  float patch=exp2(-2.3*move*move);
  // Residual refraction follows the animated normals. The original cast uses role 2.
  if(role>4.5){
    float grazes=pow(1-saturate(dot(n,look)),2.9)*smoothstep(-.18,.2,dot(geo,look));
    float shard=pow(shine,22)*(.5+.5*shade);
    float hair=exp2(-28*move*move)*(.28+.72*smoothstep(.15,.61,fine));
    float crack=smoothstep(.15,.77,fine*.48+f*.51+.15*shade);
    float hit=smoothstep(.98,1.4,_Pulse.x);
    float rim=grazes*(.32+.68*crack)*(.42+.88*patch+.39*hair);
    float3 plum=float3(.36,.078,.88);
    float3 silver=float3(.44,.63,1.12);
    float3 iridescent=lerp(plum,silver,saturate(.13+.38*hair+.72*shard+hit*.35));
    float gleam=hit*.062+rim*.48+hair*.15+patch*(shard*.37+.029*crack)+.016*shade;
    return half4(iridescent*gleam*_Pulse.x*(.13+.87*support),0);
  }
  if(v<.5){
    // A broad light source moves with the pose. Grazing edges are attenuated.
    float wet=pow(shine,12);
    float metal=pow(shine,33);
    amt=(.067+.36*light+.74*wet)*(.19+.81*patch)*(.32+.68*shade);
    fire=metal*.88*(.31+.69*patch);
  }else if(v<1.5){
    float fleck=smoothstep(.32,.86,f*.58+fine*.32+shade*.30);
    float scatter=.16+.84*fleck;
    amt=pow(saturate(dot(n,normalize(look*.74+float3(.0,.65,0)-_AxisFX.xyz*.25))),3)*scatter*(.23+.69*patch);
    fire=smoothstep(.70,.99,.54*f+.25*fine+.31*shade)*(.23+.72*patch);
  }else{
    float heat=saturate(.26*fine+.42*shade+.61*f-.076);
    float pulse=saturate(.47+.39*patch+.14*sin(phase*13.0-3.7*axial));
    amt=.08*light+.64*pow(heat,2.8)*pulse;
    fire=pow(heat,7)*pulse*.54;
  }
  float facing=smoothstep(.04,.35,dot(geo,look));
  float coverage=(.25+.75*support)*(.14+.86*facing);
  float3 rgb=(_LightColorFX.rgb*amt+_CoreFX.rgb*fire)*_Pulse.x*coverage;
  return half4(rgb,0);
 }
 ENDHLSL
 }
}
}
