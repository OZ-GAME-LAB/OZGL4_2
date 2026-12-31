Shader "OZGL4/Knights/Bern/Vigil"
{
    Properties
    {
        [HDR]_Vitreous("Window",Color)=(.04,.54,1.49,1)
        _Age("Time",Float)=0
        _Phase("Awake",Range(0,1))=0
        _Force("Peal",Range(0,1))=0
        _Seals("Visible relics",Vector)=(1,0,0,0)
        _Cloth("Cloth",Float)=0
        _Arm("Insignia",Float)=0
        _Stiff("Wind",Range(0,1))=1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+5" }
        Pass
        {
            Cull Off ZWrite On ZTest LEqual
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma editor_sync_compilation
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Sanctum.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _Vitreous, _Seals;
            float _Phase, _Force, _Age, _Cloth, _Arm, _Stiff;
            CBUFFER_END
            struct V { float4 pos:SV_POSITION;float2 uv:TEXCOORD0;float shade:TEXCOORD1; };
            V Vert(float3 p:POSITION, float2 uv:TEXCOORD0)
            {
                V o;
                o.shade=0;
                if(_Cloth>.5)
                {
                    float free=(1-uv.y);
                    float a=uv.y*5.72 + _Age*1.7 + _Arm*2.41;
                    float ripple=uv.x*13+sin(a)*1.04+free*sin(a*.63)*2;
                    float loose=_Stiff*(1+_Phase*.32+_Force*.67);
                    p.z-=(sin(a)*.109+cos(ripple)*.03)*free*loose+.034*cos(ripple-.4);
                    p.y+=.051*sin(ripple)*free;
                    p.x+=.087*sin(a*.62)*free*free*loose;
                    o.shade=sin(ripple)*.38+.61-.26*cos(ripple*2);
                }
                o.pos=TransformObjectToHClip(p);
                o.uv=uv;
                return o;
            }
            half4 Frag(V i):SV_Target
            {
                float2 uv=i.uv, p=uv*2-1;
                float t=_Age;
                float grit=noise2(float2(p.x*87,p.y*126));
                float edge=max(fwidth(p.x),fwidth(p.y));
                float2 q=float2(abs(p.x),p.y);
                float glow=.5+.5*cos(_Arm*1.7+t*2);
                float breath=.085*glow;
                if(_Cloth>.5)
                {
                    clip(uv.y-.09*abs(p.x)-.064*noise2(float2(floor(p.x*26),0.37+_Arm*5))-.05*(cos(15*p.x)-.26));
                    int k=(int)_Arm;
                    float2 symbol=(p+float2(0,-.08))*float2(.93,2.24);
                    float2 symmetric=float2(abs(symbol.x),symbol.y);
                    float seal=crest(symbol,k);
                    float rim=abs(facet(symbol*float2(.83,.84))-.427);
                    float frame=seg(symmetric,float2(.61,.22),float2(.61,.83));
                    frame=min(frame,seg(symmetric,float2(.61,.83),float2(0,1.43)));
                    frame=min(frame,seg(symmetric,float2(.61,-.38),float2(0,-1.47)));
                    float cord=min(abs(q.x-.839),abs(q.x-.935));
                    cord=min(cord,min(abs(q.y-.856),abs(q.y-.731)));
                    float ink=min(min(seal,rim-.004),min(frame-.009,cord));
                    float fabric=clamp(.49+.72*i.shade+.25*grit,.25,1.5);
                    half3 dark=lerp(half3(.009,.021,.05),half3(.018,.073,.168),glow*.34+_Phase*.6);
                    dark=lerp(dark,half3(.108,.053,.061),.18*saturate(p.y));
                    half3 thread=lerp(half3(.32,.23,.137),half3(.67,.56,.339),.72*grit);
                    float gold=cut(ink,.012,edge*1.13);
                    float wick=cut(min(seal,frame),.016,edge*1.9);
                    float charged=_Seals[k]*.77+_Phase*.2;
                    half3 c=lerp(dark,thread,gold)*fabric;
                    c+=_Vitreous.rgb*(.021+wick*(.69+breath)+.22*exp(-max(0,ink)*10))*(charged+.2*_Force);
                    if(_Phase>.001)
                    {
                        float live=_Phase*(.193+.807*_Seals[k]);
                        float hem=exp(-23*abs(q.x-.888));
                        float cross=1-smoothstep(.03,.098,abs(p.y+1.2-2.36*_Phase));
                        c+=half3(.112,.639,1.286)*live*(.23*hem+.129*gold+.236*wick);
                        c+=half3(.298,.984,1.43)*cross*_Stiff*.082*_Phase*(1-_Phase)*4;
                    }
                    return half4(c,1);
                }
                // The chapel arch. The broken stone in front supplies the irregular outer silhouette.
                float r,rose,metal,pattern,dome;
                WindowLead(p,r,rose,metal,pattern,dome);
                clip(-dome);
                half3 night=half3(.002,.016,.061);
                half shaft=saturate(1-abs(p.x)*.884);
                half mist=noise2(p*float2(3.56,3.6)+float2(t*.205,-t*.184));
                half panes=noise2(floor(p*float2(8,12))*.39);
                float source=pow(shaft,2.0)*(.26+mist*.4)+.11+panes*.15;
                half3 shimmer=lerp(half3(.022,.054,.34),_Vitreous.rgb,source);
                half3 glassTint=lerp(shimmer,half3(.395,.67,1.5),.39*cut(r,.6,.16));
                glassTint*=.46+grit*.14+_Phase*.47+breath;
                glassTint+=_Vitreous.rgb*(.113*_Force+exp(-4.2*r)*1.85+.093*mist);
                glassTint*=1-.33*cut(pattern,.036,edge*1.8)*step(.627,r);
                half3 edgeColor=lerp(half3(.071,.087,.105),half3(.81,.45,.169),.55*cut(rose,.024,.018));
                half3 c=lerp(glassTint,night+edgeColor*.66,cut(metal,.021,edge*.75));
                c+=_Vitreous.rgb*(.15*exp(-5*r)+.11*saturate(1-uv.y)+.08*_Force);
                if(_Phase>.001)
            {
                float awaken=smoothstep(.41,.78,_Phase);
                float2 petal=fold((p*float2(.985,1.88)-float2(0,.67)),8);
                float prism=hash2(floor(petal*12));
                float arch=cut(abs(dome+.094),.014,edge);
                float dew=exp2(-8*r*r)*(.7+.3*glow);
                float veins=cut(metal,.022,edge*.81);
                float vault=1-smoothstep(.635,.69,r);
                half3 sapphire=half3(.084,.517,1.33);
                c+=awaken*(sapphire*(.366*arch+.294*dew+.16*vault*prism)+
                  half3(.482,.923,1.1)*(.174*veins*vault+.053*mist*shaft+.211*dew));
            }
            return half4(c,1);
            }
            ENDHLSL
        }
    }
}
