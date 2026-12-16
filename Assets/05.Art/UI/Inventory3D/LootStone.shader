Shader "GameLab/UI/LootStone"
{
    Properties { _MainTex("Stone",2D)="white"{} }
    SubShader
    {
        Pass
        {
            Cull Off ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex,_Occlusion;
            float4 _MainTex_TexelSize;
            float4 _GroundUV;
            struct Varyings {
                float4 pos:SV_POSITION;
                float3 normal:TEXCOORD0;
                float2 uv:TEXCOORD1;
                float shade:TEXCOORD3;
            };
            Varyings vert(float4 v:POSITION,float3 n:NORMAL,float4 color:COLOR){
                Varyings o;
                o.pos=UnityObjectToClipPos(v);
                o.normal=n;
                o.uv=v.xz*_GroundUV.xy+.5;
                o.shade=color.r;
                return o;
            }
            half4 frag(Varyings i):SV_Target
            {
                float2 uv=i.uv;
                float2 stoneUV=float2(.5,.47)+(uv-.5)*float2(.7,.77);
                float2 texel=_MainTex_TexelSize.xy;
                float3 rock=tex2D(_MainTex,stoneUV).rgb;
                float x=tex2D(_MainTex,stoneUV+float2(texel.x,0)).r;
                float y=tex2D(_MainTex,stoneUV+float2(0,texel.y)).r;
                float3 normal=normalize(i.normal+float3(rock.r-x,0,rock.r-y)*18);
                float3 light=normalize(float3(-.85,1,.6));
                float diffuse=saturate(dot(normal,light));
                float warm=saturate(1-length((uv-float2(.24,.69))*float2(1.1,1.5)));
                float cool=saturate(1-length((uv-float2(.8,.24))*float2(1.9,1.5)));
                float3 key=float3(1,.69,.39)*warm*1.85+float3(.36,.67,1)*cool*1.38;
                float3 color=rock*lerp(.28,1,i.shade)*(float3(.5,.56,.66)+key*diffuse);
                color+=.018*pow(diffuse,6)*key*i.shade;
                // Filter the actual mesh silhouettes at two radii for a soft penumbra.
                float shadow=0;
                [unroll] for(int a=0;a<8;a++){
                    float2 ray=float2(cos(.785398*a),sin(.785398*a))*_GroundUV.zw;
                    shadow+=tex2D(_Occlusion,uv+ray*2.6).r*.074;
                    shadow+=tex2D(_Occlusion,uv+ray*6.5).r*.051;
                }
                color*=1-.82*shadow;
                float2 edge=min(uv,1-uv);
                float alpha=smoothstep(0,.14,edge.x)*smoothstep(.055,.23,edge.y);
                return half4(color,alpha);
            }
            ENDHLSL
        }
    }
}
