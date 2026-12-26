using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

// 광전사의 지면 마법. 지면과 표적은 시전할 때, 착탄은 투사체에서 받은 순간에 고정한다.
internal sealed class BerserkerFissure
{
    const int Steps = 33;
    const int Rocks = 36;
    static readonly Color Red = new(1f, .045f, .008f);
    static readonly Color Hot = new(1.06f, .397f, .055f);
    static readonly Color Pearl = new(1f, .739f, .242f);
    static readonly Color Rim = new(1.36f, .06f, .004f);
    static readonly Color Core = new(1.37f, .416f, .053f);

    readonly BerserkerActor owner;
    readonly Material lines;
    readonly Mesh mesh = new() { name = "Molten fault" };
    readonly List<Vector3> vertices = new(3072);
    readonly List<Color> colors = new(3072);
    readonly List<Vector4> uv = new(3072);
    readonly List<int> indices = new(4608);
    readonly Vector3[] path = new Vector3[Steps + 1], elbows = new Vector3[Steps + 1], twigs = new Vector3[Steps + 1];
    readonly Vector3[] origins = new Vector3[137];
    readonly StoneBatch[] groups = new StoneBatch[6];

    Vector3 start, end, along, side, right, up, eye;
    float started, duration, arrived;
    bool active, landed;
    Bounds bounds;

    // 두 바위 메시 × 세 가지 암석 표면. 바위마다 오브젝트를 만들지 않는다.
    sealed class StoneBatch
    {
        readonly Mesh shape;
        readonly Vector3 unit, center;
        readonly Matrix4x4[] pieces = new Matrix4x4[Rocks / 6];
        readonly MaterialPropertyBlock properties = new();
        readonly Material material;
        int count;

        internal StoneBatch(Mesh shape, Material material, Color tint)
        {
            this.shape = shape;
            this.material = material;
            var size = shape.bounds.size;
            center = shape.bounds.center;
            unit = new Vector3(1 / Max(.02f, size.x), 1 / Max(.02f, size.y), 1 / Max(.02f, size.z));
            properties.SetColor("_BaseColor", tint);
            properties.SetVector("_BaseMap_ST", new Vector4(1, 1.16f, .27f * tint.r, .42f * tint.g));
        }

        internal void Add(Vector3 ground, Quaternion rotation, Vector3 stretch)
        {
            var scale = Vector3.Scale(stretch, unit);
            var offset = rotation * Vector3.Scale(center, scale);
            pieces[count++] = Matrix4x4.TRS(ground - offset, rotation, scale);
        }

        internal void Draw(Camera view, Bounds bounds, int layer)
        {
            if (count == 0) return;
            var p = new RenderParams(material)
            {
                camera = view, layer = layer, worldBounds = bounds, matProps = properties,
                shadowCastingMode = ShadowCastingMode.On, receiveShadows = true
            };
            if (SystemInfo.supportsInstancing && material.enableInstancing)
                Graphics.RenderMeshInstanced(p, shape, 0, pieces, count);
            else
                for (int i = 0; i < count; i++) Graphics.RenderMesh(p, shape, 0, pieces[i]);
            count = 0;
        }
    }

    internal BerserkerFissure(BerserkerActor hero, Material glow, Material basalt, Mesh a, Mesh b)
    {
        owner = hero;
        lines = glow;
        mesh.MarkDynamic();
        Color[] hues = { new(1.22f, .976f, .89f), new(1.385f, 1.11f, .97f), new(1.60f, 1.27f, 1.013f) };
        for (int i = 0; i < groups.Length; i++) groups[i] = new StoneBatch(i % 2 == 0 ? a : b, basalt, hues[i % 3]);
    }

    internal void Clear() => active = false;
    internal void Dispose() => Object.Destroy(mesh);

    static float Ease(float a, float b, float t) => SmoothStep(0, 1, InverseLerp(a, b, t));

    // 한 번 정한 파편의 방향은 잔상이 끝날 때까지 유지한다. 전투 난수는 소비하지 않는다.
    static float Noise(int seed)
    {
        uint x = unchecked((uint)(7919 * seed + 779));
        x ^= x << 13;
        x ^= x >> 17;
        x ^= x << 5;
        return (x % 65536) / 65536f;
    }

    Vector3 Point(float t, float x)
    {
        Vector3 p = Vector3.LerpUnclamped(start, end, t) + side * x;
        p.y = owner.Floor(p) + .042f;
        return p;
    }

