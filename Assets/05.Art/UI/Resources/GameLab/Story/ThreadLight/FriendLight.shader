Shader "Hidden/GameLab/FriendLight" {
 SubShader {
 Cull Off ZTest Always ZWrite Off
 HLSLINCLUDE
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
 // Isolated, full-size artwork target. The UI plane already supplies projected coordinates.
 #define TransformWorldToHClip(p) float4((p).xy,0,1)
 #define TransformWorldToView(p) (p)
 #define _ProjectionParams float4(1,0,0,0)
 #define ClampAndScaleUVForBilinear(uv,ts) clamp((uv),(ts)*.5,1-(ts)*.5)
 #include "Assets/ThirdParty/StoryLight/Resources/GameLab/Story/ThreadLight/Vefects_Radial_Zoom_Blur_URP.hlsl"
 #undef ClampAndScaleUVForBilinear
 #undef _ProjectionParams
 #undef TransformWorldToView
 #undef TransformWorldToHClip
 TEXTURE2D(_Original);
 TEXTURE2D(_Near);
 TEXTURE2D(_Aura);
 TEXTURE2D(_Far);
 float4 _Moment;
 struct V {float4 positionCS:SV_POSITION;float2 uv:TEXCOORD0;};
 V Vert(float4 p:POSITION){V i;i.positionCS=p;i.uv=p.xy*.5+.5;
 #if UNITY_UV_STARTS_AT_TOP
 i.uv.y=1-i.uv.y;
 #endif
 return i;}
 float3 src(float2 p){return SAMPLE_TEXTURE2D_LOD(_Original,sampler_LinearClamp,p,0).rgb;}
 float gate(float a,float b,float c,float d,float t){return smoothstep(a,b,t)*(1-smoothstep(c,d,t));}
 float fade(float t,float peak,float rise,float fall) {
     float k=(t-peak)/(t<peak?rise:fall);
     return exp2(-k*k*1.9);
 }
 float region(float2 uv,float2 p,float2 size){float2 r=(uv-p)/size;return exp2(-dot(r,r)*1.52);}
 float titleMask(float2 uv){return 1-smoothstep(.64,.67,uv.x)*(1-smoothstep(.114,.16,uv.y));}
 float3 thread(float2 uv,float3 c,float t) {
     float energy=gate(0.0,0.38333,7.38333,10.76667,t);
     float drawA=fade(t,0.65,0.18333,0.48333),drawB=fade(t,1.38333,0.18333,0.58333);
     float alarmA=fade(t,3.35,0.1,0.35),alarmB=fade(t,3.93333,0.08333,0.3);
     float tug=drawA+drawB*.88;
     float alarm=alarmA+.66*alarmB;
     float pulseX=.39+.31*saturate((t-(t<1.01667?0.43333:1.11667))/.56667);
     float returning=.70-.30*saturate((t-(t<3.66667?3.23333:3.81667))/.38333);
     float path=gate(.354,.383,.69,.794,uv.x)*gate(.544,.577,.73,.751,uv.y);
     float gold=smoothstep(.20,.45,c.g)*smoothstep(.035,.155,c.g-c.b)*smoothstep(.11,.27,c.r-c.b);
     float bloom=energy*(.50+.18*fade(t,1.51667,1.03333,2.13333)+tug*(.31+1.7*fade(uv.x,pulseX,.10,.095))+alarm*(.61+1.73*fade(uv.x,returning,.105,.10)));
     // Only the stitched line and the hot edges of its holes can emit.
     float edgemask=smoothstep(.12,.36,c.r)*smoothstep(.06,.21,c.g);
     float holes=region(uv,float2(.392,.709),float2(.045,.047));
     float amount=gold*path*bloom+edgemask*holes*(tug*.28+.35*alarm)*energy;
     float follow=smoothstep(10.28333,11.85,t);
     float2 eyePos=lerp(float2(.74,.238),float2(.735,.212),follow);
     float irisMask=region(uv,eyePos,lerp(float2(.065,.043),float2(.106,.045),follow));
     float shine=smoothstep(.27,.68,c.g)*smoothstep(.25,.53,c.r);
     float dying=gate(-0.01667,0.73333,10.18333,12.3,t);
     float iris=shine*irisMask*(.17*dying+.145*alarm+.24*fade(t,11.38333,0.21667,0.36667));
     return float3(1,.47,.094)*amount+float3(1,.582,.211)*iris;
 }
 float3 star(float2 uv,float3 c,float t) {
     float eye=region(uv,float2(.489,.47),float2(.085,.13));
     float flare=gate(1.33333,1.76667,4.21667,4.81667,t)*(.21+.73*fade(t,2.13333,0.18333,0.38333)+.46*fade(t,2.73333,0.13333,0.31667)+.21*fade(t,3.71667,0.18333,0.31667));
     float gold= smoothstep(.116,.34,c.g)*smoothstep(.02,.144,c.g-c.b)*smoothstep(.20,.43,c.r);
     float2 lane=float2((uv.x-.492)*1.777,uv.y-.49);
     float outside=abs(dot(lane,normalize(float2(1,.504))));
     float tear=gate(5.36667,5.58333,5.9,6.33333,t);
     float part=smoothstep(.48,.758,c.g)*smoothstep(.58,.86,c.r)*smoothstep(.156,.35,c.b);
     float torn=(1-smoothstep(.115,.237,outside))*gate(.052,.136,.831,.986,uv.y)*tear;
     float glow=part*torn*(.105+.19*fade(t,5.56667,0.1,0.16667));
     float screen=gate(6.61667,6.96667,8.23333,9.03333,t);
     float warmth=part*screen*region(uv,float2(.527,.449),float2(.085,.226))*.148;
     return float3(1,.533,.132)*gold*eye*flare + float3(1,.584,.241)*(glow+warmth);
 }
 float3 bakery(float2 pos,float3 ink,float time){
    // Window reflection travels across the bevel only as the coin rolls flat.
    float roll=smoothstep(1.16,1.60,time);
    float tilt=(1-roll)*sin((time-1.16)*31);
    float2 d=(pos-.5)*float2(384,216)+float2(974,793)-float2(966+roll*12,793-abs(sin(radians(13*tilt)))*27);
    float x=d.x;
    float y=d.y+d.x*sin(radians(13*tilt));
    float edge=sqrt(saturate(1-x*x/1665));
    float band=fade(y,-2.4-11.6*edge,2.55,11.0);
    float metal=smoothstep(.065,.24,ink.r-ink.b)*smoothstep(.18,.48,ink.g);
    float area=1-smoothstep(.88,1.2,dot(float2(x/42.5,y/18),float2(x/42.5,y/18)));
    float wave=fade(time,1.389,.086,.139);
    float crest=lerp(36,-24,smoothstep(1.249,1.531,time));
    float glow=fade(x,crest,11.8,8.3);
    float energy=metal*area*(glow*(.34+band*2.13)+.32*band);
    return float3(1,.747,.401)*wave*energy*1.75;
 }
 float4 FragSource(V i):SV_Target{
    float2 p=i.uv;
    float3 c=src(p);
    float3 m=(_Moment.x<14)?thread(p,c,_Moment.y):star(p,c,_Moment.y);
    if(_Moment.z>.5)return float4(bakery(p,c,_Moment.y),1);
    return float4(m*titleMask(p),1);
 }
 float4 FragResult(V i):SV_Target {
    float2 uv=i.uv;
    float3 c=src(uv),o=c;
    float t=_Moment.y;
    float3 core=SAMPLE_TEXTURE2D_LOD(_Near,sampler_LinearClamp,uv,0).rgb;
    float3 halo=SAMPLE_TEXTURE2D_LOD(_Aura,sampler_LinearClamp,uv,0).rgb;
    float3 bounce=SAMPLE_TEXTURE2D_LOD(_Far,sampler_LinearClamp,uv,0).rgb;
    float top=titleMask(uv);
    float3 l;
    if(_Moment.z>.5){
       top=1;
       l=core*.48+halo*.26+bounce*.39;
    } else if(_Moment.x<14){
       float d=gate(0.05,0.95,11.05,12.7,t);
       // The room cools as the focus settles on this single source of warmth.
       float lum=saturate(dot(c,float3(.31,.55,.14)));
       float shade=d*(.7+.30*smoothstep(.23,.67,length((uv-float2(.54,.54))*float2(1.77,1))));
       float3 film=c*float3(.914,.974,1.036)+float3(0,.004,.013)*(1-lum);
       c=lerp(c,film,shade);
       float3 diff=halo*.32+bounce*1.44;
       l=core*.166+diff*(.71+pow(saturate(1-c),2)*.52);
       float wash=gate(0.11667,0.85,7.5,10.46667,t);
       float pocket=region(uv,float2(.40,.686),float2(.115,.157));
       float color=saturate(.18+c.r*.94);
       l+=float3(.107,.042,.009)*pocket*wash*color;
       top*=1-smoothstep(.735,.785,uv.y);
    } else {
       float strength=gate(5.31667,5.55,5.56667,6.06667,t)*(.008+.028*fade(t,5.55,0.08333,0.18333));
       float radius=length((uv-float2(.493,.484))*float2(1.777,1));
       if(strength>.00005){
           float4 v=Vefects_Radial_Zoom_Blur_URP(uv,float3(-.014,-.032,-1),strength,28);
           float edge=smoothstep(.138,.485,radius);
           // Keep the knuckles in focus as the wrist pulls toward the lower right.
           float pull=smoothstep(5.53333,5.96667,t);
           float2 center=lerp(float2(.691,.616),float2(.938,.972),pull);
           float hand=region(uv,center,float2(.255,.365));
           edge*=1-smoothstep(.04,.37,hand);
           c=lerp(c,v.rgb,v.a*edge*.72);
       }
       float falloff=gate(1.23333,1.9,5.4,5.91667,t);
       float fabric=saturate((c.r-c.g)*4.6)*saturate(.24/max(.001,c.r));
       float dim=falloff*smoothstep(.13,.54,radius)*fabric;
       c*=1-float3(.096,.065,-.061)*dim;
       l=core*.224+halo*.206+bounce*.52;
       float high=gate(5.33333,5.53333,5.96667,6.45,t);
       float aperture=gate(5.43333,5.56667,5.71667,6.16667,t);
       // Gather the light made visible by the irregular cut. Tangled threads are dark occluders.
       if (aperture>.0001) {
           float2 delta=(uv-float2(.497,.494))*.74;
           float3 through=0.0;
           [unroll] for(int j=0;j<16;j++){
              float d=(j+.5)/16;
              float3 emit=SAMPLE_TEXTURE2D_LOD(_Near,sampler_LinearClamp,uv-delta*d,0).rgb;
              through+=emit*(1-d*.64);
           }
           float sector=region(uv,float2(.497,.476),float2(.37,.59));
           l+=through*float3(.20,.142,.095)*aperture*sector;
       }
       float3 shadow=float3(.043,.014,.005)*smoothstep(.15,.46,radius)*high*saturate(1.7*c.r);
       l+=shadow;
       float select=gate(3.56667,3.73333,4.53333,4.63333,t);
       float guide=gate(.412,.435,.539,.563,uv.x)*gate(.618,.637,.697,.708,uv.y);
       float target=region(uv,float2(.49,.468),float2(.026,.044));
       top*=1-select*saturate(guide+smoothstep(.18,.43,target));
       top*=1-smoothstep(.707,.77,uv.y)*(1-gate(5.41667,5.53333,6.45,6.78333,t));
    }
    // Soft rolloff, no clipping on bright stitches or white type.
    c=1-(1-c)*exp2(-max(0,l)*1.46);
    // Only the change in radiance is composited over the live artwork.
    float3 a=o, b=lerp(o,c,top);
    #if !defined(UNITY_COLORSPACE_GAMMA)
      a=SRGBToLinear(a);
      b=SRGBToLinear(b);
    #endif
    float3 amount=max((b-a)/max(.0001,1-a),(a-b)/max(.0001,a));
    float alpha=saturate(max(amount.r,max(amount.g,amount.b)));
    return float4(saturate(a+(b-a)/max(alpha,.0001)),alpha);
 }
 TEXTURE2D(_Layer);
 float4 _Tint;
 float4x4 _Pose;
 struct Ink { float4 clip:SV_POSITION;float2 uv:TEXCOORD0;float4 color:COLOR; };
 Ink ArtVert(float4 p:POSITION,float2 uv:TEXCOORD0,float4 tint:COLOR){
    Ink i;
    float2 xy=mul(_Pose,p).xy;
    i.clip=float4(xy/float2(960,540),0,1);
    i.uv=uv;
    i.color=tint*_Tint;
    return i;
 }
 float4 ArtFrag(Ink i):SV_Target{
    float4 tex=SAMPLE_TEXTURE2D(_Layer,sampler_LinearClamp,i.uv);
    #if !defined(UNITY_COLORSPACE_GAMMA)
      tex.rgb=LinearToSRGB(tex.rgb);
    #endif
    return tex*i.color;
 }
 ENDHLSL
 Pass {
  HLSLPROGRAM
  #pragma target 4.5
  #pragma vertex Vert
  #pragma fragment FragSource
  ENDHLSL
 }
 Pass {
  HLSLPROGRAM
  #pragma target 4.5
  #pragma vertex Vert
  #pragma fragment FragResult
  ENDHLSL
 }
 Pass {
  Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
  HLSLPROGRAM
  #pragma target 4.5
  #pragma vertex ArtVert
  #pragma fragment ArtFrag
  ENDHLSL
 }
 }
}
