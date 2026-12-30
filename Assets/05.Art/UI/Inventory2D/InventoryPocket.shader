Shader "GameLab/UI/InventoryPocket"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite",2D)="white"{}
        _Lining("Plain leather",Color)=(.225,.151,.121,1)
        _Weapon("Weapon - copper",Color)=(.287,.167,.098,1)
        _Armor("Armor - steel",Color)=(.128,.214,.270,1)
        _Gem("Gem - amethyst",Color)=(.217,.151,.288,1)
        _Potion("Potion - wine",Color)=(.293,.117,.135,1)
        _Support("Support - verdigris",Color)=(.092,.233,.201,1)
        _Event("Event - amber",Color)=(.313,.233,.106,1)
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
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            struct V { float4 vertex:POSITION; float4 color:COLOR; float4 uv:TEXCOORD0; };
            struct F { float4 pos:SV_POSITION; half4 color:COLOR; float4 uv:TEXCOORD0; float2 local:TEXCOORD1; };
            sampler2D _MainTex;
            float4 _ClipRect;
            half4 _Lining, _Weapon, _Armor, _Gem, _Potion, _Support, _Event;
            F vert(V v){
                F o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.color=v.color;
                o.uv=v.uv;
                o.local=v.vertex.xy;
                return o;
            }
            half4 frag(F i):SV_Target {
                half4 c=tex2D(_MainTex,i.uv.xy);
                // The gradient follows the occupied bounds, even across several cells.
                float packed=abs(i.uv.w);
                float category=floor(packed+.1);
                half3 dye=category<.5 ? _Lining.rgb : category<1.5 ? _Weapon.rgb : category<2.5 ? _Armor.rgb :
                    category<3.5 ? _Gem.rgb : category<4.5 ? _Potion.rgb : category<5.5 ? _Support.rgb : _Event.rgb;
                float cell=floor(i.uv.z*.5+.01);
                float2 center=float2((packed-category)*2,i.uv.z-2*cell)*2-1;
                half radius=length(center);
                if(cell>0){
                    // Continue along connected arms. The light stops at an empty cell.
                    float2 sides=float2(center.x>0?2:1,center.y>0?8:4);
                    float2 open=step(1,fmod(floor((cell-1)/sides),2.0));
                    if(open.x>0)radius=abs(center.y);
                    if(open.y>0)radius=min(radius,abs(center.x));
                }
                half depth=(1-smoothstep(.03,1.18,radius))*1.18;
                if(category<.5) depth*=.46;
                half value=max(max(c.r,c.g),c.b);
                #ifdef UNITY_COLORSPACE_GAMMA
                half relief=smoothstep(.135,.285,value);
                half3 grain=lerp(half3(.11,.081,.074),dye,depth)+.83*(c.rgb-half3(.078,.051,.041));
                #else
                half relief=smoothstep(.016,.066,value);
                half3 grain=lerp(half3(.012,.0074,.0065),dye,depth)+1.35*(c.rgb-half3(.007,.004,.0032));
                #endif
                c.rgb=lerp(max(grain,.001),c.rgb*half3(.84,.77,.67),relief)*i.color.rgb;
                if(i.uv.w<0){
                    half gray=dot(c.rgb,half3(.24,.65,.11));
                    c.rgb=gray.xxx;
                }
                c.a*=i.color.a;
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
