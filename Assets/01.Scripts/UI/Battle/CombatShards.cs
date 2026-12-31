using System.Collections.Generic;
using UnityEngine;

namespace GameLab.UI
{
    // 파편은 월드 공간에서 날아간다. 얇은 궤적과 미세한 불티를 한 메시로 그린다.
    internal sealed partial class CombatShards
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
        ImpactResult result;
        ImpactContact contact;
        Vector3 origin, stroke;
        Color dye;
        float pixelSize;

        public CombatShards(MeshFilter output)
        {
            this.output = output;
            renderer = output.GetComponent<MeshRenderer>();
            mesh = new Mesh { name = "Contact glints" };
            mesh.MarkDynamic();
            output.sharedMesh = mesh;
        }

        public void Dispose() => Object.Destroy(mesh);

        public void Show(Camera view, Vector3 direction, float ground, float strength, int adventurer, Color ink, ImpactPath path, ImpactResult outcome, ImpactContact contact)
        {
            if (view && tracing && style == AttackStyle.Melee && adventurer == 1 && form && form.enabled)
            {
                tracing = false;
                following = true;
            }
            else EndTrace();
            if (!view) return;
            adventurerStrike = adventurer == 1;
            if (adventurerStrike) crystal = Facet(ink);
            weapon = path;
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
            bool groundHit = contact == ImpactContact.Heavy && path is ImpactPath.Slash or ImpactPath.Thrust or ImpactPath.Dive;
            size = strength * (shot ? 1.12f : 1);
            floor = ground + .04f;
            began = Time.time;
            float angle = Vector3.SignedAngle(right, Vector3.ProjectOnPlane(direction, eye), -eye) * Mathf.Deg2Rad;
            if (silver && path == ImpactPath.Slash) angle = .18f;
            bool riposte = path == ImpactPath.Riposte;
            if (riposte) angle = Vector3.Dot(direction, right) >= 0 ? .48f : Mathf.PI - .48f;
            if (adventurerStrike)
            {
                if (path == ImpactPath.Slash) angle = .69f;
                else if (hasFlightAxis) angle = Mathf.Atan2(Vector3.Dot(flightAxis, up), Vector3.Dot(flightAxis, right));
                size *= shot ? .83f : path == ImpactPath.Magic ? .65f : .78f;
            }
            hasFlightAxis = false;
            Vector3 axis = right * Mathf.Cos(angle) + up * Mathf.Sin(angle);
            Vector3 side = Vector3.Cross(axis, eye);
            Vector3 location = output.transform.position;
            float bias = Random.Range(-.16f, .16f);

            float pixel = view.orthographic ? view.orthographicSize / 540f :
                Vector3.Dot(location - tr.position, tr.forward) * Mathf.Tan(view.fieldOfView * .5f * Mathf.Deg2Rad) / 540f;
            bool signature = shadow || silver;
            result = outcome;
            this.contact = contact;
            if (adventurerStrike || riposte || outcome != ImpactResult.Normal ||
                contact is ImpactContact.Block or ImpactContact.Resist)
            {
                // 같은 메시의 불티 일부를 깨진 조각이나 검 끝의 잔광으로 바꾼다.
                // 반격은 돌진 중 움츠린 몸과 방패에 가리지 않도록 앞면에 맞춘다.
                origin = riposte ? Vector3.MoveTowards(location, tr.position, .76f) : location + eye * .32f;
                if (outcome == ImpactResult.Stagger)
                    origin = view.orthographic ? location + eye * 1.02f : Vector3.MoveTowards(location, tr.position, 1.02f);
                pixelSize = pixel;
                if (outcome == ImpactResult.Kill)
                    origin = view.orthographic ? location + eye * .82f : Vector3.MoveTowards(location, tr.position, .82f);
                stroke = axis;
                dye = outcome == ImpactResult.BossKill ? ink : ImpactPalette.Contact(adventurer, ink, false);
            }
            activeCount = signature ? Count : adventurerStrike ? (shot ? 118 : 146) : 98;
            if (contact == ImpactContact.Hit && path != ImpactPath.Magic) activeCount -= signature ? 35 : 14;
            if (riposte) activeCount = 63;
            if (contact == ImpactContact.Block) activeCount = 69;
            if (contact == ImpactContact.Resist)
                activeCount = Mathf.Min(activeCount, 90);
            for (int i = 0; i < activeCount; i++)
            {
                bool streak = i < Ribbons;
                bool main = i < 3;
                bool returnSpray = i % 5 == 4;
                float spread = main ? .23f : thrust ? .39f : shot ? .46f : plunge ? .72f : .95f;
                if (adventurerStrike) spread = main ? .105f : shot ? .24f : .57f;
                if (riposte) spread = main ? .095f : .48f;
                float theta = bias + Random.Range(-spread, spread);
                if (!streak && i % 8 < 3) theta *= .41f;
                if (i % 4 == 3) theta = plunge ? Random.Range(-1.45f, 1.45f) : Random.Range(-2.4f, 2.4f);
                if (spiral) theta += i % 3 * 2.0944f + Random.Range(-.55f, .55f);
                if (contact == ImpactContact.Hit && path != ImpactPath.Magic && !main)
                    theta *= i % 4 == 3 ? .79f : .7f;
                if (returnSpray) theta += Mathf.PI;
                bool dew = adventurerStrike && path == ImpactPath.Magic;
                if (dew) theta = i * 2.39996f + theta * .33f;
                // 새 발광을 쌓지 않고 앞의 세 가닥만 무기 방향에 모은다. 장미 나선과 방어 파편은 그대로 둔다.
                bool edge = main && adventurer != 0 && !spiral && !dew && !plunge;
                if (edge) theta = (i - 1) * (shot || thrust ? .076f : .133f) + theta * .18f;
                // 막은 불티는 방패에 닿은 각도에서 양쪽 테두리를 따라 튕긴다.
                if (contact == ImpactContact.Block)
                {
                    float arc = main ? 1.31f : i % 6 == 4 ? .47f : 1.22f;
                    theta = ((i & 1) == 0 ? arc : -arc) + theta * (main ? .28f : .18f);
                }
                var radial = axis * Mathf.Cos(theta) + side * Mathf.Sin(theta);
                if (contact == ImpactContact.Resist)
                {
                    // 방어에 걸린 검끝에서 짧게 튀고 일부만 진행 방향으로 빠진다.
                    float sign = (i & 1) == 0 ? 1 : -1;
                    float deflected = i % 5 == 2 ? .89f : -.76f;
                    radial = (axis * deflected + side * (.71f * sign) + radial * .42f).normalized;
                }
                var lateral = Vector3.Cross(radial, eye);
                float reach = main ? (i == 0 ? 2.79f : 2.41f) : Random.Range(.72f, 3f);
                if (Vector3.Dot(radial, up) > .66f) reach *= .78f;
                float bend = spiral ? Random.Range(.18f,.78f) : thrust ? Random.Range(-.1f,.1f) :
                    shadow ? Random.Range(-.25f,.31f) : Random.Range(-.137f, .195f);
                if (dew) bend = Random.Range(.21f, .57f);
                float shade = Random.value;
                var tint = shadow
                    ? Color.Lerp(new Color(.32f,.032f,.98f), new Color(1f,.17f,.61f), shade)
                    : Color.Lerp(new Color(.096f,.39f,.96f), new Color(.52f,.92f,1), shade);
                if (!shadow && !silver)
                    tint = Color.Lerp(ink, ink.b > ink.r ? Color.white : new Color(1f,.72f,.22f), shade * .47f);
                if (adventurerStrike || adventurer == 6)
                    tint = Color.Lerp(ink * ink, ink, shade);
                if (edge)
                {
                    tint = Color.Lerp(tint, ink, .58f);
                    reach *= i == 1 ? 1.12f : .93f;
                }
                else if (i % 6 == 2) tint = Color.Lerp(tint, Color.white, .6f);

                if (contact == ImpactContact.Hit && path != ImpactPath.Magic && !main)
                    reach *= returnSpray ? .54f : streak ? .92f : .81f;
                batch[i] = new Fragment
                {
                    origin = (riposte ? origin : location) + eye * Random.Range(.035f, .245f) +
                        (spiral ? lateral * Random.Range(-.27f,.27f) : radial * Random.Range(0,.18f)),
                    velocity = (radial * reach + eye * Random.Range(-1.18f, 1.15f)) * size,
                    curve = lateral * (size * bend) + eye * Random.Range(-.3f,.33f),
                    delay = main ? 0 : Random.Range(-.01f, streak ? .033f : .064f),
                    life = main ? .179f : streak ? Random.Range(.136f,.281f) : Random.Range(.262f,.562f),
                    drag = Random.Range(1.8f,3.1f),
                    width = pixel * (streak ? Random.Range(1.16f,1.98f) : Random.Range(1.84f,3.58f)),
                    tail = (main ? (edge ? .215f : .146f) : Random.Range(.033f,.101f)) * (signature ? 1 : .64f),
                    gravity = streak ? .33f : Random.Range(.51f,1.36f),
                    phase = Random.Range(0f,6.283f),
                    color = ImpactPalette.Contact(adventurer, tint, main)
                };

                // 여러 가닥이 같은 궤도에서 갈라져 나온다. 크기 대신 거리와 잔광으로 강도를 표현한다.
                if (contact == ImpactContact.Block)
                {
                    ref var spark = ref batch[i];
                    spark.velocity *= streak ? .86f : .72f;
                    spark.life *= streak ? .74f : .65f;
                    spark.drag *= 1.13f;
                    spark.delay *= .56f;
                    spark.curve += axis * (size * .096f);
                    spark.gravity *= .57f;
                    if (main) spark.tail = .23f;
                }

                int trail = (i - Ribbons) % 7;
                if (contact == ImpactContact.Resist)
                {
                    ref var spark = ref batch[i];
                    spark.velocity *= main ? .8f : .62f;
                    spark.curve *= .48f;
                    spark.life *= streak ? .79f : .76f;
                    spark.delay *= .69f;
                    spark.gravity *= .74f;
                    if (main) spark.tail = .20f;
                }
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
            if (contact == ImpactContact.Breach)
            {
                activeCount = 83;
                for (int i = 0; i < activeCount; i++)
                {
                    ref var shard = ref batch[i];
                    int group = i < Ribbons ? i : (i - Ribbons) / 7;
                    float s = (group & 1) == 0 ? 1 : -1;
                    float spread = .18f + Mathf.Abs(Vector3.Dot(shard.velocity, side)) * .5f;
                    bool rim = group % 4 == 3;
                    var drift = rim ? axis * .36f : -axis * (i < 3 ? 1.76f : 1.02f);
                    shard.velocity = shard.velocity * .23f + (drift + side * (spread * s)) * size;
                    shard.curve += up * (.13f * size);
                    shard.gravity *= rim ? 1.36f : 1.87f;
                    shard.delay *= rim ? .35f : .86f;
                    if (i < 3) shard.tail = .23f;
                    if (rim) shard.color = Color.Lerp(shard.color, Color.white, .56f);
                }
            }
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
            if (groundHit)
            {
                plunge = true;
                activeCount = Mathf.Min(activeCount, 118);
                // 칼날이 떨어진 뒤 큰 불티는 바닥으로, 작은 불티는 낮게 양옆으로 튄다.
                for (int i = 3; i < activeCount; i++)
                {
                    ref var piece = ref batch[i];
                    int cluster = i < Ribbons ? i : (i - Ribbons) / 7;
                    float sign = (cluster & 1) == 0 ? 1 : -1;
                    bool low = cluster % 3 != 0;
                    float scale = shadow ? size * LuciaContact.ImpactScale : size;
                    float gain = (low ? 1.57f : .68f) * scale;
                    piece.velocity = piece.velocity * .29f + right * (sign * gain) - up * ((low ? .55f : 1.15f) * scale);
                    piece.curve += up * (low ? .10f : -.12f) * scale;
                    piece.gravity *= 1.68f;
                    if (low) piece.delay += .026f;
                    if (i < Ribbons) piece.tail *= 1.22f;
                }
            }
            if (result != ImpactResult.Normal) activeCount -= 48;
            renderer.enabled = true;
            ticked = -1;
            Tick(false);
            // 접촉 이벤트는 뼈대 평가 도중에 온다. 실제 검끝은 LateUpdate에서 한 번 더 맞춘다.
            if (following) ticked = -1;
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

        // 타격점의 깊이에서 FHD 픽셀을 월드 거리로 바꾼다. 명패 쪽은 비워 둔다.
        void Accent(Matrix4x4 local, float time)
        {
            bool split = result == ImpactResult.Stagger;
            bool boss = result == ImpactResult.BossKill;
            float reach = boss ? 1.16f : 1f;
            var edge = split ? Color.Lerp(new Color(1f, .39f, .038f), dye, .14f) : Color.Lerp(dye, Color.white, .16f);
            float t = Mathf.Clamp01(time / (split ? .225f : boss ? .254f : .203f));
            float fade = 1f - Mathf.SmoothStep(0, 1, t);
            if (t < 1 && split)
            {
                // 양쪽으로 갈라진 금이 잠시 번쩍인 뒤 가장자리부터 아래로 흩어진다.
                float open = 1 - Mathf.Pow(1 - t, 4);
                for (int s = -1; s <= 1; s += 2)
                {
                    var side = right * s;
                    // 금이 벌어질 때 중심을 비우고 양쪽 끝부터 무너뜨린다.
                    var p = origin + (side * (6 + 26 * open) + up * (7 - (s > 0 ? 24 : 35) * t * t)) * pixelSize;
                    var a = p + (side * 19 + up * (s > 0 ? 11 : -7)) * pixelSize;
                    var b = a + (side * (14 + 9 * open) + up * (s > 0 ? -10 : 12)) * pixelSize;
                    var tip = b + (side * (14 + 21 * open) + up * (s > 0 ? 15 : -21)) * pixelSize;
                    float fall = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.22f, .94f, t));
                    var gap = (side * 9 - up * (s > 0 ? 27 : 17)) * (fall * pixelSize);
                    // 한 금의 양 끝에서만 가늘어진다. 꺾이는 점마다 빛이 끊어지지 않게 UV를 잇는다.
                    Line(local, p, a, 3.3f, edge, fade, .21f, .62f);
                    Line(local, a, b, 2.8f, edge, fade, .62f, .78f);
                    Line(local, b + gap, tip + gap * 1.3f, 2.35f, edge, fade, .78f - fall * .62f, 1f);
                    Line(local, a, a + (side * 17 - up * 22) * pixelSize, 1.9f, edge, fade * .68f, .49f, 1f);
                    Line(local, Vector3.Lerp(p, a, .56f), a, 1.5f, Color.white, fade * .65f);
                }
            }
            else if (t < 1)
            {
                var sweep = stroke * (pixelSize * reach);
                var cross = Vector3.Cross(stroke, eye) * pixelSize;
                float cut = 1 - Mathf.Pow(1 - t, boss ? 4 : 3);
                var head = origin + sweep * (30 + cut * 106);
                var tail = origin + sweep * (-77 + cut * 65 + t * (boss ? 72 : 134));
                Line(local, tail, head, boss ? 6.5f : 5.4f, edge, fade * .83f);
                Line(local, tail, head, 2.8f, Color.white, fade);
                Line(local, tail + cross * 6, head - cross * 2 - sweep * 23, 1.85f, edge, fade * .68f);
                Line(local, origin + sweep * 6, origin - sweep * (14 + cut * 53), 2.6f, edge, fade);
                if (!boss)
                {
                    // 끝에 모인 빛만 한 번 갈라지고 뒤쪽은 바로 사라진다.
                    var tip = head - sweep * 12;
                    float gleam = fade * Mathf.Clamp01(t * 8);
                    Line(local, tip - cross * 15 - sweep * 8, tip + cross * 9 + sweep * 5, 2.1f, edge, gleam);
                    Line(local, tip - sweep * 21, tip + sweep * 8, 3.1f, Color.white, gleam);
                }
            }

            int count = split ? 22 : boss ? 28 : 18;
            for (int i = 0; i < count; i++)
            {
                float seed = Mathf.Repeat(i * .618034f, 1);
                float age = (time - seed * .061f) / (.31f + .16f * Mathf.Repeat(i * .377f, 1));
                if (age <= 0 || age >= 1) continue;
                float sign = (i & 1) == 0 ? 1 : -1;
                float travel = 1 - Mathf.Pow(1 - age, 3);
                var axis = split ? right * sign : stroke;
                var side = Vector3.Cross(axis, eye);
                float along = split ? 43 + seed * 62 : (i % 5 == 0 ? -51 : 37 + seed * 95);
                float across = Mathf.Sin(17.3f * i) * (split ? 24 : 14);
                var p = origin + (axis * (along * (.12f + travel * .88f)) + side * (across * travel)
                    + up * (split ? 13 * travel - 84 * age * age : 29 * age * age)) * (pixelSize * reach);
                if (p.y < floor) continue;
                if (!split && !boss)
                {
                    p += (axis * (along > 0 ? 18 : -5) - up * (age * age * 55)) * (pixelSize * reach);
                    if (p.y < floor) continue;
                }
                float spin = seed * 6.28f + age * 9;
                var tangent = split ? right * Mathf.Cos(spin) + up * Mathf.Sin(spin) : axis;
                float length = (1 - age) * (split ? 8 + seed * 9 : 6 + seed * 18);
                float shine = (1 - age * age) * (.68f + .32f * Mathf.Cos(spin * 2));
                Line(local, p - tangent * (pixelSize * length), p, split ? 3.8f : 2.1f,
                    i % 4 == 0 ? Color.white : edge, shine);
            }
        }

