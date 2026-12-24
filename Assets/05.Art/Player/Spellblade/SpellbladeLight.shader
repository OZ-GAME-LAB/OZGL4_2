Shader "GameLab/Spellblade Light"
{
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+12" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off
            ZWrite Off
            Blend SrcAlpha One
            ColorMask RGB
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Varyings { float4 pos : SV_POSITION; half4 tint : COLOR; float3 uv : TEXCOORD0; };
            Varyings vert(float4 positionOS : POSITION, half4 tint : COLOR, float3 uv : TEXCOORD0)
            {
                Varyings o;
                o.pos = TransformObjectToHClip(positionOS.xyz);
                o.tint = tint;
                o.uv = uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float x = saturate(i.uv.x);
                float y = i.uv.y;
                half4 c = i.tint;
                if (i.uv.z < .5)
                {
                    // 검끝 부근은 선명하게, 손잡이 쪽으로 갈수록 투명하게 만든다.
                    float d = abs(y - .885);
                    float rim = exp2(-d*d*1800);
                    float silk = .87 + .13 * sin(77*y + 8*x + 1.5*sin(26*y - 4*x));
                    float light = exp2(-d*7)*.65 + rim*.92 + .18*exp2(-abs(y-.73)*112);
                    c.rgb = lerp(c.rgb, 1.25, rim*.81);
                    c.a *= light * silk * x*x * smoothstep(0,.35,y) * (1-smoothstep(.90,1,y));
                }
                else if (i.uv.z < 1.5)
                {
                    float r = length(2*i.uv.xy-1);
                    c.a *= exp2(-7*r*r) + .8*exp2(-82*r*r);
                }
                else
                {
                    float v = abs(2*y-1);
                    c.a *= smoothstep(0,.14,x)*(1-smoothstep(.84,1,x))*(.6*exp2(-v*v*6)+.8*exp2(-v*v*81));
                }
                return c;
            }
            ENDHLSL
        }
    }
}