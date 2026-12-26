using System.Collections.Generic;
using OZGL4.Monsters;
using UnityEngine;
using UnityEngine.Rendering;

// 마검사의 재질과 검끝 보간을 사용한다. 캐릭터가 움직여도 지나간 검의 자취는 월드에 남는다.
internal sealed class GreatswordTrail
{
    struct Pose
    {
        public Vector3 hilt, edge;
        public float time, power;
    }

    readonly List<Pose> poses = new(32);
    readonly List<Vector3> points = new(896);
    readonly List<Vector3> uvs = new(896);
    readonly List<Color> colors = new(896);
    readonly List<int> indices = new(2256);
    readonly Mesh mesh;
    readonly MeshRenderer display;
    readonly BerserkerActor owner;
    readonly DragonWingDust dust;
    readonly Gale wind;
    Matrix4x4 local;
    Vector3 center, aim;
    float contact = float.NegativeInfinity;
    bool heavy, emitting;
    float span, breadth;
    static readonly Color Copper = new(1.18f, .262f, .044f);
    static readonly Color Ivory = new(1.2f, .772f, .362f);

    public GreatswordTrail(BerserkerActor actor, Material finish, DragonVfx sand)
    {
        owner = actor;
        var root = new GameObject("Greatsword edge");
        root.transform.SetParent(actor.transform, false);
        mesh = new Mesh { name = "Greatsword strokes" };
        mesh.MarkDynamic();
        root.AddComponent<MeshFilter>().sharedMesh = mesh;
        display = root.AddComponent<MeshRenderer>();
        display.sharedMaterial = finish;
        display.enabled = false;
        display.receiveShadows = false;
        display.shadowCastingMode = ShadowCastingMode.Off;
        if (sand)
        {
            dust = new DragonWingDust(actor.transform, sand, 5);
            wind = new Gale(actor.transform, sand);
        }
    }

    public void Reset()
    {
        poses.Clear();
        contact = float.NegativeInfinity;
        emitting = false;
        if (display) display.enabled = false;
        dust?.Reset();
        wind?.Hide();
    }

    public void Dispose()
    {
        dust?.Dispose();
        wind?.Dispose();
        Object.Destroy(mesh);
    }

    public void Land(Vector3 at, bool strong)
    {
        heavy = strong;
        aim = owner.transform.forward;
        center = at;
        contact = Time.time;
        dust?.Reset();
    }

    public void Stroke(float t, float start, float peak, float end, float width, float life)
    {
        if (t < start || t > end) { emitting = false; return; }
        if (!emitting) poses.Clear();
        emitting = true;
        breadth = width;
        span = life;
        float power = Mathf.SmoothStep(.035f, 1f, Mathf.InverseLerp(start, peak, t));
        var hilt = owner.blade.position;
        var edge = owner.BladeTip - hilt;
        if (poses.Count > 0)
        {
            var prev = poses[poses.Count - 1];
            // 타격 정지 중에는 같은 위치를 다시 그리지 않는다.
            if (Time.time <= prev.time || ((hilt - prev.hilt).sqrMagnitude < .00012f &&
                (edge - prev.edge).sqrMagnitude < .00025f)) return;
        }
        poses.Add(new Pose { hilt = hilt, edge = edge, time = Time.time, power = power });
    }

    public void Tick(Camera view)
    {
        float age = Time.time - contact;
        bool ring = age < (heavy ? .344f : .21f);
        if (age < .83f && view)
        {
            // 드래곤의 착지와 같은 먼지. 모래가 일어난 위치는 구르기를 시작해도 움직이지 않는다.
            dust?.Entrance(view, 59 + age * 94, center, aim, heavy ? .521f : .31f);
            wind?.Gust(view, center, aim, age, heavy);
        }
        else
        {
            dust?.Hide();
            wind?.Hide();
        }

        while (poses.Count > 1 && Time.time - poses[1].time > span) poses.RemoveAt(0);
        if (poses.Count == 1 && Time.time - poses[0].time > span) poses.Clear();
        if (!ring && poses.Count < 2) { display.enabled = false; return; }
        points.Clear();
        colors.Clear();
        uvs.Clear();
        indices.Clear();
        local = display.transform.worldToLocalMatrix;
        if (poses.Count > 1) Sweep();
        if (ring) BreakGround(age);
        mesh.Clear();
        mesh.SetVertices(points);
        mesh.SetColors(colors);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(indices, 0);
        display.enabled = points.Count > 0;
    }

    void Point(Vector3 p, Color c, float alpha, float u, float v, float mode)
    {
        c.a = Mathf.Clamp01(alpha);
        points.Add(local.MultiplyPoint3x4(p));
        colors.Add(ImpactPalette.Trail(c));
        uvs.Add(new Vector3(u, v, mode));
    }

    void Join()
    {
        int i = points.Count - 4;
        indices.Add(i); indices.Add(i + 1); indices.Add(i + 2);
        indices.Add(i + 1); indices.Add(i + 3); indices.Add(i + 2);
    }

