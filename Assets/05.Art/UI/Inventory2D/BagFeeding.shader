Shader "GameLab/UI/BagFeeding"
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

            sampler2D _MainTex;
            float4 _Flight,_GateSpec,_PulseSpec;
            half4 frag(F f):SV_Target{
             float2 uv=f.uv.xy;
             half4 o=0;
             if(_Flight.x<.5){
               // 지퍼 안쪽만 열고 기존 가죽 윤곽 유지
               float u=uv.x-.5;
               float m=saturate(1-5.4*u*u);
               float h=(1-uv.y)*37;
               float mid=21.65+13*u-34*u*u;
               float amp=_Flight.y*m;
               float hi=mid-8.9*amp;
               float lo=mid+3.05*amp;
               float dy=8.9*amp*smoothstep(0,12,h)*(1-smoothstep(hi-1.4,lo+1.5,h))-3.05*amp*smoothstep(hi-1.4,lo+1.5,h)*(1-smoothstep(30,37,h));
               uv.y-=dy/37;
               o=tex2D(_MainTex,uv)*f.color;
               float inside=amp*smoothstep(hi-.1,hi+2.4,h)*(1-smoothstep(lo-1.6,lo+.8,h));
               o.rgb=lerp(o.rgb,shade(float3(.062,.019,.014)+float3(.126,.027,.005)*smoothstep(hi,lo+.35,h)),inside*.91);
               o.rgb+=shade(float3(.78,.47,.13))*m*_Flight.z*exp(-abs(h-(hi-2))*.72-32*abs(u-_Flight.w));
               o.rgb*=o.a;
             }else if(_Flight.x<1.5){
               // Model coordinates relative to the jaw, in rendered canvas units
               float2 p=_GateSpec.xy+(uv-.5)*_GateSpec.zw;
               float x=p.x/58;
               float y=p.y-(-12-4.6*x+12*x*x);
               float cover=smoothstep(-.8,.8,y+_Flight.z);
               o=tex2D(_MainTex,uv)*f.color;
               if(_PulseSpec.x>.5){
                 float reveal=smoothstep(-2,2,p.x+10-12*_PulseSpec.w);

                 float rim=smoothstep(-1,1,p.y+3+_PulseSpec.y*11-p.x*.014);
                 cover=lerp(1,reveal*max(rim,smoothstep(-6,9,p.x)),_PulseSpec.z);
               }
               float edge=1-smoothstep(0,12,y+_Flight.z);
               if(_PulseSpec.x>.5)edge=1-smoothstep(-8,25,p.x);
               o.rgb*=1-_Flight.y*(.66*edge+_Flight.w*.3);
               o.a*=lerp(1,cover,_Flight.y);
               o.rgb*=o.a;
             }else{
               float t=_Flight.y;
               float2 p=(uv-.5)*float2(250,146);
               float3 honey=shade(float3(1,.68,.25)),hot=shade(float3(1,.947,.76));
               [unroll]for(int j=0;j<9;j++){
                 float k=frac((j+1)*.618034);
                 float side=j%2==0?-1:1;
                 float a=saturate((t-.105*k)*1.28);
                 float b=smoothstep(0,.068,a)*(1-smoothstep(.1+.32*k,.68+.31*k,a));
                 float2 origin=float2(side*(17+32*k),-4+3*k);
                 float2 v=float2(side*(19+43*k),13+105*frac(k*5.7));
                 float2 d=p-origin-a*v+float2(0,a*a*114);
                 float l=length(d);
                 float gleam=exp(-l*.48)*.66+exp(-l*l/(.48+1.8*k));
                 gleam+=.35*exp(-min(abs(d.x),abs(d.y))*2.4-l*.24);
                 o+=half4(lerp(honey,hot,saturate(gleam))*gleam,.46*saturate(gleam))*b;
               }
               o*=_Flight.z;
             }
             #ifdef UNITY_UI_CLIP_RECT
             o*=UnityGet2DClipping(f.local,_ClipRect);
             #endif
             return o;
            }
            ENDCG
        }
    }
}
