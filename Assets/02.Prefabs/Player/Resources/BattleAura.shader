Shader "GameLab/Combat/BattleAura"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        ZWrite Off ZTest LEqual Cull Off Blend One One ColorMask RGB
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float4 _AuraDye, _AuraHigh, _AuraTune, _AuraOrigin;
        float4 _Spread; // 화면 중심 좌표와 시안 대비 투영 배율, 역배율
        CBUFFER_END
        #define ROLE ((int)_AuraTune.x)
        #define POWER _AuraTune.y
        #define CYCLE (_AuraTune.z / 3.6)
        #define DYE _AuraDye.rgb
        #define HIGH_TINT _AuraHigh.rgb

        float seedValue(float n) { return frac(n*.61803399+.112); }
        float squareOf(float x) { return x*x; }
        half3 glow(half3 c)
        {
            #if !defined(UNITY_COLORSPACE_GAMMA)
                c *= .39h + .78h*c;
            #endif
            return c * POWER;
        }

        struct Surface
        {
            float4 pos : SV_POSITION;
            float3 world : TEXCOORD0;
            half3 normal : TEXCOORD1;
        };
        Surface surfaceVertex(float4 p : POSITION, float3 n : NORMAL)
        {
            Surface o;
            o.world = TransformObjectToWorld(p.xyz);
            o.pos = TransformWorldToHClip(o.world);
            o.normal = TransformObjectToWorldNormal(n);
            return o;
        }
        half4 silhouette(Surface i) : SV_Target
        {
            half edge = saturate(1 - abs(dot(normalize(i.normal), GetWorldSpaceNormalizeViewDir(i.world))));
            float y = i.world.y - _AuraOrigin.y;
            float head = smoothstep(0, .24, y - (ROLE==6 ? -.14 : .16));
            float boots = 1 - smoothstep(-.61, -.28, y);
            return half4(edge*edge, 1 - head*.43, 1 - max(head*.46, boots*.57), 1);
        }

        struct Mote
        {
            float4 pos : SV_POSITION;
            float2 q : TEXCOORD0;
            half4 dye : COLOR;
            float3 shape : TEXCOORD1;
        };

        Mote pointVertex(uint vertexID : SV_VertexID)
        {
            uint n = vertexID/6;
            uint j = vertexID%6;
            float2 uv = float2((j==1||j==2||j==4)?1:-1, (j==2||j==4||j==5)?1:-1);
            float h = seedValue(n*3. + 1 + ROLE*4);
            float k = seedValue(n*5. + 1 + ROLE*2);
            float t = frac(CYCLE * (n%5==1 || ROLE==5 ? 2 : 1) + seedValue(n) + .131*ROLE);
            float height = lerp(-.685, .54, t) + .22*(h-.5);
            if (ROLE==6) height -= .163;
            if (ROLE==5) height += .04*sin(t*9 + k);
            float az = n*2.411 + ROLE*.49 + t*(.81+.39*k) + .091*sin(t*8+n);
            float radius = .274 + .184*k + .075*sin(n+t*3);
            if (ROLE==4) radius += .12;
            if (ROLE==6) radius += .056;
            float dx = radius*cos(az) + .05*sin(3.7*t+n);
            float dz = radius*.72*sin(az) + .01;
            float3 toward = SafeNormalize(UNITY_MATRIX_V[2].xyz * float3(1,0,1));
            float3 spot = _AuraOrigin.xyz + UNITY_MATRIX_V[0].xyz*dx + toward*dz + float3(0,height,0);
            float4 clip = TransformWorldToHClip(spot);
            float flare = .58 + .46*squareOf(.5+.5*cos(h*22+t*16));
            float r = (.68 + 1.09*pow(h,1.42))*(.85+.17*flare);
            if (n%6==0) r = max(r,1.32);
            float visibility = smoothstep(0,1,t*4.9)*smoothstep(0,1,(1-t)*3.81);
            float tint = ROLE==2 ? ((n==0||n==8) ? 1 : 0) : .06+.44*k*k;
            // 입자 중심 위치와 밝기는 유지하고, 빛무리와 별빛까지 포함한 사각형 전체를 축소한다.
            const float moteScale = .40;
            float size = r*15*_Spread.z*moteScale;
            clip.xy += uv*(2.0/_ScaledScreenParams.xy)*size*clip.w;
            Mote o;
            o.pos = clip;
            o.q = uv*(r*15);
            o.dye = half4(lerp(DYE,HIGH_TINT,tint), visibility*flare*1.02);
            o.shape = float3(t, n, r);
            return o;
        }

        float2 turn(float2 p, float a)
        {
            float sn, cs;
            sincos(a, sn, cs);
            return float2(p.x*cs-p.y*sn, p.x*sn+p.y*cs);
        }

        half4 pointFragment(Mote i) : SV_Target
        {
            float t = i.shape.x, r = i.shape.z;
            uint n = (uint)round(i.shape.y);
            float pulse = .5 + .5*sin(t*10.3 + n*3.);
            float d = dot(i.q, i.q)/(r*r);
            float haze = .084*exp(-d/144) + .34*exp(-d/20.25) + .58*exp(-d/4.62);
            haze *= 1 - smoothstep(130,225,d);
            float2 p = i.q * rsqrt(r*r + .19*squareOf(_Spread.w));
            float core = exp(-dot(p,p)*.96);
            float star = 0;
            if (n%6==0 || (ROLE==2 && n%8==2))
            {
                float2 a = abs(turn(p, ROLE==4 ? .54 : ROLE==6 ? .67 : .12));
                float2 ray = exp(-a*.34-a.yx*2);
                star = (ray.x+ray.y)*(.35+.65*pulse);
            }
            if (ROLE==5 || ROLE==3 || ROLE==6)
            {
                float2 k = turn(p,(ROLE==5 ? -.27 : ROLE==6 ? .51 : .085)+sin((float)n)*.13);
                k *= float2(1.3, ROLE==5 ? .34 : .63);
                core = max(core,exp(-dot(k,k)));
            }
            if (ROLE==4 && n%3==0)
            {
                float2 k = turn(p,t*3.5+n*.76);
                k.x += .27*k.y*k.y-.5;
                core = max(core, exp(-k.x*k.x-squareOf(k.y*.49)));
            }
            half3 hot = lerp(i.dye.rgb, half3(1,1,1), .83);
            half3 c = i.dye.rgb*(haze+.48*star) + hot*(core*1.31+star*.9);
            return half4(glow(c*(.88+.21*pulse)*i.dye.a), 0);
        }
        ENDHLSL

        Pass
        {
            Name "Silhouette"
            Blend Off ColorMask RGBA Offset -1, -1
            HLSLPROGRAM
            #pragma vertex surfaceVertex
            #pragma fragment silhouette
            ENDHLSL
        }
        Pass
        {
            Name "Motes"
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex pointVertex
            #pragma fragment pointFragment
            ENDHLSL
        }
        Pass
        {
            Name "Rim light"
            ZTest Always
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment composite
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            half4 sampleBody(float2 uv)
            {
                return SAMPLE_TEXTURE2D_X_LOD(_BlitTexture,sampler_LinearClamp,uv,0);
            }

            half4 composite(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 uv = i.texcoord;
                half4 body = sampleBody(uv);
                float2 xy = i.positionCS.xy;
                #if UNITY_UV_STARTS_AT_TOP
                    if (_ProjectionParams.x > 0) xy.y = _ScaledScreenParams.y-xy.y;
                #endif
                float2 p = (xy-_Spread.xy)*_Spread.w;
                float2 texel = 1.0/_ScaledScreenParams.xy;
                // 가까운 윤곽과 넓은 잔광을 같은 마스크에서 읽는다.
                float close = body.a*.2, wide = body.a*.1;
                [unroll] for (int k=0;k<8;k++)
                {
                    float sn,cs;
                    sincos(k*.78539816,sn,cs);
                    float2 d = texel * float2(cs,sn);
                    close += sampleBody(uv+d*max(1.,2.9*_Spread.z)).a*.1;
                    wide += sampleBody(uv+d*_Spread.z*10.5).a*.061;
                    wide += sampleBody(uv+texel*float2(cs*.924-sn*.383,cs*.383+sn*.924)*_Spread.z*21.7).a*.038;
                    wide += sampleBody(uv+d*_Spread.z*36.).a*.0135;
                }
                if (wide+close+body.a==0) return 0;
                float edge = saturate(2.02*(1-close))*body.a;
                float beat = CYCLE * 6.2831853;
                float elev = p.y*.019 + (ROLE==6 ? 1 : 0) + p.x*.0066;
                float band = .5+.5*cos(elev-beat+.69*sin(p.x*.019+elev*.49+beat));
                float ray = pow(band,7.);
                float b = .5+.5*sin(elev*1.74-beat*2.+p.x*.021);
                float pulse = (.32+.43*band+.72*ray)*(.82+.21*b);
                float warmth = ROLE==2 ? .085 : ROLE==3 ? .49 : .25;
                half3 color = lerp(DYE,HIGH_TINT,warmth*b*b);
                float fall = (.16+.84*smoothstep(-217,-100,p.y))*(1-.64*smoothstep(72,180,p.y));
                fall *= lerp(1,body.b,body.a)*(.51+.49*smoothstep(-170,-81,p.y));
                if (ROLE==2) fall *= .33+.67*smoothstep(-180,-82,p.y);
                fall *= (1-.27*smoothstep(41,107,p.y))*(.60+.4*smoothstep(-192,-98,p.y));
                float satin = (.05+.31*pow(saturate(body.r),.85))*(.5+.5*b);
                float accent = smoothstep(.33,.72,body.r)*(.33+.67*ray)*.88;
                float surface = (.24*edge+.264*edge*edge+.22*accent+.99*satin+ray*ray*.062+.038)*body.a;
                surface *= body.g*pulse;
                float spill = (1-body.a)*(.375*close+.48*pow(saturate(wide),.82))*pulse;
                float soft = .058*(1-wide)*body.a*(.6+band);
                float glint = pow(saturate(edge*.62+body.r*.56+ray*.25),4.)*ray*.66*body.a*body.g;
                half3 light = color*(surface+spill+soft)+glint*lerp(half3(1,1,1),HIGH_TINT,.42);
                float boost = 1 + .15*(min(_Spread.w,3.)-1);
                return half4(glow(light*(.56*fall*boost)),0);
            }
            ENDHLSL
        }
    }
}
