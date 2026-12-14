Shader "GameLab/UI/ScreenLogo"
{
    Properties { [PerRendererData] _MainTex("Artwork",2D)="black" {} }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "CanUseSpriteAtlas"="True" }
        Cull Off Lighting Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend One OneMinusSrcColor
        ColorMask RGB
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            struct V { float4 vertex:POSITION; half4 color:COLOR; float2 uv:TEXCOORD0; };
            struct F { float4 vertex:SV_POSITION; half4 color:COLOR; float2 uv:TEXCOORD0; };
            F vert(V v) { F o; o.vertex=UnityObjectToClipPos(v.vertex); o.color=v.color; o.uv=v.uv; return o; }
            half4 frag(F i):SV_Target { return tex2D(_MainTex,i.uv)*i.color*i.color.a; }
            ENDCG
        }
    }
}
