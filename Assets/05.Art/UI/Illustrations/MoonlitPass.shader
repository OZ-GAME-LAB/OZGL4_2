Shader "GameLab/UI/MoonlitPass"
{
    Properties
    {
        [PerRendererData] _MainTex ("Landscape", 2D) = "black" {}
        [HideInInspector] _Surface ("Layers", 2D) = "black" {}
        [HideInInspector] _Presentation ("Presentation", Float) = 0
        _StencilComp ("Stencil comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil operation", Float) = 0
        _StencilWriteMask ("Stencil write mask", Float) = 255
        _StencilReadMask ("Stencil read mask", Float) = 255
        _ColorMask ("Color mask", Float) = 15
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" }
        Stencil { Ref [_Stencil] Comp [_StencilComp] Pass [_StencilOp] ReadMask [_StencilReadMask] WriteMask [_StencilWriteMask] }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            sampler2D _MainTex, _Surface;
            float _Presentation;
            float4 _ClipRect;
            struct F {float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float2 xy:TEXCOORD1; float4 color:COLOR;};
            F vert(appdata_full v)
            {
                F o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.uv=v.texcoord.xy;
                o.xy=v.vertex.xy;
                o.color=v.color;
                return o;
            }
            half4 frag(F i):SV_Target
            {
                // Spring is shared with TitleVista. The pixels in that texture are already in display space.
                float3 c=tex2D(_MainTex,i.uv).rgb;
                if(_Presentation>.5)
                {
                    c=tex2D(_Surface,i.uv).rgb;
                    #ifndef UNITY_COLORSPACE_GAMMA
                        c=LinearToGammaSpace(c);
                    #endif
                }
                float2 p=abs((i.uv-float2(.5,.417))/float2(.337,.304));
                float m=1-smoothstep(.42,1.31,pow(dot(p*p,p*p),.25));
                float low=1-smoothstep(.21,.63,i.uv.y);
                if(_Presentation<1.5)c=lerp(c,float3(.029,.034,.083),saturate(m*.62+low*.13));
                #ifndef UNITY_COLORSPACE_GAMMA
                    c=GammaToLinearSpace(c);
                #endif
                float a=i.color.a;
                #ifdef UNITY_UI_CLIP_RECT
                    a*=UnityGet2DClipping(i.xy,_ClipRect);
                #endif
                return half4(c*i.color.rgb,a);
            }
            ENDCG
        }
    }
}
