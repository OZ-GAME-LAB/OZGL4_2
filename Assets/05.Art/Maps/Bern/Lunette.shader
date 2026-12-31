Shader "OZGL4/Knights/Bern/Rose moonlight"
{
    Properties
    {
        [HDR] _Tint("Blue glass",Color)=(.087,.483,1.22,1)
        [HDR] _Pearl("Clear glass",Color)=(.254,.592,1.08,1)
        _Level("Window light",Range(0,1))=.071
        _Age("Time",Float)=0
        _Phase("Awake",Range(0,1))=0
        _Force("Peal",Range(0,1))=0
    }
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent-145" "RenderType"="Transparent"}
        Pass
        {
            Blend One One
            ColorMask RGB
            ZTest LEqual ZWrite Off Cull Off Offset -2,-1
            HLSLPROGRAM
            #pragma target 4.5
            #pragma editor_sync_compilation
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Sanctum.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Tint, _Pearl;
                float _Age, _Phase, _Level, _Force;
            CBUFFER_END
            struct V {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;};
            V Vert(float3 p:POSITION,float2 uv:TEXCOORD0)
            {
                V o;
                o.pos=TransformObjectToHClip(p);
                o.uv=uv;
                return o;
            }
            half4 Frag(V i):SV_Target
            {
                float depth=i.uv.y;
                float2 p=i.uv*2-1;
                // At grazing incidence the leading grows soft, but the stone stays visible through every pane.
                p.x*=1.44-.176*depth;
                p.x+=.159*p.y;
                p.y=p.y*1.101+.112;
                float r,rose,metal,lattice,dome;
                WindowLead(p,r,rose,metal,lattice,dome);
                float spread=clamp(max(fwidth(p.x),fwidth(p.y)),.012,.055);
                float penumbra=spread*.71+.011+.007*depth;
                float border=1-smoothstep(-.067,.004,dome);
                float bars=1-.861*cut(metal,.036,penumbra);
                bars*=1-.557*cut(lattice,.061,penumbra*2.15)*smoothstep(.59,.66,r);
                float daisy=1-smoothstep(.443,.683,r);
                float clouds=noise2(p*1.97-float2(.092,.011)*_Age);
                float uneven=noise2(p*float2(73,116));
                float moss=noise2(p*11.3);
                float chipped=saturate(.133+.664*uneven+.559*moss);
                float transmission=lerp(.473,1,clouds)*lerp(.325,1,chipped);
                float pane=noise2(floor(p*float2(8,12))*.39);
                float3 tint=lerp(_Tint.rgb,_Pearl.rgb,.196+.61*pane+.18*daisy);
                float ray=smoothstep(.032,.237,depth)*(1-smoothstep(.792,.985,depth));
                float angle=.364+.636*pow(saturate(1-p.x*p.x),2);
                float air=.134*exp2(-3.46*dot(p,p))+.039*exp2(-4.7*abs(p.x));
                float wash=border*angle*bars*(.402+.318*daisy+.21*pane+.15*exp(-6*r));
                float energy=_Level*ray*transmission*(1+.823*_Phase+.438*_Force);
                float bloom=smoothstep(.339,.92,_Phase);
            float tracer=bloom*border*(1-smoothstep(.41,.74,r))*bars*ray;
            float tinted=energy*(wash+air)*(1+.539*bloom);
            return half4(tint*tinted+half3(.024,.113,.238)*tracer*transmission,0);
            }
            ENDHLSL
        }
    }
}
