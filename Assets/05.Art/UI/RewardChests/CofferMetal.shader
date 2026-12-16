Shader "GameLab/UI/CofferMetal"
{
    SubShader
    {
        Pass
        {
            Cull Off ZWrite On ZTest LEqual
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float4x4 _Pose;
            float4 _Finish;
            float _Flare;
            struct V { float3 p:POSITION; float3 n:NORMAL; };
            struct F { float4 pos:SV_POSITION; float3 n:TEXCOORD0; float2 xy:TEXCOORD1; };
            F vert(V v){
                F o;
                float3 p=mul(_Pose,float4(v.p,1)).xyz;
                o.xy=p.xy;
                o.pos=float4(2*p.xy,.5+p.z,1);
                #if UNITY_UV_STARTS_AT_TOP
                    o.pos.y=-o.pos.y;
                #endif
                #if UNITY_REVERSED_Z
                    o.pos.z=1-o.pos.z;
                #elif defined(SHADER_API_GLCORE) || defined(SHADER_API_GLES3)
                    o.pos.z=2*o.pos.z-1;
                #endif
                o.n=normalize(mul((float3x3)_Pose,v.n));
                return o;
            }
            half4 frag(F i):SV_Target{
                float3 n=normalize(i.n);
                if(n.z>0)n=-n;
                float key=saturate(dot(n,normalize(float3(-.38,.83,-.7))));
                float spec=pow(saturate(dot(n,normalize(float3(-.14,.44,-.9)))),35);
                float f=pow(saturate(1-abs(i.xy.x-i.xy.y*.28-_Flare)*8),4);
                float3 c=_Finish.rgb*(.31+key*.94);
                c+=_Finish.a*float3(1,.83,.49)*(.5*spec+.9*f+.12*(1-abs(n.z)));
                return half4(c,1);
            }
            ENDHLSL
        }
    }
}
