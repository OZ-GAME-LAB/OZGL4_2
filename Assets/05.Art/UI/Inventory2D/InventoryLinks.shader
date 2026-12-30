Shader "GameLab/UI/InventoryLinks"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite",2D)="white"{}
        [HideInInspector] _Flight("Flight",Vector)=(0,0,0,0)
        [HideInInspector] _GateSpec("Gate",Vector)=(0,0,0,0)
        [HideInInspector] _PulseSpec("Pulse",Vector)=(0,0,0,0)
        [HideInInspector] _BowTint("Bow tile light",Float)=0.80
        _StencilComp("Stencil Comparison",Float)=8
        _Stencil("Stencil ID",Float)=0
        _StencilOp("Stencil Operation",Float)=0
        _StencilWriteMask("Stencil Write Mask",Float)=255
        _StencilReadMask("Stencil Read Mask",Float)=255
        _ColorMask("Color Mask",Float)=15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip("Alpha Clip",Float)=0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "CanUseSpriteAtlas"="True" }
        Stencil { Ref [_Stencil] Comp [_StencilComp] Pass [_StencilOp] ReadMask [_StencilReadMask] WriteMask [_StencilWriteMask] }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend One OneMinusSrcAlpha
        ColorMask [_ColorMask]
        Pass
        {
            CGPROGRAM
            #pragma editor_sync_compilation
            #pragma multi_compile_local _ BAG_FLIGHT BAG_RELAY BAG_WIND
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            struct V { float4 vertex:POSITION; float4 color:COLOR; float4 uv:TEXCOORD0; float4 relay:TEXCOORD1; };
            struct F { float4 pos:SV_POSITION; half4 color:COLOR; float4 uv:TEXCOORD0; float2 local:TEXCOORD1; float4 relay:TEXCOORD2; };
            float4 _ClipRect;
            F vert(V v)
            {
                F o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.color=v.color;
                o.uv=v.uv;
                o.relay=v.relay;
                o.local=v.vertex.xy;
                return o;
            }

            float3 shade(float3 c)
            {
                #ifdef UNITY_COLORSPACE_GAMMA
                return c;
                #else
                return GammaToLinearSpace(c);
                #endif
            }

            #if defined(BAG_FLIGHT)
            #include "BattleShot.hlsl"
            #elif defined(BAG_RELAY)
            #include "BattleRelay.hlsl"
            #elif defined(BAG_WIND)
            // 활의 칸, 깃, 번호판은 같은 피치로 그린다. 광원은 가방의 보석 연결과 같은 청옥과 황동이다.
            float _BowTint;
            float bowEdge(float r,float aa) { return 1-smoothstep(-aa,aa,r); }
            float bowCut(float2 q,float edge,float bevel)
            {
                return max(max(q.x,q.y)-edge,(q.x+q.y-2*edge+bevel)*.707107);
            }
            half4 frag(F i):SV_Target
            {
                float2 p=i.uv.xy;
                float2 q=abs(p);
                float phase=i.uv.z;
                float kind=i.uv.w;
                float aa=clamp(fwidth(p.x)*.58,.5,1.25);
                float sweep=exp2(-phase*phase*4.8);
                float3 mint=shade(float3(.30,.86,.76));
                float3 ice=shade(float3(.81,1,.925));
                float3 gold=shade(float3(1,.78,.42));
                float3 amber=shade(float3(.60,.34,.145));
                float3 ivory=shade(float3(1,.948,.78));
                float3 leather=shade(float3(.104,.062,.052));
                float3 color=0;
                float alpha=0;
                if(kind<1.5)
                {
                    // 빈칸 안쪽 가죽이 비치는 색유리. 모서리는 기존 장비 슬롯과 같이 짧게 끊는다.
                    float d=bowCut(q,29.6,6.2);
                    float inside=bowEdge(d,aa);
                    float rim=bowEdge(abs(d+.38)-.55,aa);
                    float corner=smoothstep(32,49,q.x+q.y);
                    float glint=exp2(-.049*(p.x+p.y*.68-38*phase)*(p.x+p.y*.68-38*phase))*sweep;
                    float plane=exp2(-.0023*dot(p,p));
                    float under=inside*(.037+.138*plane+.046*sweep)+.022*exp2(-.092*d*d);
                    float lip=bowEdge(abs(d+3.4)-.48,aa)*smoothstep(41,46,q.x+q.y);
                    float3 trim=lerp(mint,ice,.38+.3*corner);
                    color=mint*under*_BowTint+trim*rim*(.115+.28*corner+.095*sweep)+ice*glint*(.043+.27*rim);
                    color+=lerp(mint,gold,kind)*lip*.43;
                    alpha=inside*.09+rim*.18;
                }
                else if(kind<3.5)
                {
                    // 각 칸 경계의 화살깃. 칸 중앙의 숫자판 아래로 들어가고, 통과하는 장치는 가리지 않는다.
                    float t=phase-p.x/68;
                    float sparkle=exp2(-t*t*24);
                    float core=bowEdge(q.y-.78,aa);
                    float shadow=bowEdge(abs(p.y+1)-1.65,aa);
                    float mist=exp2(-.053*p.y*p.y);
                    float x=p.x-1.35;
                    float tip=max((x+1.27*q.y-5.75)*.62,(-x-.53*q.y-1.13)*.88);
                    float edge=bowEdge(tip-1,aa);
                    float body=bowEdge(tip,aa);
                    float light=smoothstep(-.72,.72,p.y);
                    float3 metal=lerp(amber,ivory,.18+.66*light);
                    float3 thread=lerp(mint,ivory,.48+.39*sparkle);
                    color=mint*(.108+.22*sparkle)*mist+thread*core*(.77+.2*sparkle);
                    alpha=max(shadow*.62,core*.81);
                    color=lerp(color,leather,edge*.94);
                    color=lerp(color,metal,body)+gold*body*sparkle*.31;
                    alpha=max(alpha,edge);
                    color+=ivory*sparkle*.49*exp2(-.28*p.y*p.y);
                    if(kind>2.5){color*=.66;alpha*=.65;}
                }
                else if(kind<5.5)
                {
                    // 번호판의 얇은 테와 중앙 음영을 분리해 가는 글자 뒤로 빛이 지나가지 않게 한다.
                    float last=kind-4;
                    float r=length(p);
                    float radius=lerp(13.75,21.1,last);
                    float dist=r-radius;
                    float shell=bowEdge(dist-1.05,aa);
                    float band=bowEdge(abs(dist+.38)-.84,aa);
                    float face=bowEdge(dist+1.48,aa);
                    float inner=bowEdge(abs(dist+2.83)-.38,aa);
                    float slope=(p.y-.54*p.x)/radius;
                    float glint=exp2(-.118*(p.x+.56*p.y-34*phase)*(p.x+.56*p.y-34*phase))*sweep;
                    float3 rim=lerp(mint,gold,last);
                    float3 pale=lerp(ice,ivory,last);
                    float3 bezel=lerp(rim*.46,pale,.12+.78*saturate(.5+.49*slope));
                    float3 bed=lerp(shade(float3(.035,.139,.151)),shade(float3(.075,.29,.27)),saturate(.44+.56*slope));
                    bed*=1-last*.17;
                    color=lerp(leather*shell,bed,face);
                    color=lerp(color,bezel,band)+rim*(.14+.13*sweep)*inner;
                    color+=pale*band*(glint*.69+sweep*.13);
                    color+=rim*(.108+.141*sweep)*exp2(-.045*dist*dist)*(1-face);
                    alpha=shell*.985;
                    if(last>.5)
                    {
                        float pin=abs(q.y-radius)+q.x*.86;
                        color=lerp(color,leather,bowEdge(pin-4.35,aa));
                        color=lerp(color,lerp(amber,ivory,saturate(.74-.15*p.x)),bowEdge(pin-3.18,aa));
                        alpha=max(alpha,bowEdge(pin-4.35,aa));
                    }
                }
                else
                {
                    float d=bowCut(float2(q.x,q.y+10),22,4.5);
                    alpha=.95*bowEdge(d-.88,aa);
                    color=leather*alpha+lerp(amber,gold,.29)*bowEdge(abs(d+.55)-.62,aa);
                }
                half4 result=half4(color,alpha)*i.color.a;
                #ifdef UNITY_UI_CLIP_RECT
                result*=UnityGet2DClipping(i.local,_ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                clip(result.a-.001);
                #endif
                return result;
            }
            #else
            half4 contact(float2 p, float t, float distant)
            {
                // The metal lip stays readable at the peak of the one-shot reflection.
                float appear=smoothstep(0,.23,t);
                float pulse=smoothstep(.02,.41,t)*(1-smoothstep(.41,1,t));
                float2 q=abs(p);
                float r=q.x+q.y*.78;
                float aa=clamp(fwidth(r)*.43,.38,1.0);
                float cover=1-smoothstep(5.14-aa,5.14+aa,r);
                float rim=1-smoothstep(4.60-aa,4.60+aa,r);
                float inset=1-smoothstep(3.31-aa,3.31+aa,r);
                float stone=1-smoothstep(2.64-aa,2.64+aa,r);
                float bevel=saturate(.50+.12*p.y-.09*p.x);
                float band=exp2(-.8*(r-4.16)*(r-4.16));
                float3 metal=lerp(shade(float3(.49,.30,.13)),shade(float3(1,.86,.57)),.15+.83*bevel);
                float3 bezel=lerp(shade(float3(.17,.087,.048)),metal*(.56+.44*band),rim*(1-inset));
                float facet=saturate(.73-.27*p.y-.14*p.x);
                float3 jewel=lerp(shade(float3(.12,.53,.49)),shade(float3(.58,.96,.84)),facet);
                float3 mint=shade(float3(.32,.81,.74));
                float3 pearl=shade(float3(1,.93,.76));
                float2 reflection=p-float2(-.55,.8);
                jewel+=pearl*(.37+.31*pulse)*exp2(-1.22*dot(reflection,reflection));
                float3 light=lerp(bezel,jewel,stone)*cover;
                // Soft pool on the leather, with a narrow catchlight along the seam.
                float pool=exp2(-.022*p.x*p.x-.0059*p.y*p.y);
                float seam=exp2(-.76*p.x*p.x-.009*p.y*p.y);
                float pins=exp2(-1.8*p.x*p.x-1.75*(q.y-8)*(q.y-8));
                light+=mint*(pool*(.115+.23*pulse)+seam*(.4+.37*pulse))*(1-.98*cover);
                light+=lerp(mint,pearl,.28)*pins*.62;
                float x=p.x-(1-distant)*10*(smoothstep(.08,.79,t)-.5);
                light+=pulse*(mint*.28*exp2(-.13*x*x-.04*p.y*p.y)+
                    pearl*.33*exp2(-2.8*p.y*p.y-.054*x*x));
                float visible=appear*(1-smoothstep(24,32,max(q.x,q.y)));
                visible*=lerp(1,.93*(1-smoothstep(2.5,5,p.x)),distant);
                return half4(light*visible,cover*visible);
            }

            half4 sweep(float4 uv)
            {
                float t=saturate((uv.z-.075)/.925);
                float head=t*(1.18+.22*(1-t));
                float d=head-frac(uv.x);
                float tail=smoothstep(-.019,.007,d)*(1-smoothstep(.0,.187,d));
                float peak=exp2(-1950*d*d);
                float y=uv.y*uv.y;
                float filament=exp2(-24*y);
                float3 tint=uv.w<2.5?shade(float3(.48,.84,.78)):shade(float3(.97,.78,.51));
                float3 light=tint*(.55*tail+.22*peak)*(filament+.09*exp2(-3.8*y));
                light+=shade(float3(1,.96,.83))*.32*peak*filament;
                float fade=smoothstep(0,.08,t)*(1-smoothstep(.91,1,t));
                return half4(light*fade,0);
            }

            half4 rise(float2 p, float strength)
            {
                float x=abs(p.x);
                float y=p.y+x*.58;
                float taper=1-smoothstep(5.5,7.1,x);
                float crest=(1-smoothstep(.65,1.75,abs(y-4.6)))*taper;
                float lower=(1-smoothstep(.5,1.5,abs(y+.2)))*taper;
                float backing=(1-smoothstep(1.7,3.3,min(abs(y-4.6),abs(y+.2))))*(1-smoothstep(6.3,8.9,x));
                float bloom=exp2(-.031*dot(p,p));
                float3 metal=lerp(shade(float3(1,.75,.31)),shade(float3(1,.985,.8)),exp2(-.1*x*x));
                float3 rgb=metal*(crest+.7*lower)+shade(float3(1,.59,.22))*.23*bloom;
                return half4(rgb,backing*.85)*strength;
            }

            half4 glint(float4 uv)
            {
                float t=uv.z;
                float2 p=uv.xy;
                float life=smoothstep(0,.18,t)*(1-smoothstep(.22,1,t));
                float2 d=abs(p)-.76;
                float edge=length(max(d,0))+min(max(d.x,d.y),0)-.13;
                float sweep=p.x-.48*p.y+1.34-3.1*t;
                float gleam=exp2(-17*sweep*sweep);
                float soft=exp2(-3.6*dot(p,p));
                float3 gold=shade(float3(1,.67,.31));
                float3 pearl=shade(float3(1,.92,.68));
                float3 light=gold*soft*(.09+.08*gleam);
                if(uv.w<5.5) {
                    float border=exp2(-1200*edge*edge);
                    light+=lerp(gold,pearl,gleam)*(.27+.36*gleam)*border;
                    light+=gold*.08*exp2(-45*edge*edge);
                } else light+=pearl*.12*gleam*(1-smoothstep(-.35,0,edge));
                return half4(light*life*(1-smoothstep(.02,.11,edge)),0);
            }

            half4 filament(float3 uv)
            {
                float d=uv.y*8;
                float t=.01+smoothstep(0,1,uv.z*.86/.75)*1.46;
                float q=t-uv.x;
                float dash=frac(uv.x/(max(.0005,fwidth(uv.x))*10));
                float trail=smoothstep(-.09,.03,q)*(1-smoothstep(.05,.39,q));
                float core=exp2(-d*d*2.6);
                float glow=exp2(-d*d*.33);
                float bead=exp2(-850*q*q);
                float3 light=shade(float3(.48,.94,.85))*((.031+.27*trail)*glow+(.24+.58*trail)*core);
                light+=shade(float3(1,.95,.68))*bead*(core*.89+.36*glow);
                float mask=saturate(smoothstep(.08,.2,dash)*(1-smoothstep(.53,.76,dash))+bead);
                return half4(light*lerp(.24,1,mask),.10*core)*smoothstep(0,.1,t);
            }

            half4 spentContact(float2 xy)
            {
                float2 m=abs(xy*32);
                float r=m.x+m.y*.78;
                float edge=smoothstep(2.99,4.07,r)*(1-smoothstep(4.1,5.3,r));
                float cover=1-smoothstep(4.7,6,r);
                return half4(lerp(shade(float3(.15,.105,.087)),shade(float3(.76,.58,.4)),edge)*.9,.87)*cover;
            }

            half4 frag(F i):SV_Target
            {
                float4 uv=i.uv;
                half4 c;
                if(uv.w>7.5)c=spentContact(uv.xy);
                else if(uv.w>6.5)c=filament(uv.xyz);
                else if(uv.w>4.5)c=glint(uv);
                else if(uv.w>3.5)c=rise(uv.xy*16,smoothstep(.03,.2,uv.z)*(1-smoothstep(.55,.95,uv.z)));
                else if(uv.w>1.5)c=sweep(uv);
                else c=contact(uv.xy*32,saturate(uv.z*1.84),uv.w);
                c*=i.color.a;
                #ifdef UNITY_UI_CLIP_RECT
                c*=UnityGet2DClipping(i.local,_ClipRect);
                #endif
                return c;
            }
            #endif
            ENDCG
        }
    }
}
