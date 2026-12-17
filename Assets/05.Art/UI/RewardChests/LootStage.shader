Shader "GameLab/UI/LootStage"
{
    Properties
    {
        _MainTex("Base",2D)="white"{}
        _NormalTex("Normal",2D)="bump"{}
        _SurfaceTex("Roughness / Metallic",2D)="white"{}
    }
    SubShader
    {
        Cull Off
        HLSLINCLUDE
        #include "UnityCG.cginc"
        sampler2D _MainTex, _SurfaceTex, _NormalTex, _LootMask;
        float4x4 _Pose;
        float4 _LootCenter, _Frame, _Finish, _Style, _Source, _Burst;
        struct Vertex {
            float3 p:POSITION;
            float3 n:NORMAL;
            float4 tangent:TANGENT;
            float2 uv:TEXCOORD0;
        };
        struct Pixel {
            float4 pos:SV_POSITION;
            float2 uv:TEXCOORD0;
            float3 n:TEXCOORD1;
            float4 t:TEXCOORD2;
            float3 world:TEXCOORD3;
        };
        float4 projectPoint(float3 p){
            float q=1+p.z*_Frame.z;
            float4 o=float4((p.xy-_LootCenter.xy*q)*_Frame.xy,.5*q+p.z*.00044,q);
            #if UNITY_UV_STARTS_AT_TOP
                o.y=-o.y;
            #endif
            #if UNITY_REVERSED_Z
                o.z=q-o.z;
            #elif defined(SHADER_API_GLCORE) || defined(SHADER_API_GLES3)
                o.z=2*o.z-q;
            #endif
            return o;
        }
        float hash(float2 p){
            float3 a=frac(p.xyx*float3(.1031,.11369,.13787));
            a+=dot(a,a.yzx+19.19);
            return frac((a.x+a.y)*a.z);
        }
        float grain(float2 p){
            float2 a=floor(p),f=frac(p);
            f=f*f*(3-2*f);
            return lerp(lerp(hash(a),hash(a+float2(1,0)),f.x),
                        lerp(hash(a+float2(0,1)),hash(a+1),f.x),f.y);
        }
        float edge(float3 p){
            float2 xy=(p.xy-_Source.xy)*_Source.z;
            float y=-xy.y+.32*xy.x+grain(xy*.033)*46+grain(xy*.20)*13;
            return y+184-_Style.z*392;
        }
        float2 corner(uint id){
            uint v=id%6;
            return float2(v==1||v==4||v==5,v==2||v==3||v==5);
        }
        ENDHLSL

        // 같은 바닥면에 투영한 실루엣과 접촉부
        Pass
        {
            ZWrite Off ZTest Always Blend One One BlendOp Max
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            struct Shade {float4 pos:SV_POSITION;float4 pt:TEXCOORD0;};
            Shade vert(Vertex v){
                Shade o;
                float3 p=mul(_Pose,float4(v.p,1)).xyz;
                float h=max(dot(p,float3(0,.587785,-.809017))+_Frame.w,0);
                o.pt=float4(p,h);
                o.pos=projectPoint(p+float3(.42,-.68,.741)*h);
                return o;
            }
            half4 frag(Shade i):SV_Target{
                if(_Style.z>0)clip(edge(i.pt.xyz));
                float h=i.pt.w;
                return half4(.54*exp2(-h*.044),.57*exp2(-h*.0042),0,1);
            }
            ENDHLSL
        }
        Pass
        {
            ZWrite Off ZTest Always
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            struct Blur {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;};
            Blur vert(uint id:SV_VertexID){
                Blur o;
                o.uv=corner(id);
                o.pos=float4(o.uv*2-1,0,1);
                #if UNITY_UV_STARTS_AT_TOP
                    o.pos.y=-o.pos.y;
                #endif
                return o;
            }
            half4 frag(Blur i):SV_Target{
                float2 d=_Frame.xy;
                float2 a=tex2D(_LootMask,i.uv).rg*.227;
                float2 b=tex2D(_LootMask,i.uv+1.38*d).rg+tex2D(_LootMask,i.uv-1.38*d).rg;
                float2 c=tex2D(_LootMask,i.uv+3.23*d).rg+tex2D(_LootMask,i.uv-3.23*d).rg;
                float2 s=a+.316*b+.0705*c;
                float tight=tex2D(_LootMask,i.uv).r*.5+
                    .25*(tex2D(_LootMask,i.uv+d*.48).r+tex2D(_LootMask,i.uv-d*.48).r);
                if(_Frame.z<.5)return half4(tight,s.g,0,1);
                return half4(.004,.0015,.0008,min(.92,tight+s.g));
            }
            ENDHLSL
        }
        Pass
        {
            ZWrite On ZTest LEqual
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            Pixel vert(Vertex v){
                Pixel o;
                o.world=mul(_Pose,float4(v.p,1)).xyz;
                o.pos=projectPoint(o.world);
                o.n=normalize(mul((float3x3)_Pose,v.n));
                float3 t=mul((float3x3)_Pose,v.tangent.xyz);
                o.t=float4(t*rsqrt(max(.000001,dot(t,t))),v.tangent.w);
                o.uv=v.uv;
                return o;
            }
            half4 frag(Pixel i):SV_Target{
                float e=500;
                if(_Style.z>0){e=edge(i.world);clip(e);}
                bool plain=_Style.x==1 || _Style.x==3,coin=_Style.x==2;
                float3 albedo=plain?_Finish.rgb:tex2D(_MainTex,i.uv).rgb;
                float2 rm=plain?float2(.34,_Finish.a):tex2D(_SurfaceTex,i.uv).gb;
                float3 m=tex2D(_NormalTex,i.uv).xyz*2-1;
                float3 n=normalize(i.n);
                if(!plain)n=normalize(n+(coin?1.0:.65)*(m.x*i.t.xyz+m.y*cross(n,i.t.xyz)*i.t.w));
                float3 v=normalize(float3(0,0,-1)-i.world*_Frame.z);
                if(dot(n,v)<0)n=-n;
                float3 key=normalize(float3(-.6,.91,-.86));
                float lit=saturate(dot(n,key));
                float facing=saturate(dot(n,v));
                float rim=pow(1-facing,3);
                float3 r=reflect(-v,n);
                float3 c=albedo*(float3(.22,.225,.27)+lit*float3(1.16,1.04,.88));
                float spec=pow(saturate(dot(n,normalize(v+key))),lerp(90,9,rm.x));
                float strip=pow(saturate(dot(n,normalize(float3(.38,.05,-1)))),20);
                c+=(spec*float3(1,.86,.68)+strip*float3(.52,.6,.72))*lerp(.10,.86,rm.y)*lerp(1,.35,rm.x);
                c+=rim*float3(.105,.077,.048)+_Style.y*(albedo*.32+float3(.27,.15,.04)*rim);
                if(coin){
                    float env=pow(saturate(dot(r,normalize(float3(-.26,.89,-.32)))),9);
                    float window=smoothstep(.84,.997,dot(r,normalize(float3(.46,.81,.35))));
                    float streak=pow(saturate(1-abs(r.x+.36*r.y-.22)),18);
                    float h=dot(i.world,float3(0,.587785,-.809017))+_Frame.w;
                    float3 tint=lerp(float3(.72,.24,.019),float3(1,.51,.10),saturate(albedo.r));
                    float relief=saturate(dot(n,float3(0,.587785,-.809017)));
                    float3 alloy=albedo*float3(1,.65,.34);
                    c=alloy*(.07+.46*lit+.20*env+.18*_Style.y);
                    c+=tint*(.12*lit+.56*env+.40*window+.46*streak+.26*rim);
                    c+=float3(1,.83,.43)*(spec*.61+streak*streak*.43+env*env*.41);
                    c*=lerp(.39,1,saturate(h/11))*lerp(.43,1,relief);
                    c+=.093*tint*pow(1-relief,6);
                    c*=1-.54*_Finish.w*saturate((24-distance(i.world.xy,_Finish.xy))*.16);
                }
                if(_Style.x==3){
                    float flash=pow(saturate(dot(r,normalize(float3(-.4,.82,-.44)))),16);
                    c=_Finish.rgb*(.12+.37*lit+.32*flash);
                    c+=float3(.94,.61,.24)*(flash*.71+.22*spec);
                    c*=lerp(.24,.83,smoothstep(0,52,72-abs(i.world.x-_Source.x)));
                }
                float light=saturate(1-distance(_Source.xy,i.world.xy)/165);
                c+=float3(1,.43,.075)*light*light*_Style.w*(.082+lit*.147);
                c+=float3(1,.27,.008)*exp2(-e*.25)*1.9+float3(1,.85,.39)*saturate(1-e*.52);
                return half4(c,1);
            }
            ENDHLSL
        }
        Pass
        {
            ZTest LEqual ZWrite Off Blend SrcAlpha One, One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            struct Dust {float4 pos:SV_POSITION; float4 val:TEXCOORD0;};
            Dust vert(uint id:SV_VertexID){
                Dust o;
                float k=id/6u;
                float2 seed=float2(k,_Burst.z);
                float a=hash(seed),b=hash(seed+7),c=hash(seed-7);
                float t=saturate((_Burst.x-a*.54)/.53);
                float2 xy=corner(id)*2-1;
                float2 p=float2((b-.5)*193,(.69-a)*234+((b-.5)*52));
                if(_Burst.y<.5)p=float2((b-.5)*127,6);
                p.x+=t*((b-.5)*83+12*sin(c*14+2*t));
                p.y+=t*(48+104*c)-35*t*t;
                float size=lerp(1.7,5.9,c)*_Source.w;
                if(k<5)size*=2.3;
                o.pos=projectPoint(float3(_Source.xy+p*_Source.w+xy*size,-115-b*43));
                o.val=float4(xy,sin(t*3.14159),k<5);
                return o;
            }
            half4 frag(Dust i):SV_Target{
                float2 p=abs(i.val.xy);
                float l=length(p);
                float f=pow(saturate(1-l),3);
                float star=saturate(1-min(p.x,p.y)*17)*saturate(1-l);
                float a=saturate((f*2+star*i.val.w)*i.val.z);
                return half4(1,.47+.48*f,.084+.6*f,a);
            }
            ENDHLSL
        }
    }
}
