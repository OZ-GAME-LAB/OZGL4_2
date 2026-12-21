Shader "GameLab/Boss/Wildfire"
{
    Properties { _Seconds("Seconds",Float)=0 }
    SubShader
    {
        Tags { "Queue"="Transparent+20" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Seconds;
            CBUFFER_END
            struct In { float3 position:POSITION; float4 tint:COLOR; float4 data:TEXCOORD0; };
            struct V { float4 screen:SV_POSITION; float4 tint:COLOR; float4 data:TEXCOORD0; };
            V Vert(In a)
            {
                V v;
                v.screen=TransformWorldToHClip(a.position);
                v.tint=a.tint;
                v.data=a.data;
                return v;
            }
            float hash(float2 v)
            {
                float3 a=frac(v.xyx*float3(.1031,.1030,.0973));
                a+=dot(a,a.yzx+33.33);
                return frac((a.x+a.y)*a.z);
            }
            float noise(float2 p)
            {
                float2 a=floor(p), f=frac(p);
                f=f*f*(3-2*f);
                return lerp(lerp(hash(a),hash(a+float2(1,0)),f.x),
                    lerp(hash(a+float2(0,1)),hash(a+1),f.x),f.y);
            }
            float plume(float2 p)
            {
                float2x2 turn=float2x2(1.76,1.07,-1.07,1.76);
                float n=.53*noise(p);
                p=mul(turn,p);
                n+=.27*noise(p);
                p=mul(turn,p);
                return n+.14*noise(p)+.06*noise(mul(turn,p));
            }
            half4 Frag(V v):SV_Target
            {
                float2 uv=v.data.xy;
                float mode=v.data.z;
                float seed=v.data.w;
                half4 c=v.tint;
                float r=dot(uv,uv);
                if(mode>3.5)
                {
                    // Lengthwise flow with slower, curling outer tongues.
                    float x=uv.x, y=uv.y;
                    float2 p=float2(x*8-_Seconds*7.6, y*1.58)+seed;
                    float swirl=plume(p+float2(0,_Seconds*1.94));
                    p+=float2(swirl*2.4,swirl-.5);
                    float wisp=plume(p*2.8);
                    float heat=1-abs(y+.48*(swirl-.5))-.56*x+1.26*(swirl-.5)+.7*(wisp-.5);
                    float opacity=smoothstep(.04,.35,heat)*smoothstep(0,.027,x)*(1-smoothstep(.72,1,x));
                    opacity*=1-smoothstep(.68,1,abs(y));
                    float3 fire=lerp(float3(.48,.018,.003),float3(3.4,.28,.012),smoothstep(.04,.51,heat));
                    fire=lerp(fire,float3(6,2.7,.17),smoothstep(.46,.81,heat));
                    fire=lerp(fire,float3(8,6,1.85),smoothstep(.78,1.25,heat));
                    float a=opacity*c.a;
                    return half4(fire*a,.87*a);
                }
                if(mode>2.5)
                {
                    float n=plume(uv*2.2+seed+float2(.32,-.62)*_Seconds);
                    c.a*=smoothstep(0,1,1-r)*smoothstep(.17,.76,n);
                    c.rgb*=.46+n;
                }
                else if(mode>1.5)
                {
                    float rad=saturate(1-r);
                    return half4(c.rgb*rad*rad*c.a,0);
                }
                else if(mode>.5)
                {
                    c.a*=saturate(1-r);
                }
                else
                {
                    clip(.88-abs(uv.x)-.63*abs(uv.y));
                    c.rgb*=.53+step(0,uv.x)*.63+.19*sin(uv.x*19+seed);
                }
                return half4(c.rgb*c.a,c.a);
            }
            ENDHLSL
        }
    }
}
