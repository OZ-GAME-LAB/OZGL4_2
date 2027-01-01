Shader "GameLab/Boss/EclipseSky"
{
    Properties
    {
        [NoScaleOffset] _Vapour("Cloud",2D)="white"{}
        [NoScaleOffset] _Plasma("Filaments",2D)="gray"{}
        [NoScaleOffset] _Noise("Turbulence",2D)="gray"{}
    }
    SubShader
    {
        Tags { "Queue"="Transparent+68" "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            Cull Off
            ZWrite Off
            HLSLPROGRAM
            #pragma editor_sync_compilation
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            TEXTURE2D(_Vapour); SAMPLER(sampler_Vapour);
            TEXTURE2D(_Plasma); SAMPLER(sampler_Plasma);
            TEXTURE2D(_Noise); SAMPLER(sampler_Noise);
            CBUFFER_START(UnityPerMaterial)
                float4 _Clock, _Throat, _Target, _Tip, _Plume, _Strike, _Ground;
                float _Blocked;
            CBUFFER_END
            struct A {float3 position:POSITION; float4 tint:COLOR; float4 uv:TEXCOORD0;};
            struct V {float4 pos:SV_POSITION; float4 color:TEXCOORD5; float4 uv:TEXCOORD0; float4 centers:TEXCOORD1; float height:TEXCOORD2;
                float3 world:TEXCOORD3; float3 radial:TEXCOORD4;};
            float2 project(float3 p)
            {
                float4 c=ComputeScreenPos(TransformWorldToHClip(p));
                return c.xy / max(.01,c.w);
            }
            V Vert(A v)
            {
                V o;
                o.color=v.tint;
                o.uv=v.uv;
                o.centers=0;
                o.height=v.position.y-_Target.y;
                o.world=v.position;
                o.radial=v.uv.xyw;
                o.pos=TransformWorldToHClip(v.position);
                if(v.uv.z<.5)
                {
                    o.pos=float4((v.uv.xy*2-1)*float2(1,_ProjectionParams.x),UNITY_NEAR_CLIP_VALUE,1);
                    o.centers=float4(project(_Throat.xyz),project(_Target.xyz));
                }
                return o;
            }
            float ns(float2 p) {return SAMPLE_TEXTURE2D(_Noise,sampler_Noise,p).r;}
            float fiber(float2 p) {return sqrt(max(0,SAMPLE_TEXTURE2D(_Plasma,sampler_Plasma,p).r));}
            float hash(float2 p) {float3 s=frac(p.xyx*float3(.1031,.1099,.13787));s+=dot(s,s.yzx+31.32);return frac((s.x+s.z)*s.y);}
            float noise(float2 p)
            {
                float2 i=floor(p), u=frac(p);
                u*=u*(3-2*u);
                return lerp(lerp(hash(i),hash(i+float2(1,0)),u.x),lerp(hash(i+float2(0,1)),hash(i+1),u.x),u.y);
            }
            float fbm(float2 p)
            {
                float2x2 m=float2x2(1.66,1.32,-1.32,1.66);
                float n=noise(p)*.56;
                p=mul(m,p)+21.73;n+=noise(p)*.25;
                p=mul(m,p)+31.37;n+=noise(p)*.125;
                p=mul(m,p);return n+noise(p)*.065;
            }
            float4 sky(V i)
            {
                float2 uv=i.uv.xy;
                float2 aspect=float2(_ScreenParams.x/_ScreenParams.y,1);
                float2 a=(uv-i.centers.xy)*aspect, b=(uv-i.centers.zw)*aspect;
                float pulse=_Clock.w;
                float t=_Clock.x;
                float2 p=uv*float2(6,5)+float2(t*.33,t*.11);
                float n=fbm(p+1.13*noise(p*1.5));
                float2 back=(a-float2(.135,.105))*float2(.79,1);
                float shape=exp(-11*dot(back,back));
                float gap=max(shape,.73*exp(-23*dot(b,b)));
                float shadow=.816-.74*gap+.113*n;
                float top=smoothstep(.33,.96,uv.y+.28*(n-.5));
                float edge=pow(saturate(length((uv-.5)*float2(1.8,1.34))),3);
                float3 fog=lerp(float3(.005,.003,.023),float3(.071,.05,.185),n*n);
                fog+=top*float3(.077,.13,.33)*n*n*(.91+3.4*pulse);
                fog+=shape*float3(.037,.074,.165)*n;
                fog+=float3(.24,.28,.56)*pulse*(.11+gap*n);
                fog*=1-.82*edge;
                float alpha=saturate(shadow+.17*top+.11*edge)*i.color.a;
                // Pull exposure down only while the bright corona pinches shut.
                fog*=1-.78*i.uv.w;
                alpha=lerp(alpha,.88,i.uv.w*.61);
                return float4(fog*alpha,alpha);
            }
            // Ray length from the rasterized entry surface to the first opaque scene surface.
            float clearance(V i)
            {
                if (_CameraDepthTexture_TexelSize.z < 3) return 80;
                float z = SampleSceneDepth(GetNormalizedScreenSpaceUV(i.pos.xy));
                float nearZ = LinearEyeDepth(i.pos.z,_ZBufferParams);
                float scale = length(i.world-_WorldSpaceCameraPos)/max(nearZ,.01);
                return max(0, (LinearEyeDepth(z,_ZBufferParams) - nearZ) * scale);
            }
            float4 beamVolume(V i)
            {
                float3 ray = normalize(i.world - _WorldSpaceCameraPos);
                if (dot(ray,i.radial) >= 0) return 0;
                float3 dir = _Tip.xyz - _Throat.xyz;
                float extent = max(.001,length(dir));
                float3 axis = dir / extent;
                float3 ortho = normalize(cross(axis,float3(0,1,0)) + float3(.00001,0,0));
                float3 lift = cross(ortho,axis);
                float3 origin = i.world - _Throat.xyz;
                float slope = dot(ray,axis), bias = dot(origin,axis);
                float3 across = ray - slope * axis;
                float coeff = max(.001,dot(across,across));
                float closest = -dot(origin,across)/coeff;
                float3 off = origin - bias * axis + closest * across;
                float d2 = dot(off,off);
                float halfPath = sqrt(max(0,(_Tip.w*_Tip.w-d2)/coeff));
                float inv = rcp(abs(slope)>.0001 ? slope : .0001);
                float2 cut = (float2(0,extent)-bias)*inv;
                float entry = max(0,max(closest-halfPath,min(cut.x,cut.y)));
                float exitAt = min(clearance(i),min(closest+halfPath,max(cut.x,cut.y)));
                if(exitAt <= entry) return 0;
                float t = _Clock.x;
                float x = saturate((bias + slope*closest)/extent);
                float q = fiber(float2(2.66*x-t*2.7, .33*t));
                float last = smoothstep(-.09,.049,_Clock.z)*(1-smoothstep(.125,.26,_Clock.z));
                float strength = min(1.38,i.color.a);
                float r = (.217+.947*smoothstep(0,.19,x))*(1-.37*x);
                r *= 1+.111*sin(19*x-t*23)+.24*(q-.23);
                r *= (.43+.54*strength)*(1+.39*last);
                float d = sqrt(d2)/max(.029,r);
                float len = max(.001,exitAt-entry);
                float2 tangent = float2(dot(off,ortho),dot(off,lift));
                float2 acrossUV = float2(dot(across,ortho),dot(across,lift));
                float3 blue = float3(.018,.249,1.72);
                float3 violet = float3(.64,.057,1.23);
                float3 tint = lerp(blue,violet,smoothstep(.12,.83,x));
                float hot = smoothstep(.69,1,x+.16*(q-.21))*(1-_Blocked);
                tint = lerp(tint,float3(1.62,.208,.039),hot);
                float3 heart = lerp(float3(1.41,1.89,2.34),float3(3.41,1.69,.38),hot);
                // Integrate the swirling optically thin mantle along the clipped sightline.
                float3 volume = 0;
                float phase = t*2.74;
                float startAt = max(entry,closest-2.26*r);
                float span = max(0,min(exitAt,closest+2.26*r)-startAt);
                [unroll] for(int n=0;n<7;n++)
                {
                    float z = startAt + span*((n+.5)/7);
                    float u = saturate((bias+slope*z)/extent);
                    float2 p = (tangent + acrossUV*(z-closest))/max(.067,r);
                    float a = u*8.41-t*7.75;
                    float2 rot = float2(cos(a),sin(a));
                    float2 helix = float2(dot(p,rot),dot(p,rot.yx*float2(-1,1)));
                    float2 sampleAt = float2(u*2.36-phase+.17*helix.x, .29*helix.y+.17*t);
                    float f = fiber(sampleAt);
                    float g = ns(sampleAt.yx*1.34+.13*helix+.24*f);
                    float density = length(p)+.54*(.58-f-g*.44);
                    float vapor = smoothstep(1.81,.27,density)*(.053+.76*f*f+.27*g);
                    float edge = exp(-abs(density-.91)*9.7);
                    float filament = exp(-abs(helix.y+.33*(f-.34))*17)*exp(-abs(helix.x-.77)*3.71);
                    volume += tint*(vapor+edge*(.067+.91*f)) + heart*filament*(.53+f*1.26);
                }
                volume *= span / max(.11,r) * .37;
                // A narrower incandescent channel is integrated analytically to avoid banding.
                float visibility = saturate(min((closest-entry),(exitAt-closest))/max(.033,.51*r)+.5);
                float core = exp(-5.78*d*d);
                float spine = exp(-32*d*d);
                float3 c = volume + tint*exp(-d*1.16)*(.39+.83*q)*min(1,len*.66);
                c += visibility * (heart*((.57+.83*q)*core+1.58*spine) + float3(1,1,1.26)*spine);
                float ends = smoothstep(0,.048,x)*smoothstep(1,.95,x);
                float w = ends * strength * smoothstep(_Tip.w,_Tip.w*.66,sqrt(d2));
                return float4(c*w,saturate((.74*core+.26*spine)*visibility*w));
            }

            // Value noise evaluated in the rotating, translating volume, not in screen UVs.
            float n3(float3 p)
            {
                float3 k=floor(p), w=frac(p);
                w=w*w*(3-2*w);
                float2 uv=p.xy+float2(29,67)*k.z;
                return lerp(noise(uv),noise(uv+float2(29,67)),w.z);
            }
            float4 aerosol(V i, bool ash)
            {
                float3 dir = normalize(i.world - _WorldSpaceCameraPos);
                float scale = i.color.r, seed = i.color.b, t = _Clock.x;
                float3 localDir = dir * float3(1,rcp(max(.12,i.color.g)),1);
                float a0 = dot(localDir,localDir);
                float b0 = dot(localDir,i.radial);
                float c0 = dot(i.radial,i.radial)-1;
                float disc = b0*b0 - a0*c0;
                if (b0 >= 0 || disc <= .00001) return 0;
                float reach = sqrt(disc);
                float startAt = max(0,(-b0-reach)/a0);
                float distanceInFog = min((-b0+reach)/a0,clearance(i)/scale) - startAt;
                if (distanceInFog <= .001) return 0;
                float3 lightDir = normalize(float3(-.28,-.72,-.64));
                float3 drift = float3(.27,-.21,.13)*t + seed;
                float3 arc = _Ground.xyz-_Strike.xyz;
                float invLen = rcp(max(.001,dot(arc,arc)));
                float attenuation = 1;
                float3 total = 0;
                float veil = 1 - .83*smoothstep(2.17,2.36,t)*smoothstep(2.56,2.458,t);
                float flash = _Clock.w;
                float3 hot = lerp(float3(2.67,.43,.067),float3(.17,.61,1.94),_Blocked);
                float wave = exp(-max(0,_Clock.z)*3.62)*step(0,_Clock.z);
                float active = 1-smoothstep(.07,.81,_Clock.z);
                // Seven interior samples are bounded by the ellipsoid exit and opaque scene depth.
                [unroll] for(int s=0;s<7;s++)
                {
                    float dist = startAt + distanceInFog * ((s+.5)/7);
                    float3 p = i.radial + localDir * dist;
                    float3 world = i.world + dir * (dist * scale);
                    float3 q = p * (ash ? 2.51 : 3.33) + drift;
                    q.x += .61*p.y*sin(seed+t*1.07);
                    float large = n3(q);
                    float small = n3(q.zxy*2.34+large*1.21+drift*.27);
                    float2 uv = float2(q.x+.44*q.z,q.y-.63*q.z);
                    float2 face = float2(.33*p.x+.17*p.z,.39*p.y-.13*p.z) + .5 + .054*(small-.49);
                    float4 tuft = SAMPLE_TEXTURE2D_LOD(_Vapour,sampler_Vapour,face,0);
                    float rough = sqrt(max(0,SAMPLE_TEXTURE2D_LOD(_Noise,sampler_Noise,uv*.163 + .123*large,0).r));
                    float f = sqrt(max(0,SAMPLE_TEXTURE2D_LOD(_Plasma,sampler_Plasma,uv*.47 + .11*small,1).r));
                    float mass = .59*large + .36*small + .33*rough + .27*tuft.a + .16*f;
                    float density = saturate(3.54*(mass - .431 - .47*dot(p,p)));
                    density *= smoothstep(.997,.54,dot(p,p));
                    float selfShadow = n3(q+lightDir*.43);
                    float occlusion = saturate(.34 + 2.17*(large-selfShadow) + dot(p,lightDir)*.56 + .79*(small-.5));
                    float3 rel = world-_Throat.xyz;
                    float3 sampleColor;
                    if (ash)
                    {
                        float3 a = world-_Target.xyz;
                        float fire = exp(-dot(a,a)*.13);
                        float outline = .32 + .55*occlusion + small*.39;
                        float backlight = exp(-.28*length(a.xz))*(.59+1.91*wave);
                        sampleColor = float3(.049,.033,.065)*(.34+1.58*occlusion);
                        sampleColor += hot * (fire + backlight) * outline * active * (.37 + .43*tuft.r);
                        sampleColor += float3(.57,.42,.87)*flash*.39*occlusion;
                    }
                    else
                    {
                        float scatter = exp(-dot(rel,rel)*.020);
                        float silver = .22*pow(occlusion,3)*(.21+tuft.r*tuft.r+small);
                        float whorl = smoothstep(.29,.76,rough + .25*(large-.5));
                        float litEdge = smoothstep(.23,.92,.26*f+rough*rough+.44*small)*occlusion;
                        float sky = .016+.089*occlusion+.021*tuft.r+silver;
                        float3 delta = world-_Strike.xyz;
                        float3 toArc = delta - arc*saturate(dot(delta,arc)*invLen);
                        float shaft = _Strike.w * exp(-.043*dot(toArc,toArc));
                        float shine = (flash*(.06+.21*scatter)+shaft*.87) * (.093+1.47*occlusion);
                        float3 indigo = float3(.081,.21,.83) + float3(.12,.087,.27)*large;
                        sampleColor = (.91*sky + .25*scatter*(.061+occlusion)) * indigo;
                        sampleColor += float3(.48,.73,1.31)*(shine+silver*.68+litEdge*.27);
                        sampleColor *= (.44+1.12*whorl);
                        sampleColor += float3(.069,.12,.38)*f*f;
                        sampleColor += float3(.32,.62,1.43)*shaft*pow(rough,3);
                        sampleColor *= veil;
                    }
                    float alpha = 1-exp(-density*distanceInFog*(ash ? .319 : .912));
                    total += attenuation*alpha*sampleColor;
                    attenuation *= 1-alpha;
                }
                float weight = i.color.a;
                if (!ash)
                {
                    // Tight eddies on the surface use the same entry point as the volume integration.
                    float3 p = i.radial + localDir * startAt;
                    float2 uv = float2(.89*p.x-.47*p.z, .29*p.x+.84*p.y+.49*p.z);
                    float2 flow = .33*uv + .5 + .056*float2(cos(t+seed),sin(.73*t+seed));
                    float curl = sqrt(max(0,SAMPLE_TEXTURE2D_LOD(_Noise,sampler_Noise,uv*.44+drift.xy,0).r));
                    float4 tuft = SAMPLE_TEXTURE2D_LOD(_Vapour,sampler_Vapour,flow+.11*(curl-.43),0);
                    float edge = saturate(tuft.r*1.54-.61)*(.23+tuft.a)*curl;
                    total *= .68+.56*curl+.37*edge;
                    total += float3(.092,.191,.58)*edge*(1-attenuation)*(.34+flash)*veil;
                    weight *= .91;
                }
                return float4(total*weight, (1-attenuation)*weight);
            }


            float4 corona(V i, float2 p, bool impact)
            {
                float t=_Clock.x, r=length(p), a=atan2(p.y,p.x+.000001);
                float2 flow=float2(a*.63662-.53*t,r*1.38-t*1.74);
                float f=fiber(flow);
                float n=fbm(p*5.7+t*.83+noise(p*4-t));
                float swell=.46+.18*(n-.5)+.046*sin(7*a-8*t)+.03*sin(13*a+t*5);
                float ring=exp(-abs(r-swell)*(impact ? 14 : 23));
                float3 glow=i.color.rgb*(.67*exp(-r*3.77)+ring*(.24+1.4*f));
                glow+=i.color.rgb*exp(-r*2.64)*(2.85*f+1.61*n);
                float flare=exp(-abs(p.y)*56-abs(p.x)*3.17)+exp(-abs(p.x)*92-abs(p.y)*5.54);
                glow+=float3(.92,.78,.97)*(7.68*exp(-r*11)+flare*1.36);
                if(!impact)
                {
                    float d=length(p*float2(.93,1.06));
                    float h=abs(d-.31+.13*(n-.5));
                    float corona=smoothstep(.35,.09,d+.14*(.52-f));
                    glow+=float3(.089,.56,1.5)*(exp(-h*22)*1.63+exp(-r*5.3)*3.6);
                    glow+=float3(.74,1.17,1.47)*corona*(1.53+2.54*f);
                    glow+=float3(.31,.52,1.43)*exp(-abs(p.y)*68)*smoothstep(.91,.24,abs(p.x))*1.7;
                }
                if(impact)
                {
                    float rays=pow(abs(sin(a*14+2*noise(float2(a*23,t))+.8*t)),16);
                    glow+=float3(1,.67,.39)*rays*f*exp(-r*2.7)*2.67;
                    glow+=float3(1,.88,.65)*exp(-r*7)*2.91;
                }
                float fade=smoothstep(1,.63,r)*i.color.a;
                if(impact)fade*=smoothstep(-.85,-.23,i.height);
                return float4(glow*fade*(impact ? 1 : .81),exp(-r*4)*fade*.48);
            }
            float4 vapour(V i,float2 p)
            {
                float k=i.uv.w;
                float2 uv=p*.5+.5;
                float2 w=float2(k+_Clock.x*.52,-_Clock.x*.41);
                float v=fiber(.82*p+w);
                float f=fbm(3.36*p+.51*w);
                float4 mass=SAMPLE_TEXTURE2D(_Vapour,sampler_Vapour,uv+float2(f-.5,v-.3)*.124);
                float d=length(p)+.14*(f-.5);
                float alpha=mass.a*smoothstep(.93,.41,d)*i.color.a*smoothstep(-.84,-.23,i.height);
                float3 c=i.color.rgb*(.055+.71*mass.r*f+v*v*.33);
                return float4(c*alpha,alpha*.34);
            }
            float4 scar(V i,float2 p)
            {
                float2 q=p*float2(3.4,3.25);
                q+=float2(noise(q*4),noise(q*7))*.24;
                float d=1.9, d2=1.9;
                [unroll] for(int j=-1;j<=1;j++)
                [unroll] for(int k=-1;k<=1;k++)
                {
                    float2 h=float2(k,j), id=floor(q)+h;
                    float2 delta=h-frac(q)+float2(hash(id),hash(id+37.2));
                    float z=length(delta);
                    d2=min(d2,max(d,z));
                    d=min(d,z);
                }
                float crack=d2-d;
                float r=length(p*float2(1.22,.94))+.26*(noise(p*12)-.5);
                float fade=smoothstep(.95,.3,r)*i.color.a;
                float power=1-smoothstep(.26,1.26,_Clock.z);
                float3 c=float3(.013,.007,.025)+float3(2.9,.48,.055)*exp(-crack*27)*power;
                c+=float3(.43,.09,.093)*exp(-crack*6)*power;
                return float4(c*fade,fade*.89);
            }
            // Coordinates along a curved plasma strip and through its cross-section.
            float4 filament(V i)
            {
                float u = i.uv.x, h = i.uv.y*2-1;
                float k = i.uv.w, t = _Clock.x;
                float2 scroll = float2(3.18*u-1.64*t+k, .32*h+.37*t);
                float f = fiber(scroll), q = ns(scroll*1.67 + f*.23);
                float mid = h + .35*(q-.5) + .096*sin(41*u-13*t+k);
                float d = abs(mid);
                float edge = smoothstep(1,.47,abs(h));
                float w = smoothstep(0,.15,u)*smoothstep(1,.74,u)*i.color.a*edge;
                float plume = exp(-3.7*d)*(.16+2.22*f+q*.29);
                float thread = exp(-21*d)*(.14+2.42*f*f);
                float3 c = i.color.rgb*(plume+thread) + float3(1,.85,.73)*thread*.66;
                return float4(w*c,0);
            }
            float4 flare(V i, float2 p)
            {
                float d=length(p);
                float q=fiber(1.32*p+.41*_Clock.x);
                float star=exp(-abs(p.y)*67-abs(p.x)*4)+exp(-abs(p.x)*78-abs(p.y)*6);
                float rays=.45+.55*noise(p*8+_Clock.x*3);
                float3 c=i.color.rgb*exp(-d*3.48)*(.35+q+rays*.8);
                c+=float3(1.56,1.03,.82)*(star*(.34+1.61*i.uv.w)+1.85*exp(-d*13));
                return float4(c*(i.color.a*smoothstep(1,.61,d)),0);
            }
            float4 winding(V i)
            {
                float u = i.uv.x, a = i.uv.y*6.283185, k = i.uv.w;
                float t = _Clock.x;
                float3 axis = normalize(_Target.xyz - _Throat.xyz + .00001);
                float3 loc = i.world - _Throat.xyz;
                float3 outwards = normalize(loc - axis*dot(loc,axis) + .00001);
                float3 n = outwards*cos(a) + axis*sin(a);
                float3 sight = normalize(_WorldSpaceCameraPos-i.world);
                float face = abs(dot(n,sight));
                float2 radial = float2(cos(a+.7*t),sin(a+.7*t));
                float2 flow = float2(4.8*u-t*2.93+k,.32*t) + .49*radial;
                float q = fiber(flow), f = ns(.73*flow + .38*q);
                float crest = pow(saturate(.43+q+.28*f),3);
                float strand = exp(-19*abs(sin(a+.53*sin(6.3*u+t)+2.1*q+.82*t)));
                float cloud = (.051+1.79*q*q+.23*f)*(.154+.54*face);
                float flame = smoothstep(.21,.72,q+.71*f);
                float edge = .31*pow(1-saturate(face),3)*crest + strand*(.39+1.39*q);
                float3 c = i.color.rgb*cloud + float3(.64,1.13,2.51)*edge;
                float power = smoothstep(0,.32,u)*smoothstep(1,.62,u)*i.color.a*(.36+1.19*flame);
                return float4(c*power,0);
            }

            float4 eruption(V i)
            {
                float3 ray = normalize(i.world-_WorldSpaceCameraPos);
                if (dot(ray,i.radial)>=0) return 0;
                float t = _Clock.z;
                float3 p = i.world-_Plume.xyz;
                float height = _Plume.w;
                float closest = -dot(ray.xz,p.xz)/max(.021,dot(ray.xz,ray.xz));
                float nearAt = max(0,closest-2.38);
                float farAt = min(closest+2.38,clearance(i));
                if (farAt<=nearAt) return 0;
                float3 sum = 0;
                float stepSize = (farAt-nearAt)/9;
                [unroll] for(int j=0;j<9;j++)
                {
                    float3 q = p+ray*(nearAt+stepSize*(j+.5));
                    float h = saturate(q.y/height);
                    float2 bend = float2(sin(6*h+t*7.4),cos(5*h+t*6.3))*(.114+.23*h);
                    float2 rel = q.xz + bend + float2(.51,.29)*h*h;
                    float d = length(rel);
                    float n = n3(float3(rel*1.45,h*4.17-6.53*t));
                    float f = fiber(float2(rel.x*.69+rel.y*.21, h*1.31-2.43*t)+.36*n);
                    float radius = (.99-.71*h)*(.56+1.35*n+.71*f);
                    float plume = exp(-2.27*d/max(.068,radius))*(.61+2.06*n+1.51*f);
                    float channel = exp(-6.53*d)*(1.23+n+1.67*f);
                    float edge = exp(-10.6*abs(d-radius*.71))*(.21+1.47*f)*n;
                    float3 flame = i.color.rgb*(plume+edge)+float3(2.37,1.96,1.56)*(channel+.23*edge);
                    float w = smoothstep(1,.52,h+.29*(.5-n))*smoothstep(0,.06,h)*smoothstep(2.4,1.09,d);
                    sum += flame * w;
                }
                return float4(sum*stepSize*i.color.a*.94,0);
            }


            float4 Frag(V i):SV_Target
            {
                float2 p=i.uv.xy*2-1;
                int mode=(int)(i.uv.z+.5);
                if(mode==0)return sky(i);
                if(mode==1||mode==14)return aerosol(i,mode==14);
                if(mode==3)return beamVolume(i);
                if(mode==4||mode==5)return corona(i,p,mode==5);
                if(mode==6)return scar(i,p);
                if(mode==8)return winding(i);
                if(mode==9)return vapour(i,p);
                if(mode==11)return filament(i);
                if(mode==12)return flare(i,p);
                if(mode==13)return eruption(i);
                float y=abs(p.y);
                if(mode==10)
                {
                    // Each segment contributes half of its halo at a shared endpoint.
                    float h=i.uv.w, x=abs(p.x)*(h+.6);
                    float glow=saturate(smoothstep(-.57,.57,h-x)+smoothstep(-.57,.57,h+x)-1);
                    float core=smoothstep(-.085,.085,h-x);
                    float3 arc=i.color.rgb*exp(-y*4.63)*glow;
                    arc+=float3(.97,.93,1.33)*exp(-y*28)*3.09*core;
                    return float4(arc*i.color.a,0);
                }
                float w=mode==7 ? smoothstep(1,.17,y)*smoothstep(1,.51,abs(p.x)) : exp(-y*4.4);
                float3 light=i.color.rgb*w+float3(.97,.93,1.33)*exp(-y*29)*3.23;
                return float4(light*i.color.a,0);
            }
            ENDHLSL
        }
    }
}