    void Sweep()
    {
        int steps = 0;
        for (int j = 1; j < poses.Count; ++j)
        {
            var a = poses[j - 1];
            var b = poses[j];
            int count = Mathf.Clamp(Mathf.CeilToInt(Vector3.Angle(a.edge, b.edge) / 4.5f), 1, 24);
            for (int k = j == 1 ? 0 : 1; k <= count; k++)
            {
                float u = (float)k / count;
                float phase = Mathf.Lerp(a.time, b.time, u);
                float fresh = Mathf.Clamp01(1 - (Time.time - phase) / span);
                float gain = Mathf.Lerp(a.power, b.power, u);
                var grip = Vector3.Lerp(a.hilt, b.hilt, u);
                var sword = Vector3.Slerp(a.edge, b.edge, u);
                float size = breadth * (.34f + .66f * fresh);
                var tip = grip + sword;
                Point(tip - sword * size, Copper, gain * .535f, Mathf.Sqrt(fresh), 0, 0);
                Point(tip + sword * .038f, Copper, gain * .98f, Mathf.Sqrt(fresh), 1, 0);
                if (steps++ > 0) Join();
            }
        }

        // 칼끝의 가느다란 밝은 선은 따로 남겨 두꺼운 주황색 면으로 뭉치지 않게 한다.
        int edgePoints = points.Count;
        for (int i = 0; i < edgePoints; i += 2)
        {
            var p = points[i + 1];
            var d = p - points[i];
            var c = Ivory;
            c.a = colors[i + 1].a * .68f;
            points.Add(p - d * .205f);
            points.Add(p - d * .027f);
            colors.Add(ImpactPalette.Trail(c));
            colors.Add(ImpactPalette.Trail(c));
            uvs.Add(uvs[i]);
            uvs.Add(uvs[i + 1]);
            if (i > 0) Join();
        }
    }

    void BreakGround(float seconds)
    {
        float t = Mathf.Clamp01(seconds / (heavy ? .344f : .21f));
        float u = 1 - Mathf.Pow(1 - t, 2.17f);
        float radius = .13f + u * (heavy ? 1.94f : 1.035f);
        float strength = (heavy ? .683f : .408f) * (1f - Mathf.SmoothStep(0, 1, t));
        var side = Vector3.Cross(Vector3.up, aim);
        // 불규칙한 흙바닥을 타고 앞쪽으로 더 멀리 뻗는 짧은 압력파.
        const int segments = 76;
        for (int i = 0; i <= segments; ++i)
        {
            float a = (2 * Mathf.PI / segments) * i;
            float x = Mathf.Sin(a), z = Mathf.Cos(a);
            float crest = Mathf.Sin(5 * a - 4 * u) * .47f + Mathf.Sin(11 * a + 3 * u) * .31f
                + Mathf.Cos(17 * a) * .22f;
            float width = (.055f + u * .239f) * (1 + .41f * crest) * (heavy ? 1 : .71f);
            var axis = side * x + aim * z;
            var p = center + axis * (radius * (.935f + z * .142f + crest * .089f));
            p.y = owner.Floor(p) + .058f;
            float opacity = strength * (.65f + .35f * z) * Mathf.Clamp01(.77f + crest);
            Point(p - axis * width, Copper, opacity, .5f, 0, 2);
            Point(p + axis * width, Ivory, opacity, .5f, 1, 2);
            if (i != 0) Join();
        }
    }

    // 드래곤의 모래와 바람 셰이더를 그대로 쓴다. 날갯짓 대신 검끝에서 바람이 퍼진다.
    sealed class Gale : DragonCanvas
    {
        public Gale(Transform parent, DragonVfx art) : base(parent, art, art.boonShader)
        {
            mat.SetTexture("_Sand", art.sand);
            mat.SetTexture("_Gust", art.gust);
        }

        public void Gust(Camera view, Vector3 point, Vector3 axis, float age, bool strong)
        {
            BeginFrame(view);
            if (age > .53f) return;
            var side = Vector3.Cross(up, axis);
            for (int i = 0; i < (strong ? 26 : 15); i++)
            {
                float a = i * 2.39996f + .48f;
                float t = (age - .035f * R(i + 7)) / ((.245f + .235f * R(i + 36)) * (strong ? 1 : .73f));
                if (t <= 0 || t >= 1) continue;
                float drift = 1 - (1 - t) * (1 - t);
                var dir = side * Mathf.Sin(a) + axis * Mathf.Cos(a);
                float radius = (.19f + drift * (1.097f + .779f * R(i))) * (strong ? 1.09f : .72f);
                var p = point + dir * radius + up * (.061f + .132f * Mathf.Sin(t * Mathf.PI));
                float fade = S(0, .141f, t) * S(.93f, .251f, t);
                Sprite(p, Vector3.Cross(up, dir) + dir * .42f, .235f + .39f * drift,
                    .075f + .075f * R(i + 44), new Color(.825f, .666f, .435f), .66f * fade, 21, 0);
                if (i % 3 == 0) Sprite(p, view.transform.right, .17f + .41f * drift,
                    .11f + .18f * drift, new Color(.455f, .318f, .193f), .57f * fade, 20, i % 4);
            }
            Flush();
        }
    }
}
