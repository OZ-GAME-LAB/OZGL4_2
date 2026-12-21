Shader "CHA/Dragon/DragonCrest" {
 Properties { _Pulse("Pulse",Float)=0 _Grain("Scale noise",2D)="gray" {} _Warm("Fire",Float)=0 }
 SubShader {
 Tags {"Queue"="Transparent+18" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline"}
 Pass { ZWrite Off Cull Back ZTest LEqual Blend One One Offset -1,-1
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 float _Pulse,_Warm;
 float3 _Focus, _Axis; float _Frame; sampler2D _Grain;
 struct Input{float4 positionOS:POSITION;float3 normalOS:NORMAL;float2 uv:TEXCOORD0;};
 struct Varyings{float4 positionCS:SV_POSITION;float3 world:TEXCOORD0;float3 norm:TEXCOORD1;float2 uv:TEXCOORD2;};
 Varyings vert(Input v){
   Varyings o;o.uv=v.uv;o.world=TransformObjectToWorld(v.positionOS.xyz);o.positionCS=TransformWorldToHClip(o.world);
   o.norm=TransformObjectToWorldNormal(v.normalOS);return o;
 }
 half4 frag(Varyings i):SV_Target{
   float3 n=normalize(i.norm);float3 v=GetWorldSpaceNormalizeViewDir(i.world);

      float3 d=i.world-_Focus;
      float3 dir=normalize(_Axis);
      float h=dot(d,dir);
      float3 across=normalize(cross(dir,float3(0,1,0)));
      float side=abs(dot(d,across));
      float a=_Frame;
      float frontMask=smoothstep(-1.44,-.48,h)*(1-smoothstep(1.24,1.86,h));
      float flank=exp2(-pow(abs(side)*.69,2));
      float height=smoothstep(-1.5,-.39,d.y)*(1-smoothstep(.85,1.69,d.y));
      float wrap=flank*frontMask*height;
      float NV=saturate(dot(n,v));
      float fres=pow(1-NV,2.65);
      float2 st=i.uv*float2(7.2,8.5);
      float fog=tex2D(_Grain,st*.35).r;
      float grain=tex2D(_Grain,st*1.7).r;
      float scale=saturate((grain-.34)*2.4);
      if(_Warm>.5){
        float rise=smoothstep(-24,3,a);
        float hot=exp2(-pow(abs(d.y+.13*h+.4*(fog-.5)+.62-rise*1.03)*1.66,2));
        float fiss=pow(saturate(.29+.94*scale),4);
        float mask=wrap*(.28+.72*hot)*(.34+fog*.88);
        float depth=saturate(.74-.34*NV);
        float3 ember=float3(.61,.061,.011)*(.09+.46*depth+fres*.77);
        float3 bright=float3(1.96,.42,.068)*(.032+.55*fiss)*(.18+hot*.82);
        return half4(_Pulse*mask*(ember+bright),0);
      }
      float motion=smoothstep(-20,2,a)-.83*smoothstep(3,28,a);
      float catchPoint=h+.41*d.y-.14*side+fog*.24;
      float coat=exp2(-pow(abs(catchPoint+1.12-2.24*motion)*4.50,2));
      float3 sun=normalize(.65*across+float3(0,1,0)+dir*(1.8*motion-.75));
      float specular=pow(saturate(dot(n,normalize(v+sun))),16);
      float steel=(.055+fres*.66+.73*specular)*(.51+.72*grain);
      float shine=coat*(.12+.48*scale+.64*fres);
      float wingMask = smoothstep(.49,1.28,side)*smoothstep(-.12,.56,d.y)*smoothstep(-2.56,-1.65,h)*(1-smoothstep(1.26,1.84,d.y));
      float crest=exp2(-pow(abs(h-.25*d.y+.22*(fog-.5)+1.91-1.9*motion)*3.21,2));
      float tip=wingMask*crest*(.19+.68*fres+.44*specular)*(.19+.81*scale);
      float back=wingMask*specular*(.3+.45*grain);
      return half4(_Pulse*wrap*(float3(.2,.39,.59)*steel+float3(.57,.77,.92)*shine)+_Pulse*float3(.5,.74,.87)*(tip+back),0);
 }
 ENDHLSL
 }
 }
}
