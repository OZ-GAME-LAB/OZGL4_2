Shader "OZGL4/Knights/Bern/Under the crossing"
{
    Properties
    {
        _Ink("Old silver", Color) = (.47,.53,.63,1)
        [HDR]_Blue("Light between stones", Color) = (.07,.58,1.7,1)
        _Phase("Awake", Range(0,1)) = 0
        _Force("Peal", Range(0,1)) = 0
        _Seals("Visible relics", Vector) = (1,0,0,0)
        _Age("Time",Float)=0
        _Opacity("Presence",Range(0,1))=.8
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-136" "RenderType"="Transparent" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZTest LEqual ZWrite Off Offset -2,-1 Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 4.5
            #pragma editor_sync_compilation
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Sanctum.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _Ink, _Blue, _Seals, _VowSource;
            float _Phase, _Force, _Age, _Opacity;
            CBUFFER_END
            struct V {float4 p:SV_POSITION;float2 uv:TEXCOORD0;float2 ground:TEXCOORD1;};
            V Vert(float3 p:POSITION, float2 uv:TEXCOORD0)
            {
                V o;
                o.p=TransformObjectToHClip(p);
                o.uv=2*uv-1;
                o.ground=TransformObjectToWorld(p).xz;
                return o;
            }
            half4 Frag(V i):SV_Target
            {
                float2 p=i.uv;
                float r=length(p);
                clip(.997-r);
                float a=clamp(fwidth(r),.0012,.019)*.71;
                float an=atan2(p.y,p.x+.00001);
                float t=_Age;
                float2 f=fold(p,4);
                float2 circle=rot2(f-float2(.795,0),-PI*.5);
                float u=length(circle);
                // The four large seals are separated by chipped, open circles.
                float stroke=min(abs(r-.972),abs(r-.95));
                float2 petal=fold(rot2(p,PI*.25),4);
                stroke=min(stroke,abs(facet((petal-float2(.86,0)).yx)-.052));
                float2 small=fold(p,32);
                float narrow=seg(small,float2(.943,0),float2(.912,0));
                stroke=min(stroke,narrow);
                float rail=min(abs(r-.8085),abs(r-.783));
                stroke=min(stroke,max(rail,.121-u));
                stroke=min(stroke,min(abs(u-.12),abs(u-.105)));
                float2 circle2=float2(abs(f.y),f.x);
                float bridge=seg(circle2,float2(.0,.646),float2(.253,.51));
                bridge=min(bridge,abs(length(circle2-float2(.372,.66))-.192));
                stroke=min(stroke,max(bridge,r-.783));
                float2 w=fold(p,8);
                float ribs=min(arc(w-float2(.305,.185),.252),arc(w-float2(.305,-.185),.252));
                ribs=max(ribs,r-.569);
                stroke=min(stroke,min(ribs,abs(r-.596)));
                float2 aureole=fold(p,16);
                float ray=seg(aureole,float2(.064,0),float2(.249,0));
                stroke=min(stroke,min(abs(r-.177),ray));
                stroke=min(stroke,abs(facet(p)-.089));
                int arm=(int)floor(frac((an+PI*.25)/(2*PI)+1)*4);
                half power=_Seals[arm];
                float emblem=crest(circle*8.72,arm)*.115;
                float motif=cut(emblem,.0015,a);
                float band=cut(stroke,.0021,a);
                float pit=cut(stroke,.008,a);
                float halo=exp(-max(0,stroke)*96);
                float speck=noise2(p*136+20);
                float dust=saturate(.12+.69*speck+.48*noise2(p*18.7));
                float pulse=saturate(.45+.55*sin(t*1.9-16*r+sin(an*4)*.66));
                float flourish=saturate(.42+.58*sin(an*4-1.37*t+r*8));
                float wind=exp2(-47*abs(r-(frac(t*.165)*1.2)));
                float pour=.022+.128*_Phase+.39*_Force;
                half shine = .19+_Phase*.48+power*.78;
                half charge = (.061+_Phase*.32+power*.13)*(pulse*.57+flourish*.34)+wind*pour;
                half3 silver = lerp(_Ink.rgb,half3(.045,.156,.287),.32);
                half3 metal = lerp(half3(.018,.028,.064),silver*.85,band*dust)*pit;
                half3 lit = (metal*.73+_Blue.rgb*((band+halo*.128)*charge+
                    motif*shine*.52+cut(u,.091,.071)*.053*power+
                    halo*(.088*_Phase+.15*_Force)+wind*pour*.23))*_Opacity;
                half strength = saturate((.45*pit+.16*halo+motif*.5)*dust)*_Opacity;
                if(_Phase>.0001)
            {
                // Light travels outwards from the weapon. Only the quiet inlaid rim remains.
                float d=length(i.ground-_VowSource.xz);
                float front=(_Phase-.013)*10.49;
                float behind=front-d;
                float chase=smoothstep(-.36,.19,behind);
                float comet=exp2(-6.28*abs(behind))*smoothstep(.004,.065,_Phase)*(1-smoothstep(.698,.92,_Phase));
                float fillet=min(abs(r-.911),abs(r-.891));
                float brace=abs(arc(f-float2(.89,0),.258)-.014);
                float ribs2=cut(max(brace,max(.812-r,r-.973)),.004,a);
                float etch=cut(fillet,.0029,a)+ribs2*.497;
                float inner=smoothstep(.38,.85,r);
                float moon=1-smoothstep(.95,.995,r);
                float tint=.67+.33*flourish;
                half3 ice=half3(.095,.472,1.077);
                half3 pearl=half3(.388,.897,1.198);
                float curl=exp(-188*fillet);
                float ripple=.54+.46*cos(an*8.-t*.709);
                float perimeter=(.029+.035*ripple)*smoothstep(.737,.823,r)*(1-smoothstep(.927,.973,r));
                float frame=(etch*.176+curl*.136)*(.65+.35*ripple);
                float rune=motif*(.126+.223*power)+cut(u,.122,.057)*.033*power;
                float level=inner*frame+perimeter+band*tint*(.059+.019*inner)+.019*halo;
                lit+=_Opacity*(chase*(ice*level+pearl*rune)+comet*(ice*(.179+.365*band)*moon+pearl*.146*etch));
            }
            return half4(lit*dust,strength);
            }
            ENDHLSL
        }
    }
}
