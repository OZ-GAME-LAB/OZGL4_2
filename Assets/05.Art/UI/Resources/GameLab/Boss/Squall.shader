Shader "Hidden/GameLab/Boss/Downdraft"{
 Properties{_Curl("Turbulence",3D)=""{}}
 SubShader{
  Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent"}
  Pass{
   Tags{"LightMode"="SRPDefaultUnlit"}
   ZWrite Off Cull Off ZTest Always Blend One OneMinusSrcAlpha
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma target 4.5
   #pragma editor_sync_compilation
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
   TEXTURE3D(_Curl);SAMPLER(sampler_Curl);
   CBUFFER_START(UnityPerMaterial)
    float4 _Source,_Axis,_Side,_NearWing,_FarWing;
    float4 _Storm,_Wake,_Arrival,_Options;
   CBUFFER_END
   struct V{float4 p:SV_POSITION;float3 ray:TEXCOORD0;};
   V vert(float3 world:POSITION){
     V o;o.p=TransformWorldToHClip(world);o.ray=world-_WorldSpaceCameraPos;return o;
   }
   float3 local(float3 p){return float3(dot(_Axis.xyz,p),p.y,dot(_Side.xyz,p));}
   float bell(float3 v){return exp2(-dot(v,v)*1.36);}
   float2 rot(float2 b,float a){
     float s,c;sincos(a,s,c);return float2(c*b.x-s*b.y,s*b.x+c*b.y);
   }
   float3 field(float3 p){return SAMPLE_TEXTURE3D_LOD(_Curl,sampler_Curl,p,0).rgb-.5;}
   half4 frag(V i):SV_Target{
    float2 uv=GetNormalizedScreenSpaceUV(i.p);
    float3 eye=local(_WorldSpaceCameraPos.xyz-_Source.xyz);
    float3 direction=normalize(i.ray);
    float3 d=local(direction);
    float len=_Axis.w;
    float span=_Storm.x;
    float power=_Storm.y;
    float life=_Storm.z;
    float t=_Storm.w;
    float fall=_Wake.y,att=_Wake.x;
    float roll=_Wake.z,fade=_Wake.w;
    float front=_Arrival.x,trip=_Arrival.y;
    float hit=_Arrival.z,after=_Arrival.w;
    
    float hi=max(3.6,front+3.24);
    float3 vmin=(float3(-3.36,0,-7)-eye)/d;
    float3 vmax=(float3(hi,8.5,7)-eye)/d;
    float3 enter=min(vmin,vmax),leave=max(vmin,vmax);
    float near=max(max(enter.x,enter.y),enter.z);
    float far=min(min(leave.x,leave.y),leave.z);
    if(_Options.x>.5){
      float depth=SampleSceneDepth(uv);
      float dist=LinearEyeDepth(depth,_ZBufferParams)/(max(.05,dot(direction,-UNITY_MATRIX_V[2].xyz)));
      if(dist>.3)far=min(far,dist);
    }
    if(far<=near)return 0;
    float stride=(far-near)/40;
    float interleaved=frac(52.982*frac(dot(floor(i.p.xy),float2(.06711056,.00583715))));
    float start=near+(.19+.62*interleaved)*stride;
    float4 stack=0;float2 offset=0;float blur=0;
    [loop]for(int k=0;k<40;k++){
      float3 p=eye+d*(start+stride*k);
      // x advances from the shoulder to the player, z is lateral, y is height over the floor.
      float y=p.y, z=abs(p.z);float signZ=p.z>=0?1:-1;
      if(y>4.2 && att<=.001)continue;
      float3 tip=p.z>=0?_NearWing.xyz:_FarWing.xyz;
      tip.z=abs(tip.z);
      float lag=front-p.x;
      float size=(.62+.38*power);
      float u=saturate((p.x-1.1)/(len-1.1));
      float tighten=smoothstep(.33,.98,u)*(1.-smoothstep(len-.12,len+2.05,p.x));
      float width=(1.04+.92*u-.99*tighten+.27*after)*size;
      
      if((y>4.1 || lag< -2.8 || lag>9.0 || z>width+3.5) && (att<.001 || p.x>6.16))continue;
      // Vary the rear curl and the two wing roots independently. The ground does not move.
      float3 q=float3(p.x-.71*front,p.y+.51*t,p.z);
      float3 n=field(q*.098+float3(.11*signZ,t*.071,.31));
      float3 r=p+n*float3(1.17,.63,.97);
      float lead=r.x-front;
      float side=abs(r.z)-width;
      float top=1.02+.31*u+.38*sin(r.x*.971+signZ*1.53);
      float2 tube=float2(side,r.y-top);
      float radial=dot(tube,tube);
      float turn=7.62*t-.89*lead+signZ*1.17+.36*n.x;
      float2 twist=rot(tube,turn);
      float3 flow=float3(lead-.32*front,twist.y,twist.x+signZ*.26);
      float3 smoke=field(flow*float3(.074,.192,.197)+.19*n);
      float3 wisps=field(flow*float3(.128,.375,.362)+.39*smoke);
      float streak=smoke.x+.238*n.z+.671*wisps.z;
      float filament=saturate(.42+2.53*streak);
      // A pair of turbulent rolls and a fast, low blast between them.
      float crescent=lead+.58*side+.32*signZ+.34*sin(2.5*r.z);
      float tubeEnv=bell(float3((crescent+.72)*.265,side*.94,(r.y-top)*.91));
      float shell=exp2(-4.76*abs(radial-.62-.29*smoke.z));
      float whirl=pow(saturate(.36+twist.x*.24+.24*twist.y+streak*1.79),1.42);
      float vapor=tubeEnv*(whirl*.81+shell*.172+filament*.24);
      float nose=bell(float3((lead+.364*side)*.998,r.y*1.41-.947,r.z*.32));
      vapor+=nose*(.076+.339*filament+.096*tighten);
      vapor*=fall*life;
      // Short thick vortices peel from the moving wing knuckles into the wake.
      float a=saturate((r.x-tip.x+.207)/max(2.14,4.51-tip.x));
      float h=lerp(tip.y,1.14,a*a);
      float s=lerp(tip.z,1.49,a)+.38*sin(5*a+t*12+signZ);
      float3 plunge=float3((r.x-lerp(tip.x,4.51,a))*.9,(r.y-h)*1.17,(abs(r.z)-s)*1.04);
      float sheet=bell(plunge)*att*(.055+.657*filament);
      vapor+=sheet;
      // Dirt and hot ash lift only after passage and collapse under gravity.
      float startLift=saturate((lag+.32)/3.4);
      float bed=bell(float3((lead+2.13)*.268,(r.y-.14-.46*startLift)*1.38,(side-.49*startLift)*.58));
      float dirt=bed*fall*life*(.185+filament*.89)*smoothstep(.62,2.5,r.x);
      float3 wakeAt=r-float3(len+.27,0,0);
      float shock=length(float2(wakeAt.x*.79,wakeAt.z));
      float ring=shock-(.32+after*4.38);
      float burst=bell(float3(ring*.98,(r.y-.13-after*1.44)*1.26,0))*hit;
      dirt+=burst*(.43+.81*filament);
      vapor+=burst*.331*filament;
      float dens=(vapor*1.16+dirt*.46)*power*fade;
      if(dens<.0005)continue;
      float fadeCut=saturate((far-near-stride*k)*4.1)*smoothstep(-3.2,-1.6,p.x)*(1-smoothstep(5.76,6.87,z));
      float alpha=(1-exp2(-1.4*dens*stride))*fadeCut;
      float rim=saturate(.38+smoke.g*.81+wisps.x*.49+.19*r.y+.086*signZ);
      float bounce=saturate(.81-y*.65)*saturate(.46+2.96*n.g);
      float3 cold=lerp(float3(.079,.148,.193),float3(.53,.813,.981),rim);
      float3 warm=lerp(float3(.097,.081,.073),float3(.494,.387,.281),rim);
      float lit=(.227+.81*filament);
      float3 tone=lerp(cold*(.81+.185*lit),warm,saturate(dirt/(vapor+dirt+.001)));
      tone+=float3(.346,.087,.018)*bounce+float3(.151,.091,.052)*max(signZ,0)*rim;
      float weight=alpha*(1-stack.a);
      stack+=float4(tone,1)*weight;
      offset+=weight*(n.xy+smoke.zy*.72+float2(-.34,-.133)*nose);
      blur+=weight*vapor;
      if(stack.a>.965)break;
    }
    if(_Options.y>.5 && stack.a>.017){
      float refraction=saturate(blur*2.37+(stack.a*.31));
      float blend=refraction*(1-stack.a)*.78;
      stack.rgb+=SampleSceneColor(saturate(uv+offset*.052))*blend;
      stack.a+=blend;
    }
    return stack;
   }
   ENDHLSL
  }
 }
}