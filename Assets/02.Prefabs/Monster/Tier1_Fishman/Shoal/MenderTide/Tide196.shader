Shader "CHA/Fishman Mending Current"
{
    Properties
    {
        [NoScaleOffset] _Water ("Water edge",2D)="white"{}
        [NoScaleOffset] _Wisp ("Silver wake",2D)="gray"{}
        [NoScaleOffset] _Feather ("Gathered spray",2D)="white"{}
        _Tint ("Tint",Color)=(.4,.8,.74,1)
        _Pulse ("Variant, progress, age, height",Vector)=(0,.5,0,0)
    }
    SubShader
    {
        Tags {"RenderType"="Transparent" "Queue"="Transparent+1" "RenderPipeline"="UniversalPipeline"}
        Pass
        {
            Cull Off ZWrite Off ZTest LEqual
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_Water);SAMPLER(sampler_Water);
            TEXTURE2D(_Wisp);SAMPLER(sampler_Wisp);
            TEXTURE2D(_Feather);SAMPLER(sampler_Feather);
            UNITY_INSTANCING_BUFFER_START(Foam)
                UNITY_DEFINE_INSTANCED_PROP(float4,_Tint)
                UNITY_DEFINE_INSTANCED_PROP(float4,_Pulse)
            UNITY_INSTANCING_BUFFER_END(Foam)
            struct V {float3 position:POSITION;float2 uv:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID};
            struct P {float4 position:SV_POSITION;float2 uv:TEXCOORD0;half4 rgba:TEXCOORD1;float4 info:TEXCOORD2;};
            P vert(V v)
            {
                P o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.position=TransformObjectToHClip(v.position);
                o.uv=v.uv;
                o.rgba=UNITY_ACCESS_INSTANCED_PROP(Foam,_Tint);
                o.info=UNITY_ACCESS_INSTANCED_PROP(Foam,_Pulse);
                return o;
            }
            half4 frag(P i):SV_Target
            {
                float2 uv=i.uv;
                float kind=i.info.x, travel=i.info.y, t=i.info.z, arch=i.info.w;
                float x=uv.x;
                float y=uv.y-.5;
                half a=0, core=0;
                if(kind < .5)
                {
                    // 두 점 사이에서만 자라고, 앞머리가 닿을 때 꼬리가 엷어진다.
                    float arc=4*x*(1-x);
                    y-=(arch+.012*sin(x*15-t*4))*arc;
                    float lag=travel-x;
                    float fade=smoothstep(-.024,.032,lag)*(1-smoothstep(.12,.68,lag));
                    float2 c=float2(x*.65+(1-t)*.35,clamp(.5+y*3.4,.005,.995));
                    half body=SAMPLE_TEXTURE2D(_Water,sampler_Water,c).a*saturate(1.36-abs(y)*8);
                    half wake=SAMPLE_TEXTURE2D(_Wisp,sampler_Wisp,float2(clamp(.5+y*2.35,.002,.998),x*.62+(1-t)*.38)).r;
                    half ripple=sqrt(saturate(wake))*saturate(1-abs(y)*4);
                    float spineGap=abs(y+.015*sin(x*18-t*5));
                    half center=exp2(-spineGap*spineGap*1300);
                    half foam=exp2(-spineGap*spineGap*67);
                    core=(center*.38+body*.73+ripple*.9);
                    a=fade*(core+foam*.24)*smoothstep(0,.052,x)*(1-smoothstep(.95,1,x));
                }
                else if(kind < 1.5)
                {
                    // 가장자리의 사각형을 감추고 물보라의 중심만 남긴다.
                    float2 q=(uv-.5)*2;
                    float r=dot(q,q);
                    float soft=saturate(1-r);
                    half f=SAMPLE_TEXTURE2D(_Feather,sampler_Feather,float2(saturate(x*.82+.12),uv.y)).a;
                    a=soft*(f*1.17+soft*.35);
                    core=saturate(f);
                }
                else if(kind < 2.5)
                {
                    float arc=sin(PI*x);
                    y-=arch*arc;
                    half strand=SAMPLE_TEXTURE2D(_Wisp,sampler_Wisp,float2(saturate(.5+y*1.12),frac(x*.7-t*.32))).r;
                    half crest=SAMPLE_TEXTURE2D(_Water,sampler_Water,float2(saturate(.61*x+.2-.26*t),saturate(.5+y*2))).a;
                    float border=saturate(1-abs(y)*3);
                    core=crest*.48+sqrt(saturate(strand))*1.15;
                    a=border*(core+.125*border)*smoothstep(0,.24,x)*(1-smoothstep(.7,1,x));
                }
                else
                {
                    float2 p=(uv-.5)*2;
                    float r=saturate(1-dot(p,p));
                    a=r*r;core=a*a;
                }
                half alpha=saturate(a*i.rgba.w);
                half3 tint=i.rgba.rgb * (.72 + .64*core);
                return half4(tint*alpha,alpha*.76);
            }
            ENDHLSL
        }
    }
}