Shader "GameLab/UI/Bern Vigil"
{
    Properties
    {
        [PerRendererData] _MainTex ("Chapel", 2D) = "white" {}
        _Moment ("Seconds", Float) = 1.6
        _Resolve ("Answer", Range(0,1)) = 0
        _Veil ("Veil", Range(0,1)) = 0
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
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
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float _Moment, _Resolve, _Veil;
            struct Vertex { float4 p : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Vary { float4 clip : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };

            Vary vert(Vertex i)
            {
                Vary o;
                o.clip = UnityObjectToClipPos(i.p);
                o.uv = float2(i.uv.x,1-i.uv.y);
                o.color = i.color;
                return o;
            }

            float fall(float2 d, float2 radius)
            {
                float2 v = d / radius;
                return exp2(-dot(v,v));
            }

            // Each fragment samples one cell per particle layer.
            float motes(float2 p, float t, float cell, float size)
            {
                float2 a = (p + float2(-t * 5, t * 22)) / cell;
                float2 id = floor(a);
                float3 n = frac(float3(id.x,id.y,id.x)*float3(.1031,.11369,.13787));
                n += dot(n, n.yzx + 19.19);
                n = frac((n.xxy+n.yzz)*n.zyx);
                float2 delta = frac(a) - (.24 + .52*n.xy);
                delta.x += .1 * sin(t*1.6 + n.z*20);
                delta *= cell;
                float pulse = saturate(.58 + .52 * sin(t*(1.1+n.x) + n.y*42));
                return fall(delta, float2(size, size * 1.44)) * pulse * (.24 + .76*n.z);
            }

            half4 frag(Vary i) : SV_Target
            {
                // Only fade the axis that has margins. Keep 16:9 untouched and
                // stop the reflection at the stone column, before it repeats the hand.
                float2 ratio = _ScreenParams.xy / _ScreenParams.yx * float2(9.0/16,16.0/9);
                float2 room = saturate((ratio - 1) * 16);
                float2 extent = abs(i.uv - .5) - .5;
                float2 rim = room * smoothstep(float2(-.036,-.056), float2(.042,.036), extent);
                float2 uv = 1 - abs(1 - abs(i.uv));
                float2 p = uv*float2(1672,941);
                float t = _Moment, vow = _Resolve;
                float3 c = tex2D(_MainTex, float2(uv.x,1-uv.y)).rgb;
                float2 h = p - float2(1256,252);
                float breath = .52 + .32*sin(t*2.94) + .11*sin(t*6.18+1.2) + .05*sin(t*11.2);
                float edge = smoothstep(110,870,p.x);

                // The gorget reflects the flame. Its bright core and blue threads ascend separately.
                float3 blue = float3(.052,.35,1);
                float halo = fall(h, float2(97,118));
                c += halo*blue*(.095*breath + .148*vow);
                [branch] if (abs(h.x)<230 && h.y<125)
                {
                    float up = -h.y;
                    float flame = saturate((up+42)/196);
                    float height = smoothstep(-48,-16,up)*(1-smoothstep(60+12*breath,182+26*vow,up));
                    float x = h.x - flame*flame*42 + sin(t*3.9 - up*.063)*(3+flame*7);
                    float v = x + 4*sin(t*4 - up*.10 + sin(t*3+up*.014));
                    float tongues = exp2(-v*v/96) + .38*exp2(-.043*(v-14)*(v-14));
                    float stream = .52 + .48*sin(t*5.94 - up*.061 - x*.052 + 1.1*sin(up*.045-t*4));
                    c += height*tongues*(.055+stream*.32+.07*vow)*float3(.32,.79,1);
                    float sparks = motes(h,t*2.15,43,1.04) + .18*motes(h,t*1.34,55,2.67);
                    c += sparks*float3(.63,.92,1)*fall(h+float2(-18,88),float2(90,123))*(1+vow)*2.1;
                    c += blue * fall(h-float2(25,55),float2(87,18))*c.b*(.16*breath+.24*vow);
                }

                // Highlights on the planted sword follow the physical blade and guard.
                [branch] if (p.x>862 && p.x<1220 && p.y>501)
                {
                    float2 s = p - float2(1052,610);
                    float travel = frac(.182*t + .14) * 960 - 196;
                    float stripe = s.y - travel - s.x*.27;
                    float flash = exp2(-stripe*stripe/260);
                    float spine = s.x - 3 - .015*s.y;
                    float sword = smoothstep(12,32,s.y)*exp2(-spine*spine/3.8);
                    float catchLight = fall(float2(s.x-4,stripe), float2(22,3.5));
                    c += float3(.45,.8,1) * ((.47*flash+.105*vow) * sword + .20*catchLight);
                    c += float3(.11,.48,.94)*fall(s, float2(125,12)) * (.22*vow+.05*breath);
                }

                float f1 = .9+.13*sin(t*5.91)+.08*sin(t*13.5);
                float f2 = .88+.14*sin(t*7.7+1)+.06*sin(t*15);
                float candles = f1*fall(p-float2(822,748),float2(20,29)) +
                    f2*fall(p-float2(867,736),float2(21,26));
                c += float3(1,.44,.135)*candles*.103;
                c += blue*.035*fall(p-float2(1374,85),float2(246,84))*(.7+.3*sin(t*1.22));
                c += float3(.17,.46,.95)*motes(p,t*.52,105,1.12)*edge*.48;
                float fade = max(rim.x,rim.y);
                float vignette = saturate((length((i.uv-.5)*float2(1.13,.96))-.41)*1.35);
                c *= 1-.43*vignette;
                c = lerp(c,float3(.0012,.003,.007),fade);
                c = lerp(c,float3(.0008,.002,.005),saturate(_Veil));
                return half4(c,1)*i.color;
            }
            ENDCG
        }
    }
}

