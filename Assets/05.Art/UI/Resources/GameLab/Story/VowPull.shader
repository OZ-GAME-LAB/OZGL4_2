Shader "GameLab/UI/VowPull"
{
    Properties
    {
        [PerRendererData] _MainTex ("Leather", 2D) = "white" {}
        _Lining ("Lining", 2D) = "black" {}
        _Patch ("Patch", 2D) = "black" {}
        _Breath ("Open, light, dying, phase", Vector) = (0,0,0,0)
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }
    SubShader
    {
        Tags {"Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "CanUseSpriteAtlas"="True"}
        Stencil { Ref [_Stencil] Comp [_StencilComp] Pass [_StencilOp] ReadMask [_StencilReadMask] WriteMask [_StencilWriteMask] }
        ZWrite Off Cull Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma editor_sync_compilation
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            sampler2D _MainTex;
            sampler2D _Lining;
            sampler2D _Patch;
            float4 _Breath;
            float4 _ClipRect;
            struct v2f {float4 pos:SV_POSITION; float2 uv:TEXCOORD0; half4 tint:COLOR; float2 local:TEXCOORD1;};
            v2f vert(appdata_full v){
                v2f o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.local=v.vertex.xy;
                o.uv=v.texcoord.xy;
                o.tint=v.color;
                return o;
            }
            half4 frag(v2f i):SV_Target{
                // 좌표는 170×56 지퍼를 기준으로 한다. 입은 왼쪽 이부터 벌어지고 양 끝은 덮개에 묶여 있다.
                float2 pt=float2(i.uv.x,1-i.uv.y)*float2(306,174)-float2(68,59);
                float p=saturate(_Breath.x), surge=saturate(_Breath.y), drain=saturate(_Breath.z);
                float open=smoothstep(.13,.99,p);
                float x=(pt.x-84)/(61+60*open);
                float edge=pow(saturate(1-x*x),.64);
                float zipperCurve=26+4*x-7*x*x+32*open;
                float dy=pt.y-zipperCurve;
                float h=(2.1+8*p+32*open)*edge;
                float y=dy/(h+.04);
                float2 tex=float2(.5+.499*x,saturate(.5-.485*sign(y)*pow(abs(y),1.21+surge*.64)));
                float2 floorUV=float2(.5+.39*x,.5-.41*y);
                half3 material=tex2D(_Lining,floorUV).rgb;
                float vignette=exp(-1.15*(x*x+y*y));
                // 송곳니 밑은 접힌 천에 가려지고, 별이 맥박칠 때만 살짝 비친다.
                float shade=smoothstep(.33,.99,abs(y));
                half3 base=material*(.092+.52*vignette)*(1-.61*shade)+half3(.006,.001,.002);
                half4 fang=tex2D(_MainTex,tex);
                float size=28+min(37,h*.721)+5*surge;
                float2 star=float2(pt.x-85,26+32*open-pt.y)/size+.5;
                half4 patch=tex2D(_Patch,saturate(star));
                float canSee=step(0,min(star.x,star.y))*step(max(star.x,star.y),1)*smoothstep(.21,.57,p)*smoothstep(.02,.32,surge);
                float heat=exp(-.0013*((pt.x-85)*(pt.x-85)+dy*dy))*surge;
                base+=half3(.26,.031,.005)*heat;
                base=lerp(base,patch.rgb*(1.33+1.5*heat)+half3(.28,.056,.003)*heat,patch.a*canSee);
                // 13층의 흰 실밥 뒤로는 어두운 천만 보인다. 실밥이 터져야 송곳니가 드러난다.
                float teeth=smoothstep(.09,.34,p)*(1-drain);
                half3 surface=fang.rgb*half3(.88,.83,.74);
                surface+=half3(.96,.27,.043)*heat*.7;
                float boundary=abs(dy)-h;
                half4 c=half4(lerp(base,surface,fang.a*teeth),0);
                float aa=max(.57,fwidth(boundary));
                // 지퍼가 뒤집히는 가장자리와 가죽에 드리운 그림자
                float under=1-smoothstep(-aa*.66,aa,boundary);
                float curl=smoothstep(.35,.91,p);
                float rim=(1-smoothstep(-aa,2.4+aa,boundary))*curl;
                float shadow=(1-smoothstep(-aa,4.6+aa,boundary))*curl;
                float gloss=exp(-3.1*(boundary-.82)*(boundary-.82))*(.35+.65*smoothstep(-.69,.74,y));
                half3 lip=half3(.045,.015,.011)+half3(.27,.115,.054)*gloss;
                lip+=half3(.34,.139,.036)*heat*rim;
                float bg=.48*shadow+.48*rim;
                c.a=under+(1-under)*bg;
                c.rgb=lerp(lip,c.rgb,saturate(under/max(.001,c.a)));
                c.a*=(1-smoothstep(.971,1,abs(x)))*smoothstep(0,.072,p);
                #ifdef UNITY_UI_CLIP_RECT
                c.a*=UnityGet2DClipping(i.local,_ClipRect);
                #endif
                return c*i.tint;
            }
            ENDCG
        }
    }
}
