Shader "OZGL4/Knights/Bern/Oathsteel"
{
    Properties
    {
        [MainTexture] _BaseMap("Steel", 2D) = "white" {}
        [MainColor] _BaseColor("Tint", Color) = (1,1,1,1)
        [Normal] _BumpMap("Normal", 2D) = "bump" {}
        _Metal("Metal, occlusion, height, roughness", 2D) = "white" {}
        _Jewel("Crystal", 2D) = "black" {}
        [HDR] _Oath("Oath", Color) = (.026,.58,1.9,1)
        _Specter("Spirit", Range(0,1)) = 0
        _Heat("Flare", Range(0,1)) = 0
        _Manifest("Reveal", Range(0,1)) = 1
        _Pattern("Steel pack", Float) = 1
        [HideInInspector] _Cutoff("Clip", Float) = 0
        [HideInInspector] _Cull("Faces", Float) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
            TEXTURE2D(_Metal); SAMPLER(sampler_Metal);
            TEXTURE2D(_Jewel); SAMPLER(sampler_Jewel);
            CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor, _Oath;
            half _Specter, _Heat, _Manifest, _Pattern, _Cutoff, _Cull;
            CBUFFER_END

        float Tide(float q,half iron)
        {
            return .5+.5*sin(q-_Time.y*2.5+2.5*iron);
        }

        // The same cut line is used by all passes. An intact depth proxy would darken empty air.
        half Boundary(float q,float flow,half iron)
        {
            if(_Manifest>=.999) return 0;
            float gate=_Manifest*1.34-.17-frac(.5+q*.05)*.68-.16*flow-.11*iron;
            clip(gate);
            return 1-smoothstep(.015,.16,gate);
        }

        struct Outline
        {
            float4 pos:SV_POSITION;
            float3 loc:TEXCOORD0;
            float2 uv:TEXCOORD1;
            half3 n:TEXCOORD2;
        };

        Outline Skin(float3 p:POSITION, float3 n:NORMAL, float2 uv:TEXCOORD0)
        {
            Outline o;
            o.pos=TransformObjectToHClip(p);
            o.loc=p;
            o.uv=TRANSFORM_TEX(uv,_BaseMap);
            o.n=TransformObjectToWorldNormal(n);
            return o;
        }

        half4 Mask(Outline i):SV_Target
        {
            if(_Manifest<.999)
            {
                half b=SAMPLE_TEXTURE2D(_Metal,sampler_Metal,i.uv).b;
                float q=dot(i.loc,float3(6.2,2.1,4.1));
                Boundary(q,Tide(q,b),b);
            }
            return i.pos.zzzz;
        }
        ENDHLSL

        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Back ZWrite On
            HLSLPROGRAM
            #pragma target 4.5
            #pragma editor_sync_compilation
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS:POSITION;
                float3 normalOS:NORMAL;
                float4 tangentOS:TANGENT;
                float2 uv:TEXCOORD0;
            };
            struct Points
            {
                float4 positionCS:SV_POSITION;
                float3 positionWS:TEXCOORD0;
                half3 normal:TEXCOORD1;
                half4 tangent:TEXCOORD2;
                float2 uv:TEXCOORD3;
                float3 positionOS:TEXCOORD4;
                half4 lights:TEXCOORD5;
            };
            Points Vert(Attributes a)
            {
                Points o;
                VertexPositionInputs p = GetVertexPositionInputs(a.positionOS.xyz);
                VertexNormalInputs n = GetVertexNormalInputs(a.normalOS, a.tangentOS);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normal = n.normalWS;
                o.tangent = half4(n.tangentWS,a.tangentOS.w*GetOddNegativeScale());
                o.uv = TRANSFORM_TEX(a.uv,_BaseMap);
                o.positionOS = a.positionOS.xyz;
                o.lights = half4(VertexLighting(o.positionWS,n.normalWS),ComputeFogFactor(o.positionCS.z));
                return o;
            }

            half BumpSteel(float y,float noise,float t)
            {
                float phase=frac(.137*y + noise*.049-t*.368);
                return 1-smoothstep(.004,.071,abs(phase-.49));
            }

            half4 Frag(Points i):SV_Target
            {
                half3 pigment = SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb * _BaseColor.rgb;
                half3 normal = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,i.uv));
                half4 mask = SAMPLE_TEXTURE2D(_Metal,sampler_Metal,i.uv);
                half3 rune = SAMPLE_TEXTURE2D(_Jewel,sampler_Jewel,i.uv).rgb;
                half3 n = normalize(i.normal);
                half3 t = normalize(i.tangent.xyz);
                half3 b = cross(n,t)*i.tangent.w;
                half3 surface = normalize(normal.x*t+normal.y*b+normal.z*n);
                float3 eye = GetWorldSpaceNormalizeViewDir(i.positionWS);
                half rim = Pow4(1-saturate(dot(surface,eye)));
                half gloss = lerp(mask.a,1-mask.a,_Pattern);
                half occlusion = lerp(1,mask.g,_Pattern);
                half metal = mask.r;
                half gem = saturate(max(rune.r,max(rune.g,rune.b)));
                half dye = saturate((pigment.r-max(pigment.g,pigment.b))*6.2);
                half3 blued = half3(.042,.186,.45)*(.33+Luminance(pigment)*2.18);
                pigment=lerp(pigment,blued,dye*.969);
                half cold = saturate(.6*metal + .1*gloss + .12);
                float q = dot(i.positionOS,float3(6.2,2.1,4.1));
                float flow = Tide(q,mask.b);
                half trace = saturate(rim * (.28 + .72*flow) + gem*.28);
                half bevel = pow(saturate(dot(reflect(-eye,surface),normalize(float3(.6,.9,-.4)))),12);
                half tide = Pow4(saturate(.45+.55*sin(i.positionWS.y*6.0-_Time.y*3.9 + i.positionOS.x*2.0)));
                half edge = Boundary(q,flow,mask.b);

                InputData inputData=(InputData)0;
                inputData.positionWS=i.positionWS;
                inputData.positionCS=i.positionCS;
                inputData.normalWS=surface;
                inputData.viewDirectionWS=eye;
                inputData.shadowCoord=TransformWorldToShadowCoord(i.positionWS);
                inputData.fogCoord=i.lights.w;
                inputData.vertexLighting=i.lights.xyz;
                inputData.bakedGI=SampleSH(surface);
                inputData.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.positionCS);
                inputData.shadowMask=half4(1,1,1,1);
                SurfaceData data=(SurfaceData)0;
                data.albedo=lerp(pigment,half3(.07,.33,.66)*(.52+Luminance(pigment)),_Specter*.49);
                data.alpha=1;
                data.metallic=saturate(.17+.72*metal);
                data.smoothness=saturate(.21+.65*gloss);
                data.normalTS=normal;
                data.occlusion=lerp(.26,1,occlusion);
                data.emission = pigment*(.17+.21*cold) + half3(.32,.55,.86)*bevel*(.31+.67*cold);
                half3 oath = _Oath.rgb * (1.4 / max(1,_Oath.b));
                half sharp = 1-_Pattern;
                half gleam = BumpSteel(i.positionWS.y,flow,_Time.y);
                half sparks = cold*trace*(.42+_Heat*1.33) + gem*(.179+.316*flow);
                sparks += _Specter*(.127+trace*.375+rim*.42+tide*(.084+.16*cold));
                sparks += sharp*(.126+.21*flow+.16*rim) + edge*2.74 + _Heat*(.088+.157*flow);
                data.emission += oath * sparks;
                data.emission += half3(.46,.81,1.01)*(gleam*(.12+.18*cold+.5*sharp)+sharp*.13+_Heat*edge);
                data.emission += half3(.006,.054,.127)*dye*flow;
                half4 color = UniversalFragmentPBR(inputData,data);
                color.rgb=MixFog(color.rgb,inputData.fogCoord);
                return color;
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags {"LightMode"="DepthOnly"}
            ZWrite On ColorMask R Cull Back
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Skin
            #pragma fragment Mask
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags {"LightMode"="DepthNormalsOnly"}
            ZWrite On Cull Back
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Skin
            #pragma fragment Normals
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            void Normals(Outline i, out half4 normal:SV_Target0
            #if defined(_WRITE_RENDERING_LAYERS)
                ,out uint layers:SV_Target1
            #endif
            )
            {
                Mask(i);
                float3 n=normalize(i.n);
                #if defined(_GBUFFER_NORMALS_OCT)
                    normal=half4(PackFloat2To888(saturate(PackNormalOctQuadEncode(n)*.5+.5)),0);
                #else
                    normal=half4(n,0);
                #endif
                #if defined(_WRITE_RENDERING_LAYERS)
                    layers=EncodeMeshRenderingLayer();
                #endif
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags {"LightMode"="ShadowCaster"}
            ZWrite On ColorMask 0 Cull Back
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Shade
            #pragma fragment Mask
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightPosition, _LightDirection;
            Outline Shade(float3 p:POSITION,float3 n:NORMAL,float2 uv:TEXCOORD0)
            {
                Outline o=Skin(p,n,uv);
                float3 ws=TransformObjectToWorld(p);
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                    float3 ray=normalize(_LightPosition-ws);
                #else
                    float3 ray=_LightDirection;
                #endif
                o.pos=ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(ws,o.n,ray)));
                return o;
            }
            ENDHLSL
        }
    }
}
