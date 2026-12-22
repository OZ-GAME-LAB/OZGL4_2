Shader "GameLab/UI/MeridianOpening"
{
    Properties
    {
        [PerRendererData] _MainTex("Art",2D)="white"{}
        _Seconds("Age",Float)=-1
        _WaveRadius("Reveal distance",Float)=128
        _Face("Layer",Float)=0
        _Bounds("Sprite",Vector)=(0,0,1,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "CanUseSpriteAtlas"="True" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend One OneMinusSrcAlpha
        Pass
        {
            HLSLPROGRAM
            #include "UnityCG.cginc"
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            struct V {float4 vertex:POSITION; half4 color:COLOR; float2 uv:TEXCOORD0;};
            struct P {float4 pos:SV_POSITION; half4 color:COLOR; float2 uv:TEXCOORD0;};
            sampler2D _MainTex;
            float4 _Bounds;
            float _Face,_Seconds,_WaveRadius;
            P vert(V v){
                P o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.color=v.color;
                o.uv=v.uv;
                return o;
            }
            float bell(float v){return exp2(-v*v);}
            half4 frag(P i):SV_Target
            {

                float t=_Seconds;
                half4 tex=tex2D(_MainTex,i.uv);
                half3 moon=half3(.17,.51,.98);
                half3 ivory=half3(.83,.932,1);
                half3 brass=half3(1,.621,.212);
                if(_Face>.5){
                    float2 q=(i.uv-_Bounds.xy)/_Bounds.zw;
                    float feather=smoothstep(.921,1.417,t)*1.55-.27-q.y-.078*(q.x-.5);
                    float a=smoothstep(-.14,.15,feather)*tex.a*i.color.a;
                    half3 core=lerp(tex.rgb,moon*.69+tex.rgb*.89,bell(feather*3.8));
                    core+=ivory*bell((feather-.10)*9)*.68+brass*bell((feather-.27)*13)*.28;
                    return half4(core*a,a);
                }
                float2 p=float2(i.uv.x,1-i.uv.y)*float2(1080,720);
                float2 v=p-float2(326.6,204);
                float radius=length(v);
                float theta=atan2(v.y,v.x+.0001);
                float recess=1-smoothstep(145,159,radius);
                float metal=saturate(tex.r*4.5+1.6*tex.g-.108);
                float2 edge=min(p, float2(1080,720)-p);
                float outer=min(edge.x,edge.y);
                float lip=bell((outer-16)*.084);
                float imprint=smoothstep(.824,1.014,t);
                float dial=bell((radius-128)*.122);
                float disk=imprint*recess;

                // 홈에서 시작한 빛이 판과 금속 테두리를 차례로 새김
                float gate=smoothstep(.908,1.085,t)*(1-smoothstep(1.716,1.934,t));
                float roll=sin(5*theta+4.1*t)+.43*sin(.032*p.x+.017*p.y-5*t);
                float crest=_WaveRadius-radius;
                float wave=crest+10*roll+4.5*sin(11*theta-8*t);
                float fill=smoothstep(-55,91,wave+metal*21)*smoothstep(.878,1.117,t);
                float a=saturate(tex.a*1.046)*max(fill,disk);
                float glimmer=bell((t-.927)*9);
                float tide=bell((radius-148-167*smoothstep(.90,1.27,t))*.032)*bell((t-1.03)*8);
                float gilded=bell((abs(p.x-540)-471*smoothstep(1.23,1.747,t))*.014);
                float gauze=bell((wave-12)*.021);
                float silver=bell((wave-10)*.20);
                float trace=bell((wave-28-13*sin(6*theta+4*t))*.35);
                float warm=bell((crest-49)*.018);
                float mist=bell((crest+16)*.011);
                half3 color=tex.rgb;
                color+=glimmer*(moon*.057*recess+ivory*.20*dial+.18*metal*brass*recess);
                color+=tide*brass*(.013+.23*metal);
                color+=brass*gilded*(bell((p.y-379.4)*.39)*.72+lip*.069)*smoothstep(1.22,1.295,t)*(1-smoothstep(1.685,1.883,t));
                half3 grain=moon*gauze*(.093+.125*metal)+brass*warm*(.026+.46*metal);
                grain+=ivory*silver*(.13+.47*metal)+brass*trace*(.081+.245*metal);
                grain+=brass*bell((outer-17)*.39)*bell(crest*.013)*.71;
                return half4(color*a+gate*tex.a*(grain+mist*moon*.024),a);
            }
            ENDHLSL
        }
    }
}
