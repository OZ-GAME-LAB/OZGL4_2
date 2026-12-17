Shader "GameLab/UI/AstralInlay"
{
    Properties
    {
        [PerRendererData] _MainTex("Art",2D)="white"{}
        _Face("Layer",Float)=0
        _Beat("Time",Vector)=(0,1,1,0)
        _Src("Source",Float)=5
        _Dst("Destination",Float)=10
        _Bounds("Sprite",Vector)=(0,0,1,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "CanUseSpriteAtlas"="True" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend [_Src] [_Dst]
        Pass
        {
            HLSLPROGRAM
            #include "UnityCG.cginc"
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            struct V {float4 vertex:POSITION; half4 color:COLOR; float2 uv:TEXCOORD0;};
            struct P {float4 pos:SV_POSITION; half4 color:COLOR; float2 uv:TEXCOORD0;};
            sampler2D _MainTex;
            float4 _MainTex_TexelSize, _Beat, _Bounds;
            float _Face;
            P vert(V v){
                P o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.color=v.color;
                o.uv=v.uv;
                return o;
            }
            float bell(float v){return exp2(-v*v);}
            half4 frag(P i):SV_Target
            {
                if(_Face>1.5){
                    float2 xy=i.uv;
                    float r=dot(xy,xy);
                    float energy=.83*exp2(-7.2*r)+.17*exp2(-3.3*r);
                    return half4(i.color.rgb*(i.color.a*energy*saturate((1-r)*3)),0);
                }
                float t=_Beat.x, rank=_Beat.y, peak=_Beat.z, seal=_Beat.w;
                float s=t-peak;
                float rnk=saturate((rank-1)*.5);
                float start=smoothstep(.10,.81,t);
                float charge=start*(1-smoothstep(-.05,.68,s));
                float env=smoothstep(.02,.47,t)*(1-smoothstep(.2,.9,t-seal));
                float release=bell((s-.042)*7.1);
                float3 silver=float3(.29,.72,1);
                float3 pearl=float3(.91,.978,1);
                float3 amber=float3(1,.67,.203);
                float3 ink=rank>2.5?float3(.445,.146,1):rank>1.5?float3(.045,.58,1):float3(.124,.315,1);
                float3 motif=rank>2.5?float3(1,.715,.274):rank>1.5?float3(.36,.92,1):float3(.89,.831,.56);
                half4 c=tex2D(_MainTex,i.uv);
                if(_Face < .5) c.a=saturate(c.a*1.046);
                c*=i.color;
                if(t<0)return c;
                if(_Face>.5)
                {
                    float2 q=(i.uv-_Bounds.xy)/_Bounds.zw;
                    float2 off=_MainTex_TexelSize.xy*1.55;
                    float inside=min(min(tex2D(_MainTex,i.uv+off.xy).a,tex2D(_MainTex,i.uv-off.xy).a),
                        min(tex2D(_MainTex,i.uv+off.xy*float2(-1,1)).a,tex2D(_MainTex,i.uv+off.xy*float2(1,-1)).a));
                    float edge=1-smoothstep(.35,.99,inside);
                    float cast=q.y+.085*(q.x-.5);
                    float wave=cast-lerp(-.18,1.19,smoothstep(.55,peak+.13,t));
                    float power=(1-smoothstep(-.08,.15,wave))*charge;
                    float glint=cast-lerp(1.27,-.45,smoothstep(.08,.92,s));
                    float relief=saturate(dot(c.rgb,float3(.33,.42,.25)));
                    c.rgb=c.rgb*(1-.46*power)+power*(ink*(.061+.57*edge)+silver*(.18*relief+.073));
                    c.rgb+=silver*edge*.46*env+pearl*bell(wave*18)*.62*start;
                    c.rgb+=release*(pearl*(.044+.25*relief)+motif*(.091+.53*edge));
                    c.rgb+=motif*(.72*edge+.23*relief)*bell((s-.375)*3.15);
                    c.rgb+=motif*(.09+.46*relief)*bell(glint*6.5);
                    c.rgb+=pearl*bell(glint*34)*(.32+.49*relief)*env;
                    return c;
                }
                float2 pos=float2(i.uv.x,1-i.uv.y)*float2(1080,720);
                float2 v=pos-float2(326.6,204.0);
                float r=length(v);
                float2 dir=v/max(r,.01);
                float a=atan2(v.y,v.x+.0001);
                float arc=acos(clamp(-dir.x,-1,1))*.31831;
                float brass=saturate(c.r*3.3+c.g*.79-.078);
                float chamber=1-smoothstep(107,118,r);
                float halo=bell((r-126)*.035);
                float lead=1.24*smoothstep(.23,peak,t)-.048-arc;
                float hint=bell(lead*(lead<0?15:4.5))*smoothstep(.1,.34,t)*(1-smoothstep(-.02,.32,s));
                float guide=bell((r-125)*.162);


                c.rgb*=1-.31*env;
                float cloud=sin(v.x*.059+cos(v.y*.075-t*3.5)+t*1.3)*sin(.04*v.y+.83*sin(.043*v.x-6*t));
                c.rgb+=ink*chamber*(.061+.042*cloud+.116*bell(r*.019))*charge;
                c.rgb+=ink*charge*bell(r*.006)*.031;
                c.rgb+=silver*((.18*halo+1.23*guide)*brass+.06*halo)*hint;
                c.rgb+=charge*silver*(.31*brass*guide+.018*halo);
                c.rgb+=motif*release*(.050*bell(r*.008)+.62*brass*halo);
                // 황동 테두리의 별자리 눈금
                float spread=smoothstep(.2,.99,t)-smoothstep(.17,.89,s);
                float dial=145+7*spread-9*smoothstep(.0,.77,s);
                float sector=abs(frac((a+.47*t)*7.639437+.5)-.5)*18;
                float major=pow(max(0,cos(12*(a+.47*t))),4);
                float ticks=bell(sector*1.64)*bell((r-dial)*(.34-.19*major));
                float inset=bell((r-dial+7)*1.18)+.57*bell((r-dial-6)*1.26);
                float window=smoothstep(-.37,.55,cos(4*a-1.64*t));
                float filigree=ticks*(.09+.26*major)+inset*(.064+.14*window);
                c.rgb+=spread*filigree*(motif*.79+silver*.21)*(.56+.44*window);
                // 장비 뒤의 천구 궤도
                float theta=.35+t*.9;
                float2 axis=float2(sin(theta),cos(theta));
                float2 disc=float2(dot(v,axis),dot(v,axis.yx*float2(-1,1)));
                float radial=length(disc*float2(1,1.8+.44*cos(t*5)));
                float orb=bell((radial-(80+16*sin(t*3.9)))*.83);
                c.rgb+=motif*orb*charge*(.124+.088*sin(theta+2*a));
                float axis2=theta*-1.27;
                float projection=dot(v,float2(cos(axis2),sin(axis2)));
                float wave2=bell((sqrt(r*r+projection*projection*1.61)-92)*1.08);
                c.rgb+=silver*wave2*charge*rnk*.26;
                float cut=abs(frac((a-.47*t)*1.909859+.5)-.5)*75;
                float facet=abs(r-dial-12)+cut;
                float garnish=bell((facet-6)*1.23)+.79*bell(facet*.42);
                c.rgb+=motif*garnish*spread*rnk*(.19+.31*window);
                float edgeWheel=bell((r-139)*.18);
                c.rgb+=motif*edgeWheel*brass*(.67*hint+.26*spread*window);
                float pearlLight=bell((r-132)*.148)*pow(abs(cos(a*2)),50);
                c.rgb+=motif*pearlLight*(1.09*hint+.21*release);
                float radiant=bell((r-125)*.082);
                c.rgb+=motif*.59*brass*radiant*bell((s-.33)*4.5);
                float front=bell((r-19-245*smoothstep(.055,.77,s))*.041)*bell((s-.35)*4.9);
                c.rgb+=motif*front*(.037+.36*brass);
                float tick=t-seal;
                float2 mark=pos-float2(736.8+42*(rank-2),249.6);
                float glow=bell((tick-.052)*7.65);
                c.rgb+=glow*motif*(.24*bell(length(mark)*.029)+.34*bell(mark.y*.88)*bell(mark.x*.0093));
                float passX=abs(pos.x-540)-439*smoothstep(-.08,.67,tick);
                c.rgb+=motif*bell((pos.y-379.2)*.48)*bell(passX*.012)*(.16+.73*brass)*env*smoothstep(-.10,.11,tick);
                return c;
            }
            ENDHLSL
        }
    }
}
