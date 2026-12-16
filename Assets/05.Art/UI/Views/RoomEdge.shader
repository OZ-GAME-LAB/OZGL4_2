Shader "GameLab/UI/RoomEdge"
{
    Properties { [PerRendererData] _MainTex("Illustration",2D)="white" {} }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" }
        Cull Off Lighting Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            struct Vertex { float4 position:POSITION; half4 color:COLOR; float4 uv:TEXCOORD0; };
            struct View { float4 position:SV_POSITION; half4 color:COLOR; float4 uv:TEXCOORD0; };
            View vert(Vertex v)
            {
                View o;
                o.position=UnityObjectToClipPos(v.position);
                o.color=v.color;
                o.uv=v.uv;
                return o;
            }

            half4 frag(View i):SV_Target
            {
                // xy stays registered to the original 16:9 illustration. zw marks
                // the axis with extra space so the other two edges remain intact.
                float2 uv=i.uv.xy;
                float2 extent=abs(uv-.5)-.5;
                float d=dot(extent,i.uv.zw);
                UNITY_BRANCH if(d<=-.014) return tex2D(_MainTex,uv)*i.color;
                float t=max(d,0);
                float blur=min(.115,(d+.014)*.92);
                float2 inset=lerp(abs(extent),min(abs(extent),.048),i.uv.zw);
                float2 center=.5+sign(uv-.5)*(.5-inset);
                float2 offset=float2(.5625,1)*blur;
                // Stable disk sampling. Only the margins use the soft falloff.
                float phase=frac(52.982 * frac(dot(floor(i.position.xy),float2(.06711056,.00583715))))*6.283185;
                float2 dir=float2(cos(phase),sin(phase));
                half4 sum=0;
                [unroll] for(int k=0;k<16;k++){
                    float2 tap=center+dir*offset*sqrt((k+.5)/16.);
                    sum+=tex2D(_MainTex,1-abs(1-abs(tap)));
                    dir=mul(float2x2(-.73737,-.67549,.67549,-.73737),dir);
                }
                half4 result=sum*(1./16.);
                result.rgb*=lerp(.085,1,exp2(-t*20));
                return result*i.color;
            }
            ENDCG
        }
    }
}
