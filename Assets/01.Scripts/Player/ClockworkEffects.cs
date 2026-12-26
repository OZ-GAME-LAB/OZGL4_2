using System.Collections.Generic;
using GameLab.UI;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;
using Move = ClockworkActor.Move;

// One dynamic mesh for the dial, sword ribbon, cast blades and metal fragments.
internal sealed class ClockworkEffects
{
    static readonly Color Gold = new(1f, .45f, .088f);
    static readonly Color Ivory = new(1f, .81f, .49f);
    static readonly Color Blue = new(.15f, .57f, 1f);
    static readonly Color Silver = new(.59f, .87f, 1f);
    static readonly Vector3 Up = Vector3.up;
    readonly Transform root;
    readonly MeshRenderer renderer;
    readonly Mesh mesh;
    readonly List<Vector3> vertices = new(4096);
    readonly List<Vector4> uv = new(4096);
    readonly List<Color> colors = new(4096);
    readonly List<int> indices = new(6144);
    readonly Vector3[] bladeBase = new Vector3[12], bladeTip = new Vector3[12];
    readonly float[] sampleTime = new float[12];
    float tick, hitAge = 1;
    int count, serial;
    Vector3 right, up, eye, forward, side, hit, direction;
    bool deflect, attackLight;
    Matrix4x4 toLocal;
    internal Camera View { get; set; }

    internal ClockworkEffects(Transform parent, Material material)
    {
        root = parent;
        var o = new GameObject("Star dial") { layer = parent.gameObject.layer };
        o.transform.SetParent(parent, false);
        mesh = new Mesh { name = "Clockwork | Meridian" };
        mesh.MarkDynamic();
        o.AddComponent<MeshFilter>().sharedMesh = mesh;
        renderer = o.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        renderer.enabled = false;
    }

    public void Dispose() { if (mesh) Object.Destroy(mesh); }
    internal void Clear()
    {
        count = 0;
        hitAge = 1;
        renderer.enabled = false;
        TrackSpire(null, null);
    }
    internal void ResetBlade() => count = 0;
    internal void Hit(Vector3 position, Vector3 axis, bool guard)
    {
        hit = position;
        direction = axis;
        deflect = guard;
        hitAge = 0;
        serial++;
    }

    void Add(Vector3 v, float a, float b, int mode, float ray, Color c)
    {
        vertices.Add(toLocal.MultiplyPoint3x4(v));
        colors.Add(attackLight ? ImpactPalette.Clockwork(c, c.g > .75f) : c);
        uv.Add(new Vector4(a, b, mode, ray));
    }

