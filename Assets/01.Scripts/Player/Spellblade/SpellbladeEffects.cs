using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// 3번 캐릭터 전용이다. 판정은 기존 애니메이션 이벤트가 담당하고 이 컴포넌트는 무기 연출과 효과음을 맞춘다.
[RequireComponent(typeof(SpellbladeActor))]
public sealed class SpellbladeEffects : MonoBehaviour
{
    public enum Finish { Steel, Amber, Moon }
    public Finish finish;
    public Material lightMaterial;
    public ParticleSystem ice, blue, gold;
    public GameObject orb;
    public enum Action { None, Blade, Arrow, Spell, Charge }

    readonly List<Vector3> vertices = new List<Vector3>(768);
    readonly List<Vector3> uv = new List<Vector3>(768);
    readonly List<Color> colors = new List<Color>(768);
    readonly List<int> indices = new List<int>(1536);
    struct Trace { public Vector3 hilt, axis; public float time; }
    readonly List<Trace> trail = new List<Trace>(36);
    Mesh mesh;
    MeshRenderer display;
    SpellbladeActor rig;
    PlayerAnimation owner;
    Transform palm;
    Action last;
    float previous;
    Vector3 from, side, forward, target;
    Color edge, core;
    ParticleSystem burst;
    ParticleSystem[] impacts;
    ParticleSystem[] orbParts;
    GameObject mote;
    bool struck;
    GameLab.UI.UiRoot ui;
    int lastPose;
    static readonly int GuardHit = Animator.StringToHash("GuardHit");
    static readonly int GuardBreak = Animator.StringToHash("GuardBreak");

    // 완전 방어와 부분 방어는 피격 시점에만 재생한다. 방어를 걸 때는 펼친 왼손에 작은 섬광만 남긴다.
    [SerializeField] ParticleSystem fullGuard, partialGuard;
    Ward held, broken, glint, activeGuard;
    float barrierStart = float.NegativeInfinity;
    bool cracked;

    // 055 검의 은색 날과 활의 푸른 상감을 기준으로 맞춘다.
    static readonly Color SteelEdge = new Color(.26f, .595f, 1f);
    static readonly Color Silver = new Color(.83f, .929f, 1f);
    internal static Color ContactLight => Color.Lerp(SteelEdge, Silver, .56f);

    // 복제한 파티클의 밝기와 투명도 곡선은 살리고 원본에 남아 있는 색조만 바꾼다.
    static Color Tone(Color source, Color hue)
    {
        Color result = hue * source.maxColorComponent;
        result.a = source.a;
        return result;
    }

    static void TintWard(ParticleSystem part, Color hue)
    {
        var life = part.colorOverLifetime;
        if (!life.enabled || life.color.mode != ParticleSystemGradientMode.Gradient) return;
        var curve = life.color.gradient;
        var keys = curve.colorKeys;
        for (int i=0; i<keys.Length; ++i)
            keys[i].color = Tone(keys[i].color, hue);
        var result = new Gradient { mode = curve.mode };
        result.SetKeys(keys,curve.alphaKeys);
        life.color = result;
    }

    // 발밑의 파동과 별가루는 입자색 외에 재질의 발광 그라데이션도 사용한다.
    // 장착한 방어막에만 적용하고 공유 재질과 파괴용 이펙트는 유지한다.
    static void TintWardBase(ParticleSystem part, MaterialPropertyBlock colors)
    {
        if (!part.TryGetComponent<ParticleSystemRenderer>(out var view)) return;
        var source = view.sharedMaterial;
        if (!source || !source.HasProperty("_WhiteColor")) return;
        view.GetPropertyBlock(colors);
        colors.SetColor("_WhiteColor", Tone(source.GetColor("_WhiteColor"), Silver));
        colors.SetColor("_MidColor", Tone(source.GetColor("_MidColor"), SteelEdge));
        colors.SetColor("_LastColor", Tone(source.GetColor("_LastColor"), new Color(.14f,.38f,.86f)));
        view.SetPropertyBlock(colors);
    }