    internal void Open(Vector3 first, Vector3 target, float flight)
    {
        start = first;
        end = target;
        end.y = owner.Floor(end) + .025f;
        along = Vector3.ProjectOnPlane(end - start, Vector3.up).normalized;
        if (along.sqrMagnitude < .01f) along = owner.transform.forward;
        side = Vector3.Cross(Vector3.up, along);
        bounds = new Bounds(start, Vector3.zero);
        bounds.Encapsulate(end);
        bounds.Expand(5f);
        started = Time.time;
        duration = flight;
        active = true;
        landed = false;

        path[0] = Point(0, 0);
        for (int j = 1; j <= Steps; j++)
        {
            float t = j / (float)Steps;
            float offset = Sin(t * PI) * (.14f * Sin(t * 13) + .368f * (Noise(j * 27) - .5f) + .061f * Sin(t * 27));
            path[j] = Point(t, offset);
            if (j % 3 == 0) continue;
            int sign = j % 2 == 0 ? 1 : -1;
            elbows[j] = Point(t + .018f, offset + sign * (.184f + .262f * Noise(j * 34)));
            Vector3 twig = elbows[j] + side * sign * (.04f + .216f * Noise(j * 7)) + along * (.11f + .14f * Noise(j * 3));
            twig.y = owner.Floor(twig) + .03f;
            twigs[j] = twig;
        }
        for (int i = 0; i < origins.Length; i++)
            origins[i] = Point(i < 62 ? 1 : Noise(i * 92), (Noise(i * 58) - .5f) * .317f);
    }

    internal void Arrive()
    {
        if (!active || landed) return;
        arrived = Time.time;
        landed = true;
    }

