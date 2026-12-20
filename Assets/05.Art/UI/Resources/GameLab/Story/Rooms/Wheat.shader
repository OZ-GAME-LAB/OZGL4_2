Shader "GameLab/Story/Wheat"
{
    Properties
    {
        _Warmth("Hearth", Color) = (1, .97, .92, 1)
        _Toast("Crust", Range(0,1)) = .37
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Draw
            #pragma target 3.0
            #pragma editor_sync_compilation
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            CBUFFER_START(UnityPerMaterial)
            half4 _Warmth;
            half _Toast;
            CBUFFER_END
            struct Input
            {
                float4 pos : POSITION;
                float3 normal : NORMAL;
                float4 grain : TEXCOORD0;
            };
            struct Varyings
            {
                float4 clip : SV_POSITION;
                float3 normal : TEXCOORD0;
                float3 surface : TEXCOORD1;
                float4 grain : TEXCOORD2;
                float3 view : TEXCOORD3;
            };

            Varyings Vert(Input i)
            {
                Varyings o;
                float3 world=TransformObjectToWorld(i.pos.xyz);
                o.normal=TransformObjectToWorldNormal(i.normal);
                o.clip=TransformWorldToHClip(world);
                o.view=GetWorldSpaceViewDir(world);
                o.surface=i.pos.xyz;
                o.grain=i.grain;
                return o;
            }

            float Hash(float3 p)
            {
                p=frac(p*.1031);
                p+=dot(p,p.yzx+31.32);
                return frac((p.x+p.y)*p.z);
            }

            float Grain(float3 p)
            {
                float3 k=floor(p);
                float3 f=frac(p);
                f=f*f*(3-2*f);
                float a=lerp(Hash(k), Hash(k+float3(1,0,0)),f.x);
                float b=lerp(Hash(k+float3(0,1,0)), Hash(k+float3(1,1,0)),f.x);
                float c=lerp(Hash(k+float3(0,0,1)), Hash(k+float3(1,0,1)),f.x);
                float d=lerp(Hash(k+float3(0,1,1)), Hash(k+1),f.x);
                return lerp(lerp(a,b,f.y),lerp(c,d,f.y),f.z);
            }

            half4 Draw(Varyings i) : SV_Target
            {
                float3 n=normalize(i.normal);
                float3 v=normalize(i.view);
                float3 light=normalize(float3(.56,.77,.26));
                float3 p=i.surface*55;
                float flake=Grain(p*float3(1.23,2.73,1.52));
                float wheat=Grain(p*float3(6.3,7.7,5.2));
                float fleck=Grain(p*14.5);
                float split=saturate(i.grain.x+.18*(wheat-.5));
                float peak=i.grain.y;
                float height=i.grain.z;
                float heart=saturate(i.grain.w);
                float dust=smoothstep(.42,.85,.43*flake+.57*wheat);
                float oven=saturate(.18+.46*height+.27*flake+.14*wheat-.36*_Toast);
                float3 crust=lerp(float3(.43,.139,.049),float3(.91,.497,.157),oven);
                crust=lerp(crust,float3(.57,.177,.043),.38*peak);
                crust+=float3(.21,.231,.239)*dust*(.29+.79*peak);
                float3 inner=lerp(float3(.94,.596,.197),float3(1,.86,.554),.52*flake+.48*wheat);
                float3 bread=lerp(crust,inner,smoothstep(.13,.76,split));
                bread=lerp(bread,float3(.96,.807,.557),heart*.91);
                float holes=smoothstep(.69,.84,wheat+.21*(flake-.46))*(split+heart);
                bread*=1-.36*holes;
                bread+=(wheat-.5)*.078+(fleck-.5)*.087;
                float sun=saturate(.42+.76*dot(light,n));
                float rim=pow(saturate(1-dot(n,v)),2.2);
                float base=smoothstep(-.11,.22,height);
                float3 shade=lerp(float3(.586,.475,.456),float3(1.11,1.044,.938),sun);
                float3 col=bread*shade;
                col+=(.09+.35*sun)*rim*float3(1,.667,.403);
                col+=pow(saturate(dot(normalize(light+v),n)),9)*float3(.178,.144,.11)*(.52+.68*flake);
                col*=.63+.37*base;
                col*=lerp(float3(.61,.48,.47),float3(1,1,1),smoothstep(-.05,.33,height));
                col=saturate(col);
                #ifndef UNITY_COLORSPACE_GAMMA
                col=SRGBToLinear(col);
                #endif
                return half4(col*_Warmth.rgb,1);
            }
            ENDHLSL
        }
    }
}