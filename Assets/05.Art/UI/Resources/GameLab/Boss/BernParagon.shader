Shader "GameLab/Bern/Paragon"
{
    Properties
    {
        [HideInInspector] _Wisps ("Soul",2D)="gray" {}
        [MainTexture] _BaseMap ("Metal", 2D) = "white" {}
        [Normal] _BumpMap ("Normal", 2D) = "bump" {}
        _Steel ("Metallicity", 2D) = "white" {}
        _Wear ("Ambient occlusion", 2D) = "white" {}
        _Blade ("Blade", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+6" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Back ZWrite On Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 4.5
            #pragma editor_sync_compilation
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
            TEXTURE2D(_Steel); SAMPLER(sampler_Steel);
            TEXTURE2D(_Wear); SAMPLER(sampler_Wear);
            #include "BernSpirit.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _OathSource, _OathAnchor, _OathStage;
            float _Blade, _Refrain;
            CBUFFER_END
            struct V
            {
                float4 pos : SV_POSITION;
                float3 p : TEXCOORD0;
                float3 axis : TEXCOORD1;
                half3 n : TEXCOORD2;
                half4 t : TEXCOORD3;
                float2 uv : TEXCOORD4;
            };
            float hash(float3 p)
            {
                p=frac(p*.1031);
                p+=dot(p,p.yzx+33.33);
                return frac((p.x+p.y)*p.z);
            }
            float noise(float3 p)
            {
                float3 i=floor(p), f=frac(p);
                f=f*f*(3-2*f);
                float4 n=float4(0,1,57,58)+dot(i,float3(1,57,241));
                float4 h=lerp(frac(sin(n)*43758.54),frac(sin(n+241)*43758.54),f.z);
                return lerp(lerp(h.x,h.y,f.x),lerp(h.z,h.w,f.x),f.y);
            }
            V Vert(float3 p:POSITION, float3 n:NORMAL, float4 t:TANGENT, float2 uv:TEXCOORD0)
            {
                V o;
                float3 delta=TransformObjectToWorld(p)-_OathSource.xyz;
                o.axis=delta;
                float split=_OathStage.z;
                o.p=_OathAnchor.xyz+delta*_OathSource.w;
                float3 direction=normalize(float3(delta.x, delta.y-1.35,delta.z)+.0001);
                float shard=hash(floor(delta*1.97));
                o.p+=split*split*direction*(.38+2.2*shard)+float3(0,-1,0)*split*split;
                o.pos=TransformWorldToHClip(o.p);
                o.uv=uv;
                o.n=TransformObjectToWorldNormal(n);
                o.t=half4(TransformObjectToWorldDir(t.xyz),t.w*GetOddNegativeScale());
                return o;
            }
            half4 Frag(V i):SV_Target
            {
                float age=_OathStage.x, heat=_OathStage.y, split=_OathStage.z;
                float3 q=i.axis;
                float wisp=noise(q*2.43-float3(.19,.77,-.13)*age);
                float flow=noise(q*7.63+float3(wisp,.68*wisp-.97*age,.45));
                float mist=.63*wisp+.37*flow;
                float wear=noise(q*18.79);
                float show=_OathAnchor.w;
                float level=show*1.39-.43+mist*.382-.131*q.y+wear*.073;
                float shadeOnly=_OathStage.w;
                level=min(level,show*2.83-.18);
                float fault=abs(noise(q*4.77)-.46);
                if(split>.001) level=min(level,(fault-split*.257)*3.23);
                clip(min(level,i.p.y-.048));
                float seam=1-smoothstep(.005,.103,level);
                float floorLine=1-smoothstep(.0,.773,i.p.y);
                half3 tex=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb;
                half3 surf=UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,i.uv));
                half3 n=normalize(i.n);
                half3 B=normalize(cross(n,i.t.xyz)+.0001)*i.t.w;
                n=normalize(n*max(.38,surf.z)+.781*(i.t.xyz*surf.x+B*surf.y));
                half3 v=GetWorldSpaceNormalizeViewDir(i.p);
                half3 key=normalize(float3(-.76,.63,-.48));
                half3 rim=normalize(float3(.821,.42,.379));
                float diff=saturate(dot(n,key)*.55+.45);
                float light=saturate(dot(n,rim));
                float fresnel=pow(1-saturate(dot(v,n)),3.22);
                float spec=pow(saturate(dot(n,normalize(v+key))),47);
                float warm=pow(saturate(dot(n,normalize(v+rim))),28);
                float value=dot(tex,half3(.299,.587,.114));
                half occlusion=SAMPLE_TEXTURE2D(_Wear,sampler_Wear,i.uv).g;
                half4 steel=SAMPLE_TEXTURE2D(_Steel,sampler_Steel,i.uv);
                float trim=saturate(2.1*(tex.r-tex.b)+1.54*value-.067);
                float relief=pow(saturate(dot(n,normalize(v+half3(.22,.746,.211)))),32);
                float shine=clamp(.43+steel.r*.43+steel.a*.48,.38,1.31);
                float veins=pow(saturate(1-abs(flow-.591)*12.1),3)*smoothstep(.31,.89,wisp);
                if (_Blade < .5)
                {
                    float4 soul=BernSpirit(i.p,age,_Refrain);
                    float limb=smoothstep(.032,.82,i.p.y);
                    float density=.332+.159*mist+.067*heat+.117*fresnel;
                    float edge=.487*fresnel+.176*spec+.168*light*light+.477*seam;
                    float shade=.081*shine*trim+.269*veins+.162*diff*diff+.368*relief*shine;
                    float intensity=(.618+.381*limb)*(.751+.312*heat+.436*split);
                    intensity*=.45+.55*occlusion;
                    float ghost=1-.423*shadeOnly;
                    return BernVeil(soul, density*ghost, intensity*ghost, edge, shade);
                }
                half3 ice=half3(.097,.786,1.93);
                half3 steelRim=half3(.837,.772,1.663);
                half3 shade=half3(.004,.007,.027)*(1+1.3*wisp);
                half3 enamel=lerp(shade,half3(.013,.061,.16),diff*diff);
                enamel*=.354+.414*mist+value*.815;
                enamel+=half3(.745,.687,.992)*shine*relief*.827;
                enamel+=tex*(.069+.613*diff)+trim*steelRim*(.52*diff+.35*light);
                enamel+=ice*(.553*spec+fresnel*(.16+mist*.342)+light*light*.175);
                enamel*=.28+.72*occlusion;
                enamel+=steelRim*(warm*.835+.44*pow(light,7))*(.4+.91*heat);
                enamel+=ice*(.057+.379*heat)*(veins+pow(saturate(mist),4));
                enamel+=steelRim*(.258+.56*heat)*pow(saturate(fresnel),2.34)*saturate(n.y+.42);
                enamel+=(.053+.231*heat)*(.183+diff+.6*fresnel)*lerp(ice,steelRim,.32*trim);
                enamel+=(.3+.942*heat)*pow(saturate(fresnel+.37*spec),1.39)*half3(.795,.638,2.17);
                enamel+=half3(.093,.584,1.16)*floorLine;
                enamel+=ice*(1.71*seam+1.28*split*split);
                return half4(enamel,1);
            }
            ENDHLSL
        }
    }
}
