Shader "GameLab/UI/Wayside"
{
    Properties
    {
        _MainTex ("Original", 2D) = "black" {}
        _Clear ("Uncovered background", 2D) = "black" {}
        _Crowd ("Spectators", 2D) = "black" {}
        _Vapor ("Mist or smoke", 2D) = "black" {}
        _Bough ("Maple", 2D) = "black" {}
        _Leaves ("Leaves", 2D) = "black" {}
        [Toggle(_ARENA)] _IsArena ("Arena", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" }
        Cull Off ZTest Always ZWrite Off Lighting Off
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma target 4.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local _ARENA
            #include "UnityCG.cginc"
            #include "Twilight.cginc"

            sampler2D _MainTex, _Clear, _Crowd, _Leaves;
            float _Seconds;
            #define tm _Seconds
            static const float2 page=float2(1672,941);
            struct Element
            {
                float4 vertex : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 at : TEXCOORD1;
                float4 light : TEXCOORD2;
                nointerpolation int id : TEXCOORD3;
            };
            float4 sampleAt(sampler2D source,float2 uv,float lod)
            {
                float4 c=tex2Dlod(source,float4(uv.x,1-uv.y,0,lod));
                #ifndef UNITY_COLORSPACE_GAMMA
                    c.rgb=LinearToGammaSpace(c.rgb);
                #endif
                return c;
            }
            float haze(float2 d,float2 width)
            {
                float2 q=d/width;
                return exp2(-dot(q,q));
            }
            float bell(float x) { return exp2(-x*x); }
            float band(float v,float a,float b,float c,float d)
            {
                return smoothstep(a,b,v)*(1-smoothstep(c,d,v));
            }
            float maskEdge(float2 uv,float amount)
            {
                float2 q=smoothstep(0,amount,min(uv,1-uv));
                return q.x*q.y;
            }
            #ifdef _ARENA
                #include "Ring.cginc"
            #else
                #include "Passage.cginc"
            #endif

            Element vert(float4 p:POSITION)
            {
                Element o;
                o.uv=p.xy;
                o.id=(int)round(p.z);
                o.light=1;
                o.at=place(o.uv,o.id,o.light);
                o.vertex=float4(o.at.x/836.-1.,1.-o.at.y/470.5,0,1);
                #if UNITY_UV_STARTS_AT_TOP
                    o.vertex.y=-o.vertex.y;
                #endif
                return o;
            }
            float4 frag(Element i):SV_Target
            {
                float4 c=0;
                [branch] if(i.id==0)c=ground(i.at);
                else c=detail(i);
                #ifndef UNITY_COLORSPACE_GAMMA
                    c.rgb=GammaToLinearSpace(saturate(c.rgb));
                #endif
                return saturate(c);
            }
            ENDCG
        }
    }
}
