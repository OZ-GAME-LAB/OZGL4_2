using System.Collections.Generic;
using UnityEngine;

namespace GameLab.UI
{
    // 파편은 월드 공간에서 날아간다. 얇은 궤적과 미세한 불티를 한 메시로 그린다.
    internal sealed class CombatShards
    {
        struct Fragment
        {
            public Vector3 origin, velocity, curve;
            public float delay, life, drag, width, tail, gravity, phase;
            public Color color;
        }

        const int Ribbons = 20;
        const int Count = 188;
        readonly Fragment[] batch = new Fragment[Count];
        readonly List<Vector3> points = new(1152);
        readonly List<Vector4> uv = new(1152);
        readonly List<Color32> colors = new(1152);
        readonly List<int> indices = new(3072);
        readonly MeshFilter output;
        readonly MeshRenderer renderer;
        readonly Mesh mesh;
        Vector3 eye, right, up;
        float began, floor, size;
        int activeCount, ticked;
        bool plunge;

        public CombatShards(MeshFilter output)
        {
            this.output = output;
            renderer = output.GetComponent<MeshRenderer>();
            mesh = new Mesh { name = "Contact glints" };
            mesh.MarkDynamic();
            output.sharedMesh = mesh;
        }

        public void Dispose() => Object.Destroy(mesh);

        public void Show(Camera view, Vector3 direction, float ground, float strength, int adventurer, Color ink, ImpactPath path)
        {
            if (!view) return;
            var tr = view.transform;
            right = tr.right;
            up = tr.up;
            eye = -tr.forward;
            bool shadow = adventurer == 4;
            bool silver = adventurer == 3;
            bool shot = path == ImpactPath.Shot;
            bool thrust = path == ImpactPath.Thrust;
            bool spiral = shadow && path == ImpactPath.Magic;
            plunge = path == ImpactPath.Dive;
            size = strength * (shot ? 1.12f : 1);
            floor = ground + .04f;
            began = Time.time;
            float angle = Vector3.SignedAngle(right, Vector3.ProjectOnPlane(direction, eye), -eye) * Mathf.Deg2Rad;
            if (silver && path == ImpactPath.Slash) angle = .18f;
            Vector3 axis = right * Mathf.Cos(angle) + up * Mathf.Sin(angle);
            Vector3 side = Vector3.Cross(axis, eye);
            Vector3 location = output.transform.position;
            float bias = Random.Range(-.16f, .16f);

            float pixel = view.orthographic ? view.orthographicSize / 540f :
                Vector3.Dot(location - tr.position, tr.forward) * Mathf.Tan(view.fieldOfView * .5f * Mathf.Deg2Rad) / 540f;
            bool signature = shadow || silver;
            activeCount = signature ? Count : 98;
            for (int i = 0; i < activeCount; i++)
            {
                bool streak = i < Ribbons;
                bool main = i < 3;
                bool returnSpray = i % 5 == 4;
                float spread = main ? .23f : thrust ? .39f : shot ? .46f : plunge ? .72f : .95f;
                float theta = bias + Random.Range(-spread, spread);
                if (!streak && i % 8 < 3) theta *= .41f;
                if (i % 4 == 3) theta = plunge ? Random.Range(-1.45f, 1.45f) : Random.Range(-2.4f, 2.4f);
                if (spiral) theta += i % 3 * 2.0944f + Random.Range(-.55f, .55f);
                if (returnSpray) theta += Mathf.PI;
                var radial = axis * Mathf.Cos(theta) + side * Mathf.Sin(theta);
                var lateral = Vector3.Cross(radial, eye);
                float reach = main ? (i == 0 ? 2.79f : 2.41f) : Random.Range(.72f, 3f);
                if (Vector3.Dot(radial, up) > .66f) reach *= .78f;
                float bend = spiral ? Random.Range(.18f,.78f) : thrust ? Random.Range(-.1f,.1f) :
                    shadow ? Random.Range(-.25f,.31f) : Random.Range(-.137f, .195f);
                float shade = Random.value;
                var tint = shadow
                    ? Color.Lerp(new Color(.32f,.032f,.98f), new Color(1f,.17f,.61f), shade)
                    : Color.Lerp(new Color(.096f,.39f,.96f), new Color(.52f,.92f,1), shade);
                if (!shadow && !silver)
                    tint = Color.Lerp(ink, ink.b > ink.r ? Color.white : new Color(1f,.72f,.22f), shade * .47f);
                if (i % 6 == 2) tint = Color.Lerp(tint, Color.white, .6f);

                batch[i] = new Fragment
                {
                    origin = location + eye * Random.Range(.035f, .245f) +
                        (spiral ? lateral * Random.Range(-.27f,.27f) : radial * Random.Range(0,.18f)),
                    velocity = (radial * reach + eye * Random.Range(-1.18f, 1.15f)) * size,
                    curve = lateral * (size * bend) + eye * Random.Range(-.3f,.33f),
                    delay = main ? 0 : Random.Range(-.01f, streak ? .033f : .064f),
                    life = main ? .179f : streak ? Random.Range(.136f,.281f) : Random.Range(.262f,.562f),
                    drag = Random.Range(1.8f,3.1f),
                    width = pixel * (streak ? Random.Range(1.16f,1.98f) : Random.Range(1.84f,3.58f)),
                    tail = (main ? .146f : Random.Range(.033f,.101f)) * (signature ? 1 : .64f),
                    gravity = streak ? .33f : Random.Range(.51f,1.36f),
                    phase = Random.Range(0f,6.283f),
                    color = tint
                };

                // 여러 가닥이 같은 궤도에서 갈라져 나온다. 크기 대신 거리와 잔광으로 강도를 표현한다.
                int trail = (i - Ribbons) % 7;
                if (trail > 0 && trail < 5)
                {
                    ref var glint = ref batch[i];
                    ref readonly var lead = ref batch[i - trail];
                    glint.origin = lead.origin;
                    glint.velocity = lead.velocity * (1 - .071f * trail) + Random.insideUnitSphere * .18f;
                    glint.delay = lead.delay + trail * .003f;
                    glint.drag = lead.drag;
                    glint.life = lead.life * Random.Range(.84f, 1.07f);
                    glint.curve = lead.curve * Random.Range(.75f, 1.23f) + Random.insideUnitSphere * .09f;
                    glint.gravity = lead.gravity * Random.Range(.78f, 1.29f);
                }
            }
            // 한 무리의 궤도를 다 만든 뒤 줄여야 뒤따르는 불티에 배율이 중복되지 않는다.
            if (shadow)
            {
                for (int i = 0; i < activeCount; i++)
                {
                    ref var part = ref batch[i];
                    part.origin = location + (part.origin - location) * LuciaContact.ImpactScale;
                    part.velocity *= LuciaContact.ImpactScale;
                    part.curve *= LuciaContact.ImpactScale;
                    part.gravity *= LuciaContact.ImpactScale;
                    part.width *= LuciaContact.ImpactScale;
                }
            }
            renderer.enabled = true;
            ticked = -1;
            Tick();
        }

