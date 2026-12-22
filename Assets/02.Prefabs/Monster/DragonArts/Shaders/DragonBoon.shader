Shader "CHA/Dragon/DragonBoon"{
 Properties { _Seal("Seal",2D)="white"{} _Edge("Edge",2D)="white"{} _Sand("Sand",2D)="white"{} _Gust("Gust",2D)="white"{} _Channel("Ch",Vector)=(0,0,0,0)  _Warp("Noise",2D)="gray"{} _Cloud("Ash",2D)="white"{} _Fiber("Erosion",2D)="gray"{} _Flake("Flecks",2D)="white"{} }
 SubShader {
 Tags {"Queue"="Transparent+30" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline"}
 Pass {
 ZWrite Off Cull Off Blend One OneMinusSrcAlpha
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 sampler2D _Seal,_Edge,_Sand,_Gust; float4 _Channel;
 sampler2D _Warp,_Cloud,_Fiber,_Flake;
 struct In {float4 p:POSITION; float4 c:COLOR; float4 uv:TEXCOORD0;};
 struct Out {float4 p:SV_POSITION;float4 c:COLOR; float4 uv:TEXCOORD0;};
 Out vert(In i){Out o;o.p=TransformObjectToHClip(i.p.xyz);o.uv=i.uv;o.c=i.c;return o;}
 float4 frag(Out i):SV_Target{
  float2 p=i.uv.xy;float2 a=abs(p);float t=i.uv.w;
  float k=i.uv.z;
  float2 q=float2(p.x*.39-t*.67,p.y*.38+t*.1);
  float n=tex2D(_Warp,q).r;float b=tex2D(_Fiber,q*.87+float2(.1,n*.23)).r;
  float cloud=tex2D(_Cloud,p*.41+float2(.5+t*.21,.5-t*.09)).a;
  float flake=tex2D(_Flake,q+float2(.01,.18)).r;
  float r=dot(p,p); float fade=saturate((1-max(a.x,a.y))*7);
  if(k>19.5 && k<21.5){
    float2 xy=p*.5+.5;
    float2 cell=float2(fmod(floor(t),2.0),floor(floor(t)/2.0));
    float4 texel=tex2D(_Sand,saturate(xy+float2(n-.5,b-.47)*.103)*.488+.006+cell*.5);
    float billow=texel.r*texel.a*(.38+.89*b+.36*n)*(.39+cloud*.85)*saturate((1-r)*2.4);
    float grit=tex2D(_Gust,float2(xy.x,xy.y+(b-.43)*.21)).r;
    float w=saturate(i.c.a*fade*(k<20.5?billow:grit*(.4+.73*n)*saturate(1.06-r)));
    return float4(i.c.rgb*(.76+texel.r*.33)*w,w);
  }
  if(k>21.5){
    float phase=saturate(t);
    float2 xy=p*.5+.5;
    float len=length(p);
    float4 sig=tex2D(_Seal,xy);float4 edge=tex2D(_Edge,xy);
    float ink=lerp(sig.r,sig.a,_Channel.x);
    float flakes=lerp(edge.r,edge.a,_Channel.y);
    float bone=tex2D(_Fiber,xy*1.94+.23).r;
    float coals=tex2D(_Warp,xy*1.3+float2(0,t*.015)).r;
    float grain=.28+.72*saturate(1.3*bone+.68*coals);
    float wear=bone*.14+coals*.18-.14;
    float radius=len+wear*.55;
    float open=smoothstep(radius-.18,radius+.13,phase*1.38);
    float wisp=exp2(-92*pow(abs(phase*1.18-radius),2));
    float cut=smoothstep(-.08,.27,i.c.a-.8*wear);
    float bed=smoothstep(1.04,.25,len)*(.08+.4*grain);
    float etched=pow(saturate(ink*_Channel.z),.77)*(.66+.34*grain);
    float aura=pow(saturate(flakes*_Channel.w),.9);
    float pressure=smoothstep(.16,.52,len);
    float stencil=(etched*.94+aura*.60)*(.55+.45*pressure);
    float alive=.8+.23*coals+.16*bone;
    float alpha=saturate(i.c.a*cut*open*fade);
    float4 light=float4(i.c.rgb*(stencil*alive+bed*.09+wisp*(.11+stencil*.57)),saturate(bed+.4*stencil));
    return light*alpha;
  }


  float intensity;float opacity=.1;
  if(k<.5){
    intensity=saturate(1-r+(.62*(n-.52)))*(.22+.86*cloud)*smoothstep(-1,.0,p.x);
    opacity=.96;
  }else if(k<1.5){
    float edges=1-r+(n-.48)*.81+(b-.36)*.5;
    intensity=smoothstep(.03,.94,edges)*(.31+cloud*.54+n*.52+flake*.8);
    opacity=.46;
  }else if(k<2.5){
    intensity=pow(saturate(1-a.y/(.2+.8*(1-a.x))),1.4)*smoothstep(-1,.64,p.x)*smoothstep(1,.76,p.x)*(.97+b*.3);opacity=.51;
  }else if(k<3.5){
    intensity=exp2(-5.7*r);opacity=.0;
  }else if(k<4.5){
    float ax=abs(p.y+(n-.5)*.81+(b-.42)*.52);
    intensity=smoothstep(.66,.03,ax)*smoothstep(-1,.25,p.x)*smoothstep(1,.4,p.x)*(.28+1.1*n+.38*cloud+flake);
    opacity=.19;
  }else if(k>9.5){
    float2 m=float2(p.x,p.y+.22*(1-p.x*p.x)*sin(t*6));
    float speed=smoothstep(-1,.13,m.x)*smoothstep(1,.75,m.x);
    float contour=1-abs(m.y)*1.46-abs(m.x)*.54;
    float breakup=.54*n+.36*b+.21*cloud;
    intensity=saturate(contour+.62*breakup-.23)*speed*(.18+1.12*breakup);
    opacity=.72;
  }else if(k>8.5){
    float radius=length(p);float glint=pow(saturate(dot(p,float2(.67,.74))+.12),5);
    float bright=1-smoothstep(.03,.16,abs(radius-.74));
    intensity=(.26+.43*bright+.94*glint+.2*step(.035,p.y)*n)*smoothstep(.93,.77,radius);
    opacity=.94;
  }else if(k>7.5){
    float edge=1-abs(p.x)-abs(p.y)*(.85+.63*abs(p.x));
    float polished=step(.0,p.y+p.x*.2);
    intensity=(.1+.25*n+.35*polished+.54*smoothstep(.18,.04,edge)+.32*smoothstep(.16,.01,abs(p.y+p.x*.2)))*smoothstep(.01,.1,edge);
    opacity=.88;
  }else if(k>6.5){
    float profile=1-r+(n-.46)*1.1+(b-.44)*.84;
    intensity=smoothstep(.07,.86,profile)*(.05+.76*cloud+.26*n+.62*flake)*(.86-.42*a.y);
    opacity=.82;
  }else if(k>5.5){
    intensity=saturate(.89-r+(n-.5)*.56+(b-.5)*.3)*(.35+cloud*.76); opacity=1;
  }else{
    intensity=smoothstep(1,.8,abs(p.x)+abs(p.y)*.96)*(.55+.35*step(0,p.y)+n*.28);opacity=.91;
  }
  float alpha=saturate(i.c.a*fade*intensity);
  return float4(i.c.rgb*alpha,alpha*opacity);
 }
 ENDHLSL
 }
 }
}
