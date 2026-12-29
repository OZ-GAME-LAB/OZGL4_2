Shader "GameLab/Boss/Reliquary"
{
    Properties
    {
        _BaseColor ("Pigment", Color) = (1,1,1,1)
        _Radiance ("Inner light", Range(0,2)) = .15
        _Profile ("0 petal, 1 wood, 2 gold, 3 stone, 4 crystal", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" "RenderType"="Opaque" }
        Pass
        {
            Name "Engraved"
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Off
            ZWrite On
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float _Radiance;
                float _Profile;
            CBUFFER_END
            struct Input { float3 p : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; };
            struct Surface
            {
                float4 clip : SV_POSITION;
                float3 pos : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float3 local : TEXCOORD2;
                float2 uv : TEXCOORD3;
            };
            Surface Vert(Input i)
            {
                Surface o;
                o.local = i.p;
                o.pos = TransformObjectToWorld(i.p);
                o.clip = TransformWorldToHClip(o.pos);
                o.normal = TransformObjectToWorldNormal(i.n);
                o.uv = i.uv;
                return o;
            }
            float Hash(float2 p)
            {
                float3 q = frac(p.xyx * float3(.1271,.1083,.1579));
                q += dot(q, q.yzx + 29.12);
                return frac((q.x + q.y) * q.z);
            }
            float Grain(float2 p)
            {
                float2 d = floor(p), v = frac(p);
                v = v*v*(3-2*v);
                return lerp(lerp(Hash(d),Hash(d+float2(1,0)),v.x),
                            lerp(Hash(d+float2(0,1)),Hash(d+1),v.x),v.y);
            }
            half4 Frag(Surface i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                float3 view = SafeNormalize(GetWorldSpaceViewDir(i.pos));
                float3 N = SafeNormalize(i.normal) * IS_FRONT_VFACE(face, 1, -1);
                float3 L = normalize(float3(-.24,.83,.23) + .46*view + GetMainLight().direction * .36);
                float3 H = SafeNormalize(L + view);
                float3 p = i.local;
                float2 uv = i.uv;
                float gain = saturate(.53 + .47 * dot(N,L));
                float rim = pow(1 - saturate(dot(N,view)), 2.9);
                float edge = smoothstep(.18,.97,rim);
                float3 tint = max(.002, _BaseColor.rgb);
                float3 gleam = lerp(float3(.97,.87,.65), tint, .37);
                float2 d = p.xy + p.z * float2(.74,.28);
                float g = Grain(d*11 + .2) * .67 + .33*Grain(d*28);
                float fine = Grain(d*39.4);
                float gloss = 23;
                float relief = .72 + .39*g;
                float filament = 0;
                float fresnel = .24;
                if (_Profile < .5)
                {
                    float v = pow(abs(sin(uv.x*31.416+ .72*uv.y)),7);
                    float fold = smoothstep(.12,.94,uv.y);
                    tint *= lerp(float3(.66,.34,.19), float3(1.16,1.03,1), fold);
                    relief += .22*v;
                    gloss = 12;
                    filament = (.1+.24*v+.15*rim) * fold;
                }
                else if (_Profile < 1.5)
                {
                    float radial = length(p.xz);
                    float v = lerp(uv.x * 23, radial * 9, smoothstep(.28,.55,abs(N.y))) + 1.56*g;
                    float ring = sin(6.283*v);
                    relief *= .74 + .28*ring + .36*fine;
                    filament = smoothstep(.91,.99,ring)*.32;
                    gloss = 15;
                }
                else if (_Profile < 2.5)
                {
                    gloss = 49;
                    relief = .81 + .53*fine;
                    gleam = float3(1.42,.98,.43);
                    fresnel = .51;
                }
                else if (_Profile < 3.5)
                {
                    float seam = abs(Grain(d*4.17 + .24*g) - .49);
                    relief = .43 + .8 * smoothstep(.01,.31,seam) + .15*fine;
                    float crystals = smoothstep(.77,.95,fine) * smoothstep(.48,.81,g);
                    filament = (1 - smoothstep(.001,.031, seam)) * .77 + crystals * 1.43;
                    tint += float3(.028,.009,.044)*smoothstep(.13,.53,g);
                    gloss = 41;
                    fresnel = .57;
                    gleam = lerp(float3(.56,.73,1), tint, .45);
                }
                else
                {
                    gloss = 27;
                    relief = .87 + .48*g;
                    fresnel = .58;
                    filament = .4 * pow(max(0,1-rim),2);
                }
                float shine = pow(saturate(dot(N,H)),gloss);
                float3 indirect = float3(.13,.095,.09) + .27*saturate(SampleSH(N));
                float3 body = tint * (indirect + gain * .77) * relief;
                float3 light = gleam * (shine * .59 + rim * fresnel * (.22 + .9*gain));
                light += tint * (_Radiance * (.39+.51*gain+.25*g) + filament + edge*.23);
                return half4(body + light,1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
    }
}
