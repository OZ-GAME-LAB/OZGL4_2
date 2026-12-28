Shader "GameLab/Unlock/Patina" {
 Properties {
   _MainTex("Pigment",2D)="white"{}
   _NormalTex("Relief",2D)="bump"{}
   _SurfaceTex("Metal and polish",2D)="white"{}
 }
 SubShader {
 Pass {
 Cull Off ZWrite On ZTest LEqual
 CGPROGRAM
 #pragma target 3.5
 #pragma vertex vert
 #pragma fragment frag
 #include "UnityCG.cginc"
 sampler2D _MainTex,_NormalTex,_SurfaceTex;
 float4x4 _Pose;
 float4 _Light; // time, time since landing, local pointer emphasis, gem
 float4 _Eye;   // cursor, sweep offset, armour
 struct app {float3 p:POSITION;float3 n:NORMAL;float4 tangent:TANGENT;float2 uv:TEXCOORD0;};
 struct pix {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;float3 normal:TEXCOORD1;float4 tangent:TEXCOORD2;float3 local:TEXCOORD3;};
 pix vert(app i) {
   pix o;
   float3 p=mul(_Pose,float4(i.p,1.)).xyz;
   o.pos=float4(p.xy*2.,.5+p.z,1.);
   #if UNITY_UV_STARTS_AT_TOP
       o.pos.y=-o.pos.y;
   #endif
   #if UNITY_REVERSED_Z
       o.pos.z=1.-o.pos.z;
   #elif defined(SHADER_API_GLCORE) || defined(SHADER_API_GLES3)
       o.pos.z=2.*o.pos.z-1.;
   #endif
   o.local=p;
   o.normal=normalize(mul((float3x3)_Pose,i.n));
   o.tangent=float4(normalize(mul((float3x3)_Pose,i.tangent.xyz)),i.tangent.w);
   o.uv=i.uv;
   return o;
 }
 float sq(float x){return x*x;}
 float4 frag(pix i):SV_Target {
   float3 pigment=tex2D(_MainTex,i.uv).rgb;
   float2 surface=tex2D(_SurfaceTex,i.uv).gb;
   float3 map=tex2D(_NormalTex,i.uv).xyz*2.-1.;
   float3 N=normalize(i.normal+.6*(map.x*i.tangent.xyz+map.y*cross(i.normal,i.tangent.xyz)*i.tangent.w));
   float3 eyeDir=normalize(float3(-i.local.xy*.065,-1));
   float3 ray=reflect(-eyeDir,N);
   float ndv=saturate(dot(eyeDir,N));
   float edge=pow(1.-ndv,3.35);
   float rough=clamp(surface.x,.07,.89);
   float metal=saturate(surface.y);
   float jewel=_Light.w*(1.-smoothstep(.06,.59,metal));
   float t=_Light.x,age=_Light.y,focus=_Light.z;
   float3 gold=float3(1.,.704,.364);
   float3 blue=float3(.53,.72,1.);
   float2 cursor=_Eye.xy;
   float3 key=normalize(float3(-.54+.22*focus*cursor.x,.74+.14*focus*cursor.y,-.94));
   float3 fill=normalize(float3(.68,.43,-.45));
   float keyN=saturate(dot(N,key));
   float3 lit=float3(.285,.289,.327)+keyN*float3(1.05,.962,.83)+blue*.36*saturate(dot(N,fill));
   float3 toLamp=normalize(float3(.42,-.71,-.13));
   lit+=gold*.29*saturate(dot(toLamp,N));
   float3 body=pigment*lit*(1.035-.09*metal);
   // Two soft window reflections separated by the mullion and a warm lamp near the binding.
   float planar=ray.x*.74+ray.y*.28+i.local.x*.68;
   float window=exp2(-sq((planar+.27-.08*focus*cursor.x)/(.077+rough*.24)));
   float mullion=1.-.63*exp2(-sq((planar+.23-.08*focus*cursor.x)/.023));
   float glitter=pow(saturate(dot(N,normalize(eyeDir+key))),lerp(166.,12.,rough));
   float glint=pow(saturate(dot(N,normalize(eyeDir+toLamp))),lerp(94.,8.,rough));
   float3 fresnel=lerp(float3(.058,.058,.058),sqrt(max(pigment,0.)),metal);
   float3 mirror=(window*mullion*(.47+.48*ray.y)*blue+glitter*.83*float3(1.,.97,.86)+.60*gold*glint);
   body+=fresnel*mirror*(1.-rough*.72);
   float chased=exp2(-sq((ray.x+.64*ray.y-.38)/(.062+rough*.16)));
   body+=metal*gold*(.028+.21*chased)*(.63+.37*keyN);
   body+=edge*(gold*(.19+.14*saturate(-N.y))+blue*(.18+.14*saturate(N.y)))*(.42+metal*.52);
   // A single narrow moving edge follows the surface as it comes to rest.
   float sweep=(age-.51)*1.43;
   float stripe=i.local.x+.32*i.local.y+.084*ray.x-.05*ray.y;
   float lobe=exp2(-sq((stripe-sweep)/(.041+rough*.063)));
   float skim=exp2(-sq((stripe-cursor.x*.32-cursor.y*.12-.02)/(.039+rough*.12)));
   body+=lerp(gold,float3(.87,.95,1.),saturate(ray.y+.38))*(.03+.76*metal)*(.57*lobe+focus*.29*skim)*(.17+.83*ndv);
   // Opal play of colour, confined to the polished stone and independent of the mount.
   float3 caustic=.5+.5*cos(float3(0,2.094,4.189)+
      6.28*(dot(ray.xy,float2(.53,.28))+i.local.y*.94+t*.109+focus*.12*cursor.x));
   float veil=.5+.5*cos(9.*ray.y+5.*ray.x+2.1*sin(t*.83));
   float3 opal=pigment*(.68+.29*keyN)*(.84+.33*caustic);
   opal+=(.053+.105*focus)*caustic*veil;
   float arch=exp2(-sq((planar+.33-.1*cursor.x)/.034)-sq((ray.y-.43)/.29));
   opal+=blue*(.28*edge+.13*window*mullion)+float3(1.,.93,.79)*(.45*glitter+.08*lobe+.29*arch);
   body=lerp(body,opal,jewel);
   body*=1.+.045*focus;
   // Shoulder preserves detail in light ivory and polished bevels.
   float peak=max(body.r,max(body.g,body.b));
   float spill=max(0.,peak-.64);
   body*=min(1.,(.64+.35*(1.-exp(-spill/.35)))/max(.0001,peak));
   return float4(body,1);
 }
 ENDCG
 }
 }
}
