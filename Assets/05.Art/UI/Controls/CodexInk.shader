Shader "GameLab/UI/CodexInk" {
 Properties {
  [PerRendererData] _MainTex ("Item",2D)="white"{}
  _Restore ("Colour",Range(0,1))=0
  _StencilComp ("Stencil Comparison", Float) = 8
  _Stencil ("Stencil ID", Float) = 0
  _StencilOp ("Stencil Operation", Float) = 0
  _StencilWriteMask ("Stencil Write Mask", Float) = 255
  _StencilReadMask ("Stencil Read Mask", Float) = 255
  _ColorMask ("Color Mask", Float) = 15
 }
 SubShader {
  Tags {"Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "CanUseSpriteAtlas"="True"}
  Stencil { Ref [_Stencil] Comp [_StencilComp] Pass [_StencilOp] ReadMask [_StencilReadMask] WriteMask [_StencilWriteMask] }
  Cull Off Lighting Off ZWrite Off ZTest [unity_GUIZTestMode]
  Blend SrcAlpha OneMinusSrcAlpha
  ColorMask [_ColorMask]
  Pass{
    CGPROGRAM
    #pragma vertex vert
    #pragma fragment frag
    #include "UnityCG.cginc"
    struct vin { float4 v:POSITION; float4 tint:COLOR; float2 uv:TEXCOORD0; };
    struct vout { float4 pos:SV_POSITION; float4 tint:COLOR; float2 uv:TEXCOORD0; };
    sampler2D _MainTex; float _Restore;
    vout vert(vin v){ vout o; o.pos=UnityObjectToClipPos(v.v);o.uv=v.uv;o.tint=v.tint;return o; }
    fixed4 frag(vout i):SV_Target{
      float4 c=tex2D(_MainTex,i.uv)*i.tint;
      float y=dot(c.rgb,float3(.2126,.7152,.0722));
      float gray=pow(max(y,0),.92)*.87;
      return float4(lerp(gray.xxx,c.rgb,saturate(_Restore)),c.a);
    }
    ENDCG
  }
 }
}