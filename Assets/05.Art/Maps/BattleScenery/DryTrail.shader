Shader "GameLab/BattleScenery/Dry Trail"
{
    Properties
    {
        [NoScaleOffset] _Soil ("Soil", 2D) = "gray" {}
        [NoScaleOffset] _Gravel ("Gravel", 2D) = "gray" {}
        _Strength ("Trail", Range(0, 1)) = 0.85
        _Relief ("Shade", Range(0, 1.5)) = 1
        _Seed ("Variation", Float) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-200" "RenderType"="Transparent" }
        Pass
        {
            Name "Dry trail"
            Blend DstColor Zero
            ColorMask RGB
            Cull Back
            ZWrite Off
            ZTest LEqual
            Offset -1, -1

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_Soil); SAMPLER(sampler_Soil);
            TEXTURE2D(_Gravel); SAMPLER(sampler_Gravel);
            CBUFFER_START(UnityPerMaterial)
                float _Strength;
                float _Relief;
                float _Seed;
            CBUFFER_END

            struct Interpolator
            {
                float4 positionCS : SV_POSITION;
                float2 ground : TEXCOORD0;
                half4 weight : TEXCOORD1;
            };

            Interpolator Vert(float3 positionOS : POSITION, half4 color : COLOR)
            {
                Interpolator o;
                o.positionCS = TransformObjectToHClip(positionOS);
                o.ground = positionOS.xz + _Seed;
                o.weight = color;
                return o;
            }

            half4 Frag(Interpolator i) : SV_Target
            {
                // Two unrelated tiling scales in ground space. No screen-space filter.
                float2 p = i.ground;
                half gravel = SAMPLE_TEXTURE2D(_Gravel, sampler_Gravel, p * 0.218).g;
                half mud = SAMPLE_TEXTURE2D(_Soil, sampler_Soil,
                    float2(0.16*p.x - 0.34*p.y, 0.34*p.x + 0.16*p.y)).g;
                half macro = SAMPLE_TEXTURE2D(_Gravel, sampler_Gravel, p * 0.035).r;
                half grit = saturate(0.5h + 1.96h * (gravel - 0.11h));
                half soil = saturate(0.5h + 2.48h * (mud - 0.07h));
                half breaks = saturate(0.5h + 2.8h * (macro - 0.13h));
                half band = i.weight.a + (breaks - 0.5h) * 0.20h + (grit - 0.5h) * 0.15h;
                half tread = smoothstep(0.14h, 0.84h, band);
                half rut = 1 - smoothstep(0.018h, 0.105h, abs(band - 0.63h));
                half rim = 1 - smoothstep(0.0h, 0.066h, abs(band - 0.74h));
                half wear = saturate(0.49h + 0.67h * breaks + 0.3h * (soil - 0.5h));
                half3 clay = lerp(half3(1.39h,1.09h,0.80h), half3(1.23h,1.24h,1.21h), grit);
                half3 coat = lerp(1, clay * (1 + (grit - 0.5h) * 0.69h + (soil - 0.5h) * 0.54h),
                                  _Strength * tread * wear);
                coat *= 1 - _Strength * (0.23h + 0.16h * wear) * rut;
                coat += half3(0.26h,0.19h,0.11h) * _Strength * rim * saturate((grit - 0.42h) * 3.6h);
                // Only modulate the light already reaching the opaque terrain, retaining its shadows.
                half3 light = lerp(1, i.weight.rgb, _Relief);
                return half4(max(0.15h, light * coat), 1);
            }
            ENDHLSL
        }
    }
}
