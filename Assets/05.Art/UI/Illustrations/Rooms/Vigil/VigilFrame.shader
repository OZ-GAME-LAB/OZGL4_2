Shader "GameLab/UI/Invitation Frame"
{
    Properties
    {
        [PerRendererData] _MainTex ("Chapel", 2D) = "white" {}
        _Surface ("Illustration", 2D) = "white" {}
        _Resolve ("Answer", Range(0,1)) = 0
        _Veil ("Veil", Range(0,1)) = 0
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" }
        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }
        Cull Off Lighting Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            sampler2D _Surface;
            float _Resolve, _Veil;
            struct Vertex { float4 p : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Vary { float4 clip : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };

            Vary vert(Vertex i)
            {
                Vary o;
                o.clip = UnityObjectToClipPos(i.p);
                o.uv = float2(i.uv.x,1-i.uv.y);
                o.color = i.color;
                return o;
            }

            float fall(float2 d, float2 radius)
            {
                float2 v = d / radius;
                return exp2(-dot(v,v));
            }

            half4 frag(Vary i) : SV_Target
            {
                // Only fade the axis that has margins. Keep 16:9 untouched and
                // stop the reflection at the stone column, before it repeats the hand.
                float2 ratio = _ScreenParams.xy / _ScreenParams.yx * float2(9.0/16,16.0/9);
                float2 room = saturate((ratio - 1) * 16);
                float2 extent = abs(i.uv - .5) - .5;
                float2 rim = room * smoothstep(float2(-.036,-.056), float2(.042,.036), extent);
                float2 uv = 1 - abs(1 - abs(i.uv));
                float2 p = uv*float2(1672,941);
                float vow = _Resolve;
                float3 c = tex2D(_Surface, float2(uv.x,1-uv.y)).rgb;
                float2 h = p - float2(1256,252);
                float3 blue = float3(.052,.35,1);
                c += blue * vow * (.148*fall(h,float2(97,118)) + .16*fall(p-float2(1052,610),float2(125,12)));
                float fade = max(rim.x,rim.y);
                float vignette = saturate((length((i.uv-.5)*float2(1.13,.96))-.41)*1.35);
                c *= 1-.43*vignette;
                c = lerp(c,float3(.0012,.003,.007),fade);
                c = lerp(c,float3(.0008,.002,.005),saturate(_Veil));
                return half4(c,1)*i.color;
            }
            ENDCG
        }
    }
}
