Shader "GameLab/UI/Battle Plate"
{
    Properties
    {
        [PerRendererData] _MainTex ("UI", 2D) = "white" {}
        _Icon ("Action", 2D) = "white" {}
        _Tile ("Sprite", Vector) = (0,0,1,1)
        _Barrier ("Shield", Float) = 0
        _BarrierLight ("Shield edge", Float) = 0
        _Health ("Health", Range(0,1)) = 1
        _Readout ("Plate and tab",Vector)=(152,63,15,84)
        _Tracks ("HP and stagger",Vector)=(37,14,5,4)
        _Signal ("Timing and intent",Vector)=(41,60,19,19)
        _Choice ("Focus",Vector)=(0,1,0,0)
        _Recoil ("Feedback",Vector)=(1,1,0,1)
        _Stagger ("Current, forecast, full, threshold", Vector) = (0,0,0,0)
        _Loss ("Preview", Range(0,1)) = 0
        _Preview ("Reveal and glint", Vector) = (1,-0.4,0,0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct v2f { float4 vertex : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            v2f vert(appdata_full v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                o.color = v.color;
                return o;
            }
            #define DETAIL_MONSTER
            static const float _Cut=1;
            float4 _Tile;
            #include "BattleVitals.cginc"
            half4 frag(v2f i) : SV_Target
            {
                half4 skin=enemyPlate(i.uv)*i.color;
                skin.rgb*=skin.a;
                return skin;
            }
            ENDCG
        }
    }
}
