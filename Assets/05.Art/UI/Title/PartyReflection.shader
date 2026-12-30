Shader "GameLab/UI/PartyReflection"
{
    Properties
    {
        [PerRendererData] _MainTex ("Portrait item",2D) = "white"{}
        _Box ("Sprite UV",Vector) = (0,0,1,1)
        _Extent ("Item width, height, margin",Vector) = (40,60,14,18)
        _Gold ("Highlight",Vector) = (1,.85,.61,.82)
        _Phase ("Sweep",Float) = 1
        _StencilComp ("Stencil comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil operation", Float) = 0
        _StencilWriteMask ("Stencil write mask", Float) = 255
        _StencilReadMask ("Stencil read mask", Float) = 255
        _ColorMask ("Color mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Alpha clip", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "CanUseSpriteAtlas"="False" }
        Stencil { Ref [_Stencil] Comp [_StencilComp] Pass [_StencilOp] ReadMask [_StencilReadMask] WriteMask [_StencilWriteMask] }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            struct V { float4 vertex:POSITION; float4 color:COLOR; float2 uv:TEXCOORD0; };
            struct F { float4 pos:SV_POSITION; half4 color:COLOR; float2 xy:TEXCOORD0; float2 local:TEXCOORD1; };
            sampler2D _MainTex;
            float4 _MainTex_TexelSize, _Box, _Extent, _Gold, _ClipRect;
            float _Phase;
            F vert(V i)
            {
                F o;
                o.local=i.vertex.xy;
                o.pos=UnityObjectToClipPos(i.vertex);
                o.color=i.color;
                o.xy=i.uv*(_Extent.xy+2*_Extent.zw)-_Extent.zw;
                return o;
            }
            half4 readItem(float2 pos)
            {
                float2 v=pos/_Extent.xy;
                float2 margin=.5*abs(_MainTex_TexelSize.xy/_Box.zw);
                float2 uv=_Box.xy+clamp(v,margin,1-margin)*_Box.zw;
                half4 s=tex2D(_MainTex,uv);
                s.a *= step(0,min(min(pos.x,pos.y),min(_Extent.x-pos.x,_Extent.y-pos.y)));
                return s;
            }
            // The web drawing's diagonal gradient travels only inside the live icon.
            float shine(float2 xy)
            {
                float w=_Extent.x,h=_Extent.y,t=saturate(_Phase);
                float u=(w+h*.56)*t-h*.25,b=max(20,w*.31);
                float2 axis=float2(b*2,h*.15);
                float q=saturate(dot(float2(xy.x-u+b,h-xy.y),axis)/dot(axis,axis));
                float m= q<.45 ? .19*q/.45 :
                         q<.56 ? lerp(.19,_Gold.a,(q-.45)/.11) :
                         q<.68 ? lerp(_Gold.a,.35,(q-.56)/.12) : .35*(1-q)/.32;
                return m*pow(saturate(sin(UNITY_PI*t)),.45);
            }
            half4 frag(F i):SV_Target
            {
                half4 paper=readItem(i.xy);
                // Fold a soft, offset contact shadow under the sprite, including its transparent edge.
                float2 p=i.xy-float2(1,-7);
                half shadow=0;
                [unroll] for(int j=-2;j<=2;j++)
                [unroll] for(int k=-2;k<=2;k++)
                {
                    float2 d=float2(j,k);
                    shadow+=readItem(p+d*4.0).a*exp(-.32*dot(d,d));
                }
                shadow=saturate(shadow*.096)*(1-paper.a);
                float3 rgb=paper.rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                  rgb=LinearToGammaSpace(rgb);
                #endif
                rgb=1-(1-rgb)*(1-_Gold.rgb*shine(i.xy)*paper.a);
                #ifndef UNITY_COLORSPACE_GAMMA
                  rgb=GammaToLinearSpace(rgb);
                #endif
                half alpha=paper.a+shadow;
                half4 c=half4((rgb*paper.a+float3(.0024,.0009,.0018)*shadow)/max(.0001,alpha),alpha)*i.color;
                #ifdef UNITY_UI_CLIP_RECT
                  c.a*=UnityGet2DClipping(i.local,_ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                  clip(c.a-.001);
                #endif
                return c;
            }
            ENDCG
        }
    }
}