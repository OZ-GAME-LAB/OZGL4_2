using UnityEngine;
using OZGL4.Monsters;

[DefaultExecutionOrder(80)]
[RequireComponent(typeof(BerserkerActor))]
public sealed class BerserkerEffects : MonoBehaviour
{
    [SerializeField] GameObject groundHit, heavyHit, arcLight, arcHeavy, slash, fissure, sparks, ward, rage, ember;

    [SerializeField] Material bladeLight;
    [SerializeField] Material lavaLines, basalt;
    [SerializeField] Mesh basaltA, basaltB;
    [SerializeField] DragonVfx landing;
    [SerializeField] BerserkerSounds sounds = new();

    internal BerserkerSounds Sounds => sounds;

    static readonly Color Fire = new(1f, .255f, .048f);
    static readonly Color Gold = new(1f, .675f, .274f);
    static readonly int Normal = Animator.StringToHash("Attack"), Guard = Animator.StringToHash("GuardReady"),
        Blocked = Animator.StringToHash("GuardHit"), Break = Animator.StringToHash("GuardBreak"),
        Buff = Animator.StringToHash("Buff"),
        Lift = Animator.StringToHash("AttackMagic");

    enum Effect { Ground, Slam, Cut, Wave, Rupture, Strike, Ward, Rage, Ember }

    // 각 프리팹은 한 번만 준비한다. 공격자가 돌아가도 터진 자리와 바닥의 균열은 월드에 남는다.
    sealed class Pulse
    {
        readonly GameObject root;
        readonly ParticleSystem[] parts, waveEdges;
        ParticleSystem.Particle[] cache;
        float age, fadeAt, lifespan, opacity;
        Vector3 origin;
        Quaternion rotation;