        Vector3 Position(in Fragment f, float t)
        {
            float q = 1f - Mathf.Pow(1f - t, f.drag);
            var p = f.origin + f.velocity * q + f.curve * (4 * q * (1 - q));
            p.y -= f.gravity * t * t * size;
            if (p.y < floor)
            {
                float travel = floor - p.y;
                p.y = floor;
                if (plunge)
                {
                    // 착지 지점에서 일부만 짧게 튕긴 뒤 바닥으로 가라앉는다.
                    float drift = Mathf.Sin(f.phase);
                    p += right * (travel * .43f * drift);
                    p.y += Mathf.Max(0, travel * (.67f - travel * .61f)) * Mathf.Abs(drift);
                }
            }
            return p;
        }

        public void Tick()
        {
            if (!renderer.enabled || ticked == Time.frameCount) return;
            ticked = Time.frameCount;
            float time = Time.time - began + .009f;
            if (time > .705f)
            {
                renderer.enabled = false;
                return;
            }
            points.Clear();
            uv.Clear();
            colors.Clear();
            indices.Clear();
            var local = output.transform.worldToLocalMatrix;
            for (int i = 0; i < activeCount; i++)
            {
                ref readonly var f = ref batch[i];
                float t = (time - f.delay) / f.life;
                if (t <= 0 || t >= 1) continue;
                float fade = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.29f, 1, t));
                bool ribbon = i < Ribbons;
                int count = ribbon ? 9 : 1;
                float start = Mathf.Max(0, t - f.tail);
                float glint = .5f + .5f * Mathf.Cos(f.phase + t * (10.7f + f.phase));
                var head = Position(f, t);
                var color = f.color;
                color.a = fade;
                if (ribbon) color.a *= i < 3 ? 1 : .77f;
                else color.a *= Mathf.Min(1, t * 13);
                for (int k = 0; k <= count; k++)
                {
                    float u = (float)k / count;
                    Vector3 p, span;
                    if (ribbon)
                    {
                        float a = Mathf.Lerp(start, t, u);
                        p = Position(f, a);
                        var tangent = Position(f, Mathf.Min(a + .006f, 1)) - p;
                        span = Vector3.Cross(tangent, eye).normalized * f.width;
                    }
                    else
                    {
                        p = head + right * ((u * 2 - 1) * f.width);
                        span = up * f.width;
                    }
                    int before = points.Count;
                    points.Add(local.MultiplyPoint3x4(p - span));
                    points.Add(local.MultiplyPoint3x4(p + span));
                    float face = ribbon ? 0 : 1;
                    uv.Add(new Vector4(u, -1, face, glint));
                    uv.Add(new Vector4(u, 1, face, glint));
                    colors.Add(color);
                    colors.Add(color);
                    if (k == 0) continue;
                    indices.Add(before - 2); indices.Add(before); indices.Add(before - 1);
                    indices.Add(before - 1); indices.Add(before); indices.Add(before + 1);
                }
            }
            mesh.Clear();
            mesh.SetVertices(points);
            mesh.SetColors(colors);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(indices, 0);
        }
    }
}
