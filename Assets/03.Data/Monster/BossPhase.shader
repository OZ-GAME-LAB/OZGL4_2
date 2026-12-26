Shader "OZGL4/Monsters/Boss Phase"
{
    Properties
    {
        // Specular vs Metallic workflow
        _WorkflowMode("WorkflowMode", Float) = 1.0

        [MainTexture] _BaseMap("Albedo", 2D) = "white" {}
        [MainColor] _BaseColor("Color", Color) = (1,1,1,1)

        _Cutoff("Alpha Cutoff", Range(0.0, 1.0)) = 0.5

        _Smoothness("Smoothness", Range(0.0, 1.0)) = 0.5
        _SmoothnessTextureChannel("Smoothness texture channel", Float) = 0

        _Metallic("Metallic", Range(0.0, 1.0)) = 0.0
        _MetallicGlossMap("Metallic", 2D) = "white" {}

        _SpecColor("Specular", Color) = (0.2, 0.2, 0.2)
        _SpecGlossMap("Specular", 2D) = "white" {}

        [ToggleOff] _SpecularHighlights("Specular Highlights", Float) = 1.0
        [ToggleOff] _EnvironmentReflections("Environment Reflections", Float) = 1.0

        _BumpScale("Scale", Float) = 1.0
        _BumpMap("Normal Map", 2D) = "bump" {}

        _Parallax("Scale", Range(0.005, 0.08)) = 0.005
        _ParallaxMap("Height Map", 2D) = "black" {}

        _OcclusionStrength("Strength", Range(0.0, 1.0)) = 1.0
        _OcclusionMap("Occlusion", 2D) = "white" {}

        [HDR] _EmissionColor("Color", Color) = (0,0,0)
        _EmissionMap("Emission", 2D) = "white" {}

        _DetailMask("Detail Mask", 2D) = "white" {}
        _DetailAlbedoMapScale("Scale", Range(0.0, 2.0)) = 1.0
        _DetailAlbedoMap("Detail Albedo x2", 2D) = "linearGrey" {}
        _DetailNormalMapScale("Scale", Range(0.0, 2.0)) = 1.0
        [Normal] _DetailNormalMap("Normal Map", 2D) = "bump" {}

        // SRP batching compatibility for Clear Coat (Not used in Lit)
        [HideInInspector] _ClearCoatMask("_ClearCoatMask", Float) = 0.0
        [HideInInspector] _ClearCoatSmoothness("_ClearCoatSmoothness", Float) = 0.0

        // Blending state
        _Surface("__surface", Float) = 0.0
        _Blend("__blend", Float) = 0.0
        _Cull("__cull", Float) = 2.0
        [ToggleUI] _AlphaClip("__clip", Float) = 0.0
        [HideInInspector] _SrcBlend("__src", Float) = 1.0
        [HideInInspector] _DstBlend("__dst", Float) = 0.0
        [HideInInspector] _SrcBlendAlpha("__srcA", Float) = 1.0
        [HideInInspector] _DstBlendAlpha("__dstA", Float) = 0.0
        [HideInInspector] _ZWrite("__zw", Float) = 1.0
        [HideInInspector] _BlendModePreserveSpecular("_BlendModePreserveSpecular", Float) = 1.0
        [HideInInspector] _AlphaToMask("__alphaToMask", Float) = 0.0
        [HideInInspector] _AddPrecomputedVelocity("_AddPrecomputedVelocity", Float) = 0.0
        [HideInInspector] _XRMotionVectorsPass("_XRMotionVectorsPass", Float) = 1.0

        [ToggleUI] _ReceiveShadows("Receive Shadows", Float) = 1.0
        // Editmode props
        _QueueOffset("Queue offset", Float) = 0.0

        // ObsoleteProperties
        [HideInInspector] _MainTex("BaseMap", 2D) = "white" {}
        [HideInInspector] _Color("Base Color", Color) = (1, 1, 1, 1)
        [HideInInspector] _GlossMapScale("Smoothness", Float) = 0.0
        [HideInInspector] _Glossiness("Smoothness", Float) = 0.0
        [HideInInspector] _GlossyReflections("EnvironmentReflections", Float) = 0.0

        [HideInInspector][NoScaleOffset]unity_Lightmaps("unity_Lightmaps", 2DArray) = "" {}
        [HideInInspector][NoScaleOffset]unity_LightmapsInd("unity_LightmapsInd", 2DArray) = "" {}
        [HideInInspector][NoScaleOffset]unity_ShadowMasks("unity_ShadowMasks", 2DArray) = "" {}
    }

    SubShader
    {
        // Universal Pipeline tag is required. If Universal render pipeline is not set in the graphics settings
        // this Subshader will fail. One can add a subshader below or fallback to Standard built-in to make this
        // material work with both Universal Render Pipeline and Builtin Unity Pipeline
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "UniversalMaterialType" = "Lit"
            "IgnoreProjector" = "True"
        }
        LOD 300

        // ------------------------------------------------------------------
        //  Forward pass. Shades all light in a single pass. GI + emission + Fog
        Pass
        {
            // Lightmode matches the ShaderPassName set in UniversalRenderPipeline.cs. SRPDefaultUnlit and passes with
            // no LightMode tag are also rendered by Universal Render Pipeline
            Name "ForwardLit"
            Tags
            {
                "LightMode" = "UniversalForwardOnly"
            }

            // -------------------------------------
            // Render State Commands
            Blend[_SrcBlend][_DstBlend], [_SrcBlendAlpha][_DstBlendAlpha]
            ZWrite[_ZWrite]
            Cull[_Cull]
            AlphaToMask[_AlphaToMask]

            HLSLPROGRAM
            #pragma target 2.0

            // -------------------------------------
            // Shader Stages
            #pragma vertex LitPassVertex
            #pragma fragment LitPassFragment
            #pragma multi_compile_local_fragment _ CHA_GROWTH_PLATE

            // -------------------------------------
            // Material Keywords
            #pragma shader_feature_local _NORMALMAP
            #pragma shader_feature_local _PARALLAXMAP
            #pragma shader_feature_local _RECEIVE_SHADOWS_OFF
            #pragma shader_feature_local _ _DETAIL_MULX2 _DETAIL_SCALED
            #pragma shader_feature_local_fragment _SURFACE_TYPE_TRANSPARENT
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma shader_feature_local_fragment _ _ALPHAPREMULTIPLY_ON _ALPHAMODULATE_ON
            #pragma shader_feature_local_fragment _EMISSION
            #pragma shader_feature_local_fragment _METALLICSPECGLOSSMAP
            #pragma shader_feature_local_fragment _SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A
            #pragma shader_feature_local_fragment _OCCLUSIONMAP
            #pragma shader_feature_local_fragment _SPECULARHIGHLIGHTS_OFF
            #pragma shader_feature_local_fragment _ENVIRONMENTREFLECTIONS_OFF
            #pragma shader_feature_local_fragment _SPECULAR_SETUP

            // -------------------------------------
            // Universal Pipeline keywords
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ EVALUATE_SH_MIXED EVALUATE_SH_VERTEX
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _SCREEN_SPACE_IRRADIANCE
            #pragma multi_compile_fragment _ _DBUFFER_MRT1 _DBUFFER_MRT2 _DBUFFER_MRT3
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.core/ShaderLibrary/FoveatedRenderingKeywords.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"


            // -------------------------------------
            // Unity defined keywords
            #pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
            #pragma multi_compile _ SHADOWS_SHADOWMASK
            #pragma multi_compile _ DIRLIGHTMAP_COMBINED
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile_fragment _ LIGHTMAP_BICUBIC_SAMPLING
            #pragma multi_compile_fragment _ REFLECTION_PROBE_ROTATION
            #pragma multi_compile _ DYNAMICLIGHTMAP_ON
            #pragma multi_compile _ USE_LEGACY_LIGHTMAPS
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_fragment _ DEBUG_DISPLAY
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ProbeVolumeVariants.hlsl"

            //--------------------------------------
            // GPU Instancing
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"

            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #ifndef UNIVERSAL_FORWARD_LIT_PASS_INCLUDED
#define UNIVERSAL_FORWARD_LIT_PASS_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

#if defined(LOD_FADE_CROSSFADE)
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"
#endif

#if defined(_PARALLAXMAP)
#define REQUIRES_TANGENT_SPACE_VIEW_DIR_INTERPOLATOR
#endif

#if (defined(_NORMALMAP) || (defined(_PARALLAXMAP) && !defined(REQUIRES_TANGENT_SPACE_VIEW_DIR_INTERPOLATOR))) || defined(_DETAIL)
#define REQUIRES_WORLD_SPACE_TANGENT_INTERPOLATOR
#endif

// keep this file in sync with LitGBufferPass.hlsl


// Baked in Blender. Temperature follows the underlying bone weights and bind position.
float3 _CHACore,_CHALight; float4 _RidgeColor;
float4 _CHAPhase,_CHAGain;
float4x4 _CHAHead;
float HeatFalloff(float x){return exp2(-1.43*x*x);}
void BossEmission(inout SurfaceData skin, float3 pos,float2 uv, float4 anatomy,float3 rest)
{
  #if defined(CHA_GROWTH_PLATE)
  {
   float h=anatomy.x,side=saturate(anatomy.z),edge=smoothstep(.79,.999,anatomy.y),slot=anatomy.w*15;
   float age=_RidgeColor.x,flash=_RidgeColor.y;
   float ledge=pow(saturate(.5+.5*sin(h*46+5*side+slot*.71)),7);
   float grooves=.055*sin(uv.x*97+uv.y*51)+.043*sin(uv.x*38+uv.y*108)+ledge*.14;
   float facet=saturate(.067+.49*smoothstep(.27,.94,side)+.31*edge+.32*h+grooves);
   float ridge=pow(side,8)*h;
   float melt=(1-smoothstep(.29,.86,h))*(1-edge*.29)*(.96+.33*grooves);
   float3 body=float3(.015,.012,.019),tip=float3(.089,.085,.087),trim=float3(.058,.034,.021),hot=float3(.51,.039,.006);
   {
     float bone=slot<1?1:smoothstep(.21,.92,h);
     body=lerp(body,float3(.098,.071,.052),.8*bone);
     tip=lerp(tip,float3(.58,.46,.29),bone);
     trim=float3(.154,.106,.073);melt*=.6;
     if(slot<.5){
       // Bone emerges from dark, overlapping temple scales. Long striae follow the keratin.
       float stripe=anatomy.y+.13*side+.096*h;
       float ridges=sin(stripe*26+1.52*sin(h*4+side*3))+0.33*sin(51*stripe-3*h);
       float foot=smoothstep(.125,.435,h+.018*ridges+.029*side);
       float tipFade=smoothstep(.42,.96,h);
       float3 keratin=lerp(float3(.329,.249,.166),float3(.525,.475,.389),tipFade);
       body=lerp(float3(.016,.013,.020),float3(.066,.047,.037),foot);
       tip=lerp(float3(.058,.05,.053),keratin,foot);
       trim=lerp(float3(.040,.032,.032),float3(.132,.101,.067),foot);
       float wear=(.016*ridges+.014*sin(49*h+side*2))*(1-.6*tipFade);
       facet=saturate(facet*.89+.022+wear);
       melt*=.29;
     }
   }
   skin.albedo=lerp(body,tip,facet)*(.64+h*.58)+trim*(edge*.34+ridge*.61);
   skin.occlusion=1;skin.metallic=.10;skin.smoothness=.288+.23*edge+.1*side+.059*grooves;
   if(slot<.5){ skin.smoothness=.282+.132*edge+.079*side+.053*h;skin.metallic=.036; }
   skin.emission=hot*((.133+.65*flash)*melt+.027*ridge)*age;
   return;
}


#else
 float heat=_CHAPhase.x;
 if(heat<.0001) return;
 float v=_CHAPhase.y;
 float age=_CHAPhase.z;
 float drive=_CHAPhase.w;
 float dragon=_CHAGain.x;
 float prime=_CHAGain.y;
 float tail=_CHAGain.z;
 float3 local=mul(_CHAHead,float4(pos,1)).xyz;
 float luma=dot(skin.albedo,float3(.26,.58,.16));
 float3 onetex=SAMPLE_TEXTURE2D_LOD(_BaseMap,sampler_BaseMap,uv,2.8).rgb;
 float shade=dot(onetex,float3(.26,.58,.16));
 float valley=smoothstep(.002,.070,shade-luma*.81);
 float vein=saturate(.62*(1-smoothstep(.018,.167,luma))+.62*valley);
 float3 lower=_CHACore, upper=_CHALight;
 float eye=0, soak=0,coal=0,white=0,ext=0;
 float n=sin(rest.x*5+rest.y*1.43+rest.z*3.16)*.6+sin(8.1*rest.y-1.92*rest.x+5*rest.z)*.31;
 float crest=.5+.5*sin(3.85*age-2.05*rest.y+.38*n);
 float flutter=.87+.13*crest;
 if(dragon>.5){
    float throat=anatomy.x, wing=anatomy.y, face=anatomy.z,chest=anatomy.w;
    float belly=smoothstep(2.15,3.25,rest.z)*HeatFalloff(rest.x/.59);
    float keel=HeatFalloff((rest.z-2.52)/.83)*HeatFalloff((rest.y-2.59)/.96)*HeatFalloff(rest.x/.71);
    float lungs=HeatFalloff((rest.z-1.92)/.94)*HeatFalloff((rest.y-2.66)/.54);
    float underJaw=HeatFalloff((local.y+.134)/.123)*smoothstep(.12,.28,local.z);
    float wingtip=wing*smoothstep(.21,.85,abs(rest.x));
    float baseOfNeck=HeatFalloff((rest.z-2.82)/.54);
    float throatMask=HeatFalloff((rest.x+.045*n)/.305)*smoothstep(2.36,3.15,rest.z)*throat;
    float plates=HeatFalloff(rest.x/.32)*smoothstep(3.12,3.53,rest.y)*anatomy.w*HeatFalloff((rest.z-1.66)/.99);
    float nose=face*HeatFalloff((local.z-.388)/.133)*HeatFalloff((local.y+.133)/.050);
    float stripe=HeatFalloff((rest.y-2.72-.54*(rest.z-2.63)+n*.068)/.22)*HeatFalloff((rest.z-2.88)/.78);
    float lung=lungs*HeatFalloff((rest.y-2.51+n*.108)/.31);
    float plateGap=smoothstep(.007,.028,luma)*smoothstep(.011,.049,shade);
    float glint=smoothstep(.003,.023,abs(luma-shade));
    float heart=saturate((.78*throatMask+.88*stripe+.75*keel+.55*lung+.35*plates)*(.83+.17*n));
    float nostril=face*HeatFalloff((local.y+.099)/.044)*HeatFalloff((local.z-.41)/.08);
    float cast=flutter*(1+.41*drive);
    float underwing=wingtip*HeatFalloff((rest.z-1.29)/1.18)*(.15+.85*plateGap);
    float pool=.28*throat+.06*face+.19*chest;
    soak=.28*wing+.80*(chest+throat)+.63*face;
    coal=(.074*pool+.035*face+.079*underwing+.56*heart*(.46+.76*glint)+.06*wingtip*.52+.57*nose)*cast;
    white=cast*(.23*heart*heart*(.73+.71*glint)+.112*nose+.025*underwing+.12*plateGap*plates);
    ext=drive*(.23*heart+.08*throat+.98*nose)+.016*face+.14*nostril;
    float d=length(float3(abs(local.x)-.102,(local.y+.064)*1.4,local.z-.355));
    eye=face*(1-smoothstep(.007,.036,d))*3.3+.24*face*HeatFalloff(d/.067);
    // Preserve black face plates around the eye, and dark wing fingers over warmer membrane.
    float lowerHalf=1-smoothstep(3.18,3.81,rest.y);
    float fringe=face*smoothstep(.0,.14,local.y);
    float wingsHeat=wingtip*(.1+.9*smoothstep(.003,.026,luma))*(.7+.3*n);
    float limitMask=lerp(1,.09,smoothstep(.22,.97,face));
    limitMask=lerp(limitMask,1.,underJaw);
    coal=coal*limitMask*(.36+.76*glint+.13*lowerHalf)+wingsHeat*.155;
    white=white*limitMask*(.16+1.74*glint)+wingsHeat*.028;
    ext*=limitMask;
       float formAge=saturate(_CHAPhase.x);
   skin.albedo+=float3(.091,.067,.038)*face*formAge*smoothstep(.02,.13,luma)*smoothstep(.0,.19,local.y);


 skin.smoothness*=1-.16*heat;
 }else{
    float chest=anatomy.x,arm=anatomy.y,face=anatomy.z,fore=anatomy.w;
    float back=smoothstep(-.34,.43,rest.z);
    float heart=HeatFalloff((rest.y-3.28)/.60)*HeatFalloff(rest.x/.58)*(.52+.48*back);
    float palm=HeatFalloff((rest.y-1.79)/.68)*arm;
    float upperArm=fore*HeatFalloff((rest.y-3.34)/.74);
    float down=smoothstep(1.17,2.38,rest.y);
    float relief=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,uv).a;
    float split=1-smoothstep(.574,.647,relief);
    float rough=smoothstep(.001,.023,shade-luma*.87);
    float cracks=saturate(split*.8+.80*rough);
    float under=1-smoothstep(.0014,.013,luma);
    float bark=.045+.68*cracks+.36*under;
    float band=HeatFalloff((rest.y-(3.36+n*.18))/.33);
    float root=HeatFalloff((rest.y-(2.13+rest.x*.18))/.44);
    float armFlow=arm*(.2+.55*band+.38*root+.36*fore);
    float active=(.16*face+.37*chest+.68*heart+.12*fore+armFlow)*down;
    float spark=.05*upperArm+.25*heart+.065*palm;
    float smoke=(.85+.19*n)*flutter;
    soak=.62*down+.35*fore;
    coal=(bark*(active+.09*palm)+spark*(.3+.67*cracks))*smoke*(.75+.30*drive);
    white=smoke*(.10+.4*cracks)*(.55*heart+.24*upperArm+.1*root*arm+.047*chest)*(.86+.14*drive);
    float wristGrain=saturate((1-smoothstep(.001,.013,luma))*.48+cracks);
    float shoulderGlow=HeatFalloff((rest.y-3.57+.13*n)/.28)*smoothstep(.57,1.05,abs(rest.x));
    float wrists=arm*HeatFalloff((rest.y-2.13+.18*n)/.39);
    coal=coal*1.19+flutter*(shoulderGlow*.31+.41*wrists)*(.13+.96*wristGrain);
    white=white*1.21+flutter*(shoulderGlow*.18+.12*wrists)*pow(wristGrain,1.6);
    ext=(.21*drive+.06*prime)*(heart+upperArm+.65*fore)*cracks;
    float d=length(float3(local.x-.056,(local.y-.23)*1.5,abs(local.z)-.116));
    eye=(1-smoothstep(.012,.046,d))*3.8+.23*HeatFalloff(d/.094);
 }
 skin.albedo*=1-.33*saturate(heat)*saturate(soak);
 skin.emission+=heat*(lower*coal+upper*(white+eye+ext));
 #endif
}



struct Attributes
{
    float4 positionOS   : POSITION;
 float4 heatWeights : COLOR; float3 rest: TEXCOORD3;
    float3 normalOS     : NORMAL;
    float4 tangentOS    : TANGENT;
    float2 texcoord     : TEXCOORD0;
    float2 staticLightmapUV   : TEXCOORD1;
    float2 dynamicLightmapUV  : TEXCOORD2;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct Varyings
{
    float2 uv                       : TEXCOORD0;

#if defined(REQUIRES_WORLD_SPACE_POS_INTERPOLATOR)
    float3 positionWS               : TEXCOORD1;
#endif

    float3 normalWS                 : TEXCOORD2;
#if defined(REQUIRES_WORLD_SPACE_TANGENT_INTERPOLATOR)
    half4 tangentWS                : TEXCOORD3;    // xyz: tangent, w: sign
#endif

#ifdef _ADDITIONAL_LIGHTS_VERTEX
    half4 fogFactorAndVertexLight   : TEXCOORD5; // x: fogFactor, yzw: vertex light
#else
    half  fogFactor                 : TEXCOORD5;
#endif

#if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
    float4 shadowCoord              : TEXCOORD6;
#endif

#if defined(REQUIRES_TANGENT_SPACE_VIEW_DIR_INTERPOLATOR)
    half3 viewDirTS                : TEXCOORD7;
#endif

    DECLARE_LIGHTMAP_OR_SH(staticLightmapUV, vertexSH, 8);
#ifdef DYNAMICLIGHTMAP_ON
    float2  dynamicLightmapUV : TEXCOORD9; // Dynamic lightmap UVs
#endif

#ifdef USE_APV_PROBE_OCCLUSION
    float4 probeOcclusion : TEXCOORD10;
#endif

    float4 positionCS               : SV_POSITION;
 float4 heatWeights : TEXCOORD11; float3 rest: TEXCOORD12;
    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};

void InitializeInputData(Varyings input, half3 normalTS, out InputData inputData)
{
    inputData = (InputData)0;

#if defined(REQUIRES_WORLD_SPACE_POS_INTERPOLATOR)
    inputData.positionWS = input.positionWS;
#endif

#if defined(DEBUG_DISPLAY)
    inputData.positionCS = input.positionCS;
#endif

    half3 viewDirWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
#if defined(_NORMALMAP) || defined(_DETAIL)
    float sgn = input.tangentWS.w;      // should be either +1 or -1
    float3 bitangent = sgn * cross(input.normalWS.xyz, input.tangentWS.xyz);
    half3x3 tangentToWorld = half3x3(input.tangentWS.xyz, bitangent.xyz, input.normalWS.xyz);

    #if defined(_NORMALMAP)
    inputData.tangentToWorld = tangentToWorld;
    #endif
    inputData.normalWS = TransformTangentToWorld(normalTS, tangentToWorld);
#else
    inputData.normalWS = input.normalWS;
#endif

    inputData.normalWS = NormalizeNormalPerPixel(inputData.normalWS);
    inputData.viewDirectionWS = viewDirWS;

#if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
    inputData.shadowCoord = input.shadowCoord;
#elif defined(MAIN_LIGHT_CALCULATE_SHADOWS)
    inputData.shadowCoord = TransformWorldToShadowCoord(inputData.positionWS);
#else
    inputData.shadowCoord = float4(0, 0, 0, 0);
#endif
#ifdef _ADDITIONAL_LIGHTS_VERTEX
    inputData.fogCoord = InitializeInputDataFog(float4(input.positionWS, 1.0), input.fogFactorAndVertexLight.x);
    inputData.vertexLighting = input.fogFactorAndVertexLight.yzw;
#else
    inputData.fogCoord = InitializeInputDataFog(float4(input.positionWS, 1.0), input.fogFactor);
#endif

    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);

    #if defined(DEBUG_DISPLAY)
    #if defined(DYNAMICLIGHTMAP_ON)
    inputData.dynamicLightmapUV = input.dynamicLightmapUV;
    #endif
    #if defined(LIGHTMAP_ON)
    inputData.staticLightmapUV = input.staticLightmapUV;
    #else
    inputData.vertexSH = input.vertexSH;
    #endif
    #if defined(USE_APV_PROBE_OCCLUSION)
    inputData.probeOcclusion = input.probeOcclusion;
    #endif
    #endif
}

void InitializeBakedGIData(Varyings input, inout InputData inputData)
{
    #if defined(_SCREEN_SPACE_IRRADIANCE)
    inputData.bakedGI = SAMPLE_GI(_ScreenSpaceIrradiance, input.positionCS.xy);
    #elif defined(DYNAMICLIGHTMAP_ON)
    inputData.bakedGI = SAMPLE_GI(input.staticLightmapUV, input.dynamicLightmapUV, input.vertexSH, inputData.normalWS);
    inputData.shadowMask = SAMPLE_SHADOWMASK(input.staticLightmapUV);
    #elif !defined(LIGHTMAP_ON) && (defined(PROBE_VOLUMES_L1) || defined(PROBE_VOLUMES_L2))
    inputData.bakedGI = SAMPLE_GI(input.vertexSH,
        GetAbsolutePositionWS(inputData.positionWS),
        inputData.normalWS,
        inputData.viewDirectionWS,
        input.positionCS.xy,
        input.probeOcclusion,
        inputData.shadowMask);
    #else
    inputData.bakedGI = SAMPLE_GI(input.staticLightmapUV, input.vertexSH, inputData.normalWS);
    inputData.shadowMask = SAMPLE_SHADOWMASK(input.staticLightmapUV);
    #endif
}

///////////////////////////////////////////////////////////////////////////////
//                  Vertex and Fragment functions                            //
///////////////////////////////////////////////////////////////////////////////

// Used in Standard (Physically Based) shader
Varyings LitPassVertex(Attributes input)
{
    Varyings output = (Varyings)0;

    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_TRANSFER_INSTANCE_ID(input, output);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

    VertexPositionInputs vertexInput = GetVertexPositionInputs(input.positionOS.xyz);

    // normalWS and tangentWS already normalize.
    // this is required to avoid skewing the direction during interpolation
    // also required for per-vertex lighting and SH evaluation
    VertexNormalInputs normalInput = GetVertexNormalInputs(input.normalOS, input.tangentOS);

    half3 vertexLight = VertexLighting(vertexInput.positionWS, normalInput.normalWS);

    half fogFactor = 0;
    #if !defined(_FOG_FRAGMENT)
        fogFactor = ComputeFogFactor(vertexInput.positionCS.z);
    #endif

    output.uv = TRANSFORM_TEX(input.texcoord, _BaseMap);

    // already normalized from normal transform to WS.
    output.normalWS = normalInput.normalWS;
#if defined(REQUIRES_WORLD_SPACE_TANGENT_INTERPOLATOR) || defined(REQUIRES_TANGENT_SPACE_VIEW_DIR_INTERPOLATOR)
    real sign = input.tangentOS.w * GetOddNegativeScale();
    half4 tangentWS = half4(normalInput.tangentWS.xyz, sign);
#endif
#if defined(REQUIRES_WORLD_SPACE_TANGENT_INTERPOLATOR)
    output.tangentWS = tangentWS;
#endif

#if defined(REQUIRES_TANGENT_SPACE_VIEW_DIR_INTERPOLATOR)
    half3 viewDirWS = GetWorldSpaceNormalizeViewDir(vertexInput.positionWS);
    half3 viewDirTS = GetViewDirectionTangentSpace(tangentWS, output.normalWS, viewDirWS);
    output.viewDirTS = viewDirTS;
#endif

    OUTPUT_LIGHTMAP_UV(input.staticLightmapUV, unity_LightmapST, output.staticLightmapUV);
#ifdef DYNAMICLIGHTMAP_ON
    output.dynamicLightmapUV = input.dynamicLightmapUV.xy * unity_DynamicLightmapST.xy + unity_DynamicLightmapST.zw;
#endif
    OUTPUT_SH4(vertexInput.positionWS, output.normalWS.xyz, GetWorldSpaceNormalizeViewDir(vertexInput.positionWS), output.vertexSH, output.probeOcclusion);
#ifdef _ADDITIONAL_LIGHTS_VERTEX
    output.fogFactorAndVertexLight = half4(fogFactor, vertexLight);
#else
    output.fogFactor = fogFactor;
#endif

#if defined(REQUIRES_WORLD_SPACE_POS_INTERPOLATOR)
    output.positionWS = vertexInput.positionWS;
#endif

#if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
    output.shadowCoord = GetShadowCoord(vertexInput);
#endif

    output.positionCS = vertexInput.positionCS; output.heatWeights=input.heatWeights;output.rest=input.rest;

    return output;
}

// Used in Standard (Physically Based) shader
void LitPassFragment(
    Varyings input
    , out half4 outColor : SV_Target0
#ifdef _WRITE_RENDERING_LAYERS
    , out uint outRenderingLayers : SV_Target1
#endif
)
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

#if defined(_PARALLAXMAP)
#if defined(REQUIRES_TANGENT_SPACE_VIEW_DIR_INTERPOLATOR)
    half3 viewDirTS = input.viewDirTS;
#else
    half3 viewDirWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
    half3 viewDirTS = GetViewDirectionTangentSpace(input.tangentWS, input.normalWS, viewDirWS);
#endif
    ApplyPerPixelDisplacement(viewDirTS, input.uv);
#endif

    SurfaceData surfaceData;
    InitializeStandardLitSurfaceData(input.uv, surfaceData);

#ifdef LOD_FADE_CROSSFADE
    LODFadeCrossFade(input.positionCS);
#endif

    InputData inputData;
    InitializeInputData(input, surfaceData.normalTS, inputData);
    SETUP_DEBUG_TEXTURE_DATA(inputData, UNDO_TRANSFORM_TEX(input.uv, _BaseMap));

#if defined(_DBUFFER)
    ApplyDecalToSurfaceData(input.positionCS, surfaceData, inputData);
#endif

    InitializeBakedGIData(input, inputData);

    BossEmission(surfaceData,inputData.positionWS,input.uv,input.heatWeights,input.rest);
    half4 color = UniversalFragmentPBR(inputData, surfaceData);
    color.rgb = MixFog(color.rgb, inputData.fogCoord);
    color.a = OutputAlpha(color.a, IsSurfaceTypeTransparent(_Surface));

    outColor = color;

#ifdef _WRITE_RENDERING_LAYERS
    outRenderingLayers = EncodeMeshRenderingLayer();
#endif
}

#endif

            ENDHLSL
 }
 UsePass "Universal Render Pipeline/Lit/ShadowCaster"
 UsePass "Universal Render Pipeline/Lit/DepthOnly"
 UsePass "Universal Render Pipeline/Lit/DepthNormals"
 UsePass "Universal Render Pipeline/Lit/MotionVectors"
 }
}
