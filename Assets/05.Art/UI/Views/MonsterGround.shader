Shader "Hidden/GameLab/MonsterGround"
{
    Properties
    {
        _Onset("Selection time", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-20" "RenderType"="Transparent" }
        Pass
        {
            ZTest LEqual ZWrite Off Cull Back
            Offset -1, -1
            Blend SrcAlpha OneMinusSrcAlpha
            ColorMask RGB
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Onset;
            CBUFFER_END
            struct Varyings
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
            };
            Varyings Vert(float3 position : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.pos = TransformObjectToHClip(position);
                o.uv = (uv - .5) * 2.4;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float age = max(0, _Time.y - _Onset);
                float settle = 1 - smoothstep(0, .23, age);
                float2 p = abs(i.uv) * (1.0 + .072 * settle);
                float r = length(p);
                float pixel = max(.006, length(float2(ddx(r), ddy(r))));
                float radial = abs(r - 1.0);
                float gap = min(p.x, p.y);
                float cut = smoothstep(.078, .112, gap);
                float band = 1 - smoothstep(.52, 1.62, radial / pixel);
                float inner = (1 - smoothstep(.12, 1, abs(r - .932) / pixel)) * smoothstep(.13,.22,gap);
                float diamond = gap * 1.53 + radial;
                float jewel = 1 - smoothstep(.084 - pixel * .55, .084 + pixel * .55, diamond);
                float glint = 1 - smoothstep(.015,.087,diamond);
                float border = max(jewel, cut * band);
                float light = exp2(-radial * 22.0);
                float halo = (1 - smoothstep(.85, 1.09, r)) * .13 + light * .25;
                float gold = saturate(border + inner * .56);
                half3 amber = half3(1.37, .62, .128);
                half3 color = lerp(half3(.16,.056,.011), amber, gold);
                color += half3(.95,.66,.29) * (glint + .31 * border * settle);
                return half4(color, saturate(halo + gold * .97));
            }
            ENDHLSL
        }
    }
}
