Shader "GameLab/UI/MeridianOpening"
{
    Properties
    {
        [PerRendererData] _MainTex("Art",2D)="white"{}
        _Seconds("Age",Float)=-1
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
            float _Face,_Seconds;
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
                    float feather=smoothstep(.88,1.32,t)*1.55-.27-q.y-.078*(q.x-.5);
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
                float distance=length(v*float2(.94,1.075));
                float2 edge=min(p, float2(1080,720)-p);
                float outer=min(edge.x,edge.y);
                float lip=bell((outer-16)*.084);
                float imprint=smoothstep(.824,1.014,t);
                float dial=bell((radius-128)*.122);
                float disk=imprint*recess;
                float pc=saturate((t-.858)/.686);
                float sweep=pc*pc*(3-2*pc);
                float natural=sin(5*theta+t*5)+.43*sin(.052*p.x+sin(p.y*.03))+.4*cos(p.y*.04+t*11);
                float front=104+1088*sweep-distance+34*metal+(8+17*sweep)*natural;
                float weight=smoothstep(-17,64,front)*smoothstep(.82,.971,t);
                float lead=bell((front-38)*.024);
                float filament=bell((front-30)*.16);
                float etching=bell((front-84)*.029);
                // 테두리와 구분선 반사
                float a=saturate(tex.a*1.046)*max(weight,disk);
                float glimmer=bell((t-.927)*9);
                float tide=bell((radius-148-167*smoothstep(.90,1.27,t))*.032)*bell((t-1.03)*8);
                float gilded=bell((abs(p.x-540)-486*smoothstep(1.19,1.615,t))*.014);
                half3 color=tex.rgb;
                color+=glimmer*(moon*.057*recess+ivory*.20*dial+.18*metal*brass*recess);
                color+=tide*brass*(.013+.23*metal);
                color+=smoothstep(.89,1.04,t)*(moon*lead*(.019+.46*metal)+brass*(.016+.34*metal)*etching+ivory*filament*(.109+.42*metal));
                color+=brass*gilded*(bell((p.y-379.4)*.39)*.72+lip*.069)*smoothstep(1.17,1.24,t)*(1-smoothstep(1.53,1.77,t));
                return half4(color*a,a);
            }
            ENDHLSL
        }
    }
}
