Shader "OZGL4/Knights/DeathKnight2/Wisps"
{
    Properties
    {
        [HDR] _Tint("Will-o'-wisp",Color)=(.07,.73,1,1)
        _Intensity("Intensity", Range(0,2))=1
        [HideInInspector] _SampleTime("Pose time",Float)=-1
    }
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent+4" "RenderType"="Transparent"}
        Pass
        {
            Name "Embers"
            Blend One One ColorMask RGB
            ZTest LEqual ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Tint;
                float _Intensity, _SampleTime;
            CBUFFER_END
            struct Fx { float3 pos:POSITION; float2 corner:TEXCOORD0; float2 seed:TEXCOORD1; };
            struct Vary { float4 pos:SV_POSITION; float2 corner:TEXCOORD0; float3 power:TEXCOORD1; };
            Vary Vert(Fx i)
            {
                float time = (_SampleTime < 0 ? _Time.y : _SampleTime) * (30./112.);
                float id = i.seed.x;
                float3 p = i.pos;
                float2 size = i.seed.yy;
                float3 power = _Tint.rgb;
                if(id<0)
                {
                    if(id<-1.5) power = float3(1,.31,.05);
                    power *= (.197+.018*sin(time*6.28318)+.016*cos(time*18.8495)) * (id<-1.5? .55 : 1);
                }
                else
                {
                    float s = frac(time*(2)+.618034*id);
                    float a = id*2.4+s*(2+cos(id*.76));
                    float2 d = float2(cos(a),sin(a));
                    p.xz += d*(.046+.077*s);
                    p.z -= .064*s*s;
                    p.y += .07+.41*s;
                    size.y *= 1.73;
                    power = (fmod(id,4)<1 ? float3(1,.46,.115) : _Tint.rgb) * sin(s*3.14159) * 1.38;
                }
                float3 pivot = TransformObjectToWorld(p);
                float scale = length(GetObjectToWorldMatrix()._m00_m10_m20);
                float3 v = TransformWorldToView(pivot);
                v.xy += i.corner * size * scale;
                Vary o;
                o.pos = mul(UNITY_MATRIX_P,float4(v,1));
                o.corner = i.corner;
                o.power = power*_Intensity;
                return o;
            }
            half4 Frag(Vary i):SV_Target
            {
                float x = saturate(1-length(i.corner));
                return half4(i.power*x*x*(.43+1.13*x*x),0);
            }
            ENDHLSL
        }
    }
}
