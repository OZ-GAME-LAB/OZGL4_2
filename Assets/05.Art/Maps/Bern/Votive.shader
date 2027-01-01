Shader "OZGL4/Knights/Bern/Votive"
{
    Properties
    {
        _Age("Time",Float)=0
        _Phase("Awake",Range(0,1))=0
        _Force("Peal",Range(0,1))=0
        _Style("Beam, aura, dust, vapour, fire",Float)=0
        _Stiff("Wind",Float)=1
        [HDR]_Tint("Moon",Color)=(.09,.54,1.78,1)
        _Level("Intensity",Float)=.32
    }
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent-90" "RenderType"="Transparent"}
        Pass
        {
            Blend One One
            ZTest LEqual ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma editor_sync_compilation
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Sanctum.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _Tint;
            float _Age, _Phase, _Force, _Style, _Stiff, _Level, _OathNight;
            CBUFFER_END
            struct V { float4 pos:SV_POSITION;float2 uv:TEXCOORD0; float3 param:TEXCOORD1; };
            V Vert(float3 p:POSITION, float2 uv:TEXCOORD0, float4 at:TEXCOORD1)
            {
                V o;
                o.uv=uv;
                float3 center=TransformObjectToWorld(p);
                float2 xy=uv*2-1;
                float t=_Age;
                float2 size=at.xy;
                float fac=1;
                if(_Style==2)
                {
                    float ascent=frac(t*at.w+at.z);
                    float w=at.z*78+t*1.35;
                    center.y+=ascent*(2.21+at.x*8.2);
                    center.x+=.21*sin(w)+ascent*.37;
                    center.z+=.17*cos(w*.67);
                    fac=saturate(ascent*5)*saturate(5-5*ascent)*(.71+.28*cos(at.z*90+t*5));
                    xy=rot2(xy,at.z*12+.81*sin(w));
                    size*=.9+_Phase*.32;
                }
                if(_Style==3)
                {
                    center.x+=.38*sin(t*.5+at.z*51);
                    center.y+=.08*cos(t+at.z*156);
                }
                if(_Style!=0)
                {
                    float3 right=UNITY_MATRIX_V[0].xyz;
                    float3 up=UNITY_MATRIX_V[1].xyz;
                    if(_Style==3)
                    {
                        right=normalize(float3(right.x,0,right.z));
                        up=normalize(cross(right,float3(0,1,0)));
                        center.y+=.164;
                        size.y*=1.44;
                    }
                    if(_Style==4)
                    {
                        up=float3(0,1,0);
                        // A single candle stays legible. The fire bowls overlap twelve flames.
                        fac=lerp(.93,.37,smoothstep(.13,.34,at.y));
                    }
                    center+=right*xy.x*size.x+up*xy.y*size.y;
                }
                o.pos=TransformWorldToHClip(center);
                o.param=float3(at.z,at.w,fac);
                return o;
            }
            half4 Frag(V i):SV_Target
            {
                float2 uv=i.uv,p=uv*2-1;
                float r2=dot(p,p);
                float t=_Age;
                float s=i.param.x;
                float e=_Level*(1-_OathNight)*(1+_Phase*.69+_Force*1.6);
                float light=0;
                float silver=0;
                if(_Style==0)
                {
                    float x=uv.x*12+.12*sin(t*.49+s*13);
                    float ray=.19+.8*noise2(float2(x,.11*t+s))+.53*noise2(float2(5*x,.41*t+s));
                    float ends=smoothstep(0,.3,uv.y)*smoothstep(0,.32,1-uv.y);
                    light=ends*ray*pow(saturate(1-abs(p.x)),1.92);
                }
                else if(_Style==1)
                {
                    light=.67*exp(-5.5*r2)+.53*exp(-18*r2);
                    light*=i.param.y*(.945+.064*sin(s*21+t*4));
                }
                else if(_Style==2)
                {
                    light=(.23*exp(-5*r2)+exp(-42*r2)*1.41)*i.param.z;
                    silver=saturate(.47-r2*2);
                }
                else if(_Style==3)
                {
                    float2 v=float2(p.x*3.35+t*.18,p.y*1.39+t*.092)+s*61;
                    float n=noise2(v+.68*noise2(v*1.68-t*.28));
                    n+=.51*noise2(v*2.46+.055*t)-.27;
                    light=pow(saturate(n),2)*pow(saturate(1-r2),2);
                }
                else
                {
                    e*=i.param.z*(1-_Phase*.22);
                    t+=s*138;
                    float x=abs(p.x-.131*uv.y*sin(uv.y*8.-t*4.3)-uv.y*uv.y*(.16*sin(t*3.15)+.04));
                    float h=uv.y+.037*sin(t*5.41);
                    float flame=length(float2(x*lerp(1.01,3.6,h),h*1.39-.56));
                    float dark=pow(saturate(1-r2),3.16);
                    light=.16*dark+pow(saturate(1-flame*1.56),1.6)*3.13;
                    silver=.76*exp(-26*flame*flame);
                }
                float raised=smoothstep(.279,.89,_Phase);
            float gain=_Style==0?.87:_Style==1?.107:_Style==2?.55:_Style==3?.51:.115;
            float3 tone=lerp(_Tint.rgb,half3(1.08,1.71,2.16),silver);
            if(_Style==3)tone=lerp(tone,float3(.147,.315,1.068),raised*.61);
            return half4(tone*light*e*(1+gain*raised),0);
            }
            ENDHLSL
        }
    }
}