    internal void Tick(Camera view, bool reduced)
    {
        if (!active) return;
        float age = Time.time - started;
        float hit = landed ? Time.time - arrived : age - duration - .017f;
        if (hit > .47f) { Clear(); return; }
        if (!view) return;
        var tr = view.transform;
        right = tr.right;
        up = tr.up;
        eye = tr.forward;
        vertices.Clear();
        colors.Clear();
        uv.Clear();
        indices.Clear();

        Fault(age, reduced);
        if (!reduced)
        {
            Contact(age, hit);
            Stones(age, hit);
            Sparks(age, hit);
            foreach (var group in groups) group.Draw(view, bounds, owner.gameObject.layer);
        }
        if (vertices.Count == 0) return;
        mesh.Clear();
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uv);
        mesh.SetColors(colors);
        mesh.SetTriangles(indices, 0, false);
        mesh.bounds = bounds;
        var p = new RenderParams(lines)
        {
            camera = view, layer = owner.gameObject.layer, worldBounds = bounds,
            shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false,
            lightProbeUsage = LightProbeUsage.Off, reflectionProbeUsage = ReflectionProbeUsage.Off
        };
        Graphics.RenderMesh(p, mesh, 0, Matrix4x4.identity);
    }

    void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color, float head, float tail, bool spark)
    {
        int i = vertices.Count;
        vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
        color.a = head; colors.Add(color); colors.Add(color);
        color.a = tail; colors.Add(color); colors.Add(color);
        float x = spark ? -1 : 0, kind = spark ? 1 : 0;
        uv.Add(new Vector4(x, -1, kind, 0)); uv.Add(new Vector4(x, 1, kind, 0));
        uv.Add(new Vector4(1, 1, kind, 0)); uv.Add(new Vector4(1, -1, kind, 0));
        indices.Add(i); indices.Add(i + 1); indices.Add(i + 2);
        indices.Add(i); indices.Add(i + 2); indices.Add(i + 3);
    }

    void Beam(Vector3 a, Vector3 b, float width, Color color, float head, float tail)
    {
        if (head <= .0001f && tail <= .0001f) return;
        var v = Vector3.Cross(b - a, eye).normalized * width;
        Quad(a - v, a + v, b + v, b - v, color, head, tail, false);
    }

    void Glow(Vector3 p, float width, Color c, float alpha)
    {
        if (alpha <= .0001f) return;
        var x = right * width;
        var y = up * width;
        Quad(p - x - y, p - x + y, p + x + y, p + x - y, c, alpha, alpha, true);
    }

    void Fault(float age, bool reduced)
    {
        // 앞쪽부터 밝아지고, 지나온 틈 속의 열만 잠시 남는다.
        for (int j = 1; j <= Steps; j++)
        {
            float time = age - j / (float)Steps * duration;
            float heat = Ease(-.023f, .009f, time) * (1 - Ease(.056f, .458f, time));
            if (heat <= 0) continue;
            Vector3 a = path[j - 1], b = path[j];
            float weight = .7f + Noise(j * 5) * .4f;
            float intensity = weight * heat * 1.05f;
            if (reduced)
            {
                Beam(a, b, .106f, Rim, intensity * .68f, intensity * .56f);
                continue;
            }
            float width = .313f + 1.14f * Noise(j * 2173);
            Beam(a, b, .296f * weight, Red, .52f * intensity, .44f * intensity);
            var ledge = Vector3.Lerp(a, b, .57f) + side * (.066f * (Noise(j * 11) - .5f));
            Beam(a, ledge, .133f * width, Rim, .865f * intensity, .83f * intensity);
            Beam(ledge, b, .163f * width, Rim, .83f * intensity, .79f * intensity);
            if (j % 3 != 1)
            {
                var notch = side * (.046f + .044f * Noise(j * 763)) * (j % 2 == 1 ? -1 : 1);
                Beam(a + notch, ledge + notch * 1.298f, .055f, Hot, .13f * intensity, .62f * intensity);
                Beam(ledge + notch * 1.298f, b + notch, .064f, Rim, .49f * intensity, .07f * intensity);
            }
            Beam(a, b, .044f * width, Core, .83f * intensity, .577f * intensity);
            if (j % 3 != 0)
            {
                Vector3 elbow = elbows[j], tip = twigs[j];
                Beam(b, elbow, .112f, Rim, .865f * intensity, .42f * intensity);
                if (j % 4 == 1)
                {
                    var stem = elbow + along * .274f + side * .09f * (j % 2 == 0 ? 1 : -1);
                    Beam(elbow, stem, .041f, Hot, .66f * intensity, .22f * intensity);
                    Beam(stem, tip + side * .154f, .033f, Rim, .39f * intensity, 0);
                }
                Beam(b, elbow, .026f, Core, .80f * intensity, .28f * intensity);
                Beam(elbow, tip, .037f, Rim, .79f * intensity, 0);
            }
            if (j % 2 == 0) Glow(b, .24f * weight, Hot, intensity * .49f);
        }
    }

    void Contact(float age, float hit)
    {
        float front = Clamp01((age + .009f) / Max(.04f, duration));
        Glow(Point(front, 0) + Vector3.up * .076f, .408f, Hot, .7f * (1 - Ease(.01f, .112f, hit)));
        float boom = Ease(-.005f, .019f, hit) * (1 - Ease(.04f, .19f, hit));
        Glow(end + Vector3.up * .08f, .591f, Red, boom * .84f);
        Glow(end + Vector3.up * .11f, .304f, Pearl, boom);
        float e = Ease(-.016f, .017f, hit) * (1 - Ease(.085f, .415f, hit));
        if (e <= 0) return;
        float reach = Ease(-.014f, .22f, hit);
        var mouth = end + Vector3.up * .047f;
        for (int j = 0; j < 11; j++)
        {
            float angle = j * 2.39996f + .343f;
            var dir = side * Cos(angle) + along * Sin(angle);
            var normal = Vector3.Cross(dir, Vector3.up);
            var v = end + dir * (.2f + (.59f + Noise(j * 177) * .66f) * reach);
            v.y = owner.Floor(v) + .047f;
            var mid = Vector3.Lerp(end, v, .52f) + normal * (.28f * (Noise(j * 377) - .5f));
            var edge = Vector3.Lerp(mid, v, .439f) + normal * (.226f * (Noise(j * 79) - .5f));
            Beam(mouth, mid, .157f, Red, e * .61f, e * .45f);
            Beam(mouth, mid, .068f, Hot, e * .89f, e * .69f);
            Beam(mid, edge, .051f, Hot, e * .7f, e * .39f);
            Beam(edge, v, .033f, Red, e * .72f, 0);
            if (j % 3 == 1) Beam(mid, v + along * .22f, .045f, Red, e * .61f, 0);
        }
    }

    void Stones(float age, float hit)
    {
        var across = Vector3.ProjectOnPlane(right, Vector3.up).normalized;
        var depth = Vector3.ProjectOnPlane(eye, Vector3.up).normalized;
        for (int j = 0; j < Rocks; j++)
        {
            int sign = j % 2 == 0 ? -1 : 1;
            float seed = Noise(j * 19 + 2), a = Noise(j * 317 + 6), b = Noise(j * 709 + 9);
            // 적 주위 10개, 균열 가장자리 13개, 포물선으로 날리는 잔돌 13개.
            float route = j < 10 ? 1 : j < 23 ? (j - 9f) / 14f : Noise(9 * j + 171);
            float delay = j < 10 ? hit + .045f - a * .036f : age - route * duration - .02f * a;
            float u = delay / (j < 10 ? .332f : j < 23 ? .31f : .424f);
            if (u < 0 || u >= 1) continue;
            Vector3 where, stretch;
            Quaternion angle;
            float height;
            if (j < 10)
            {
                int row = j / 2;
                float z = row switch { 0 => .83f, 1 => .54f, 2 => .23f, 3 => -.17f, _ => -.51f };
                float x = row switch { 0 => .47f, 1 => .69f, 2 => .916f, 3 => .814f, _ => .891f };
                where = end + across * sign * x * (.917f + .163f * b) + depth * (z + .183f * (a - .5f));
                where.y = owner.Floor(where) + .018f;
                float fade = Ease(.24f, .987f, u);
                float lift = Ease(0, .145f, u) * (1 - fade);
                float size = .51f * (.82f + .32f * seed);
                float width = .294f * (.74f + .40f * seed);
                float tilt = row switch { 0 => 13, 1 => 19, 2 => 31, 3 => 39, _ => 49 };
                angle = Quaternion.AngleAxis(-sign * (tilt + 8 * fade), depth) *
                        Quaternion.AngleAxis(10 + 14 * a, across) * Quaternion.Euler(0, 257 * b, 0);
                height = size * (.766f * lift - .515f);
                stretch = new Vector3(width, size, width * (.66f + .51f * a));

                var axis = angle * Vector3.up;
                var basePoint = where - depth * width * .36f - across * sign * .026f;
                var line = basePoint + axis * (size * .653f * lift);
                var nick = basePoint + axis * (.329f * lift * size) + across * sign * .056f;
                float emit = lift * (1 - Ease(.224f, .793f, u));
                Beam(basePoint, nick, .103f, new Color(1, .123f, .012f), .85f * emit, .52f * emit);
                Beam(nick, line, .058f, Hot, .766f * emit, 0);
                Beam(basePoint + across * .065f, line + across * .152f, .056f, Red, .844f * emit, 0);
                Glow(basePoint, .423f, Hot, lift * .92f);
            }
            else if (j < 23)
            {
                where = Point(route, sign * (a * .273f + .084f));
                float size = .397f * (.495f + .655f * b);
                float lift = Ease(0, .147f, u) * (1 - Ease(.14f, .924f, u));
                height = size * (lift * .766f - .503f);
                angle = Quaternion.AngleAxis(-sign * (14f + 14f * b), along) *
                        Quaternion.AngleAxis(23f + 24f * a, side) * Quaternion.Euler(0, a * 340, 0);
                stretch = new Vector3(size * .68f, size, size * .83f);
            }
            else
            {
                where = Point(route + u * .086f, sign * (.088f + u * .65f * b));
                height = 4 * u * (1 - u) * (.274f + .46f * seed);
                angle = Quaternion.Euler(a * 224 + u * 333, b * 246 + u * 342, seed * 310);
                stretch = Vector3.one * (.054f + .086f * b) * (1 - Ease(.64f, 1, u));
            }
            groups[j % groups.Length].Add(where + Vector3.up * height, angle, stretch);
        }
    }

    void Sparks(float age, float hit)
    {
        for (int j = 0; j < origins.Length; j++)
        {
            bool burst = j < 62;
            float time = (burst ? hit : age - Noise(j * 92) * duration) - Noise(j * 125 + 3) * .05f;
            float t = time / (.166f + Noise(j * 271) * .228f);
            if (t < 0 || t > 1) continue;
            float angle = 2.39996f * j;
            var flat = side * Sin(angle) + along * Cos(angle);
            var velocity = flat * (.128f + .97f * Noise(j * 239 + 2)) * (burst ? 1 : .639f);
            float y = (burst ? .316f : .126f) + Noise(2 + 17 * j) * (burst ? .83f : .53f);
            var center = origins[j] + velocity * t + Vector3.up * (4 * y * t * (1 - t));
            var delta = velocity + Vector3.up * (4 * y * (1 - 2 * t));
            float shine = (1 - Ease(.29f, .98f, t)) * (.6f + .6f * Noise(94 + 69 * j));
            var flame = j % 5 == 0 ? Pearl : j % 3 == 0 ? Red : Hot;
            Glow(center, .025f + .043f * Noise(j * 15 + 9), flame, shine);
            if (j % 3 == 0) Beam(center - delta * .043f, center, .015f, flame, 0, shine);
        }
    }
}
