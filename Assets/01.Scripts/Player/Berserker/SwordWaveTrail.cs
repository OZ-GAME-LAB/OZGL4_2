using System.Collections.Generic;
using OZGL4.Monsters;
using UnityEngine;
using UnityEngine.Rendering;

// 검기의 양끝이 지나간 자리를 월드 좌표로 남긴다. 시전자가 돌아도 궤적은 그대로다.
internal sealed class SwordWaveTrail
{
    const float Lifetime = .208f, Span = 1.33f, Glow = .94f, Smoke = .84f;
    // DragonBreath 셰이더에서 쓰는 모양 번호.
    const int Streak = 2, Halo = 3, Wisp = 4, Cloud = 6, Ash = 10;
    static readonly Color Red = new(1.11f, .041f, .006f);
    static readonly Color Hot = new(1.74f, .373f, .078f);

    struct Sample { public Vector3 point; public float time; }
    readonly List<Sample> history = new(48);
    readonly List<Vector3> positions = new(1800);
    readonly List<Vector4> coords = new(1800);
    readonly List<Color> colors = new(1800);
    readonly List<int> indices = new(4800);
    readonly Mesh mesh;
    readonly MeshRenderer display;
    readonly Material ash;
    Matrix4x4 local;
    Vector3 side, forward, up, point;
    float now, finish;
    bool arrived;

    public SwordWaveTrail(Transform parent, DragonVfx art)
    {
        var go = new GameObject("Sword wave trail");
        go.transform.SetParent(parent, false);
        mesh = new Mesh { name = "Crescent wake" };
        mesh.MarkDynamic();
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        display = go.AddComponent<MeshRenderer>();
        display.enabled = false;
        display.shadowCastingMode = ShadowCastingMode.Off;
        display.receiveShadows = false;
        display.lightProbeUsage = LightProbeUsage.Off;
        display.reflectionProbeUsage = ReflectionProbeUsage.Off;
        ash = new Material(art.breathShader) { name = "Berserker embers", renderQueue = 3003 };
        ash.SetTexture("_Warp", art.warp);
        ash.SetTexture("_Cloud", art.cloud);
        ash.SetTexture("_Fiber", art.fiber);
        ash.SetTexture("_Flake", art.flake);
        display.sharedMaterial = ash;
    }

    public void Dispose()
    {
        Object.Destroy(ash);
        Object.Destroy(mesh);
    }

    public void Clear()
    {
        if (display) display.enabled = false;
        history.Clear();
        now = 0;
        finish = -1;
        arrived = false;
    }

    public void Launch(Vector3 start, Vector3 aim)
    {
        Clear();
        forward = aim.normalized;
        side = Quaternion.AngleAxis(-18, forward) * Vector3.Cross(Vector3.up, forward).normalized;
        up = Vector3.Cross(forward, side);
        point = start;
        history.Add(new Sample { point = start, time = 0 });
    }

    public void Place(Vector3 current, bool reached)
    {
        point = current;
        arrived = reached;
    }

    public void Tick(bool flying, float dt, Camera view)
    {
        if (history.Count == 0 || dt <= 0) return;
        now += dt;
        if (finish < 0)
        {
            if ((point - history[^1].point).sqrMagnitude > .000002f)
                history.Add(new Sample { point = point, time = now });
            if (!flying) finish = now;
        }
        if (finish >= 0 && now - finish >= (arrived ? .366f : Lifetime))
        {
            Clear();
            return;
        }
        while (history.Count > 2 && history[1].time < now - Lifetime) history.RemoveAt(0);
        if (history.Count < 2) return;
        local = display.transform.worldToLocalMatrix;
        positions.Clear();
        coords.Clear();
        colors.Clear();
        indices.Clear();

        // 연기를 먼저 그리고 양쪽 날에만 밝은 결을 남긴다.
        for (int s = -1; s <= 1; s += 2)
        {
            Strip(s * .54f, .98f, .49f, Cloud, new Color(.06f, .002f, .002f), .89f * Smoke, 1.7f + s);
            Strip(s * .75f, 1, .255f, Ash, new Color(.267f, .012f, .004f), .66f * Smoke, 4.1f - s);
            Strip(s * .28f, .63f, .29f, Wisp, new Color(.44f, .027f, .002f), .31f * Smoke, 2.6f + s);
        }
        for (int s = -1; s <= 1; s += 2)
        {
            Strip(s * .77f, 1, .157f, Wisp, Red, .64f * Glow, 2.7f + s);
            Strip(s * .83f, s < 0 ? .91f : .98f, .045f, Streak, Hot, .88f * Glow, 2.1f + s);
            Strip(s * .56f, s < 0 ? .78f : .84f, .084f, Wisp, Red, .68f * Glow, 5.45f + s);
            Strip(s * .49f, s < 0 ? .56f : .76f, .022f, Streak, Hot, .63f * Glow, 4.6f + s);
            Strip(s * .92f, .66f, .038f, Wisp, Red, .58f * Glow, 3.2f + s);
        }
        for (int i = 0; i < history.Count - 1; i++) Flecks(history[i]);
        if (arrived && finish >= 0 && view) BreakFront(view, now - finish);
        mesh.Clear();
        mesh.SetVertices(positions);
        mesh.SetColors(colors);
        mesh.SetUVs(0, coords);
        mesh.SetTriangles(indices, 0);
        display.enabled = positions.Count > 0;
    }

