Shader "GameLab/Boss/Crucible"
{
    Properties
    {
        _Seconds("Seconds",Float)=0
        [NoScaleOffset] _BedFlame("Ground fire",2D)="black"{}
        [NoScaleOffset] _HighFlame("Updraft",2D)="black"{}
    }
    SubShader
    {
        Tags { "Queue"="Transparent+20" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma editor_sync_compilation
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            TEXTURE2D(_BedFlame); SAMPLER(sampler_BedFlame);
            TEXTURE2D(_HighFlame); SAMPLER(sampler_HighFlame);
            CBUFFER_START(UnityPerMaterial)
                float _Seconds;
                float4 _Canopy;
            CBUFFER_END
            struct In { float3 position:POSITION; float4 tint:COLOR; float4 data:TEXCOORD0; };
            struct V { float4 screen:SV_POSITION; float4 tint:COLOR; float4 data:TEXCOORD0; float3 world:TEXCOORD1; };
            V Vert(In a)
            {
                V v;
                v.screen=TransformWorldToHClip(a.position);
                v.world=a.position;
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
            // x follows each split in the ground. y is signed distance across the split.
            half4 Fissure(float2 uv, float k, half4 c)
            {
                float x=uv.x;
                if(c.b>.5)c.a*=smoothstep(0,.16,x)*(1-smoothstep(.68,1,x));
                float u=uv.y;
                float slow=noise(float2(1.7*x,k+.66));
                float fine=noise(float2(x*17.1,k+6.2));
                float edge=noise(float2(x*7.8,k+u*4.21));
                float q=u+.32*(slow-.5)+.094*(fine-.5);
                float d=abs(q)+.092*(edge-.48);
                float heat=c.r;
                float jag=smoothstep(.24,.77,noise(float2(x*3.1,k+.12)))+.13;
                float width=(.036+.115*jag)*c.g;
                float crack=1-smoothstep(.01+width*.35,width+.031,d);
                float crust=1-smoothstep(width+.042,width+.093+.18*fine,d);
                float g=plume(float2(x*1.62-_Seconds*.145,u*3.1+k));
                float lava=saturate(.27+.52*heat+.36*(g-.5)+.33*(edge-.48));
                float glow=(1-smoothstep(.0,.85,abs(u)))*(.19+.55*crust);
                float shadow=(1-smoothstep(.02,.94,abs(u)))*(.31+.36*edge);
                float spec=saturate(1-abs(d-width-.04)*43)*saturate(.31-.64*q)*edge;
                float3 coal=lerp(float3(.009,.004,.007),float3(.052,.013,.008),edge);
                float3 col=coal*crust+float3(.72,.098,.025)*spec;
                col+=float3(1.09,.093,.012)*glow*heat*heat;
                float3 core=lerp(float3(.44,.009,.002),float3(4.1,.34,.012),smoothstep(.19,.8,lava));
                core=lerp(core,float3(6.92,2.7,.32),smoothstep(.69,1.17,lava+.055*heat));
                col+=core*crack*saturate(heat*1.34)*(1-.87*smoothstep(.65,.79,g));
                return half4(col*c.a,saturate(max(shadow,crust*.93))*c.a);
            }

            // The two animations have a fixed footprint. Only the captured flame changes shape.
            half4 FireFrame(float2 p,float frame,half tall)
            {
                float2 cells=float2(8,8);
                float row=floor(frame/cells.x);
                float2 cell=float2(frame-cells.x*row,cells.y-1-row);
                float2 atlas=(cell+lerp(.013,.987,p))/cells;
                half4 s;
                if(tall>.5)
                    s=SAMPLE_TEXTURE2D(_HighFlame,sampler_HighFlame,atlas);
                else
                    s=SAMPLE_TEXTURE2D(_BedFlame,sampler_BedFlame,atlas);
                return half4(s.rgb*s.a,s.a);
            }
            half4 Furnace(float2 uv,float frame,half4 c)
            {
                float2 p=uv*.5+.5;
                float f=floor(frame);
                float next=f>=63 ? 0 : f+1;
                half4 s=lerp(FireFrame(p,f,c.b),FireFrame(p,next,c.b),frac(frame));
                // The edge of each tongue stays transparent even when several sources overlap.
                half density=s.a;
                half bright=smoothstep(.16,.85,density);
                half3 hot=s.rgb*half3(2.85,2.27,1.44);
                hot+=density*bright*half3(1.61,.73,.125);
                hot.g*=c.g;
                half a=c.a*smoothstep(.00,.058,p.y)*(1-smoothstep(.922,.995,p.y));
                return half4(hot*(a*c.r),density*a*.79);
            }

            half4 AshCloud(float2 uv,float k,half4 c)
            {
                float2 v=uv*float2(1.88,1.49)+k+float2(-.136,-.294)*_Seconds;
                float spin=plume(v+float2(.17,-.056)*_Seconds);
                float deep=plume(v*1.91+float2(-.91,1.46)*spin);
                float small=noise(v*9+spin*5.51);
                float d=1-dot(uv,uv);
                float a=smoothstep(.0,.39,d)*smoothstep(.12,.68,d*.57+spin*.59+deep*.66+small*.13-.56);
                float under=saturate(.47-uv.y*.67+(spin-.51)*1.1);
                float3 col=lerp(float3(.023,.022,.033),c.rgb,under*under);
                col+=float3(.129,.098,.079)*smoothstep(.46,.73,deep)*smoothstep(.2,.87,spin);
                return half4(col*a*c.a,a*c.a);
            }

            half4 Thread(float2 uv,float k,half4 c)
            {
                float u=uv.x;
                float d=abs(uv.y+(noise(float2(u*6.3-_Seconds*2.5,k))-.5)*.21);
                float taper=saturate(4*u*(1-u));
                float g=noise(float2(u*18-_Seconds*6.2,k+uv.y*6));
                float ebb=noise(float2(u*6.59-_Seconds*3.57,k+uv.y));
                float ray=1-smoothstep(.001,.096+.12*ebb,d/(.15+.85*taper));
                float fog=(1-smoothstep(.0,.86,d))*(.08+.39*ebb)*(.62+g*.68);
                float a=(ray*(.19+.94*g)+fog)*c.a*taper;
                return half4(c.rgb*a,0);
            }

            // The scale has a convex dome, a folded ridge and two thin layers of metal at the lip.
            half4 ScaleArmor(float2 uv,float k,half4 c)
            {
                float2 z=uv;
                float h=z.y*.5+.5;
                float x=abs(z.x);
                float rim=min(min((1-x)*.81,.96-z.y-.45*pow(x,2.7)),min(z.y+.93-1.09*pow(x,1.48),.79+.62*h-x));
                clip(rim);
                float bevel=1-smoothstep(.035,.108,rim);
                float pin=1-smoothstep(.007,.053,abs(rim-.137));
                float spine=1-smoothstep(.009,.061,x);
                float rows=noise(float2(z.x*41+45.4*k,z.y*5.2+k));
                float sweep=1-smoothstep(.025,.45,abs(.63*z.x+.41*z.y+c.g*3.95-2.05));
                float dome=saturate(1.04-1.35*x*x-.36*z.y*z.y);
                float light=saturate(.56-.52*z.x+.29*z.y+.52*(rows-.55));
                float3 coal=lerp(float3(.004,.008,.017),float3(.031,.077,.116),dome*light);
                float ribbons=.24*pow(saturate(.5+.5*cos(21*(z.y-1.07*x)+rows*.57)),6)*x;
                coal+=float3(.048,.21,.34)*ribbons;
                coal+=float3(.051,.27,.46)*sweep*(.47+.56*dome);
                float pearly=.18*spine+.44*bevel+.38*pin+.34*pow(dome,3);
                float3 col=coal+float3(.21,.62,.92)*pearly*light*(.58+1.87*sweep);
                float gold=bevel*light*saturate(.43+.51*z.y+.27*rows);
                col+=gold*float3(1.04,.61,.263);
                col+=float3(.26,1.62,2.94)*saturate(1-rim*28)*(.31+.62*light+.93*sweep);
                col+=float3(.64,1.24,2.13)*sweep*(.19+bevel*.64+pin*.59);
                return half4(col*c.a,c.a*.916);
            }

            half4 Ironwood(float2 uv,float k,half4 c)
            {
                float x=uv.x,y=uv.y;
                float twist=noise(float2(x*3.41+k,y*3.3))-.5;
                float u=x+.071*twist;
                float edge=1-abs(u);
                clip(edge);
                float knot=length(float2((u-.31*sin(k))*1.11,(y+.3*cos(k))*3.29));
                float curve=u+.105*twist+.039*sin(3.1*y+k)+.11*exp(-knot*2.6);
                float2 q=float2(curve*(5.63-2.4*c.g)+k*.7,y*3.6+frac(k)*31);
                float b=noise(q*float2(1,.41));
                float w=noise(q*float2(3.14,.81)+b*1.7);
                float groove=pow(1-abs(2*b-1),2);
                float grain=noise(q*float2(9.17,2.08)+w*2.13);
                float g=saturate(.21+.35*b+.27*w+.32*grain-.22*groove-.27*u-.18*abs(u));
                float3 col=lerp(float3(.022,.016,.014),float3(.242,.149,.083),g*g);
                col+=float3(.085,.078,.061)*smoothstep(.55,.77,grain)*g;
                float moss=smoothstep(.3,.85,y+.4*twist)*smoothstep(.38,.66,w);
                col=lerp(col,float3(.044,.113,.059)+grain*float3(.064,.118,.053),moss*.81);
                float pulse=1-smoothstep(.02,.47,abs(y-c.r));
                float vein=(1-smoothstep(.003,.075,abs(b-.43)))*smoothstep(.26,.65,w);
                float sap=(1-smoothstep(.007,.16,abs(u+.05+.13*twist)))*smoothstep(.38,.72,w);
                float lip=1-smoothstep(.02,.17,edge);
                float shine=lip*(.37+grain*.74)*(.36+.91*pulse)+(.39+1.81*pulse)*(vein+.51*sap);
                col+=float3(.113,.317,.966)*shine*(.51+.59*c.b);
                col+=float3(.051,.109,.217)*pulse*(.35+g);
                col*=.52+.48*smoothstep(-1,-.29,y);
                return half4(col*c.a,c.a);
            }

            half4 GlassShard(float2 uv,float k,half4 c, float2 screen)
            {
                float2 p=uv;
                float x=p.x,y=p.y;
                float corner=frac(k*.5187);
                float arm=frac(k*.373);
                float rim=min(min(.74+.18*arm-x,.88-.33*corner+x),min(.93-y-(.22+.71*corner)*x,.69+.22*arm+y+.43*x));
                rim=min(rim,min(.41+.28*arm+y-(.72+.63*arm)*x,.39+.31*corner-y+(.57+.63*arm)*x));
                rim=min(rim,.82-.21*arm-.84*y+x*(.22-corner));
                clip(rim);
                float side=step(.2,x-y*.64);
                float top=step(.29,y+x*.63);
                float3 sky=lerp(float3(.031,.018,.071),float3(.153,.054,.296),side);
                float wave=.5+.5*sin(3.61*k+_Seconds*4.31);
                float brightness=1-smoothstep(.0,.43,abs(.65*x+.76*y+wave*3.6-1.66));
                sky+=top*float3(.19,.043,.27)+brightness*float3(.37,.18,.51);
                float angled=abs(dot(p,float2(.51+.63*corner,.57))+.08-.42*arm);
                sky+=step(.39,angled)*float3(.049,.092,.267);
                sky+=float3(.296,.612,1.33)*(1-smoothstep(.01,.051,abs(angled-.39)))*(.35+.65*wave);
                sky*=.64+.36*smoothstep(-.78,.31,y+corner*.47);
                [branch] if(c.b>.5)
                {
                    float2 warp=float2(.008*x+.016*(side-.5),.016*y+.036*(top-.5));
                    float2 at=saturate(screen+warp);
                    sky+=SampleSceneColor(at)*float3(.45,.27,.48);
                }
                float bevel=1-smoothstep(.023,.109,rim);
                float glint=pow(brightness,6);
                float edge=(1-smoothstep(.01,.08,abs(x-.64*y-.2)))*.22;
                float3 col=sky+float3(.48,.25,.91)*(bevel+edge)*(.43+1.21*wave+brightness);
                col+=float3(1.45,.87,1.54)*(brightness*bevel+glint*.24+c.r*.77);
                return half4(col*c.a,c.a*.87);
            }

            half4 CooledGround(float2 uv,float k,half4 c)
            {
                float r=dot(uv,uv);
                float g=plume(uv*4.23+k);
                float h=noise(uv*19.76+g*6.5);
                float rough=noise(uv*42.37+h*.91);
                float radial=r+.93*(g-.51)+.19*(h-.56)+.089*(rough-.46);
                float edge=1-smoothstep(.445,.83,radial);
                float vein=1-smoothstep(.03,.072,abs(g+.095*h-.472));
                float grain=saturate(.13+.71*rough+.68*(h-.55));
                float3 charred=float3(.016,.009,.011)*(.31+1.66*grain);
                float3 heat=float3(.76,.092,.006)*pow(saturate(.67*vein+.63*grain),5)*c.r;
                float a=edge*c.a*(1-smoothstep(.77,1,r));
                return half4((charred+heat)*a,a);
            }
            half4 CoalHeart(float2 uv,float k,half4 c)
            {
                float2 p=uv;
                float d=length(p);
                clip(1-d);
                float2 q=p*float2(2.33,2.27);
                float2 m=float2(-p.y,p.x);
                float r=plume(q+m*1.28+float2(0,-1.51)*_Seconds);
                float g=plume(q*2.11+m*(2.35+1.82*sin(1.86*d+_Seconds*3.52))+r*2.28+float2(-.5,-2.49)*_Seconds);
                float dist=d+.49*(r-.45)+.29*(g-.47);
                float a=(1-smoothstep(.48,.91,dist))*(1-smoothstep(.75,1,d))*c.a;
                float flame=saturate(.84-dist*.94+(g-.5)*1.43+(r-.52)*.43);
                float3 col=lerp(float3(.43,.015,.002),float3(3.71,.21,.008),smoothstep(.0,.58,flame));
                col=lerp(col,float3(7.3,2.36,.159),smoothstep(.39,.88,flame));
                col+=float3(3.57,2.79,1.68)*smoothstep(.79,1.18,flame+.14*r);
                return half4(col*c.rgb*a,a*.87);
            }
            half4 Fracture(float2 uv,float k,half4 c)
            {
                float x=uv.x,y=uv.y;
                float rim=min(min(.81-abs(x+.16*y),.86-abs(y)),min(.79+.63*x-.71*y,.72-.67*x+y));
                clip(rim);
                float top=step(.31,y+.47*x), side=step(.08,x-.36*y);
                float grit=noise(uv*10.73+k);
                float g=.49+.96*top+.38*side+.64*(grit-.41);
                float cut=1-smoothstep(.01,.082,rim);
                float3 col=c.rgb*(g+cut*.56);
                col+=float3(.78,.27,.052)*cut*top*grit;
                return half4(col*c.a,c.a);
            }

            #include "Portents.hlsl"

            // x follows the span. y measures distance from a moving pressure front.
            // Advect vapour along the curl and leave gaps at the ends of the shear.
            half4 Shear(float2 uv, float seed, half4 tint, float2 pixel)
            {
                float clock = _Seconds * 2.7;
                float2 film = float2(uv.x * 4.6 + seed, uv.y * 1.4 + clock);
                float billow = noise(film + sin(film.yx * 1.8) * .18);
                float n = plume(film*1.72 + float2(.39*clock, billow*.71));
                float d = uv.y + (billow-.5)*.23 + (n-.5)*.18;
                float fibres = noise(float2(film.x*2.6, d*19.0 - clock*1.37 + 1.81*n));
                float roll = plume(float2(film.x*2.1 + .44*n, d*6.8 + 1.3*clock));
                float rim = exp2(-abs(d) * 15) * (.14 + 1.12*smoothstep(.24,.69,n));
                float wake = smoothstep(-.89,-.28,d) * (1-smoothstep(-.24,.27,d));
                float vapour = wake * smoothstep(.23,.8,roll+.42*(fibres-.46));
                float thread = exp2(-abs(d+.22+.27*billow-.13*roll) * 44) * smoothstep(.34,.71,fibres);
                float lift = tint.a * (1-smoothstep(.45,1,abs(uv.x))) * (1-smoothstep(.76,1,abs(uv.y)));
                float3 light = tint.rgb * (.66*rim + .31*thread + .49*vapour + .03*wake);
                float density = saturate(lift*(.21*rim + .36*vapour));
                float3 mist = light*lift;
                [branch] if (seed >= 0 && _CameraOpaqueTexture_TexelSize.z > 2)
                {
                    float2 screen = GetNormalizedScreenSpaceUV(pixel);
                    float2 deflect = float2(.006*(n-.52), .008*(billow-.48)+.002) * (rim + wake);
                    float bend = saturate(.69 * lift * wake);
                    mist += SampleSceneColor(saturate(screen+deflect))*bend*(1-density);
                    density += bend*(1-density);
                }
                return half4(mist, density);
            }

            half4 HeatShimmer(float2 uv, float seed, half4 tint, float4 pixel)
            {
                if (_CameraOpaqueTexture_TexelSize.z <= 2) return 0;
                float h = uv.x, x = uv.y;
                float time = _Seconds * (1.16 + .34 * frac(seed * .93));
                // Two rising currents share a slowly meandering centre.
                float2 p = float2(x * 3.4, h * 5.4 - time) + seed;
                float roll = noise(p * float2(.54,.67) + float2(.09*time,0)) - .5;
                p.x += 1.55 * roll;
                float2 flow = float2(noise(p),noise(p + 17.2)) - .5;
                float2 fine = p * float2(2.34,2.07) + 1.7 * flow + float2(.14, -.64) * time;
                flow += .52 * (float2(noise(fine),noise(fine + 9.4)) - .5);
                float edge = abs(x + .37*roll + .13*flow.y);
                float mask = smoothstep(.01,lerp(.28,.16,tint.r),h) * (1-smoothstep(.53,.99,h));
                mask *= (1-smoothstep(.23,1,edge)) * (1-smoothstep(.83,1,abs(x)));
                float density = saturate(tint.a * mask * (1.04 + .45*roll));
                float2 screen = GetNormalizedScreenSpaceUV(pixel.xy);
                float2 shift = flow * float2(12,7) * (1 + .45*tint.r) * _ScaledScreenParams.y / (1080 * _ScaledScreenParams.xy);
                float2 at = saturate(screen + shift * (.48 + .52*density));
                // Avoid pulling a foreground silhouette into the air behind it.
                if (_CameraDepthTexture_TexelSize.z > 2)
                {
                    float z = LinearEyeDepth(SampleSceneDepth(at),_ZBufferParams);
                    density *= smoothstep(-.02,.18,z - LinearEyeDepth(pixel.z,_ZBufferParams));
                }
                // Preserve the stone detail when URP provides a half-resolution colour copy.
                half3 stone = SampleSceneColor(at);
                if (_CameraOpaqueTexture_TexelSize.z < .8*_ScaledScreenParams.x)
                {
                    float2 dx = float2(_CameraOpaqueTexture_TexelSize.x,0);
                    float2 dy = float2(0,_CameraOpaqueTexture_TexelSize.y);
                    half3 side = SampleSceneColor(at-dx) + SampleSceneColor(at+dx)
                               + SampleSceneColor(at-dy) + SampleSceneColor(at+dy);
                    stone += clamp(.46*(stone - .25*side), -.28*stone, .28*stone);
                }
                half a = .87 * density * lerp(.57, 1, smoothstep(.02,.24,length(flow)));
                return half4(stone*a, a);
            }


            half4 Frag(V v):SV_Target
            {
                float2 uv=v.data.xy;
                float mode=v.data.z;
                float seed=v.data.w;
                half4 c=v.tint;
                float r=dot(uv,uv);
                [branch] if(mode>31.5) return HeatShimmer(uv,seed,c,v.screen);
                [branch] if(mode>30.5) return Shear(uv,seed,c,v.screen.xy);
                [branch] if(mode>29.5) return RimeSheet(uv,seed,c);
                [branch] if(mode>28.5) return EclipseFlow(uv,seed,c);
                [branch] if(mode>27.5) return MirrorSheen(uv,seed,c,v.screen.xy);
                [branch] if(mode>26.5) return Loam(uv,seed,c,v.world,v.screen.xy);
                [branch] if(mode>25.5) return Slipstream(uv,seed,c);
                [branch] if(mode>24.5) return ForestVeil(v.world,v.screen.xy,seed);
                [branch] if(mode>23.5) return Sigil(uv,seed,c);
                [branch] if(mode>22.5) return AfterRing(uv,seed,c);
                [branch] if(mode>21.5) return Corona(uv,seed,c);
                [branch] if(mode>20.5) return Fracture(uv,seed,c);
                [branch] if(mode>19.5) return CoalHeart(uv,seed,c);
                [branch] if(mode>18.5) return CooledGround(uv,seed,c);
                [branch] if(mode>17.5) return GlassShard(uv,seed,c,GetNormalizedScreenSpaceUV(v.screen.xy));
                [branch] if(mode>16.5) return Ironwood(uv,seed,c);
                [branch] if(mode>15.5) return ScaleArmor(uv,seed,c);
                [branch] if(mode>14.5) return Thread(uv,seed,c);
                [branch] if(mode>13.5) return AshCloud(uv,seed,c);
                [branch] if(mode>12.5) return Furnace(uv,seed,c);
                [branch] if(mode>11.5) return Fissure(uv,seed,c);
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
                    return half4((bark+sap+float3(.04,.24,.3)*(1-edge)*saturate(-uv.x))*c.a,c.a);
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
                    float lobes=noise(float2(7*x+seed,9*uv.y));
                    float flank=smoothstep(-.7,.17,-x+.17*sin(uv.y*3+seed));
                    c.rgb*=.38+.37*flank+.38*vein+.19*ribs+.27*uv.y+.39*lobes;
                    c.rgb+=float3(.036,.061,.022)*(1-smoothstep(.01,.14,abs(edge-abs(x))))*flank;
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
