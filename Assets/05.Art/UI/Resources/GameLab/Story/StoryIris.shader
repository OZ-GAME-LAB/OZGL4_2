Shader "GameLab/UI/StoryIris"
{
    Properties
    {
        [PerRendererData] _MainTex ("Iris", 2D) = "white" {}
        _Tone ("Silver to garnet", Float) = 0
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
            half _Tone;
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
                // 같은 홍채의 방사형 결은 남기고 각막 반사와 동공에는 색을 입히지 않는다.
                half mask=smoothstep(.009h,.10h,c.r-c.b)*(1-smoothstep(.40h,.78h,c.b));
                half l=dot(c.rgb,half3(.34h,.55h,.11h));
                half3 silver=l*half3(1.14h,1.12h,1.09h);
                half3 garnet=half3(c.r*.66h,c.g*.085h,c.b*.20h);
                c.rgb=lerp(c.rgb,_Tone<0?silver:garnet,abs(_Tone)*mask);
                #ifdef UNITY_UI_CLIP_RECT
                c.a*=UnityGet2DClipping(i.local,_ClipRect);
                #endif
                return c*i.tint;
            }
            ENDCG
        }
    }
}
