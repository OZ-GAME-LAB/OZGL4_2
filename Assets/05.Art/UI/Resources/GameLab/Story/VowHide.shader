Shader "GameLab/UI/VowHide"
{
    Properties
    {
        [PerRendererData] _MainTex ("Leather", 2D) = "white" {}
        _Dusk ("Dusk", Range(0,1)) = 1
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }
    SubShader
    {
        Tags {"Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "CanUseSpriteAtlas"="True"}
        Stencil { Ref [_Stencil] Comp [_StencilComp] Pass [_StencilOp] ReadMask [_StencilReadMask] WriteMask [_StencilWriteMask] }
        ZWrite Off Cull Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma editor_sync_compilation
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            sampler2D _MainTex;
            half _Dusk;
            float4 _ClipRect;
            struct v2f {float4 pos:SV_POSITION; float2 uv:TEXCOORD0; half4 tint:COLOR; float2 local:TEXCOORD1;};
            v2f vert(appdata_full v){
                v2f o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.local=v.vertex.xy;
                o.uv=v.texcoord.xy;
                o.tint=v.color;
                return o;
            }
            half4 frag(v2f i):SV_Target{
                half4 c=tex2D(_MainTex,i.uv);
                // 동행 가죽의 밝기와 잔결은 남긴다. 황동, 밧줄, 천과 지퍼 이빨은 따뜻한 색을 지킨다.
                #ifdef UNITY_COLORSPACE_GAMMA
                    half3 s=c.rgb;
                #else
                    half3 s=LinearToGammaSpace(c.rgb);
                #endif
                half l=dot(s,half3(.33h,.53h,.14h));
                half warm=smoothstep(.25h,.48h,s.g)*smoothstep(.003h,.060h,s.g-.5h*(s.r+s.b));
                half canvas=smoothstep(.48h,.76h,s.g)*smoothstep(.15h,.42h,s.b);
                half3 blue=half3(.55h,.683h,.816h)*l+half3(.008h,.015h,.026h);
                blue+=smoothstep(.49h,1.h,l)*half3(.233h,.144h,.072h);
                half metal=smoothstep(.235h,.59h,s.g)*smoothstep(.038h,.17h,s.g-s.b)*smoothstep(.605h,.815h,s.g/(.002h+s.r));
                half strength=_Dusk*(1-.966h*max(max(warm,canvas),metal));
                s=lerp(s,blue,strength);
                #ifdef UNITY_COLORSPACE_GAMMA
                    c.rgb=s;
                #else
                    c.rgb=GammaToLinearSpace(s);
                #endif
                #ifdef UNITY_UI_CLIP_RECT
                c.a*=UnityGet2DClipping(i.local,_ClipRect);
                #endif
                return c*i.tint;
            }
            ENDCG
        }
    }
}
