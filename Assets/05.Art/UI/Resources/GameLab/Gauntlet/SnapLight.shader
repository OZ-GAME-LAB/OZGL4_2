Shader "GameLab/UI/GauntletSnap"
{
 Properties {
  [PerRendererData] _MainTex ("Glove",2D)="white" {}
 }
 SubShader
 {
  Tags {"Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent"}
  Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
  Blend One OneMinusSrcAlpha
  Pass
  {
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma target 3.5
   #pragma editor_sync_compilation
   #include "UnityCG.cginc"
   sampler2D _MainTex;
   float2 _Tile;
   float4 _Clip;
   float4 _Axes;
   float4 _Env, _Size, _Origin, _Ruby, _Sea;
   struct v2f { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float fade:TEXCOORD1; };
   v2f vert(appdata_full v){
     v2f o;o.pos=UnityObjectToClipPos(v.vertex);o.uv=v.texcoord.xy;o.fade=v.color.a;return o;
   }
   float bell(float x,float w){return exp2(-x*x/(w*w));}
   float phase(float t,float a,float b,float c){return smoothstep(a,b,t)*(1-smoothstep(b,c,t));}
   float4 gauntlet(float2 u){return tex2D(_MainTex,(_Tile+saturate(u))*.125)*step(max(abs(u.x-.5),abs(u.y-.5)),.499);}
   float3 hot(float k){return float3(1,.335,.043)*k+float3(.05,.44,.55)*k*k+float3(.01,.04,.4)*pow(k,4);}
   float hash(float a){return frac(52.982*frac(a*.06711056+a*.00079));}
   float3 crystal(float2 p,float3 rgb,float f){
     float s=dot(p,p);
     return f*(rgb*(.46*exp2(-s/315.)+1.7*exp2(-s/46.))+.74*exp2(-s/10.));
   }
   float3 diffraction(float2 p,float angle,float energy,float w){
     float2 a=float2(cos(angle),sin(angle)), b=float2(-a.y,a.x);
     float x=abs(dot(p,a)),y=abs(dot(p,b));
     float len=x/w;
     float streak=bell(y,.73+2.1*exp(-.091*x))*exp(-2.2*len);
     float soft=bell(y,2.5+.047*x)*exp(-4.8*len);
     return (float3(1,.84,.47)*streak*2.06+float3(1,.36,.095)*soft*.75)*energy*(1-smoothstep(.68,1.,len));
   }
   half4 frag(v2f i):SV_Target{
    float t=_Env.x,age=_Env.y,hold=_Env.z;
    float2 p=(i.uv-.5)*_Size.zw+float2(29,46);
    float2 uv=.5+p/_Size.xy;
    float4 src=gauntlet(uv);
    float2 q=p-_Origin.xy;
    float d=length(q);
    float a=atan2(q.y,q.x+.0001);
    float charge=smoothstep(.052,.466,t)*(1-smoothstep(-.035,.105,age));
    float lockIn=smoothstep(.285,.456,t)*(1-smoothstep(-.016,.043,age));
    float spark=phase(age,-.044,.003,.129);
    float echo=phase(age,-.019,.056,.389);
    float c=smoothstep(.0,.175,t)*(1-smoothstep(.175,.43,age));
    float3 m=0;
    [unroll] for (int j=0;j<12;j++){
       float z=6.2831853*(j+.5)/12.;
       float2 v=float2(cos(z),sin(z))/_Size.xy;
       m.x+=gauntlet(uv+2.*v).a;
       m.y+=gauntlet(uv+7.6*v).a;
       m.z+=gauntlet(uv+21.*v).a;
    }
    m*=.0833333;
    float nearEdge=saturate(src.a-m.x);
    float3 glow=0;
    float heat=charge*.48+.13*c+.53*echo;
    float2 gcenter=(_Sea.xy+_Ruby.zw)*.5;
    float2 g=p-gcenter;
    float upwave=bell(g.y-(-128.+t*536.)+3.9*sin(.11*g.x),21.);
    float field=(.44+.21*sin(.23*g.y+.047*g.x-12.*t))*heat;
    float edge=(2.2*m.x+.69*m.y+.31*m.z)*(1-src.a);
    glow+=float3(1,.37,.067)*(field+.43*upwave*c+.23*echo)*edge;
    glow+=float3(1,.38,.08)*(.096*heat+.055*c)*exp2(-dot(g,g)/3800.);
    glow+=float3(1,.54,.14)*src.a*(nearEdge*(1.69*charge+1.54*echo+upwave)+
         (1-m.y)*(.34+.49*echo)*heat+(upwave*.56+.07)*(.12+src.r)*c);
    float3 rgb=src.rgb*src.a*hold;
    rgb*=1.+float3(.48,.29,.12)*c*bell(d,55.)+float3(.69,.43,.24)*spark;
    float stones=min(1.,.38*charge+.5*echo+.14*c);
    glow+=crystal(p-_Ruby.xy,float3(1.,.026,.016),stones);
    glow+=crystal(p-_Ruby.zw,float3(.042,.453,1.),stones);
    glow+=crystal(p-_Sea.xy,float3(.002,1.,.28),stones);
    glow+=crystal(p-_Sea.zw,float3(.98,.79,.51),stones);
    // Light is hottest at the contact, then cools into the outward travelling rim.
    float contact=lockIn*.5+spark*.84+phase(age,.015,.111,.395)*.24;
    float core=contact*(2.15*bell(d,4.7+spark*4.3)+.79*bell(d,9.+spark*5.)+.28*bell(d,23.+17.*spark));
    glow+=hot(min(core,1.74));
    glow+=float3(1,.303,.053)*(.27*spark+.12*echo+.047*charge)*bell(d,61.);
    glow+=diffraction(q,.103,lockIn*.68+spark*1.33+echo*.41,56.+spark*93.+echo*24.);
    glow+=diffraction(q,1.668,lockIn*.57+spark*.71,42.+spark*66.);
    glow+=diffraction(q,-.67,.34*lockIn+.87*spark,22.+spark*73.);
    glow+=diffraction(q,.897,.43*lockIn+.53*spark,32.+spark*48.);
    float spokes=pow(saturate(.63+.22*sin(a*16.+2.3)+.15*cos(a*31.-.84)),6.);
    glow+=float3(1,.61,.17)*spokes*exp(-d/52.)*spark*1.16;
    // Two curved currents tighten before the snap.
    float orb=phase(t,.26,.399,.514);
    float lens=d-(8.+17.*(1.-lockIn)+1.05*sin(3.*a-18.*t));
    glow+=float3(1,.602,.145)*orb*(1.05*bell(lens,1.06)+.36*bell(lens,4.1))*
       pow(saturate(.55+.45*cos(a*2.+21.*t)),2.);
    float u=saturate((age+.01)/.344);
    float k=1.-(1.-u)*(1.-u)*(1.-u);
    float radius=8.+k*94.;
    float wisp=sin(5.*a-8.*age)+.61*sin(12.*a+12.*age)+.4*sin(22.*a+2.6)+.16*cos(39.*a);
    float rd=d-radius+wisp*(.61+1.87*k);
    float r=phase(age,-.005,.058,.363);
    float arc=(.14+.86*pow(.5+.5*cos(a*4.+k*2.7+.48*wisp),2.));
    float3 rim=lerp(float3(1.,.392,.041),float3(1.,.91,.53),arc);
    glow+=r*rim*(arc*1.27*bell(rd,1.1+.83*k)+.61*arc*bell(rd,6.)+.28*bell(rd,11.));
    glow+=r*float3(.27,.69,1.)*pow(saturate(cos(a*3.-4.*k)),4.)*
        (bell(rd+6.+8.*k,1.2)*.94+bell(rd+9.,4.)*.44);
    float front=phase(age,.025,.118,.416);
    float ripples=d-6.-79.*(1.-pow(1.-saturate((age-.032)/.35),2.))+.6*wisp;
    glow+=float3(1,.49,.126)*front*bell(ripples,1.2)*pow(saturate(cos(a*3.-8.*age+.6)),2.)*.95;
    float2 offset=(i.uv-.5)*_Size.zw*_Env.w;
    float2 coord=float2(dot(offset,_Axes.xy),dot(offset,_Axes.zw));
    float2 margin=min(coord-_Clip.xy,_Clip.zw-coord);
    i.fade*=saturate(min(margin.x,margin.y)*.14);
    float fade=(1.-smoothstep(.42,.495,max(abs(i.uv.x-.5),abs(i.uv.y-.5))));
    float3 sum=glow*fade;
    #ifdef UNITY_COLORSPACE_GAMMA
      sum=pow(max(0.,sum),.61);
    #endif
    return half4((rgb+sum)*i.fade,src.a*hold*i.fade);
   }
   ENDCG
  }
 }
}
