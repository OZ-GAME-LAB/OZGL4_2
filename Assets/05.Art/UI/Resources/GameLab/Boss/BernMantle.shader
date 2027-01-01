Shader "GameLab/Bern/Mantle"
{
    Properties
    {
        [HideInInspector] _Wisps ("Soul",2D)="gray" {}
        [HideInInspector] _Trail ("Blade",Float)=0
        [HideInInspector] _Depth ("Depth",Float)=1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+5" "RenderType"="Transparent" }
        Pass
        {
            Cull Off ZWrite [_Depth] Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 4.5
            #pragma editor_sync_compilation
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "BernSpirit.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _Weave;
            float _Trail, _Age, _Power;
            CBUFFER_END
            struct V
            {
                float4 pos:SV_POSITION;
                float3 p:TEXCOORD0;
                float2 uv:TEXCOORD1;
                half3 n:TEXCOORD2;
            };
            V Vert(float3 p:POSITION, float3 n:NORMAL,float2 uv:TEXCOORD0)
            {
                V o;
                o.p=TransformObjectToWorld(p);
                o.pos=TransformWorldToHClip(o.p);
                o.uv=uv;
                o.n=_Trail>.5?half3(0,1,0):TransformObjectToWorldNormal(n);
                return o;
            }
            float noise(float2 p)
            {
                float2 f=frac(p);
                f=f*f*(3-2*f);
                float4 k=dot(floor(p),float2(1,57))+float4(0,1,57,58);
                float4 v=frac(sin(k)*43758.54);
                return lerp(lerp(v.x,v.y,f.x),lerp(v.z,v.w,f.x),f.y);
            }
            half4 Stroke(float2 uv)
            {
                float x=uv.x,y=uv.y;
                float2 q=float2(x*13.1,y*5.17+_Age*2.631);
                float mist=noise(q*.887);
                float rough=noise(q*float2(3.24,1.14)+.694*mist);
                float thread=noise(q*float2(16.3,2.85)+rough*1.249+.517*mist);
                float warp=(.39*mist+.38*rough+.23*thread)-.5;
                float reach=abs(x-.886+warp*.113*y);
                float cutoff=smoothstep(.072,.33,x)*(1-smoothstep(.878,.997,x));
                float tail=pow(saturate(1-y),1.37);
                float ink=smoothstep(.152,.79,.63*rough+.37*thread);
                float gust=cutoff*smoothstep(.036,.281,y+.012)*ink*tail;
                float stream=exp2(-reach*10.61)*(mist+.319*ink)*tail;
                float filigree=pow(saturate(sin(x*163+warp*16+y*6)),9)*ink*tail*cutoff;
                float blade=exp2(-reach*86)*tail;
                float fracture=smoothstep(.07,.183,abs(warp+.146))*.641;
                float flash=exp2(-y*19)*smoothstep(.014,.127,y)*cutoff;
                half3 blue=half3(.039,.373,1.973);
                half3 violet=half3(1.217,.153,2.916);
                half3 c=blue*(gust*.829+filigree*.918+stream*(.553+fracture)+.582*flash);
                c+=half3(.724,1.253,2.136)*blade*.937;
                c+=violet*(.253*filigree+exp2(-abs(reach-.059)*144)*tail*(.319+.64*ink));
                float sheet=smoothstep(.26,.89,rough+.17*mist)*.39+.411;
                float mask=cutoff*tail*smoothstep(.071,.481,rough+.381*mist);
                return half4(c*_Power*(.469+sheet*.76),mask*.451*_Power);
            }
            half4 Frag(V i):SV_Target
            {
                if(_Trail>.5) return Stroke(i.uv);
                float t=_Weave.x, show=_Weave.y;
                float2 uv=i.uv;
                float x=abs(uv.x*2-1), y=uv.y;
                float rag=noise(uv*float2(23.1,2.34));
                float rip=noise(uv*float2(66.14,6.41));
                float grain=noise(uv*float2(162.47,99.32));
                float edge=1-.176*rag-.113*rip-.073*grain-y;
                edge=min(edge,1.013-x-.047*grain*y);
                float reveal=show*1.315-.31-.926*y+.29*(rip-.43);
                float dis=min(edge,reveal);
                clip(dis);
                float2 q=float2(x,(y-.372)*3.95);
                float trim=abs(q.x+abs(q.y)*.63-.349);
                float inner=abs(q.x+abs(q.y)*.623-.256);
                float rune=1-smoothstep(.006,.032,min(trim,inner));
                float sword=(1-smoothstep(.019,.045,x))*(1-smoothstep(.584,.703,abs(q.y)));
                float bar=(1-smoothstep(.017,.036,abs(q.y+.14)))*(1-smoothstep(.146,.187,x));
                float braid=1-smoothstep(.005,.024,min(abs(x-.877),abs(x-.929)));
                float gild=max(braid,max(rune,max(sword,bar)));
                float3 n=normalize(i.n);
                float3 v=GetWorldSpaceNormalizeViewDir(i.p);
                float3 key=normalize(float3(.41,.81,.376));
                float frost=pow(1-saturate(abs(dot(n,v))),2.41);
                float sun=abs(dot(key,n));
                float glow=1-smoothstep(.0,.057,dis);
                float4 spirit=BernSpirit(i.p,t,_Weave.z);
                float fray=noise(uv*float2(16.3,4.33)-float2(.178,t*.996));
                float thin=(1-.67*y)*(.47+.31*fray+.26*spirit.x);
                float fold=.13*sun*sun+.211*gild+.051*grain;
                return BernVeil(spirit,.38*thin,thin*.824,.294*frost+.419*glow,fold);
            }
            ENDHLSL
        }
    }
}
