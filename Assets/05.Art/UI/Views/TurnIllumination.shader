Shader "GameLab/UI/Turn Illumination"
{
    Properties
    {
        [PerRendererData] _MainTex("UI",2D)="white"{}
        _Phase ("Time",Range(0,1))=0.4
        _Enemy ("Enemy",Range(0,1))=0
    }
    SubShader
    {
        Tags {"Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True"}
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode] Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct v2f { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; half4 color:COLOR; };
            v2f vert(appdata_full v)
            {
                v2f o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.uv=v.texcoord.xy;
                o.color=v.color;
                return o;
            }
            float _Phase, _Enemy;
            half4 frag(v2f i):SV_Target
            {
                float2 p=abs(i.uv-.5)*float2(652,136);
                float x=p.x,y=p.y;
                float t=_Phase;
                float spread=1-pow(1-saturate(t/.33),3);
                float end=156+160*spread;
                float fade=1-smoothstep(.73,1,t);
                float veil=(1-smoothstep(45,end,x))*(1-smoothstep(26,65,y));
                float panel=(1-smoothstep(154,end,x))*(1-smoothstep(32,34,y));
                float a=.64*veil+.32*panel;
                float3 tone=lerp(float3(.087,.070,.088),float3(.194,.053,.048),_Enemy);
                float3 gold=lerp(float3(.95,.72,.38),float3(1,.44,.22),_Enemy);
                float lineEnd=1-smoothstep(56,end,x);
                float rule=saturate(1-abs(y-33.2))*lineEnd;
                rule+=.43*saturate(1-abs(y-36.5))*saturate(1-x/159);
                float m=89+12*spread;
                float d=abs(x-m)+y*.84;
                float jewel=saturate(1-abs(d-7))+.95*saturate(3.75-d);
                jewel+=saturate(1-abs(y)-abs(x-m-14)*.48);
                float wing=(.9*saturate(1-y)+.35*saturate(1-abs(y-3.5)))*
                    smoothstep(10,23,x-m)*(1-smoothstep(13,149,x-m));
                float u=t*616-75;
                float streak=exp(-abs(x-u)/26);
                float shine=(rule+wing+jewel)*(.86+.56*streak);
                float star=exp(-length(float2(x-u,y-33))*.18)*fade;
                float aura=exp(-length(float2(x-m,y))*.09);
                tone+=gold*(.19*aura+.13*exp(-abs(y-33)*.27)*lineEnd);
                float3 ink=lerp(tone,gold,saturate(shine))+star*float3(1,.81,.48);
                ink+=gold*.46*(streak+.17)*jewel;
                // Replace just the lozenge facing the acting side. Travel stays tied to the original foil.
                float side = _Enemy * 2 - 1;
                float2 q = (i.uv - .5) * float2(652 * side, 136) - float2(m, 0);
                if (dot(q,q) < 169)
                {
                    float r = length(q);
                    float disk = 1 - smoothstep(11.5,12.5,r);
                    float rim = .72 * saturate(1.12 - abs(r - 10.25));
                    float along = dot(q, float2(-.616, .788));
                    float across = dot(q, float2(.788, .616));
                    float tip = 1 - smoothstep(3.4, 4.38, abs(across) + .379 * abs(along));
                    float3 inset = lerp(float3(.098,.071,.078),float3(.286,.086,.059),_Enemy);
                    float3 edge = lerp(float3(.929,.761,.467),float3(.91,.59,.325),_Enemy);
                    float3 needle = lerp(float3(.53,.308,.129),edge + .137,smoothstep(-.39,.39,across));
                    float3 dial = lerp(lerp(inset,edge,rim),needle,tip);
                    dial = lerp(dial,float3(1,.903,.687),1 - smoothstep(1.18,1.93,r));
                    ink = lerp(ink,dial,disk);
                    a = max(a,disk);
                }
                #if !defined(UNITY_COLORSPACE_GAMMA)
                    ink=GammaToLinearSpace(ink);
                #endif
                a=saturate(a+shine+star*.8)*i.color.a;
                return half4(ink*i.color.rgb*a,a);
            }
            ENDCG
        }
    }
}