    static float Ease(float a, float b, float x) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, x));

    void Strip(float arm, float length, float radius, int mode, Color tint, float strength, float seed)
    {
        float elapsed = finish < 0 ? 0 : now - finish;
        float keep = Lifetime * length;
        if (elapsed >= keep) return;
        float fade = 1 - Ease(0, keep * .93f, elapsed);
        float bend = .15f * Mathf.Sign(arm);
        float depth = .10f + .91f * arm * arm;
        float flow = seed + 1.72f * now;
        for (int i = 0; i < history.Count; i++)
        {
            var sample = history[i];
            float f = Mathf.Clamp01((now - sample.time) / keep);
            float u = sample.time * 20 + seed * 6.2f;
            float eddy = .048f * Mathf.Sin(1.57f * u + 3 * f) + .022f * Mathf.Sin(3.7f * u);
            float wind = arm * Span + bend * f * f + eddy * (.3f + f);
            Vector3 p = sample.point + side * wind - forward * depth + up * (f * f * .19f + eddy * .56f);
            float w = radius * (1 - .65f * f) * (.92f + .13f * Mathf.Sin(u - 1.8f * f));
            tint.a = strength * (1 - Ease(.09f, 1, f)) * fade * Ease(-.012f, .047f, sample.time);
            float x = Mathf.Lerp(.83f, -1, f);
            Vertex(p - side * w, tint, x, -1, mode, flow);
            Vertex(p + side * w, tint, x, 1, mode, flow);
            if (i > 0) Join();
        }
    }

    static float R(float x) => Mathf.Repeat(Mathf.Sin(x * 34.19f + 1.4f) * 4561.75f, 1);

    void Flecks(Sample sample)
    {
        float age = now - sample.time;
        int n = (int)(sample.time * 109);
        for (int k = 0; k < 3; k++)
        {
            int id = n * 3 + k;
            float a = age / (Lifetime * (.53f + R(id + 4) * .5f));
            if (a > 1) continue;
            float x = (R(id + 1) > .5f ? 1 : -1) * (.20f + .77f * R(id + 12));
            float r = R(id + 9);
            var p = sample.point + side * (Span * x + x * .23f * a) + forward * (-.16f - x * x * .73f + .24f * a)
                + up * (.047f + (r - .5f) * a * .69f + .26f * a - .08f * a * a);
            var tint = new Color(2.2f, .22f + .44f * r, .051f, .91f * Glow * Ease(0, .20f, a) * (1 - Ease(.26f, 1, a)));
            var d = forward * (.04f + .113f * r) * (1 - .74f * a);
            var w = side * (.009f + .021f * r);
            Vertex(p - d - w, tint, -1, -1, Streak, 0);
            Vertex(p - d + w, tint, -1, 1, Streak, 0);
            Vertex(p + d - w, tint, 1, -1, Streak, 0);
            Vertex(p + d + w, tint, 1, 1, Streak, 0);
            Join();
        }
    }

    // 맞은 지점부터 양쪽으로 갈라져 나간다. 검기의 기울기와 월드 좌표를 그대로 쓴다.
    void BreakFront(Camera view, float elapsed)
    {
        Vector3 normal = view.transform.forward;
        float burst = 1 - Ease(.013f, .096f, elapsed);
        if (burst > 0)
        {
            Vector3 center = point - forward * .06f;
            var edge = Vector3.Cross(normal, side).normalized;
            Quad(center, side * .562f, edge * .328f, new Color(2.15f, .21f, .03f, burst * .804f), Halo);
            Quad(center, side * (.54f - .26f * burst), edge * .045f,
                new Color(2.7f, 1.94f, 1.33f, burst * .89f), Halo);
        }
        Fracture(normal, elapsed);
        if (elapsed < .247f)
        {
            for (int sign = -1; sign <= 1; sign += 2)
            {
                float a = Mathf.Clamp01(elapsed / (sign > 0 ? .219f : .247f));
                float split = a * (1.66f - .66f * a);
                Crescent(sign, a, split, .288f, Wisp, new Color(1.83f, .074f, .01f), .84f);
                Crescent(sign, a, split, .128f, Halo, new Color(2.03f, .095f, .012f), .96f);
                Crescent(sign, a, split, .048f, Streak, new Color(3.04f, 2.1f, 1.61f), .97f);
            }
        }
        for (int k = 0; k < 34; k++)
        {
            // 충돌 지점에서 밝은 파편은 먼저, 양 날 끝의 작은 불씨는 뒤따라 떨어진다.
            float u = R(11 + k * 13);
            float life = .187f + .13f * R(53 + k * 7);
            float a = (elapsed - u * .048f) / life;
            if (a < 0 || a >= 1) continue;
            int sign = (k & 1) == 0 ? -1 : 1;
            float speed = R(74 + k * 19);
            Vector3 origin = point + side * (sign * u * Span * .89f) - forward * (.06f + u * u * .49f);
            Vector3 drift = forward * (.38f + speed * 1.12f)
                + side * (sign * (.19f + .86f * R(62 + k * 3))) + up * (R(k * 5 + 6) * 1.45f - .44f);
            Vector3 p = origin + drift * (a * (1.86f - .86f * a)) - Vector3.up * (.49f * a * a);
            Vector3 tangent = drift * (1.86f - 1.72f * a) - Vector3.up * (.98f * a);
            Vector3 width = Vector3.Cross(normal, tangent).normalized;
            float scale = .71f + .55f * R(k + 94);
            float spark = Ease(0, .075f, a) * (1 - Ease(.21f, 1, a));
            var ray = tangent.normalized * ((.047f + .16f * speed) * (1 - a) * scale);
            var tint = k % 3 == 0 ? new Color(2.67f, 1.84f, 1.11f) : new Color(2.59f, .37f, .08f);
            tint.a = .98f * spark;
            Quad(p, ray, width * (.03f * scale), tint, Streak);
            Quad(p, ray * .84f, width * (.066f * scale), new Color(1.94f, .1f, .01f, spark * .59f), Halo);
        }
    }

    // 충돌한 날을 따라 속도가 다른 조각이 흩어진다. 중심부는 금방 비워 피격 동작을 살린다.
    void Fracture(Vector3 normal, float elapsed)
    {
        if (elapsed >= .19f) return;
        for (int i = 0; i < 11; i++)
        {
            int sign = (i & 1) == 0 ? -1 : 1;
            float mix = R(7 + i * 23);
            float t = (elapsed - .009f - mix * .027f) / (.101f + R(55 + i) * .05f);
            if (t < 0 || t >= 1) continue;
            float size = .4f + .6f * R(72 + i * 3);
            float u = .045f + .8f * mix;
            float sweep = t * (2 - t);
            Vector3 origin = point + side * (sign * Span * u) - forward * (.06f + u * u * .7f);
            Vector3 velocity = side * (sign * (.18f + .27f * size))
                + forward * (.55f + .42f * size) + up * (R(i + 54) - .54f) * .95f;
            Vector3 tip = origin + velocity * (.06f + .94f * sweep);
            Vector3 ray = velocity * (size * .40f * (1 - t));
            Vector3 width = Vector3.Cross(normal, velocity).normalized * (.047f * size * (1 - .65f * t));
            float alpha = Ease(0, .129f, t) * (1 - Ease(.32f, 1, t));
            Quad(tip - ray, ray * 1.09f, width * 2.6f, new Color(2.1f, .12f, .04f, alpha * .77f), Wisp);
            Quad(tip - ray, ray, width, new Color(2.61f, 1.62f, 1.09f, alpha), Streak);
        }
    }

    void Crescent(int sign, float a, float split, float width, int mode, Color tint, float strength)
    {
        float fade = strength * Ease(0, .14f, a) * (1 - Ease(.42f, 1, a));
        if (fade <= .002f) return;
        const int segments = 16;
        for (int j = 0; j <= segments; j++)
        {
            float t = j / (float)segments;
            float u = Mathf.Lerp(.013f + .591f * split * (.76f + .24f * split), 1.02f, t);
            float spread = u * Span * (1 + .24f * split);
            float depth = -.11f - .87f * u * u + split * (.62f + 1.01f * u);
            float curl = .06f + split * (.08f + .20f * u);
            Vector3 p = point + side * (sign * spread) + forward * depth + up * (sign * curl);
            Vector3 w = (forward + side * (sign * (1.29f * u - .51f * split))).normalized
                * (width * (1 - .61f * a));
            float flakes = Mathf.Lerp(1, .067f + .933f * R(j * 11 + sign), Ease(.09f, .66f, a));
            tint.a = fade * flakes * (1 - Ease(.87f, 1, t));
            float flow = sign + now * 1.8f;
            Vertex(p - w, tint, t * 2 - 1, -1, mode, flow);
            Vertex(p + w, tint, t * 2 - 1, 1, mode, flow);
            if (j > 0) Join();
        }
    }

    void Quad(Vector3 p, Vector3 d, Vector3 w, Color tint, int mode)
    {
        Vertex(p - d - w, tint, -1, -1, mode, 0);
        Vertex(p - d + w, tint, -1, 1, mode, 0);
        Vertex(p + d - w, tint, 1, -1, mode, 0);
        Vertex(p + d + w, tint, 1, 1, mode, 0);
        Join();
    }

    void Vertex(Vector3 p, Color tint, float x, float y, int mode, float flow)
    {
        positions.Add(local.MultiplyPoint3x4(p));
        colors.Add(ImpactPalette.Trail(tint));
        coords.Add(new Vector4(x, y, mode, flow));
    }

    void Join()
    {
        int j = positions.Count - 4;
        indices.Add(j); indices.Add(j + 1); indices.Add(j + 2);
        indices.Add(j + 1); indices.Add(j + 3); indices.Add(j + 2);
    }
}
