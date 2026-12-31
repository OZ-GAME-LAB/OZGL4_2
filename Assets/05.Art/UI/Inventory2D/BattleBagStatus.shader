Shader "GameLab/UI/BattleBagStatus"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite",2D)="white"{}
        [HideInInspector] _Flight("Flight",Vector)=(0,0,0,0)
        [HideInInspector] _GateSpec("Gate",Vector)=(0,0,0,0)
        [HideInInspector] _PulseSpec("Pulse",Vector)=(0,0,0,0)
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
        Blend One OneMinusSrcAlpha
        ColorMask [_ColorMask]
        Pass
        {
            CGPROGRAM
            #pragma editor_sync_compilation
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            struct V { float4 vertex:POSITION; float4 color:COLOR; float4 uv:TEXCOORD0; float4 relay:TEXCOORD1; };
            struct F { float4 pos:SV_POSITION; half4 color:COLOR; float4 uv:TEXCOORD0; float2 local:TEXCOORD1; float4 relay:TEXCOORD2; };
            float4 _ClipRect;
            F vert(V v)
            {
                F o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.color=v.color;
                o.uv=v.uv;
                o.relay=v.relay;
                o.local=v.vertex.xy;
                return o;
            }

            float3 shade(float3 c)
            {
                #ifdef UNITY_COLORSPACE_GAMMA
                return c;
                #else
                return GammaToLinearSpace(c);
                #endif
            }

            float4 _Flight,_GateSpec,_PulseSpec;
            float ink(float d){return saturate(.5-d/max(.8,fwidth(d)));}
            float sline(float2 p,float2 a,float2 b){float2 l=b-a;return length(p-a-l*saturate(dot(p-a,l)/dot(l,l)));}
            float3 brass(float v){
             float t=saturate(.22+v*.43+.15*cos(v*5.8));
             return lerp(float3(.39,.23,.13),float3(1,.81,.44),t);
            }
            void cover(inout half4 o,float3 c,float a){o=lerp(o,half4(shade(c),1),saturate(a));}
            float boxDistance(float2 p,float w,float h,float r){
             float2 d=abs(p)-float2(w,h)+r;
             return length(max(d,0))+min(max(d.x,d.y),0)-r;
            }
            // 목질 섬유 두 가닥이 겹쳐지며 가방 중앙의 잠금쇠에 걸린다.
            void bindBark(inout half4 color,float2 p,float2 size,float age)
            {
                float extent=min(size.x,size.y);
                float reach=extent*.998;
                const float tilt=.64;
                [unroll]for(int stem=0;stem<2;stem++)
                {
                    float side=stem==0?1:-1;
                    float2 q=p*side;
                    float2 axis=normalize(float2(1,tilt));
                    float x=dot(q,axis), y=dot(q,float2(-axis.y,axis.x));
                    float u=x/(reach*(.99+.067*side));
                    float wind=smoothstep(0,.37,age-stem*.042);
                    float base=saturate((u-.04)*1.12);
                    float onset=smoothstep(.92,1.12,u+wind);
                    float taper=(1-smoothstep(.72,1,u))*smoothstep(.0,.105,u);
                    float wave=sin((2.2*u+.12*side)*3.14159);
                    float off=wave*1.61+sin(6.7*u+side)*.94-3*base*side;
                    float t=(y-off);
                    float radius=(3.04-.71*base+.17*cos(x*.644))*taper;
                    float rim=abs(t)-radius;
                    float fade=onset*smoothstep(0,.34,taper);
                    cover(color,float3(.047,.028,.013),ink(rim-1.16)*fade);
                    cover(color,float3(.165,.108,.056),ink(rim)*fade);
                    float grain=.13*cos(x*.76+t*2+.4*side)+.09*cos(x*.21-t*4.1);
                    float glow=saturate(.38+.42*side*t/max(.1,radius)+grain);
                    float3 tint=lerp(float3(.207,.153,.09),float3(.708,.621,.339),glow);
                    cover(color,tint,ink(rim+.53)*fade);
                    cover(color,float3(.811,.739,.435),.67*ink(abs(t-radius*.38*side)-.23)*fade);
                    float h2=saturate((u-.21)/.52);
                    float y2=t+side*(4.4*sin(h2*3.14159)-2.56*h2);
                    float shoot=abs(y2)-(1.63-.95*h2);
                    float split=fade*smoothstep(.0,.21,h2)*(1-smoothstep(.68,1,h2));
                    cover(color,float3(.066,.06,.032),ink(shoot-.86)*split);
                    cover(color,lerp(float3(.456,.384,.201),float3(.65,.661,.279),h2),ink(shoot)*split);
                    float z=frac((x+side*3.46)/14.2)*14.2-6.7;
                    float a=side*t;
                    float h=saturate((a-1.7)/6.75);
                    float d=abs(z+3.34*h+2.21*h*h)-sin(h*3.14159)*(1.76-.58*h);
                    float leaf=fade*(1-smoothstep(.54,.69,u))*smoothstep(.14,.23,u)*smoothstep(1.4,2.8,a)*(1-smoothstep(7.21,8.67,a));
                    cover(color,float3(.076,.083,.039),ink(d-.78)*leaf);
                    cover(color,lerp(float3(.293,.352,.137),float3(.741,.719,.362),h),ink(d)*leaf);
                }
            }

            sampler2D _MainTex;
            half4 frag(F f):SV_Target{
             float2 wh=_GateSpec.xy;
             float2 p=(f.uv.xy-.5)*wh;
             float m=_Flight.x,n=_Flight.y,age=_Flight.z,before=_Flight.w,clock=_GateSpec.z;
             half4 o=0;
             float3 inkDark=float3(.085,.046,.036),gold=float3(1,.835,.53),whiteHot=float3(1,.954,.82);
             float a=saturate(age*5);
             float beat=4*a*(1-a);
             // The mana shortfall material uses the original icon UVs and the spent-item tint.
             if(m<-.5){
                half4 art=tex2D(_MainTex,f.uv.xy);
                half gray=dot(art.rgb,half3(.24,.65,.11));
                o=half4(gray*_Flight.yzw*f.color.rgb*art.a,art.a);
             }else if(m>8.5){
                float d=length(p);
                cover(o,inkDark,ink(d-10));
                cover(o,brass((p.y-p.x)*.09),ink(d-9));
                cover(o,float3(.038,.15,.11),ink(d-7.7));
                float tick=min(sline(p,float2(-4,0),float2(-1,-3)),sline(p,float2(-1,-3),float2(4,3.5)));
                cover(o,float3(.69,1,.78),ink(tick-1.12));
             }else if(m>7.5){
                // Two brambles draw in from opposite corners, then clasp over the item.
                // Work in cell space so a two-cell shield keeps the same line weight.
                float2 q=p*(54/max(1,clock));
                float2 edge=wh*(27/max(1,clock));
                float2 axis=normalize(edge);
                float diag=length(edge);
                float clasp=smoothstep(.17,.42,age);
                if(_GateSpec.w>1.5) bindBark(o,q,edge,age);
                else
                {
                   [unroll]for(int stem=0;stem<2;stem++){
                     float flip=stem==0?1:-1;
                     float2 w=float2(q.x,q.y*flip);
                     float2 v=float2(dot(w,axis),dot(w,float2(-axis.y,axis.x)));
                     float u=v.x/diag;
                     float height=2.28*sin(v.x*.24+flip*1.7)*(1-u*u);
                     float y=v.y-height;
                     float f=smoothstep(-.08,.055,(age-stem*.045)*3.5-1+abs(u));
                     float k=1-smoothstep(.84,1,abs(u));
                     float radius=(2.91-.68*abs(u)+.32*sin(v.x*1.43))*k*f;
                     float vein=abs(y)-radius;
                     float emerge=f*k;
                     cover(o,float3(.018,.034,.02),ink(vein-1.18)*emerge);
                     cover(o,float3(.13,.234,.112),ink(vein)*emerge);
                     cover(o,float3(.35,.55,.19),ink(vein+.75)*emerge);
                     cover(o,float3(.83,.92,.45),ink(abs(y-.86)-.38)*ink(vein)*emerge);
                     float h=abs(v.x)+stem*3;
                     float leaf=frac((h-6)*.057)*17.54-8.77;
                     float2 tip=float2(leaf,-flip*y*sign(v.x));
                     float l=saturate(tip.y/7.6);
                     float width=(1.92-.99*l)*sin(l*3.14159);
                     float d=abs(tip.x+4.6*l*l+1.2*l)-width;
                     float a=emerge*smoothstep(0,2,tip.y)*(1-smoothstep(6.6,8,tip.y));
                     cover(o,float3(.025,.064,.032),ink(d-1.02)*a);
                     cover(o,lerp(float3(.34,.57,.21),gold,l),ink(d)*a);
                   }
                }
                float2 lockAt=q/max(.02,clasp);
                float disk=length(lockAt);
                cover(o,inkDark,ink(disk-10.65)*clasp);
                cover(o,brass((lockAt.y-lockAt.x)*.081),ink(disk-9.44)*clasp);
                cover(o,float3(.042,.109,.069),ink(disk-8.34)*clasp);
                float release=smoothstep(0,.19,n);
                float2 hoop=lockAt-float2(-1.5,1.8)*release;
                float shackle=length(float2(hoop.x,max(hoop.y-2,0)));
                float latch=min(max(abs(shackle-3),-hoop.y+release*(hoop.x>0?2:-2)),boxDistance(lockAt+float2(0,2),4,3,1));
                cover(o,gold,ink(latch-.7)*clasp);
                cover(o,inkDark,ink(length(lockAt+float2(0,2))-1.24)*clasp);
             }else if(m>6.5){
                float2 start=_PulseSpec.xy, end=_PulseSpec.zw;
                float2 axis=normalize(end-start+float2(.001,.001));
                float2 crosswise=float2(-axis.y,axis.x);
                float3 frost=lerp(float3(.18,.71,1),float3(.69,.47,1),.3);
                float tMax=age*1.11;
                float shine=0,halo=0;
                [unroll]for(int i=0;i<3;i++){
                  if(i+.5>n)break;
                  float a0=tMax-i*.049;
                  float side=(i-(n-1)*.5)*16+before*17;
                  [unroll]for(int j=0;j<7;j++){
                    float u=saturate(a0-.023*j);
                    float t=u*u*(3-2*u);
                    float2 at=lerp(start+crosswise*float(i)*1.2,end,t)+sin(t*3.14159265)*crosswise*side;
                    float2 off=p-at;
                    float l2=dot(off,off);
                    float w=saturate(a0*13)*saturate((1.095-a0)*8);
                    shine+=exp(-l2*.24)*w*(1-j*.13);
                    if(j==0){
                      halo+=exp(-l2*.009)*w;
                      shine+=exp(-min(abs(off.x),abs(off.y))*2.1-length(off)*.15)*w;
                    }
                  }
                }
                o=half4(shade(frost)*halo*.67+shade(lerp(frost,1,saturate(shine*.72)))*shine,saturate(shine+halo*.31));
             }else if(m>3.5){
                // The small inlaid metal seal, anchored within the occupied corner.
                float halfStrip=max(0,(wh.x-21)*.5);
                float d=length(float2(max(abs(p.x)-halfStrip,0),p.y));float r=8.45;
                float3 g=brass((p.y-p.x*.66)/r);
                cover(o,float3(.02,.01,.01),ink(d-r-1.1)*.90);
                cover(o,g,ink(d-r));
                cover(o,lerp(float3(.095,.056,.046),float3(.21,.125,.09),saturate(.5+p.y*.075)),ink(d-r+1.05));
                float2 z=p;
                if(m<4.5){
                 float angle=3.14159*(1-smoothstep(.015,.38,age));
                 z=mul(float2x2(cos(angle),-sin(angle),sin(angle),cos(angle)),p);
                 z=abs(z);
                 float dd=min(sline(z,float2(0,4.45),float2(3.4,4.45)),sline(z,float2(0,0),float2(3.0,3.5)));
                 cover(o,float3(.94,.78,.52),ink(dd-.74));
                 cover(o,gold,ink(max(abs(p.x)-(-p.y-1.1)*.64,abs(p.y+3.3)-1.1))*.84);
                }else if(m<5.5){
                 float2 q=abs(p+float2(halfStrip,0));
                 float glow=.86+.12*cos(clock*2.5);
                 float dd=pow(q.x/4.9,.59)+pow(q.y/7,.59);
                 cover(o,lerp(float3(1,.62,.14),whiteHot,saturate(1-length(q)/5)),ink((dd-1)*5));
                 o.rgb+=float3(.72,.36,.045)*exp(-.08*dot(q,q))*glow;
                 o.rgb+=float3(.32,.16,.05)*exp(-abs(d-r)*.49)*glow;
                }else{
                 float ll=length(float2(p.x,max(p.y-2,0)));
                 float dd=min(abs(ll-3.0),boxDistance(p+float2(0,2),4,3,1));
                 cover(o,gold,ink(dd-.65));
                 cover(o,inkDark,ink(length(p+float2(0,2))-1.18));
                }
                o.rgb+=float3(.44,.23,.06)*exp(-d*d/55)*beat;
             }else{
                bool echo=m<1.5, bottle=m>2.5;
                float x=echo?0:bottle?9.8:(_PulseSpec.z>.5?15:0);
                float span=echo?15:bottle?11:13;
                float radius=echo?5.35:bottle?3.55:5.2;
                float radiusBar=echo?9.2:8.3;
                float rail=boxDistance(p,wh.x*.5-2,radiusBar,radiusBar*.93);
                if(!echo){
                 cover(o,float3(.035,.015,.01),ink(rail-1.1)*.86);
                 cover(o,brass((p.y-abs(p.x*.057))/radiusBar),ink(rail)*.93);
                 cover(o,inkDark+float3(.058,.024,.01)*saturate(.45+p.y*.09),ink(rail+1));
                }else{
                 float ay=abs(p.y);
                 float ax=abs(p.x);
                 cover(o,float3(.03,.06,.11),ink(rail)*.66*saturate((wh.x*.5-ax)/16));
                 cover(o,float3(.73,.54,.3),ink(ay-.53)*saturate((29-ax)/5)*.69);
                }
                if(bottle){
                  float2 z=p+float2(wh.x*.5-13.5,0);
                  float d=_GateSpec.w>.5?min(boxDistance(z,4.6,1.05,.46),boxDistance(z,1.05,4.6,.46)):boxDistance(float2(abs(z.x)-2.1,z.y),.9,3.7,.3);
                  cover(o,_GateSpec.w>.5?float3(.54,.936,.82):gold,ink(d));
                  cover(o,float3(.63,.44,.28),ink(boxDistance(z-float2(9,0),.47,4.6,.22)));
                }
                [unroll]for(int j=0;j<4;j++){
                 if(j==3&&!bottle)break;
                 float2 q=p-float2(x+(j-(bottle?1.5:1.0))*span,0);
                 float t=saturate((age-.05*j)*5.6);
                 float b=4*t*(1-t)*abs(step(j+.5,n)-step(j+.5,before));
                 float on=lerp(step(j+.5,before),step(j+.5,n),smoothstep(0,1,t));
                 float2 u=q/(radius*(1+.17*b));
                 float d=(echo||bottle)?length(u):(.95*abs(u.x)+.86*abs(u.y));
                 float3 metal=brass(u.y-u.x*.48);
                 cover(o,inkDark,ink((d-1.3)*radius));
                 cover(o,metal,ink((d-1.14)*radius));
                 float3 cold=float3(.155,.17,.23),hot=float3(.245,.105,.074);
                 float3 c=echo?float3(.22,.72,.98):bottle?float3(.93,.095,.075):float3(1,.275,.065);
                 float3 rim=echo?float3(.84,.995,1):bottle?float3(1,.62,.43):float3(1,.864,.42);
                 float h=saturate(.47+u.y*.49-u.x*.32);
                 float3 gem=c*(.24+.7*h)+rim*.47*saturate(-u.y*1.3-u.x*.5);
                 if(!bottle&&!echo)gem+=.31*rim*(step(0,u.x)*step(0,u.y)+.55*step(0,-u.x)*step(0,-u.y));
                 gem=lerp(gem,rim,.82*exp(-7.0*dot(u+float2(.29,-.34),u+float2(.29,-.34))));
                 cover(o,lerp((echo?cold:hot)*(.49+.54*(1-h)),gem,on),ink((d-.91)*radius));
                 float peak=exp(-dot(u,u)*.48);
                 o.rgb+=shade(c)*peak*(on*(.25+.046*sin(clock*3-j*.64))+b*.59)*(_GateSpec.w<.5&&bottle?.38:1);
                 o.rgb+=b*exp(-abs(u.y)*12-abs(u.x)*.52)*.35;
                }
             }
             float alpha=f.color.a;
             #ifdef UNITY_UI_CLIP_RECT
             alpha*=UnityGet2DClipping(f.local,_ClipRect);
             #endif
             return o*alpha;
            }
            ENDCG
        }
    }
}
