Shader "GameLab/Bag/Living Eye"
{
    Properties
    {
        [PerRendererData] _MainTex("Bag",2D)="white"{}
        _Iris("Iris detail",2D)="white"{}
        _Gem("Iris",Color)=(1,.6,.2,1)
        _Leather("Lid",Color)=(.3,.15,.1,1)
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
            #pragma target 3.5
            #pragma editor_sync_compilation
            #pragma multi_compile_local _ BAG_CLOCKWORK BAG_WORKSHOP BAG_ECLIPSE
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex,_Iris;
            float4 _EyeUV;
            float4 _Shape, _Upper, _Lower, _Focus, _Paper;
            float4 _Gem, _Leather, _Seam;
            float _Vowel;
            struct V {float4 v:POSITION;float4 c:COLOR;float2 uv:TEXCOORD0;};
            struct F {float4 v:SV_POSITION;float4 c:COLOR;float2 uv:TEXCOORD0;};
            F vert(V a){F o;o.v=UnityObjectToClipPos(a.v);o.c=a.c;o.uv=a.uv;return o;}
            float curve(float4 y,float t){
                float u=1-t;
                return dot(y,float4(u*u*u,3*u*u*t,3*u*t*t,t*t*t));
            }
            float4 _Facet;
            float _Finish, _Movement;
            float3 _Stroke;
            float4 _Rest;
            // Only one glint can cross a material at a time.
            float2 action(){
                float w=saturate(_Stroke.y*4.);
                float carry=_Rest.y*(1-w);
                return float2(_Stroke.y>=carry?_Stroke.x:_Rest.x,max(carry,_Stroke.y));
            }
            // Only shade the coloured fibres already present in the painting.
            // There is no extra silhouette or alpha pass.
            float3 reflectDetail(float3 base, float2 pt)
            {
                float2 beat=action();
                if(beat.y<=0 || _Facet.z<=0)return base;
                // Mirror the polish on the two cut stones. Each one catches the light at a different angle.
                bool pair=(_Finish==2 && _Facet.x<100 && pt.x>240);
                float2 pointOnFlap=pair ? float2(480-pt.x,pt.y) : pt;
                float2 v=(pointOnFlap-_Facet.xy)/max(_Facet.zw,1);
                float r2=dot(v,v);
                if(r2>1) return base;
                float mask=(1-smoothstep(.56,1.0,r2))*beat.y;
                float u=beat.x;
                float energy=dot(base,float3(.275,.6,.125));
                float warm=saturate((base.r-base.b)*4);
                float3 hue=float3(1,.72,.42);
                float k=smoothstep(.035,.48,energy);
                float axis=v.x+v.y*.32;
                float width=.27;
                float shift=u*1.82-.91;
                if(_Finish<.5) {
                    k*=.29+.71*warm;
                }else if(_Finish<1.5){
                    hue=float3(.80,.91,1);
                    k*=1-.64*warm;
                    axis+=.095*sin(5*v.y);
                    width=.36;
                }else if(_Finish<2.5){
                    k=smoothstep(.05,.46,max(base.r,base.b))*(1-smoothstep(.02,.36,base.g));
                    hue=pair?float3(.58,.78,1):float3(1,.82,.79);
                    axis=v.x-.53*v.y+(pair?.4:0);
                    width=.21;
                }else if(_Finish<3.5){
                    k=smoothstep(.005,.135,base.g-base.b)*smoothstep(-.03,.12,base.g-base.r);
                    hue=float3(.32,1,.60);
                    axis+=.08*sin(8*v.y);
                    width=.52;
                }else if(_Finish<5.5){
                    return base;
                }else if(_Finish<6.5){
                    // The wax impression catches light on its bevel, never on the paper.
                    k=smoothstep(.032,.25,base.r)*(1-smoothstep(.06,.14,base.g))*warm;
                    hue=float3(1,.61,.39);
                    axis=v.x-.38*v.y;
                    width=.30;
                }else if(_Finish<7.5){
                    k=smoothstep(.04,.35,base.g)*smoothstep(.02,.34,base.b);
                    axis=v.x+v.y*.11;
                    hue=float3(1,.88,.67);
                    width=.38;
                }else{
                    k=smoothstep(.095,.47,base.r)*smoothstep(.065,.31,base.r-base.g)*(1-smoothstep(.018,.11,base.b));
                    axis=-v.y+.21*v.x;
                    hue=float3(1,.32,.034);
                    width=.44;
                }
                float a=(axis-shift)/width;
                float highlight=exp2(-a*a*1.7);
                float back=exp2(-.84*(a-1.18)*(a-1.18));
                float3 glint=(.19+.24*sqrt(max(energy,0)))*hue*(1-base*.65);
                return base+mask*k*(glint*highlight-base*.093*back);
            }
            #if defined(BAG_CLOCKWORK)
            #include "Clockwork.cginc"
            #elif defined(BAG_ECLIPSE)
            #include "Eclipse.cginc"
            #elif defined(BAG_WORKSHOP)
            #include "Workshop.cginc"
            #endif
            // The end of the flap overlaps the folding gussets. Only the two
            // wings extend down over the pocket, leaving the action area clear.
            float4 tuckedEdge(float4 art,float2 p,float tuck)
            {
                float x=abs(p.x-240);
                float span=saturate(1-(x-208)*(x-208)/1681)*smoothstep(170,196,x);
                #if defined(BAG_ECLIPSE)
                // The two horn tips turn back in. Trace the gold return on the
                // original leather instead of intersecting it with the mana rail.
                float v=(p.y-228.6)*(852./401.4)+508.;
                float u=522.5-x*(852./401.4);
                float inside=22.5+.00158*(v-642)*(v-642)-9.*smoothstep(667,711,v);
                float tip=min((inside-u)*.47,(709-v)*.39);
                float baseLine=247.45-p.y+tuck*(4.3*smoothstep(180,211,x)
                    +11*smoothstep(211,231,x));
                float overlap=saturate(1-abs(baseLine-tip)/6);
                float cover=max(baseLine,tip)+1.5*overlap*overlap;
                float rim=tuck*smoothstep(182,210,x);
                art.rgb*=1-.42*rim*exp2(-abs(cover)*.64);
                art.rgb+=float3(.40,.202,.061)*rim*(1-smoothstep(.18,1.12,abs(cover-1.2)));
                art.a*=smoothstep(-.49,.48,cover);
                return art;
                #else
                float drop=max(0,20.4*sqrt(span)-7*smoothstep(235,250,x));
                #if defined(BAG_WORKSHOP)
                // Plate, scalloped scales, and hanging cloth have different hems.
                float shoulder=smoothstep(171,200,x);
                if(_Movement==14 || _Movement==9)
                    drop=shoulder*max(0,30-abs(x-218)*.91);
                else if(_Movement==11 || _Movement==16)
                    drop=shoulder*max(0,29-abs(x-207)*.68);
                else if(_Movement==7 || _Movement==15 || _Movement==6 || _Movement==4)
                    drop=shoulder*(17+8*smoothstep(204,228,x)-19*smoothstep(225,252,x));
                else if(_Movement==10)
                    drop=shoulder*(17+6*cos(.135*(x-211)));
                #endif
                float edge=247.45+drop*tuck;
                float dist=edge-p.y;
                float rim=tuck*smoothstep(151,179,x);
                float thickness=1-smoothstep(.1,1.58,abs(dist-1.36));
                float3 glint=(.23+.77*saturate(art.r*4))*float3(.30,.151,.051);
                art.rgb*=1-rim*(.45*exp2(-abs(dist)*.34)+.42*exp2(-abs(dist-3.25)*1.55));
                art.rgb+=rim*thickness*glint;
                art.a*=smoothstep(-.37,.54,dist);
                return art;
                #endif
            }
            float4 frag(F i):SV_Target
            {
                float4 art=tex2D(_MainTex,i.uv);
                float2 p=_Paper.xy+float2(i.uv.x,1-i.uv.y)*_Paper.zw;
                #if defined(BAG_CLOCKWORK)
                art.rgb=clockTrain(art.rgb,i.uv,_Rest.x,_Rest.y);
                #elif defined(BAG_ECLIPSE)
                art=eclipseFlap(art,i.uv);
                art.rgb=eclipseVault(art.rgb,i.uv,_Stroke.x,_Stroke.y);
                #else
                art.rgb=reflectDetail(art.rgb,p);
                #if defined(BAG_WORKSHOP)
                art=apparatus(art,i.uv,_Movement,_Stroke.x,_Stroke.y);
                #endif
                #endif
                if(p.y>224)return tuckedEdge(art,p,_Stroke.z)*i.c;
                if(_Vowel>.001 && p.y>150 && p.y<216){
                    float dx=p.x-_Seam.x;
                    float dy=p.y-_Seam.y;
                    if(_Seam.w>.5){
                        // The orrery and the iron grille have no zipper. Their resonating cores glow through brass.
                        float star=length(float2(dx,dy-12));
                        float vent=(1-smoothstep(1.6,3.2,abs(frac((abs(dx)-3.4)/15.2)-.5)*15.2))
                                  *smoothstep(9,20,abs(dx))*(1-smoothstep(56,67,abs(dx)))
                                  *(1-smoothstep(7,14,abs(dy+abs(dx)*.29-8)))*(1-smoothstep(.045,.24,art.r));
                        float light=_Seam.w>1.5?vent:exp(-abs(star-9)*.42)+.63*exp(-star*.12);
                        art.rgb+=float3(.24,.61,1)*light*_Vowel*smoothstep(150,160,p.y);
                    }else if(_Seam.x>0 && dx>-48 && dx<34){
                        // Use the curved brass track as two hinged lips and shade the gap between them.
                        float x=(dx+7)/41;
                        float y=dy+_Seam.z*dx*dx/3600;
                        float gap=_Vowel*11*pow(saturate(1-x*x),1.45);
                        float high=-gap*.31, low=gap*.69;
                        float shift=y<high ? high : (y>low ? low : y);
                        float2 tap=i.uv+float2(0,shift*(1-smoothstep(6,18,abs(y)))/_Paper.w);
                        // The welt under the eclipse zipper is a second overlapping piece.
                        // Keep that surface wherever the speaking lips have stopped moving.
                        float4 jaw=tex2D(_MainTex,tap);
                        art=lerp(art,jaw,1-smoothstep(11,17,abs(y)));
                        float edge=min(y-high,low-y);
                        float3 inside=lerp(float3(.018,.003,.004),float3(.155,.029,.017),smoothstep(0,6,y));
                        inside+=float3(.12,.035,.006)*exp(-abs(y-low+1)*1.4);
                        art.rgb=lerp(art.rgb,inside,smoothstep(-.35,.85,edge)*saturate(gap));
                    }
                }
                float t=(p.x-_Shape.x)/(_Shape.y-_Shape.x);
                if(t<=0||t>=1||p.y<83||p.y>170)return art*i.c;
                float hi=curve(_Upper,t),lo=curve(_Lower,t);
                float edge=min(p.y-hi,lo-p.y);
                if(edge < -1.5)return art*i.c;
                float bx=248.585+_Focus.x*(_Shape.y-_Shape.x)*.225;
                float u=saturate((bx-_Shape.x)/(_Shape.y-_Shape.x));
                float a=curve(_Upper,u),b=curve(_Lower,u);
                float by=clamp(123.197+_Focus.y*8,a+(b-a)*.37,b-6);
                float2 q=(p-float2(bx,by))/(_Shape.z*(1+_Focus.w));
                float d=length(q);
                float2 uv=lerp(_EyeUV.xy,_EyeUV.zw,saturate(float2(q.x,-q.y)*.5+.5));
                float3 sampleEye=tex2D(_Iris,uv).rgb;
                float lum=dot(sampleEye,float3(.63,.31,.06));
                float3 iris=_Gem.rgb*(lum*1.36+.035);
                iris=lerp(iris,sampleEye,smoothstep(.63,.90,lum));
                if(_Shape.w>.5) {
                    float arc=atan2(q.y,q.x);
                    float rays=.9+.1*sin(arc*111+sin(arc*32)*3)+.1*sin(arc*153+d*5);
                    iris=_Gem.rgb*rays*(.45+1.42*smoothstep(.03,.74,d)+.38*q.y);
                    iris+=float3(.76,.44,.035)*exp(-abs(d-.38)*13);
                    iris=lerp(float3(.004,.002,.001),iris,smoothstep(.11,.15,length(q*float2(1,.19))));
                    iris*=1-.94*smoothstep(.78,1,d);
                }
                float2 hit=action();
                if (_Finish>3.5 && _Finish<4.5 && hit.y>0){
                    // Ember reflecting from the lower fibres; keep the central slit black.
                    float side=smoothstep(.13,.29,abs(q.x));
                    float band=exp2(-17*(d-.58)*(d-.58))*side;
                    float f=q.x-(.44-hit.x*.97);
                    float arc=exp2(-3.8*f*f)*smoothstep(-.42,.48,q.y);
                    float coal=band*(.34+.66*arc)*hit.y;
                    float striation=.64+.36*sin(atan2(q.y,q.x+.001)*35+sin(14*d+8*hit.x));
                    float w=.5+.5*striation;
                    iris+=float3(.127,.45,.104)*coal*w;
                    float candle=abs(q.x+.46+.06*sin(14*hit.x)-q.y*.145);
                    iris+=float3(.43,.59,.30)*exp2(-185*candle*candle)*(1-smoothstep(.01,.52,abs(q.y-.29)))*coal;
                }
                #if defined(BAG_ECLIPSE)
                // The same sliver of warm light crosses the upper iris, below the lid.
                float az=atan2(q.y,q.x+.0001)+2.74-1.60*smoothstep(.184,.835,_Stroke.x);
                float arc=exp2(-24*az*az-129*(d-.595)*(d-.595));
                iris+=float3(.69,.385,.17)*arc*(_Stroke.y+.22*_Rest.y);
                #endif
                float3 white=lerp(float3(1,.823,.61),float3(1,.235,.018),_Shape.w);
                float3 eye=lerp(iris,white,smoothstep(.99,1.025,d));
                float blink=saturate(_Focus.z*1.14);
                float top=lerp(hi,lerp(hi,lo,.76),blink);
                float low=lerp(lo,lerp(hi,lo,.76),blink);
                eye*=(.16+.84*smoothstep(0,15,min(p.y-top,(low-p.y)*1.65)))*(.5+2.0*t*(1-t));
                eye+=_Shape.w*float3(1,.97,.9)*(1-smoothstep(.093,.134,length(q-float2(.26,-.24))));
                #if defined(BAG_ECLIPSE)
                eye+=float3(.97,.948,.909)*(1-smoothstep(.082,.136,length(q-float2(.29,-.235))));
                #endif
                eye+=.36*(1-smoothstep(.025,.057,length(q-float2(-.36,.23))));
                float e=min(p.y-top,low-p.y);
                float3 lid=_Leather.rgb*(.54+.35*cos((p.y-hi)*.125)+.28*art.r);
                lid*=.16+.84*smoothstep(0,3,abs(e));
                float3 surface=lerp(lid,eye,smoothstep(-.25,1.1,e));
                art.rgb=lerp(art.rgb,surface,smoothstep(-1.5,1.5,edge));
                return art*i.c;
            }
            ENDCG
        }
    }
}