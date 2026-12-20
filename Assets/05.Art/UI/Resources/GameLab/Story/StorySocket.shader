Shader "GameLab/UI/StorySocket"
{
    Properties
    {
        [PerRendererData] _MainTex ("Eye", 2D) = "white" {}
        [HideInInspector] _Frame ("Frame", Vector) = (0,0,1,1)
        [HideInInspector] _Window ("Window", Vector) = (0,1,0,1)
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
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma editor_sync_compilation
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            sampler2D _MainTex;
            float4 _Window, _Frame;
            float4 _Contour[17];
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
                // Match the base eye art to each lid, including the upward slant at the far corner.
                float2 size = max(_Frame.zw-_Frame.xy, 1e-5);
                float2 xy = (i.uv - _Frame.xy) / size;
                float t = saturate((xy.x-_Window.x)/max(_Window.y,.001));
                int k = min(15,(int)(t*16.0));
                float4 edges = lerp(_Contour[k],_Contour[k+1],16.0*t-k);
                float depth = (1.0-xy.y-edges.x)/max(.005,edges.y-edges.x);
                float2 mapped = float2(_Window.z+_Window.w*t,
                    1.0-lerp(edges.z,edges.w,lerp(.057,.96,saturate(depth))));
                half4 c = tex2D(_MainTex,_Frame.xy + mapped * size);
                float side = smoothstep(.035,.21,min(t,1.0-t));
                float falloff = smoothstep(-.02,.08,min(depth,1.0-depth));
                c.a *= side * falloff;
                #ifdef UNITY_UI_CLIP_RECT
                c.a*=UnityGet2DClipping(i.local,_ClipRect);
                #endif
                return c*i.tint;
            }
            ENDCG
        }
    }
}
