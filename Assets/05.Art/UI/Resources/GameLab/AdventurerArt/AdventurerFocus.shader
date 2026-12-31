Shader "GameLab/UI/AdventurerFocus"
{
    Properties
    {
        [PerRendererData] _MainTex ("Portrait or star atlas", 2D) = "white" {}
        _Backdrop ("Backdrop", Float) = 0
        _Locked ("Locked", Float) = 0
        _Clock ("Time", Float) = 0
        _Style ("Light", Range(0,2)) = 1
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use alpha clip", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" }
        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }
        Cull Off Lighting Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend One OneMinusSrcAlpha
        ColorMask [_ColorMask]
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            struct Input { float4 pos:POSITION; half4 color:COLOR; float2 uv:TEXCOORD0; };
            struct Pixel { float4 pos:SV_POSITION; half4 color:COLOR; float2 uv:TEXCOORD0; float2 local:TEXCOORD1; };
            sampler2D _MainTex;
            float4 _ClipRect;
            float _Clock, _Backdrop, _Locked, _Style;
            Pixel vert(Input v)
            {
                Pixel o;
                o.pos=UnityObjectToClipPos(v.pos);
                o.uv=v.uv;
                o.local=v.pos.xy;
                o.color=v.color;
                return o;
            }
            float fall(float x) { return exp2(-x*x); }
            float soft(float2 p,float2 center,float2 r)
            {
                float2 q=(p-center)/r;
                return exp2(-dot(q,q));
            }
            float spark(float2 p, float r)
            {
                float2 q=p/r;
                return fall(length(q)*2.4)+fall(q.x*14)*fall(q.y)+fall(q.x)*fall(q.y*14);
            }
            float ring(float r,float size,float thickness) { return fall((r-size)/thickness); }
            float pulse(float4 t)
            {
                return smoothstep(t.x,t.y,_Clock)*(1-smoothstep(t.z,t.w,_Clock));
            }
            // The 650 x 850 atlas includes an 8 px strip for the animated specks.
            // Reuse its floor and nameplate. The character silhouette is never sampled.
            float4 backdrop(float2 uv, float4 texel)
            {
                float2 p=float2(uv.x,1-uv.y)*float2(650,850);
                if(p.y>842) return float4(texel.rgb*texel.a,texel.a);
                float t=_Clock*0.523598776;
                float u=p.x-325;
                float f=soft(p,float2(325,706),float2(137,13));
                float3 light=0;
                float alpha=0;
                float ceiling=smoothstep(42,187,p.y);
                float foot=1-smoothstep(685,717,p.y);
                float window=ceiling*foot*(1-smoothstep(196,307,abs(u)));
                float3 honey=float3(1.0,.571,.206);
                if(_Style<.5)
                {
                    // Warm skylight falls across the shoulders and recedes below the waist.
                    float wind=sin(t*2)*5;
                    float2 axis=float2(310+wind+.12*(388-p.y),366);
                    float back=soft(p,axis,float2(123,219));
                    float top=soft(p,float2(313+wind,256),float2(91,119));
                    float shaft=u+.32*(p.y-375)-wind;
                    float ray=fall((shaft+84)*.037)+.39*fall((shaft-73)*.071);
                    float glow=back*(.27+.031*sin(3*t-.4))+top*.125+.035*back*ray;
                    light=honey*glow+float3(1,.82,.49)*.053*top;
                    alpha=glow*.72;
                }
                else if(_Style<1.5)
                {
                    // The light starts at the feet and winds up through the drifting stars.
                    float2 q=float2(u,p.y-695);
                    float r=length(q*float2(1,6.4));
                    float band=ring(r,151,2.05)+.46*ring(r,169,1.7);
                    float angle=atan2(q.y*6.4,q.x+.0001);
                    float trace=.15+.58*pow(saturate(.5+.5*cos(2*angle-3*t)),5);
                    float rise=soft(p,float2(324,637),float2(136,148));
                    float up=saturate((696-p.y)/538);
                    float spiral=4.4*up-t*2;
                    float spoke=u-(86+112*up)*sin(spiral);
                    float arc=fall(spoke/(1.55+1.4*up))+.22*fall(spoke/10.0);
                    float ribbon=(1-up)*smoothstep(0,.16,up)*(.23+.77*saturate(cos(spiral)))*arc;
                    float x=abs(u-21*sin(t+p.y*.008));
                    float glade=(fall((x-105)/18)+.48*fall((x-126)/7))*rise;
                    float dust=0;
                    [unroll] for(int i=0;i<4;i++)
                    {
                        float z=frac(_Clock/6.0+.25*i);
                        float2 at=float2(325+(83+99*z)*sin(4.4*z-2*t),696-538*z);
                        dust+=spark(p-at,10.5)*sin(z*3.14159);
                    }
                    float base=window*(rise*(.32+.04*sin(t*4))+.095*glade+.065*soft(p,float2(322,365),float2(102,172)));
                    light=honey*(base+band*trace*.94+ribbon*.47)+float3(1,.842,.544)*dust;
                    alpha=base*.68+saturate(.43*band*trace+.3*dust+.33*ribbon);
                    window=1;
                }
                else
                {
                    // A broken dial and the light behind the casting hand share the spell's phase.
                    float charge=pulse(float4(.51,1.64,2.03,3.03))+.69*pulse(float4(6.21,7.03,7.2,7.97));
                    float2 q=p-float2(332,376);
                    float angle=atan2(q.y,q.x+.0001);
                    float radius=length(q);
                    float sweep=angle-t;
                    float spoke=pow(saturate(.5+.5*cos(24*angle+2*t)),12);
                    float phase=.31+.69*pow(saturate(.5+.5*cos(3*sweep)),3);
                    float track=(ring(radius,172,1.08)+.55*ring(radius,181,.81))*phase;
                    track+=spoke*ring(radius,176,6.2)*.82;
                    float lightPulse=.105+.21*charge;
                    float2 orb=float2(454,286-28*charge);
                    float haze=soft(p,float2(338,368),float2(137,196));
                    float moon=soft(p,orb,float2(75,64));
                    float flare=spark(q-float2(cos(t),sin(t))*172,11);
                    float3 blue=float3(.155,.524,1);
                    light=blue*(haze*(.24+.13*charge)+moon*(.18+.49*charge)+track*lightPulse)
                         +float3(.63,.85,1)*(track*.044+flare*.78+ring(radius,170,7)*phase*.033);
                    alpha=haze*.22+moon*.09+.07*track+flare*.27;
                }
                float4 floorInk=texel*smoothstep(702.5,707,p.y);
                float4 air=float4(light*window+honey*.071*f, saturate(alpha*window+f*.047));
                return float4(floorInk.rgb*floorInk.a,floorInk.a)+air*(1-floorInk.a);
            }

            half4 frag(Pixel i) : SV_Target
            {
                float4 c=tex2D(_MainTex,i.uv);
                if(_Backdrop>.5) c=backdrop(i.uv,c);
                c.rgb*=i.color.rgb;
                if(_Locked>.5)
                {
                    float y=dot(c.rgb,float3(.2126,.7152,.0722))/max(c.a,.0001);
                    c.rgb=pow(max(y,0),.92)*.87*c.a;
                }
                c*=i.color.a;
                #ifdef UNITY_UI_CLIP_RECT
                    c*=UnityGet2DClipping(i.local,_ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                    clip(c.a-.001);
                #endif
                return c;
            }
            ENDCG
        }
    }
}