        public Pulse(GameObject template, Transform parent, Effect type, bool molten = false)
        {
            root = Instantiate(template, parent);
            root.SetActive(false);
            foreach (var light in root.GetComponentsInChildren<Light>(true)) light.enabled = false;
            parts = root.GetComponentsInChildren<ParticleSystem>(true);
            if (type == Effect.Wave)
                waveEdges = System.Array.FindAll(parts, p => p.name.StartsWith("Slash_Demon", System.StringComparison.Ordinal));
            MaterialPropertyBlock tinting = null;
            foreach (var p in parts)
            {
                var main = p.main;
                main.playOnAwake = false;
                main.stopAction = ParticleSystemStopAction.None;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
                // 강공 프리팹의 0.5초 예고는 이미 대검의 선행 동작으로 보여 준다.
                if (type == Effect.Slam) main.startDelay = 0;
                string label = p.name;
                if (molten)
                {
                    // 왕관처럼 솟던 큰 바위는 낮은 지열 균열과 작은 파편으로 대체한다.
                    if (label.StartsWith("Ground_rock", System.StringComparison.Ordinal))
                    {
                        var emitter = p.emission;
                        emitter.enabled = false;
                        p.GetComponent<ParticleSystemRenderer>().enabled = false;
                        continue;
                    }
                    if (label.Contains("decal")) main.startSizeMultiplier *= .908f;
                    else if (label.Contains("Smoke") || label.Contains("Fuzz")) main.startSizeMultiplier *= .64f;
                    else if (label.Contains("Dust") || label.Contains("Rock")) main.startSizeMultiplier *= .65f;
                }
                // 파동은 프리팹의 투명도와 수명 곡선을 그대로 쓴다.
                if (type == Effect.Wave)
                {
                    var startColor = main.startColor;
                    if (p.emission.enabled && startColor.mode == ParticleSystemGradientMode.Color && Luminous(label))
                        main.startColor = ImpactPalette.Greatsword(startColor.color, Spark(label));
                    continue;
                }
                if (type == Effect.Ember)
                {
                    // 발밑의 불씨만 살리고 넓은 검은 장판이나 시야를 덮는 연기는 빼 둔다.
                    if (label == "BeamDark" || label == "SmokeCenter" || label == "SmokeAround")
                    {
                        var source = p.emission;
                        source.enabled = false;
                    }
                    if (label == "Shockwave01") main.startSizeMultiplier *= .714f;
                    if (label == "ShockwaveMesh01") main.startSizeMultiplier *= .83f;
                    continue;
                }
                if (type == Effect.Rage && label.Contains("DemonSmoke"))
                    main.startSpeedMultiplier *= .57f;
                if (type == Effect.Rage && (label.Contains("FuzzAdd") || label.Contains("LightFlash")))
                {
                    main.startSizeMultiplier *= label.Contains("LightFlash") ? .47f : .735f;
                    continue;
                }
                // 칼끝의 윤곽은 실제 대검으로 그린다. ARPG의 불씨와 얇은 불꽃만 보탠다.
                if (type == Effect.Cut && (label.Contains("Edge") || label.Contains("Blade") || label.Contains("Fill")))
                {
                    var emission = p.emission;
                    emission.enabled = false;
                    continue;
                }
                if (label.Contains("Rainbow") || label.Contains("FlareDecal") || label.Contains("Fuzz") ||
                    label.Contains("Warp") || label.Contains("LightFlash") || label == "Sphere_02" ||
                    label == "Sphere_03" || label.Contains("Arcane_Shockwave") || label.Contains("Inverted") ||
                    label.Contains("Druid_Shockwave") || label.Contains("Ice_shockwave") ||
                    label == "Noise" || label == "Dark_Circle" || label == "Sphere")
                {
                    var emission = p.emission;
                    emission.enabled = false;
                    continue;
                }
                if (type == Effect.Ward && label == "Sphere_01")
                {
                    var rim = new MaterialPropertyBlock();
                    rim.SetColor("_Color1", new Color(.148f, .041f, .009f, .065f));
                    rim.SetColor("_Color2", new Color(2.86f, 1.12f, .207f, .96f));
                    rim.SetColor("_Color", new Color(2.48f, 2.22f, 1.95f, .83f));
                    p.GetComponent<ParticleSystemRenderer>().SetPropertyBlock(rim);
                }
                if (label.StartsWith("Ground_rock"))
                {
                    var rock = p.GetComponent<ParticleSystemRenderer>();
                    if (tinting == null)
                    {
                        tinting = new MaterialPropertyBlock();
                        tinting.SetColor("_EmissiveTint", new Color(.955f, .026f, .005f, 1));
                        tinting.SetFloat("_Intensity", .38f);
#if UNITY_EDITOR
                        // 첫 마법에서 미컴파일 셰이더의 대체색이 뜨지 않도록 미리 요청한다.
                        UnityEditor.ShaderUtil.CompilePass(rock.sharedMaterial, 0, false);
#endif
                    }
                    rock.SetPropertyBlock(tinting);
                    main.startSizeMultiplier *= 1.09f;
                    continue;
                }
                if (label.Contains("Smoke") || label.Contains("Rock") || label.Contains("Dirt") ||
                    label.Contains("Debris") || label.Contains("decal") || label.Contains("Dust") ||
                    type == Effect.Ward || type == Effect.Rage) continue;
                bool spark = label.Contains("Spark") || label.Contains("Fleck") || label.Contains("Stardust");
                bool edge = label.Contains("Edge") || label.Contains("Spikes") || label.Contains("Head_01");
                Color tint = spark || edge ? Gold : Fire;
                float gain = spark ? .95f : label.Contains("Glow") || label.Contains("Shockwave") ? .42f :
                    label.Contains("Fill") ? .52f : type == Effect.Cut ? .435f : .77f;
                var start = main.startColor;
                if (start.mode == ParticleSystemGradientMode.Color)
                {
                    var c = start.color;
                    tint *= Mathf.Max(.48f, c.maxColorComponent);
                    tint.a = c.a * gain;
                    main.startColor = Luminous(label) ? ImpactPalette.Greatsword(tint, Spark(label)) : tint;
                }
                var life = p.colorOverLifetime;
                if (life.enabled && life.color.mode == ParticleSystemGradientMode.Gradient)
                {
                    var curve = life.color.gradient;
                    var keys = curve.colorKeys;
                    for (int i = 0; i < keys.Length; i++)
                        keys[i].color = Color.white * keys[i].color.maxColorComponent;
                    var gradient = new Gradient { mode = curve.mode };
                    gradient.SetKeys(keys, curve.alphaKeys);
                    life.color = gradient;
                }
            }
        }

