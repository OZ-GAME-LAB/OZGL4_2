Shader "Hidden/GameLab/MonsterOutline"
{
    Properties
    {
        _Tint("Outline", Color) = (1, 0.86, 0.58, 1)
        _Strength("Strength", Range(0,1)) = 1
        _Width("Width at 1080p", Range(1,3)) = 1.65
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Silhouette"
            ZWrite Off ZTest LEqual Cull Back
            Offset -1, -1
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Mask
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 Vertex(float3 position : POSITION) : SV_POSITION { return TransformObjectToHClip(position); }
            half4 Mask() : SV_Target { return 1; }
            ENDHLSL
        }
        Pass
        {
            Name "Edge"
            ZWrite Off ZTest Always Cull Off
            Blend SrcAlpha OneMinusSrcAlpha
            ColorMask RGB
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Stroke
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                half _Strength;
                float _Width;
            CBUFFER_END
            half Coverage(float2 uv)
            {
                return SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv, 0).r;
            }
            half4 Stroke(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 uv = i.texcoord;
                float2 d = rcp(_ScaledScreenParams.xy) * max(1.0, _Width * _ScaledScreenParams.y / 1080.0);
                half center = Coverage(uv);
                half edge = max(max(Coverage(uv + float2(d.x,0)), Coverage(uv - float2(d.x,0))),
                                max(Coverage(uv + float2(0,d.y)), Coverage(uv - float2(0,d.y))));
                d *= 0.707107;
                edge = max(edge, max(max(Coverage(uv + d), Coverage(uv - d)),
                                     max(Coverage(uv + float2(d.x,-d.y)), Coverage(uv + float2(-d.x,d.y)))));
                return half4(_Tint.rgb, saturate(edge - center) * _Strength * _Tint.a);
            }
            ENDHLSL
        }
    }
}
