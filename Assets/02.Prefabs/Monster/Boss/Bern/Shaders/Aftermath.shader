Shader "OZGL4/Knights/Bern/Aftermath"
{
    Properties
    {
        _Act("Burst kind",Float)=0
        _Age("Lifetime",Range(0,1))=0
        _Power("Radiance",Float)=1
        _Pulse("Impulse",Float)=0
        _Fire("Kindling",Float)=0
        _Arm("Seal",Float)=0
        _Span("Radius",Float)=1
    }
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent+4" "RenderType"="Transparent"}
        Pass
        {
            ZTest LEqual Cull Off ZWrite Off
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 4.5
            #pragma editor_sync_compilation
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/05.Art/Maps/Bern/Sanctum.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float _Act, _Age, _Power, _Pulse, _Fire, _Arm, _Span;
            CBUFFER_END

            struct Vtx
            {
                float3 positionOS:POSITION;
                float2 uv:TEXCOORD0;
                float4 seed:TEXCOORD1;
            };
            struct Point
            {
                float4 pos:SV_POSITION;
                float2 uv:TEXCOORD0;
                float4 tint:TEXCOORD1;
            };
            float rise(float s){s=saturate(s);return s*(2-s);}
            float3 palette(float accent, float heat)
            {
                float3 glacier=lerp(float3(.026,.244,1.16),float3(1.17,1.59,2.34),accent);
                float3 flame=lerp(float3(1.51,.092,.01),float3(2.18,1.23,.287),accent);
                return lerp(glacier,flame,heat);
            }
            Point Vert(Vtx i)
            {
                Point o;
                float4 seed=i.seed;
                float age=_Age;
                float2 p=i.uv*2-1;
                float3 center=TransformObjectToWorld(i.positionOS);
                float3 root=TransformObjectToWorld(float3(0,0,0));
                float4 tint=float4(1,1,1,1);
                float3 right=UNITY_MATRIX_V[0].xyz;
                float3 up=UNITY_MATRIX_V[1].xyz;
                if(_Act==1 || _Act==2)
                {
                    float offset=age-.098*seed.z;
                    float f=saturate(offset*(1.08+.48*seed.x));
                    float a=seed.x*87.213+_Arm;
                    float2 direction=float2(cos(a),sin(a));
                    float speed=lerp(.124,.94,seed.w);
                    float3 tangent=float3(direction.x,.33+1.74*seed.z,direction.y);
                    float h=4*f*(1-f);
                    float r=rise(f)*speed;
                    float3 at=float3(direction.x*r,h*(.083+.56*seed.z),direction.y*r);
                    // 초반 불티는 칼의 접선 또는 창끝을 따라 날고, 작은 조각만 뒤에 남는다.
                    if(_Act==1 && _Pulse!=0)
                    {
                        float3 dir=TransformObjectToWorldDir(float3(0,0,1));
                        float3 side=normalize(cross(float3(0,1,0),dir)+float3(.00001,0,0));
                        float3 radial=float3(direction.x,0,direction.y);
                        float3 spray=radial;
                        float lift=.17+.42*seed.z;
                        float j=seed.w*2-1;
                        float hang=.38;
                        if(_Pulse==1)
                        {
                            spray=dir*(seed.y>.18?.36+seed.x*.69:-.42)+radial*.235+side*.116*j;
                            lift=.066+.27*seed.z;
                        }
                        else if(_Pulse==2)
                        {
                            spray=dir*(.46+seed.w*.91)+radial*.196;
                            lift=.071+.215*seed.z;
                            hang=.289;
                        }
                        else if(_Pulse==3)
                        {
                            spray=dir*(.16+seed.y*.51)+side*j*(.44+seed.x*.57)+radial*.071;
                            lift=.163+.352*seed.z;
                        }
                        else if(_Pulse==4)
                        {
                            spray=radial*(.36+.429*seed.y)+dir*.116;
                            lift=.091+.323*seed.z;
                        }
                        else if(_Pulse==5)
                        {
                            spray=radial*(.16+.58*seed.y)+dir*.12;
                            lift=.21+.52*seed.z;
                            hang=.715;
                        }
                        else if(_Pulse==6)
                        {
                            spray=dir*(.13+.37*seed.y)+side*j*.682;
                            lift=.227+.445*seed.z;
                        }
                        float toss=4*lift;
                        at=spray*rise(f)+float3(0,toss*f*(1-f)-hang*f*f,0);
                        tangent=spray*(2-2*f)+float3(0,toss*(1-2*f)-2*hang*f,0);
                    }
                    float scale=_Span;
                    float fade=smoothstep(0,.026,offset)*smoothstep(0,.591,1-f);
                    if(_Act==1)
                    {
                        float3 motion=_Pulse!=0?tangent:float3(tangent.x*(1-f),tangent.y*(1-2*f),tangent.z*(1-f));
                        float2 v=float2(dot(right,motion),dot(up,motion));
                        float2 y=normalize(v+.00001);
                        float2 x=float2(-y.y,y.x);
                        float w=(.009+.011*seed.w)*(.6+.45*fade);
                        float2 axis=x*w*p.x+y*p.y*w*(1.52+seed.y*5.18)*(1.05-f*.9)*(_Pulse==1||_Pulse==2?1.32:1);
                        center=root+scale*(at+axis.x*right+axis.y*up);
                        tint=float4(palette(seed.z,_Fire)*fade,.0);
                    }
                    else
                    {
                        float3 stonePos=i.positionOS;
                        float turn=7.94*seed.y+f*6.2;
                        stonePos.xy=rot2(stonePos.xy,turn);
                        stonePos.xz=rot2(stonePos.xz,-3.52*seed.x-f*9.4);
                        center=root+scale*(at+stonePos*(.013+.068*seed.w*seed.y)*fade);
                        float facetLight=.09+.42*seed.y+.23*max(0,cos(turn));
                        float3 stone=lerp(float3(.022,.043,.129),float3(.21,.37,.57),i.uv.x)*facetLight;
                        tint=float4((stone+palette(.17,_Fire)*.42*exp(-6*f))*fade,fade);
                    }
                }
                if(_Act==4 && _Pulse>=2)
                {
                    float3 along=TransformObjectToWorldDir(float3(0,0,1));
                    float3 side=TransformObjectToWorldDir(float3(1,0,0));
                    center=root+side*(p.x*.86)+along*(p.y*(.5*_Span+.56));
                }
                else if(_Act==3||_Act==4)
                {
                    center=root+(right*p.x+up*p.y)*_Span;
                    if(_Act==3)
                    {
                        float3 axis=TransformObjectToWorldDir(float3(0,0,1));
                        float2 v=float2(dot(right,axis),dot(up,axis));
                        tint.xy=dot(v,v)<.0001?float2(1,0):normalize(v);
                    }
                }
                o.pos=TransformWorldToHClip(center);
                o.uv=i.uv;
                o.tint=tint;
                return o;
            }

            float4 Fracture(float2 p)
            {
                float f=saturate(_Age);
                float y=length(p);
                float a=atan2(p.y,p.x+.00004);
                float2 axis=rot2(p,.37*_Arm);
                float dust=noise2(axis*17+1.3*noise2(axis*7));
                float grain=noise2(axis*64);
                float w=max(.003,fwidth(y)*.65);
                float angle=a*1.902+.299*dust-.13*grain;
                float cutA=abs(frac(angle+.53)-.5)*max(.14,y)*.43;
                float cutB=abs(frac(angle*2.334+y*3.5)-.5)*max(.14,y)*.18;
                float cracks=min(cutA,max(cutB,.016-smoothstep(.063,.145,cutA)*.036));
                float veil=saturate(1.25-y*1.48+dust*.216);
                float reach=smoothstep(0,.115,rise(f*3.86)-y);
                float depth=(.48+grain*.76)*reach*veil*veil;
                float pale=exp(-cracks*107)*depth;
                float hot=cut(cracks,.001,w)*depth;
                float tail=pow(saturate(1-f),1.84);
                float scatter=abs(y+(.5-dust)*.086-rise(f*1.81)*.96);
                float splash=exp(-scatter*26)*(.24+dust*.84)*smoothstep(0,.16,1-y);
                float shock=exp(-scatter*73);
                float flash=exp(-y*4)*exp(-f*12);
                float3 cold=palette(.106,_Fire), light=palette(.94,_Fire);
                float3 dark=float3(.021,.041,.111);
                float core=hot*.93+pale*.87+splash*.46+flash;
                float opacity=saturate(depth*(.19+exp(-cracks*74)*1.8))*smoothstep(0,.45,1-f);
                float3 emission=cold*(core*tail*1.48+hot*.26*opacity)+light*(flash*1.31+shock*.17*tail*veil);
                // A dropped greatsword compresses the floor before the ring reaches the outer stones.
                if (_Pulse>.5)
                {
                    float front = .116+.817*rise(saturate((f-.023)*2.388));
                    float delta = y-front+(dust-.5)*.037;
                    float ripple = exp(-abs(delta)*41)+.39*exp(-abs(delta+.126)*27);
                    float edge = smoothstep(.005,.047,f)*(1-smoothstep(.191,.475,f));
                    float ribs = .706+.294*cos(6*a+.24*grain);
                    emission += edge*ripple*ribs*(cold*.623 + light*(.14+.31*grain));
                    emission += light*hot*exp(-f*4.7)*.416;
                }
                return float4(emission+dark*opacity,opacity*.89);
            }
            float4 Contact(float2 p,float2 direction)
            {
                float t=_Age;
                float2 q=rot2(p,_Arm+_Age*.483);
                float a=atan2(q.y,q.x+.00001);
                float d=length(q);
                float pulse=pow(saturate(1-t),2.68);
                float bloom=exp(-14*d*d);
                float core=exp(-58*d*d);
                float x=abs(q.x),y=abs(q.y);
                float star=exp(-51*x-1.99*y)+exp(-87*y-2.76*x);
                float ray=pow(saturate(.5+.5*cos(a*9+sin(a*17)*.98)),9)*bloom;
                float rim=exp(-72*abs(d-.647*rise(t*1.391)));
                float2 across=float2(dot(p,direction),dot(p,float2(-direction.y,direction.x)));
                float tipDash=exp(-abs(across.y)*89-abs(across.x)*2.8);
                float lens=exp(-abs(across.y)*24-abs(across.x)*3.3);
                float strikeLight=0;
                if(_Pulse==1 || _Pulse==2)
                {
                    strikeLight=(tipDash*1.61+lens*.44)*(1-smoothstep(.026,.61,t));
                    star*=.365;
                    rim*=.22;
                    bloom*=.652;
                }
                else if(_Pulse==3)
                {
                    // 압력을 받은 방패 면을 따라 짧은 반원 두 겹이 밀려 나간다.
                    float wave=length(across*float2(1.52,1));
                    float front=rise(saturate(t*1.74))*.722;
                    rim=exp(-94*abs(wave-front))+.53*exp(-111*abs(wave-front*.736));
                    rim*=1.52*smoothstep(-.211,.047,across.x);
                    strikeLight=exp(-58*abs(across.x)-2.4*abs(across.y))*.856;
                    star*=.45;
                }
                else if(_Pulse==4)
                {
                    strikeLight=1.23*exp(-55*abs(p.x)-3.86*abs(p.y))*saturate(1-3.7*t);
                    star*=.62;
                    bloom*=.452;
                    core*=.69;
                }
                else if(_Pulse==5)
                {
                    strikeLight=exp(-62*abs(d-.39*rise(saturate(t*2))))*.53;
                    star*=.72;
                }
                float v=exp(-8*d)*sin(PI*t);
                float3 light=palette(.88,_Fire)*((.89*star+1.1*core+ray*.45+strikeLight)*pulse+v);
                light+=palette(.01,_Fire)*(.314*bloom+.777*star+.337*rim)*pulse;
                return float4(light*smoothstep(0,.21,1-d),0);
            }
            // _Pulse - 2 is the actual front of the wave. Coordinates are in metres on the floor.
            float4 Fissure(float2 uv)
            {
                float2 p=float2(.86*uv.x,uv.y*(.5*_Span+.56)+.5*_Span);
                float front=saturate(_Pulse-2)*_Span;
                float elapsed=front-p.y;
                float x=abs(p.x);
                float aa=max(.007,fwidth(p.x)*.61);
                float grit=noise2(p*float2(24,31));
                float edge=smoothstep(0,.18,1-max(abs(uv.x),abs(uv.y)));
                float y=max(0,p.y);
                float level=noise2(float2(2.84*y,1.17))-.5;
                float crack=abs(p.x-level*.265-(noise2(float2(y*9.6,13))-.5)*.129);
                float scar=cut(crack,.014,aa)+.36*exp(-crack*18);
                float seed=abs(frac(p.y*2.37-abs(p.x)*1.68+level*.32+.102*grit)-.5);
                float veins=cut(seed,.027,max(.013,.5*fwidth(seed)))*exp(-x*4.68);
                float trail=smoothstep(-.041,.097,elapsed)*smoothstep(-.106,.065,p.y);
                float trace=trail*(.55+.66*grit)*exp(-max(elapsed,0)*.793);
                float swing=elapsed-x*x*.87;
                float lip=exp(-32*abs(swing))+.32*exp(-54*abs(swing-.184));
                float breaker=(lip+.46*exp(-6*abs(swing)))*smoothstep(.0,.45,.763-x);
                breaker*=smoothstep(-.086,.107,front)*(1-smoothstep(.185,.294,_Age));
                float radius=length(p);
                float flash=exp(-radius*6.3-15*_Age);
                float ring=exp(-40*abs(radius-.528*rise(6.5*_Age)))*exp(-10*_Age);
                float3 light=palette(.81,0)*(scar*.82*trace+.68*breaker+1.13*flash);
                light+=palette(.065,0)*((veins*2.05+.48*exp(-x*5.31))*trace+ring+breaker*.966);
                return float4(light*edge,0);
            }
            float4 Omen(float2 p)
            {
                float r=length(p);
                float t=_Age;
                float2 u=rot2(p,.4*t);
                float w=max(.004,fwidth(r));
                float ray=abs(r-.77);
                float2 leaves=fold(u,4);
                ray=min(ray,abs(facet(leaves-float2(.659,.0))-.093));
                float2 shards=fold(p,28);
                ray=min(ray,seg(shards,float2(.731,0),float2(.795,0)));
                ray=min(ray,abs(r-.46));
                float2 petals=fold(u,8);
                ray=min(ray,seg(petals,float2(.16,.0),float2(.43,.0)));
                float radius=.65*rise(1-t)+.177;
                float ring=exp(-21*abs(r-radius));
                float symbol=crest(p*1.961,(int)_Arm);
                float stroke=cut(ray,.0041,w);
                float icon=cut(symbol,-.001,w*1.54)*.613;
                float column=exp(-4.1*r);
                return float4(palette(.12,_Fire)*(stroke*.731+.63*icon+.41*ring+column*.42)+
                    palette(.71,_Fire)*(t*.219)*stroke,0);
            }
            half4 Frag(Point i):SV_Target
            {
                float2 p=i.uv*2-1;
                float4 val=i.tint;
                if(_Act==0)val=Fracture(p);
                else if(_Act==1)val.rgb*=pow(saturate(1-dot(p,p)),2.36)*1.98;
                else if(_Act==3)val=Contact(p,i.tint.xy);
                else if(_Act==4)
                {
                    if(_Pulse>=2)val=Fissure(p);
                    else val=Omen(p);
                }
                val.rgb*=_Power;
                val.a*=saturate(_Power);
                return val;
            }
            ENDHLSL
        }
    }
}
