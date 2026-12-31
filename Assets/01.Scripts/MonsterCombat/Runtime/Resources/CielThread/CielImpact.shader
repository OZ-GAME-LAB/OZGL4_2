Shader "OZGL4/Ciel/Impact"
{
    Properties { _Age("Age",Float)=0 _Kind("Kind",Float)=0 }
    SubShader
    {
        Tags { "Queue"="Transparent+25" "RenderType"="Transparent" }
        Pass
        {
            Cull Off ZWrite Off ZTest Always Blend One One
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float _Age,_Kind;
            struct V { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; };
            V vert(appdata_base v) {
                V o; o.pos=UnityObjectToClipPos(v.vertex); o.uv=v.texcoord.xy*2-1; return o;
            }
            float slash(float2 p,float2 axis,float len,float width) {
                float d=abs(dot(p,axis))/len+abs(dot(p,float2(-axis.y,axis.x)))/width;
                return saturate(1-d);
            }
            float4 frag(V i):SV_Target {
                float2 p=i.uv;
                float t=_Age;
                float r=length(p);
                float u=1-(1-t)*(1-t);
                float a=atan2(p.y,p.x+.00001);
                float3 gold=float3(1,.49,.085);
                float3 ruby=float3(1,.028,.095);
                float3 tint=_Kind<1.5?gold:ruby;
                float flash=saturate(1-3*t);
                float glow=exp(-9*r)*(1-t);
                float ring=1-smoothstep(.002,.019,abs(r-(.08+.56*u)));
                float lace=pow(abs(cos(a*4+.4)),6);
                float sector=floor(a*3.82+.5);
                float h=frac(sin(sector*74.31+8.4)*543.79);
                float d=(.14+.75*u)*(.44+.55*h);
                float spark=saturate(1-abs(r-d)/(.025+.145*(1-t)*h)-abs(a*3.82-sector)*r*16);
                float streak=0;
                float w=.012+.044*(1-t);
                if(_Kind<.5) streak=slash(p,float2(.86,.51),.92,w)+slash(p,float2(-.51,.86),.36,w*.58);
                else if(_Kind<1.5) {
                    streak=slash(p,float2(.08,.997),.71,w);
                    streak+=slash(p-float2(-.17,.05),float2(.21,.978),.55,w*.62);
                    streak+=slash(p-float2(.17,-.05),float2(-.21,.978),.55,w*.62);
                } else if(_Kind<2.5) streak=slash(p,float2(0,1),.98,w*1.55)+slash(p,float2(1,0),.49,w*.52);
                else streak=slash(p,float2(.77,.638),.98,w)+slash(p,float2(.77,-.638),.98,w);
                float3 col=glow*(tint*1.5+flash*2.5);
                col+=(1-t)*(spark*gold*2+ring*(.24+.8*lace)*tint+streak*(tint+float3(1,.78,.56))*1.6);
                return float4(col,1);
            }
            ENDCG
        }
    }
}

