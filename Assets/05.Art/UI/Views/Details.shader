Shader "GameLab/UI/Details"
{
    Properties
    {
        [PerRendererData] _MainTex("Sprite",2D)="white"{}
        _Phase ("Sweep",Range(0,1))=1
        _Crop ("Sprite rectangle",Vector)=(0,0,1,1)
        _Icon ("Intent",2D)="white"{}
        _Tile ("Atlas",Vector)=(0,0,1,1)
        _Health ("Current HP",Float)=1
        _Peril ("Low health and pulse",Vector)=(0,0,0,0)
        _Loss ("Predicted loss",Float)=0
        _Preview ("Prediction",Vector)=(0,0,0,0)
        _Stagger ("Stagger",Vector)=(0,0,0,0)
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
            float4 _Recoil; // last HP fraction, impact age, prior stagger fraction, stagger age
            float _Health;
            half3 polish(half3 displayRGB){
              #ifdef UNITY_COLORSPACE_GAMMA
                return saturate(displayRGB);
              #else
                return GammaToLinearSpace(saturate(displayRGB));
              #endif
            }
            float softLight(float d){return exp2(-d*d);}
            // u is the distance along the true gauge. y is -1 at the lower rim,
            // +1 at the upper rim. The residual trail is never filled life.
            half3 enamel(float u,float y,float across,float enemy) {
                float v=saturate(y*.5+.5);
                float old=_Recoil.x,age=_Recoil.y;
                float fresh=1-smoothstep(.06,.96,age);
                float extent=abs(old-_Health)*across;
                float strength=saturate(extent/54);
                float healed=step(old,_Health);
                float f=u*across;
                float px=max(.55,fwidth(f));
                float edge=(_Health-u)*across;
                float change=1-smoothstep(.47,.87,age);
                float live=saturate(.5+edge/px)*step(.00001,_Health);
                float core=.34+.5*v+.095*sin(3.14159*v);
                float top=softLight((y-.68)*7.6);
                float foot=softLight((y+.74)*8);
                float fold=1-smoothstep(-.14,.19,y-.19);
                float cut=abs(frac(u*10-.035*y)-.5);
                float facet=sin(u*14+v*2.2)*.035;
                float facetEdge=saturate((cut*2-abs(y))*5+.5);
                float back=step(.5,frac(u*10-.035*y));
                float bevel=(.038+.08*back)*facetEdge-.052;
                float shade=lerp(facet, .08*(1-cut*3.2)+.048*step(.24,cut)+bevel,_Cut);
                half3 ruby=lerp(half3(.38,.037,.08),half3(1,.32,.13),saturate(core+shade-.05*_Cut));
                ruby.r+=.075+.06*foot;
                ruby.g+=.047*v;
                ruby+=_Cut*half3(.012,-.062,.048);
                ruby+=half3(.030,.025,.015)*enemy;
                ruby.b+=.028*v;
                ruby+=half3(.16,.255,.18)*top+half3(.21,.064,.032)*foot;
                ruby+=half3(.055,.092,.092)*(1-fold);
                ruby-=half3(.082,.054,.025)*smoothstep(.76,1,abs(y));
                half3 recess=lerp(half3(.062,.032,.057),half3(.21,.088,.066),saturate(1-v));
                recess+=half3(.069,.039,.016)*foot;
                float travel=smoothstep(.07,.72,age);
                float tip=lerp(old,_Health,travel);
                float d=f-tip*across;
                float span=saturate(.5+(min(old,_Health)-u)*-across/px)*saturate(.5+(max(old,_Health)-u)*across/px);
                float sweep=softLight((d+.9*y)/lerp(3.25,9,strength));
                float blade=softLight((d+(1-healed)*y*2.5)/max(.85,px));
                // On loss the darker band contracts into the new edge. On recovery
                // the new life is immediately real, and only its reflection travels.
                float residual=span*(1-healed)*change*saturate(.5-d/px);
                float engraving=smoothstep(.62,.95,cos((f+2.7*y)*.91));
                float wear=(.13+.2*_Cut)*engraving;
                half3 lacquer=lerp(half3(.30,.044,.048),half3(.58,.185,.074),v);
                lacquer+=half3(.11,.096,.062)*top;
                lacquer*=1-wear;
                recess=lerp(recess,lacquer,residual*(.88-.24*age));
                float filament=softLight(y*6.1);
                float weave=softLight((y-.33*sin(d*.29))*7.2);
                float bead=saturate(.5*softLight(edge/2.1)+.42*softLight(edge/1.06));
                ruby=lerp(ruby,half3(1,.80,.41),bead*(.59+.22*_Cut));
                half3 ink=lerp(recess,ruby,live);
                float pin=1-smoothstep(.25,.98,abs(frac(u*10+.5)-.5)*across*.10);
                // The HP cuts stop at the shoulders. Leave the middle ribbon intact
                // so it cannot read as a second row of stagger counters.
                float shoulder=lerp(smoothstep(.38,.72,abs(y)),smoothstep(.06,.68,y),enemy);
                float divisions=1;
                float nick=pin*divisions*shoulder*step(2,min(f,across-f));
                ink=lerp(ink,half3(.23,.108,.063),nick*(.88-.1*enemy));
                float spark=softLight((abs(frac(u*10+.5)-.5)*across*.1-1.1)*1.3);
                ink+=half3(.33,.25,.16)*spark*nick;
                float mid=abs(f-across*.5);
                float notch=saturate(1.45-mid-1.7*(1-y));
                ink=lerp(ink,half3(1,.852,.53),.84*_Cut*notch);
                float glint=softLight(edge/7)*softLight(y*2.8);
                ink+=half3(.18,.133,.089)*glint*step(.0001,_Health)*(.16+.84*live);
                half3 resting=ink;
                half3 energy=lerp(half3(1,.54,.18),half3(.42,1,.88),healed);
                float hit=softLight((age-.10)*8.7);
                ink+=energy*(span*.23*hit+(.34+.13*_Cut)*sweep*fresh+blade*.47*fresh);
                ink+=lerp(energy,half3(1,.95,.81),.37)*_Cut*(filament*.58+weave*.34)*change*span;
                float returnGlow=softLight((age-.59)*5.7);
                ink+=energy*glint*returnGlow*fresh*(.5+.20*strength);
                // Preserve a real sliver of red even when just one point remains.
                float last=saturate((12-_Health*across)/8)*live;
                return polish(lerp(ink,resting,last*(.78-.12*healed)));
            }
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
            #else
            sampler2D _Icon;
            float _Loss;
            float4 _Preview,_Stagger;
            // Use the plate's existing forecast. A preview is hatched and recedes
            // on pointer exit. No recoil is inferred from a forecast.
            half3 projected(float2 p,half3 color){
                float u=saturate((p.x-30)/140);
                float width=max(.8,fwidth(p.x));
                float amount=(u-_Health+_Loss)*140;
                float trace=saturate(.5+amount/width)*saturate(.5+(_Health-u)*140/width)*_Preview.x;
                float z=(82.5-p.y)*.125;
                float mark=smoothstep(-.14,.68,cos((p.x-.55*p.y)*1.09));
                float sheen=softLight((amount/max(140*_Loss,.001)-_Preview.y)*7.5);
                float lead=softLight(amount/width)*_Preview.x;
                half3 honey=lerp(half3(.66,.35,.10),half3(1,.88,.55),saturate(.08+.56*z+.23*mark+.42*sheen));
                color=lerp(color,polish(honey),trace);
                return lerp(color,polish(half3(1,.96,.75)),lead);
            }
            void groggyTrack(float2 p, inout half4 skin){
                float2 q=abs(p-float2(100,90.35));
                float edge=max(max(q.x-70.5,q.y-2.70),q.x+q.y-71.84);
                float px=max(.62,fwidth(p.x));
                float u=saturate((p.x-30)/140);
                float unit=140/max(1,_Stagger.w);
                float count=u*_Stagger.w;
                float split=abs(frac(count+.5)-.5)*unit;
                float v=saturate((90.35-p.y)*.2+.50);
                float bright=_Stagger.z;
                float age=_Recoil.w;
                float dx=(_Stagger.x-count)*unit;
                float solid=saturate(.5+dx/px)*step(.0001,_Stagger.x);
                float remaining=(_Stagger.y-count)*unit;
                float adding=saturate(.5+remaining/px)*step(.001,_Stagger.y);
                float mark=.5+.5*cos((p.x+.73*p.y)*1.45);
                float heat=lerp(v,.76*v+.24*step(.32,frac(count)),_Cut);
                half3 brass=lerp(half3(.36,.19,.085),half3(.92,.7,.38),v);
                half3 amber=lerp(half3(.79,.39,.05),half3(1,.90,.39),saturate(heat+.14));
                amber=lerp(amber,half3(1,.965,.64),.58*bright);
                half3 forecast=lerp(half3(.4,.235,.13),half3(1,.945,.68),.63*mark+.35*v);
                half3 pit=lerp(half3(.084,.068,.093),half3(.18,.13,.12),1-v);
                half3 fill=lerp(lerp(pit,forecast,adding),amber,solid);
                float gap=(1-smoothstep(.15,px*1.02,split))*(.38+.25*_Cut);
                float window=1-smoothstep(.68,.97,age);
                // A single spark runs to the filled edge. At the threshold, the
                // reflection races back over the ten rivets like a struck string.
                float wave=smoothstep(.20,.85,age);
                float echo=softLight((dx-140*wave)/(10+7*wave))*bright*window;
                float beat=softLight((age-.29)*7.5)*window;
                float fresh=step(_Recoil.z*140-1,u*140)*solid*window;
                float impact=softLight(dx/3.7)*window+.65*fresh*beat;
                float shine=echo+impact+bright*beat*.37;
                fill=lerp(fill,half3(.122,.059,.024),gap*(1-.87*saturate(shine)));
                fill=lerp(fill,half3(1,.99,.86),saturate(shine));
                float inset=smoothstep(.00,1.02,-edge);
                half3 rail=lerp(brass,fill,inset);
                rail+=half3(.17,.18,.23)*shine;
                float rim=saturate(.58-edge);
                float shadow=saturate(1.67-edge);
                skin.rgb=lerp(skin.rgb,polish(half3(.101,.038,.027)),shadow);
                skin.rgb=lerp(skin.rgb,polish(rail),rim);
                float glitter=saturate((.66*impact+.72*echo)*softLight(q.y*.26));
                skin.rgb=lerp(skin.rgb,polish(half3(1,.847,.46)),glitter*(1-rim));
                skin.a=max(skin.a,max(.96*shadow,glitter));
            }
            half4 enemyPlate(float2 uv){
                float2 p=float2(uv.x,1-uv.y)*float2(200,102);
                if(p.y<45&&p.x>61&&p.x<156)
                    uv.x=lerp(97,156,(p.x-61)/95)/200;
                half4 skin=tex2D(_MainTex,uv);
                float2 local=(p-float2(55,13))/28;
                half4 icon=tex2D(_Icon,_Tile.xy+float2(local.x,1-local.y)*_Tile.zw);
                if(all(local>=0)&&all(local<=1))skin.rgb=lerp(skin.rgb,icon.rgb,icon.a);
                UNITY_BRANCH if(p.y>=74.5&&p.y<=82.5&&p.x>=29.5&&p.x<=170.5) {
                    float t=saturate((p.x-30)/140);
                    half3 stone=enamel(t,(78.5-p.y)/4,140,1);
                    if(_Loss>.00001)stone=projected(p,stone);
                    // Follow the existing brass sockets instead of painting over
                    // the original rounded corners of the two plate variants.
                    float dx=max(abs(p.x-100)-66.15,0);
                    float roundness=length(float2(dx,p.y-78.5))-4.01;
                    float face=saturate(.57-roundness/max(.70,fwidth(p.x)));
                    half3 bevel=skin.rgb*lerp(.14,1,step(.985,_Health));
                    skin.rgb=lerp(bevel,stone,face);
                }
                UNITY_BRANCH if(_Stagger.w>0&&p.y>84.5&&p.y<96.5&&abs(p.x-100)<74)
                    groggyTrack(p,skin);
                return skin;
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
