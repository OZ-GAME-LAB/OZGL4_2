Shader "OZGL4/Knights/Bern/Halo"
{
    Properties
    {
        [HDR] _Blue("Moonlight",Color)=(.035,.277,1.279,1)
        [HDR] _Ice("Silver",Color)=(.59,.99,1.48,1)
        _Age("Clock",Float)=0
        _Power("Strength",Float)=1
        _Act("Crown / cloak / flight / guard / prayer / aim / memory / descent",Float)=0
        _Pulse("Impact",Float)=0
        _Ascend("Summoning",Float)=0
        _Arm("Oath",Float)=0
        _Span("Reach",Float)=1
        _Fire("Drift",Float)=0
        _From("Origin",Vector)=(0,0,0,0)
        _To("Vessel",Vector)=(0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+1" }
        Pass
        {
            Cull Off ZWrite Off ZTest LEqual Blend One One
            ColorMask RGB
            HLSLPROGRAM
            #pragma target 4.5
            #pragma editor_sync_compilation
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/05.Art/Maps/Bern/Sanctum.hlsl"

            CBUFFER_START(UnityPerMaterial)
            float4 _Blue, _Ice, _From, _To;
            float _Age, _Power, _Act, _Pulse, _Ascend, _Arm, _Span, _Fire;
            CBUFFER_END

            struct A
            {
                float3 p : POSITION;
                float2 uv : TEXCOORD0;
                float4 seed : TEXCOORD1;
            };
            struct V
            {
                float4 p : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 seed : TEXCOORD1;
            };

            float3 path(float u, float altitude, float arcSide)
            {
                float3 right = UNITY_MATRIX_V[0].xyz;
                return lerp(_From.xyz,_To.xyz,u) + sin(u*PI)*(float3(0,altitude,0)+right*arcSide);
            }

            V Vert(A v)
            {
                V o;
                o.uv = v.uv;
                o.seed = v.seed.xy;
                float3 xyzLocal = v.p;
                if (_Act < .5)
                {
                    o.p = TransformObjectToHClip(xyzLocal);
                }
                else if (_Act < 1.5)
                {
                    float u = v.uv.y;
                    float s = v.seed.x;
                    float rank = floor(s*.5);
                    float side = frac(s*.5)>.25 ? 1 : -1;
                    float reach = 1.48+v.seed.y*.79;
                    float ripple = _Age*(2.71+.19*rank) - 7.7*u + s*1.383;
                    float split = .067*sin(ripple*1.52) + .12*sin(ripple*.82);
                    float foldout = sin(PI*u*.811);
                    float width = (.138+.117*foldout) * (1-u*u) * (1-.22*rank);
                    float spread = .48 + rank*.028 + (.58-rank*.163+_Pulse*.134)*foldout;
                    xyzLocal.x = side*(spread+split*u) + v.p.x*width;
                    xyzLocal.y = .132 - rank*.066 - u*(1.68+rank*.121) + u*u*(.714+.471*_Fire+_Pulse*.51)
                        + .167*sin(ripple)*u + .14*sin(u*4.5+rank);
                    xyzLocal.z = -.19 - reach*u*(.74+_Fire*.47) + .17*cos(ripple*.94)*u + v.p.x*width*side;
                    o.p = TransformObjectToHClip(xyzLocal);
                }
                else if (_Act > 5.5)
                {
                    float3 right = UNITY_MATRIX_V[0].xyz;
                    float3 up = UNITY_MATRIX_V[1].xyz;
                    float3 center = _From.xyz;
                    if (_Act < 6.5)
                        center += right * (.641 + .02 * sin(_Age * 2.29));
                    else
                        center -= up * (.43 + .043 * sin(_Age * 2.01));
                    float size = _Act < 6.5 ? .458 : .411;
                    o.p = TransformWorldToHClip(center + size * (right * v.p.x + up * v.p.y));
                }
                else
                {
                    bool tether = _Act > 2.5;
                    float travel = saturate(_Pulse + (v.uv.y-1)*.431);
                    float u = tether ? v.uv.y : travel*travel*(3-2*travel);
                    float h = tether ? .117 + .012*sin(_Age*2.13) : .737+.115*_Arm;
                    float turn = tether ? -.033 : (_Arm-1.5)*.364;
                    if (_Act > 4.5)
                    {
                        h = .065;
                        turn = 0;
                    }
                    else if (_Act > 3.5)
                    {
                        h = .406 - 1.12 * _Ascend + .049 * sin(_Age * 3.35);
                        turn = .22;
                    }
                    float3 a = path(u,h,turn);
                    float3 b = path(u+.01,h,turn);
                    float3 across = cross(b-a,UNITY_MATRIX_V[2].xyz);
                    across *= rsqrt(max(.00000001,dot(across,across)));
                    float width = .122*smoothstep(.01,.79,v.uv.y) + .112*smoothstep(.64,.99,v.uv.y);
                    if (tether) width = .096 + .018*sin(PI*u);
                    if (_Act > 3.5) width = .144 + .073*sin(PI*u);
                    o.p = TransformWorldToHClip(a + across*width*v.p.x);
                }
                return o;
            }

            half3 Crown(float2 uv)
            {
                // The four lancets correspond to the four spirits. The open base leaves the armour readable.
                float2 q = (uv*2-1)*1.54;
                float r = length(q);
                float a = atan2(q.x,q.y+.00001);
                float f = max(.004,.78*fwidth(r));
                float head = smoothstep(-.61,.44,q.y);
                float throb = .5+.5*sin(_Age*2.26);
                float ring = abs(r-1);
                float band = cut(ring,.008,f)*.74 + cut(abs(r-.92),.004,f)*.34;
                float tick = abs(frac((a-.045*_Age)*18.462+.5)-.5);
                float dots = cut(tick,.084,.164)*cut(abs(r-.959),.018,f);
                float dial = abs(frac((a+.122*_Age)*1.91+.5)-.5);
                float trace = cut(abs(r-1.066),.012,f)*(1-smoothstep(.16,.263,dial));
                float2 arcPoint = float2(abs(q.x),q.y);
                float2 lancet = rot2(arcPoint,abs(a)<.8 ? .389 : 1.211);
                float2 spine = float2(abs(lancet.x),lancet.y-1);
                float d = spine.x+.329*abs(spine.y-.047);
                float rays = exp2(-39*d)*3.7 + cut(abs(d-.085),.009,f)*.87;
                rays += cut(abs(d-.123),.004,f)*.36*smoothstep(0,.19,spine.y);
                rays += cut(spine.x,.007,f)*smoothstep(-.201,.07,spine.y)*(1-smoothstep(.125,.41,spine.y));
                float jewel = exp2(-20*length(spine))*1.2 + exp2(-49*d);
                float shine = pow(saturate(.5+.5*cos(3*a-_Age*1.71)),6);
                float rim = exp2(-21*ring)*.22 + exp2(-7*ring)*.187;
                float lunar = cut(abs(r-.86),.005,f)*(1-smoothstep(.13,.29,dial))*.29;
                float dotsLeft = (1-_Ascend);
                float3 color = _Blue.rgb * (rim*(1+.37*throb) + (.85*dots+lunar) + jewel*dotsLeft);
                color += lerp(_Blue.rgb,_Ice.rgb,.36+.44*shine)*(band+trace*.9)*(.75+.25*throb);
                color += _Ice.rgb*rays*dotsLeft*(.81+.19*shine);
                return color*head;
            }

            half3 Frag(V i) : SV_Target
            {
                float3 light;
                if (_Act < .5)
                {
                    light = Crown(i.uv);
                }
                else if (_Act < 1.5)
                {
                    float u = i.uv.y;
                    float x = i.uv.x*2-1;
                    float2 q = float2(x*1.476,u*3.97-_Age*1.87);
                    float grain = noise2(q*1.62+i.seed.x*9.718);
                    float flame = noise2(q+grain*1.34+i.seed.x*3.751);
                    float v = abs(x + (flame-.5)*.42);
                    float shape = (1-smoothstep(.56,1,v))*smoothstep(.01,.19,u)*(1-smoothstep(.47,1.12,u));
                    float streamline = 1-smoothstep(.006,.178,abs(v-.314*grain));
                    float fiber = 1-smoothstep(.044,.285,v);
                    light = _Blue.rgb*(.165+.418*grain+fiber*grain)*shape*smoothstep(.144,.67,flame);
                    light += _Ice.rgb*shape*streamline*grain*.33;
                }
                else if (_Act > 5.5)
                {
                    float2 q = i.uv * 2 - 1;
                    float mark, wick;
                    if (_Act < 6.5)
                    {
                        // The two cuts are counted independently of the sword's outline.
                        float2 p = float2(.581*q.x + .814*q.y, .814*q.x - .581*q.y);
                        float gap = abs(p.y+.226+.107*p.x*p.x);
                        if (_Arm > 1.5) gap = min(gap,abs(p.y-.226+.107*p.x*p.x));
                        float taper = saturate(1-p.x*p.x);
                        mark = (1-smoothstep(.014,.091*taper+.019,gap))*taper;
                        wick = exp2(-25*gap*gap)*taper;
                    }
                    else
                    {
                        float a = abs(q.x);
                        float y = q.y + .583 - a*.847;
                        float crease = abs(y);
                        if (_Arm < 1.5) crease = min(crease,abs(y-.43));
                        float narrow = 1-smoothstep(.041,.714,a);
                        mark = (1-smoothstep(.017,.117,crease))*narrow;
                        wick = exp2(-15*crease*crease)*narrow;
                    }
                    light = _Blue.rgb*wick*(.817+.124*sin(_Age*4.1)) + _Ice.rgb*mark*1.432;
                }
                else if (_Act > 4.5)
                {
                    float u = i.uv.y;
                    float x = abs(i.uv.x*2-1);
                    float end = smoothstep(.01,.128,u)*(1-smoothstep(.827,.98,u));
                    float rail = exp2(-x*x*121);
                    float dash = 1-smoothstep(.082,.239,abs(frac(11*u-.85*_Age)-.5));
                    float head = abs(u-.413+.118*x);
                    if (_Arm > 1.5) head = min(head,abs(u-.567+.118*x));
                    float chevron = (1-smoothstep(.003,.022,head))*(1-smoothstep(.156,.872,x));
                    float wake = exp2(-x*x*5);
                    float3 color = _Arm > 1.5 ? _Blue.rgb : float3(1.73,.568,.091);
                    light = end*(color*(wake*.153+rail*(.231+.676*dash)+chevron*.88)+_Ice.rgb*chevron*.915);
                }
                else if (_Act > 3.5)
                {
                    float u = i.uv.y;
                    float x = i.uv.x*2-1;
                    float helix = .338*sin(u*9.81 - _Age*3.49)*sin(PI*u);
                    float fiber = min(abs(x-helix),abs(x+helix));
                    float flow = abs(frac(u*3.12 - _Age*.957)-.5);
                    float bead = exp2(-264*flow*flow-14*x*x);
                    float wisp = exp2(-fiber*fiber*4.5);
                    float wire = exp2(-fiber*fiber*121);
                    float ends = smoothstep(0,.12,u)*(1-smoothstep(.869,1,u));
                    float snap = 1-smoothstep(.08,.39,_Ascend-abs(u-.54));
                    light = ends*snap*(_Blue.rgb*(wisp*.286+wire*.697)+_Ice.rgb*(.123*wire+bead*1.57));
                }
                else if (_Act > 2.5)
                {
                    float u = i.uv.y;
                    float x = abs(i.uv.x*2-1);
                    // The shield stays linked to the breastplate until it intercepts a hit.
                    float core = exp2(-x*x*51);
                    float gilt = exp2(-82*abs(x-.425));
                    float fringe = exp2(-x*x*4.1);
                    float pins = max(exp2(-abs(u-.136)*56),exp2(-abs(u-.864)*56));
                    float clasp = 1-smoothstep(.07,.23,abs(abs(u-.5)*11+x*.91-.714));
                    float ends = smoothstep(.006,.086,u)*(1-smoothstep(.903,.999,u));
                    float passLight = exp2(-29*abs(frac(u-_Age*.39)-.5));
                    light = _Blue.rgb*(fringe*.227+gilt*.67+clasp*.545) +
                            _Ice.rgb*(core*(.65+.536*passLight)+pins*fringe*.93);
                    light *= ends*(.914+.126*_Pulse);
                }
                else
                {
                    float x = abs(i.uv.x*2-1);
                    float u = i.uv.y;
                    float head = exp2(-39*(1-u));
                    float trail = u*u*(1-smoothstep(.82,1,u));
                    float wisp = exp2(-x*x*5);
                    float spark = exp2(-x*x*66);
                    light = _Blue.rgb*(trail+head*2.694)*wisp + _Ice.rgb*(trail+head*4.772)*spark;
                }
                return light*_Power;
            }
            ENDHLSL
        }
    }
}
