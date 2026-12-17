Shader "GameLab/UI/MerchantLid"
{
    Properties
    {
        _Case("Case", 2D) = "white" {}
        _Cover("Leather", 2D) = "white" {}
    }
    SubShader
    {
        Pass
        {
            ZWrite On ZTest LEqual Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _Case, _Cover;
            float _Seconds;
            float4 _Carry;
            struct V { float3 pos:POSITION; float3 uv:TEXCOORD0; };
            struct P
            {
                float4 pos:SV_POSITION;
                float3 uv:TEXCOORD0;
                float4 light:TEXCOORD1;
                float down:TEXCOORD2;
                float2 local:TEXCOORD3;
                float rail:TEXCOORD4;
            };

            P vert(V v)
            {
                float x=v.pos.x, y=v.pos.y, z=v.pos.z, part=v.uv.z;
                float latch=smoothstep(.061,.217,_Seconds-step(0,x)*.103);
                float time=saturate((_Seconds-.247)/1.026);
                float angle=smoothstep(0,1,time)*UNITY_PI;
                float swing=saturate(angle/1.735);
                float flip=latch*2.75+.10*sin(latch*UNITY_PI);
                flip+=1.98*smoothstep(.462,.701,_Seconds);
                if (part==4)
                {
                    float r=695-y;
                    y=695-r*cos(flip);
                    z+=r*sin(flip);
                }
                float down=y, depth=z;
                float rail=y-15;
                bool cover=(part>.5 && part<3.5) || part>8.5;
                if (cover)
                {
                    // 윗단 황동 축 기준으로 앞판, 두께, 안감 동시 회전
                    float cs=cos(angle), sn=sin(angle);
                    // 펼치는 축을 지나 뒤쪽 홈으로 수납
                    rail-=718*smoothstep(.604,1.26,_Seconds);
                    down=15+rail*cs-(z+56)*sn;
                    depth=-56+rail*sn+(z+56)*cs;
                }
                // 경첩이 열리기 전에는 보관함 전체가 같은 축으로 회전
                if (part<5.5 || part>6.5)
                {
                    float3 sn=sin(_Carry.xyz), cs=cos(_Carry.xyz);
                    float2 yaw=float2(x*cs.x+depth*sn.x, depth*cs.x-x*sn.x);
                    float2 tip=float2((down-360)*cs.y-yaw.y*sn.y, yaw.y*cs.y+(down-360)*sn.y);
                    x=yaw.x*cs.z-tip.x*sn.z;
                    down=360+tip.x*cs.z+yaw.x*sn.z;
                    depth=tip.y;
                }
                float view=cover ? smoothstep(.02,.80,angle) : 0;
                float inv=(part>5.5 && part<6.5)?0:depth*lerp(1.0/5250,1.0/3450,view);
                float k=1-inv;
                P o;
                o.pos=float4((x-285*view*inv)/736, (222*k-down+135*view*inv)/628, .50-depth*.00051, k);
                #if UNITY_UV_STARTS_AT_TOP
                    o.pos.y=-o.pos.y;
                #endif
                #if UNITY_REVERSED_Z
                    o.pos.z=o.pos.w-o.pos.z;
                #elif defined(SHADER_API_GLCORE) || defined(SHADER_API_GLES3)
                    o.pos.z=2*o.pos.z-o.pos.w;
                #endif
                o.uv=v.uv;
                o.light=float4(latch,swing,angle,flip);
                o.down=down;
                o.rail=rail;
                o.local=v.pos.xy;
                return o;
            }

            float gauss(float v) { return exp2(-v*v); }

            half4 frag(P i):SV_Target
            {
                float2 uv=i.uv.xy;
                float part=i.uv.z, latch=i.light.x, swing=i.light.y, a=i.light.z;
                float v=1-uv.y;
                float lift=sin(min(a,UNITY_PI*.5));
                half4 c;
                if (part>5.5 && part<6.5)
                {
                    if(swing>=.97) discard;
                    float rise=1-_Carry.w;
                    float2 p=(uv-.5)*float2(1280,846)+float2(9+18*rise,11+7*rise);
                    float2 q=abs(p)-float2(525-4*rise,326);
                    float outside=length(max(q,0))+min(max(q.x,q.y),0)-17;
                    float soft=1-smoothstep(-21,50+10*rise,outside);
                    float contact=1-smoothstep(-5,14+16*rise,outside);
                    return half4(.009,.003,.001,(.38*soft+.32*contact)*(1-smoothstep(.22,.97,swing)));
                }
                bool baseEdge=part>6.5 && part<7.5;
                if (baseEdge && _Carry.w>.99) discard;
                if(part<.5)
                {
                    // 닫힌 동안 내부 그림자의 투명 픽셀로 옆면을 가리지 않도록 분리
                    clip(_Seconds-.094);
                    float4 leatherBase=tex2D(_Case, uv);
                    clip(leatherBase.a-.06);
                    float edge=(.979*cos(a)-.039*lift)/(1-.143*lift);
                    float shade=1-smoothstep(edge-.11,edge+.04+.26*lift,v);
                    float occlusion=(.074+.87*shade)*(1-smoothstep(.79,1,swing));
                    occlusion+=.63*exp(-v*8.5)*smoothstep(.65,1.49,a)*(1-smoothstep(1.135,1.284,_Seconds));
                    return half4(.016,.006,.004,occlusion*leatherBase.a*smoothstep(.094,.207,_Seconds));
                }
                // 뒤로 넘어간 부분은 보관함 윗단에 가림
                if (a>1.45 && (part<3.5 || part>8.5)) clip(i.rail+6);
                float grazing=gauss((a-.612)*4.1);
                float3 brass=float3(.89,.445,.121);
                if (part>8.5)
                {
                    // 뒷판 안쪽의 누빔과 감침질, 이중 파이핑
                    float2 p=i.local-float2(0,360);
                    float2 edge=abs(p)-float2(446,264);
                    float border=length(max(edge,0))+min(max(edge.x,edge.y),0)-28;
                    float2 tile=float2(p.x+p.y,p.x-p.y)/119;
                    float2 groove=abs(frac(tile+.5)-.5)*84.15;
                    float d=min(groove.x,groove.y);
                    float2 weave=frac(tile+.5)-.5;
                    float stitch=smoothstep(-.3,.3,cos(max(groove.x,groove.y)*1.1))*gauss(d*.7);
                    float cushion=(1-.53*gauss(d*.21))*(1+.34*gauss((d-7)*.141));
                    float stud=length(groove);
                    float nail=.19*gauss(stud*.37)+.53*gauss(length((weave+.012)*42));
                    float welt=.16*gauss((border-5)*.32)+.34*gauss((border-7)*.78)+.14*gauss((border+1)*.97);
                    float tight=1-smoothstep(-4,0,border);
                    half3 lining=tex2D(_Case,float2(uv.x,1-uv.y)).rgb;
                    half3 hide=tex2D(_Case,float2(.5+p.x*.00071,.51+.00068*p.y)).rgb;
                    float shine=gauss((uv.x+.17*v-a*.85+1.22)*4.7);
                    float key=.72+.47*gauss((a-2.48)*1.53)+.38*shine;
                    float3 pad=(lining*1.42+.58*hide)*cushion+brass*(.038*stitch+nail);
                    float3 inside=lerp(lining*1.6,pad,tight);
                    inside=inside*(1-.54*gauss((border-3)*.18))+brass*welt*(.65+shine);
                    inside*=key*(1-.69*smoothstep(2.31,3.14,a));
                    inside*=1-.82*exp(-max(0,8-i.down)*.032);
                    return half4(inside,1);
                }
                if (part<1.5)
                {
                    half4 rim=tex2D(_Case,uv);
                    rim.rgb=lerp(tex2D(_Cover,uv).rgb,rim.rgb,rim.a);
                    float2 d=min(uv,1-uv)*float2(1080,720);
                    float edge=max(1-smoothstep(18,26,min(d.x,d.y)),1-smoothstep(90,115,d.x+d.y));
                    if (d.y<40 && abs(d.x-216)<46 && uv.y>.5) edge=1;
                    half3 leather=tex2D(_Cover,uv).rgb;
                    float highlight=smoothstep(.051,.28,leather.r)*smoothstep(.12,.24,d.x/540);
                    float3 relief=tex2D(_Cover,uv-float2(0,.006*lift)).rgb;
                    leather=lerp(leather,relief,max(highlight,smoothstep(.06,.25,relief.r))*lift*.65);
                    c=half4(lerp(leather,rim.rgb,edge),1);
                    float sun=gauss((v-.42+uv.x*.38-a*.59)*4.7);
                    float glint=gauss((v+.41*uv.x+.19-a*1.55)*14);
                    float gilded=smoothstep(.085,.47,c.r);
                    float window=uv.x+.34*v+.22-1.81*_Carry.w;
                    float stripe=gauss(window*6.5);
                    float shine=gauss(window*26);
                    float liftLight=gauss((window+.12)*2.9);
                    c.rgb*=1+.25*liftLight-.21*(1-_Carry.w);
                    c.rgb+=brass*gilded*(.35*stripe+.18*shine+.085*liftLight);
                    c.rgb*=(1+.66*sun+.72*grazing)*(1-.71*smoothstep(.73,1.55,a));
                    c.rgb+=gilded*(.46*glint+.21*sun*grazing)*brass;
                    c.rgb*=1-.65*smoothstep(.85,1,swing);
                }
                else if (part<2.5 || baseEdge)
                {
                    // 네 단면을 따르는 황동 띠와 가죽 심
                    float2 p=i.local-float2(0,360);
                    float2 ends=float2(532,351)-abs(p);
                    bool horizontal=ends.y<ends.x;
                    float along=horizontal?p.x:p.y;
                    float joint=horizontal ? ends.x : ends.y;
                    float fitting=horizontal ? abs(abs(along)-(p.y>0?254:323)) : 100;
                    float gap=min(joint,fitting);
                    float band=1-smoothstep(32,33,gap);
                    half3 leather=tex2D(_Cover,float2(.49+along*.00058,.066+v*.031)).rgb;
                    float seam=gauss((v-.51)*52)*smoothstep(-.2,.2,sin(along*.78));
                    float dist=min(v,1-v);
                    float bevel=.36*gauss((dist-.067)*48)+.16*gauss((dist-.17)*24);
                    float lip=.35*gauss((v-.924)*76)+.13*gauss((v-.74)*62);
                    float rim=.55*gauss(gap-29)+.22*gauss((gap-24)*1.2);
                    float across=gauss((along+598-a*318)*.004);
                    float roll=.021+.079*gauss((v-.34)*4.6)+.18*gauss((v-.17)*19);
                    roll+=.12*gauss((v-.77)*13)+.029*gauss((v-.56)*5);
                    float patina=tex2D(_Case,float2(.38+along*.0004,.57+v*.15)).r;
                    float gleam=gauss((v-.16-.05*along/532-.11*sin(a*4))*48);
                    float2 stud=float2(gap-15,v*57-31);
                    float rivet=length(stud);
                    float pin=.45*gauss(rivet*.27)-.22*gauss((rivet-5)*1.1)+.89*gauss(length(stud+float2(1,1))*.67);
                    float3 bronze=brass*max(.014,roll+.58*rim+pin)*(.56+1.13*across+leather.r*2.8+patina*4.3);
                    half3 color=lerp(leather*1.27+.083*seam*brass,bronze,band);
                    color+=brass*(bevel+lip)*(.43+across+patina*2.9);
                    color+=float3(.89,.62,.31)*gleam*(.21+.42*across)*band;
                    color*=1-.60*gauss((gap-33)*.61);
                    float lighting=horizontal ? .58+.69*abs(sin(a)) : .62;
                    lighting+=.24*gauss((a-2.03)*4.1)*gauss((along-210)*.004);
                    lighting*=1-.56*smoothstep(2.52,3.14,a);
                    if (baseEdge) lighting*=.65;
                    c=half4(color*lighting*(1-.39*gauss((v-.25)*49)),1);
                }
                else if(part<3.5)
                {
                    float2 p=(uv-.5)*float2(54,85);
                    float r=length(max(abs(p)-float2(5,21),0));
                    clip(22-r);
                    float border=gauss((r-19)*1.42)+.36*gauss((r-15)*1.67);
                    half3 strap=tex2D(_Cover,.05*uv+float2(.11,.37)).rgb;
                    float seam=gauss((r-12)*1.35)*smoothstep(-.3,.3,sin(.92*p.y+abs(p.x)*.9));
                    float pin=length(p-float2(0,10));
                    float nut=gauss((pin-7)*.94)*.45+gauss(pin*.18)*.185+gauss(length(p-float2(-2,12))*.56);
                    float shade=1-.78*(1-latch)*(1-smoothstep(12,22,abs(p.x)));
                    float bevel=.062+.21*gauss((p.x+12)*.07)+.134*gauss((p.y-30)*.067);
                    c=half4((strap*1.37+brass*(border*bevel+.115*seam+nut))*shade,1);
                }
                else if(part<4.5)
                {
                    float2 p=(uv-.5)*float2(33,55);
                    clip(4.67-i.light.w);
                    float r=abs(p.x)+max(0,abs(p.y)-16)*.82;
                    clip(18-r);
                    float bevel=.26*gauss((r-16)*1.2)+.11*gauss((r-9)*.9);
                    float pin=length(p-float2(0,8));
                    float nut=gauss((pin-6)*.8)*.43+gauss(length(p-float2(-2,10))*.4);
                    float spec=gauss((i.light.w-.53)*3);
                    float shine=.042+.19*gauss((p.x+8)*.20)+nut+bevel+.07*gauss((p.x-5)*.15);
                    shine*=.72+.28*gauss(p.y*.05)+tex2D(_Cover,uv*.2).r*2.6;
                    c=half4(brass*shine*(.65+spec+.4*grazing)*(1-.42*latch),1);
                }
                else
                {
                    // 기존 보관함의 금속 잠금축
                    half4 clasp=tex2D(_Case, float2(.264+(uv.x-.5)*.06944,.016+uv.y*.0375));
                    clip(clasp.a-.49);
                    c=half4(clasp.rgb*(1+.64*grazing),1);
                }
                return c;
            }
            ENDHLSL
        }
    }
}