    sealed class Ward
    {
        readonly ParticleSystem root;
        readonly ParticleSystem[] parts;
        ParticleSystem.Particle[] buffer;
        float clock, opacity;

        public Ward(ParticleSystem source, Transform owner, bool partial = false, bool spark = false)
        {
            root = Instantiate(source, owner);
            root.gameObject.SetActive(false);
            parts = root.GetComponentsInChildren<ParticleSystem>(true);
            var colors = partial ? null : new MaterialPropertyBlock();
            foreach (var p in parts)
            {
                Configure(p);
                var main = p.main;
                main.stopAction = ParticleSystemStopAction.None;
                var label = p.name;
                if (label == "Sphere_Warp" || label == "FX_Shield_Paladin_Main_Noise_01_M" ||
                    (spark && label != "Ring" && label != "Halo" && label != "Small_Particles" && label != "Stardust"))
                {
                    var em = p.emission;
                    em.enabled = false;
                    continue;
                }
                if (main.startColor.mode != ParticleSystemGradientMode.Color) continue;
                var c = main.startColor.color;
                float a = c.a;
                if (label.Contains("Fuzz") || label.Contains("Smoke") || label == "Dark_Circle") a *= .43f;
                if (label == "Shield_Quick") a *= .55f;
                if (label == "Shield") a *= .85f;
                if (partial && label.StartsWith("FX_Shield_Paladin_Main_"))
                    a *= main.startLifetime.constant <= 1f ? .53f : .79f;
                bool fleck = label == "Small_Particles" || label.StartsWith("Stardust") ||
                    label.Contains("Flecks") || label.Contains("StarDust");
                bool outline = label == "Ring" || label == "Shield_Details";
                Color hue = partial ? Color.Lerp(SteelEdge,Silver,.22f) : Color.Lerp(SteelEdge,Silver,.65f);
                if (fleck || outline) hue = partial || spark ? Silver : ContactLight;
                // 바닥 파동의 발광이 검과 부츠보다 밝아지지 않게 한다.
                if (!partial && label == "Shield_Details") a *= .62f;
                if (!partial && (fleck || outline || p.transform.localPosition.y < -.4f))
                    TintWardBase(p, colors);
                TintWard(p, hue);
                c = Tone(c, Color.white);
                c.a = a;
                main.startColor = c;
            }
        }

        public void Hide()
        {
            if (root && root.gameObject.activeSelf) root.gameObject.SetActive(false);
        }

        public void Show(Vector3 point, float radius, float time, float fade)
        {
            bool start = !root.gameObject.activeSelf || time < clock;
            root.transform.position = point;
            root.transform.localScale = Vector3.one * (radius / Mathf.Max(.01f,root.transform.parent.lossyScale.y));
            if (start)
            {
                root.gameObject.SetActive(true);
                clock = 0;
                opacity = 1;
            }
            root.Simulate(time - clock, true, start, false);
            clock = time;
            if (fade >= opacity) return;
            // 원본의 크기·밝기 곡선을 유지하면서 방어 직후 잔광만 짧게 줄인다.
            if (opacity >= 1) root.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            foreach (var p in parts)
            {
                if (p.particleCount == 0) continue;
                if (buffer == null || buffer.Length < p.particleCount)
                    buffer = new ParticleSystem.Particle[Mathf.NextPowerOfTwo(Mathf.Max(64,p.particleCount))];
                int count = p.GetParticles(buffer);
                for (int i=0; i<count; i++)
                {
                    var tint = buffer[i].startColor;
                    tint.a = (byte)Mathf.RoundToInt(tint.a * fade / Mathf.Max(.0001f,opacity));
                    buffer[i].startColor = tint;
                }
                p.SetParticles(buffer,count);
            }
            opacity = fade;
        }
    }