        static bool Luminous(string label) =>
            !label.Contains("Debris") && !label.Contains("Dirt") && !label.Contains("decal") &&
            !label.Contains("Dust") && !label.Contains("Rock") && !label.Contains("Smoke") &&
            !label.Contains("Warp") && !label.Contains("Noise");

        static bool Spark(string label) =>
            label.Contains("Spark") || label.Contains("Fleck") || label.Contains("Star") ||
            label.Contains("Edge") || label.Contains("Spikes") || label.Contains("Head_01") || label.Contains("Dot");

        public void Start(Vector3 point, Quaternion facing, float radius, float speed, float hold, float tail)
        {
            age = 0f;
            fadeAt = hold;
            lifespan = hold + tail;
            opacity = 1f;
            origin = point;
            rotation = facing;
            root.transform.SetPositionAndRotation(origin, rotation);
            root.transform.localScale = Vector3.one * (radius / root.transform.parent.lossyScale.y);
            root.SetActive(true);
            foreach (var p in parts)
            {
                p.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = p.main;
                main.simulationSpeed = speed;
                p.Play(false);
            }
            // 휘두르는 효과의 날이 앞으로 향한 구간을 써서 비행 중 다시 돌지 않게 한다.
            if (waveEdges == null) return;
            foreach (var edge in waveEdges)
            {
                edge.Simulate(.119f, false, true, false);
                var main = edge.main;
                main.simulationSpeed = .155f;
                edge.Play(false);
            }
        }

        public void Spread(BerserkerActor owner, Vector3 end)
        {
            // Sunder 원본의 네 파열 지점을 실제 적까지 고르게 놓는다.
            var tr = root.transform;
            int steps = Mathf.Max(1, tr.childCount - 1);
            for (int i = 0; i < tr.childCount; ++i)
            {
                Vector3 point = Vector3.Lerp(origin, end, (float)i / steps);
                point.y = owner.Floor(point) + .013f;
                tr.GetChild(i).position = point;
            }
        }

        public void Place(Vector3 point) => origin = point;
        public void Fade() { if (age < fadeAt) age = fadeAt; }
        public void Clear() => root.SetActive(false);

