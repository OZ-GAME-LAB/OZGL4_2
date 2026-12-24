Shader "GameLab/Combat/RoseSilk"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+132" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            ZTest LEqual ZWrite Off Cull Off Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Input { float4 vertex : POSITION; float4 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 vertex : SV_POSITION; float4 uv : TEXCOORD0; half4 color : COLOR; };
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
                float x = i.uv.x, y = i.uv.y;
                // The vein drifts to one side and the outer lip curls back.
                float stem = x - .1 * sin(3.14 * y) - .085 * y;
                float crown = .068 * exp2(-12 * stem * stem) - .05 * sin(4 * stem);
                float2 p = float2(stem / (.49 + .59 * saturate(y)), 2.0 * (y - .49 + crown * saturate(y)));
                float d = 1 - length(p);
                float aa = clamp(fwidth(d), .055, .84);
                half body = smoothstep(-aa * .55, aa * .55, d);
                half lip = exp2(-4.4 * pow(abs((d - .103) / (.24 + aa)), 2.0)) * smoothstep(.18, .84, y);
                half gleam = i.color.g;
                half exposed = i.color.r;
                half backlit = i.color.b;
                half depth = i.uv.z;
                half v = saturate(y);
                half3 wine = lerp(half3(.089,.002,.031), half3(.24,.003,.073), backlit);
                half3 satin = lerp(half3(.62,.004,.129), half3(1.39,.038,.328), exposed);
                half fold = smoothstep(.02,.84,.53 * v + .3 * depth + .27 * stem + .13 * sin(7 * stem));
                half3 rose = lerp(wine, satin, fold);
                half3 pearl = lerp(half3(1.37,.029,.22), half3(2.56,.78,1.16), gleam);
                half dew = exp2(-9 * dot(p - float2(.38,.63),p - float2(.38,.63))) * gleam;
                half halo = exp2(-6 * max(0, -d)) * (1 - body);
                half3 lit = body * rose + lip * pearl * (.33 + .51 * exposed) + dew * half3(2.4,1.68,1.41);
                lit += half3(.24,.006,.048) * halo * gleam;
                return half4(lit * i.color.a, body * i.color.a);
            }
            ENDHLSL
        }
    }
}
