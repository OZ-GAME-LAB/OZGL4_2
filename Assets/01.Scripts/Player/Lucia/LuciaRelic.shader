Shader "GameLab/Lucia/Relic"
{
    Properties
    {
        [HDR] _Crystal ("Crystal", Color) = (.52,.09,1.32,1)
        [HDR] _Fire ("Edge", Color) = (1.75,.48,.075,1)
        _Reveal ("Reveal", Range(0,1)) = 1
        _Spark ("Charge", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="AlphaTest" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Crystal, _Fire;
                float _Reveal, _Spark;
            CBUFFER_END
            struct Vertex { float4 p:POSITION; float3 n:NORMAL; float4 detail:TEXCOORD1; };
            struct Surface { float4 p:SV_POSITION; float3 n:TEXCOORD0; float3 view:TEXCOORD1; float4 uv:TEXCOORD2; };
            Surface Vert(Vertex v)
            {
                Surface o;
                float3 world=TransformObjectToWorld(v.p.xyz);
                o.p=TransformWorldToHClip(world);
                o.n=TransformObjectToWorldNormal(v.n);
                o.view=GetWorldSpaceViewDir(world);
                o.uv=v.detail;
                return o;
            }
            half4 Frag(Surface i):SV_Target
            {
                float d=i.uv.x;
                float x=abs(i.uv.y);
                float phase=d*28-_Time.y*4;
                float front=_Reveal*1.25-.12-d+.035*sin(phase+11*x)+.017*sin(phase*2-65*x);
                clip(front);
                float3 n=normalize(i.n);
                float3 v=normalize(i.view);
                float edge=pow(1-saturate(abs(dot(n,v))),2.7);
                float3 r=reflect(-v,n);
                float sheen=pow(abs(dot(r,normalize(float3(.18,.76,.61)))),8);
                float light=saturate(.55+r.y*.5)+.19*sin(r.y*16+3);
                float vein=pow(.5+.5*cos(phase+3*sin(8*x+_Time.y)),4);
                float wave=pow(.5+.5*cos(18*d-_Time.y*5),11);
                float gold=step(.5,i.uv.z)*(1-step(1.5,i.uv.z));
                float gem=step(1.5,i.uv.z)*(1-step(2.5,i.uv.z));
                float metal=step(2.5,i.uv.z);
                float3 crystal=_Crystal.rgb;
                float3 opal=crystal*(.075+.18*light+.176*vein+.53*edge+.36*wave+.214*_Spark);
                opal+=float3(.75,.53,1)*(.11*light+edge*.55+.37*sheen);
                float3 bronze=_Fire.rgb*(.029+.58*pow(saturate(light),3)+.32*edge)
                    +sheen*float3(.87,.59,.32)+float3(.068,.04,.119)*light;
                float3 dark=crystal*(.009+light*.048)+edge*.128+sheen*.385;
                float3 paint=lerp(lerp(opal,bronze,gold),dark,metal);
                paint=lerp(paint,crystal*1.45+float3(.4,.52,.95)*(.58+wave+sheen),gem);
                float trace=(1-smoothstep(.015,.075,x))*saturate(i.uv.w);
                paint+=trace*crystal*(.76+vein)+(.44+crystal)*(.55*edge+.37*wave)*_Spark;
                if(i.uv.w>1.5)
                {
                    float engrave=1-smoothstep(.015,.064,x);
                    float bevel=smoothstep(.62,.93,x);
                    float rune=abs(frac(d*12.0)-.5);
                    float letters=(1-smoothstep(.035,.088,abs(rune-x*.676)))*(1-smoothstep(.253,.435,x));
                    float center=saturate(.07+x*.51);
                    float3 steel=crystal*(center*.27+.081*vein+.071*wave)+.32*sheen+.06*light;
                    paint=lerp(steel,crystal*.47+float3(.84,.73,1)*(.28+.8*light),bevel);
                    paint+=engrave*(crystal+.25)*(.86+wave*.56)+letters*(crystal+.48)*(.58+wave);
                    paint+=_Fire.rgb*.64*(1-smoothstep(.013,.046,abs(x-.593)));
                }
                if(i.uv.z>3.5)
                    paint=lerp(float3(.32,.003,.155),float3(1.93,.258,.875),saturate(sheen*.82+.49*edge+.21*light+.47*wave));
                paint+=float3(2.8,1.46,2.72)*(1-smoothstep(.0,.065,front));
                return half4(paint,1);
            }
            ENDHLSL
        }
    }
}
