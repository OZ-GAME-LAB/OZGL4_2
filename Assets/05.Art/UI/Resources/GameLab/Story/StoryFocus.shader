Shader "GameLab/UI/StoryFocus"
{
    Properties {
        [PerRendererData] _MainTex ("Scene",2D)="white" {}
        [HideInInspector] _Ridges ("Forest",2D)="black" {}
    }
    SubShader
    {
        Tags {"Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent"}
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma editor_sync_compilation
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            sampler2D _Ridges;
            float4 _Horizon;
            float4 _Room;
            float4 _Lens; // 초점 거리, 햇살, 등불, 경과 시간
            struct v2f {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;half4 tint:COLOR;};
            v2f vert(appdata_full v){
                v2f o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.uv=v.texcoord.xy;
                o.tint=v.color;
                return o;
            }
            half4 frag(v2f i):SV_Target{
                float2 p=i.uv;
                float r=_Lens.x*lerp(.13,1,smoothstep(.31,.63,p.y));
                if(_Lens.x>3)r=_Lens.x;
                float2 dy=float2(.00052083,.00092593)*r;
                half3 col=tex2D(_MainTex,p).rgb;
                // 대화 때 탁자의 나뭇결을 살리고 먼 나뭇가지만 부드럽게 한다.
                UNITY_BRANCH if(r>.25){
                    half3 b=0;
                    b+=tex2D(_MainTex,p+dy*float2(.98,.13)).rgb;
                    b+=tex2D(_MainTex,p-dy*float2(.98,.13)).rgb;
                    b+=tex2D(_MainTex,p+dy*float2(.33,.89)).rgb;
                    b+=tex2D(_MainTex,p-dy*float2(.33,.89)).rgb;
                    b+=tex2D(_MainTex,p+dy*float2(-.45,.61)).rgb;
                    b+=tex2D(_MainTex,p-dy*float2(-.45,.61)).rgb;
                    b+=tex2D(_MainTex,p+dy*float2(.34,-.25)).rgb;
                    b+=tex2D(_MainTex,p-dy*float2(.34,-.25)).rgb;
                    col=(col+b)*.111111;
                }
                // 지도 촬영 때의 청회색 배경과 실시간 무대의 빈 부분에만 원경을 비춘다.
                UNITY_BRANCH if(_Horizon.x>0 && p.y>1-_Horizon.x){
                    #if defined(UNITY_COLORSPACE_GAMMA)
                        half3 key=half3(.2706,.3804,.438);
                        half3 delta=col-key;
                    #else
                        half3 key=half3(.0595,.1195,.161);
                        half3 delta=(col-key)*half3(2.25,1.53,1.27);
                    #endif
                    float2 skyUV=float2(_Horizon.z+p.x*_Horizon.y,1-(1-p.y)/_Horizon.x);
                    half coverage=1-smoothstep(.019,.093,length(delta));
                    half3 vista=tex2D(_Ridges,saturate(skyUV)).rgb;
                    half w=smoothstep(.005,.105,skyUV.y);
                    col+=w*coverage*(lerp(key,vista*_Horizon.w,.91)-key);
                    col=max(col,0);
                }
                UNITY_BRANCH if(_Lens.y>0){
                    float k=(p.x-.81+.015*sin(_Lens.w*.52))/(1.47-p.y)+.35;
                    float beams=exp2(-85*k*k)+.32*exp2(-900*(k-.18)*(k-.18));
                    beams*=.62+.23*sin(k*77)+.15*cos(k*132);
                    float h=smoothstep(.34,.98,p.y);
                    col=col*half3(.82,.95,.98)+_Lens.y*h*beams*half3(.35,.265,.137);
                }
                UNITY_BRANCH if(_Lens.z>0){
                    float2 pos=float2(p.x-.041,p.y-.322);
                    float2 d=pos*float2(3.9,22.);
                    col+=(.3+col)*half3(.89,.35,.08)*_Lens.z*exp2(-dot(d,d));
                }
                UNITY_BRANCH if(_Room.x>.5){
                    // 먼 산과 불빛의 색을 분리한다. 빛나는 장작과 빵은 원래의 온기를 유지한다.
                    float depth=smoothstep(.31,.62,p.y);
                    float cold=_Room.y, rain=_Room.z;
                    float4 tone=lerp(float4(.57,.65,.69,.82),float4(.22,.29,.49,.68),cold);
                    tone.rgb=lerp(tone.rgb,float3(.29,.42,.49),rain);
                    float3 light=col*lerp(float3(.84,.75,.73),tone.rgb,depth);
                    float f=length((p-float2(.673,.436))*float2(1.63,1));
                    float hearth=_Room.w*exp2(-29*f*f);
                    float warm=hearth*(.71+.032*sin(10*_Lens.w))+.18*(1-depth);
                    light=lerp(light,col*float3(1.08,.79,.64),saturate(warm));
                    light+=float3(.46,.135,.025)*hearth*(.16+.024*sin(7*_Lens.w));
                    float veil=smoothstep(.51,.92,p.y)*.15;
                    col=light+veil*lerp(float3(.11,.17,.18),float3(.037,.063,.127),cold);
                }
                return half4(col*i.tint.rgb,i.tint.a);
            }
            ENDCG
        }
    }
}
