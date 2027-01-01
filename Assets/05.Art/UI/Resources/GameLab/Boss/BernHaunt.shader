Shader "GameLab/Bern/Haunt"
{
    Properties { _Wisps ("Spirit", 2D) = "gray" {} }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+2" "RenderType"="Transparent" }
        Pass
        {
            Cull Off ZWrite Off ZTest LEqual Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 4.5
            #pragma editor_sync_compilation
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            TEXTURE2D(_Wisps); SAMPLER(sampler_Wisps);
            CBUFFER_START(UnityPerMaterial)
            float _Clock;
            float4 _Sanctuary, _Pulse;
            CBUFFER_END
            struct V
            {
                float4 pos:SV_POSITION;
                float3 p:TEXCOORD0;
                float4 v:TEXCOORD1;
                float4 col:TEXCOORD2;
            };
            V Vert(float3 p:POSITION, float4 shape:TEXCOORD0, float4 c:COLOR)
            {
                V o;
                o.p=TransformObjectToWorld(p);
                if (shape.w==3)
                {
                    o.p+=UNITY_MATRIX_V._m00_m01_m02*shape.x+UNITY_MATRIX_V._m10_m11_m12*shape.y;
                    shape.xy=sign(shape.xy);
                }
                o.pos=TransformWorldToHClip(o.p);
                o.v=shape;
                o.col=c;
                return o;
            }
            float hash(float3 p)
            {
                p=frac(p*.1031);
                p+=dot(p,p.yzx+33.33);
                return frac((p.x+p.y)*p.z);
            }
            float mist(float3 p)
            {
                float3 s=floor(p), f=frac(p);
                f=f*f*(3-2*f);
                float4 v=dot(s,float3(1,57,241))+float4(0,1,57,58);
                float4 h=lerp(frac(sin(v)*43758.54),frac(sin(v+241)*43758.54),f.z);
                return lerp(lerp(h.x,h.y,f.x),lerp(h.z,h.w,f.x),f.y);
            }
            float clearance(V i)
            {
                if(_CameraDepthTexture_TexelSize.z<3) return 100;
                float opaque=SampleSceneDepth(GetNormalizedScreenSpaceUV(i.pos.xy));
                float surface=LinearEyeDepth(i.pos.z,_ZBufferParams);
                return max(0,LinearEyeDepth(opaque,_ZBufferParams)-surface)*
                    length(i.p-_WorldSpaceCameraPos)/max(.01,surface);
            }
            // Trace only the segment between the entry face and opaque scene geometry.
            half4 Gallery(V i,float3 d,float stopAt)
            {
                float3 ray=d/i.col.xyx;
                float3 local=i.v.xyz;
                float radius=dot(ray,ray);
                float nearT=-dot(local,ray);
                float det=nearT*nearT-radius*(dot(local,local)-1);
                clip(det);
                float root=sqrt(max(.00001,det));
                float entry=max(0,(nearT-root)/radius);
                float chord=min(stopAt,(nearT+root)/radius)-entry;
                clip(chord-.003);
                float t=_Sanctuary.w;
                float awakening=smoothstep(-1.91,-.77,t)*(1-smoothstep(-.25,.336,t));
                float light=exp2(-abs(t+.834)*9.73)+.64*exp2(-abs(t+1.567)*8.17)+
                    exp2(-abs(t-.128)*7.64);
                float3 violet=float3(.256,.062,.57);
                float3 blue=float3(.037,.216,.689);
                float3 wash=0;
                float transmission=1;
                float stepSize=chord/8;
                float bias=hash(float3(floor(i.pos.xy),i.col.z));
                [unroll(8)]
                for(int s=0;s<8;s++)
                {
                    float u=entry+stepSize*(s+.226+.57*bias);
                    float3 p=local+u*ray;
                    float3 world=i.p+d*u;
                    float3 toWindow=_Sanctuary.xyz-world;
                    float3 q=p*3.21+i.col.z+float3(t*.473,-t*.674,t*.361);
                    q.y+=.53*sin(q.x*.834+q.z*.32+t*.622);
                    float n=mist(q);
                    float fine=mist(q*2.746+n*.86+t*.403);
                    float3 trails=SAMPLE_TEXTURE2D_LOD(_Wisps,sampler_Wisps,
                        q.xy*.218+q.zy*.163+n*.087+fine*.066+t*.132,0).rgb;
                    float curl=mist(q*6.134+n*.867+fine+t*.926)*.585+trails.r*.624;
                    float density=saturate((n*.771+fine*.524+.231*curl-.305-dot(p,p)*.619)*2.073);
                    float3 sun=normalize(toWindow+.001);
                    float back=mist(q+sun*.419);
                    float trace=saturate(.323+dot(p,sun)*.42+(n-back)*1.638);
                    float halo=exp2(-length(toWindow)*.136);
                    float silver=pow(trace,3);
                    float3 shade=float3(.004,.004,.018)+float3(.032,.021,.087)*n*n;
                    float gale=saturate(.411+fine*.65+.5*silver);
                    shade+=blue*(.024+trace*.098+light*(.124+silver*.472))*gale;
                    shade+=violet*halo*awakening*(.07+trace*.571+silver*.443);
                    float absorb=1-exp2(-density*stepSize*.812);
                    wash+=shade*(transmission*absorb);
                    transmission*=1-absorb;
                }
                return half4(wash,1-transmission)*i.col.a;
            }
            // Rolling, underlit dust caught in the cut. Integrate density from
            // front to back instead of stacking a row of additive light shafts.
            half4 Rupture(V i,float3 d,float stopAt)
            {
                float t=_Pulse.w;
                float3 v=i.v.xyz;
                float3 ray=d/max(.001,i.col.xyx);
                float3 bounds=(sign(ray)-v)/(ray+1e-6);
                float path=min(stopAt,min(min(bounds.x,bounds.y),bounds.z));
                clip(path-.0001);
                float seed=i.col.z;
                float bias=hash(float3(floor(i.pos.xy),seed));
                float ds=path/10;
                float left=1;
                float3 colour=0;
                [unroll(10)]
                for (int k=0;k<10;k++)
                {
                    float3 q=v+ray*(ds*(k+.097+.781*bias));
                    float height=saturate(q.y*.5+.5);
                    float2 gust=float2(sin(t*5.307+height*4.386+seed),cos(height*7.78-t*4.573));
                    float3 displaced=q;
                    displaced.xz-=gust*.163*height;
                    float3 x=displaced*float3(2.33,2.09,2.83)+float3(seed,-3.74*t,1);
                    float n=mist(x);
                    float w=mist(x*3.247+.637*n+t*1.327);
                    float2 st=x.xy*.293+x.zy*.173+float2(.14,-.389)*t+.127*w;
                    float silk=SAMPLE_TEXTURE2D_LOD(_Wisps,sampler_Wisps,st,0).r;
                    float radius=dot(q,q)*.829;
                    float body=saturate(.438+.263*w+.329*n+.326*silk-radius);
                    float haze=body*body*(.387+.64*n+.411*w);
                    float light=exp2(-3.67*height)*(.341+w);
                    float breath=saturate((.626-body+.391*n)*1.38);
                    float3 shade=lerp(float3(.002,.002,.011),float3(.049,.066,.144),breath);
                    shade+=float3(.062,.397,1.241)*light*(.247+breath)*i.col.a;
                    shade+=float3(.224,.104,.646)*pow(saturate(w+.147*silk),4)*breath;
                    float alpha=1-exp2(-ds*1.927*haze);
                    colour+=shade*alpha*left;
                    left*=1-alpha;
                }
                return half4(colour,1-left)*i.col.a;
            }
            half4 SoulColumn(V i,float3 d,float stopAt)
            {
                float t=_Pulse.w;
                float3 v=i.v.xyz;
                float3 ray=d/max(.001,i.col.xyx);
                float3 ends=(sign(ray)-v)/(ray+1e-6);
                float lengthInside=min(stopAt,min(min(ends.x,ends.y),ends.z));
                clip(lengthInside-.0001);
                float seed=i.col.z;
                float bias=hash(float3(floor(i.pos.xy),seed));
                float stepSize=lengthInside/13;
                float3 fire=0;
                [unroll(13)]
                for(int s=0;s<13;s++)
                {
                    float3 q=v+ray*(stepSize*(s+.124+.79*bias));
                    float h=saturate(q.y*.5+.5);
                    float2 turn=float2(cos(h*9+t*5+seed),sin(h*6-t*7+seed));
                    float2 a=q.xz-turn*(.021+.163*h*h);
                    float3 z=float3(a*2.717,h*6.136-t*10.76+seed);
                    float n=mist(z);
                    float w=mist(z*float3(3.43,3.81,1.88)+n*1.213+t*1.52);
                    float pulse=.19+.81*i.col.a;
                    float broad=(.669-h*.39)*(.449+.571*n+.337*w)*pulse;
                    float2 flow=float2((a.x+a.y*.641)*.612,h*1.733-t*3.592);
                    float3 silk=SAMPLE_TEXTURE2D_LOD(_Wisps,sampler_Wisps,flow+n*.181+w*.085,0).rgb;
                    float r=length(a+turn*(n-.44)*.286+(silk.xz-.5)*.16);
                    float flareLine=exp2(-abs(r-broad*.673)*26.31);
                    float shaft=exp2(-r*7.723/broad);
                    float aura=exp2(-r*4.021/broad)*(.263+1.341*w);
                    float filament=exp2(-abs(r-.911*broad)*40.21)*n*w;
                    float fall=1-smoothstep(.41,.989,h+.32*(.48-n));
                    fall*=1-smoothstep(.72,.998,r);
                    float3 crown=float3(.133,1.347,3.663);
                    float3 violet=float3(2.293,.137,3.661);
                    float3 blue=float3(.14,.656,2.617);
                    float3 tint=seed<.5?violet:lerp(blue,violet,.205+.42*n);
                    float3 c=shaft*(float3(.714,1.36,2.17)+tint)*(1+3.14*w);
                    c+=tint*(aura*(.431+n)+flareLine*.53*w);
                    c+=crown*(filament*.718+flareLine*.34*n*n);
                    fire+=c*fall*(.473+.864*silk.g+.319*w);
                }
                return half4(fire*(stepSize/max(.001,i.col.x)*i.col.a*.793),0);
            }
            half4 Frag(V i, bool front:SV_IsFrontFace):SV_Target
            {
                if(i.v.w>6.5)
                {
                    float x=abs(i.v.x);
                    float glow=exp2(-x*8.42)+.276*(1-smoothstep(.037,.94,x));
                    return half4(i.col.rgb*glow*i.col.a,0);
                }
                if(i.v.w>3.5)
                {
                    if(front) discard;
                    return SoulColumn(i,normalize(i.p-_WorldSpaceCameraPos),clearance(i));
                }
                if(i.v.w>2.5)
                {
                    float r=length(i.v.xy);
                    float halo=pow(saturate(1-r),2.13);
                    float strength=exp2(-r*11.1)+.319*halo;
                    return half4(i.col.rgb*i.col.a*strength,0);
                }
                if(front) discard;
                float stopAt=clearance(i);
                float3 dir=normalize(i.p-_WorldSpaceCameraPos);
                if(i.v.w<1.5) return Gallery(i,dir,stopAt);
                return Rupture(i,dir,stopAt);
            }
            ENDHLSL
        }
    }
}
