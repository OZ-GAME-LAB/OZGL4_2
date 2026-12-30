Shader "GameLab/Dressing/CarvedRelief"
{
    Properties
    {
        [NoScaleOffset] _RelicArt ("Plate", 2D) = "white" {}
        [NoScaleOffset] _Joints ("Hinges", 2D) = "white" {}
        [NoScaleOffset] _DepthRelief ("Contact depth", 2D) = "black" {}
    }
    SubShader
    {
        Cull Off
        HLSLINCLUDE
        #include "UnityCG.cginc"
        #include "ReliefSpace.hlsl"
        ENDHLSL
        Pass
        {
            Name "CONTACT"
            ZWrite On ZTest LEqual
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex castRelief
            #pragma fragment depthRelief
            ENDHLSL
        }
        Pass
        {
            Name "INLAY"
            ZWrite On ZTest LEqual
            HLSLPROGRAM
            #pragma target 4.5
            #pragma multi_compile_local_fragment RELIC_LIGHT RELIC_DARK RELIC_MYTH RELIC_COSMOS RELIC_WITCH RELIC_HOUR RELIC_THEATRE
            #pragma vertex castRelief
            #pragma fragment shadeRelief
            #include "ReliefFinish.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "REFLECTION"
            ZWrite Off ZTest LEqual
            Blend One One, One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex projectMist
            #pragma fragment lightMist
            ENDHLSL
        }
    }
}
