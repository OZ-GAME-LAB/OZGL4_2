Shader "GameLab/UI/InventorySheen"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite",2D)="white"{}
        _Rank("Rank",Float)=1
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
            float _Rank;
            F vert(V v){
                F o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.color=v.color;
                o.uv=v.uv;
                o.local=v.vertex.xy;
                return o;
            }
            half Luma(half4 sampleColor)
            {
                return dot(sampleColor.rgb,half3(.24,.65,.11))*sampleColor.a;
            }
            half4 frag(F i):SV_Target {
                half4 c=tex2D(_MainTex,i.uv);
                float2 dx=ddx(i.uv),dy=ddy(i.uv);
                half4 left=tex2D(_MainTex,i.uv-dx);
                half4 right=tex2D(_MainTex,i.uv+dx);
                half4 up=tex2D(_MainTex,i.uv+dy);
                half4 down=tex2D(_MainTex,i.uv-dy);
                // Use both relief in the material and the silhouette. Only facets facing the
                // travelling light catch it, keeping recessed detail and the far edge dark.
                float2 normal=float2(Luma(right)-Luma(left),Luma(up)-Luma(down));
                float2 silhouette=float2(right.a-left.a,up.a-down.a);
                float t=_Time.y;
                float2 dir=normalize(float2(.68+.3*sin(t*1.5),-.74));
                half facet=saturate(dot(normal,dir)*2.8+dot(silhouette,dir)*.8);
                half ridge=saturate(Luma(c)*3-.75*(Luma(left)+Luma(up)+Luma(right)+Luma(down)));
                float along=dot(i.uv,float2(.3,.7));
                float dist=along-(frac(t*(.185+.026*_Rank)+.12)*2.3-.65);
                half satin=exp2(-dist*dist*95);
                half band=exp2(-dist*dist*1100);
                half echo=exp2(-(dist+.092)*(dist+.092)*1600);
                half lambert=saturate(Luma(c)*1.6);
                half glimmer=.5+.5*sin(6.28*along-t*2.1);
                half3 tint=_Rank<1.5?half3(1,.53,.2):_Rank<2.5?half3(.27,.72,1):half3(1,.56,.12);
                half3 pearl=lerp(tint,half3(1,.97,.9),.68);
                half polish=(facet*.5+ridge*.37)*(.48+.16*_Rank);
                half streak=(satin*.19+band*.32)*(.45+lambert);
                if(_Rank>1.5)streak+=echo*(.1+.31*facet);
                half strength=.035+.013*_Rank+polish*(.65+.35*glimmer);
                if(_Rank>2.5)strength+=(.03+.14*glimmer)*(.4+facet+lambert);
                c.rgb=c.rgb*(1+.12*lambert)+tint*strength+pearl*streak;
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
