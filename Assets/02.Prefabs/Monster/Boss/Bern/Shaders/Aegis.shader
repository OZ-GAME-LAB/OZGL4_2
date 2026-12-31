Shader "OZGL4/Knights/Bern/Aegis"
{
    Properties
    {
        _Age("Opening",Float)=0
        _Power("Strength",Float)=1
        _Pulse("Mending",Float)=0
        _Arm("Weapon",Float)=0
        _Ascend("Phase",Float)=0
        _Span("Height",Float)=1
        _Fire("Echo",Float)=0
        [HDR] _Gilt("Glass",Color)=(1.335,.593,.121,1)
        [HDR] _Tin("Edge",Color)=(1.337,1.016,.624,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+6" }
        Pass
        {
            Cull Off ZWrite Off ZTest LEqual Blend One One
            ColorMask RGB
            HLSLPROGRAM
            #pragma target 4.5
            #pragma editor_sync_compilation
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
            float4 _Gilt, _Tin;
            float _Age, _Power, _Pulse, _Arm, _Ascend, _Span, _Fire;
            CBUFFER_END

            struct Input { float3 p : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 p : SV_POSITION; float2 xy : TEXCOORD0; };
            Varyings Vert(Input v)
            {
                Varyings o;
                o.xy = v.uv*2-1;
                o.p = TransformObjectToHClip(v.p);
                return o;
            }
            float feather(float d, float thickness)
            {
                float g = max(.003,fwidth(d)*.71);
                return 1-smoothstep(thickness-g,thickness+g,abs(d));
            }
            float dash(float angle, float count)
            {
                return abs(frac(angle*count+.5)-.5);
            }

            // A struck shield rings from the centre, then opens into four short arcs.
            half3 Deflect(float2 p, float t)
            {
                float r = length(p);
                float a = atan2(p.y,p.x+.000013)/(2*PI);
                float rise = 1-pow(saturate(1-t/.436),3);
                float decay = 1-smoothstep(.347,1,t);
                float q = .18 + .523*rise + .168*t;
                float rim = r-q;
                float shimmer = dash(a+.077*t,4);
                float veil = smoothstep(.217,.82,r)*saturate(1-r/max(.031,q));
                float sweep = (.32+.68*smoothstep(.046,.204,shimmer));
                float fleck = 1-smoothstep(.111,.389,dash(a-.153*t,32));
                float light = feather(rim,.012)*sweep + feather(rim+.067,.006)*(.39+.61*fleck);
                float aura = exp2(-abs(rim)*12)*.55*sweep + exp2(-abs(rim+.148)*21)*.14;
                float ring = feather(rim-.058,.016)*fleck*(1-smoothstep(.083,.346,shimmer));
                float diagonal = max(abs(p.x+p.y),abs(p.x-p.y));
                float crosshair = feather(min(abs(p.x),abs(p.y)),.008)*(1-smoothstep(.126,.518,r));
                float center = feather(diagonal-.171*rise,.011);
                float film = (1-smoothstep(.4,.99,t))*(veil+exp2(-10*r*r)*.175);
                return (_Gilt.rgb*(film+aura+ring*.86) + _Tin.rgb*(light*.93+crosshair*.43+center*.72))*decay;
            }

            // Two rising branches meet at the same clasp as the staff's light.
            half3 Mend(float2 p, float t)
            {
                float r = length(p);
                float a = atan2(p.y,p.x+.000013)/(2*PI);
                float radius = .211+.596*smoothstep(.0,.94,t);
                float halo = r-radius;
                float taper = smoothstep(.033,.375,dash(a-.093*t,6));
                float trail = r-(.142+.52*smoothstep(.118,1,t));
                float arc = feather(halo,.017)*(.56+.379*taper) + .312*feather(trail,.011);
                float mist = exp2(-abs(halo)*8)*.343 + exp2(-abs(trail)*6)*.171;
                float y = p.y+.245-.562*smoothstep(.01,1,t);
                float2 f = abs(float2(p.x,y));
                float bar = min(max(f.x-.037,f.y-.156),max(f.x-.156,f.y-.037));
                float spark = 1-smoothstep(.003,.027,bar);
                float shine = exp2(-abs(bar)*11);
                float gate = smoothstep(0,.119,t)*(1-smoothstep(.482,1,t));
                return (float3(.047,1,.876)*(arc+mist+shine*.51)+float3(.811,1.59,1.22)*spark)*gate;
            }
            half3 Frag(Varyings i) : SV_Target
            {
                float3 color = _Pulse > .5 ? Mend(i.xy,_Age) : Deflect(i.xy,_Age);
                return color*_Power;
            }
            ENDHLSL
        }
    }
}
