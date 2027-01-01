Shader "Hidden/GameLab/Boss/Sapstorm"
{
    Properties
    {
        [NoScaleOffset] _Pyre("Surge",2D)="black"{}
        [NoScaleOffset] _Cinder("Source",2D)="black"{}
        [NoScaleOffset] _Lace("Wind",2D)="white"{}
        [NoScaleOffset] _Thread("Grain",2D)="white"{}
        [NoScaleOffset] _Dust("Loam",2D)="white"{}
        [NoScaleOffset] _Fissure("Small faults",2D)="black"{}
    }
    SubShader
    {
        Tags { "Queue"="Transparent-15" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZWrite Off Cull Off ZTest LEqual
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            TEXTURE2D(_Pyre); SAMPLER(sampler_Pyre);
            TEXTURE2D(_Cinder); SAMPLER(sampler_Cinder);
            TEXTURE2D(_Lace); SAMPLER(sampler_Lace);
            TEXTURE2D(_Thread); SAMPLER(sampler_Thread);
            TEXTURE2D(_Dust); SAMPLER(sampler_Dust);
            TEXTURE2D(_Fissure); SAMPLER(sampler_Fissure);
            CBUFFER_START(UnityPerMaterial)
            float _Atlas, _Flow, _Fibres;
            float _Season;
            CBUFFER_END
            struct A { float3 pos:POSITION; float4 uv:TEXCOORD0; float4 tint:COLOR; };
            struct V { float4 pos:SV_POSITION; float4 uv:TEXCOORD0; float4 tint:COLOR; float3 p:TEXCOORD1; };
            V Vert(A a)
            {
                V o; o.pos=TransformWorldToHClip(a.pos);
                o.p=a.pos; o.uv=a.uv; o.tint=a.tint;
                return o;
            }
            half4 Dust(float2 st,float frame)
            {
                float2 cell=float2(fmod(frame,8),7-floor(frame/8));
                return SAMPLE_TEXTURE2D_LOD(_Dust,sampler_Dust,(cell+.5+st*.479)*.125,.52);
            }
            float hash(float2 p)
            {
                float3 q=frac(p.xyx*float3(.1031,.11369,.13787));
                q+=dot(q,q.yzx+19.19);
                return frac((q.x+q.y)*q.z);
            }
            float noise(float2 p)
            {
                float2 k=floor(p),f=frac(p);
                f=f*f*(3-2*f);
                return lerp(lerp(hash(k),hash(k+float2(1,0)),f.x),lerp(hash(k+float2(0,1)),hash(k+1),f.x),f.y);
            }
            half4 Alive(float2 st, float f, float rows)
            {
                float2 offset=float2(fmod(f,8),rows-1-floor(f/8));
                float2 q=(offset+.5+st*.466)/float2(8,rows);
                half4 texel = 0;
                if (rows < 7) texel = SAMPLE_TEXTURE2D_LOD(_Pyre,sampler_Pyre,q,.21);
                else texel = SAMPLE_TEXTURE2D_LOD(_Cinder,sampler_Cinder,q,.34);
                return texel;
            }

            half4 Frag(V i):SV_Target
            {
                float2 st=i.uv.xy;
                int k=(int)round(i.uv.z);
                float t=i.uv.w, r=dot(st,st);
                float3 c=i.tint.rgb;
                float w=i.tint.a;
                if(k==0)
                {
                    float mask=saturate(1-r);
                    return half4(c*w*mask*mask,saturate(w*mask*mask));
                }
                if(k==1)
                {
                    // The hot edge follows the jagged split in the opaque stone.
                    float2 p=i.p.xz;
                    float n=noise(9*p)+.47*noise(24*p);
                    float x=abs(st.x+(n-.71)*.224);
                    float g=saturate(1-abs(st.x));
                    float main=1-smoothstep(.013,.085+.049*n,x);
                    float heat=main*(1.08+1.97*n)+1.55*exp2(-9*x)+.186*g*g;
                    float seam=saturate(.23+n*.67);
                    float dark=saturate(1-abs(st.x)*1.14);
                    c=lerp(c,float3(.079,1.437,.634),.756*smoothstep(.72,1.17,n));
                    return half4(c*heat*w*seam,saturate(((1-smoothstep(.17,.63,x))*.91+dark*.25)*w));
                }
                if(k==2)
                {
                    // A thin fan of hairline fractures, lit from below and dim at the tips.
                    float2 q=st*.46+.5;
                    float fence=saturate((1-r)*1.49);
                    float hair=SAMPLE_TEXTURE2D_LOD(_Fissure,sampler_Fissure,q,.65).r;
                    float pulse=saturate(1-abs(sqrt(r)-t)*3.7);
                    float g=noise(i.p.xz*3);
                    return half4(c*(.031+hair*(.67+1.26*pulse)*g)*fence*w,saturate((.61*g+.12)*fence*w));
                }
                if(k==3)
                {
                    float n=noise(i.p.xz*2.6-i.p.y*.8+float2(0,-_Season*.78));
                    float fade=saturate((1-max(abs(st.x),abs(st.y)))*5);
                    float z=1;
                    if(_CameraDepthTexture_TexelSize.z>128)
                    {
                        float sceneZ=LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(i.pos)),_ZBufferParams);
                        z=saturate((sceneZ-LinearEyeDepth(i.pos.z,_ZBufferParams))*2.45);
                    }
                    float f=63*saturate(t);
                    half4 fog=lerp(Dust(st,floor(f)),Dust(st,min(63,floor(f)+1)),frac(f));
                    if(_Atlas<.5) fog=saturate((1-r)*n);
                    float op=saturate(fog.a*fade*w*z*(.54+.87*n));
                    float3 soil=lerp(float3(.103,.082,.052),c,saturate(fog.r*2.76+.27*n));
                    return half4(soil*op,op);
                }
                if(k==4||k==10)
                {
                    float edge=pow(saturate(1-r),2);
                    float lens=exp2(-12*r)*1.21+.47*edge;
                    if(k==10)
                    {
                        float n=noise(i.p.xz*2.61+float2(0,_Season*1.27));
                        float tangle=noise(i.p.xz*7.3+n+_Season*.82);
                        lens*=saturate(.151+.911*n+.364*tangle);
                    }
                    if(k==4 && t>.28 && _CameraDepthTexture_TexelSize.z>128)
                    {
                        float raw=SampleSceneDepth(GetNormalizedScreenSpaceUV(i.pos));
                        float gap=LinearEyeDepth(raw,_ZBufferParams)-LinearEyeDepth(i.pos.z,_ZBufferParams);
                        lens*=smoothstep(0,.56*t,gap);
                    }
                    return half4(c*w*lens,0);
                }
                if(k==5)
                {
                    float m=saturate(1-abs(st.y));
                    float tail=saturate(1-abs(st.x));
                    return half4(c*w*tail*m*m*(.41+.8*tail),0);
                }
                if(k==12)
                {
                    // Streaks embedded between the lifted bark plates.
                    float2 q=float2(st.y*12+t*41,st.x*2.06+t);
                    float glint=noise(q-float2(2.6*_Season,0));
                    float pores=noise(q*2.4+glint);
                    float bend=st.x+.21*(glint-.5)+.083*(pores-.5);
                    float edge=saturate(1-abs(st.x));
                    float coreStrand=exp2(-13.2*abs(bend));
                    float haze=exp2(-3.51*abs(bend));
                    float ridge=exp2(-25*abs(bend-.38+.18*glint));
                    float flow=frac(1.52*st.y+t-_Season*.84);
                    float hot=1-smoothstep(.02,.27,abs(flow-.5));
                    float light=(.71+.53*glint+.37*pores+.76*hot)*edge*w;
                    float3 flash=float3(1.18,.826,.413)*hot*coreStrand;
                    return half4((c*(.162*haze+.86*coreStrand+.35*ridge*pores)+flash)*light,0);
                }
                if(k==11)
                {
                    // The two palms strand the wind like loose bark. Break the
                    // core into moving fibres, with a thin amber cutting edge.
                    float u=st.y;
                    float2 q=float2(st.x,u);
                    float a=noise(q*float2(5.37,2.61)+t*7);
                    float b=noise(q*float2(13.76,4.19)+float2(a*2.17,-_Season*5.36));
                    float x=st.x+.112*(b-.51)+.128*sin(8.64*u+t*11.3);
                    float2 tex=float2(frac(.174+t+.819*u-1.11*_Season),saturate(.51+.374*x));
                    float wake=SAMPLE_TEXTURE2D_LOD(_Thread,sampler_Thread,tex,.23).r;
                    float lace=SAMPLE_TEXTURE2D_LOD(_Lace,sampler_Lace,float2(frac(.34+tex.x*.84),tex.y),.23).r;
                    float silk=lerp(a, saturate(.975*wake+1.37*lace), _Fibres);
                    float fade=saturate(1-abs(st.x));
                    float grain=noise(float2(17.14*x+2.1*b,3.33*u-3.7*_Season)+t*6.3);
                    float edge=exp2(-35*abs(x-.549)) + exp2(-52*abs(x+.641));
                    float core=exp2(-6.4*abs(x+.091-.37*b));
                    float hairs=smoothstep(.471,.96,.78*grain+.56*silk+.15*b);
                    float strands=noise(float2(33.61*x+2.6*grain+1.7*a,2.9*u-7.1*_Season));
                    float streak=exp2(-21*abs(x+.24-.64*(strands-.5)));
                    float light=fade*(.098+.41*silk+.648*hairs+.484*streak)+.283*core;
                    float wisp=smoothstep(.107,.492,grain*.45+a*b+.371*silk);
                    float sep=smoothstep(.21,.68,grain+.42*strands);
                    float3 glaze=lerp(float3(.42,1.34,1.09),float3(1.31,.81,.57),sep);
                    float3 veins=c*glaze*(light*wisp+.64*edge)+float3(1.57,.883,.11)*edge*(.41+.81*grain);
                    return half4(veins*(w*smoothstep(0,.167,fade)),0);
                }
                if(k==7)
                {
                    float g=noise(st*float2(.91,8.42)+float2(t*7,-_Season*3.43));
                    float v=st.y;
                    float t0=frac(t*3.47-_Season*1.147);
                    float x=st.x+.177*(g-.5)+.061*sin(t*37+v*19+_Season*8.73);
                    float e=saturate(1-abs(st.x));
                    float2 strand=float2(frac(v*.814+t0),saturate(x*.42+.5));
                    float weft=SAMPLE_TEXTURE2D_LOD(_Lace,sampler_Lace,strand,.456).r;
                    float ridge=SAMPLE_TEXTURE2D_LOD(_Thread,sampler_Thread,float2(frac(v*.63+t0*.91),strand.y),.428).r;
                    float grain=lerp(.44*g,sqrt(weft*.6+ridge*.4),_Fibres);
                    float pulse=.62+.47*cos(10*v+13*t-_Season*13.3);
                    float band=.257*exp2(-7*abs(x))+.66*grain+.18*g;
                    float fibre=exp2(-27*abs(x))*(.067+.453*grain+.31*g);
                    float coat=w*e*(.63+.41*pulse);
                    return half4((c*(.437*band+.713*fibre)+float3(.27,.62,.32)*fibre)*coat,0);
                }
                if(k==8||k==9)
                {
                    float rows=k==8?6:8;
                    float f=(8*rows-1)*saturate(t);
                    float edge=saturate((1-max(abs(st.x),abs(st.y)))*6.74);
                    float n=noise(i.p.xz*2.37+i.p.yy*1.57-float2(.153,3.814)*_Season);
                    float p=noise(i.p.xz*4.841+i.p.yy*4.216+n-float2(.19,5.153)*_Season);
                    float2 q=st+.092*(float2(n,p)-.5)*edge;
                    float z=1;
                    if(_CameraDepthTexture_TexelSize.z>128)
                    {
                        float eye=LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(i.pos)),_ZBufferParams);
                        z=saturate((eye-LinearEyeDepth(i.pos.z,_ZBufferParams))*2.457);
                    }
                    half4 map=lerp(Alive(q,floor(f),rows),Alive(q,min(8*rows-1,floor(f)+1),rows),frac(f));
                    if(_Flow<.5)
                    {
                        float a=saturate(1-r)*n;
                        map=half4(a,a*.44,a*a*.1,a);
                    }
                    float face=sqrt(saturate(map.r))*(.38+.62*p);
                    float film=saturate(face+.43*map.g);
                    float3 surface=c*(.528*face+.61*map.g)+float3(.75,.826,.71)*map.b;
                    float density=w*edge*z*map.a*(.329+.636*n+.339*p);
                    return half4(surface*density,saturate((1-film)*.283*density));
                }
                // A rough three-dimensional crest with a sharp, wind-torn leading edge.
                float2 p=i.p.xz;
                float curl=noise(p*1.482+float2(.53*t,-.18*t));
                float detail=noise(p*5.22+curl*1.34+t*.713);
                float grain=noise(p*14.8-detail-t*1.491);
                float x=st.x+.242*(curl-.53)+.136*(detail-.4)+.062*(grain-.51);
                float f=saturate(1-abs(st.x));
                float blade=exp2(-39*abs(x-.114));
                float surf=exp2(-6*abs(x+.034));
                float hollow=exp2(-14*abs(x-.147));
                float tip=exp2(-33*abs(x+.32+(detail-.51)*.31));
                float turb=saturate(detail*1.194+grain*.414+curl*.713-.58);
                float crest=blade*(.78+.92*detail)+hollow*.41+tip*turb*.76;
                float cloud=surf*(.152+.67*turb);
                float eddy=noise(p*6.7+.88*grain-float2(.24,2.31)*t);
                float foam=exp2(-27*abs(x+.54-.33*eddy))*smoothstep(.41,.69,curl*.47+detail*.56+grain*.24);
                float fleck=smoothstep(.64,.84,eddy*.68+.61*grain)*exp2(-6.4*abs(x-.31));
                float3 ridge=c*(crest+cloud*.86+foam*.71)+float3(.36,1.23,.671)*turb*(.54*blade+surf*.46);
                ridge+=float3(1.74,1.13,.438)*fleck+float3(.38,.71,.36)*blade*eddy;
                return half4(ridge*w*f,saturate(.23*w*f*cloud));
            }
            ENDHLSL
        }
    }
}