    void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color tint, float start, float end, int mode = 0, float ray = 0)
    {
        if (start <= .002f && end <= .002f) return;
        int n = vertices.Count;
        float l = mode == 1 ? -1 : 0, k = mode == 3 ? 0 : -1;
        tint.a = start;
        Add(a,l,k,mode,ray,tint); Add(b,l,1,mode,ray,tint);
        tint.a = end;
        Add(c,1,1,mode,ray,tint); Add(d,1,k,mode,ray,tint);
        indices.Add(n); indices.Add(n+1); indices.Add(n+2);
        indices.Add(n); indices.Add(n+2); indices.Add(n+3);
    }

    void Light(Vector3 p, float r, Color c, float level, float star = 0)
    {
        var a = right*r; var b = up*r;
        Quad(p-a-b,p-a+b,p+a+b,p+a-b,c,level,level,1,star);
    }

    void Wire(Vector3 a, Vector3 b, float width, Color tint, float opacity, float fade = 1)
    {
        var widthAxis = Vector3.Cross(b-a, eye).normalized*width;
        Quad(a-widthAxis,a+widthAxis,b+widthAxis,b-widthAxis,tint,opacity*fade,opacity);
    }

    static Vector3 Axis(Vector3 x, Vector3 y, float t) => Cos(t) * x + Sin(t) * y;
    static float Rise(float f, float a, float b) => SmoothStep(0, 1, InverseLerp(a, b, f));
    static float Window(float f, float a, float b, float c, float d) => Rise(f,a,b) * (1 - Rise(f,c,d));

    void Arc(Vector3 p, Vector3 x, Vector3 y, float r, float w, Color c, float level, float angle, float span, int segments)
    {
        Vector3 prev = Axis(x,y,angle);
        for (int i = 1; i <= segments; i++)
        {
            var next = Axis(x,y,angle + span*i/segments);
            Quad(p+prev*(r-w),p+prev*(r+w),p+next*(r+w),p+next*(r-w),c,level,level);
            prev = next;
        }
    }

    void Dial(Vector3 p, Vector3 x, Vector3 y, float r, float spin, float a, bool ward = false, bool small = false)
    {
        if (a < .01f) return;
        float w = small ? .009f : .015f;
        int steps = small ? 24 : 64;
        Arc(p,x,y,r,w,Gold,.98f*a,0,PI*2,steps);
        Arc(p,x,y,r*.79f,w*.78f,ward ? Blue : Ivory,a*.84f,0,PI*2,steps);
        for (int i = 0; i < (small ? 12 : 48); i++)
        {
            float t = spin*.32f + i * PI / (small ? 6 : 24);
            var axis = Axis(x,y,t);
            bool major = i % (small ? 3 : 4) == 0;
            Wire(p+axis*(r*(major ? .805f : .88f)),p+axis*r*.97f,major?w*.91f:w*.57f,
                major ? Ivory : Gold, a*(major?.97f:.58f));
        }
        if (small) return;
        for(int i=0;i<4;i++)
        {
            float t = spin + i*PI*.5f;
            var axis = Axis(x,y,t);
            Arc(p,x,y,r*.93f,.022f,ward ? Silver : Gold,a*1.02f,t+.21f,.86f,12);
            Wire(p+axis*r*.19f,p+axis*r*.75f,.008f,ward ? Blue : Gold,a*.65f,.18f);
            Light(p+axis*r,.079f,Ivory,a*.83f,1.5f);
        }
        Wire(p-Axis(x,y,spin)*r*.14f,p+Axis(x,y,spin)*r*.68f,.018f,Ivory,a*.96f);
        Wire(p,p+Axis(x,y,-spin*2.6f)*r*.51f,.013f,ward ? Silver : Gold,a*.78f);
    }

    void Needle(Vector3 start, Vector3 end, float width, float a, Color c)
    {
        var normal=Vector3.Cross(end-start,eye).normalized*width;
        Quad(start-normal,start+normal,end+normal,end-normal,c,a,a,2);
        Light(start+(end-start)*.21f,width*3,Ivory,a*.78f,1.14f);
    }

    // 긴 쪽이 북쪽을 향하는 나침반 별. 칼끝, 잠금쇠와 결계에 같은 문양을 쓴다.
    void Compass(Vector3 center, float radius, float angle, Color tint, float energy)
    {
        if (energy < .01f) return;
        for (int i = 0; i < 4; i++)
        {
            var axis = Axis(right, up, angle + i * PI * .5f);
            var delta = radius * (i % 2 == 0 ? .73f : 1);
            Needle(center - axis * (delta * .15f), center + axis * delta, .14f * radius, energy, tint);
        }
        Light(center, radius * 1.72f, tint, .86f * energy, 1.14f);
    }

    void Conduit(Vector3 a, Vector3 b, Color tint, float amount, float energy)
    {
        if (energy < .01f) return;
        var front = Vector3.Lerp(a, b, amount);
        Wire(a, front, .045f, tint, energy * .28f, .04f);
        Wire(a, front, .013f, Ivory, energy, .08f);
        Light(front, .155f, tint, energy, 1.47f);
    }

    // 세 발을 따로 장전하고, 궤적의 남은 구간만 명중 뒤에도 짧게 흘려보낸다.
    static Vector3 PathPoint(Vector3 origin, Vector3 goal, Vector3 bend, float t)
        => Vector3.Lerp(origin, goal, t) + bend * (4 * t * (1 - t));

    void FlightTrail(Vector3 origin, Vector3 goal, Vector3 bend, Color tint, float t, float a)
    {
        float span = Min(t, .56f);
        if (span < .001f || a < .01f) return;
        var prev = PathPoint(origin, goal, bend, t);
        for (int j = 1; j <= 10; j++)
        {
            float u = j * .1f;
            var p = PathPoint(origin, goal, bend, t - span * u);
            float level = a * (1 - u * .94f);
            Wire(p, prev, .020f * (1 - .66f * u), tint, level * 1.15f, .87f);
            Wire(p, prev, .072f * (1 - .76f * u), tint, level * .38f, .84f);
            prev = p;
        }
    }

    void Volley(Vector3 goal, Vector3 grip, Vector3 tip, float f, bool reduced)
    {
        if (f < 6 || f >= 46) return;
        float prime = Window(f, 6, 15, 24, 32);
        Conduit(grip, tip, Silver, Rise(f, 7, 20), prime);
        for (int i = 0; i < 3; i++)
        {
            float release = 25 + i * 3;
            float load = Rise(f, 8 + i * 5, 13 + i * 5);
            if (load <= .01f) continue;
            var origin = root.position + side * (i == 0 ? .38f : i == 1 ? -.17f : -.24f)
                + forward * (i == 0 ? -.49f : i == 1 ? -.23f : .35f) + Up * (i == 1 ? 2.06f : 1.61f);
            origin -= (1 - load) * (.19f * forward + .14f * Up);
            var aim = (goal - origin).normalized;
            var hub = origin - aim * .21f;
            var tint = i == 1 ? Ivory : Silver;
            var wake = i == 1 ? Gold : Blue;
            float latch = load * (1 - Rise(f, release, release + 5));
            float launch = Window(f, release - 2, release, release + 1, release + 6);
            if (latch > .01f)
            {
                float spin = .19f * (release - f);
                Dial(hub, side, Up, .154f * load, spin, .94f * latch, true, true);
                Light(hub, .28f, wake, latch * .83f + launch);
                if (!reduced)
                {
                    var fan = Axis(side, Up, spin * .72f);
                    for (int sign = -1; sign <= 1; sign += 2)
                        Needle(hub + fan * (.10f * sign), hub + fan * (.227f * sign), .023f, latch, tint);
                    Compass(hub, .149f, spin, tint, launch);
                }
            }
            float t = Pow(InverseLerp(release, 39, f), 1.34f);
            var bend = right * ((1 - i) * .37f) + up * (i == 1 ? .39f : i == 0 ? -.22f : .12f);
            var head = PathPoint(origin, goal, bend, t);
            float tail = 1 - Rise(f, 38, 45);
            if (!reduced)
            {
                FlightTrail(origin, goal, bend, wake, t, tail);
                for (int j = 0; j < 8; j++)
                {
                    float u = (j + 1) * .099f;
                    if (t < u) continue;
                    float age = t - u + Max(0, f - 39) * .11f;
                    var dust = PathPoint(origin, goal, bend, u)
                        + Axis(right, up, j * 2.4f + i) * (.042f + age * .19f);
                    Light(dust, .046f, j % 3 == 0 ? Ivory : tint, (1 - Rise(age, .06f, .68f)) * tail);
                }
            }
            if (f >= 39) continue;
            var tangent = (goal - origin + bend * (4 - 8 * t)).normalized;
            var front = head + tangent * (.24f * (1 - t));
            var heel = front - tangent * (.46f * load);
            Needle(heel, front, .038f, load, tint);
            Light(front, .147f, tint, load, .98f);
            if (reduced) continue;
            var fin = Vector3.Cross(tangent, eye).normalized * (.061f * load);
            var basePoint = heel + tangent * (.147f * load);
            Needle(basePoint, heel + fin, .014f, load, Gold);
            Needle(basePoint, heel - fin, .014f, load, Gold);
        }
    }

    BattleGroundMarker marker;
    Transform spireTarget;
    Vector3? spireCenter;
    Vector2 slope;

    internal void TrackSpire(BattleGroundMarker ground, Transform target)
    {
        marker = ground;
        spireTarget = target;
        spireCenter = null;
        slope = default;
    }

    void Spire(Vector3 goal, Vector3 palm, float f, bool reduced)
    {
        float a = Window(f, 8, 20, 32, 45);
        if (a < .01f) return;
        if (marker != null && marker.TryFootprint(spireTarget, out var center, out var tilt))
        {
            spireCenter = center;
            slope = tilt;
        }
        var baseY = root.position.y + .041f;
        var foot = spireCenter ?? new Vector3(goal.x, baseY, goal.z);
        var across = Vector3.ProjectOnPlane(right, Up).normalized;
        var toward = Vector3.Cross(Up, across);
        // 원의 높이만 지면에 맞추고 칼날의 각도와 길이는 유지한다.
        var x = across + Up * (across.x * slope.x + across.z * slope.y);
        var z = toward + Up * (toward.x * slope.x + toward.z * slope.y);
        float open = Rise(f, 9, 22);
        float fire = Rise(f, 22, 28);
        float spin = -1.86f * (1 - open) + .52f * fire;
        // 원형 눈금과 파동의 반경만 넓힌다. 칼날은 원래의 간격과 높이로 솟는다.
        const float ringScale = 1.5f;
        float radius = (.26f + .30f * open - .056f * fire) * ringScale;
        Dial(foot, x, z, radius, spin, a, true);
        Light(foot, .52f, Blue, a);
        if (!reduced)
        {
            float pulse = Window(f, 22, 27, 29, 38);
            for (int i = 0; i < 6; i++)
            {
                float v = i * PI / 3 - spin;
                var radial = Axis(x, z, v);
                var hinge = foot + radial * radius;
                var spike = foot + radial * (radius + .127f * open);
                Needle(hinge, spike, .031f, a, Gold);
                Light(spike, .10f, Ivory, a * .8f, 1);
                Arc(foot, x, z, radius * .68f, .046f, Blue, .93f * a, v, .89f, 8);
                Arc(foot + Up * (.16f * fire), x, z, radius + .14f * fire * ringScale,
                    .018f, Silver, pulse, v, .73f, 8);
            }
        }
        // 검끝은 28프레임에 닿고, 양옆의 칼날은 적 윤곽을 따라 위로 빠진다.
        for (int i = -1; i <= 1; i++)
        {
            float t = f - (i == 0 ? 23 : 21.9f);
            if (t <= 0 || t >= 17) continue;
            var origin = foot + across * (.347f * i) + toward * (i == 0 ? .19f : .032f);
            float lift = Rise(t, 0, i == 0 ? 5 : 6.1f);
            float fade = 1 - Rise(t, 6, 16);
            var axis = Up + across * (i * .195f);
            float height = i == 0 ? Clamp(goal.y - baseY + .44f, 1.05f, 1.68f) : 1.27f;
            var tip = origin + axis * (height * lift + .26f * (1 - fade));
            var heel = Vector3.Lerp(tip, origin, fade);
            var color = i == 0 ? Ivory : Silver;
            var glow = i == 0 ? Gold : Blue;
            Needle(heel, tip, .057f, fade, color);
            Wire(heel, tip, .108f, glow, .46f * fade, .53f);
            Light(origin, .235f, glow, fade, 1.25f);
            Light(tip, .122f, color, fade, 1.5f);
            if (reduced) continue;
            for (int j = 0; j < 7; j++)
            {
                float u = Clamp01((t - j * .63f) / (9 + j % 4));
                if (u <= 0 || u >= 1) continue;
                var mote = origin + across * (Sin(3.84f * j + i) * (.12f + u * .19f))
                    + axis * u * (.64f + .157f * j);
                Wire(mote - axis * .092f, mote, .009f, j % 2 == 0 ? Ivory : color, Sin(PI * u), .03f);
                Light(mote, .037f, color, Sin(PI * u));
            }
        }
        Compass(palm + eye * .052f, .132f, spin * .5f, Silver, Window(f, 9, 18, 26, 37));
    }

    void Swing(Vector3 grip, Vector3 end, float f)
    {
        if (f<29.5f||f>43) { count=0; return; }
        if(count==0 || (end-bladeTip[0]).sqrMagnitude > .00001f)
        {
            count=Min(count+1,bladeTip.Length);
            for(int i=count-1;i>=1;i--) { bladeTip[i]=bladeTip[i-1]; bladeBase[i]=bladeBase[i-1];sampleTime[i]=sampleTime[i-1]; }
            bladeTip[0]=end;bladeBase[0]=grip;sampleTime[0]=tick;
        }
        float w=Window(f,29.5f,32,37.2f,42.5f);
        float Last(int n) => (1 - Rise(tick-sampleTime[n],0,.112f))*w*Rise(f,29,32);
        for(int i=1;i<count;i++)
        {
            Vector3 h0=bladeBase[i],h1=bladeBase[i-1];
            float a=Last(i),b=Last(i-1);
            if(b<.01f) break;
            Vector3 d0=bladeTip[i]-h0,d1=bladeTip[i-1]-h1;
            int pieces = Clamp(CeilToInt(Vector3.Angle(d0,d1)/7),1,16);
            Vector3 prev=h0,dir=d0;
            for(int j=1;j<=pieces;j++)
            {
                float t=(float)j/pieces;
                Vector3 h=Vector3.Lerp(h0,h1,t),d=Vector3.Slerp(d0,d1,t);
                Quad(prev+dir*.12f,prev+dir*1.11f,h+d*1.11f,h+d*.12f,Gold,
                    Lerp(a,b,(j-1f)/pieces),Lerp(a,b,t),3);
                prev=h;dir=d;
            }
        }
        Light(end,.125f,Ivory,.86f*w,1.35f);
    }

    // 검에 모인 빛을 여섯 장의 보호판으로 펼친 뒤 금빛 걸쇠를 닫는다.
    void Fortify(Vector3 grip, Vector3 tip, Vector3 core, float t, bool reduced)
    {
        float glint = Window(t, .08f, .34f, .42f, .61f);
        var blade = Vector3.Lerp(grip, tip, .08f + .70f * Rise(t, .22f, .50f));
        Light(core + eye * .12f, .21f, Ivory, glint * .93f, 1.6f);
        Light(blade, .155f, Silver, glint, 1.25f);
        Wire(grip, blade, .014f, Ivory, glint, .22f);
        if (t <= .38f || t >= .99f) return;

        float open = Rise(t, .38f, .62f);
        float latch = Rise(t, .56f, .69f);
        float fade = 1 - Rise(t, .73f, .99f);
        float a = open * fade;
        var center = root.position + Up * (.81f + .15f * open + .09f * (1 - fade));
        float radius = .40f + .35f * open - .072f * latch;
        float turn = reduced ? 0 : -.57f * (1 - open) + .12f * (1 - latch);
        float height = .48f * open * (.65f + .35f * fade);

        for (int i = 0; i < 6; i++)
        {
            float angle = i * PI / 3 + turn;
            var axis = Axis(forward, side, angle);
            var tangent = Vector3.Cross(Up, axis);
            var p = center + axis * radius;
            float facing = Clamp01(Vector3.Dot(axis, eye) + .35f);
            float level = a * (.56f + .44f * facing);
            var edge = p + Up * height;
            var point = p - Up * (1.16f * height);
            for (int j = -1; j <= 1; j += 2)
            {
                var shoulder = p + tangent * (j * .41f * radius) - axis * .054f + Up * (.71f * height);
                var hip = shoulder - Up * (1.31f * height);
                Quad(edge, shoulder, hip, point, Blue, level * .18f, level * .085f);
                Wire(shoulder, edge, .014f, Silver, level * .92f, .56f);
                Wire(shoulder, hip, .011f, Blue, level * .74f);
                Wire(hip, point, .013f, Gold, level, .48f);
                Wire(p + tangent * (j * .065f), p + Up * .13f, .009f, Ivory, level * latch);
                Wire(p + tangent * (j * .065f), p - Up * .13f, .009f, Gold, level * latch);
            }
            float lockLight = Window(t, .54f, .63f, .66f, .80f);
            Light(p, .124f, Ivory, level * (.35f + lockLight), 1.4f);
            if (!reduced)
            {
                Compass(edge, .074f, .785f * (1 - latch), Silver, level * latch);
                Wire(edge, point, .068f, Blue, level * .32f, .21f);
            }
            Arc(center - Up * height * .84f, forward, side, radius + .025f, .013f,
                Gold, a * .74f, angle - .39f, .78f, 8);
            if (reduced) continue;
            for (int j = 0; j < 3; j++)
            {
                float phase = (i * 5 + j * 7) % 13 / 13f;
                float u = Rise(t, .54f + .11f * phase, .91f + .08f * phase);
                var mote = p + axis * (.18f * u) + tangent * (.49f * (phase - .5f))
                    + Up * (-.30f + u * (.65f + .34f * phase));
                Wire(mote - Up * .06f, mote, .008f, j == 1 ? Ivory : Silver, Sin(PI * u) * fade, .04f);
            }
        }
    }

    void Sparks(float t)
    {
        var p=hit+eye*.095f;
        var tint=deflect?Silver:Ivory;
        float a=Exp(-t*22);
        Light(p,.367f,tint,1.07f*a,1.31f);
        Wire(p-right*.255f-up*.064f,p+right*.255f+up*.064f,.021f,tint,a*1.15f);
        for(int i=0;i<(deflect?19:27);i++)
        {
            float ang=2.39996f*i+serial*.753f;
            float r=Repeat(i*.618f+serial*.234f,1);
            float life=.106f+.24f*r;
            if(t>life) continue;
            var vel=(Axis(right,up,ang)*(.78f+r*1.84f)+direction*(deflect?1.15f:.82f)+Up*.39f);
            float time=(1-Exp(-t*3.8f))*.263f;
            Vector3 q=p+vel*time-Up*(t*t*2.75f);
            float strength=(1-Rise(t,.014f,life))*(.78f+.22f*Cos(66*t+ang));
            Wire(q-vel*Lerp(.009f,.041f,r)*strength,q,.0052f+r*.0044f,
                i%4==0?Silver:tint,strength*1.29f,.02f);
            if(i%3==0)Light(q,.033f,tint,strength);
        }
    }

    internal void Draw(float dt, bool reduced, Vector3 grip, Vector3 tip, Vector3 palm, Vector3 chest,
        Vector3 goal, float f, Move action, float shieldOpen)
    {
        if (!View) View = Camera.main;
        if (!View) return;
        var tr=View.transform;
        right=tr.right; up=tr.up; eye=-tr.forward;
        side=root.right;forward=root.forward;toLocal=root.worldToLocalMatrix;
        vertices.Clear();colors.Clear();indices.Clear();uv.Clear();
        tick+=dt;
        Light(chest+forward*.087f+eye*.042f,.092f,Gold,.74f,1.04f);
        if(action==Move.Wake && !reduced)
        {
            float light = Window(f, 26, 32, 34, 45);
            Conduit(grip, tip, Ivory, Rise(f, 26, 41), light);
            Compass(tip, .094f, .57f, Silver, Window(f, 35, 39, 40, 49));
        }
        if (action == Move.Victory && !reduced)
        {
            float lockIn = Rise(f, 19, 39);
            Conduit(tip, grip, Silver, lockIn, Window(f, 14, 23, 35, 44) * .68f);
            Compass(chest + forward * .158f, .11f, 1 - lockIn, Ivory, Window(f, 34, 41, 44, 60));
        }
        // 갑옷의 별, 방어, 버프는 장비색을 유지한다.
        attackLight = true;
        if(action==Move.Cut && !reduced) Swing(grip,tip,f);
        if(action==Move.Volley)
        {
            Volley(goal, grip, tip, f, reduced);
            Light(palm,.131f,Blue,Window(f,16,23,28,35));
        }
        if(action==Move.Spire)
        {
            Spire(goal, palm, f, reduced);
            Light(palm,.114f,Silver,Window(f,12,23,29,39),1.41f);
        }
        attackLight = false;
        if (action == Move.Fortify) Fortify(grip, tip, chest, f, reduced);
        if (action == Move.Shield && shieldOpen > .001f)
        {
            float ring = Rise(shieldOpen, .08f, 1);
            Dial(palm + forward * .021f, side, Up, .426f * Sqrt(ring),
                .62f + .16f * (1 - ring), .94f * ring, true);
            Light(palm, .247f, Blue, (.75f + .38f * (1 - ring)) * shieldOpen, 1.02f);
            if (!reduced && deflect && hitAge < .16f)
            {
                float u = Rise(hitAge, 0, .16f);
                for (int i = 0; i < 4; i++)
                    Arc(palm, side, Up, .26f + .29f * u, .025f, Silver,
                        ring * (1 - u), i * PI * .5f + u * .42f, 1.15f, 10);
            }
        }
        if(action==Move.Charge)
        {
            float a=Window(f,7,20,39,53);
            Dial(root.position+Up*.035f,side,forward,.446f*a,tick*.94f,.72f*a);
            Light(palm,.231f,Ivory,a,1.22f);
            if (!reduced)
            {
                Compass(palm + Up * .13f, .136f, .73f * (1 - Rise(f, 15, 29)), Ivory, a);
                Conduit(grip, tip, Gold, Rise(f, 23, 38), Window(f, 19, 32, 39, 52));
            }
            if(!reduced) for(int i=0;i<24;i++)
            {
                float t=(f-10-(i%12))/24;
                if(t<=0 || t>=1)continue;
                var pos=root.position+Axis(side,forward,2.4f*i+.91f*t)*(.39f-.21f*t)+Up*t*1.32f;
                Wire(pos-Up*.079f,pos,.008f,i%3==0?Blue:Gold,Sin(PI*t),.03f);
            }
        }
        if (hitAge < .36f)
        {
            attackLight = !deflect;
            if (!reduced) Sparks(hitAge);
            attackLight = false;
            hitAge+=dt;
        }
        mesh.Clear();
        mesh.SetVertices(vertices);mesh.SetColors(colors);mesh.SetUVs(0,uv);
        mesh.SetTriangles(indices,0,true);
        renderer.enabled=vertices.Count>0;
    }
}
