Shader "Hidden/GameLab/Boss/Heartwood"
{
    Properties
    {
        [NoScaleOffset] _Bark("Bark", 2D) = "gray" {}
        [NoScaleOffset][Normal] _BarkNormal("Bark relief", 2D) = "bump" {}
        [NoScaleOffset] _Cliff("Cliff", 2D) = "gray" {}
        [NoScaleOffset][Normal] _CliffNormal("Cliff relief", 2D) = "bump" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+12" }
        Pass
        {
            Cull Off ZWrite On
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_Bark); SAMPLER(sampler_Bark);
            TEXTURE2D(_BarkNormal); SAMPLER(sampler_BarkNormal);
            TEXTURE2D(_Cliff); SAMPLER(sampler_Cliff);
            TEXTURE2D(_CliffNormal); SAMPLER(sampler_CliffNormal);
            CBUFFER_START(UnityPerMaterial)
            float4 _SapLight;
            float _Season;
            CBUFFER_END
            struct A { float3 pos:POSITION; float3 n:NORMAL; float4 uv:TEXCOORD0; float4 tint:COLOR; };
            struct V { float4 pos:SV_POSITION; float3 p:TEXCOORD0; float3 n:TEXCOORD1; float4 uv:TEXCOORD2; float4 tint:COLOR; };
            V Vert(A a)
            {
                V o;
                o.pos=TransformWorldToHClip(a.pos);
                o.p=a.pos; o.n=a.n; o.uv=a.uv; o.tint=a.tint;
                return o;
            }
            float hash(float2 uv)
            {
                float3 q=frac(uv.xyx*float3(.1031,.11369,.13787));
                q+=dot(q,q.yzx+19.19);
                return frac((q.x+q.y)*q.z);
            }
            float noise(float2 p)
            {
                float2 k=floor(p),f=frac(p);
                f=f*f*(3-2*f);
                return lerp(lerp(hash(k),hash(k+float2(1,0)),f.x),lerp(hash(k+float2(0,1)),hash(k+1),f.x),f.y);
            }
            float3 relief(float3 n, float3 dp1, float3 dp2, float2 dt1, float2 dt2, float3 normalTS)
            {
                float3 a=cross(dp2,n), b=cross(n,dp1);
                float3 t=a*dt1.x+b*dt2.x, v=a*dt1.y+b*dt2.y;
                float scale=rsqrt(max(1.e-14,max(dot(t,t),dot(v,v))));
                return SafeNormalize(n*max(.45, normalTS.z)+(t*normalTS.x+v*normalTS.y)*scale);
            }
            half4 Frag(V i):SV_Target
            {
                float3 eye=GetWorldSpaceNormalizeViewDir(i.p);
                float3 n=SafeNormalize(i.n);
                float2 uv=i.uv.xy;
                float3 dx=ddx(i.p),dy=ddy(i.p);
                float2 tx=ddx(uv),ty=ddy(uv);
                float3 bark=SAMPLE_TEXTURE2D(_Bark,sampler_Bark,uv).rgb;
                float3 grooves=UnpackNormal(SAMPLE_TEXTURE2D(_BarkNormal,sampler_BarkNormal,uv));
                float3 base=i.tint.rgb;
                float heat=i.tint.a,seed=i.uv.w;
                float fire=0,gloss=.32;
                float3 honey=float3(1,.41,.029);
                int kind=(int)round(i.uv.z);
                if(kind==0)
                {
                    // Moist bark, a broken seam along the fibres and small islands of lichen.
                    float2 grainUV=uv*float2(1.38,1.76);
                    float2 q=grainUV*float2(9.5,3.9)+seed;
                    float g=noise(q+noise(q*.43));
                    float vein=noise(q*float2(2.31,1.76)+g);
                    float fine=noise(q*float2(8.2,5.5));
                    float3 normal=relief(n,dx,dy,tx,ty,grooves);
                    float moss=smoothstep(.51,.80,g*.48+fine*.25+.33*saturate(n.y+.05)+.18*vein);
                    float split=abs(frac(uv.x*3.5+g*.55+.237*vein+seed+.095*fine)-.5);
                    float fissure=(1-smoothstep(.018,.105,split))*smoothstep(.28,.67,vein+.27*fine+.18*sin(uv.y*8-_Season*5));
                    float under=smoothstep(.68,.94,g*.58+vein*.36+.17*fine);
                    float fibre=noise(float2(uv.x*22+g*2.48,uv.y*3.87+.51*vein)+seed);
                    float litRidge=smoothstep(.54,.73,fibre)*smoothstep(.38,.86,vein+.148*under);
                    fire=heat*(fissure*(1.67+2.18*vein)+under*1.14+.034+litRidge*.397)*(1-.74*moss);
                    base*=clamp(dot(bark,float3(2.3,2.51,2.05)),.29,1.86)*(.57+vein*.56+fine*.38);
                    base+=bark*.174;
                    base*=1-.43*fissure;
                    base=lerp(base,float3(.157,.177,.052)*(.31+fine*1.57),moss*.65);
                    float pits=noise(uv*float2(75,60)+g);
                    float striation=abs(sin(q.x*4.14+g*3.37+fine+pits));
                    base*=(.63+striation*.46+.22*pits)*(.77+.44*fibre);
                    float vein2=noise(uv*float2(3.41,1.27)+seed);
                    honey=lerp(float3(.13,.927,.34),honey,smoothstep(.38,.62,vein2));
                    base=base*float3(.936,.893,.831);
                    gloss=.073;
                    n=SafeNormalize(lerp(n,normal,.72));
                }
                else if(kind==4 || kind==5)
                {
                    float3 rock=SAMPLE_TEXTURE2D(_Cliff,sampler_Cliff,uv).rgb;
                    float3 pebbles=UnpackNormal(SAMPLE_TEXTURE2D(_CliffNormal,sampler_CliffNormal,uv));
                    float a=noise(uv*7.346+seed*.77);
                    float g=noise(uv*27.36+seed+a);
                    float grain=noise(uv*112.4+g);
                    float clods=saturate(dot(rock,float3(1.61,2.03,.73))+.51*g-.15);
                    n=SafeNormalize(lerp(n,relief(n,dx,dy,tx,ty,pebbles),.864));
                    if(kind==4)
                    {
                        float moss=smoothstep(.41,.79,.53*a+.53*g+.26*grain);
                        base=lerp((.31+clods*1.67)*rock*.53,base*(.167+clods+1.04*grain),moss);
                        base*=.28+.67*g+.39*a;
                        fire=heat*.11;
                    }
                    else
                    {
                        float layer=frac(uv.y*5.37+1.14*a+.312*g+.097*grain);
                        float gap=(1-smoothstep(.018,.12,abs(layer-.32)))*smoothstep(.28,.62,a*g+grain*.35);
                        base*=.36+.53*grain+.85*clods;
                        base+=rock*(.144+.29*g);
                        base*=.65+.29*layer;
                        fire=heat*(.029+gap*1.26)*(.17+.73*g+.19*a);
                    }
                    gloss=.086;
                }
                else if(kind==1)
                {
                    float3 rock=SAMPLE_TEXTURE2D(_Cliff,sampler_Cliff,uv).rgb;
                    float3 fracture=UnpackNormal(SAMPLE_TEXTURE2D(_CliffNormal,sampler_CliffNormal,uv));
                    float grain=noise(uv*20+.74*noise(uv*9));
                    float moss=smoothstep(.18,.8,n.y)*smoothstep(.19,.72,.42*grain+.56*noise(uv*4.9)+.14*grooves.x);
                    n=relief(n,dx,dy,tx,ty,fracture);
                    float luma=dot(rock,float3(.3,.55,.15))+.018;
                    base=lerp(base*clamp(luma*6,.18,1.93),float3(.107,.107,.031)*(.35+1.68*grain),moss);
                    fire=heat*pow(saturate(.58-grain+.16*n.y),2)*3.4;
                    gloss=.108;
                }
                else if(kind==2)
                {
                    // Cross grain. Radial checks interrupt uneven growth rings on the cut.
                    float2 p=uv+float2(-.135,.112);
                    float grain=noise(uv*6.13),grain2=noise(uv*17.3+grain);
                    float dust=noise(uv*83+grain2);
                    float d=length(p)+grain*.069+grain2*.034+dust*.009;
                    float angle=atan2(p.y,p.x);
                    float phase=d*16+sin(d*17+grain2)*.17+sin(3*angle)*.29;
                    float ring=abs(frac(phase)-.5);
                    float stria=1-smoothstep(.027,.149,ring);
                    float mineral=smoothstep(.23,.78,noise(uv*3.74+.29*grain));
                    float signal=exp2(-5.68*abs(frac(_Season*.91)*1.75-.31-d));
                    float sap=stria*(.19+.82*signal)*(.13+.87*mineral);
                    float heart=pow(saturate(1-d),3.7)*2.34;
                    base*=.38+.45*grain+dust*.46+dot(bark,float3(.5,.48,.33));
                    base*=(.74-.54*stria)*(.64+.61*mineral);
                    fire=heat*(.075+.76*heart+sap*.83+.15*grain2)*(1-smoothstep(.76,1.13,d));
                    n=relief(n,dx,dy,tx,ty,grooves*.65);
                    gloss=.19;
                }
                else if(kind==3)
                {
                    // Vary the lobes, ribs and translucent tips in leaf space.
                    float v=uv.y;
                    float side=abs(uv.x);
                    float stem=1-smoothstep(.016,.09,side);
                    float blade=sin(v*3.14159);
                    float ridge=frac(v*(4.7+seed*2.1)-.63*side+.14*side*side+seed*2.71);
                    float notch=1-abs(2*ridge-1);
                    float tooth=(1-smoothstep(.01,.34,notch))*.112*blade;
                    clip(.998-side-tooth);
                    float leafEdge=smoothstep(.76,.98,side+tooth);
                    float rib=1-smoothstep(.012,.177,notch);
                    float pollen=noise(uv*float2(9.7,25)+seed*33.2);
                    float speck=smoothstep(.66,.85,pollen);
                    float exposure=saturate(n.y*.67+.33);
                    float3 sap=lerp(float3(.35,.63,.099),float3(.85,.42,.059),seed);
                    base*=.51+.32*v+.39*exposure+(.17+.5*speck)*pollen;
                    base+=sap*(.28*stem+.142*rib+.382*leafEdge+.152*v*v);
                    base*=1-.175*(1-blade);
                    fire=heat*(.131+.52*leafEdge+.11*stem);
                    gloss=.092;
                }
                else
                {
                    fire=heat;
                    gloss=1;
                    honey=float3(1,.42,.037);
                }
                n=dot(n,eye)<0 ? -n : n;
                float3 delta=_SapLight.xyz-i.p;
                float3 sun=normalize(float3(.31,.84,-.42));
                float3 back=SafeNormalize(-eye+float3(-.42,.87,-.32));
                float rim=pow(1-saturate(dot(n,eye)),3.2);
                float edge=saturate(.17+dot(n,back));
                float lamp=_SapLight.w/(.83+dot(delta,delta)*.58);
                float bounce=saturate(dot(n,SafeNormalize(delta))*.73+.39);
                float3 light=float3(.284,.341,.39)+saturate(dot(n,sun)) *float3(.93,.95,.82)
                    +float3(.183,.393,.475)*edge+lamp*float3(1,.524,.116)*bounce;
                float sheen=pow(saturate(dot(n,SafeNormalize(sun+eye))),19);
                float spec=pow(saturate(dot(n,SafeNormalize(SafeNormalize(delta)+eye))),26);
                float3 colour=base*light+gloss*(sheen*float3(.35,.5,.57)+honey*spec*lamp*.52);
                colour+=rim*(float3(.152,.328,.271)*edge+lamp*bounce*honey*.25);
                if(kind==0) colour+=float3(.061,.173,.133)*rim+.093*edge*base;
                if(kind==3)
                {
                    float through=saturate(dot(-n,SafeNormalize(delta)));
                    float lightEdge=.16+.59*through+.21*rim;
                    colour+=base*float3(1.29,1.19,.36)*lightEdge*min(lamp,2.31);
                }
                colour+=fire*(honey+float3(.34,.246,.082)*saturate((fire-2.6)*.24));
                return half4(min(colour,18.0),1);
            }
            ENDHLSL
        }
    }
}
