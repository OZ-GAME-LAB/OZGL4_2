using System.Collections.Generic;
using UnityEngine;
using Move = AssassinActor.Move;

internal sealed partial class AssassinEffects
{
    readonly AssassinSet set;
    readonly Transform rack;
    readonly Transform[] stars = new Transform[3];
    readonly Dictionary<GameObject, Cue> pool = new();
    static readonly Color jadeMist = new(.46f,.95f,.76f,.80f);
    static readonly Color silver = new(.82f,1,.94f,.86f);
    static readonly Color ember = new(1,.49f,.14f,.97f);
    Vector3 startPoint;
    bool flying;
    readonly Material metal, hot, ribbon;
    readonly MeshRenderer[] faces = new MeshRenderer[3];
    readonly TrailRenderer[] tails = new TrailRenderer[3];

    // 원본 프리팹의 수명 관리와 이동 스크립트는 사용하지 않는다.
    sealed class Cue
    {
        readonly GameObject instance;
        readonly ParticleSystem[] systems;
        readonly Transform root;
        Transform follow;
        float until, fadeTime;
        public Cue(GameObject template, Transform rack, int layer, Color tint, float size, float rate)
        {
            instance = Object.Instantiate(template, rack, false);
            instance.SetActive(false);
            root = instance.transform;
            foreach (var child in instance.GetComponentsInChildren<Transform>(true)) child.gameObject.layer = layer;
            foreach (var script in instance.GetComponentsInChildren<MonoBehaviour>(true))
                if (script) script.enabled = false;
            foreach (var light in instance.GetComponentsInChildren<Light>(true)) light.enabled = false;
            foreach (var source in instance.GetComponentsInChildren<AudioSource>(true))
            { source.playOnAwake = false; source.enabled = false; }
            foreach (var col in instance.GetComponentsInChildren<Collider>(true)) col.enabled = false;
            foreach (var body in instance.GetComponentsInChildren<Rigidbody>(true)) body.isKinematic = true;
            root.localScale *= size;
            bool airborne = template.name.Contains("Projectile_");
            bool warm = tint.r > .96f && tint.b < .3f;
            // 화살과 화염구에 딸려온 굵은 궤적은 날을 가린다. 불씨와 금속 파편만 남긴다.
            foreach (var tr in instance.GetComponentsInChildren<TrailRenderer>(true))
            {
                tr.emitting = false;
                tr.enabled = false;
            }
            foreach (var r in instance.GetComponentsInChildren<Renderer>(true))
            {
                if (airborne && !r.name.Contains("Particles")) r.enabled = false;
                if (r.name.Contains("Electric") || r.name.Contains("Capsule") || r.name.Contains("FullRainbow")) r.enabled = false;
                if (!r.enabled || !r.sharedMaterial) continue;
                var block = new MaterialPropertyBlock();
                foreach (string key in new[] {"_Color", "_TintColor", "_BaseColor", "_EmissionColor"})
                {
                    if (!r.sharedMaterial.HasProperty(key)) continue;
                    var old = r.sharedMaterial.GetColor(key);
                    var power = Mathf.Clamp(old.maxColorComponent, .8f, 3.5f);
                    var color = tint * power;
                    color.a = old.a * (warm ? .84f : .76f);
                    block.SetColor(key, color);
                }
                r.SetPropertyBlock(block);
            }
            systems = instance.GetComponentsInChildren<ParticleSystem>(true);
            foreach (var ps in systems)
            {
                var main = ps.main;
                main.stopAction = ParticleSystemStopAction.None;
                main.playOnAwake = false;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                main.simulationSpeed *= rate;
                main.loop = false;
                // 이 프리팹들은 속도별 색을 쓰지 않는다. 수명별 색 위에 남은 시간에 따른 투명도만 곱한다.
                var fade = ps.colorBySpeed;
                fade.color = Color.white;
                fade.enabled = true;
                main.startColor = new ParticleSystem.MinMaxGradient(tint * .81f, tint);
                var colors = ps.colorOverLifetime;
                if (colors.enabled)
                {
                    var gradient = colors.color.mode == ParticleSystemGradientMode.Gradient || colors.color.mode == ParticleSystemGradientMode.TwoGradients
                        ? colors.color.gradientMax : null;
                    if (gradient != null)
                    {
                        gradient.colorKeys = new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(warm ? new Color(1,.36f,.09f) : new Color(.58f,.87f,.88f), 1) };
                        colors.color = new ParticleSystem.MinMaxGradient(gradient);
                    }
                }
                var collision = ps.collision;
                collision.enabled = false;
            }
        }

