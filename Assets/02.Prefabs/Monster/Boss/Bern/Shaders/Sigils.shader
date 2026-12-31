Shader "OZGL4/Knights/Bern/Sigils"
{
    Properties
    {
        [HDR] _Blue("Indigo",Color)=(.025,.34,1.29,1)
        [HDR] _Ice("Silver",Color)=(.63,1.15,1.87,1)
        _Age("Clock",Float)=0
        _Power("Intensity",Float)=1
        _Act("Form",Float)=0
        _Arm("Crest",Float)=0
        _Pulse("Pulse",Float)=0
        _Ascend("Second phase",Float)=0
        _Fire("Mana spent",Float)=0
        _Span("Length",Float)=1
        [HideInInspector] _Scatter("Fracture",Range(0,1))=0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+2" }
        Pass
        {
            Cull Off ZWrite Off ZTest LEqual Blend One One
            ColorMask RGB
            HLSLPROGRAM
            #pragma target 4.5
            #pragma editor_sync_compilation
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/05.Art/Maps/Bern/Sanctum.hlsl"

            CBUFFER_START(UnityPerMaterial)
            float4 _Blue, _Ice;
            float _Age, _Power, _Act, _Arm, _Pulse, _Ascend, _Fire, _Span, _Scatter;
            CBUFFER_END

            struct A
            {
                float3 p:POSITION;
                float2 uv:TEXCOORD0;
                float4 seed:TEXCOORD1;
            };
            struct V
            {
                float4 pos:SV_POSITION;
                float2 uv:TEXCOORD0;
                float4 data:TEXCOORD1;
            };

            V Vert(A i)
            {
                V o;
                o.uv=i.uv;
                o.data=i.seed;
                float2 q=i.uv*2-1;
                float t=_Age;
                float3 p=i.p;
                float3 center=TransformObjectToWorld(p);
                float3 right=UNITY_MATRIX_V[0].xyz;
                float3 up=UNITY_MATRIX_V[1].xyz;
                float scale=length(GetObjectToWorldMatrix()._m00_m10_m20);
                if(_Act==1)
                {
                    // The dust spirals around the weapon, with its parallax measured in world space.
                    float k=i.seed.x;
                    float travel=frac((t-.343*_Scatter)*i.seed.y+k);
                    float radius=(.123+.17*i.seed.w)*sin(PI*travel);
                    float theta=k*57.7+travel*5.6;
                    float3 ring=float3(sin(theta)*radius,(travel-.1)*_Span,cos(theta)*radius);
                    center=TransformObjectToWorld(ring);
                    float speed=smoothstep(0,.21,travel)*smoothstep(0,.5,1-travel);
                    speed*=.67+.31*cos(11*travel+k);
                    float2 size=float2(.028,.074)*i.seed.z*(1+_Pulse*.34);
                    float spin=.83*cos(theta);
                    // Existing embers leave the blade at impact. Their paths are independent of its fall.
                    if(_Scatter>0)
                    {
                        float u=_Scatter;
                        float burst=1-(1-u)*(1-u);
                        float a=k*39.7+_Arm*1.61;
                        float3 v=right*cos(a)+up*sin(a)+UNITY_MATRIX_V[2].xyz*(i.seed.y-.64);
                        center+=v*burst*(.38+.59*i.seed.w);
                        center.y+=u*(.79-1.24*u);
                        spin=1.570796+a+u*(i.seed.w-.5)*6.41;
                        float scatter=smoothstep(0,.206,u);
                        size*=1+scatter*float2(.146,.657)*(1-u);
                        speed=lerp(speed,1.23-.52*k,scatter)*(1-smoothstep(.61,.998,u));
                    }
                    float2 axis=rot2(q*size,spin);
                    center+=scale*(right*axis.x+up*axis.y);
                    o.data.w=speed;
                }
                else if(_Act==3)
                {
                    float curl=t*1.96+_Arm*1.69;
                    float strand=i.seed.x;
                    float f=i.uv.y;
                    float angle=curl+strand*PI*.645+f*5.13;
                    float r=(.063+sin(PI*f)*.23)*(.84+.18*sin(f*9+t+strand));
                    float3 d=float3(cos(angle),0,sin(angle));
                    float3 at=d*(r+q.x*(.014+.015*i.seed.y));
                    at.y=f*_Span;
                    center=TransformObjectToWorld(at);
                }
                else if(_Act==4||_Act==5||_Act==7)
                {
                    center=TransformObjectToWorld(float3(0,0,0));
                    center+=scale*(right*q.x+up*q.y);
                }
                else if(_Act==6)
                {
                    float3 axis=normalize(GetObjectToWorldMatrix()._m01_m11_m21);
                    center=TransformObjectToWorld(float3(0,i.uv.y*_Span,0));
                    float3 at=GetWorldSpaceNormalizeViewDir(center);
                    float3 outwards=cross(at,axis);
                    outwards=lerp(right,outwards,smoothstep(.008,.14,dot(outwards,outwards)));
                    center+=normalize(outwards)*q.x*scale;
                }
                o.pos=TransformWorldToHClip(center);
                return o;
            }

            float2 SwordTrail(float2 uv)
            {
                float y=uv.x;
                float t=uv.y;
                float start=smoothstep(0,.51,y);
                float end=1-smoothstep(.12,1,t);
                float grain=noise2(float2(t*2.7-_Age,y*37.1));
                float flow=noise2(float2(t*7.3+12.6,y*19.3));
                float skirt=.115*t*t+.052*t*grain;
                float cap=y+skirt;
                float veil=1-smoothstep(.875,.988,cap);
                float ray=exp(-27*abs(1-cap-.097));
                float wire=exp(-122*abs(1-cap-.097));
                float curl=exp(-81*abs(1-cap-.159-.038*t*flow));
                float cutout=1-smoothstep(.012,.204,t-(1-y)*.33);
                float ribbons=pow(saturate(.5+.5*cos(y*102+4.3*flow-4.3*t)),7);
                float plasma=(.14+.47*y+.25*ribbons)*(.5+flow*.44)*veil*(.54+.63*grain);
                return float2(plasma+ray*1.27+curl*.20,(wire*.94+ray*.36+.18*curl+cutout*.68)*(.81+.37*grain))*end*start;
            }

            float2 GraveSeal(float2 p)
            {
                float r=length(p);
                float antialias=max(fwidth(r)*.68,.003);
                float t=_Age;
                float2 f=fold(rot2(p,-t*.238),4);
                float2 b=fold(rot2(p,-t*.238),16);
                float3 dists=abs(r-float3(.379,.632,.687));
                float d=min(min(dists.y,dists.z),dists.x);
                d=min(d,abs(facet((f-float2(.69,0)).yx)-.097));
                d=min(d,seg(b,float2(.747,0),float2(.691,0)));
                d=min(d,max(.38-r,abs(length(f-float2(.43,.39))-.39)));
                d=max(d,r-.84);
                float arm=crest(p*1.92,(int)_Arm);
                float ink=cut(d,.004,antialias)+.42*cut(arm,.001,antialias);
                float glow=exp(-19*d)*.32;
                float fall=pow(saturate(1-r*r),3);
                float flash=exp(-31*abs(.85*_Pulse-r))*_Pulse;
                return float2(.185*fall+glow+ink*.51+flash,.098*ink+.14*flash);
            }

            float2 OrbGlow(float2 p)
            {
                float t=_Age;
                float r=length(p);
                float a=atan2(p.y,p.x+.0001);
                float v=noise2(p*4.13-t*float2(.66,.83));
                float n=noise2(p*9.73+v*2.16-t*.53);
                float ring=.325+.055*sin(a*4-t*3.31)+.083*n;
                float band=exp(-37*abs(r-ring))*(.227+.78*v);
                float fragments=exp(-32*abs(r-ring-.13))*pow(saturate(n),2);
                float core=exp(-21*r*r);
                float edge=pow(saturate(1-r),2);
                float flame=smoothstep(.13,.61,n)*exp(-7*r*r);
                float light=core+flame*.57+.39*band+.41*fragments+.61*edge;
                return float2(light,core*(.67+v*.53)+band*.176);
            }

            // The four sparks resolve into the same arms sewn on the banners.
            // Their core thins out before the crest opens, keeping the weapon legible.
            float3 Farewell(float2 p)
            {
                float reveal = saturate(_Pulse);
                float r = length(p);
                float aa = max(.003, .705 * fwidth(r));
                float2 orb = OrbGlow(p);
                float dissolve = 1 - smoothstep(.12, .91, reveal);
                float3 hue = _Blue.rgb * orb.x + _Ice.rgb * orb.y;
                float theta = atan2(p.x, p.y + .00001);
                float roll = .29 * _Age + .61 * _Arm;
                float ring = abs(r - .724);
                float f = abs(sin(theta * 2 + roll));
                float arc = cut(ring, .009, aa) * smoothstep(.093, .39, f);
                float inscribe = smoothstep(.05, .74, reveal) * smoothstep(-.21, .115, reveal - r * .68);
                float2 lancet = fold(rot2(p, -.23 * _Age), 4);
                float kite = abs(facet((lancet - float2(.723, 0)).yx) - .057);
                float fleck = cut(kite, .013, aa);
                float etch = crest(p * 1.266, (int)_Arm);
                float fill = cut(etch, .011, aa * 1.14);
                float nimbus = exp(-17 * abs(etch));
                float feather = exp(-29 * ring) * (.19 + .23 * f);
                float shell = (arc * .55 + fleck) * inscribe;
                float accent = smoothstep(.66, .991, reveal);
                float3 emblem = lerp(_Ice.rgb, float3(1.79, 1.444, .952), accent);
                float3 rim = _Blue.rgb * (feather + .25*nimbus + .168*exp(-2.8*r*r));
                float3 enamel = emblem * fill + _Ice.rgb * shell;
                float twinkle = exp(-59 * abs(r - .71 * reveal)) * .375;
                float edge = 1 - smoothstep(.76, .995, r);
                return edge * (hue * dissolve + reveal * (rim + enamel + _Ice.rgb * twinkle));
            }

            half4 Frag(V i):SV_Target
            {
                float2 p=i.uv*2-1;
                float2 light=0;
                float t=_Age;
                if(_Act==7)return half4(Farewell(p)*_Power, 0);
                if(_Act==0)light=SwordTrail(i.uv);
                else if(_Act==1)
                {
                    float d=facet(p);
                    float hot=cut(d,.156,.083);
                    light=float2(exp(-5.4*dot(p,p))+.65*hot,hot);
                    light*=i.data.w;
                }
                else if(_Act==2)light=GraveSeal(p);
                else if(_Act==3)
                {
                    float root=sin(PI*i.uv.y);
                    float s=frac(i.uv.y-.23*t+i.data.x*.36);
                    float x=exp(-3.9*abs(p.x))*(.138+.87*sin(PI*s));
                    light=float2(.44*x,.235*x*x)*root;
                }
                else if(_Act==4)light=OrbGlow(p);
                else if(_Act==5)
                {
                    float2 q=rot2(p,.472+.28*sin(t+_Arm));
                    float f=saturate(1-length(q));
                    float core=exp(-69*dot(q,q));
                    float rays=exp(-84*min(abs(q.x),abs(q.y)))*f;
                    float star=core+(.25+.74*_Pulse)*rays;
                    light=float2(.382*f*f+.331*core+.43*rays,star);
                }
                else
                {
                    float along=i.uv.y;
                    float x=abs(p.x);
                    float wave=pow(saturate(1-abs(frac(t*.76+_Arm)-along)*6.6),1.7);
                    float shine=noise2(float2(t*1.03+x*.22,along*12.5-t*.65));
                    float edge=exp(-35*abs(x-.114-.23*shine));
                    float trace=exp(-x*x*5)*(.411+shine*.312+wave*.91);
                    light=float2(trace+.24*edge,.09*edge+.07*trace);
                    light*=smoothstep(.014,.13,along)*smoothstep(0,.17,1-along);
                }
                float3 blue=lerp(_Blue.rgb,float3(1.94,.154,.025),_Fire);
                float3 ice=lerp(_Ice.rgb,float3(2.19,.84,.23),_Fire);
                float3 color=blue*light.x+ice*light.y;
                return half4(color*_Power*(1+_Ascend*.14),0);
            }
            ENDHLSL
        }
    }
}
