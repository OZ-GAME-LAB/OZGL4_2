Shader "GameLab/UI/InventoryModel"
{
    Properties
    {
        _MainTex("Base",2D)="white"{}
        _NormalTex("Normal",2D)="bump"{}
        _SurfaceTex("Roughness / Metallic",2D)="white"{}
    }
    SubShader
    {
        Pass
        {
            Cull Off ZWrite On ZTest LEqual
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex,_NormalTex,_SurfaceTex;
            float4x4 _Pose;
            float _Focus,_InWorld,_Dim;
            struct Vertex {
                float3 position : POSITION;
                float3 normal : NORMAL;
                float4 tangent : TANGENT;
                float2 uv : TEXCOORD0;
            };
            struct Pixel {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 n : TEXCOORD1;
                float4 t : TEXCOORD2;
            };
            Pixel vert(Vertex v)
            {
                Pixel o;
                float3 p=mul(_Pose,float4(v.position,1)).xyz;
                // Orthographic thumbnail. Keep actual fragment depth even when the object rolls over.
                o.pos=float4(2*p.xy,.5+p.z,1);
                #if UNITY_UV_STARTS_AT_TOP
                    o.pos.y=-o.pos.y;
                #endif
                #if UNITY_REVERSED_Z
                    o.pos.z=1-o.pos.z;
                #elif defined(SHADER_API_GLCORE) || defined(SHADER_API_GLES3)
                    o.pos.z=2*o.pos.z-1;
                #endif
                if(_InWorld>.5)o.pos=UnityObjectToClipPos(float4(v.position,1));
                o.n=normalize(mul((float3x3)_Pose,v.normal));
                o.t=float4(normalize(mul((float3x3)_Pose,v.tangent.xyz)),v.tangent.w);
                o.uv=v.uv;
                return o;
            }
            half4 frag(Pixel i):SV_Target
            {
                float3 albedo=tex2D(_MainTex,i.uv).rgb;
                float2 rm=tex2D(_SurfaceTex,i.uv).gb;
                float3 map=tex2D(_NormalTex,i.uv).xyz*2-1;
                float3 N=normalize(i.n+(.65*map.x*i.t.xyz+.65*map.y*cross(i.n,i.t.xyz)*i.t.w));
                float3 L=normalize(float3(-.66,.87,-.83));
                float3 V=float3(0,0,-1);
                float3 H=normalize(V+L);
                float lit=saturate(dot(N,L));
                float rim=pow(1-saturate(dot(V,N)),3);
                float spec=pow(saturate(dot(N,H)),lerp(95,9,rm.x));
                float strip=pow(saturate(dot(N,normalize(float3(.38,.05,-1)))),20);
                float3 c=albedo*(float3(.32,.32,.36)+lit*float3(1.12,.99,.83));
                c+=(spec*float3(1,.86,.68)+strip*float3(.52,.6,.72))*lerp(.10,.86,rm.y)*lerp(1,.35,rm.x);
                c+=rim*float3(.105,.077,.048)+_Focus*(albedo*.32+float3(.27,.15,.04)*rim);
                return half4(c*(1-.55*_Dim),1);
            }
            ENDHLSL
        }
    }
}