        void Line(Matrix4x4 local, Vector3 a, Vector3 b, float width, Color color, float alpha,
            float startU = 0, float endU = 1)
        {
            var span = Vector3.Cross(b - a, eye).normalized * (pixelSize * width);
            color.a = alpha;
            int start = points.Count;
            for (int j = 0; j < 4; j++)
            {
                float sign = (j & 1) == 0 ? -1 : 1;
                points.Add(local.MultiplyPoint3x4((j < 2 ? a : b) + span * sign));
                uv.Add(new Vector4(j < 2 ? startU : endU, sign, 2, 1));
                colors.Add(color);
            }
            indices.Add(start); indices.Add(start + 2); indices.Add(start + 1);
            indices.Add(start + 1); indices.Add(start + 2); indices.Add(start + 3);
        }

        // 반격 한 번에 날 한 줄만 남긴다. 날 끝이 먼저 뻗고, 등 쪽 잔광은 같은 곡선을 따라 사라진다.
        void RiposteEdge(Matrix4x4 local, float time)
        {
            float t = Mathf.Clamp01(time / .17f);
            float sweep = 1 - Mathf.Pow(1 - t, 3);
            float fade = 1 - Mathf.SmoothStep(0, 1, t);
            var axis = stroke * (pixelSize * size / .79f);
            var cross = Vector3.Cross(axis, eye);
            var a = origin - axis * (95 - 135 * t);
            var b = origin + axis * (32 + 65 * sweep);
            var bow = cross * ((1 - t) * 12);
            Ribbon(local, a, b, bow, 19, .24f * fade);
            Ribbon(local, a, b, bow, 5.2f, .98f * fade);
            Ribbon(local, a + axis * 14 + cross * 7, b - axis * 12, bow * .69f, 1.45f, .61f * fade);
            float glint = Mathf.Clamp01(1 - time / .084f);
            if (glint <= 0) return;
            Line(local, origin - cross * 26, origin + cross * 12, 3.3f, Color.white, glint);
            Line(local, origin - axis * 35, origin + axis * 18, 9, Color.white, glint * .8f);
        }

