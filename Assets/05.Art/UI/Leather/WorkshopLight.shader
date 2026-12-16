Shader "GameLab/UI/WorkshopLight"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite",2D)="white"{}
        _Strike("Time, duration, rank, beat",Vector)=(0,1,1,.18)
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
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "CanUseSpriteAtlas"="False" }
        Stencil { Ref [_Stencil] Comp [_StencilComp] Pass [_StencilOp] ReadMask [_StencilReadMask] WriteMask [_StencilWriteMask] }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            struct V { float4 vertex:POSITION; float4 color:COLOR; float2 uv:TEXCOORD0; };
            struct F { float4 pos:SV_POSITION; half4 color:COLOR; float2 uv:TEXCOORD0; float2 local:TEXCOORD1; };
            sampler2D _MainTex;
            float4 _ClipRect;
            float4 _Strike;
            F vert(V v){
                F o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.color=v.color;
                o.uv=v.uv;
                o.local=v.vertex.xy;
                return o;
            }
            float falloff(float d){return exp2(-d*d);}
            half4 frag(F i):SV_Target {
                half4 c=tex2D(_MainTex,i.uv);
                float t=_Strike.x,rank=_Strike.z,beat=_Strike.w;
                float intensity=saturate(t*45)*saturate((_Strike.y-t)*5);
                if(rank<0){
                    // Reflections follow existing highlights in the buckles and the hanging hardware.
                    float d=i.uv.x*.68+i.uv.y*.32-lerp(-.1,1.1,t/_Strike.y);
                    half metal=saturate((c.r-.085)*2.5)*saturate((c.g-.04)*4);
                    c.rgb+=intensity*metal*half3(1,.81,.49)*(.34*falloff(d*19)+.12*falloff(d*5));
                }else{
                    float travel=saturate((t-.025)/(.38+rank*.083));
                    // Source leather is a fixed 3:2 painting. Panel-space distances keep the engraving circular.
                    float2 p=float2(i.uv.x,1-i.uv.y)*float2(900,600);
                    float2 v=p-float2(274,172);
                    float radius=length(v);
                    float angle=acos(clamp(v.y/max(.1,radius),-1,1))*.31831;
                    float lead=travel*1.34-.04-angle;
                    float trace=falloff(lead*(lead>0?5.9:18));
                    float metal=saturate((c.r-.045)*3.1+c.g*.8);
                    float reflection=trace*(falloff((radius-105)*.13)*(.22+.95*metal)
                        +falloff((radius-104)*.043)*(.07+.35*metal));
                    // Diffuse reflection from the first strike, followed by an edge catching the second note.
                    float impact=falloff((t-.052)*14)+.58*falloff((t-beat-.025)*10);
                    float heat=impact*falloff(radius*.012)*(.18+.8*metal);
                    float x=(p.x-450)/380;
                    float fillet=falloff((p.y-316)*.48)*falloff((abs(x)-saturate((t-beat)*2.1))*7)
                        *(.1+metal)*(.1+.16*rank);
                    float2 pin=p-float2(614+(rank-2)*35,208);
                    float light=falloff((t-beat-.15)*9)*(falloff(length(pin)/19)*.26+
                        falloff(pin.y*.65)*falloff(pin.x*.021)*.42);
                    half3 glow=rank<1.5?half3(1,.56,.24):rank<2.5?half3(.51,.78,1):half3(1,.64,.19);
                    half3 core=lerp(glow,half3(1,.98,.83),.66);
                    c.rgb+=intensity*(glow*(heat+reflection*(.38+.15*rank)+fillet+light)
                        +core*trace*falloff((radius-105)*.38)*metal*.72);
                }
                c*=i.color;
                #ifdef UNITY_UI_CLIP_RECT
                c.a*=UnityGet2DClipping(i.local,_ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                clip(c.a-.001);
                #endif
                return c;
            }
            ENDCG
        }
    }
}
