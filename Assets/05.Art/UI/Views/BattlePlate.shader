Shader "GameLab/UI/Battle Plate"
{
    Properties
    {
        [PerRendererData] _MainTex ("UI", 2D) = "white" {}
        _Icon ("Action", 2D) = "white" {}
        _Tile ("Sprite", Vector) = (0,0,1,1)
        _Health ("Health", Range(0,1)) = 1
        _Stagger ("Current, forecast, full, threshold", Vector) = (0,0,0,0)
        _Loss ("Preview", Range(0,1)) = 0
        _Preview ("Reveal and glint", Vector) = (1,-0.4,0,0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct v2f { float4 vertex : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            v2f vert(appdata_full v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                o.color = v.color;
                return o;
            }
            sampler2D _Icon;
            float4 _Tile;
            float _Focus, _Health, _Loss;
            float4 _Preview, _Stagger;

            // 원본 200×102 명패의 금속 테두리와 순번 인장은 그대로 사용
            sampler2D _MainTex;
            half4 frag(v2f i) : SV_Target
            {
                float2 p = float2(i.uv.x,1-i.uv.y) * float2(200,102);
                float2 uv = i.uv;
                // 가로로 이어지는 가죽 띠의 무늬 없는 가운데를 늘려 아이콘 자리 확보
                if(p.y<45 && p.x>61 && p.x<156)
                    uv.x = lerp(97,156,(p.x-61)/95) / 200;
                half4 skin = tex2D(_MainTex,uv);
                // float2 local = (p - float2(61,12)) / 31;
                float2 local = (p - float2(55,13)) / 28;
                half4 icon = tex2D(_Icon,_Tile.xy+float2(local.x,1-local.y)*_Tile.zw);
                if(all(local>=0) && all(local<=1))skin.rgb=lerp(skin.rgb,icon.rgb,icon.a);

                // 광택과 양쪽 장식은 유지하고 내부 채움만 교체
                if(p.y>=74.5 && p.y<=82.5 && p.x>=29.5 && p.x<=170.5){
                    float f=saturate((p.x-30)/140);
                    float aa=max(fwidth(i.uv.x)*200/140,.001);
                    float health=saturate(.5+(_Health-f)/aa);
                    float loss=saturate(.5+(f-_Health+_Loss)/aa)*step(.0001,_Loss);
                    half3 empty=skin.rgb*half3(.075,.107,.14);
                    // half3 amber=skin.rrr*half3(1,.76,.29);
                    // skin.rgb=lerp(empty,lerp(skin.rgb,amber,loss),health);
                    half3 fill=skin.rgb;
                    if(_Loss>0){
                        float edge=abs(f-_Health+_Loss)/aa;
                        float glint=1-smoothstep(.15,1.05,edge);
                        float r=saturate((f-_Health+_Loss)/max(_Loss,.001));
                        float2 k=float2(r-_Preview.y,(p.y-78.5)*.0018);
                        float sweep=exp(-72*dot(k,k))*.5;
                        float stripe=.5+.5*cos((p.x-.54*p.y)*.86);
                        half3 warm=lerp(skin.rrr*half3(1.06,.77,.32),half3(1,.91,.54),(sweep+stripe*.11)*_Preview.x);
                        fill=lerp(fill,warm,loss*_Preview.x);
                        fill=lerp(fill,half3(1,.96,.72),glint*_Preview.x);
                    }
                    skin.rgb=lerp(empty,fill,health);
                }
                // 체력 아래 그로기 눈금과 다음 타격으로 쌓일 구간
                if (_Stagger.w > 0 && p.y>84.5 && p.y<96.5 && abs(p.x-100)<74) {
                    float2 q = abs(p-float2(100,90.35));
                    float edge = max(q.x-70.5,q.y-2.55);
                    edge = max(edge,q.x+q.y-71.75);
                    float u = saturate((p.x-30)/140);
                    float count = u*_Stagger.w;
                    float split = min(frac(count),1-frac(count))*140/_Stagger.w;
                    float mid = q.x;
                    float active = _Stagger.z;
                    half3 metal=lerp(half3(.16,.086,.042),half3(.55,.33,.13),saturate(.7+(.25*(90.35-p.y))));
                    half3 empty=half3(.012,.017,.021);
                    half3 gold=lerp(half3(.86,.35,.014),half3(1,.86,.095),saturate(.48+.23*(90.35-p.y)));
                    gold=lerp(gold,half3(1,.91,.31),active*.68);
                    half3 added=lerp(half3(.38,.23,.046),half3(1,.97,.57),saturate(.59+.23*(90.35-p.y)));
                    added*=.67+.33*step(.5,frac((p.x+.7*p.y)*.23));
                    float unit = 140/_Stagger.w;
                    half3 fill=lerp(empty,added,saturate(.5+(_Stagger.y-count)*unit)*step(.001,_Stagger.y));
                    fill=lerp(fill,gold,saturate(.5+(_Stagger.x-count)*unit)*step(.001,_Stagger.x));
                    float gap=lerp(1,smoothstep(.08,.84,split),.26);
                    half3 track=lerp(half3(.003,.002,.004),fill,gap);
                    half3 rail=lerp(metal,track,smoothstep(.22,1.08,-edge));
                    rail=lerp(rail,metal,saturate(.91-mid)*.65);
                    float rim=saturate(.5-edge);
                    float shade=saturate(1.9-edge);
                    skin.rgb=lerp(skin.rgb,half3(.012,.005,.004),shade);
                    skin.rgb=lerp(skin.rgb,rail,rim);
                    skin.a=max(skin.a,shade*.96);
                }
                skin*=i.color;
                skin.rgb*=skin.a;
                return skin;
            }
            ENDCG
        }
    }
}