        public void Tick(bool posed = true)
        {
            if (!renderer.enabled || ticked == Time.frameCount) return;
            ticked = Time.frameCount;
            if (tracing)
            {
                TickTrace();
                return;
            }
            float time = Time.time - began + .009f;
            if (time > .705f)
            {
                renderer.enabled = false;
                return;
            }
            var local = BeginMesh();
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
            if (contact == ImpactContact.Block && time < .115f)
            {
                float t = time / .115f;
                var tangent = Vector3.Cross(stroke, eye) * pixelSize;
                var point = origin + stroke * (t * 11 * pixelSize);
                var edge = tangent * (14 + t * 29);
                Line(local, point - edge, point + edge, 3.2f, dye, 1 - t);
                Line(local, point + edge * .67f, point - edge * .37f, 1.85f, Color.white, (1 - t) * .9f);
            }
            if (weapon == ImpactPath.Riposte && time < .17f)
                RiposteEdge(local, time);
            else if (result != ImpactResult.Normal && time < .54f)
                Accent(local, time);
            else if (contact == ImpactContact.Resist)
            {
                if (time < .138f)
                {
                    float t = time / .138f;
                    var across = Vector3.Cross(stroke, eye) * pixelSize;
                    var stop = origin + stroke * (pixelSize * (8 - 13 * t));
                    var leading = stop - stroke * (pixelSize * (43 - 34 * t));
                    Line(local, leading, stop, 2.7f, dye, 1 - t);
                    Line(local, stop - across * 22, stop + across * 27, 2.25f, dye, 1 - t * t);
                }
            }
            else if (adventurerStrike && result == ImpactResult.Normal && time < .16f)
                ContactEdge(local, time);
            if (following && posed) FollowBlade(local);
            if (adventurerStrike && result == ImpactResult.Normal &&
                contact is not (ImpactContact.Block or ImpactContact.Resist) && weapon != ImpactPath.Riposte)
                GoldContact(local, time);
            Upload();
        }

        Matrix4x4 BeginMesh()
        {
            points.Clear();
            uv.Clear();
            colors.Clear();
            indices.Clear();
            return output.transform.worldToLocalMatrix;
        }

        void Upload()
        {
            mesh.Clear();
            mesh.SetVertices(points);
            mesh.SetColors(colors);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(indices, 0);
        }
    }
}
