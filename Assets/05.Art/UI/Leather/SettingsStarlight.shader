Shader "GameLab/UI/SettingsStarlight"
{
 Properties
 {
    [PerRendererData]_MainTex("Current control",2D)="white"{}
    _Crop("Control UV",Vector)=(0,0,1,1)
    _Control("Width Height Reserved Active",Vector)=(215,66,0,0)
    _Touch("Focus",Float)=0
    _Sweep("Polish",Float)=1
    _StencilComp("Stencil comparison",Float)=8
    _Stencil("Stencil",Float)=0
    _StencilOp("Stencil operation",Float)=0
    _StencilWriteMask("Stencil write mask",Float)=255
    _StencilReadMask("Stencil read mask",Float)=255
    _ColorMask("Color mask",Float)=15
    [Toggle(UNITY_UI_ALPHACLIP)]_UseUIAlphaClip("Alpha clip",Float)=0
 }
 SubShader
 {
  Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True"}
  Stencil { Ref [_Stencil] Comp [_StencilComp] Pass [_StencilOp] ReadMask [_StencilReadMask] WriteMask [_StencilWriteMask] }
  Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
  Blend SrcAlpha OneMinusSrcAlpha
  ColorMask [_ColorMask]
  Pass {
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma target 3.0
   #pragma editor_sync_compilation
   #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
   #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
   #include "UnityCG.cginc"
   #include "UnityUI.cginc"
   struct app {float4 pos:POSITION; float4 color:COLOR; float2 uv:TEXCOORD0;};
   struct vary {float4 pos:SV_POSITION;float4 color:COLOR;float2 uv:TEXCOORD0;float2 world:TEXCOORD1;};
   sampler2D _MainTex;
   float4 _Control,_Crop,_ClipRect;
   float _Touch,_Sweep;
   vary vert(app v) {
     vary o;o.pos=UnityObjectToClipPos(v.pos);o.uv=v.uv;o.color=v.color;o.world=v.pos.xy;return o;
   }
   float rnd(float2 p) {
     float3 q=frac(p.xyx*float3(.1079,.1169,.0999));q+=dot(q,q.yzx+19.41);return frac((q.x+q.y)*q.z);
   }
   float ink(float d,float r){return 1-smoothstep(-r,r,d);}
   float fillet(float d,float w,float aa){return ink(abs(d)-w*.5,aa);}
   float flare(float x){return exp2(-1.443*x*x);}
   float polish(float2 p,float2 h) {
     float axis=p.x-.35*p.y-lerp(-1.3,1.3,_Sweep)*h.x;
     return (flare(axis/(.24*h.x))+.76*flare(axis/(.061*h.x)))*sin(_Sweep*3.14159265);
   }
   float4 silk(float2 p,float aa,float grain){
      float active=_Control.w;
      float hot=_Touch;
      float2 h=_Control.xy*.5;
      float x=abs(p.x),y=p.y;
      float end=h.x-5;
      float sun=saturate(active+.52*hot);
      float beam=polish(p,h);
      float foot=-h.y+7.5;
      float glow=flare(p.x/(h.x*.68));
      float lift=1-smoothstep(0.,h.y*1.88,abs(y-foot));
      float base=lerp(.0,.70,sun)*glow*lift*(1-smoothstep(end-17,end,x))*smoothstep(-h.y,-h.y+7.,y);
      float3 inked=lerp(float3(.110,.079,.139),float3(.43,.307,.238),.68*lift*lift)+grain*.009;
      float4 col=float4(inked,base);
      float pos=abs(y-foot);
      float3 brass=lerp(float3(.54,.35,.201),float3(.994,.806,.486),saturate(.96-x/h.x*.58+.09*grain));
      float span=(1-smoothstep(h.x*.28,end-3.,x))*lerp(1.,smoothstep(9.,11.,x),active);
      float strip=fillet(pos,1.07+active*.29,aa)*span;
      float light=flare(pos*.23)*glow;
      float2 q=float2(x,pos);
      float fstar=min(q.x*1.58+q.y, q.x+q.y*1.58);
      float k=active*ink(fstar-6.55,aa);
      float starLight=flare(length(q)*.099)*active;
      float dotlight=active*ink(abs(x-21.)+pos-1.85,aa);
      float mark=max(max(strip,k),dotlight);
      float3 inset=lerp(brass,float3(1,.908,.69),saturate(.4+.11*(y-foot)))*(.65+.35*step(foot,y));
      float3 details=lerp(brass,inset,k)+float3(.39,.25,.1)*beam*hot;
      float a=saturate(.16*light+.13*starLight+mark)*sun;
      a*=smoothstep(-h.y,-h.y+2.,y);
      float3 prem=col.rgb*col.a*(1-a)+details*a;
      col.a=col.a*(1-a)+a;
      col.rgb=prem/max(.001,col.a);
      return col;
   }
   fixed4 frag(vary i):SV_Target{
      float2 uv=(i.uv-_Crop.xy)/max(_Crop.zw-_Crop.xy,.00001);
      float2 p=(uv-.5)*_Control.xy;
      float aa=clamp(.60*length(fwidth(p))*.7071,.45,1.8);
      float grain=rnd(floor(p*2.7))-.5;
      float4 plate=silk(p,aa,grain);
      plate.rgb=saturate(plate.rgb);
      #ifndef UNITY_COLORSPACE_GAMMA
      plate.rgb=GammaToLinearSpace(plate.rgb);
      #endif
      plate*=i.color;
      #ifdef UNITY_UI_CLIP_RECT
      plate.a*=UnityGet2DClipping(i.world,_ClipRect);
      #endif
      #ifdef UNITY_UI_ALPHACLIP
      clip(plate.a-.001);
      #endif
      return plate;
   }
   ENDCG
  }
 }
}
