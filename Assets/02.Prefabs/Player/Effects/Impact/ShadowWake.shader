Shader "GameLab/Combat/Shadow wake"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+19" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            ZWrite Off Cull Off Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Input { float4 pos : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; half fade : TEXCOORD1; };
            Varyings vert(Input v)
            {
                Varyings o;
                o.pos = TransformObjectToHClip(v.pos.xyz);
                o.uv = v.uv;
                o.fade = v.color.a;
                return o;
            }

            float cell(float2 p)
            {
                float3 q = frac(float3(p.xyx) * float3(.1031,.103,.0973));
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }
            float noise(float2 x)
            {
                float2 p = floor(x), q = frac(x);
                q = q * q * (3 - 2 * q);
                return lerp(lerp(cell(p),cell(p + float2(1,0)),q.x),
                            lerp(cell(p + float2(0,1)),cell(p + 1),q.x),q.y);
            }
            half4 frag(Varyings i) : SV_Target
            {
                float s = i.uv.x;
                float y = i.uv.y * 2 - 1;
                float tick = _Time.y * 4;
                float2 q = float2(s * 6 - tick, y * 2.5);
                float fog = noise(q) * .67 + noise(q * 2.91 + tick * .27) * .33;
                float spin = 10 * s - tick * 1.57;
                float v = y + sin(spin) * .15 + (fog - .5) * .52;
                half core = exp2(-9 * v * v);
                half mist = (1 - smoothstep(.08,.93,abs(v))) * (.45 + fog);
                half vapor = exp2(-23 * abs(v + .27 * cos(spin)));
                half edge = exp2(-16 * abs(v - .34 - .11 * sin(spin)));
                half3 ember = half3(.46,.079,.98) * (mist * (.21 + .56 * fog) + edge);
                ember += half3(.98,.38,.89) * vapor;
                half fade = i.fade * saturate(5 * (1 - abs(y)));
                return half4((ember + core * half3(.036,.008,.096)) * fade, saturate(.85 * core + .26 * mist) * fade);
            }
            ENDHLSL
        }
    }
}
