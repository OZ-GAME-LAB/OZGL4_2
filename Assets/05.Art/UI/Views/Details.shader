Shader "GameLab/UI/Details"
{
    Properties
    {
        [PerRendererData] _MainTex("Sprite",2D)="white"{}
        _Phase ("Sweep",Range(0,1))=1
        _Crop ("Sprite rectangle",Vector)=(0,0,1,1)
        _Icon ("Intent",2D)="white"{}
        _Tile ("Atlas",Vector)=(0,0,1,1)
        _Barrier ("Shield", Float) = 0
        _BarrierLight ("Shield edge", Float) = 0
        _Health ("Current HP",Float)=1
        _Peril ("Low health and pulse",Vector)=(0,0,0,0)
        _Loss ("Predicted loss",Float)=0
        _Preview ("Prediction",Vector)=(0,0,0,0)
        _Stagger ("Stagger",Vector)=(0,0,0,0)
        _Readout ("Plate and tab",Vector)=(152,63,15,84)
        _Tracks ("HP and stagger",Vector)=(37,14,5,4)
        _Signal ("Timing and intent",Vector)=(41,60,19,19)
        _Choice ("Focus",Vector)=(0,1,0,0)
        _Recoil ("Feedback",Vector)=(1,1,0,1)
        _StencilComp ("Stencil comparison", Float)=8
        _Stencil ("Stencil", Float)=0
        _StencilOp ("Operation", Float)=0
        _StencilWriteMask ("Write", Float)=255
        _StencilReadMask ("Read", Float)=255
        _ColorMask ("Color mask", Float)=15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip("Clip",Float)=0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "CanUseSpriteAtlas"="True" }
        Stencil { Ref [_Stencil] Comp [_StencilComp] Pass [_StencilOp] ReadMask [_StencilReadMask] WriteMask [_StencilWriteMask] }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode] Blend SrcAlpha OneMinusSrcAlpha ColorMask [_ColorMask]
        Pass
        {
            CGPROGRAM
            // 명패와 체력 경고의 첫 프레임에 에디터의 임시 단색이 나타나지 않게 한다.
            #pragma editor_sync_compilation
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_local _ DETAIL_LIFE DETAIL_MONSTER DETAIL_PRINT DETAIL_PERIL
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            struct V { float4 vertex:POSITION; fixed4 color:COLOR; float4 uv:TEXCOORD0; };
            struct F { float4 pos:SV_POSITION; fixed4 color:COLOR; float2 uv:TEXCOORD0; float2 xy:TEXCOORD1; float2 mount:TEXCOORD2; };
            sampler2D _MainTex;
            float _Phase;
            static const float _Cut=1;
            float4 _ClipRect,_Crop;
            F vert(V i){
                F o; o.pos=UnityObjectToClipPos(i.vertex);o.uv=i.uv.xy;o.mount=i.uv.zw;o.xy=i.vertex.xy;o.color=i.color;return o;
            }
            float4 _Tile;
          #if defined(DETAIL_LIFE) || defined(DETAIL_MONSTER)
            #include "BattleVitals.cginc"
            #ifdef DETAIL_LIFE
            half4 heartStone(float2 uv) {
                float w=max(_Tile.x,1),h=max(_Tile.y,1);
                float y=uv.y*2-1;
                float2 sparkAt=float2((uv.x-_Health)*w,y*.5*h);
                float age=_Recoil.y;
                float healing=step(_Recoil.x,_Health);
                float progress=smoothstep(.07,.72,age);
                float lightEnd=(_Recoil.x-_Health)*w*(1-progress);
                float decay=1-smoothstep(.21,.93,age);
                float first=softLight((age-.09)*7.8), settle=softLight((age-.64)*7);
                float dx=sparkAt.x-lightEnd;
                half3 hue=lerp(half3(1,.52,.19),half3(.52,1,.84),healing);
                half3 gold=lerp(hue,half3(1,.98,.82),.68);
                float distanceFromLine=max(abs(sparkAt.y)-.5*h,max(-uv.x,uv.x-1)*w);
                float cover=saturate(.52-distanceFromLine/max(.6,fwidth(sparkAt.y)));
                float endDistance=min(uv.x,1-uv.x)*w;
                half3 color=enamel(uv.x,y,w,0);
                float tip=softLight(sparkAt.x/1.45)*softLight(sparkAt.y/3.75);
                float edgeLight=step(.001,_Health)*step(_Health,.999);
                color=lerp(color,polish(half3(1,.792,.45)),tip*edgeLight*.17);
                half4 jewel=half4(color,cover);
                // Restrict the extra particle calculations to moving frames.
                UNITY_BRANCH if(age<1.0){
                    // A fine lens glint at the exact edge. The short travelling glint
                    // meets this point without changing the value or the text.
                    float core=softLight(dx/2)*softLight(sparkAt.y/3);
                    float burst=softLight(dx/(14+4*_Cut))*softLight((sparkAt.y+dx*.16*_Cut)/.97)
                        +softLight((dx-sparkAt.y*.16*_Cut)/.85)*softLight(sparkAt.y/11);
                    float fire=softLight(dx/13)*softLight(sparkAt.y/10);
                    float beams=((1.25*core+.75*burst)*(first+settle+.24)+.34*fire)*decay;
                    // Hot chippings rise then fall. Recovery sends lighter, finer sparks up.
                    float sparks=0;
                    [unroll]for(int n=0;n<6;n++){
                        float k=n+.5;
                        float delay=frac(k*.39)*.24;
                        float t=saturate((age-delay)*1.48);
                        float left=lerp(.9,.35,healing)*((n%2)*2-1);
                        float speedX=left*(7+frac(k*.64)*19);
                        float speedY=8+frac(k*.31)*15;
                        float leap=lerp(4*t*(1-t),1-(1-t)*(1-t),healing);
                        float origin=_Health*w+lightEnd*.28;
                        float inward=1-smoothstep(4,20,min(origin,w-origin));
                        speedX=lerp(speedX,(origin<w*.5?1:-1)*abs(speedX),inward);
                        float x=sparkAt.x-speedX*t-lightEnd*.28;
                        float dy=sparkAt.y-speedY*leap+2.4*(1-healing);
                        float2 r=float2(x+.33*left*dy,dy);
                        float star=max(0,1-abs(r.x)/1.54-abs(r.y)/(1.58+1.12*_Cut));
                        sparks+=(star+softLight(length(r)*.49)*.23)*smoothstep(.0,.16,t)*(1-smoothstep(.47,.96,t));
                    }
                    // Fade inside the mesh margin. Otherwise a heal from 1 HP cuts a
                    // vertical cyan rectangle into the brass end cap.
                    float glow=(beams+sparks*1.42)*smoothstep(-7.7,4.4,endDistance);
                    float outside=saturate(glow)*smoothstep(0,5.5,20.5-sparkAt.y)*smoothstep(0,4.8,sparkAt.y+14.5);
                    float last=saturate((12-_Health*w)/8)*(1-smoothstep(-.5,1.5,sparkAt.x));
                    glow*=1-.83*last;
                    half3 light=polish(lerp(hue,gold,saturate(glow*1.2)));
                    color=lerp(color,light,saturate(glow*.91));
                    jewel=half4(lerp(light,color,cover),max(cover,outside));
                }
                return jewel;
            }
            #endif
            #endif
          #if defined(DETAIL_PERIL)
            float4 _Peril;
            // Each corner reaches along both edges without closing across their midpoints.
            half4 vignette(float2 uv, float2 pixel)
            {
                float severity = saturate(_Peril.x);
                float pulse = saturate(_Peril.y);
                float2 d = min(uv, 1 - uv);
                float reach = lerp(.75, 1, severity) * (.958 + .042 * pulse);
                float depth = lerp(.70, 1, severity) * (.885 + .135 * pulse);
                float2 extent = float2(.484, .493) * reach;
                half4 result = half4(0,0,0,0);
                UNITY_BRANCH if (all(d < extent))
                {
                    float2 fraction = d / extent;
                    float2 arc = 1 - smoothstep(float2(.058, .05), float2(1, 1), fraction);
                    // The long falloff follows the rim, the inner falloff sweeps round the corner.
                    float2 innerSize = float2(.066,.101) * depth;
                    float2 v = d / innerSize;
                    float2 fringe = (1 - smoothstep(0, 1, v * (.72 + .28 * fraction.yx))) * arc.yx;
                    float sweep = 1 - (1-fringe.x) * (1-fringe.y);
                    float r = length(d * float2(1.57,1.0)) / depth;
                    float arch = 1 - smoothstep(0,.288,r);
                    float border = dot(exp2(-6.0*v),arc.yx);
                    float edge = 1 - exp2(-1.5*border);
                    float core = 1 - smoothstep(.008,.213,r);
                    float light = (.39*sweep+.24*arch+.14*edge);
                    float alpha = severity * light * lerp(.76,1.07,pulse);
                    float3 stain = float3(.690,.089,.062);
                    stain += float3(.066,.018,.011) * pulse;
                    stain = lerp(stain, float3(.286,.015,.048),saturate(.64*core+.27*edge+.15*arch));
                    float dither = frac(52.982 * frac(dot(pixel, float2(.06711056,.00583715)))) - .5;
                    #ifndef UNITY_COLORSPACE_GAMMA
                      stain = GammaToLinearSpace(stain);
                    #endif
                    result = half4(stain,saturate(alpha + saturate(6*alpha)*dither/255));
                }
                return result;
            }
          #endif
            fixed4 frag(F i):SV_Target{
              #if defined(DETAIL_LIFE)
                half4 col=heartStone(i.uv)*i.color;
              #elif defined(DETAIL_MONSTER)
                half4 col=enemyPlate(i.uv)*i.color;
              #elif defined(DETAIL_PERIL)
                half4 col=vignette(i.uv,i.pos.xy)*i.color;
              #elif defined(DETAIL_PRINT)
                half4 col=tex2Dbias(_MainTex,float4(i.uv,0,-1.35))*i.color;
              #else
                fixed4 src=tex2D(_MainTex,i.uv);
                float2 p=(i.uv-_Crop.xy)/max(_Crop.zw,0.00001);
                float lane=abs(dot(p,float2(.64,-.36))+.36-lerp(-.11,1.11,_Phase));
                float light=(.6*exp2(-1200*lane*lane)+.4*exp2(-72*lane*lane))*sin(3.14159*_Phase);
                fixed4 col=i.color;
                col.a*=src.a*light*(.44+.56*dot(src.rgb,float3(.3,.56,.14)));
              #endif
                #ifdef UNITY_UI_CLIP_RECT
                    col.a*=UnityGet2DClipping(i.xy,_ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                    clip(col.a-.001);
                #endif
                return col;
            }
            ENDCG
        }
    }
}
