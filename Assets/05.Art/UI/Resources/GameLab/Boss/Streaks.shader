Shader "Hidden/GameLab/Boss/Shear" {
 Properties {
  _Thread("Thread",2D)="white"{}
  _Scroll("Scroll",2D)="white"{}
  _Lace("Lace",2D)="white"{}
  _Streak("Streak",2D)="white"{}
  _Mist("Mist",2D)="white"{}
 }
 SubShader {
  Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+15" "RenderType"="Transparent" }
  Pass {
   Tags {"LightMode"="SRPDefaultUnlit"}
   ZWrite Off Cull Off ZTest LEqual Blend One OneMinusSrcAlpha
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma editor_sync_compilation
   #pragma target 3.5
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
   TEXTURE2D(_Thread); SAMPLER(sampler_Thread);
   TEXTURE2D(_Scroll); SAMPLER(sampler_Scroll);
   TEXTURE2D(_Lace); SAMPLER(sampler_Lace);
   TEXTURE2D(_Streak); SAMPLER(sampler_Streak);
   TEXTURE2D(_Mist); SAMPLER(sampler_Mist);
   CBUFFER_START(UnityPerMaterial)
    float _HasScene;
   CBUFFER_END
   struct Input {float4 p:POSITION;float4 uv:TEXCOORD0;float4 c:COLOR;};
   struct V {float4 p:SV_POSITION;float4 uv:TEXCOORD0;float4 c:COLOR;};
   V vert(Input i){
    V o; o.p=TransformWorldToHClip(i.p.xyz);o.uv=i.uv; o.c=max(i.c,0);return o;
   }
   float norm(float x){return exp2(-x*x);}
   half4 frag(V i):SV_Target{
    float2 uv=saturate(i.uv.xy);
    float x=uv.x, v=uv.y, y=2*v-1, k=i.uv.z, t=i.uv.w;
    float a=0,opacity=.34, refraction=0;
    float3 c=i.c.rgb;
    float lip=saturate((1-abs(y))*6.5);
    float edge=saturate(10*min(x,1-x));
    float f=saturate(4*x*(1-x));
    if(k<.5){
      float2 w=float2(x,.5+y*.43*sin(1.23+t*.27)+.19*sin(5.8*x+t));
      w.y=lerp(v,w.y,.43);
      float silk=sqrt(saturate(SAMPLE_TEXTURE2D(_Thread,sampler_Thread,w).r));
      float l=sqrt(saturate(SAMPLE_TEXTURE2D(_Lace,sampler_Lace,float2(frac(.82*x-.137*t),v)).r));
      a=(silk*(.8+.8*l)+l*.28+norm(y*1.42)*.061)*lip*edge;
    }else if(k<1.5){
      float2 w=float2(x,frac(.14*v+.729*t+.057*sin(x*4+t*6)));
      float streak=SAMPLE_TEXTURE2D(_Scroll,sampler_Scroll,w).a;
      float wisp=sqrt(saturate(SAMPLE_TEXTURE2D(_Lace,sampler_Lace,float2(frac(.64*x-.11*t),v)).r));
      a=(streak*(.17+.62*wisp)+.32*wisp)*f*lip;
    }else if(k<2.5){
      a=SAMPLE_TEXTURE2D(_Streak,sampler_Streak,float2(1-x,v)).a;
      a=lip*(a+.22*norm(y*6)*f)*edge;
      opacity=.18;
    }else if(k<3.5){
      float n=SAMPLE_TEXTURE2D(_Thread,sampler_Thread,float2(x,v)).r;
      float d=SAMPLE_TEXTURE2D(_Lace,sampler_Lace,float2(frac(.84*x-.08*t),v)).r;
      float delta=y+.019*sin(t*4+x*17)+.046*(sqrt(d)-sqrt(n));
      float core=norm(delta*(19+11*f));
      float flash=norm((delta+.027)*6.4);
      float skirt=norm((delta+.18)*2.16);
      float h=saturate(f*1.93);
      float mist=sqrt(n)*.33+sqrt(d)*.29;
      a=edge*lip*h*(core*(.46+mist)+flash*(.12+mist*.3)+skirt*(.044+mist*.24));
      refraction=skirt*edge*lip*h;
      opacity=.37;
    }else if(k<4.5){
      float tick=min(63,floor(saturate(t)*64));
      float2 p=(float2(fmod(tick,8),7-floor(tick/8.0))+.02+.96*uv)*.125;
      float4 smoke=SAMPLE_TEXTURE2D(_Mist,sampler_Mist,p);
      a=smoke.a*lip*edge;
      c*=.47+.97*sqrt(smoke.r);
      opacity=.91;
    }else if(k<5.5){
      float2 z=uv*2-1;
      float d=dot(z,z);
      a=exp2(-8*d)*.37+exp2(-64*d)*.68+exp2(-201*d)*.56;
      opacity=.2;
    }else if(k<6.5){
      float lace=sqrt(saturate(SAMPLE_TEXTURE2D(_Lace,sampler_Lace,float2(frac(.86*x+t*.112),v)).r));
      float rib=sqrt(saturate(SAMPLE_TEXTURE2D(_Thread,sampler_Thread,float2(x,.27*v+.36+.221*sin(t+4*x))).r));
      a=saturate(lace*1.55+rib*.55)*lip*edge;
      opacity=.87;
    }else if(k<7.5){
      a=f*f*norm(y*2.26);
      opacity=.25;
    }else{
      float z=abs(y);
      float e=pow(saturate(1-z),1.4);
      a=lip*edge*f*e;
      opacity=.57;
    }
    a*=i.c.a;
    float alpha=saturate(a*opacity);
    float3 rgb=c*a;
    if(_HasScene>.1 && refraction>.001){
      float2 screen=GetNormalizedScreenSpaceUV(i.p);
      float2 n=float2(-.66,-.75);
      float bend=sin(y*6.28)*refraction;
      float w=saturate(.237*refraction*i.c.a);
      rgb+=SampleSceneColor(screen+n*bend*.0042)*(1-alpha)*w;
      alpha+=(1-alpha)*w;
    }
    return half4(rgb,alpha);
   }
   ENDHLSL
  }
 }
}