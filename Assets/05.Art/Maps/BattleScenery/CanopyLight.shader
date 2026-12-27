Shader "GameLab/BattleScenery/Canopy Light"
{
    Properties
    {
        [HDR] _Tint ("Sunlight", Color) = (1,0.88,0.67,1)
        _Flux ("Intensity", Range(0, 2)) = 0.65
        _Foot ("Ground anchor", Vector) = (0,0,0,1)
        _Axis ("Towards sun", Vector) = (0,1,0,0)
        _Seed ("Variation", Float) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-110" "RenderType"="Transparent" }
        Pass
        {
            Name "Canopy light"
            Cull Back
            Blend One One
            ColorMask RGB
            ZWrite Off
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Tint;
                float4 _Foot;
                float4 _Axis;
                float _Flux;
                float _Seed;
            CBUFFER_END

            struct Interpolator
            {
                float4 positionCS : SV_POSITION;
                float3 direction : TEXCOORD0;
                float3 ground : TEXCOORD1;
            };

            Interpolator Vert(float3 positionOS : POSITION)
            {
                Interpolator o;
                float3 pos = TransformObjectToWorld(positionOS);
                o.positionCS = TransformWorldToHClip(pos);
                o.direction = pos - GetCameraPositionWS();
                o.ground = TransformObjectToWorld(_Foot.xyz) - GetCameraPositionWS();
                return o;
            }

            half4 Frag(Interpolator i) : SV_Target
            {
                // Closest point of a camera ray and the sun axis. The camera's depth
                // truncates the visible part of the light before it reaches opaque geometry.
                float3 ray = normalize(i.direction);
                float3 axis = _Axis.xyz;
                float3 side = cross(ray, axis);
                float inv = rsqrt(max(dot(side, side), 0.001));
                side *= inv;
                float3 transverse = cross(axis, side);
                float width = _Foot.w;
                float closest = dot(i.ground, transverse) * inv;
                float across = dot(i.ground, side) / width;
                float along = dot(ray * closest - i.ground, axis);
                float d = SampleSceneDepth(GetNormalizedScreenSpaceUV(i.positionCS));
                float opaque = LinearEyeDepth(d, _ZBufferParams) / max(0.01, -TransformWorldToViewDir(ray).z);
                float visible = smoothstep(-1.45, 1.45, (opaque - closest) / (width * inv));
                float end = smoothstep(-0.75, 1.4, along) * (1 - smoothstep(4.3, 8.0, along));
                float field = visible * end * (1 - smoothstep(1.55, 2.55, abs(across)));

                float phase = _Seed + _Time.y * 0.32;
                float w = across + 0.012 * sin(phase + across * 2.1);
                float4 lines = (w - float4(-0.61, -0.28, 0.46, 1.18)) * float4(5.7, 14, 3.7, 8.8);
                float streak = dot(exp2(-lines * lines), float4(1.0, 0.49, 0.79, 0.46));
                float core = exp2(-1.65 * across * across);
                float stems = 0.88 + 0.08 * sin(11.8*w + _Seed) + 0.04 * sin(39*w + phase);
                float flicker = 0.965 + 0.035 * sin(phase + along * 0.52 + 2.8*w);
                return half4(_Tint.rgb * (_Flux * (0.069 * streak + 0.011 * core) * stems * flicker * field), 0);
            }
            ENDHLSL
        }
    }
}
