Shader "GameLab/Dressing/Enamelled charm"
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
            float2 _Swing;
            struct V {float4 v:POSITION;float4 c:COLOR;float2 uv:TEXCOORD0;};
            struct F {float4 v:SV_POSITION;float4 c:COLOR;float2 uv:TEXCOORD0;};
            F vert(V a){F o;o.v=UnityObjectToClipPos(a.v);o.c=a.c;o.uv=a.uv;return o;}
            float4 _Enamel;
            float glint(float2 d,float2 s){
                d/=s;
                return exp2(-2.18*dot(d,d));
            }
            float stroke(float d,float width){
                float t=d/width;
                return exp2(-1.95*t*t);
            }
            float3 detail(int motif,float2 p,float3 ink,float luma)
            {
                float turn=_Swing.x+.036*_Enamel.y;
                float lead=clamp(_Enamel.z,-1.,1.);
                float track=p.x-.5-turn;
                float warm=smoothstep(.025,.29,ink.r-ink.b*.69);
                float edge=smoothstep(.018,.42,luma);
                float side=track+.22*(p.y-.48);
                float3 gold=float3(1.,.79,.44);
                float3 light=(_Grain.rgb*.32)*stroke(side,_Grain.w)*edge;
                if(p.y<.235) return light;
                if(motif>=10) return light+gold*edge*warm*stroke(side-.045,.06)*.18;
                if(motif==0){
                    // Ivory vanes catch the light on alternating ridges.
                    float vane=.56*p.x+.36-p.y;
                    float r=stroke(track-.12*cos(p.y*4.9),.107)*edge;
                    light+=float3(1.,.91,.64)*r*(.215+.17*sin(57.*vane));
                }else if(motif==1){
                    float horizon=stroke(p.y-.591+.056*turn,.033);
                    light+=gold*(horizon*.43*edge+glint(p-float2(.5,.571),float2(.19,.105))*.41);
                    light+=float3(.12,.33,.41)*stroke(p.y-.68-.03*sin(p.x*15.+turn*5.),.046)*(1.-warm);
                }else if(motif==2){
                    // Raven's eye and the sharpened edge of the beak.
                    light+=float3(.85,.58,1.)*glint(p-float2(.391+.047*lead,.459),float2(.065,.052))*.85;
                    light+=float3(.36,.39,.56)*stroke(side+.14,.086)*edge*(1.-warm);
                }else if(motif==3){
                    float facet=abs(p.x-.507)+.32*abs(p.y-.631);
                    float band=stroke(facet-.181+.095*turn,.04);
                    light+=float3(.46,.27,.72)*band*saturate((ink.b-ink.g)*2.8);
                }else if(motif==4){
                    float flank=p.x-.45+.195*turn+1.4*(p.y-.555)*(p.y-.555);
                    light+=float3(1.,.96,.8)*stroke(flank,.077)*edge*.43;
                    light+=gold*stroke(p.y-.328,.026)*.24*warm;
                }else if(motif==5){
                    float2 d=p-float2(.524,.677);
                    float pearl=glint(d,float2(.20,.187));
                    float3 sheen=.5+.5*cos(float3(.42,2.16,4.79)+14.2*length(d)+turn*8.1);
                    light+=pearl*(sheen*.254+glint(d-float2(-.038+.2*turn,-.039),float2(.07,.06))*.62);
                }else if(motif==6){
                    // A single bright point travels along the actual ring.
                    float2 d=p-float2(.504,.607);
                    float2 z=float2(.912*d.x-.55*d.y,.313*d.x+.915*d.y);
                    float o=stroke(length(z/float2(.452,.079))-1.,.28);
                    light+=o*warm*stroke(z.x+.044-turn*.88,.207)*gold*.68;
                    light+=float3(.14,.33,.69)*stroke(side,.18)*saturate(ink.b-ink.r);
                }else if(motif==7){
                    float tail=p.x+.576*p.y-.803-.19*turn;
                    light+=float3(.48,.61,1.)*stroke(tail,.109)*edge*.7;
                    light+=glint(p-float2(.37,.789),float2(.051,.053))*float3(.8,.92,1.);
                }else if(motif==8){
                    float2 d=p-float2(.568,.47);
                    light+=float3(.64,.13,.177)*stroke(length(d)-.091-.082*turn,.047);
                    light+=gold*stroke(.21*p.x+p.y-.894,.031)*edge*.5;
                }else{
                    float brim=.13*(p.x-.5)+p.y-.736-.041*turn;
                    light+=gold*stroke(brim,.062)*warm*.39;
                    light+=float3(.61,.11,.31)*glint(p-float2(.45+turn*.13,.574),float2(.18,.092));
                }
                return light;
            }
            float4 frag(F i):SV_Target
            {
                float4 a=tex2D(_MainTex,i.uv);
                float2 uv=(i.uv-_Tile.xy)/max(_Tile.zw-_Tile.xy,.0001);
                if(_Swing.y>.0001 && a.a>.02){
                    float3 c=a.rgb;
#ifndef UNITY_COLORSPACE_GAMMA
                    c=LinearToGammaSpace(c);
#endif
                    float value=dot(c,float3(.27,.63,.10));
                    float3 spec=detail((int)_Enamel.x,float2(uv.x,1.-uv.y),c,value);
                    c=saturate(c+spec*_Swing.y*(1.-c*.82));
#ifndef UNITY_COLORSPACE_GAMMA
                    c=GammaToLinearSpace(c);
#endif
                    a.rgb=c;
                }
                return a*i.c;
            }
            ENDCG
        }
    }
}
