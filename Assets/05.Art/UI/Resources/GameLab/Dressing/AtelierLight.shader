Shader "GameLab/Bag/Charm reflection"
{
    Properties
    {
        [PerRendererData] _MainTex("Bag",2D)="white"{}
        _StencilComp("Comparison",Float)=8
        _Stencil("Stencil",Float)=0
        _StencilOp("Operation",Float)=0
        _StencilWriteMask("Write Mask",Float)=255
        _StencilReadMask("Read Mask",Float)=255
        _ColorMask("Channels",Float)=15
    }
    SubShader
    {
        Tags {"Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "CanUseSpriteAtlas"="True"}
        Stencil {Ref [_Stencil] Comp [_StencilComp] Pass [_StencilOp] ReadMask [_StencilReadMask] WriteMask [_StencilWriteMask]}
        Cull Off Lighting Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]
        Pass {
            CGPROGRAM
            #pragma target 3.0
            #pragma editor_sync_compilation
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _Tile,_Grain;
            float4 _Swing;
            float _Pendant;
            struct V {float4 v:POSITION;float4 c:COLOR;float2 uv:TEXCOORD0;};
            struct F {float4 v:SV_POSITION;float4 c:COLOR;float2 uv:TEXCOORD0;};
            F vert(V a){F o;o.v=UnityObjectToClipPos(a.v);o.c=a.c;o.uv=a.uv;return o;}
            float4 frag(F i):SV_Target
            {
                float4 a=tex2D(_MainTex,i.uv);
                float2 uv=(i.uv-_Tile.xy)/max(_Tile.zw-_Tile.xy,.0001);
                float across=(uv.x-.48+(.5-uv.y)*.32-_Swing.x)/_Grain.w;
                float value=dot(a.rgb,float3(.27,.63,.10));
                float metal=smoothstep(.045,.44,value);
                float shine=exp2(-2.1*across*across)*metal*_Swing.y;
                a.rgb+=shine*_Grain.rgb*(1-a.rgb*.78)*.32;
                if(_Swing.w>0 && a.a>.01){
                    float2 p=float2(uv.x,1-uv.y);
                    float age=_Swing.z;
                    if(_Pendant==10){
                        float2 v=(p-float2(.494,.666))/float2(.116,.14);
                        float flame=exp2(-2*dot(v,v))*smoothstep(.33,.83,a.r);
                        a.rgb+=float3(.22,.118,.018)*flame*(.56+.19*sin(age*7.3)+.25*sin(age*15.1));
                    } else if(_Pendant==23){
                        float2 v=(p-float2(.507,.769))/float2(.214,.173);
                        float water=1-smoothstep(.72,1,length(v));
                        float surfaceY=v.y-.39-v.x*(_Swing.x*1.06+.13*sin(age*1.8));
                        a.rgb+=float3(.024,.18,.39)*water*exp2(-29*surfaceY*surfaceY)*(.49+.51*_Swing.y);
                    } else if(_Pendant==11){
                        float2 v=(p-float2(.50,.665))/float2(.36,.269);
                        float d=length(v),phase=atan2(v.y,v.x+.00001);
                        float rim=1-smoothstep(.72,1,d);
                        float glass=cos(phase-.29*sin(age*2.)-.75+_Swing.x);
                        a.rgb+=rim*float3(.28,.194,.10)*pow(saturate(glass),19)*d*(.49+.51*_Swing.y);
                    }
                    if(_Grain.z>.79 && _Swing.y>.02){
                        float2 lens=(p-float2(.47+_Swing.x*.47,.627))/.154;
                        float glint=exp2(-dot(lens,lens))*metal*_Swing.y;
                        a.rgb+=float3(.12,.18,.21)*glint;
                    }
                }
                return a*i.c;
            }
            ENDCG
        }
    }
}
