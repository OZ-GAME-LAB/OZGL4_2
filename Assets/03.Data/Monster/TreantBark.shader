Shader "OZGL4/Monsters/Treant Bark"
{
    Properties
    {
        [MainTexture] _BaseMap("Bark grain", 2D) = "white" {}
        [MainColor] _BaseColor("Base", Color) = (1,1,1,1)
        [Normal] _BumpMap("Normal", 2D) = "bump" {}
        _BumpScale("Relief", Range(0,2)) = 1
        _MetallicGlossMap("Original surface", 2D) = "white" {}
        _Smoothness("Wetness", Range(0,1)) = .55
        _Metallic("Metal", Range(0,1)) = 0
        _EmissionMap("Existing fissures", 2D) = "black" {}
        [HDR] _EmissionColor("Resin", Color) = (0,0,0,1)
        [IntRange] _TreeKind("Form", Range(1,8)) = 1
        _Trunk("Trunk tint and grain", Vector) = (1,1,1,.6)
        _Crest("Growth tint and coverage", Vector) = (1,1,1,.5)
        _Tips("New wood tint and grain", Vector) = (1,1,1,.6)
        _Sprout("New growth", Range(0,1)) = 0
        [HideInInspector] _Cambium("Mature bark", Vector) = (0,0,0,0)
        [NoScaleOffset] _PineColour("Tree bark", 2D) = "white" {}
        [NoScaleOffset] [Normal] _PineNormal("Tree bark relief", 2D) = "bump" {}
        [HideInInspector] _Heartwood("Polished arm grain", Range(0,1)) = 0
        [HideInInspector] _WoodLight("Light under bark", Vector) = (0,0,0,0)
        [Toggle(_CANOPY)] _Canopy("Leaves", Float) = 0
        _Breeze("Breeze", Range(0,1)) = 1
        _Fleck("Lichen and resin", Vector) = (1,1,1,0)
        _Flush("Foliage", Range(0,2)) = 1
        [HideInInspector] _Cutoff("Cutoff", Float) = .5
        [HideInInspector] _Cull("Faces", Float) = 2
        [HideInInspector] _Surface("Surface", Float) = 0
        [HideInInspector] _ZWrite("Depth", Float) = 1
        [HideInInspector] _AlphaClip("Clip", Float) = 0
        [HideInInspector] _AlphaToMask("Alpha", Float) = 0
        [HideInInspector] _AddPrecomputedVelocity("Velocity", Float) = 0
        [HideInInspector] _SrcBlend("Src", Float) = 1
        [HideInInspector] _DstBlend("Dst", Float) = 0
        [HideInInspector] _SrcBlendAlpha("AlphaSrc", Float) = 1
        [HideInInspector] _DstBlendAlpha("AlphaDst", Float) = 0
        [HideInInspector] _OcclusionStrength("Occlusion", Float) = 1
        [HideInInspector] _SpecColor("Specular", Color) = (.2,.2,.2,1)
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "UniversalMaterialType"="Lit" }
        Pass
        {
            Name "ForestFloor"
            Tags { "LightMode" = "UniversalForwardOnly" }
            Cull Back
            ZWrite On
            HLSLPROGRAM
            #pragma editor_sync_compilation
            #pragma target 3.5
            #pragma vertex BarkVertex
            #pragma fragment BarkFragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ EVALUATE_SH_MIXED EVALUATE_SH_VERTEX
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #pragma shader_feature_local_fragment _EMISSION
            #pragma shader_feature_local _CANOPY
            #define _NORMALMAP 1
            #define _METALLICSPECGLOSSMAP 1
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ProbeVolumeVariants.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"

            half4 _Trunk, _Crest, _Tips, _Fleck, _WoodLight;
            TEXTURE2D(_PineColour);
            TEXTURE2D(_PineNormal);
            float4 _Cambium;
            half _Flush;
            half _TreeKind, _Sprout, _Breeze, _Heartwood;

            struct BarkVaryings
            {
                Varyings lit;
                half4 zone : TEXCOORD11;
                float3 rest : TEXCOORD12;
            };

            // 원본 나무의 정지 자세 좌표와 부위별 가중치. 팔을 휘둘러도 결이 피부에 붙어 있다.
            BarkVaryings BarkVertex(Attributes v, half4 zone : COLOR, float3 rest : TEXCOORD3)
            {
                BarkVaryings o;
                #ifdef _CANOPY
                // 잎자루는 고정하고 중간맥 끝에만 미세한 흔들림을 남긴다.
                UNITY_SETUP_INSTANCE_ID(v);
                float t = _Time.y;
                float s = sin(t * 2.6 + rest.y) + .34 * sin(t * 5.82 + 1.42 * rest.y);
                float3 bend = float3(.37 * s, .57 * s, .42 * cos(t * 2.89 + rest.y));
                v.positionOS.xyz += mul((float3x3)GetWorldToObjectMatrix(), bend) * (.013 * rest.x * _Breeze);
                // 얇은 잎 뒷면도 하늘빛을 받도록 잎자루를 제외한 면만 부드럽게 올린다.
                float3 leafNormal = TransformObjectToWorldNormal(v.normalOS);
                float wrap = (1 - zone.w) * saturate(.63 - leafNormal.y * .53);
                leafNormal.y = lerp(leafNormal.y, .23 + .46 * abs(leafNormal.y), wrap);
                v.normalOS = TransformWorldToObjectNormal(leafNormal);
                #endif
                o.lit = LitPassVertex(v);
                o.zone = zone;
                o.rest = rest;
                return o;
            }

            void Season(inout SurfaceData s, float3 p, half4 region)
            {
                half3 grain = s.albedo;
                half luma = dot(grain, half3(.29h,.59h,.12h));
                half ridge = smoothstep(.011h, .106h, luma);
                half grooves = 1 - smoothstep(.007h,.038h,luma);
                // 얼굴과 몸통, 다리에는 모두 같은 원목을 쓴다.
                half ankle = (1 - smoothstep(.22h, 1.64h, p.y)) * (1 - region.y);
                half3 live = lerp(luma.xxx, grain, _Trunk.w);
                half3 heart = live * _Trunk.xyz;
                half3 surface = heart * (1 + region.z * .31h) * (1 - .18h * ankle);
                // 등에 덮인 껍질·어깨의 윗면과 주먹 마디의 결만 골라 지의류와 송진의 흔적을 얹는다.
                // 원래 피부에 기록된 위치와 부위 가중치를 쓰므로 팔을 흔들어도 자리가 바뀌지 않는다.
                if (_Fleck.w > .001h && _Sprout < .01h && p.y > 1.25h)
                {
                    half shoulder = smoothstep(3.16h, 3.91h, p.y) * smoothstep(.33h,.93h,abs(p.x));
                    half wrist = smoothstep(1.73h,2.26h,p.y) * (1 - smoothstep(2.64h,3.14h,p.y)) * region.y;
                    half old = smoothstep(3.36h, 4.05h,p.y) * (1 - smoothstep(.04h, .47h, p.z));
                    half part = max(old, shoulder);
                    if (_TreeKind < 1.5h) part = max(shoulder * .53h, wrist * region.a);
                    else if (_TreeKind < 2.5h) part = max(part, wrist * .58h);
                    else if (_TreeKind > 6.5h) part = max(shoulder * .62h, wrist * .76h);
                    half rough = s.normalTS.x * .38h + s.normalTS.y * .44h;
                    half flakes = smoothstep(.39h,.79h,rough + .81h * ridge + .21h * grooves);
                    half mask = saturate(part * (1 - region.z) * _Fleck.w * flakes);
                    surface = lerp(surface, lerp(surface, luma.xxx * _Fleck.rgb, .87h), mask);
                }
                // 껍질 끝과 갈라진 결의 노출부에만 종별 색을 넣는다.
                half lengthwise = p.x + s.normalTS.y * .056h;
                half split = smoothstep(.18h, .84h, lengthwise) * (.53h + .47h * ridge);
                half peeled = smoothstep(.54h, .985h, lengthwise + ridge * .09h) * (1 - .64h * grooves);
                half3 newWood = lerp(heart, live * _Crest.xyz, split * _Crest.w);
                half3 exposed = lerp(luma.xxx, grain, _Tips.w) * _Tips.xyz;
                newWood = lerp(newWood, exposed, peeled * .9h);
                s.albedo = min(half3(.94h,.92h,.87h), lerp(surface, newWood, _Sprout));
                s.smoothness = min(.5h, s.smoothness * (1 + .12h * grooves));
                s.metallic = 0;
                s.emission *= _Sprout;
                // 수호목의 성장한 팔만 마찰로 눌린 갈색 결을 드러낸다. 몸통과 이끼의 색은 유지한다.
                if (_Heartwood > 0)
                {
                    half pressure = _Heartwood * smoothstep(.24h, .74h, p.x);
                    half ring = smoothstep(.34h, .81h, ridge + .21h * s.normalTS.x);
                    half3 hardwood = lerp(heart, luma.xxx, .19h) * half3(.48h,.422h,.393h);
                    hardwood *= .867h + .256h * ring + .066h * s.normalTS.y;
                    s.albedo = lerp(s.albedo, hardwood, pressure);
                    s.smoothness = lerp(s.smoothness, .428h + .219h * ring - .108h * grooves, pressure);
                    s.metallic = .086h * pressure * ring;
                    s.normalTS = normalize(lerp(s.normalTS, half3(0,0,1), .172h * ring * pressure));
                }
                // 새로 자란 결의 안쪽만 밝힌다. w는 손목에서 끝으로 이동하는 빛의 위치다.
                if (_Sprout > .01h && _WoodLight.w > 0)
                {
                    half grainLine = grooves + .33h * abs(s.normalTS.y) - .09h * ridge;
                    half cut = smoothstep(.573h, .969h, grainLine);
                    half t = saturate(p.x);
                    half midrib = 1 - smoothstep(.057h, .231h, abs(p.y - .275h + .14h * s.normalTS.x));
                    half growth = p.z > .0001h ? p.z : t;
                    half wave = 1 - smoothstep(.046h, .344h, abs(_WoodLight.w - growth));
                    half edge = smoothstep(.16h, .739h, t);
                    half seams = cut * (.182h + .876h * midrib) + midrib * midrib * (.049h + .331h * grooves);
                    half energy = (seams + wave * .052h + .009h * ridge) * edge * (.633h + .843h * wave);
                    s.emission += energy * _WoodLight.rgb;
                }
                // 정지 자세에서 고른 마디에만 흔적을 낸다. 흙과 수분이 고인 틈은 원래 나뭇결과 노멀을 따른다.
                if (_Sprout < .01h)
                {
                    half broken = .147h + .235h * s.normalTS.x + .179h * s.normalTS.y + .078h * ridge;
                    half damage = region.r;
                    bool damp = abs(_TreeKind - 5) < .1h || _TreeKind > 7.5h;
                    bool stout = abs(_TreeKind - 2) < .1h || abs(_TreeKind - 6) < .1h;
                    bool burnt = abs(_TreeKind - 7) < .1h;
                    // 어깨의 두 불길 아래에서 갈라진 단면을 따라 탄 자국을 연결한다.
                    if (_TreeKind < 1.5h && p.x < -.718 && p.y > 2.944)
                    {
                        float3 a = p - float3(-1.11209,3.74146,-.32006);
                        float3 veinPath = float3(-.20169,-.32581,.16801);
                        float u = saturate(dot(a, veinPath) / dot(veinPath, veinPath));
                        half d = length(a - veinPath * u) + .063h * s.normalTS.x + .037h * s.normalTS.y;
                        half mark = 1 - smoothstep(.083h,.274h,d);
                        half heat = 1 - smoothstep(.034h,.164h,d);
                        s.albedo *= 1 - .594h * mark;
                        s.emission += heat * (.024h + .523h * grooves * grooves) * half3(1,.231h,.016h);
                    }
                    if (damp && p.y < 1.62 && p.x < -.12 && damage > .042h)
                    {
                        half age = _TreeKind > 7.5h ? 1.11h : .86h;
                        half edge = damage * age + broken;
                        half fissure = smoothstep(.47h,.773h, edge + .172h * grooves);
                        half3 decayed = heart * half3(.285h,.279h,.225h) * (.556h + .57h * ridge);
                        half3 fibre = luma.xxx * half3(2.59h,1.909h,1.077h);
                        half peeledRim = smoothstep(.31h,.491h,edge) * (1 - smoothstep(.496h,.657h,edge)) * ridge;
                        s.albedo = lerp(s.albedo, fibre, peeledRim * .771h);
                        s.albedo = lerp(s.albedo, decayed, fissure);
                        s.smoothness = lerp(s.smoothness, .236h, fissure * .617h);
                    }
                    if ((damp || stout) && p.y < 1.443 && p.x > .153 && damage > .05h)
                    {
                        half lichen = smoothstep(.479h, .856h, damage + broken - .133h * ridge);
                        half3 fuzz = luma.xxx * half3(1.07h,1.346h,.482h);
                        s.albedo = lerp(s.albedo, fuzz, lichen * (stout ? .814h : .566h));
                        s.smoothness *= 1 - lichen * .564h;
                    }
                    if (burnt && region.y > .1h && p.x < -.85 && p.y < 2.83 && damage > .07h)
                    {
                        half fuel = smoothstep(.431h, .881h, damage + broken);
                        s.albedo = lerp(s.albedo, luma.xxx * half3(.332h,.258h,.234h), fuel * .93h);
                        half seam = 1 - smoothstep(.013h,.058h,luma);
                        half hot = smoothstep(.738h, .965h, damage + .492h * broken);
                        half warmth = .86h + _Breeze * (.087h * sin(_Time.y * 3.16 + p.x * 9) + .065h * sin(_Time.y * 5.88));
                        s.emission += hot * warmth * (.038h + seam * seam * seam * seam * 1.32h) * half3(1,.182h,.014h);
                    }
                }
            }

            // 꽃등목만 쓴다. 원목의 정지 자세와 성장형에 구운 가지 좌표를 따라 나무껍질을 이어 준다.
            // 화면이나 현재 월드 좌표를 쓰면 팔을 쳐들거나 나뭇가지를 흔들 때 결이 미끄러진다.
            void HardenBark(inout SurfaceData s, inout InputData lighting, float3 rest, half4 region)
            {
                bool limb = _Sprout > .5h;
                half arm = region.g;
                float3 p = limb ? float3((region.r - .5) * 6.4, region.g * 6, (region.b - .5) * 6.4) : rest;
                half h = limb ? region.a : lerp(saturate(p.y * .155), saturate(.487 + (3.72 - p.y) * .142), arm);
                half wood = limb ? 1 : 1 - smoothstep(.046h,.52h,region.b);
                half across = 1 - smoothstep(-.126h,.159h,h - _Cambium.y);
                half front = _Cambium.x * wood;
                // 줄기의 양옆과 앞면에서 두 결을 겹친다. 가느다란 잔가지 끝까지 같은 껍질이 붙는다.
                if (!limb)
                {
                    p.y = lerp(p.y, 6.82 - p.y, arm);
                    p.x *= 1 - .194 * arm;
                }
                p.x += .063 * sin(2.781 * p.y + 2.16 * p.z) + .012 * sin(5.94 * p.y);
                p.z += .037 * sin(3.672 * p.y - 1.73 * p.x);
                float2 lateral = float2(.86 * p.x + .51 * p.z, -.51 * p.x + .86 * p.z);
                float3 axis = float3(lateral.x, p.y * .475, lateral.y);
                float3 dx = ddx(axis), dy = ddy(axis);
                float3 normal = cross(dx, dy);
                float k = normal.x * normal.x / max(.00000000001, dot(normal.xz,normal.xz));
                half turn = smoothstep(.13h,.89h,k);
                float2 face = axis.xy * _Cambium.w + float2(.247,.198);
                float2 side = axis.zy * _Cambium.w + float2(.673,.198);
                half3 oak = lerp(SAMPLE_TEXTURE2D(_PineColour,sampler_LinearRepeat,face).rgb,
                    SAMPLE_TEXTURE2D(_PineColour,sampler_LinearRepeat,side).rgb,turn);
                half3 left = UnpackNormal(SAMPLE_TEXTURE2D(_PineNormal,sampler_LinearRepeat,face));
                half3 right = UnpackNormal(SAMPLE_TEXTURE2D(_PineNormal,sampler_LinearRepeat,side));
                half tone = dot(oak,half3(.33h,.59h,.08h));
                half crack = 1 - smoothstep(.033h,.139h,tone);
                half edge = smoothstep(.095h,.347h,tone);
                half vein = 1 - smoothstep(.004h,.041h,abs(tone-.068h));
                half3 timber = lerp(tone.xxx,oak,.594h) * half3(.782h,.637h,.493h);
                half old = dot(s.albedo,half3(.29h,.59h,.12h));
                half ridge = smoothstep(.02h,.202h,old);
                timber *= (.757h + .364h * ridge) * (.888h + .182h * edge);
                half lichen = saturate(crack * .61h + edge * .78h - .083h) * smoothstep(.461h,.834h,h);
                timber = lerp(timber, timber * half3(.789h,1.427h,.758h), lichen);
                half amount = front * (.838h - (limb ? .032h : 0));
                amount *= .878h + .122h * smoothstep(.026h,.42h,h);
                s.albedo = lerp(s.albedo,timber,amount);
                s.smoothness = lerp(s.smoothness,.198h + .106h * ridge + .06h * crack,front);
                s.occlusion *= 1 - (.229h * crack + .075h) * front;
                // 원본 노멀은 유지하고 세로로 갈라진 결의 요철을 화면 방향에 맞게 보탠다.
                float3 px = ddx(lighting.positionWS);
                float3 py = ddy(lighting.positionWS);
                float3 n = lighting.normalWS;
                float3 u = cross(py,n);
                float3 v = cross(n,px);
                float3 tx = u * dx.x + v * dy.x;
                float3 tz = u * dx.z + v * dy.z;
                float3 ty = u * dx.y + v * dy.y;
                float3 tilt = lerp(left.x * tx,right.x * tz,turn) + lerp(left.y,right.y,turn) * ty;
                float gain = rsqrt(max(.000000000001, max(lerp(dot(tx,tx),dot(tz,tz),turn),dot(ty,ty))));
                lighting.normalWS = SafeNormalize(n + tilt * (.728 * front * gain));
                // 수액은 발밑부터 갈래를 따라 한 차례 오른다. 끝에 닿으면 꽃 주변의 가는 틈만 남긴다.
                half streak = 1 - smoothstep(.029h,.192h,abs(h - _Cambium.y));
                half active = saturate(_Cambium.z);
                half glow = vein * (.252h + .748h * crack) + .147h * crack;
                half sapPath = 1 - smoothstep(.007h,.043h,abs(oak.g - .074h));
                half resin = (sapPath * .52h + .48h * glow) * (1 - .28h * edge);
                s.emission *= 1 - front * .562h;
                s.emission += half3(.831h,1,.211h) * wood * active * resin *
                    (streak * (.516h + .474h * across) + front * smoothstep(.619h,.887h,h) * .227h);
            }

            void BarkFragment(BarkVaryings v, out half4 result : SV_Target0
                            #ifdef _WRITE_RENDERING_LAYERS
                            , out uint layers : SV_Target1
                            #endif
                            )
            {
                UNITY_SETUP_INSTANCE_ID(v.lit);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(v.lit);
                SurfaceData s;
                InitializeStandardLitSurfaceData(v.lit.uv, s);
                #ifdef _CANOPY
                half twig = v.zone.w;
                // 맵의 단풍나무·사시나무·자작나무·관목과 같은 잎 재질이 바탕이다.
                // 잎맥과 끝의 작은 색차만 남긴다. 그늘과 역광은 장면 조명을 따른다.
                half3 energy = half3(.26h,.64h,.10h);
                half value = dot(s.albedo, energy);
                // 잎과 꽃은 정점색을 따르고 명암과 잎맥에는 전장의 식생 텍스처를 쓴다.
                half wash = saturate(value * 3.34h);
                half pattern = .246h + 1.014h * wash + .30h * value;
                half3 blade = v.zone.rgb * pattern * (.87h + .238h * min(1, v.rest.z));
                half preserve = v.zone.r > .76h ? .134h : v.zone.g > v.zone.r ? .322h : .209h;
                half3 aged = lerp(blade, s.albedo, preserve);
                half3 stem = lerp(value.xxx, s.albedo, .23h) * v.zone.rgb * 1.54h;
                s.albedo = lerp(min(aged * _Flush, half3(.84h, .83h, .665h)), stem, twig);
                s.emission = 0;
                // 꽃잎의 밑동과 꽃술만 반딧불처럼 밝아진다. 잎과 나뭇가지는 그대로 둔다.
                if (_WoodLight.w > 0 && v.rest.z > 1.5)
                {
                    half bloom = saturate(v.rest.z - 1.6);
                    half light = .588h + .53h * (1 - smoothstep(.076h,.354h,abs(_WoodLight.w - bloom)));
                    s.emission += _WoodLight.rgb * light * bloom * (.433h + .523h * value);
                }
                s.metallic = 0;
                s.normalTS = half3(0,0,1);
                #else
                Season(s, v.rest, v.zone);
                #endif
                InputData lighting;
                InitializeInputData(v.lit, s.normalTS, lighting);
                #ifndef _CANOPY
                UNITY_BRANCH if (_Cambium.x > .001 && abs(_TreeKind - 4) < .1)
                    HardenBark(s, lighting, v.rest, v.zone);
                #endif
                InitializeBakedGIData(v.lit, lighting);
                half4 c = UniversalFragmentPBR(lighting, s);
                c.rgb = MixFog(c.rgb, lighting.fogCoord);
                result = half4(c.rgb,1);
                #ifdef _WRITE_RENDERING_LAYERS
                layers = EncodeMeshRenderingLayer();
                #endif
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
        UsePass "Universal Render Pipeline/Lit/MotionVectors"
    }
}
