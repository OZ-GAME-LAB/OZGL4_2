Shader "GameLab/UI/LootShadow"
{
    SubShader
    {
        Pass
        {
            Cull Off ZWrite Off ZTest Always
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float4x4 _ShadowPose;
            float _Opacity;
            float4 vert(float4 v:POSITION):SV_POSITION
            {
                float2 p=mul(_ShadowPose,v).xy;
                #if UNITY_UV_STARTS_AT_TOP
                    p.y=-p.y;
                #endif
                return float4(p,0.5,1);
            }
            half4 frag():SV_Target { return _Opacity; }
            ENDHLSL
        }
    }
}
