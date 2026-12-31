Shader "OZGL4/Ciel/Silk"
{
    Properties
    {
        _ThreadTint ("Thread color", Color) = (1,0.025,0.086,1)
        _Travel ("Pulse", Float) = 0
        _Pull ("Tension", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+4" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Off
            ZWrite Off
            ZTest LEqual
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _ThreadTint;
                float _Travel;
                float _Pull;
            CBUFFER_END
            struct Input { float4 pos : POSITION; float2 uv : TEXCOORD0; };
            struct Varying { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            Varying Vert(Input v)
            {
                Varying o;
                o.pos = TransformObjectToHClip(v.pos.xyz);
                o.uv = v.uv;
                return o;
            }
            half4 Frag(Varying i) : SV_Target
            {
                float x = i.uv.x;
                float y = i.uv.y * 2 - 1;
                float d = abs(y);
                float aa = clamp(fwidth(y) * .45, .015, .36);
                float center = 1 - smoothstep(.17-aa, .19+aa, d);
                float aura = pow(saturate(1-d), 2.4);
                float travel = abs(frac(x - _Travel * 2 + .5) - .5);
                float light = 1 - smoothstep(0, .13, travel);
                float edge = 1 - smoothstep(.75, 1, d);
                float a = saturate(.94*center + .52*aura) * edge * _ThreadTint.a;
                float3 rgb = _ThreadTint.rgb * (1.3 + .75*_Pull + .6*light);
                rgb += center * (.065 + .55*light);
                return half4(rgb*a + _ThreadTint.rgb*aura*.32*_ThreadTint.a, a);
            }
            ENDHLSL
        }
    }
}
