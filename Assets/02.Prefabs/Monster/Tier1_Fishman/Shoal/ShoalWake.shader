Shader "GameLab/Fishman/Shoal Wake"
{
    Properties
    {
        [NoScaleOffset] _Water ("Broken water", 2D) = "white" {}
        [NoScaleOffset] _Wisp ("Wind filament", 2D) = "gray" {}
        _WakeLight ("Linear tint and opacity", Vector) = (1,.88,.63,.72)
        _WakeShape ("Form, travel, curve and variation", Vector) = (0,.3,.24,0)
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+6" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend One OneMinusSrcAlpha
            Cull Off ZWrite Off ZTest LEqual
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_Water); SAMPLER(sampler_Water);
            TEXTURE2D(_Wisp); SAMPLER(sampler_Wisp);
            UNITY_INSTANCING_BUFFER_START(Shoal)
                UNITY_DEFINE_INSTANCED_PROP(float4, _WakeLight)
                UNITY_DEFINE_INSTANCED_PROP(float4, _WakeShape)
            UNITY_INSTANCING_BUFFER_END(Shoal)
            struct Input { float3 position : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Output
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 tint : TEXCOORD1;
                float4 motion : TEXCOORD2;
            };
            Output Vert(Input v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Output o;
                o.position = TransformObjectToHClip(v.position);
                o.uv = v.uv;
                o.tint = UNITY_ACCESS_INSTANCED_PROP(Shoal, _WakeLight);
                o.motion = UNITY_ACCESS_INSTANCED_PROP(Shoal, _WakeShape);
                return o;
            }
            // 물보라와 금속 날은 같은 방향을 따라 흐르되, 날에만 가는 반사광을 남긴다.
            half4 Frag(Output i) : SV_Target
            {
                float kind = i.motion.x, t = i.motion.y, arch = i.motion.z, seed = i.motion.w;
                float2 q = 2 * i.uv - 1;
                float x = i.uv.x;
                float2 fw = clamp(fwidth(q), .004, 1.15);
                float2 dx = ddx(i.uv), dy = ddy(i.uv);
                half3 albedo = i.tint.rgb;
                half a = 0;
                if (kind < 1.5)
                {
                    float bell = 4*x*(1-x);
                    float b = (arch + .058*sin(11*x-6*t+seed)) * bell;
                    float y = q.y-b;
                    float gap = abs(y);
                    float feather = fw.y*.58 + abs(arch*q.x)*fw.x;
                    float taper = smoothstep(0,.64,x) * (1-smoothstep(.78,1,x));
                    float tail = smoothstep(.015,.49,x)*(1-smoothstep(.89,1,x));
                    float wave = seed*.36+.27*t;
                    float2 u = float2(.04+x*.61+wave*.31, saturate(.5+y*1.05));
                    float2 p = float2(saturate(.5+y*.85), .07+x*.62+.24*(.67*seed+.32*t));
                    half foam = SAMPLE_TEXTURE2D_GRAD(_Water,sampler_Water,u,dx,dy).a;
                    half wisp = SAMPLE_TEXTURE2D_GRAD(_Wisp,sampler_Wisp,p,dx.yx,dy.yx).r;
                    float soft = exp2(-y*y*11);
                    float lip = abs(y+(.09+.23*(1-x))*sin(seed*7+1));
                    float filament = 1-smoothstep(.032*taper,.089*taper+feather,gap);
                    float glint = 1-smoothstep(.009*taper,.047*taper+feather,lip);
                    float skirt = saturate(1.05-abs(q.y)*1.21);
                    if (kind < .5)
                    {
                        a = (filament*.78+glint*.42*tail+soft*(.13+.24*foam)+.33*wisp)*sqrt(taper);
                        albedo *= .72+.58*filament+.39*glint;
                    }
                    else
                    {
                        float weave = foam*.92+sqrt(saturate(wisp))*.74;
                        a = (soft*.15+filament*.29+glint*.27+weave)*tail;
                        albedo *= .67+.53*weave+.38*glint;
                    }
                    a *= smoothstep(0,.21,skirt) * saturate(1.66-gap*2.7);
                }
                else if (kind < 2.5)
                {
                    // 작은 물방울. 진행 방향의 앞부분은 둥글고 뒤쪽만 가늘어진다.
                    float2 drop = float2(q.x,q.y*(1.26-.36*q.x));
                    float radius = length(drop);
                    float edge = clamp(max(fw.x,fw.y)*.56,.026,.5);
                    float mask = 1-smoothstep(.82-edge,.82+edge,radius);
                    float rim = smoothstep(.45,.84,radius) * saturate(.59+q.y*.58);
                    float2 d = drop-float2(.27,.29);
                    float fleck = exp2(-dot(d,d)*14);
                    float shine = rim+fleck;
                    a = mask*(.52+.51*shine);
                    albedo = albedo*(.56+.51*shine) + half3(.49,.58,.64)*shine;
                }
                else if (kind < 3.5)
                {
                    // 돌의 갈라진 단면. 회전하는 조각의 모서리에만 빛이 걸린다.
                    float2 f = abs(q+float2(.17*q.y,-.15*q.x));
                    float flank = max(abs(q.x*.62+q.y*.63),abs(q.x*.37-q.y*.92));
                    float d = max(max(f.x*.92,f.y*1.17),flank);
                    float fz = .54*max(fw.x,fw.y);
                    a = 1-smoothstep(.78-fz,.78+fz,d);
                    float crease = q.y+q.x*(seed-.48);
                    float grain = .48+.4*step(.06,crease)+.52*step(.46,crease)+.35*step(.45,q.x);
                    albedo = albedo*grain+.13*smoothstep(.55,.77,d)*saturate(crease);
                }
                else if (kind < 4.5)
                {
                    // 만나는 지점에서 깨지는 얇은 흙먼지와 수증기.
                    float2 c = float2(.06+.78*i.uv.x+.12*seed,saturate(.03+i.uv.y*.84+.11*t));
                    float2 p = float2(saturate(.12+i.uv.y*.73+.14*seed),saturate(.05+.72*x+.19*t));
                    half foam = SAMPLE_TEXTURE2D_GRAD(_Water,sampler_Water,c,dx,dy).a;
                    half wisp = SAMPLE_TEXTURE2D_GRAD(_Wisp,sampler_Wisp,p,dx.yx,dy.yx).r;
                    float r = saturate(1-dot(q,q));
                    a = r*r*(.43+foam*.63+sqrt(saturate(wisp))*.61);
                }
                else
                {
                    float r = dot(q,q);
                    float glow = exp2(-r*7);
                    float sparkle = exp2(-r*71);
                    float axis = exp2(-q.y*q.y*370)*exp2(-abs(q.x)*3.7);
                    a = (.39*glow+sparkle+.56*axis)*saturate(1-r);
                    albedo += half3(.67,.61,.54)*sparkle;
                }
                a = saturate(a*i.tint.a);
                return half4(albedo*a,a);
            }
            ENDHLSL
        }
    }
}
