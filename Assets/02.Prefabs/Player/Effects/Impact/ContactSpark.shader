Shader "GameLab/Combat/Sparks"
{
    Properties
    {
        _Shape("Streak, flare, chip or ash", Float) = 0
        _Intensity("Intensity", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+35" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            ZWrite Off Cull Off Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half _Shape, _Intensity;
            CBUFFER_END
            struct Input { float4 positionOS : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            Varyings vert(Input v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.color = v.color;
                o.uv = v.uv * 2 - 1;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 p = i.uv;
                half a = i.color.a;
                half3 color = i.color.rgb;
                float r2 = dot(p, p);
                if (_Shape < .5)
                {
                    half width = abs(p.x) + .88 * abs(p.y);
                    half edge = saturate(1.0 - width);
                    half core = smoothstep(.35, .88, edge);
                    half3 heat = lerp(color, half3(1.0, .963, .87), core * a);
                    return half4(heat * (.68 * edge + 1.28 * core) * a * _Intensity, .19 * edge * a);
                }
                if (_Shape < 1.5)
                {
                    half bloom = exp2(-7.2 * r2) * saturate(1 - r2);
                    half white = exp2(-72 * r2);
                    half ray = exp2(-3.7 * p.x * p.x - 53 * abs(p.y)) * saturate(1 - abs(p.x));
                    return half4((color * (.72 * bloom + .52 * ray) + .84 * white) * a * _Intensity, 0);
                }
                if (_Shape < 2.5)
                {
                    // A short, irregular sliver with one bright facet.
                    half d = max(abs(p.x + p.y * .26), abs(p.y) + p.x * .34);
                    half edge = 1 - smoothstep(.58, .78, d);
                    half3 fleck = color * (.32 + .68 * step(.025, p.y + p.x * .62));
                    return half4(fleck * a * edge * _Intensity, a * edge);
                }
                half dust = saturate(1 - r2);
                dust *= dust * a;
                return half4(lerp(color, half3(.25, .185, .12), .76) * _Intensity * dust, dust);
            }
            ENDHLSL
        }
    }
}
