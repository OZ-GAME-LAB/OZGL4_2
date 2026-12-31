Shader "Hidden/OZGL4/KnightRig/Soul"
{
 Properties { [NoScaleOffset] _Mask8("Luma",2D)="white"{} }
 SubShader {
  Tags { "RenderType"="Transparent" "Queue"="Transparent+26" "RenderPipeline"="UniversalPipeline" }
  Pass {
   Name "Forgelight"
   Blend One OneMinusSrcAlpha
   ZWrite Off ZTest LEqual Cull Off
   ColorMask RGB
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex start
   #pragma fragment paint
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   TEXTURE2D(_Mask8); SAMPLER(sampler_Mask8);
   struct VS {float3 p:POSITION;float4 uv:TEXCOORD0;float4 param:TEXCOORD1;float4 tint:COLOR;};
   struct PS {float4 p:SV_POSITION;float4 uv:TEXCOORD0;float4 param:TEXCOORD1;float4 tint:COLOR;};
   PS start(VS i){PS o;o.p=TransformObjectToHClip(i.p);o.uv=i.uv;o.param=i.param;o.tint=i.tint;return o;}
   half4 paint(PS i):SV_Target {
     float2 uv=i.uv.xy, d=2*uv-1;
     float r2=dot(d,d), r=sqrt(r2);
     float mode=i.uv.z, time=i.uv.w;
     float v=1;
     float3 tint=i.tint.xyz;
     if(mode<.5){
       v=pow(saturate(1-r2),3)*exp2(-3.9*r2);
     }else if(mode<1.5){
       half4 z=SAMPLE_TEXTURE2D(_Mask8,sampler_Mask8,uv);
       v=z.r*(1-smoothstep(.962,1.017,r));
     }else if(mode<2.5){
       // Curled surface of the contained orb. The source supplies filaments and a lit centre.
       float z=sqrt(saturate(1-r2));
       float2 u=uv+.035*float2(sin(8*d.y+time*.16),cos(9*d.x+time*.15))*z;
       float4 a=SAMPLE_TEXTURE2D(_Mask8,sampler_Mask8,u);
       float4 b=SAMPLE_TEXTURE2D(_Mask8,sampler_Mask8,1-uv.yx);
       float core=pow(saturate(1-r2),5.5);
       float lip=exp2(-abs(r-.831)*18);
       v=(.11+ .79*a.b+.39*b.g+.68*lip+.63*core)*(1-smoothstep(.866,1.,r));
       tint+=float3(.29,.22,.12)*core;
     }else if(mode<3.5){
       // Ribbon coordinates are normalised along the arc and across its tapered width.
       float2 st=float2(.2+uv.x*.67-time*.011,uv.y*.73+uv.x*.19);
       float v1=SAMPLE_TEXTURE2D(_Mask8,sampler_Mask8,st).r;
       float v2=SAMPLE_TEXTURE2D(_Mask8,sampler_Mask8,st.yx*1.6+.2).r;
       float m=abs(d.y+.18*(v1-.45));
       v=(.1+v1*.79+.36*v2)*pow(saturate(1-m),1.87)+.33*exp2(-22*m);
     }else if(mode<4.5){
       float g=abs(d.y);
       v=.58*pow(saturate(1-g),2.3)+.62*exp2(-20*g);
     }else if(mode<5.5) {
       // Approach and lift along the moving hand. Break up a vertical ray with the original noise.
       float n=SAMPLE_TEXTURE2D(_Mask8,sampler_Mask8,float2(uv.x*.81+time*.0024,uv.y-time*.026)).r;
       v=pow(saturate(1-abs(d.x)),2.)*pow(saturate(1-abs(d.y)),1.16)*smoothstep(.11,.76,n);
     }else if(mode<6.5){
       float a=SAMPLE_TEXTURE2D(_Mask8,sampler_Mask8,uv).a;
       v=a;
     }else if(mode<7.5){
       float m=SAMPLE_TEXTURE2D(_Mask8,sampler_Mask8,uv).r;
       float ring=exp2(-abs(r-.69)*48.)+.12*exp2(-abs(r-.69)*6);
       v=(m+.48*ring)*(1-smoothstep(.95,1.01,r));
     }else if(mode<8.5){
       v=SAMPLE_TEXTURE2D(_Mask8,sampler_Mask8,uv).r*pow(saturate(1-dot(d,d)),.45);
     }else if(mode<9.5){
       // This mask breaks the thin outer coronal glint. The falloff keeps the four boundaries dark.
       float n=SAMPLE_TEXTURE2D(_Mask8,sampler_Mask8,uv+.011*time).r;
       v=(.2+1.65*n)*pow(saturate(1-abs(r-.68)*4.15),2.6);
     }else if(mode<10.5){
       // Fade the blade mask along the physical width of the blade.
       float2 st=float2(.067+.472*(1.-uv.x),.411+.805*(uv.y-.65));
       float mask=SAMPLE_TEXTURE2D(_Mask8,sampler_Mask8,st).r;
       float inside=smoothstep(.02,.87,uv.y);
       float outside=1-smoothstep(.86,1.,uv.y);
       v=(.26+.64*mask+.13*exp2(-abs(.79-uv.y)*41))*inside*outside;
     }else if(mode<11.5){
       float stamp=SAMPLE_TEXTURE2D(_Mask8,sampler_Mask8,uv).r;
       float rim=exp2(-abs(r-.764)*20.);
       float shine=saturate(.75*d.y-.58*d.x+.36);
       v=(.22+stamp*.36+rim*(.55+.55*shine)+.32*shine)*(1.-smoothstep(.82,.98,r));
       tint+=float3(.08,.11,.134)*shine;
     }else if(mode<12.5){
       // An occluding abyss, with a refracting crescent around its hollow centre.
       float2 drift=.034*float2(sin(time*.15+d.y*9.),cos(time*.121+d.x*8.));
       float cl=SAMPLE_TEXTURE2D(_Mask8,sampler_Mask8,uv*1.64+drift+.012*time).r;
       float cl2=SAMPLE_TEXTURE2D(_Mask8,sampler_Mask8,uv.yx*1.38-drift-.0067*time).g;
       float rr=r+.076*(cl-.5)+.043*(cl2-.5);
       float umbra=(1.-smoothstep(.45,.733,rr))*.977;
       float rim=exp2(-abs(rr-.624)*41.);
       float rays=pow(saturate(1-abs(rr-.664)*3.2),2.3)*(.17+.71*cl2);
       float a=saturate(i.tint.a*(umbra+.61*rim+.41*rays));
       return half4((float3(.003,.002,.012)*umbra+tint*(.87*rim+.46*rays)*(.74+.38*cl))*i.tint.a,a);
     }else if(mode<13.5){
       float3 cut=SAMPLE_TEXTURE2D(_Mask8,sampler_Mask8,uv).rgb;
       v=(cut.g*1.28+.31*cut.r+.18*cut.b)*(1.-smoothstep(.92,1.,r));
     }else if(mode<14.5){
       // 64-frame smoke atlas. Blend neighbouring cells with a half-texel inset.
       float t=frac(time*.012)*63.;
       float2 q=lerp(.017,.983,uv);
       float a=floor(t),b=min(63.,a+1.);
       float2 u0=float2(fmod(a,8.),7-floor(a*.125));
       float2 u1=float2(fmod(b,8.),7-floor(b*.125));
       float4 l=lerp(SAMPLE_TEXTURE2D_LOD(_Mask8,sampler_Mask8,(q+u0)*.125,0),SAMPLE_TEXTURE2D_LOD(_Mask8,sampler_Mask8,(q+u1)*.125,0),frac(t));
       float shape=saturate(l.a*1.27)*(1.-smoothstep(.58,.974,r));
       float alpha=saturate(shape*i.tint.a);
       float3 rim=tint*.097*pow(saturate(1.-l.r),1.42)+float3(.003,.002,.012);
       return half4(alpha*rim,alpha);
     }else if(mode<15.5){
       float mask=SAMPLE_TEXTURE2D(_Mask8,sampler_Mask8,uv).r;
       v=mask*(1.-smoothstep(.93,1.,r));
       return half4(tint*v*i.tint.a*.64,.74*v*i.tint.a);
     }else if(mode<16.5){
       float3 cut=SAMPLE_TEXTURE2D(_Mask8,sampler_Mask8,uv).rgb;
       v=(cut.r+cut.g*.72+cut.b*.81)*(1.-smoothstep(.86,1.,r));
     }else if(mode<17.5){
       float2 s=float2(.96-.9*uv.x,uv.y+.081*sin(uv.x*10.-time*.126));
       float3 x=SAMPLE_TEXTURE2D(_Mask8,sampler_Mask8,s).rgb;
       float ribbon=x.r*.48+x.b*.84;
       float a=pow(saturate(1-abs(d.y)),1.32)*i.tint.a;
       return half4(tint*a*ribbon*.74,saturate(a*(.37+.61*ribbon)));
     }else if(mode<18.5){
       float2 z=uv;
       float noise=SAMPLE_TEXTURE2D(_Mask8,sampler_Mask8,z).r;
       v=pow(saturate(noise),.67)*(1.-smoothstep(.942,1.,r));
     }else{
       float val=SAMPLE_TEXTURE2D(_Mask8,sampler_Mask8,uv).b;
       v=val*(1.-smoothstep(.86,1.,r))*saturate(1.29*r);
     }
     return half4(max(0,tint*i.tint.a*v),0);
   }
   ENDHLSL
  }
 }
}
