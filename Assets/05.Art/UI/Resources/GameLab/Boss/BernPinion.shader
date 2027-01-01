Shader "GameLab/Bern/Pinion"
{
    Properties
    {
        [HideInInspector] _Wisps ("Soul",2D)="gray" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+4" "RenderType"="Transparent" }
        Pass
        {
            Cull Off ZWrite On Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 4.5
            #pragma editor_sync_compilation
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "BernSpirit.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _Plume;
            CBUFFER_END
            struct V
            {
                float4 pos:SV_POSITION;
                float3 p:TEXCOORD0;
                float4 uv:TEXCOORD1;
            };
            V Vert(float3 p:POSITION,float4 uv:TEXCOORD0)
            {
                V o;
                o.p=TransformObjectToWorld(p);
                o.pos=TransformWorldToHClip(o.p);
                o.uv=uv;
                return o;
            }
            float mottling(float2 p)
            {
                float2 f=frac(p);
                f=f*f*(3-2*f);
                float4 s=dot(floor(p),float2(1,57))+float4(0,1,57,58);
                float4 h=frac(sin(s)*43758.54);
                return lerp(lerp(h.x,h.y,f.x),lerp(h.z,h.w,f.x),f.y);
            }
            half4 Frag(V i):SV_Target
            {
                float t=_Plume.x, spread=_Plume.y, song=_Plume.z, age=_Plume.w;
                float u=i.uv.x, v=i.uv.y, row=i.uv.z, id=i.uv.w;
                float x=abs(u);
                float2 uv=float2(u,v)+id*8.137;
                float wind=mottling(uv*float2(2.21,6.8)-float2(.19,t*2.61));
                float rough=mottling(uv*float2(11.7,15.56)-float2(1,t*4.73)+wind);
                float4 spirit=BernSpirit(i.p,age,t);
                float q=wind*.37+rough*.24+spirit.x*.39;
                float split=smoothstep(-.356,.135,t);
                float lit=smoothstep(-1.672+.19*id,-1.072+.21*id,t);
                float vanish=.888-split*1.11-.29*(1-v)-id*.14;
                float fire=min(lit*1.71-v-.19-.17*id,vanish)+.971*(q-.47);
                float fray=smoothstep(.298,.939,v);
                float silk=.927-.443*fray-.247*x+.912*(q-.52);
                silk-=.133*pow(saturate(sin(u*15.823+wind*7.11+v*10.14)),3);
                float show=smoothstep(.004,.23,fire)*smoothstep(-.031,.316,silk);
                float3 n=normalize(cross(ddy(i.p),ddx(i.p))+float3(.00001,0,0));
                float3 view=GetWorldSpaceNormalizeViewDir(i.p);
                float facet=abs(dot(n,normalize(float3(.94,.62,-.262))));
                float angle=pow(1-saturate(abs(dot(n,view))),2.61);
                float contour=exp2(-abs(x-.921)*20.67);
                float seam=exp2(-abs(u-.015-.173*(wind-.5))*15.65);
                float glow=exp2(-abs(v+.224*id+(t+.179)*1.269)*8.259);
                float burn=1-smoothstep(.006,.179,min(silk,fire));
                float edge=.202*angle+.314*contour+.151*seam+.467*burn+.239*glow;
                float cut=.14*facet*facet+.061*wind+.091*song*spirit.x;
                float brightness=(.528+.473*fray)*(.527+.473*q+.208*song+.153*spread);
                brightness*=1-.147*row;
                clip(show-.009);
                return BernVeil(spirit,.307*show*(1-.317*fray),show*brightness,edge,cut);
            }
            ENDHLSL
        }
    }
}
