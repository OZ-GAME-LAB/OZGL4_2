Shader "GameLab/Bern/Breach"
{
    Properties
    {
        [HideInInspector] _Depth ("Depth", Float) = 0
        [HideInInspector] _Test ("Test", Float) = 4
        [NoScaleOffset] _Fissure ("Cracks", 2D) = "black" {}
        [NoScaleOffset][Normal] _Basin ("Paving", 2D) = "bump" {}
        [NoScaleOffset] _Pyre ("Burst", 2D) = "black" {}
        [NoScaleOffset] _Dust ("Ash", 2D) = "black" {}
        [NoScaleOffset] _Cinder ("Embers", 2D) = "black" {}
        [HideInInspector] _Sheets ("Use sheets", Float) = 0
        [HideInInspector] _Flat ("Procession", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+3" "RenderType"="Transparent" }
        Pass
        {
            Cull Off ZWrite [_Depth] ZTest [_Test] Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 4.5
            #pragma editor_sync_compilation
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float _Clock, _Flat, _Ruin, _Sheets;
            float4 _Pledge, _Warden, _Radiance;
            CBUFFER_END
            struct V
            {
                float4 pos:SV_POSITION;
                float3 p:TEXCOORD0;
                float4 shape:TEXCOORD1;
                float4 colour:TEXCOORD2;
                half3 n:TEXCOORD3;
            };
            V Vert(float3 p:POSITION, float4 shape:TEXCOORD0, float4 c:COLOR,float3 n:NORMAL)
            {
                V o;
                o.shape=shape;
                o.colour=c;
                o.n=0;
                if(_Flat>1.5)
                {
                    o.n=TransformObjectToWorldNormal(n);
                    o.shape=float4(p,0);
                }
                else if(_Flat>.5)
                {
                    o.shape=float4(p,0);
                    p=float3(p.x*.833,0,p.y*_Pledge.y*_Pledge.x-p.z*.35);
                }
                o.p=TransformObjectToWorld(p);
                o.pos=TransformWorldToHClip(o.p);
                return o;
            }

            float hash(float3 p)
            {
                p=frac(p*.1031);
                p+=dot(p,p.yzx+33.33);
                return frac((p.x+p.y)*p.z);
            }

            float noise(float3 p)
            {
                float3 f=frac(p);
                f=f*f*(3-2*f);
                float3 a=floor(p);
                float4 h=lerp(float4(hash(a),hash(a+float3(1,0,0)),hash(a+float3(0,1,0)),hash(a+float3(1,1,0))),
                        float4(hash(a+float3(0,0,1)),hash(a+float3(1,0,1)),hash(a+float3(0,1,1)),hash(a+1)),f.z);
                return lerp(lerp(h.x,h.y,f.x),lerp(h.z,h.w,f.x),f.y);
            }
            half4 Fog(V i)
            {
                float3 ray=normalize((i.p-_WorldSpaceCameraPos)/float3(1,i.colour.y,1));
                float x=dot(i.shape.xyz,ray);
                float d=x*x+1-dot(i.shape.xyz,i.shape.xyz);
                clip(min(d,-x));
                float halfWidth=sqrt(max(d,.001));
                float3 centre=i.shape.xyz-ray*x;
                float3 p=centre-ray*halfWidth;
                float3 stepRay=ray*(2*halfWidth/9);
                float seed=i.colour.z;
                float ramp=_Clock*1.97;
                p+=stepRay*hash(float3(floor(i.pos.xy),seed));
                half4 sum=0;
                [unroll(9)]
                for(int j=0;j<9;j++)
                {
                    float3 q=p*2.21 + float3(seed,-ramp,seed*.615);
                    float grain=noise(q)*.64+noise(q*2.83)*.36;
                    float density=saturate((.493-dot(p,p)+.84*grain)*1.41);
                    half3 colour=lerp(half3(.016,.037,.081),half3(.109,.327,.574),
                        saturate(p.y*.6+grain*.9));
                    colour+=half3(.238,.532,.891)*pow(saturate(grain),3);
                    float hot=smoothstep(.018,.26,_Ruin)*(1-smoothstep(.39,1.28,_Ruin));
                    colour=lerp(colour,half3(.054,.016,.124)+half3(.492,.117,1.071)*grain*grain,hot*.718);
                    float a=density*i.colour.a*.224*halfWidth;
                    sum+=half4(colour*a,a)*(1-sum.a);
                    p+=stepRay;
                }
                return sum;
            }

            #include "BernFault.hlsl"

            half4 Frag(V i,bool front:SV_IsFrontFace):SV_Target
            {
                if(_Flat>2.5)
                {
                    if(!front) discard;
                    float t=_Radiance.x;
                    float show=_Radiance.y;
                    float3 p=(i.p-_Warden.xyz)/_Warden.w;
                    float3 n=normalize(i.n);
                    float3 eye=GetWorldSpaceNormalizeViewDir(i.p);
                    float k=noise(p*2.41-float3(.99,t*2.49,.17));
                    float r=noise(p*6.73+float3(k,-.78*t,0));
                    float f=.61*k+.39*r;
                    float live=show*1.317+.63*f-.763-saturate((1.61-p.y)*.77)*.485;
                    clip(live);
                    float edge=1-smoothstep(.005,.134,live);
                    float rim=pow(1-saturate(dot(n,eye)),2.74);
                    float sun=saturate(dot(n,normalize(float3(-.57,.844,-.31))));
                    float light=pow(saturate(dot(n,normalize(eye+float3(.47,.75,-.33)))),27);
                    float flow=pow(saturate(1-abs(f-.58)*13),3);
                    float impact=exp2(-abs(_Radiance.w)*13);
                    half3 azure=lerp(half3(.094,1.223,2.714),half3(2.18,.864,.117),_Radiance.z);
                    half3 ember=lerp(half3(.114,.394,2.41),half3(1.318,.238,.033),_Radiance.z);
                    half3 c=half3(.012,.041,.087)+.041*ember+azure*(.595*rim+.11*sun*sun+.144*light);
                    c+=ember*(.14*flow+.196*rim+.119*f*f);
                    c+=azure*(.82*edge+.374*flow*impact);
                    float alpha=smoothstep(.576,1.663,p.y)*(.523+.419*show)*show;
                    clip(alpha-.025);
                    return half4(c*alpha*(.368+.527*f+.276*impact),alpha*.497);
                }
                if(_Flat>1.5)
                {
                    if(!front)discard;
                    float3 q=i.shape.xyz;
                    float w=_Pledge.x;
                    float wind=noise(q*3.553-float3(0,_Pledge.w*.927,0));
                    float show=w*1.19-.131*q.y+.557*wind-.584;
                    clip(show);
                    float alpha=w*smoothstep(.04,.901,q.y)*(.68+.32*wind);
                    clip(alpha-.025);
                    float3 v=GetWorldSpaceNormalizeViewDir(i.p);
                    float3 n=normalize(i.n);
                    float shine=pow(1-saturate(dot(n,v)),2.7);
                    float hot=1-smoothstep(.0,.107,show);
                    float allied=_Pledge.z;
                    half3 blue=half3(.132,.693,1.713);
                    half3 tint=allied==2?half3(1.608,.816,.251):allied==4?half3(.141,1.354,.969):blue;
                    float key=saturate(dot(n,normalize(float3(-.522,.912,-.382))));
                    half3 c=half3(.011,.025,.086)+(.053+.15*key*key+.41*shine+1.13*hot)*tint;
                    return half4(c*(.414+.47*wind+.253*_Pledge.y)*alpha,alpha*.437);
                }
                if(_Flat>.5)
                {
                    float grain=noise(i.p*3.13+_Pledge.w*.73);
                    float a=saturate(_Pledge.x*1.1)*(.463+.228*grain);
                    return half4(half3(.005,.009,.029)*a,a);
                }
                if(i.shape.w<1.5)
                {
                    if(front) discard;
                    return Fog(i);
                }
                if(i.shape.w<2.5)
                {
                    float rift=1-smoothstep(.02,1,abs(i.shape.x));
                    float fire=pow(saturate(rift),2.8)*saturate(1-i.shape.y*i.shape.y);
                    return half4(i.colour.rgb*(fire+.33*fire*fire)*i.colour.a,0);
                }
                if(i.shape.w<3.5)
                {
                    float3 n=normalize(cross(ddy(i.p),ddx(i.p))+1e-8);
                    float3 v=GetWorldSpaceNormalizeViewDir(i.p);
                    n=faceforward(n,-v,n);
                    float sun=saturate(dot(n,normalize(float3(-.633,.833,-.31))));
                    float rough=.61+.84*noise(i.p*13.82)+.55*noise(i.p*43.78);
                    float sheen=pow(1-saturate(dot(n,v)),3.2);
                    float seams=pow(1-saturate(abs(noise(i.p*8.46)-.53)*22),3);
                    float strength=i.colour.g;
                    half3 c=half3(.012,.018,.036)*rough*(.571+sun*2.741);
                    c+=half3(.126,.422,1.283)*(sheen*.38+seams*.021+max(0,-n.y)*.668)*strength;
                    float rebirth=smoothstep(.066,.19,_Ruin)*(1-smoothstep(.676,1.716,_Ruin));
                    c+=half3(.051,.182,.317)*(.33*sun+.694*sheen)*(.61+.737*noise(i.p*17))*rebirth;
                    c+=half3(.86,.114,2.472)*rebirth*(.024*sun+.119*seams+.096*sheen)*strength;
                    if(strength>1.1)c+=half3(.027,.348,.85)*(strength-1.1);
                    return half4(c,1);
                }
                if(i.shape.w<4.5)return Fracture(i);
                if(i.shape.w>15.5)
                {
                    float u=i.shape.x;
                    float v=i.shape.y;
                    float seed=i.colour.r;
                    float side=abs(u);
                    float phase=seed*19.317;
                    float vein=sin(v*54.77-side*6.74+phase+u*4.56);
                    float fibre=noise(float3(u*1.492,v*9.24,phase));
                    float live=i.colour.a;
                    float gap=smoothstep(.371,.966,side)*smoothstep(.49,1.0,vein);
                    float shaft=exp2(-side*18.37);
                    float ragged=saturate((1.073-side+.217*(fibre-.48)-gap*.321)*6.49);
                    float tip=1-smoothstep(.858,1.023,v);
                    float wake=exp2(-abs(side-.842+.085*vein)*16.36);
                    float burn=pow(saturate(.331+.661*fibre+.13*vein),3);
                    half3 tint=lerp(half3(.076,.451,1.732),half3(.964,.149,2.044),seed);
                    float face=i.colour.g;
                    half3 body=half3(.004,.008,.035)+tint*(.036+.048*fibre+.097*burn);
                    float edge=(.693*shaft+.519*wake+.17*burn)*(.481+.74*face);
                    half3 shade=body*face+tint*edge;
                    shade+=half3(.234,1.16,1.824)*i.colour.b*(.75*shaft+burn+.56*wake);
                    return half4(shade,.467+.168*face)*(ragged*live*tip);
                }
                if(i.shape.w>14.5)
                {
                    // Exposed stone. Light leaks up the inner walls and catches
                    // the broken bevels, leaving a dark face towards the camera.
                    float3 n=normalize(cross(ddy(i.p),ddx(i.p))+1e-8);
                    float3 eye=GetWorldSpaceNormalizeViewDir(i.p);
                    n=faceforward(n,-eye,n);
                    float3 uv=i.p+float3(0,i.colour.r*4.36,0);
                    float chip=noise(uv*7.41);
                    float dust=noise(uv*34.33);
                    float coarse=noise(uv*3.831);
                    float fine=noise(uv*68.386);
                    float etch=noise(uv*13.133+.508*chip);
                    float crack=exp2(-abs(etch+.141*coarse+.032*dust-.567)*81);
                    float grain=.046+.643*chip+.664*dust+.46*fine+.387*coarse;
                    float lit=saturate(dot(n,normalize(float3(-.517,.787,-.314))));
                    float glint=pow(saturate(dot(n,normalize(eye+float3(-.63,.74,-.31)))),23);
                    float lip=pow(1-saturate(dot(eye,n)),3);
                    float cut=exp2(-abs(chip+.063*dust-.516)*116.0);
                    float inner=saturate(i.shape.x);
                    float high=saturate(i.shape.y);
                    float heat=i.colour.g;
                    float fissure=heat*inner*(.606*(1-high)+cut*.31+.257*lip);
                    float bevel=saturate(i.shape.z*4.137)*(1-saturate((i.shape.z-.526)*2.11))*high;
                    float coal=(1-smoothstep(.716,2.299,_Ruin))*(.37+.741*coarse);
                    float fall=saturate(.63+.153*lit+.11*i.colour.r);
                    half3 slab=half3(.008,.012,.032)*grain*(fall+lit*2.19);
                    slab+=half3(.026,.071,.166)*grain*(lip*.773+glint+.526*lit*lit);
                    slab*=.727+.359*dust+.217*fine;
                    slab*=1-.671*crack;
                    slab+=half3(.067,.337,1.169)*(.168*lip+.048*cut+.331*glint)*heat;
                    slab+=half3(.081,.231,.466)*bevel*(.124+lit*.63)*grain*coal;
                    slab+=half3(.372,.102,.861)*coal*crack*(.161+.571*inner+.15*bevel);
                    slab+=lerp(half3(.083,.587,1.423),half3(.615,.113,1.465),chip)*fissure;
                    return half4(slab,1);
                }
                if(i.shape.w>13.5)
                {
                    float occlusion=pow(saturate(1-dot(i.shape.xy,i.shape.xy)),2.736)*i.colour.a;
                    return half4(half3(.006,.002,.013)*occlusion,occlusion);
                }
                if(i.shape.w>12.5)return BernPressure(i);
                if(i.shape.w>9.5)return BernPlume(i);
                if(i.shape.w>8.5)
                {
                    float3 n=normalize(cross(ddy(i.p),ddx(i.p))+1e-8);
                    float3 eye=GetWorldSpaceNormalizeViewDir(i.p);
                    n=faceforward(n,-eye,n);
                    float spec=pow(saturate(dot(n,normalize(eye+float3(-.62,.81,-.31)))),17);
                    float a=abs(i.shape.y)+abs(i.shape.z);
                    float lip=smoothstep(.85,.976,a);
                    float shine=pow(1-saturate(dot(n,eye)),3);
                    float sun=saturate(dot(n,normalize(float3(.66,.52,.34))));
                    float ray=saturate(.013+.094*sun+shine*.19+.356*lip+1.148*spec);
                    half3 gem=lerp(half3(.084,.814,2.765),half3(.766,.141,2.618),smoothstep(.47,.71,i.colour.x));
                    half3 cut=gem*(.069+ray)+half3(.772,1.178,2.61)*spec;
                    return half4(cut*i.colour.z,1);
                }
                if(i.shape.w>7.5)
                {
                    float arc=abs(i.shape.x);
                    float stArc=exp2(-arc*14.8)+.137*exp2(-arc*2.74);
                    return half4(i.colour.rgb*stArc*i.colour.a,0);
                }
                if(i.shape.w>6.5)
                {
                    float mid=abs(i.shape.x);
                    float lineStrength=exp2(-mid*7)+.22*(1-smoothstep(.07,.96,mid));
                    return half4(i.colour.rgb*lineStrength*i.colour.a,0);
                }
                float2 q=i.shape.xy;
                float age=_Clock;
                float grain=noise(i.p*float3(3.8,1.7,3.8)-float3(.56,age*3.91,.211));
                float strength=i.colour.a;
                if(i.shape.w<5.5)
                {
                    float d=abs(q.y+.26*(grain-.5));
                    float rim=exp2(-.19*d*50)+.154*exp2(-.38*d*d*9);
                    return half4(i.colour.rgb*rim*strength*(.323+.835*grain),0);
                }
                float knot=sin(q.y*7.242+age*6.23+i.shape.z*16.21+grain*3.262);
                float spine=q.x+.327*knot;
                float blade=1-smoothstep(.012,1,abs(spine));
                float cloud=noise(i.p*float3(9.1,2.4,9.1)-float3(.53,age*5.33,.14));
                float curtain=saturate(1-q.y)*blade;
                float edge=smoothstep(.0,.116,1-q.y);
                float strands=exp2(-19.81*abs(spine+.239*(cloud-.386)));
                float ray=curtain*(.09+.413*cloud+.33*grain+.798*strands);
                ray*=saturate((.371+grain+cloud*.43-q.y)*1.75);
                return half4(i.colour.rgb*strength*edge*ray,0);
            }
            ENDHLSL
        }
    }
}
