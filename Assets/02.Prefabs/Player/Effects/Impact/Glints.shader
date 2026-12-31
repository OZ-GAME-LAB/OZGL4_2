Shader "GameLab/Combat/Glints"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+38" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            ZWrite Off Cull Off Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Input { float4 vertex : POSITION; half4 color : COLOR; float4 uv : TEXCOORD0; };
            struct Varyings { float4 vertex : SV_POSITION; half4 color : COLOR; float4 uv : TEXCOORD0; };

            Varyings vert(Input v)
            {
                Varyings o;
                o.vertex = TransformObjectToHClip(v.vertex.xyz);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 p = i.uv.xy;
                half3 dye = i.color.rgb;
                half a = i.color.a;
                half3 pale = lerp(dye, half3(.92,.95,1), .64);
                half shine = i.uv.w;
                // The adventurer's blade sweeps a continuous surface from the hilt to the outer edge.

                // 모험가의 손끝과 마법 탄두, 금빛 꼬리. 기존 타격 메시 안에서 그린다.
                if (i.uv.z > 3.5)
                {
                    float2 s = float2(2 * p.x - 1, p.y);
                    half3 light = half3(1, .663, .256);
                    if (i.uv.z > 5.5)
                    {
                        float d = abs(s.x) + abs(s.y);
                        float w = clamp(fwidth(d), .035, .48);
                        half body = 1 - smoothstep(1 - w, 1, d);
                        half cut = smoothstep(-w, w, -s.x * s.y);
                        half edge = 1 - smoothstep(0, w * 1.5, abs(d - .86));
                        half3 gem = dye * (.28 + cut * .63 + edge * .28);
                        gem += light * (edge * .65 + cut * .12 + exp2(-13 * d * d) * shine);
                        return half4(a * body * gem, 0);
                    }
                    if (i.uv.z > 4.5)
                    {
                        float u = saturate(p.x);
                        float y = p.y * p.y;
                        half tip = smoothstep(.0, .54, u) * (1 - smoothstep(.81, 1, u));
                        half core = exp2(-48 * y);
                        half veil = exp2(-5.2 * y) * saturate(1 - y);
                        half3 thread = dye * (veil * .71 + core * .58) + light * (core * shine);
                        return half4(thread * a * tip, 0);
                    }
                    float r2 = dot(s, s);
                    half bloom = exp2(-4.3 * r2) * saturate(1 - r2);
                    half pin = exp2(-33 * r2);
                    return half4(a * (dye * bloom + (light + .4 * dye) * pin * shine), 0);
                }
                if (i.uv.z > 2.5)
                {
                    float age = saturate(p.x);
                    float v = saturate(p.y);
                    float d = (v - .858) * (.55 + .45 * age);
                    float hot = exp2(-1380 * d * d);
                    float glow = exp2(-98 * d * d);
                    float secondary = exp2(-3600 * (v - .949) * (v - .949));
                    float arc = smoothstep(.02,.88, v) * (1 - smoothstep(.844,1,v));
                    float grain = .83 + .17 * sin(47 * v + i.uv.w * 94 + 2 * sin(23 * v));
                    float feather = smoothstep(.02, .96, age) * a;
                    half3 gold = dye * (glow * .66 + arc * .64 * grain + .46 * secondary);
                    gold += half3(1,.74,.27) * hot * 1.68;
                    return half4(gold * feather, 0);
                }
                // The player uses a softer, tinted edge. Weapon sparks retain their original profile.
                if (i.uv.z > 1.5)
                {
                    half taper = smoothstep(.0,.68,p.x) * smoothstep(.0,.13,1 - p.x);
                    half y = p.y / (.58 + .42 * taper);
                    half core = exp2(-24 * y * y);
                    half silk = exp2(-5.8 * y * y);
                    half sheen = saturate(1 - 6 * abs(p.x - .76));
                    half3 color = dye * (silk * .94 + core * .68);
                    color += lerp(dye, half3(.98,1,1), .62) * core * (.6 + sheen * 1.4);
                    return half4(color * a * taper, 0);
                }
                if (i.uv.z < .5)
                {
                    half tip = saturate((1 - p.x) * 9) * smoothstep(.03,.62,p.x);
                    float y = p.y * p.y;
                    half core = exp2(-20 * y);
                    half veil = exp2(-4.7 * y);
                    return half4((pale * (1.9 + shine) * core + dye * .42 * veil) * a * tip, 0);
                }
                // Subpixel white centre and a much fainter coloured halo.
                p.x = p.x * 2 - 1;
                float r = dot(p,p);
                half pin = exp2(-26 * r);
                half halo = exp2(-5.4 * r) * saturate(1 - r);
                half twinkle = shine * shine;
                half3 hot = lerp(dye, half3(1,.97,1), .32 + .48 * twinkle);
                half3 radiance = hot * pin * (2.27 + 3.88 * twinkle) + dye * halo * (.21 + .36 * twinkle);
                return half4(radiance * a, 0);
            }
            ENDHLSL
        }
    }
}
