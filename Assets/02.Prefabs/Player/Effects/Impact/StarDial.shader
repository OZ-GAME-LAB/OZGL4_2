Shader "GameLab/Clockwork/StarDial"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+37" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            ZWrite Off Cull Off Blend One One
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float4 vertex:POSITION; float4 uv:TEXCOORD0; half4 tint:COLOR; };
            struct Varyings { float4 vertex:SV_POSITION; float4 uv:TEXCOORD0; half4 tint:COLOR; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                o.vertex=TransformObjectToHClip(v.vertex.xyz);
                o.uv=v.uv;
                o.tint=v.tint;
                return o;
            }
            half4 frag(Varyings i):SV_Target
            {
                float2 q=i.uv.xy;
                float d=q.y;
                float t=q.x;
                half3 col=i.tint.rgb;
                half3 energy;
                float w=max(.015,fwidth(d)*.44);
                if (i.uv.z < .5)
                {
                    // A thin luminous wire with a soft shoulder.
                    energy=col*(.31*exp2(-6*d*d)+1.37*exp2(-119*d*d/(1+w*6)));
                }
                else if (i.uv.z < 1.5)
                {
                    float r=dot(q,q);
                    float2 v=abs(q);
                    float rays=exp2(-5.2*r-54*min(v.x,v.y)) + .37*exp2(-11*r-63*abs(v.x-v.y));
                    energy=col*(.18*exp2(-5*r)+.56*exp2(-32*r)+1.75*exp2(-224*r)+rays*i.uv.w);
                }
                else if(i.uv.z < 2.5)
                {
                    // Broad and narrow facets meet at the central spine of each hand.
                    float width=lerp(.008,.93,saturate(min(t*6.5,(1-t)*1.24)));
                    float cut=1-smoothstep(width-.04,width+.04+w,abs(d));
                    float rim=exp2(-200*(abs(d)-width)*(abs(d)-width));
                    energy=col*(.24*exp2(-4*d*d)+cut*lerp(.37,.89,step(0,d))+rim*.62)
                         + half3(1,.91,.77)*cut*.77*exp2(-65*d*d);
                }
                else
                {
                    float v=saturate(d);
                    float coreLine=exp2(-1080*(v-.886)*(v-.886));
                    float split=exp2(-2050*(v-.967)*(v-.967));
                    float grad=exp2(-45*(v-.81)*(v-.81));
                    float hair=.81+.19*sin(118*v+6*t+3*sin(11*v-9*t));
                    float edge=smoothstep(0,.77,v)*(1-smoothstep(.875,1,v));
                    energy=col*(edge*hair*.19+grad*.52+split*.77) + half3(1,.91,.72)*1.4*coreLine;
                }
                return half4(energy*i.tint.a,0);
            }
            ENDHLSL
        }
    }
}