        public void Tick()
        {
            if (!root.activeSelf) return;
            root.transform.SetPositionAndRotation(origin, rotation);
            age += Time.deltaTime;
            if (age >= lifespan) { Clear(); return; }
            if (age < fadeAt) return;
            float fade = 1f - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(fadeAt, lifespan, age));
            foreach (var p in parts)
            {
                if (opacity >= 1f) p.Stop(false, ParticleSystemStopBehavior.StopEmitting);
                if (p.particleCount == 0) continue;
                if (cache == null || cache.Length < p.particleCount)
                    cache = new ParticleSystem.Particle[Mathf.NextPowerOfTwo(Mathf.Max(64, p.particleCount))];
                int n = p.GetParticles(cache);
                for (int i = 0; i < n; i++)
                {
                    var c = cache[i].startColor;
                    c.a = (byte)Mathf.RoundToInt(c.a * fade / Mathf.Max(opacity, .0001f));
                    cache[i].startColor = c;
                }
                p.SetParticles(cache, n);
            }
            opacity = fade;
        }
    }

    Animator rig;
    BerserkerActor owner;
    GameLab.UI.UiRoot ui;
    Pulse[] all;
    Pulse ground, slam, cut, cleave, wave, quake, strike, shield, charge, flare;
    Vector3 waveOffset;
    GreatswordTrail trail;
    BerserkerFissure lava;
    SwordWaveTrail waveTrail;
    Camera view;
    bool contact, plunge;

    internal void BindView(Camera camera, GameLab.UI.UiRoot root)
    {
        view = camera;
        ui = root;
    }

    int state;
    float time;
    Vector3 edgeCenter;
    bool Quiet => ui && ui.reduceMotion;

    void Awake()
    {
        owner = GetComponent<BerserkerActor>();
        rig = GetComponent<Animator>();
        ui = FindFirstObjectByType<GameLab.UI.UiRoot>();
        view = Camera.main;
        if (bladeLight) trail = new GreatswordTrail(owner, bladeLight, landing);
        if (landing && landing.breathShader) waveTrail = new SwordWaveTrail(transform, landing);
        ground = new Pulse(groundHit, transform, Effect.Ground);
        slam = new Pulse(heavyHit, transform, Effect.Slam);
        cut = new Pulse(arcLight, transform, Effect.Cut);
        cleave = new Pulse(arcHeavy, transform, Effect.Cut);
        wave = new Pulse(slash, transform, Effect.Wave);
        if (lavaLines && basalt && basaltA && basaltB)
            lava = new BerserkerFissure(owner, lavaLines, basalt, basaltA, basaltB);
        quake = new Pulse(fissure, transform, Effect.Rupture, lava != null);
        strike = new Pulse(sparks, transform, Effect.Strike);
        shield = new Pulse(ward, transform, Effect.Ward);
        charge = new Pulse(rage, transform, Effect.Rage);
        if (ember) flare = new Pulse(ember, transform, Effect.Ember);
        all = new[] { ground, slam, cut, cleave, wave, quake, strike, shield, charge, flare };
    }

    void OnDisable()
    {
        if (all != null) foreach (var p in all) p?.Clear();
        contact = false;
        sounds.Reset();
        lava?.Clear();
        trail?.Reset();
        waveTrail?.Clear();
        state = 0;
    }

    void OnDestroy()
    {
        trail?.Dispose();
        waveTrail?.Dispose();
        lava?.Dispose();
    }

    internal void LaunchWave(Vector3 point, Vector3 aim, float seconds)
    {
        if (!Quiet) waveTrail?.Launch(point, aim);
        float scale = Quiet ? .32f : .67f;
        waveOffset = aim * (1.55f * scale);
        wave.Start(point - waveOffset, Quaternion.LookRotation(aim) * Quaternion.Euler(0, 0, -13),
            scale, 1.15f, seconds, .118f);
    }

    internal void MoveWave(Vector3 point, bool arrived)
    {
        wave.Place(point - waveOffset);
        waveTrail?.Place(point, arrived);
        if (arrived) wave.Fade();
    }

    internal void Rupture(Vector3 first, Vector3 end, Vector3 aim, float seconds)
    {
        sounds.Rupture(ui, seconds, owner ? owner.Combo : null);
        first.y = owner.Floor(first) + .013f;
        float distance = Vector3.ProjectOnPlane(end - first, Vector3.up).magnitude;
        float scale = Mathf.Clamp(distance / 10.5f, .256f, .452f) * (Quiet ? .59f : 1);
        // 마지막 분출이 적에게 도착하는 순간이 실제 피해 시점이다.
        quake.Start(first, Quaternion.LookRotation(Vector3.Cross(aim, Vector3.up)), scale,
            .60f / seconds, seconds + .065f, .352f);
        quake.Spread(owner, end);
        lava?.Open(first, owner.RuptureFoot(end), seconds);
    }

    internal void Land(Vector3 point, bool magic)
    {
        if (magic) lava?.Arrive();
        if (Quiet) return;
        strike.Start(point, transform.rotation, magic ? .138f : .17f, 1.25f, .118f, .17f);
    }

    internal void Shock(bool strong)
    {
        // 발과 손목을 보정한 뒤 같은 프레임의 최종 검끝 위치를 사용한다.
        contact = true;
        plunge = strong;
    }

    void TouchDown()
    {
        var point = owner.BladeTip;
        point.y = owner.Floor(point) + .038f;
        trail?.Land(point, plunge);
        if (plunge) slam.Start(point, transform.rotation, .219f, 1.26f, .177f, .395f);
        else ground.Start(point, transform.rotation, .203f, 1.61f, .107f, .255f);
    }

    void LateUpdate()
    {
        var st = rig.IsInTransition(0) ? rig.GetNextAnimatorStateInfo(0) : rig.GetCurrentAnimatorStateInfo(0);
        int id = st.shortNameHash;
        float t = st.normalizedTime;
        if (owner && owner.Combo)
        {
            var combo = owner.Combo;
            id = combo.Style == AttackStyle.Magic ? Lift : combo.Style == AttackStyle.Ranged ?
                Animator.StringToHash("AttackRanged") : combo.Index%3 == 0 ? BerserkerActor.HeavyState : Normal;
            float release = id == Lift ? BerserkerActor.Cast : id == Normal ? BerserkerActor.Cut :
                id == BerserkerActor.HeavyState ? BerserkerActor.Slam : BerserkerActor.Wave;
            t = combo.Timing(release,release,combo.Style == AttackStyle.Melee ? 39 : 31);
        }
        if (id != state || t < time) time = -1;
        state = id;
        bool strong = id == BerserkerActor.HeavyState;
        bool Crossed(float threshold) => time < threshold && t >= threshold;
        sounds.Tick(ui, id, time, t, owner ? owner.Combo : null);
        if (!Quiet)
        {
            if (contact) TouchDown();
            if (strong) trail?.Stroke(t, .335f, .399f, .48f, .792f, .158f);
            else if (id == Normal) trail?.Stroke(t, .245f, .314f, .394f, .698f, .124f);
            else if (id == Lift) trail?.Stroke(t, .215f, .293f, .376f, .536f, .114f);
            trail?.Tick(view);
            if (waveTrail != null) waveTrail.Tick(owner.Projectile && owner.Projectile.IsFlying, Time.deltaTime, view);

            if ((strong || id == Normal) && Crossed(strong ? .392f : .278f))
            {
                edgeCenter = transform.forward * (strong ? .361f : .27f)
                    + Vector3.up * (strong ? 1.134f : .974f);
                var facing = Quaternion.LookRotation(-transform.right, -transform.forward - Vector3.up * .78f);
                (strong ? cleave : cut).Start(transform.position + edgeCenter, facing, strong ? .474f : .409f,
                    strong ? 2.59f : 2.22f, .083f, .109f);
            }
            if (strong || id == Normal) (strong ? cleave : cut).Place(transform.position + edgeCenter);
            if (id == Buff)
            {
                var grip = Vector3.Lerp(transform.position + Vector3.up * 1.08f, owner.blade.position, .68f);
                if (Crossed(.085f)) charge.Start(grip, transform.rotation, .457f, 1.71f, .34f, .24f);
                charge.Place(grip);
                if (Crossed(.204f))
                {
                    var at = transform.position;
                    at.y = owner.Floor(at) + .026f;
                    flare?.Start(at, transform.rotation, .336f, 2.07f, .39f, .30f);
                }
            }
            if ((id == Guard && Crossed(.04f)) || (time < 0 && (id == Blocked || id == Break)))
                shield.Start(transform.position + Vector3.up * .84f, transform.rotation, id == Break ? .50f : .455f,
                    id == Guard ? 1.79f : 2.15f, id == Break ? .18f : .341f, .22f);
        }
        else
        {
            trail?.Reset();
            waveTrail?.Clear();
        }
        contact = false;
        foreach (var p in all) p?.Tick();
        lava?.Tick(view, Quiet);
        time = t;
    }
}
