Shader "GameLab/Dressing/IlluminatedLeather"
{
    Properties
    {
        [PerRendererData] _MainTex ("Relief",2D)="white" {}
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }
    SubShader
    {
        Tags {"Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent"}
        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }
        Cull Off ZWrite Off Lighting Off
        ZTest [unity_GUIZTestMode]
        Blend One OneMinusSrcAlpha
        ColorMask [_ColorMask]
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            struct vtx {
                float4 position : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };
            struct mesh {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 local : TEXCOORD1;
                half4 color : COLOR;
            };
            float4 _ClipRect;
            sampler2D _MainTex;
            mesh vert(vtx v) {
                mesh m;
                m.local=v.position.xy;
                m.uv=v.uv;
#if UNITY_UV_STARTS_AT_TOP
                // Clip space was written directly into the relief target.
                m.uv.y=1.-m.uv.y;
#endif
                m.color=v.color;
                m.position=UnityObjectToClipPos(v.position);
                return m;
            }
            half4 frag(mesh i) : SV_Target {
                half4 c=tex2D(_MainTex,i.uv);
#if defined(UNITY_UI_ALPHACLIP)
                clip(c.a-.001h);
#endif
                half coverage=i.color.a;
#if defined(UNITY_UI_CLIP_RECT)
                coverage*=UnityGet2DClipping(i.local,_ClipRect);
#endif
#ifndef UNITY_COLORSPACE_GAMMA
                half opacity=max(c.a,.004h);
                c.rgb=GammaToLinearSpace(c.rgb/opacity)*opacity;
#endif
                return half4(c.rgb*i.color.rgb,c.a)*coverage;
            }
            ENDCG
        }
    }
}