        public void Show(Vector3 at, Quaternion rotation, float life, Transform socket, float fade = 0)
        {
            Stop();
            follow = socket;
            until = life;
            fadeTime = fade > 0 ? fade : Mathf.Min(.28f, life * .52f);
            Opacity(1f);
            root.SetPositionAndRotation(at, rotation);
            instance.SetActive(true);
            foreach (var ps in systems)
                if (ps.gameObject.activeInHierarchy) ps.Play(false);
        }
        void Opacity(float alpha)
        {
            var color = new Color(1f, 1f, 1f, alpha);
            foreach (var ps in systems)
            {
                var fade = ps.colorBySpeed;
                fade.color = color;
            }
        }

        public void Release()
        {
            if (!instance.activeSelf) return;
            follow = null;
            foreach (var ps in systems) ps.Stop(false, ParticleSystemStopBehavior.StopEmitting);
            until = Mathf.Min(until, .14f);
            fadeTime = Mathf.Min(fadeTime, .14f);
        }

        public void Stop()
        {
            if (!instance || !instance.activeSelf) return;
            foreach (var ps in systems) ps.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            instance.SetActive(false);
            follow = null;
        }
        public void Tick(float dt)
        {
            if (!instance || !instance.activeSelf) return;
            if ((until -= dt) <= 0) { Stop(); return; }
            if (until < fadeTime) Opacity(Mathf.SmoothStep(0, 1, until / fadeTime));
            if (follow) root.position = follow.position;
        }
        public void FollowNow() { if (follow && instance.activeSelf) root.position = follow.position; }
    }

    internal AssassinEffects(AssassinSet data, Transform actor, Transform hips, Transform palm, Transform hand)
    {
        root = actor;
        pelvis = hips;
        left = palm;
        right = hand;
        set = data;
        PrepareEdges(set.jade.shader);
        metal = EdgeFinish(new Color(.65f, 1.15f, .99f));
        hot = EdgeFinish(new Color(4.8f, .93f, .094f));
        Material EdgeFinish(Color color)
        {
            var material = new Material(set.starFinish);
            material.SetTexture("_EmissionMap", material.GetTexture("_BaseMap"));
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", color);
            return material;
        }
        ribbon = new Material(set.jade);
        ribbon.SetFloat("_SrcBlend", 5);
        ribbon.SetFloat("_DstBlend", 1);
        ribbon.SetFloat("_ZWrite", 0);
        ribbon.SetFloat("_Cull", 0);
        ribbon.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        ribbon.renderQueue = 3003;
        rack = new GameObject("Assassin effects").transform;
        rack.gameObject.SetActive(false);
        int layer = root.gameObject.layer;
        for (int i = 0; i < stars.Length; i++)
        {
            var obj = new GameObject("Pinwheel") { layer = layer };
            obj.SetActive(false);
            stars[i] = obj.transform;
            stars[i].SetParent(rack, false);
            obj.AddComponent<MeshFilter>().sharedMesh = set.star;
            faces[i] = obj.AddComponent<MeshRenderer>();
            faces[i].sharedMaterial = metal;
            var old = set.throwTrail.GetComponentsInChildren<TrailRenderer>(true);
            var tail = Object.Instantiate(System.Array.Find(old, t=>t.name.Contains("Add")) ?? old[0], stars[i], false);
            tail.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            tail.autodestruct = false;
            tail.emitting = false;
            tail.sharedMaterial = ribbon;
            tail.widthCurve = AnimationCurve.EaseInOut(0,1,1,0);
            tail.minVertexDistance = .012f;
            tail.numCapVertices = 3;
            tail.enabled = true;
            tail.gameObject.SetActive(true);
            tails[i] = tail;
        }
        if (fog == null) Add(set.vanish, new Color(.32f,.50f,.44f,.74f), .37f, 2.4f);
        if (fog == null) Add(set.appear, new Color(.47f,.74f,.65f,.66f), .34f, 2.6f);
        Add(set.throwTrail, jadeMist, .18f, 1.7f);
        Add(set.burnTrail, ember, .28f, 1.45f);
        Add(set.burst, ember, .46f, 1.4f);
        Add(set.castHand, ember, .22f, 1.5f);
        Add(set.focusMark, jadeMist, .34f, 1.55f);
        Add(set.block, jadeMist, .50f, 1.75f);
        Add(set.deflect, silver, .33f, 1.5f);
        rack.gameObject.SetActive(true);
        void Add(GameObject effect, Color tint, float size, float rate)
        {
            pool.Add(effect, new Cue(effect, rack, layer, tint, size, rate));
        }
    }

    internal void Tick(float dt)
    {
        foreach (var cue in pool.Values) cue.Tick(dt);
    }

    internal void Begin()
    {
        Erode(0, false);
        startPoint = default;
        if (!view) view = Camera.main;
        if (fog != null) { fog.Clear(); wisp.Clear(); fog.Flush(); wisp.Flush(); }
        foreach (var line in twins) line.Clear();
        trail.Clear(); trail.Flush();
        light.Clear(); light.Flush();
        HideStars();
    }

    internal void Clear()
    {
        // 12/26 전찬우 · 씬 종료 시 먼저 해제된 표창 궤적에 접근하지 않도록 처리. AI 검토 시 사용자에게 공유.
        if (!rack) return;
        Begin();
        foreach (var cue in pool.Values) cue.Stop();
        for (int i = 0; i < stars.Length; i++)
        {
            tails[i].Clear();
            stars[i].gameObject.SetActive(false);
        }
    }

    internal void Dispose()
    {
        foreach (var m in cover) if (m) Object.Destroy(m);
        fog?.Dispose();
        wisp?.Dispose();
        Object.Destroy(metal);
        Object.Destroy(hot);
        Object.Destroy(ribbon);
        trail.Dispose();
        light.Dispose();
        if (rack) Object.Destroy(rack.gameObject);
    }

    void HideStars()
    {
        if (!flying) return;
        flying = false;
        for (int i=0;i<stars.Length;i++)
        {
            tails[i].emitting = false;
            // 표창만 숨기고 이미 그려진 궤적은 각 트레일의 수명만큼 남긴다.
            faces[i].enabled = false;
        }
        pool[set.throwTrail].Release();
        pool[set.burnTrail].Release();
    }

    void Fly(bool flame, float time, Vector3 point, PlayerCombo combo)
    {
        int count = flame ? 1 : 3;
        if (!flying)
        {
            flying = true;
            startPoint = ((combo ? combo.Hand != 0 : flame) ? right : left).position;
            for (int i=0; i<count; ++i)
            {
                stars[i].position = startPoint;
                stars[i].localScale = Vector3.one * (flame ? 1.46f : 1.04f);
                faces[i].enabled = true;
                faces[i].sharedMaterial = flame ? hot : metal;
                var tail = tails[i];
                tail.time = flame ? .086f : .053f;
                tail.widthMultiplier = flame ? .091f : .036f;
                var color = flame ? new Color(2.1f,.51f,.054f,.9f) : new Color(.36f,.94f,.83f,.83f);
                var end = flame ? new Color(1,.09f,.01f,0) : new Color(.12f,.43f,.26f,0);
                var ramp = new Gradient();
                ramp.SetKeys(new[]{new GradientColorKey(color,0),new GradientColorKey(end,1)},
                    new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(.91f,.19f),new GradientAlphaKey(0,1)});
                tail.colorGradient = ramp;
                stars[i].gameObject.SetActive(true);
                tail.Clear();
                tail.emitting = true;
            }
            pool[flame ? set.burnTrail : set.throwTrail].Show(startPoint, root.rotation, .36f, stars[0]);
        }
        float arc = 4 * time * (1 - time);
        for (int i=0; i<count; ++i)
        {
            float lane = i == 0 ? 0 : i == 1 ? -1 : 1;
            var at = Vector3.Lerp(startPoint, point, time) +
                (root.right * (.73f * lane) + Vector3.up * (.2f + lane * .16f)) * arc;
            Vector3 normal = view ? -view.transform.forward : Vector3.up;
            var twist = Quaternion.FromToRotation(Vector3.up, normal) * Quaternion.Euler(17 + 12 * lane,0,15 * lane) *
                        Quaternion.AngleAxis(time * 625 + i * 23, Vector3.up);
            stars[i].SetPositionAndRotation(at, twist);
        }
    }

    internal void Draw(Move action, float last, float f, Vector3 point, PlayerCombo combo = null)
    {
        if (action == Move.Idle) return;
        bool Cross(float frame) => last < frame && f >= frame;
        var yaw = root.rotation;
        var mid = (left.position + right.position) * .5f;
        switch (action)
        {
            case Move.Cut:
                Erode(Window(f,3,8,10.3f,16.6f), f <= 9.5f);
                if (fog == null && Cross(3)) pool[set.vanish].Show(root.position, yaw, .49f, null);
                if (fog == null && Cross(13)) pool[set.appear].Show(root.position, yaw, .42f, null);
                start = root.parent.position;
                direction = Vector3.ProjectOnPlane(point - start, Vector3.up).normalized;
                side = Vector3.Cross(Vector3.up, direction);
                float arrival = Mathf.Max(.32f, Vector3.Distance(point,start) * .42f);
                if (f <= 62) Edges(f, Mathf.Max(Window(f,30,39,44,48), .4f*Window(f,23,26,30,35)), true, arrival, showMist: !combo || combo.Index == 0);
                break;
            case Move.Throw:
            case Move.Fire:
                bool fire = action == Move.Fire;
                if (fire && Cross(17))
                {
                    var palm = combo && combo.Hand == 0 ? left : right;
                    pool[set.castHand].Show(palm.position, yaw, .34f, palm);
                }
                float t = (f - (fire ? 37 : 29)) / 14;
                if (t >= 0 && t < 1) Fly(fire, t, point, combo);
                if (Cross(fire ? 51 : 43))
                {
                    HideStars();
                    if (fire) pool[set.burst].Show(point, yaw, .59f, null);
                }
                break;
            case Move.Focus:
                if (Cross(16)) pool[set.focusMark].Show(root.position, yaw, .93f, null);
                break;
            case Move.Guard:
                if (Cross(12)) pool[set.block].Show(mid + .19f*root.forward, yaw, .74f, null, .40f);
                break;
            case Move.Parry:
                // 12/26 전찬우 · 방어의 잔광이 반격을 가리기 전에 걷는다. AI 검토 시 사용자에게 공유.
                // if (Cross(5)) pool[set.deflect].Show(mid + .14f*root.forward, yaw, .41f, null);
                if (Cross(2)) pool[set.deflect].Show(mid + .14f*root.forward, yaw, .29f, null);
                // 12/26 전찬우 · 칼이 닿기 직전부터 궤적이 보이게 한다. AI 검토 시 사용자에게 공유.
                // Edges(f, .5f * Window(f,22,29,33,39));
                Edges(f, Window(f, 16, 22, 27, 34), riposte: point);
                break;
        }
        foreach (var cue in pool.Values) cue.FollowNow();
    }
}
