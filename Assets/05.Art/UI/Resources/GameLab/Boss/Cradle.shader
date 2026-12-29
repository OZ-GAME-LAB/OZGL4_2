Shader "GameLab/Boss/Cradle"
{
    Properties
    {
        _Seconds("Seconds", Float) = 0
        [NoScaleOffset] _Bast("Treant limb", 2D) = "gray" {}
        [NoScaleOffset][Normal] _BastNormal("Treant relief", 2D) = "bump" {}
        [NoScaleOffset] _Bark("Bark", 2D) = "gray" {}
        [NoScaleOffset][Normal] _BarkNormal("Bark relief", 2D) = "bump" {}
        [NoScaleOffset] _Cliff("Rock", 2D) = "gray" {}
        [NoScaleOffset][Normal] _CliffNormal("Rock relief", 2D) = "bump" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" "RenderType"="Opaque" }
        Pass
        {
            Name "Carved surface"
            Tags { "LightMode"="UniversalForwardOnly" }
            ZWrite On
            ZTest LEqual
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_Bast); SAMPLER(sampler_Bast);
            TEXTURE2D(_BastNormal); SAMPLER(sampler_BastNormal);
            TEXTURE2D(_Bark); SAMPLER(sampler_Bark);
            TEXTURE2D(_BarkNormal); SAMPLER(sampler_BarkNormal);
            TEXTURE2D(_Cliff); SAMPLER(sampler_Cliff);
            TEXTURE2D(_CliffNormal); SAMPLER(sampler_CliffNormal);
            CBUFFER_START(UnityPerMaterial)
                float _Seconds;
            CBUFFER_END

            struct Input
            {
                float3 position : POSITION;
                float3 normal : NORMAL;
                float4 grain : TEXCOORD0;
                float4 tint : COLOR;
            };
            struct Surface
            {
                float4 clip : SV_POSITION;
                float3 position : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float4 grain : TEXCOORD2;
                float4 tint : COLOR;
            };
            Surface Vert(Input v)
            {
                Surface o;
                o.clip = TransformWorldToHClip(v.position);
                o.position = v.position;
                o.normal = v.normal;
                o.grain = v.grain;
                o.tint = v.tint;
                return o;
            }

            float Fleck(float2 p)
            {
                float3 v = frac(p.xyx * float3(.109, .071, .153));
                v += dot(v, v.zxy + 19.193);
                return frac((v.x + v.y) * v.z);
            }
            float Grain(float2 p)
            {
                float2 d = floor(p), a = frac(p);
                a = a*a*(3-2*a);
                return lerp(lerp(Fleck(d),Fleck(d+float2(1,0)),a.x),
                    lerp(Fleck(d+float2(0,1)),Fleck(d+1),a.x),a.y);
            }
            float Vein(float distanceFromEdge, float threshold)
            {
                float footprint = clamp(fwidth(distanceFromEdge)*.52, .003, .18);
                return 1-smoothstep(threshold-footprint,threshold+footprint,abs(distanceFromEdge));
            }
            float3 Relief(float3 n, float3 p, float2 uv, float3 map, float amount)
            {
                float3 x = ddx(p), y = ddy(p);
                float3 b = cross(y,n), a = cross(n,x);
                float2 dx = ddx(uv), dy = ddy(uv);
                float3 t = b*dx.x + a*dy.x;
                float3 v = b*dx.y + a*dy.y;
                float size = rsqrt(max(1e-12,max(dot(t,t),dot(v,v))));
                return SafeNormalize(n * max(.38,map.z) + (t*map.x + v*map.y) * (size*amount));
            }
            float Fault(float2 uv)
            {
                float2 baseCell = floor(uv);
                float2 v = frac(uv);
                float first = 6, second = 6;
                [unroll] for (int y = -1; y <= 1; y++)
                [unroll] for (int x = -1; x <= 1; x++)
                {
                    float2 cell = float2(x,y);
                    float2 p = baseCell+cell;
                    float2 d = cell-v+.083+.834*float2(Fleck(p),Fleck(8.93+p.yx));
                    float range = dot(d,d);
                    second = min(second,max(range,first));
                    first = min(first,range);
                }
                return sqrt(second)-sqrt(first);
            }
            half4 Frag(Surface i) : SV_Target
            {
                float2 uv = i.grain.xy;
                float kind = i.grain.z;
                float seed = i.grain.w;
                float power = i.tint.a;
                float3 V = SafeNormalize(GetWorldSpaceViewDir(i.position));
                float3 F = SafeNormalize(cross(ddy(i.position),ddx(i.position)));
                float3 N = SafeNormalize(i.normal);
                if (dot(F,V)<0) F = -F;
                if (dot(N,V)<0) N = -N;
                float2 local = uv * float2(5,4) + seed*float2(.38,1.78);
                float broad = Grain(local);
                float fine = Grain(local*3.7+.37*broad);
                float flicker = .78+.22*sin(_Seconds*3.41+seed);
                float3 pigment = max(.001,i.tint.rgb);
                float3 edge = pigment;
                float3 light = 0;
                float polish = .15, metal = .06;
                float bevel = .14;
                float rough = .52;
                float glint = .25;
                float stria = 0;

                if (kind>13.5)
                {
                    float spine = abs(uv.x);
                    float2 p = float2(spine*7.3 - uv.y*2.53,uv.y*6.6);
                    float fibre = Grain(p*2.82 + seed);
                    float vein = exp2(-abs(frac(p.x+.27*fibre)-.5)*21);
                    float rim = smoothstep(.61,.99,spine) + smoothstep(.82,.97,uv.y)*.6;
                    float3 deep = float3(.211,.032,.015);
                    float3 blush = lerp(float3(.61,.119,.064),float3(.94,.41,.23),.26+.53*i.tint.y);
                    float3 peach = lerp(deep,blush,smoothstep(.07,.82,uv.y));
                    float3 tip = lerp(peach,float3(.94,.645,.462),saturate(.42*rim+.16*i.tint.b));
                    float silk = .91+.14*fibre-.072*vein+.046*exp2(-spine*28);
                    float facing = saturate(dot(N,V));
                    float3 warm = tip*silk*(.59+.43*saturate(dot(N,SafeNormalize(V+float3(.3,.82,-.22)))));
                    return half4(warm+float3(.34,.168,.084)*pow(1-facing,2)*(.59+.41*i.tint.x),1);
                }
                if (kind>12.5)
                {
                    float lava = i.tint.x;
                    float tip = saturate(i.tint.b);
                    float x = uv.x;
                    float n = Grain(float2(uv.y*35.4, x*1.9)+seed);
                    float grit = Grain(i.position.xz*14.0+seed);
                    float slit = abs(x + (n-.5)*.26 + .054*sin(uv.y*61+seed));
                    float aa = min(.34,.6*fwidth(slit));
                    float tongue = 1-smoothstep(.091,.24+aa+.18*grit,slit);
                    float coal = 1-smoothstep(.07,.65,slit);
                    float3 clay = SAMPLE_TEXTURE2D(_Cliff,sampler_Cliff,i.position.xz*.82).rgb;
                    float sideLight = saturate(dot(N,SafeNormalize(float3(-.84,1,-.55))));
                    float3 bank = lerp(float3(.067,.077,.062),float3(.148,.063,.044),lava);
                    float3 crust = (clay*float3(.49,.43,.41)+bank)*(.68+.61*sideLight+.32*grit);
                    float3 hot = lerp(float3(1.14,.284,.051),float3(1.72,.219,.019),lava);
                    float3 heat = (hot*(.24*coal + tongue*(.54+n*.81)) +
                        float3(1.18,.59,.17)*tongue*tongue*smoothstep(.41,.9,n))*power*tip;
                    return half4(lerp(crust,float3(.032,.019,.012),coal) + heat,1);
                }
                if (kind>11.5)
                {
                    // The shoulder's original chart covers the bark. Expose fresh grain
                    // at the break and keep the brightest resin in the narrow seams.
                    float3 timber = SAMPLE_TEXTURE2D(_Bast,sampler_Bast,uv).rgb;
                    float3 map = UnpackNormal(SAMPLE_TEXTURE2D(_BastNormal,sampler_BastNormal,uv));
                    N = Relief(N,i.position,uv,map,.87);
                    float value = dot(timber,float3(.26,.58,.16));
                    float avg = dot(SAMPLE_TEXTURE2D_LOD(_Bast,sampler_Bast,uv,2.6).rgb,float3(.26,.58,.16));
                    float ridges = saturate((value+.007)/(.022+avg));
                    float cuts = smoothstep(.001,.016,avg-.92*value);
                    float fibre = Grain(float2(uv.x*141,uv.y*42)+map.xy*.42);
                    float split = smoothstep(.064,.61,i.tint.b+.081*(fibre-.5));
                    float tip = smoothstep(.052,.72,i.tint.g);
                    float filament = (1-smoothstep(.003,.029,abs(value-.009)))*smoothstep(.47,.86,fibre);
                    float sap = saturate(.52*cuts + .39*tip + .17*split + .26*filament);
                    float sapEdge = (1-smoothstep(.01,.14,abs(split-.44)))*smoothstep(.37,.77,fibre);
                    float3 grain = float3(.068,.034,.018) + .134*ridges*float3(1,.61,.36);
                    float3 exposed = float3(.61,.194,.046)*(.38+.43*fibre+.54*cuts);
                    float3 flake = lerp(timber*float3(3.12,2.71,2.32)+grain,exposed,split*.95);
                    float3 keyDir = SafeNormalize(float3(-.4,1,-.46)+V*.79);
                    float facing = saturate(dot(N,V));
                    float keyLight = .65+.82*saturate(dot(N,keyDir));
                    float glisten = pow(saturate(dot(N,SafeNormalize(keyDir+V))),29);
                    float3 amber = float3(1,.251,.044)*((.54+.45*power)*sap+.98*sapEdge);
                    float3 sky = float3(.12,.29,.231)*pow(1-facing,3);
                    return half4(flake*keyLight+sky+glisten*(.08+.44*sap)+amber,1);
                }
                else if (kind < .5)
                {
                    // Resin fills the splits between twisted fibres. Grain follows each branch.
                    float2 cut = float2(.011 + .176*uv.x, .018 + .445*uv.y);
                    cut.x += .205 * step(.5, frac(seed*.77));
                    float3 wood = SAMPLE_TEXTURE2D(_Bark,sampler_Bark,cut).rgb;
                    float3 relief = UnpackNormal(SAMPLE_TEXTURE2D(_BarkNormal,sampler_BarkNormal,cut));
                    N = Relief(N,i.position,cut,relief,1.83);
                    float2 fibres = float2(uv.x*21 + .98*broad+.44*fine, uv.y*5.1+seed);
                    float bark = Grain(fibres);
                    float groove = Vein(bark-.34,.033) * smoothstep(.29,.59,broad);
                    float heart = saturate(.13 + bark*.33 + fine*.14 + .42*uv.y);
                    pigment = (.088*pigment+wood*float3(1.61,1.4,1.37)) * heart;
                    pigment += float3(.032,.073,.016)*smoothstep(.5,.88,broad)*fine;
                    light = float3(3.34,.68,.028)*power*flicker*(groove+.031*heart);
                    edge = float3(.29,.159,.055);
                    stria = (bark-.5)*.33;
                    bevel = .18;
                    glint = .105;
                    polish = .077;
                    rough = .78;
                }
                else if (kind < 2.5)
                {
                    // Facets meet at the raised spine and terminate in a cut bevel.
                    bool mirror = kind < 1.5;
                    float ridge = abs(frac(uv.x*2+.5)-.5)*.5;
                    float score = Vein(ridge-.002,.009)+.69*Vein(.25-ridge,.013);
                    float crossLight = frac(uv.y*.83+ridge*.88+seed*.72-_Seconds*.26);
                    float prism = pow(saturate(1-abs(crossLight-.5)*3.6),5);
                    float3 deep = mirror ? float3(.29,.054,.76) : float3(.011,.19,.41);
                    float3 foil = mirror ? float3(1.33,.79,1.72) : float3(.75,1.44,1.75);
                    float2 cut = .076*local;
                    float3 scratches = UnpackNormal(SAMPLE_TEXTURE2D(_CliffNormal,sampler_CliffNormal,cut));
                    N = Relief(N,i.position,cut,scratches,mirror ? .31 : .61);
                    float crack = Vein(Grain(local*1.42 + .31*fine)-.52,.034);
                    float split = saturate(power-1);
                    float tip = smoothstep(.57,.97,uv.y);
                    pigment *= (.39+.47*fine+.69*broad)*(.35+.89*uv.y);
                    float caustic = Grain(local*3 + 1.8*broad) * (.43+prism);
                    light = deep*(.055+.51*tip+.38*prism+.36*caustic) + foil*(.37+prism)*score;
                    light += foil*.29*crack*fine*tip;
                    light += float3(2.9,.87,.12)*crack*split;
                    light *= saturate(power);
                    edge = foil;
                    bevel = mirror ? .61 : .32;
                    polish = mirror ? .82 : .72;
                    metal = .84;
                    rough = mirror ? .14 : .28;
                    glint = .69;
                }
                else if (kind < 3.5)
                {
                    float2 cut = local*.055;
                    float3 rock = SAMPLE_TEXTURE2D(_Cliff,sampler_Cliff,cut).rgb;
                    float3 relief = UnpackNormal(SAMPLE_TEXTURE2D(_CliffNormal,sampler_CliffNormal,cut));
                    N = Relief(N,i.position,cut,relief,1.4);
                    float chip = Grain(local*2.5+.46*broad);
                    pigment = pigment*.52 + rock*.48;
                    pigment *= (.31+.83*broad+.23*fine+.21*chip);
                    float hot = Vein(chip-.31,.032)*.59 + smoothstep(.73,.98,broad);
                    light = power*float3(1.84,.205,.018)*(.04+hot);
                    edge = float3(.27,.083,.04);
                    bevel = .43;
                    rough = .77;
                }
                else if (kind < 5.5)
                {
                    // A molten interior or a cooler star with bands moving beneath its crust.
                    float flare = Grain(local*1.84+float2(.18,-.41)*_Seconds+.61*broad);
                    float lava = Grain(local*3.4+flare*1.48);
                    float melt = smoothstep(.33,.82,flare+.12*lava);
                    float vein = Vein(lava-.55,.038)*melt;
                    if (kind < 4.5)
                    {
                        light = power*lerp(float3(2.61,.18,.016),float3(4.45,2,.3),melt+.27*vein);
                        edge = float3(2.42,.63,.13);
                    }
                    else
                    {
                        float horizon = 1-saturate(dot(N,V));
                        float3 fire = lerp(float3(.66,.13,1.72),float3(2.86,.46,.048),
                            smoothstep(-.38,.72,N.y+.29*flare));
                        light = power*(.031*melt+.24*vein+pow(horizon,3.1)*(.57+.72*flare))*fire;
                        edge = .74*fire;
                        pigment *= .48+.27*melt;
                        polish = .058;
                        metal = .35;
                    }
                    bevel = .04;
                    glint = .05;
                }
                else if (kind < 6.5)
                {
                    float fiber = smoothstep(.08,.9,.37*broad+.63*fine);
                    light = pigment*power*(.19+.49*fiber+.27*flicker);
                    edge = .19 + .42*pigment;
                    polish = .36;
                    metal = .42;
                    rough = .32;
                    bevel = .45;
                    glint = .45;
                }
                else if (kind < 7.5)
                {
                    float ribs = Vein(frac(uv.x*2+.5)-.5,.038);
                    float side = pow(saturate(.5+.5*sin(uv.y*37.7+uv.x*13)),5);
                    pigment *= (.27+.91*uv.y+.32*broad+.24*side);
                    light = pigment*power*(.47+.39*side+.34*ribs);
                    edge = pigment*1.27;
                    bevel = .52;
                    glint = .16;
                }

                else if (kind > 10.5)
                {
                    float stream = uv.y * 3.78 - _Seconds * 4.46;
                    float a = uv.x * 6.28318;
                    float2 roil = float2(cos(a),sin(a)) * 2.96 + float2(.72,-.58) * stream;
                    float cloud = Grain(roil + stream*.83);
                    float grit = Grain(roil*3.77 + stream*1.67 + cloud*2.71);
                    float surge = saturate(.56 + .26*cos(6.28*stream + grit*.76)
                        + .27*sin(8.38*stream + a*2.0) + cloud*.59 - .34);
                    float lip = pow(1-saturate(dot(N,V)),1.33);
                    float shock = smoothstep(.72,.98,surge);
                    pigment = float3(.043,.003,.077);
                    light = (float3(.35,.046,.73)*(.33 + cloud + grit*.35)
                        + float3(.86,.36,1.66)*(surge*surge + lip*.74)
                        + float3(1.61,.94,1.19)*shock) * power;
                    edge = float3(.27,.031,.51);
                    bevel = .17;
                }
                else if (kind > 9.5)
                {
                    // Semi-polished amber, with inclusions at different optical depths.
                    float curl = Grain(uv*float2(6,3) + seed*.21);
                    float lines = Grain(uv*float2(12,2) + float2(.97*curl,.214*broad) + seed);
                    float depth = saturate(dot(F,N)*.62 + .38);
                    float honey = smoothstep(.39,.86,curl+.22*lines);
                    float hot = smoothstep(.57,.94,uv.y) + .174*honey;
                    float veins = Vein(lines-.43,.034) * smoothstep(.27,.78,fine);
                    pigment = lerp(float3(.136,.011,.001),float3(.434,.098,.007),honey);
                    light = (float3(1.31,.24,.021)*hot * (.73+.27*depth) +
                        float3(1.69,.73,.108)*veins*.64)*power;
                    edge = float3(1.13,.36,.042);
                    rough = .19;
                    glint = 1.73;
                    bevel = .817;
                    metal = .49;
                    polish = .39;
                }
                else if (kind > 8.5)
                {
                    // Dark silver with warm worn bevels around the reflective surface.
                    float wear = saturate(.53*broad + .36*fine + .13*power);
                    float groove = 1 - Vein(frac(uv.y * 8.7 + .1*seed)-.5,.047);
                    pigment *= (.43+.72*wear)*(.64+.36*groove);
                    glint = 1.56;
                    rough = .194 + .18 * fine;
                    stria = .037 * (fine - .5);
                    bevel = .64;
                    metal = .94;
                    polish = .71;
                    edge = float3(.68,.47,.26);
                    light = i.tint.rgb * (.13*power + .06*wear);
                }
                else
                {
                    // The fractures wind over the meteor independently of the triangular mesh.
                    float theta = 6.2831853*uv.x, phi = 3.1415927*uv.y;
                    float3 rockAt = float3(cos(theta)*sin(phi),-cos(phi),sin(theta)*sin(phi));
                    float2 cut = rockAt.xy*.16 + .071*rockAt.z + seed;
                    float3 rock = SAMPLE_TEXTURE2D(_Cliff,sampler_Cliff,cut).rgb;
                    float3 relief = UnpackNormal(SAMPLE_TEXTURE2D(_CliffNormal,sampler_CliffNormal,cut));
                    N = Relief(N,i.position,cut,relief,1.44);
                    float2 g = (rockAt.xy + rockAt.z*float2(.48,-.41))*1.6 + seed*2;
                    float2 distortion = float2(Grain(g*2.43),Grain(g.yx*4.8));
                    float dust = Grain(g*9.4+distortion);
                    float fissure = Fault(g+.46*distortion+.14*dust);
                    float hot = exp2(-fissure*(9+10*distortion.y));
                    float inner = exp2(-fissure*33);
                    float lava = smoothstep(.63,.96,dust)*smoothstep(.31,.92,distortion.x);
                    float hotEdge = pow(1-saturate(dot(V,N)),2.3);
                    light = (float3(3.13,.16,.009)*(hot+.32*hotEdge+lava) +
                        float3(4.72,1.96,.22)*inner) * power * (.41+.63*dust+.21*flicker);
                    pigment = rock*.47*float3(1.37,.71,.46) + float3(.039,.009,.004);
                    edge = float3(.39,.044,.002);
                    bevel = .37;
                    polish = .04;
                    glint = .11;
                }

                N = SafeNormalize(lerp(N,F,bevel)+float3(.74,.28,-1)*stria);
                Light mainLight = GetMainLight();
                float3 L = SafeNormalize(.62*mainLight.direction + float3(-.23,.87,-.28));
                float3 H = SafeNormalize(L+V);
                float ndl = saturate(.36+.64*dot(N,L));
                float facing = saturate(dot(N,V));
                float3 R = reflect(-V,N);
                float fresnel = pow(1-facing,3.2);
                float3 sky = max(.033,SampleSH(N));
                float3 env = GlossyEnvironmentReflection(R,i.position,rough,1,GetNormalizedScreenSpaceUV(i.clip.xy));
                float3 key = lerp(float3(1.06,.94,.83),saturate(mainLight.color),.4);
                float3 film = lerp(float3(.122,.041,.019),float3(.36,.55,.83),smoothstep(-.3,.63,R.y));
                float3 bounce = .24*saturate(.46-.51*N.y)*float3(1,.59,.38);
                float3 base = pigment*(sky*.54+.18+key*ndl+bounce);
                float3 spec = lerp(float3(.81,.75,.66),normalize(.001+pigment),metal*.69);
                float highlight = pow(saturate(dot(N,H)),lerp(16,96,1-rough));
                float streak = pow(saturate(1-abs(R.y-.32-.19*R.z)),17);
                float3 color = base + glint*highlight*key + edge*fresnel*(.48+.42*polish);
                color += spec*polish*(.51*env+.5*film+streak*float3(.62,.72,.93));
                return half4(max(.0,color+light),1);
            }
            ENDHLSL
        }
    }
}
