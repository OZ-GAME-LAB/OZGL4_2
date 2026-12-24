Shader "GameLab/Lucia/Sigil"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+40" "RenderType" = "Transparent" }
        Pass
        {
            Blend One One
            Cull Off
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float4 vertex:POSITION; half4 tint:COLOR; float2 uv:TEXCOORD0; };
            struct Varyings { float4 pos:SV_POSITION; half4 tint:COLOR; float2 uv:TEXCOORD0; };
            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.pos = TransformObjectToHClip(input.vertex.xyz);
                o.uv = input.uv;
                o.tint = input.tint;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float y = abs(2.0*i.uv.y - 1.0);
                float h = saturate(1.0-y);
                float pulse = .84 + .16*cos(30*i.uv.x - _Time.y*11);
                float core = 1.0-smoothstep(.045,.18,y);
                float3 aura = i.tint.rgb * (1.28*h*h*pulse + core*1.6);
                return half4((aura + core*core*.66)*i.tint.a,0);
            }
            ENDHLSL
        }
    }
}
