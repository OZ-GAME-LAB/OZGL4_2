Shader "GameLab/Dressing/BernRelief"
{
    Properties
    {
        [NoScaleOffset] _RelicArt ("Painting", 2D) = "white" {}
        [NoScaleOffset] _Joints ("Hinges", 2D) = "white" {}
        [NoScaleOffset] _Steel ("Shoulder plates", 2D) = "black" {}
        [NoScaleOffset] _Cap ("Rose, mantle and socket", 2D) = "black" {}
        [NoScaleOffset] _Glass ("Stained glass and silk", 2D) = "black" {}
    }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        HLSLINCLUDE
        #include "UnityCG.cginc"
        #include "ReliefSpace.hlsl"
        ENDHLSL
        Pass
        {
            Name "INLAY"
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex castBern
            #pragma fragment lightBern
            #include "InlayBern.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "REFLECTION"
            Blend One One, One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex projectMist
            #pragma fragment lightMist
            ENDHLSL
        }
    }
}
