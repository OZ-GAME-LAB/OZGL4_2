Shader "GameLab/Boss/Wildfire"
{
    Properties { _Seconds("Seconds",Float)=0 }
    SubShader
    {
        Tags { "Queue"="Transparent+20" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Seconds;
            CBUFFER_END
            struct In { float3 position:POSITION; float4 tint:COLOR; float4 data:TEXCOORD0; };
            struct V { float4 screen:SV_POSITION; float4 tint:COLOR; float4 data:TEXCOORD0; };
            V Vert(In a)
            {
                V v;
                v.screen=TransformWorldToHClip(a.position);
                v.tint=a.tint;
                v.data=a.data;
                return v;
            }
            float hash(float2 v)
            {
                float3 a=frac(v.xyx*float3(.1031,.1030,.0973));
                a+=dot(a,a.yzx+33.33);
                return frac((a.x+a.y)*a.z);
            }
            float noise(float2 p)
            {
                float2 a=floor(p), f=frac(p);
                f=f*f*(3-2*f);
                return lerp(lerp(hash(a),hash(a+float2(1,0)),f.x),
                    lerp(hash(a+float2(0,1)),hash(a+1),f.x),f.y);
            }
            float plume(float2 p)
            {
                float2x2 turn=float2x2(1.76,1.07,-1.07,1.76);
                float n=.53*noise(p);
                p=mul(turn,p);
                n+=.27*noise(p);
                p=mul(turn,p);
                return n+.14*noise(p)+.06*noise(mul(turn,p));
            }
            half4 Frag(V v):SV_Target
            {
                float2 uv=v.data.xy;
                float mode=v.data.z;
                float seed=v.data.w;
                half4 c=v.tint;
                float r=dot(uv,uv);
                if(mode>10.5)
                {
                    // A tapered tongue of drawn-in fire. Thin gold centre, dark orange edges.
                    float u=uv.x;
                    float m=noise(float2(u*8+seed+_Seconds*6,uv.y*1.5+seed));
                    float d=abs(uv.y+.46*(m-.5));
                    float power=smoothstep(0,.2,u)*(1-smoothstep(.46,1,u));
                    float a=(1-smoothstep(.03,.87,d))*c.a*power;
                    float3 heat=lerp(c.rgb,float3(6,2.1,.23),saturate(.92-3.1*d+.67*m));
                    return half4(heat*a,.36*a);
                }
                if(mode>9.5)
                {
                    // Advect the surface of the fireball towards the tightening white centre.
                    float d=sqrt(r);
                    clip(1.01-d);
                    float2 p=uv*float2(2.1,2.43);
                    float phase=4.6*d+_Seconds*4.7;
                    float2 vtx=float2(p.y,-p.x);
                    float2 q=p+vtx*(.33+.19*sin(phase))+float2(.19,-1.31)*_Seconds;
                    float n=plume(q+float2(noise(vtx+_Seconds*2.8),.28*sin(phase)));
                    float f=plume(p*3.5+n*3.7+float2(-1.8,-4.1)*_Seconds);
                    float edge=d+.43*(n-.48)+.19*(f-.48);
                    float flame=(1-smoothstep(.51,.85,edge))*(1-smoothstep(.83,1,d));
                    float temp=saturate(1.04-edge+.6*(f-.53)+.19*seed);
                    float3 lava=lerp(float3(1.04,.033,.003),float3(4.9,.41,.017),smoothstep(.08,.53,temp));
                    lava=lerp(lava,float3(7.1,3.26,.29),smoothstep(.46,.77,temp));
                    lava=lerp(lava,float3(12,10.1,4.5),smoothstep(.72,.97,temp));
                    float alpha=c.a*flame;
                    return half4(lava*alpha,.91*alpha);
                }
                if(mode>8.5)
                {
                    float a=(1-smoothstep(.72,1,abs(uv.x)))*c.a;
                    float core=1-smoothstep(.04,.46,abs(uv.y));
                    float halo=.27*(1-smoothstep(0,1,abs(uv.y)));
                    return half4(c.rgb*a*(core+halo),0);
                }
                if(mode>7.5)
                {
                    float2 p=uv*float2(3,6)+seed;
                    float fibre=plume(p*float2(2.1,.41));
                    float fissure=abs(frac(uv.x*1.8+fibre*1.45+.11*sin(uv.y*43+seed))-.5);
                    float crack=(1-smoothstep(.009,.075,fissure))*smoothstep(.29,.75,fibre);
                    float edge=sqrt(saturate(1-uv.x*uv.x));
                    float3 bark=lerp(float3(.034,.011,.009),float3(.42,.18,.06),
                        saturate(edge*(.39+fibre+.48*uv.x)*fibre));
                    float heat=saturate(c.r-.16);
                    float3 sap=float3(4.8,.52,.051)*crack*heat;
                    return half4(bark+sap+float3(.04,.24,.3)*(1-edge)*saturate(-uv.x),1);
                }
                if(mode>6.5)
                {
                    float2 drift=float2(uv.x*11-_Seconds*5.6,uv.y*2.9-_Seconds*2.2);
                    float2 ripple=float2(noise(drift),noise(drift*1.43+27))-.5;
                    float w=smoothstep(.01,.18,uv.x)*(1-smoothstep(.69,1,uv.x));
                    w*=1-smoothstep(.39,.99,abs(uv.y));
                    float2 screen=GetNormalizedScreenSpaceUV(v.screen.xy);
                    float2 offset=(ripple+float2(0,.26))*w*float2(.009,.016);
                    float a=w*c.a;
                    return half4(SampleSceneColor(screen+offset)*a,a);
                }
                if(mode>5.5)
                {
                    float u=uv.x*4+seed+.061*_Seconds;
                    float shafts=.3+.48*noise(float2(u,seed))+.22*noise(float2(3.71*u,seed));
                    float edge=1-smoothstep(.22,1,abs(uv.x));
                    float falloff=smoothstep(-1,.43,uv.y)*(1-smoothstep(.7,1,uv.y));
                    float a=shafts*shafts*edge*falloff*c.a;
                    return half4(c.rgb*a,a*.34);
                }
                if(mode>4.5)
                {
                    // A curled midrib, two uneven blade halves and worn edges.
                    float x=uv.x+.15*sin(3*uv.y+seed);
                    float edge=(1-uv.y*uv.y)*(.79+.13*uv.y)-.11*frac(5*uv.y+abs(x)*.91);
                    clip(max(edge,.029*step(uv.y,-.55))-abs(x));
                    float vein=1-smoothstep(.014,.051,abs(x));
                    float ribs=1-smoothstep(.018,.096,abs(frac(4*uv.y-abs(x)*1.6)-.5));
                    c.rgb*=.57+.42*step(x,0)+.25*vein+.12*ribs+.18*uv.y;
                    return half4(c.rgb*c.a,c.a);
                }
                if(mode>3.5)
                {
                    // Lengthwise flow with slower, curling outer tongues.
                    float x=uv.x, y=uv.y;
                    float2 p=float2(x*8-_Seconds*12.4, y*2.53)+seed;
                    float swirl=plume(p+float2(0,_Seconds*1.94));
                    p+=float2(swirl*2.6,1.36*(swirl-.5));
                    float wisp=plume(p*float2(2.85,2.1));
                    float core=1-smoothstep(.08,.63,abs(y)+.25*x);
                    float heat=1-abs(y+.45*(swirl-.5))-.43*x+1.44*(swirl-.5)+.78*(wisp-.5);
                    heat=max(heat,core*(1.1-.53*x));
                    float opacity=smoothstep(-.035,.32,heat)*smoothstep(0,.009,x)*(1-smoothstep(.78,1,x));
                    opacity*=1-smoothstep(.68,1,abs(y));
                    float3 fire=lerp(float3(.48,.012,.001),float3(3.1,.22,.012),smoothstep(.04,.51,heat));
                    fire=lerp(fire,float3(6,2.7,.17),smoothstep(.46,.81,heat));
                    fire=lerp(fire,float3(9,7,2.33),smoothstep(.78,1.17,heat));
                    fire*=c.rgb;
                    float a=opacity*c.a;
                    return half4(fire*a,.87*a);
                }
                if(mode>2.5)
                {
                    float n=plume(uv*2.2+seed+float2(.32,-.62)*_Seconds);
                    c.a*=smoothstep(0,1,1-r)*smoothstep(.17,.76,n);
                    c.rgb*=.46+n;
                }
                else if(mode>1.5)
                {
                    float rad=saturate(1-r);
                    return half4(c.rgb*rad*rad*c.a,0);
                }
                else if(mode>.5)
                {
                    c.a*=saturate(1-r);
                }
                else
                {
                    clip(.88-abs(uv.x)-.63*abs(uv.y));
                    c.rgb*=.53+step(0,uv.x)*.63+.19*sin(uv.x*19+seed);
                }
                return half4(c.rgb*c.a,c.a);
            }
            ENDHLSL
        }
    }
}