    internal bool TryPlayBarrier(bool tookDamage)
    {
        var hit = tookDamage ? broken : held;
        if (!isActiveAndEnabled || hit == null) return false;
        activeGuard?.Hide();
        activeGuard = hit;
        cracked = tookDamage;
        barrierStart = Time.time;
        return true;
    }

    internal void UpdateBarrier(bool usingShield, float phase)
    {
        if (usingShield && phase > .321f && phase < .824f && activeGuard == null)
        {
            float t = Mathf.InverseLerp(.321f, .824f, phase);
            glint?.Show(rig.leftGrip.position + transform.forward*.066f, .208f, .017f + .70f*t,
                1 - Mathf.SmoothStep(0,1,Mathf.InverseLerp(.46f,1,t)));
        }
        else glint?.Hide();
        if (activeGuard == null) return;
        float age = Time.time - barrierStart;
        float hold = cracked ? .138f : .20f;
        float tail = cracked ? .205f : .245f;
        if (age >= hold + tail)
        {
            activeGuard.Hide();
            activeGuard = null;
            return;
        }
        float open = Mathf.SmoothStep(0,1,age/.097f);
        float settle = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.097f,hold,age));
        float alpha = 1 - Mathf.SmoothStep(0,1,(age-hold)/tail);
        float radius = .695f * (.935f + .098f*open - .033f*settle);
        activeGuard.Show(transform.position + transform.forward*.16f + Vector3.up*1.017f,
            radius * .91f, .081f + age*1.63f + .09f*open, alpha * (cracked ? .76f : .79f));
    }

    GameLab.UI.BattleItemCue.ItemSounds Sounds()
    {
        if (!ui) ui = FindFirstObjectByType<GameLab.UI.UiRoot>();
        return ui && ui.style && ui.style.sounds ? ui.style.sounds.items : null;
    }

    internal void Reaction(int pose)
    {
        if (lastPose == pose) return;
        lastPose = pose;
        if (pose != GuardHit && pose != GuardBreak) return;
        var sound = Sounds();
        if (sound == null) return;
        ui.PlayAccent(pose == GuardHit ? sound.steel : sound.buckler, .6f);
    }

    void Accent(Action kind, float t)
    {
        bool Crossed(float at) => previous < at && t >= at;
        if (kind == Action.Arrow)
        {
            bool store = Crossed(.455f / SpellbladeActor.ShotSeconds);
            if (!store && !Crossed(2.19f / SpellbladeActor.ShotSeconds)) return;
            // 연사 중에는 이미 활을 들고 있어 걸쇠를 다시 열지 않는다.
            if (store && owner && owner.Combo && owner.Combo.Index > 0) return;
            var sound = Sounds();
            if (sound != null) ui.PlayAccent(store ? sound.latch : sound.silver, store ? .31f : .24f);
        }
        else if (kind == Action.Spell && Crossed(SpellbladeActor.MagicImpact))
        {
            var sound = Sounds();
            if (sound != null)
            {
                var arc = owner && owner.Combo ? owner.Combo.Voice("arc", sound.arc) : sound.arc;
                ui.PlayAccent(arc, .52f);
            }
        }
        else if (kind == Action.Charge && Crossed(.43f))
        {
            var sound = Sounds();
            if (sound != null) ui.PlayAccent(sound.gleam, .34f);
        }
    }

    void Awake()
    {
        rig = GetComponent<SpellbladeActor>();
        owner = GetComponentInParent<PlayerAnimation>();
        palm = GetComponent<Animator>().GetBoneTransform(HumanBodyBones.LeftMiddleProximal);
        var layer = new GameObject("Spellblade light");
        layer.transform.SetParent(transform, false);
        mesh = new Mesh { name = "Spellblade strokes" };
        mesh.MarkDynamic();
        layer.AddComponent<MeshFilter>().sharedMesh = mesh;
        display = layer.AddComponent<MeshRenderer>();
        display.shadowCastingMode = ShadowCastingMode.Off;
        display.receiveShadows = false;
        display.lightProbeUsage = LightProbeUsage.Off;
        display.reflectionProbeUsage = ReflectionProbeUsage.Off;
        display.sharedMaterial = lightMaterial;
        display.enabled = false;
        if (fullGuard)
        {
            held = new Ward(fullGuard, transform);
            glint = new Ward(fullGuard, transform, spark: true);
        }
        if (partialGuard) broken = new Ward(partialGuard, transform, partial: true);
        impacts = new[] { Copy(ice), Copy(gold), Copy(blue) };
        PrepareImpact(impacts[(int)finish]);
        if (orb)
        {
            mote = Instantiate(orb, transform);
            mote.SetActive(false);
            orbParts = mote.GetComponentsInChildren<ParticleSystem>(true);
            foreach (var part in orbParts) Configure(part);
        }
    }

    // 첫 명중 때 파티클 재질을 읽느라 렌더링이 멈추지 않도록 출발 시 선택한 효과만 준비한다.
    static void PrepareImpact(ParticleSystem effect)
    {
        if (!effect) return;
        foreach (var part in effect.GetComponentsInChildren<ParticleSystem>(true))
        {
            if (!part.emission.enabled || !part.TryGetComponent<ParticleSystemRenderer>(out var renderer)) continue;
            var material = renderer.sharedMaterial;
            if (material && material.shader) _ = material.mainTexture;
        }
    }

    static void Configure(ParticleSystem part)
    {
        part.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = part.main;
        main.playOnAwake = false;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
    }

    ParticleSystem Copy(ParticleSystem source)
    {
        if (!source) return null;
        var result = Instantiate(source, transform);
        result.gameObject.SetActive(false);
        foreach (var part in result.GetComponentsInChildren<ParticleSystem>(true))
        {
            Configure(part);
            if (source == ice)
            {
                var settings = part.main;
                var tint = settings.startColor;
                if (tint.mode == ParticleSystemGradientMode.TwoColors)
                    settings.startColor = new ParticleSystem.MinMaxGradient(
                        Tone(tint.colorMin, SteelEdge), Tone(tint.colorMax, Silver));
                else if (tint.mode == ParticleSystemGradientMode.Color)
                    settings.startColor = Tone(tint.color, Silver);
            }
            // 표적을 가리는 배경과 잔류 표식은 제외한다.
            if (part.name.StartsWith("DarkBackground") || part.name == "Mark" ||
                (part == result && source == ice))
            {
                var emission = part.emission;
                emission.enabled = false;
            }
        }
        return result;
    }

    void OnDestroy() { if (mesh) Destroy(mesh); }
    void OnDisable()
    {
        activeGuard?.Hide();
        activeGuard = null;
        glint?.Hide();
        ResetStroke();
    }

    void ResetStroke()
    {
        if (display) display.enabled = false;
        if (burst) burst.gameObject.SetActive(false);
        if (mote) mote.SetActive(false);
        burst = null;
        struck = false;
        trail.Clear();
        last = Action.None;
    }

    void Point(Vector3 p, float x, float y, int mode, Color tint, float opacity)
    {
        vertices.Add(transform.InverseTransformPoint(p));
        uv.Add(new Vector3(x, y, mode));
        tint.a = Mathf.Clamp01(opacity);
        colors.Add(tint);
    }

    void Join()
    {
        int n = vertices.Count - 4;
        indices.Add(n); indices.Add(n+1); indices.Add(n+2);
        indices.Add(n+1); indices.Add(n+3); indices.Add(n+2);
    }

    void Strip(Vector3 start, Vector3 end, Vector3 half, Color tint, float alpha, int mode = 2)
    {
        if (alpha <= .001f) return;
        Point(start-half,0,0,mode,tint,alpha);
        Point(start+half,0,1,mode,tint,alpha);
        Point(end-half,1,0,mode,tint,alpha);
        Point(end+half,1,1,mode,tint,alpha);
        Join();
    }

    void Line(Vector3 start, Vector3 end, float width, Color tint, float alpha)
    {
        var axis = end-start;
        var half = Vector3.Cross(axis, Vector3.up);
        if (half.sqrMagnitude < .00001f) half = Vector3.Cross(axis, side);
        Strip(start,end,half.normalized*width,tint,alpha);
        Strip(start,end,Vector3.Cross(axis,half).normalized*width,tint,alpha*.78f);
    }

    void Flare(Vector3 p, float radius, Color tint, float alpha)
    {
        var offset = side*radius;
        Strip(p-offset,p+offset,Vector3.up*radius,tint,alpha,1);
        Strip(p-offset,p+offset,forward*radius,tint,alpha*.82f,1);
        Strip(p-forward*radius,p+forward*radius,Vector3.up*radius,tint,alpha*.65f,1);
    }

    static float Ease(float a, float b, float t) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
    void Slash(float t)
    {
        var sword = rig.sword;
        if (t >= .237f && t < .421f)
        {
            var next = new Trace { hilt=sword.position, axis=-sword.up*sword.lossyScale.y, time=t };
            if (trail.Count == 0 || t > trail[trail.Count-1].time) trail.Add(next);
        }
        float life = finish == Finish.Amber ? .077f : .117f;
        while (trail.Count > 1 && trail[1].time < t-life) trail.RemoveAt(0);
        if (trail.Count < 2 || t > .421f+life) return;
        for (int band=0; band<(finish == Finish.Moon ? 2 : 1); band++)
        {
            int n=0;
            for (int j=1;j<trail.Count;j++)
            {
                var a=trail[j-1]; var b=trail[j];
                int samples = Mathf.Clamp(Mathf.CeilToInt(Vector3.Angle(a.axis,b.axis)/5f),1,12);
                for (int s=j==1?0:1; s<=samples; s++)
                {
                    float u=s/(float)samples;
                    float phase=Mathf.Lerp(a.time,b.time,u);
                    float age=Mathf.Clamp01(1-(t-phase)/life);
                    var h=Vector3.Lerp(a.hilt,b.hilt,u);
                    var d=Vector3.Slerp(a.axis,b.axis,u);
                    float width=band==1?.14f:finish==Finish.Amber?.35f:.86f;
                    float tip=band==1?1.22f:1.12f;
                    float gain=Ease(.237f,.287f,phase)*Ease(.421f,.378f,phase);
                    Point(h+d*(tip-width*(.24f+.76f*age)),age,0,0,edge,gain);
                    Point(h+d*tip,age,1,0,band==1?core:edge,gain);
                    if(n++ > 0) Join();
                }
            }
        }
        if(t<.421f) Flare(sword.TransformPoint(0,-1.02f,0),.19f,core,.57f*Ease(.272f,.309f,t));
    }

    void Sigil(Vector3 center,float radius,float t,float opacity)
    {
        Vector3 Circle(float angle) => center+(side*Mathf.Cos(angle)+Vector3.up*Mathf.Sin(angle))*radius;
        for(int i=0; i<4; i++)
        {
            float start=t*2.9f+i*Mathf.PI*.5f;
            for(int j=0;j<10;j++)
            {
                float p=start+j*.132f;
                Strip(Circle(p),Circle(p+.144f),(Circle(p)-center)*.047f,edge,opacity*.8f);
            }
            var at=Circle(start);
            Line(at,Vector3.LerpUnclamped(center,at,1.21f),.013f,core,opacity);
        }
    }

    // 손이 앞으로 뻗는 동안만 작은 빛이 안쪽으로 휘어 들어간다.
    void Gather(Vector3 hand, float ready)
    {
        for (int i = 0; i < 10; i++)
        {
            float phase = (i * 7 % 10) / 9f;
            float u = (ready - .24f * phase) / .76f;
            if (u <= 0f || u >= 1f) continue;

            float angle = 2.4f * i + .88f * u;
            var radial = side * Mathf.Cos(angle) + Vector3.up * Mathf.Sin(angle);
            var tangent = Vector3.Cross(forward, radial);
            var offset = radial + forward * (.32f * Mathf.Sin(i * 1.85f));
            float radius = (.43f + .085f * (i % 3)) * (1f - u * u);
            var spark = hand + offset * radius;
            var tail = spark + offset * (.035f + .12f * u) - tangent * (.1f * radius);
            float alpha = Ease(0, .23f, u) * Ease(1, .77f, u);
            Line(tail, spark, .018f, edge, .30f * alpha);
            Flare(spark, .055f + .013f * (i % 2), core, .49f * alpha);
        }
    }

    void Fly(float t, float launch, float hit, bool arrow)
    {
        Vector3 hand = arrow ? rig.arrow.TransformPoint(0,0,.765f) :
            (palm ? palm.position : rig.leftGrip.position)+forward*.075f;
        if (t < launch || previous < 0) from = hand;
        float ready=Ease(arrow?.317f:.08f,launch,t);
        if(t<launch)
        {
            if (!arrow) Gather(hand, Mathf.InverseLerp(.085f, launch, t));
            if(!arrow && finish==Finish.Moon) Sigil(hand,.315f*ready,t,ready);
            if(!arrow || finish!=Finish.Amber)
                Flare(hand,(arrow?.095f:.235f)*ready,edge,.58f*ready);
            return;
        }
        float u=Mathf.InverseLerp(launch,hit,t);
        float fade=1-Ease(hit,hit+.105f,t);
        if (fade<=0) return;
        Vector3 head = arrow && t<hit ? hand : Vector3.Lerp(from,target,u);
        Vector3 tail = Vector3.Lerp(from,head,Mathf.Clamp01(.64f*u+(1-fade)*.36f));
        float width = (arrow?.04f:.083f)*(finish==Finish.Amber?.72f:1);
        Line(tail,head,width,edge,fade*.75f);
        Line(Vector3.Lerp(tail,head,.29f),head,width*.32f,core,fade);
        if(!arrow || finish==Finish.Moon)
        {
            float spacing=(arrow?.032f:.082f)*fade;
            for(int lane=0;lane<2;lane++)
            {
                Vector3 prior=tail;
                for(int i=1;i<=12;i++)
                {
                    float a=i/12f;
                    float spin=a*6.2832f+lane*Mathf.PI+t*11;
                    var p=Vector3.Lerp(tail,head,a)+(side*Mathf.Cos(spin)+Vector3.up*Mathf.Sin(spin))*(spacing*Mathf.Sin(a*Mathf.PI));
                    Line(prior,p,width*.19f,edge,fade*.65f);
                    prior=p;
                }
            }
        }
        Flare(head,arrow?.12f:.265f,core,fade*.82f);
        if(!arrow && finish==Finish.Moon && mote && u<1)
        {
            mote.transform.SetPositionAndRotation(head,Quaternion.LookRotation(forward));
            mote.transform.localScale=Vector3.one*.21f;
            if(!mote.activeSelf) mote.SetActive(true);
            foreach(var system in orbParts) system.Simulate(.036f+u*.112f,false,true,false);
        }
    }

    void Impact(float age, Action kind)
    {
        if (age<0) return;
        if (!struck)
        {
            struck=true;
            if (mote) mote.SetActive(false);
            burst=impacts[(int)finish];
            if (burst)
            {
                burst.transform.SetPositionAndRotation(target, Quaternion.LookRotation(-forward));
                float radius=finish==Finish.Steel?.27f:finish==Finish.Amber?.112f:.167f;
                burst.transform.localScale=Vector3.one*radius*(kind==Action.Arrow?.69f:kind==Action.Spell?1.23f:1);
                burst.gameObject.SetActive(true);
            }
        }
        if (burst)
        {
            var delta = previous < 0 ? 0 : Time.deltaTime;
            bool first = age <= delta + .0001f;
            burst.Simulate(first ? .012f+age*1.4f : delta*1.4f, true, first, false);
        }
        float energy=Ease(.206f,0,age);
        if (energy<=0) return;
        var p=target-forward*.09f;
        float reach=(kind==Action.Arrow?.74f:1f)*(finish==Finish.Moon?1.16f:1);
        var axis=(side+Vector3.up*(kind==Action.Blade?.58f:-.42f)).normalized;
        float r=reach*(.67f+.11f*energy);
        Line(p-axis*r,p+axis*r,.062f*energy,core,energy);
        Flare(p,.41f*reach,edge,energy);
        int sparks=finish==Finish.Amber?11:7;
        for (int i=0; i<sparks; i++)
        {
            float phase=i*2.4f;
            var dir=(side*Mathf.Cos(phase)+Vector3.up*(Mathf.Sin(phase)+.36f)-forward*(.32f+.49f*Mathf.Sin(2*phase))).normalized;
            float dist=(.09f+.68f*(1-energy))*(.88f+.25f*Mathf.Cos(phase*2))*reach;
            var head=p+dir*dist-Vector3.up*(age*age*3.9f);
            Line(head,head+dir*(.18f*energy),.018f,core,energy);
        }
    }

    // 강화는 이동이나 타격을 일으키지 않는다. 빈손에 모인 빛이 무기까지 한 번 흐른다.
    void Charge(float t)
    {

        var center = rig.leftGrip.position;
        var weapon = rig.sword;
        var hilt = weapon.position;
        float glow = Ease(.04f,.32f,t)*Ease(.62f,.39f,t);
        var accent = Color.Lerp(edge,core,.45f);
        Flare(center,.31f,accent,.94f*glow);
        for(int i=0;i<5;i++)
        {
            float phi = 1.256637f*i + t*1.2f;
            var ray = transform.right*Mathf.Cos(phi) + Vector3.up*Mathf.Sin(phi);
            var p = center + ray*(.025f+.285f*Ease(.39f,.065f,t));
            Line(p,p+ray*.083f,.012f,core,glow);
        }
        float sweep = Ease(.34f,.73f,t);
        float energy = Ease(.29f,.42f,t)*Ease(.80f,.58f,t);
        var tip = weapon.TransformPoint(0,-1.02f,0);
        var head = Vector3.LerpUnclamped(hilt,tip,sweep);
        Line(Vector3.LerpUnclamped(hilt,tip,Mathf.Max(0,sweep-.41f)),head,.031f,core,.81f*energy);
        Line(hilt,head,.016f,edge,.77f*energy);
        Flare(head,.199f,accent,energy);
        if (energy > 0) Flare(hilt,.23f,edge,energy*.61f);
    }

    internal void Draw(Action kind,float t,float duration,float hit)
    {
        if(!display) return;
        if(last!=kind || (last!=Action.None && t<previous)) ResetStroke();
        if(kind==Action.None) return;
        if(last==Action.None)
        {
            previous=-1;
            target=rig.Target ?? transform.position+transform.forward*4+Vector3.up;
            forward=(target-transform.position-Vector3.up).normalized;
            side=Vector3.Cross(Vector3.up,forward).normalized;
            edge = finish==Finish.Steel ? SteelEdge : finish==Finish.Amber ? new Color(1f,.58f,.21f) : new Color(.23f,.39f,1.25f);
            core = finish==Finish.Steel ? Silver : Color.Lerp(edge,Color.white,.72f);
        }
        last=kind;
        Accent(kind,t);
        vertices.Clear(); indices.Clear(); colors.Clear(); uv.Clear();
        if(kind==Action.Charge) Charge(t);
        else
        {
            if(kind==Action.Blade) Slash(t);
            else Fly(t,kind==Action.Arrow?SpellbladeActor.Release:.352f,hit,kind==Action.Arrow);
            Impact((t-hit)*duration,kind);
        }
        previous=t;
        display.enabled=vertices.Count!=0;
        if(!display.enabled) return;
        mesh.Clear();
        mesh.SetVertices(vertices);
        mesh.SetUVs(0,uv);
        mesh.SetColors(colors);
        mesh.SetTriangles(indices,0);
    }
}