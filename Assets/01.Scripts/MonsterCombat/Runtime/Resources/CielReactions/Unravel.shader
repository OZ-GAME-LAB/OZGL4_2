Shader "Ciel/Unravel"
{
    Properties
    {
        _BaseMap ("Texture", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (1,1,1,1)
        _Burn ("Unravel", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _BaseColor;
                float _Burn;
                float4x4 _ToCiel;
            CBUFFER_END
            struct A { float3 vertex:POSITION; float2 uv:TEXCOORD0; };
            struct V { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float3 local:TEXCOORD1; };
            V Vert(A v)
            {
                V o;
                float3 world = TransformObjectToWorld(v.vertex);
                o.pos = TransformWorldToHClip(world);
                o.local = mul(_ToCiel,float4(world,1)).xyz;
                o.uv = TRANSFORM_TEX(v.uv,_BaseMap);
                return o;
            }
            float hashCell(float3 p)
            {
                p = frac(p*.1031);
                p += dot(p,p.yzx+33.33);
                return frac((p.x+p.y)*p.z);
            }
            half4 Frag(V i):SV_Target
            {
                float3 p = i.local;
                float seed = hashCell(floor(p*float3(16,70,16)));
                float value = .54*saturate(p.y*.48) + .22*saturate(abs(p.x)) + .24*seed;
                float d = value + .08 - 1.16*_Burn;
                clip(d);
                float3 base = SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb*_BaseColor.rgb;
                float rim = 1-smoothstep(.0,.065,d);
                return half4(base*float3(.64,.29,.4)+rim*float3(3.2,.82,.13),1);
            }
            ENDHLSL
        }
    }
}
