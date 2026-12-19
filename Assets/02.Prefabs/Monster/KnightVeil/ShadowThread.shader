Shader "OZGL4/Knights/ShadowThread"{
 Properties{_Travel("Clock",Float)=0}
 SubShader{
 Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Transparent+3" "RenderType"="Transparent"}
 Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
 Pass{
 HLSLPROGRAM
 #pragma target 3.5
 #pragma vertex Vert
 #pragma fragment Frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 struct v{float4 p:POSITION;float2 uv:TEXCOORD0;half4 color:COLOR;};
 struct f{float4 p:SV_POSITION;float2 uv:TEXCOORD0;half4 color:COLOR;};
 float _Travel;
 f Vert(v i){ f o;o.p=TransformObjectToHClip(i.p.xyz);o.uv=i.uv;o.color=i.color;return o;}
 float h(float2 p){float3 v=frac(float3(p.x,p.y,p.x)*.1031);v+=dot(v,v.yzx+33.33);return frac((v.x+v.y)*v.z);}
 float n(float2 x){float2 p=floor(x),k=frac(x);k=k*k*(3-2*k);return lerp(lerp(h(p),h(p+float2(1,0)),k.x),lerp(h(p+float2(0,1)),h(p+1),k.x),k.y);}
 half4 Frag(f i):SV_Target{
 float2 x=i.uv;
 float d=n(x*float2(6,3)-float2(_Travel,0));
 float w=n(x*float2(13,6)+d*2+_Travel*.2);
 float y=abs(x.y-.5+(d-.5)*.26+(w-.5)*.18);
 float core=1-smoothstep(.01,.38,y);
 float smoke=saturate(.25+1.42*w-.45*d);
 float beam=pow(1-saturate(y*3),5)*smoothstep(.52,.89,w);
 return half4(i.color.rgb+beam*half3(.16,.13,.25),i.color.a*smoke*core);
 }
 ENDHLSL
 }
 }
}
