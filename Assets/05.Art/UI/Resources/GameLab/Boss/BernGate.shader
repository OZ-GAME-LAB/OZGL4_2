Shader "GameLab/Bern/Gate"
{
    Properties
    {
        [HideInInspector] _Depth ("Depth",Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+16" "RenderType"="TransparentCutout" }
        Pass
        {
            Cull Off ZWrite [_Depth] Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 4.5
            #pragma editor_sync_compilation
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _Opening;
            CBUFFER_END
            struct V
            {
                float4 pos:SV_POSITION;
                float3 p:TEXCOORD0;
                half3 n:TEXCOORD1;
                float4 part:TEXCOORD2;
                float2 uv:TEXCOORD3;
                float3 view:TEXCOORD4;
            };
            float hash(float3 p)
            {
                p=frac(p*.1031);
                p+=dot(p,p.yzx+33.33);
                return frac((p.x+p.y)*p.z);
            }
            float clouds(float3 p)
            {
                float3 i=floor(p), f=frac(p);
                f=f*f*(3-2*f);
                float4 r=dot(i,float3(1,57,241))+float4(0,1,57,58);
                float4 z=lerp(frac(sin(r)*43758.54),frac(sin(r+241)*43758.54),f.z);
                return lerp(lerp(z.x,z.y,f.x),lerp(z.z,z.w,f.x),f.y);
            }
            V Vert(float3 p:POSITION,float3 n:NORMAL,float2 uv:TEXCOORD0,float4 colour:COLOR)
            {
                V o;
                float show=_Opening.x;
                float door=colour.z;
                float turn=door*_Opening.y*1.33;
                float3 pivot=float3(door*4.86,0,.63);
                float2x2 hinge=float2x2(cos(turn),-sin(turn),sin(turn),cos(turn));
                p.xz=pivot.xz+mul(hinge,p.xz-pivot.xz);
                n.xz=mul(hinge,n.xz);
                p.y-=(1-show)*(1-show)*2.447;
                o.part=colour;
                o.uv=uv;
                o.p=p;
                o.n=n;
                o.pos=TransformObjectToHClip(p);
                o.view=TransformWorldToObject(_WorldSpaceCameraPos)-p;
                return o;
            }
            half4 Frag(V i):SV_Target
            {
                float t=_Opening.w, show=_Opening.x, power=_Opening.z;
                float kind=i.part.x, seed=i.part.y;
                float3 p=i.p;
                float2 xy=p.xy-float2(0,8.79);
                float r=length(xy);
                float shimmer=clouds(p*.97+t*.22);
                float chipped=clouds(p*4.283);
                float e=show*1.83-.327-.069*abs(p.x)-.058*abs(p.y-6)+.51*(shimmer-.497)+.16*chipped;
                float dust=clouds(p*25.6);
                e+=.137*(dust-.5);
                float ignite=smoothstep(-1.61,-.742,t)*(1-smoothstep(-.334,.421,t));
                float contact=exp2(-abs(t)*11);
                half3 white=half3(.323,.418,1.216);
                half3 amethyst=half3(.186,.054,.517);
                half3 azure=half3(.019,.136,.526);
                float a=atan2(xy.y,xy.x);
                float edge=saturate(1-abs(e)*6);
                float farBay=smoothstep(4.68,12.31,abs(p.x));
                float air=1-.766*farBay;
                half3 haze=half3(.005,.009,.033)*(.72+.52*shimmer);
                if(kind>2.5)
                {
                    float x=abs(i.uv.x-.5)*2;
                    float y=i.uv.y;
                    float shafts=(1-smoothstep(.0,.97,x))*(1-smoothstep(.02,.97,y));
                    shafts*=smoothstep(0,.14,y);
                    float fill=.064+.184*power+.413*contact+.173*ignite;
                    half3 tint=lerp(azure,half3(.317,.097,.741),.12+.764*seed+.102*ignite);
                    return half4(tint*fill*shafts*shimmer*show*i.part.w,0);
                }
                clip(e);
                float l=exp2(-abs(r-3.82)*1.427);
                float window=pow(saturate(cos(a*16)),4)*l;
                if(kind>1.5)
                {
                    float2 q=p.xy*float2(2.66,2.32);
                    q.x+=.5*floor(q.y);
                    float2 glass=abs(frac(q)-.5);
                    float lead=1-smoothstep(.433,.497,max(glass.x,glass.y));
                    float cell=hash(float3(floor(q),1));
                    float sparkle=(.68+.81*pow(saturate(dust),3))*lead*lead;
                    float inner=exp2(-.553*r);
                    float band=sin(a*8.0+1.57);
                    float drift=.46+.33*sin(2.53*r-1.65*t+band*3.14+cell*.96);
                    float hue=saturate(.229+.48*band+.384*drift+ignite*.23);
                    half3 tint=lerp(azure,amethyst,hue);
                    tint+=window*.142*white;
                    half3 c=tint*(.047+(.26+.49*power)*sparkle*(.45+.55*cell)+.13*chipped);
                    c*=i.part.w*(.406+.592*shimmer)*(1+.169*contact);
                    float voidEdge=smoothstep(.66,4.18,r+.348*shimmer);
                    float wake=exp2(-abs(r-3.97+.226*shimmer)*3.641);
                    c*=.368*voidEdge*(1-inner);
                    c+=amethyst*wake*(.113+.417*sparkle)*(1+ignite);
                    c+=half3(.006,.004,.023)*(.67+.43*shimmer);
                    return half4(lerp(haze,c,air)+white*edge*.127,1);
                }
                half3 n=normalize(i.n), v=normalize(i.view);
                float b=saturate(dot(n,normalize(half3(-.33,.783,-.82))));
                float grazing=1-saturate(dot(n,v));
                float spec=pow(saturate(dot(n,normalize(v+half3(-.51,.673,-.5)))),41);
                float fluting=.5+.5*sin(i.uv.x*38.71);
                float rough=.47+.58*chipped+.497*dust;
                half3 iron=half3(.009,.019,.047)*rough*(.466+1.34*b);
                iron+=azure*(.147*spec+.094*pow(saturate(grazing),4)*shimmer);
                half3 gild=amethyst*(.041+.114*b+.047*fluting)*rough;
                gild+=white*(.518*spec+.062*grazing*grazing+.061*b)*(.41+.9*ignite);
                float relic=exp2(-abs((p.y-6-t*7.91)-7.0)*1.92);
                half3 enamel=lerp(iron,gild,kind);
                enamel+=white*(edge*.129+.151*relic)*(.351+.574*kind);
                enamel+=amethyst*contact*(.174+.27*kind)+amethyst*ignite*kind*(.144+.27*spec);
                enamel*=.361+.452*smoothstep(1.42,5.73,r);
                return half4(lerp(haze,enamel*.48+.008*azure,air),1);
            }
            ENDHLSL
        }
    }
}
