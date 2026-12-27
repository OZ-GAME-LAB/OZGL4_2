using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace OZGL4.Monsters
{
    // 어인 마법. 양손, 물살, 흩어지는 물방울이 모두 시전 클립의 시각을 사용한다.
    internal sealed class TideBolt
    {
        // 구슬의 잔상과 물방울이 한 프레임에 겹쳐도 리스트를 다시 할당하지 않는다.
        readonly List<Vector3> points = new(368);
        readonly List<Vector4> uv = new(368);
        readonly List<Color> colors = new(368);
        readonly List<int> indices = new(768);
        readonly GameObject node;
        readonly Mesh mesh;
        readonly Material light;
        Camera eye;
        Matrix4x4 local;
        Vector3 right, up, view;
        readonly bool lance = true;
        readonly Color sea = new(.025f, .42f, .72f);
        readonly Color foam = new(.38f, .97f, 1f);
        readonly Color dusk = new(.35f, .085f, .95f);

        internal TideBolt(Transform parent)
        {
            // 사용 중인 CombatBurst가 포함하는 작은 반짝임용 셰이더를 공유한다.
            var shader = Shader.Find("GameLab/Combat/Glints");
            if (!shader || !shader.isSupported) return;
            light = new Material(shader);
            mesh = new Mesh { name = "Fishman tide" };
            mesh.MarkDynamic();
            node = new GameObject(mesh.name);
            node.transform.SetParent(parent, false);
            node.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = node.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = light;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        internal void Clear()
        {
            if (mesh && mesh.vertexCount != 0) mesh.Clear();
        }

        internal void Dispose()
        {
            if (mesh) Object.Destroy(mesh);
            if (light) Object.Destroy(light);
            if (node) Object.Destroy(node);
        }

        // uv.z 에 따라 같은 메시 안에서 물보라의 점과 선광, 비행 중의 면을 그린다.
        void Pair(Vector3 p, Vector3 width, float x, float mode, Color tint, float intensity, bool start)
        {
            var i = points.Count;
            var center = local.MultiplyPoint3x4(p);
            var side = local.MultiplyVector(width);
            points.Add(center - side);
            points.Add(center + side);
            tint.a = intensity;
            colors.Add(tint);
            colors.Add(tint);
            uv.Add(new Vector4(x, -1, mode, .42f));
            uv.Add(new Vector4(x, 1, mode, .42f));
            if (start) return;
            indices.Add(i - 2); indices.Add(i - 1); indices.Add(i + 1);
            indices.Add(i - 2); indices.Add(i + 1); indices.Add(i);
        }

        void Pin(Vector3 at, float diameter, Color tint, float alpha)
        {
            var v = right * (.5f * diameter);
            var h = up * (.5f * diameter);
            Pair(at - v, h, 0, 1, tint, alpha, true);
            Pair(at + v, h, 1, 1, tint, alpha, false);
        }

        void Ray(Vector3 a, Vector3 b, float radius, Color color, float energy)
        {
            var edge = Vector3.Cross(view, b - a).normalized * radius;
            Pair(a, edge, 0, 0, color, energy, true);
            Pair(b, edge, 1, 0, color, energy, false);
        }

        static float S(float a, float b, float t) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, t));
        static float R(int i) => Mathf.Repeat(Mathf.Sin(i * 9.831f + .173f) * 2873.58f, 1);

        void Gather(ChaSpellGlow halo, Vector3 p, Vector3 aim, float beat, float power, FishmanHands hands)
        {
            var tint = lance ? sea : dusk;
            float pulse = power * (.56f + .44f * S(-14, -1, beat));
            halo.Dot(p, .57f * power, tint, .37f * pulse);
            Pin(p, .36f, tint, .68f * pulse);
            Pin(p, .105f + .04f * power, foam, .91f * pulse);
            float span = .23f * power;
            for (int i = 0; i < 2; ++i)
            {
                var source = hands != null ? hands.Palm(i) : p + right * (i == 0 ? -.24f : .24f);
                var lift = Vector3.Cross(aim, source - p).normalized * span;
                for (int j = 0; j <= 8; ++j)
                {
                    float t = j * .125f;
                    var center = Vector3.Lerp(source, p, t) + lift * Mathf.Sin(t * Mathf.PI) *
                        (.46f + .2f * Mathf.Cos(.18f * beat + t * 4));
                    Pair(center, Vector3.Cross(view, p - source).normalized * .046f, t, 2, tint, pulse * .37f, j == 0);
                }
            }
            for (int j = 0; j < 7; j++)
            {
                float t = Mathf.Repeat(R(j) + beat * (.033f + .015f * R(j + 5)), 1);
                float a = j * 2.4f + t * 2.3f;
                var side = right * Mathf.Cos(a) + up * Mathf.Sin(a);
                var drop = p + (1 - t * t) * (.32f + .21f * R(j + 13)) * side;
                float gain = Mathf.Sin(Mathf.PI * t) * power;
                Pin(drop, .057f + .035f * R(j + 27), foam, gain);
                Ray(drop, drop - side * .07f, .02f, tint, gain * .5f);
            }
        }

        void Flow(ChaSpellGlow halo, Vector3 a, Vector3 b, float time, float beat, float age)
        {
            var aim = (b - a).normalized;
            var edge = Vector3.Cross(view, aim).normalized;
            var side = Vector3.Cross(aim, edge);
            var tint = lance ? sea : dusk;
            float power = 1 - S(-.65f, 4, age);
            float distance = Mathf.Max(.01f, Vector3.Distance(a, b));
            // 먼 자리에서 쏘아도 잔상이 전장 전체로 늘어나지 않게 길이를 정한다.
            float reach = Mathf.Min(time, (lance ? 1.73f : 1.38f) / distance);
            Vector3 Stream(float t) => Vector3.Lerp(a, b, t) + Vector3.up *
                (4 * t * (1 - t) * (lance ? .12f : .29f));
            var head = Stream(time);
            for (int line = 0; line < 3; ++line)
            {
                bool center = line == 0;
                var dye = center ? tint : line == 1 ? foam : lance ? dusk : sea;
                for (int j = 0; j <= 16; ++j)
                {
                    float u = j * .0625f;
                    float h = 1 - u;
                    var place = Stream(time - reach * h);
                    float angle = h * (lance ? 6 : 8) + beat * .118f + line * 3.14f;
                    float water = Mathf.Sin(Mathf.PI * h);
                    if (!center)
                    {
                        float size = (lance ? .082f : .114f) * (water + h * .85f);
                        place += size * (edge * Mathf.Cos(angle) + side * Mathf.Sin(angle));
                    }
                    float width = center ? .068f + (lance ? .105f : .082f) * u : .027f + .011f * water;
                    float energy = center ? .72f : .48f;
                    Pair(place, edge * width, u, 2, dye, power * energy, j == 0);
                }
            }
            halo.Dot(head, .48f, tint, .44f * power);
            Pin(head, .42f, tint, .58f * power);
            if (lance)
            {
                var neck = Stream(Mathf.Max(0, time - .53f / distance));
                var tip = head + aim * (.09f * S(-1, -5, age));
                Ray(neck, tip, .076f, foam, .93f * power);
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    var fin = head - aim * .28f + edge * (.116f * sign);
                    Ray(fin, tip, .031f, foam, .79f * power);
                }
            }
            else
            {
                // 유리구슬의 두 가장자리에만 반사를 남긴다.
                halo.Dot(head, .255f, dusk, .98f * power);
                for (int j = 0; j <= 22; ++j)
                {
                    float u = j / 22f;
                    float theta = u * 6.283185f + beat * .057f;
                    var normal = edge * Mathf.Cos(theta) + (aim + side * .25f) * Mathf.Sin(theta);
                    var p = head + normal * .099f;
                    Pair(p, normal * .041f, u, 0, foam, power * (.68f + .27f * Mathf.Sin(theta * 3)), j == 0);
                }
                Pin(head + edge * .054f, .101f, foam, .91f * power);
            }
            float tail = power * S(1, 9, beat);
            for (int i = 0; i < 9; ++i)
            {
                float u = Mathf.Repeat(.063f * beat + R(i + 5), 1);
                float angle = 2.4f * i;
                var ripple = edge * Mathf.Cos(angle) + side * Mathf.Sin(angle);
                var drop = Stream(time - reach * u) + ripple * (.10f + u * (.18f + R(i + 9) * .13f));
                drop.y -= .16f * u * u;
                float gain = tail * Mathf.Sin(u * Mathf.PI);
                Pin(drop, .062f + .056f * R(i), foam, gain);
                Ray(drop - aim * (.086f + R(i + 7) * .062f), drop, .022f, tint, .67f * gain);
            }
        }

        void Splash(Vector3 p, Vector3 aim, float age)
        {
            var cross = Vector3.Cross(Vector3.up, aim).normalized;
            float strength = 1 - S(0, 5, age);
            Ray(p - cross * .24f, p + cross * .15f, .039f, foam, .72f * strength);
            Pin(p, .31f, lance ? sea : dusk, .6f * strength);
            for (int i = 0; i < 14; ++i)
            {
                float t = (age - 2 * R(i + 8)) / 60;
                float life = .165f + .18f * R(i + 1);
                if (t < 0 || t > life) continue;
                float angle = i * 2.4f;
                var speed = cross * Mathf.Cos(angle) * (1.26f + 1.85f * R(i + 17))
                    + Vector3.up * (1.09f + Mathf.Sin(angle) * 2.26f) - aim * (.58f + 2.21f * R(i));
                var position = p + speed * t - Vector3.up * (5.3f * t * t);
                float alpha = S(life, .27f * life, t) * S(-.003f, .024f, t);
                Ray(position - (speed - Vector3.up * (10.6f * t)) * .039f, position, .019f, sea, .62f * alpha);
                Pin(position, .06f + .064f * R(i + 23), i % 3 == 0 ? dusk : foam, .92f * alpha);
            }
        }

        internal bool Draw(ChaSpellGlow halo, FishmanHands hands, Vector3 cast, Vector3 target,
            Vector3 direction, float frame, float release, float hit, float strength)
        {
            if (!light || !node) return false;
            if (!eye) eye = Camera.main;
            if (!eye) return false;
            right = eye.transform.right;
            up = eye.transform.up;
            view = eye.transform.forward;
            local = node.transform.worldToLocalMatrix;
            points.Clear(); uv.Clear(); indices.Clear(); colors.Clear();
            float beat = frame - release, age = frame - hit;
            if (beat < 0) Gather(halo, cast, direction, beat, Mathf.Clamp01(strength), hands);
            else
            {
                var aim = (target - cast).normalized;
                if (age < 4)
                {
                    float u = Mathf.InverseLerp(release, hit, frame);
                    Flow(halo, cast, target, u * (.95f + .05f * u), beat, age);
                    Ray(cast - aim * .115f, cast + aim * .22f, .057f, foam, .73f * S(9, 0, beat));
                }
                if (age >= 0 && age < 24) Splash(target - aim * .02f, aim, age);
            }

            mesh.Clear();
            if (points.Count == 0) return true;
            mesh.SetVertices(points);
            mesh.SetUVs(0, uv);
            mesh.SetColors(colors);
            mesh.SetTriangles(indices, 0);
            return true;
        }
    }


    // 세 마리 모두 같은 틱에 보조 행동을 할 수 있다. 하나의 메시에 짧은 궤적만 모은다.
    internal sealed class MonsterSignals
    {
        readonly ChaSpellGlow glow;
        readonly List<(MonsterAppearance body, Transform hand, MonsterActionKey action, float start)> live = new(3);
        readonly List<Transform> joints = new();
        public MonsterSignals(Transform owner) => glow = new ChaSpellGlow(owner);
        public bool Active => live.Count > 0;

        public void Show(MonsterAppearance body, MonsterActionKey action)
        {
            if (!body.Model) return;
            body.Model.GetComponentsInChildren(true, joints);
            bool brace = action == MonsterActionKey.Defend;
            Transform hand = null;
            foreach (var bone in joints)
            {
                if (bone.name == "JawBone") hand = bone;
                if (!(brace ? bone.name is "LeftHand" or "L_hand" : bone.name is "RightHand" or "R_hand")) continue;
                hand = bone;
                break;
            }
            joints.Clear();
            if (hand) live.Add((body, hand, action, Time.time + .039f * live.Count));
        }

        public void Tick(bool hidden)
        {
            if (hidden) { Clear(); return; }
            glow.Begin();
            for (int i = live.Count - 1; i >= 0; --i)
            {
                var (body, hand, key, start) = live[i];
                float u = (Time.time - start) / .54f;
                if (!body || !body.isActiveAndEnabled || !hand || body.Reacting || body.IsGroggy || u >= 1)
                {
                    live.RemoveAt(i);
                    continue;
                }
                if (u < 0) continue;
                var face = body.Facing;
                float a = Mathf.SmoothStep(0, 1, u * 5) * Mathf.SmoothStep(1, 0, (u - .44f) * 1.79f);
                var towards = face.forward;
                var at = hand.position + towards * .25f;
                if (key == MonsterActionKey.Defend || key == MonsterActionKey.Taunt)
                    DrawRim(at, face.right, u, a, key == MonsterActionKey.Defend);
                else DrawTrail(at, face.right, towards, u, a, key);
            }
            glow.EndFrame();
        }

        void Shine(Vector3 at, Vector3 side, Color tint, float a)
        {
            glow.Dot(at, .36f, tint, .36f * a);
            glow.Ray(at, side * .45f, .038f, tint, .87f * a);
            glow.Ray(at, Vector3.up * .32f, .044f, Color.white, .85f * a);
            glow.Dot(at, .12f, Color.white, a);
        }

        void DrawRim(Vector3 at, Vector3 side, float u, float a, bool guard)
        {
            var tint = guard ? new Color(.46f, .80f, 1) : new Color(1, .49f, .16f);
            var up = Vector3.up;
            float slide = Mathf.SmoothStep(0, 1, Mathf.Min(1, u * 1.52f));
            float radius = guard ? .36f + .16f * slide : .62f - .32f * slide;
            for (int sign = -1; sign <= 1; sign += 2)
            {
                var dir = side * sign;
                for (int i = 0; i < 15; ++i)
                {
                    float weight = 1 - i / 15f;
                    float angle = (guard ? 2.66f : 1.8f) * slide - i * .086f;
                    if (angle < 0) break;
                    float s = Mathf.Sin(angle), c = Mathf.Cos(angle);
                    var pos = at + radius * (dir * s - up * c);
                    var tangent = dir * c + up * s;
                    glow.Ray(pos, tangent * .14f, .040f * weight, tint, a * weight);
                    glow.Dot(pos, .15f, tint, .13f * a * weight);
                    if (i == 0) Shine(pos, tangent, tint, a);
                }
            }
        }

        void DrawTrail(Vector3 at, Vector3 side, Vector3 forward, float u, float a, MonsterActionKey key)
        {
            bool drain = key != MonsterActionKey.DamageTakenUp;
            Color tint = key switch
            {
                MonsterActionKey.ManaBurn => new Color(.48f, .65f, 1),
                MonsterActionKey.StealGold => new Color(1, .74f, .27f),
                _ => new Color(.93f, .37f, .72f)
            };
            for (int i = 0; i < 5; ++i)
            {
                float t = Mathf.Clamp01((u - .056f * i) * 1.42f);
                float fade = Mathf.Sin(Mathf.PI * t) * a;
                if (fade < .001f) continue;
                float d = drain ? 1 - t : t;
                float angle = i * 2.39996f + t * 1.53f;
                var bend = side * Mathf.Cos(angle) + Vector3.up * Mathf.Sin(angle);
                var point = at + forward * (d * 1.74f) + bend * (.12f + .38f * d) + Vector3.up * (.33f * fade);
                glow.Ray(point, forward * .40f, .068f, tint, .69f * fade);
                glow.Dot(point, .23f, tint, .42f * fade);
                glow.Dot(point, .068f, Color.white, fade);
            }
            Shine(at, side, tint, a * (drain ? Mathf.Clamp01(u * 1.67f) : 1 - u));
        }

        public void Clear()
        {
            live.Clear();
            glow.Clear();
        }

        public void Dispose() => glow.Dispose();
    }

    // 모든 빛 입자를 한 메시로 묶어 한 시전이 끝난 뒤에도 버퍼를 재사용한다.
    internal sealed class ChaSpellGlow
    {
        readonly Transform parent;
        readonly List<Vector3> vertices = new();
        readonly List<Vector2> uv = new();
        readonly List<Color32> colors = new();
        readonly List<int> triangles = new();
        GameObject root;
        Mesh mesh;
        Material material;
        Texture2D texture;
        Camera camera;
        Vector3 right, up;

        public ChaSpellGlow(Transform owner) => parent = owner;

        void Create()
        {
            const int width = 96;
            texture = new Texture2D(width, width, TextureFormat.RGBA32, false);
            for (int y = 0; y < width; y++)
                for (int x = 0; x < width; x++)
                {
                    var p = new Vector2(x - 47.5f, y - 47.5f) / 48;
                    texture.SetPixel(x, y, new Color(1, 1, 1, Mathf.Pow(Mathf.Max(0, 1-p.sqrMagnitude), 3)));
                }
            texture.Apply(false, true);
            root = new GameObject("CHA Spell Glow");
            root.transform.SetParent(parent, false);
            mesh = new Mesh { name = "CHA Spell Particles" };
            mesh.MarkDynamic();
            root.AddComponent<MeshFilter>().sharedMesh = mesh;
            material = new Material(Shader.Find("Sprites/Default")) { mainTexture = texture };
            root.AddComponent<MeshRenderer>().sharedMaterial = material;
        }

        public void Begin()
        {
            if (!root) Create();
            if (!camera) camera = Camera.main;
            right = camera ? camera.transform.right : Vector3.right;
            up = camera ? camera.transform.up : Vector3.up;
            vertices.Clear();
            uv.Clear();
            colors.Clear();
            triangles.Clear();
        }

        public void Dot(Vector3 pos, float size, Color color, float alpha)
        {
            if (size < .001f) return;
            var origin = root.transform.InverseTransformPoint(pos);
            var x = root.transform.InverseTransformVector(right * (size*.5f));
            var y = root.transform.InverseTransformVector(up * (size*.5f));
            Quad(origin, x, y, color, alpha);
        }

        void Quad(Vector3 origin, Vector3 x, Vector3 y, Color color, float alpha)
        {
            int i = vertices.Count;
            vertices.Add(origin-x-y);
            vertices.Add(origin-x+y);
            vertices.Add(origin+x+y);
            vertices.Add(origin+x-y);
            uv.Add(Vector2.zero);
            uv.Add(Vector2.up);
            uv.Add(Vector2.one);
            uv.Add(Vector2.right);
            color.a = alpha;
            for (int j = 0; j < 4; j++) colors.Add(color);
            triangles.Add(i); triangles.Add(i+1); triangles.Add(i+2);
            triangles.Add(i); triangles.Add(i+2); triangles.Add(i+3);
        }

        internal void Ray(Vector3 pos, Vector3 along, float width, Color color, float alpha)
        {
            var tangent = Vector3.Cross(Vector3.Cross(right, up), along);
            if (tangent.sqrMagnitude < 1e-9f) return;
            var origin = root.transform.InverseTransformPoint(pos);
            var x = root.transform.InverseTransformVector(along * .5f);
            var y = root.transform.InverseTransformVector(tangent.normalized * (width * .5f));
            Quad(origin, x, y, color, alpha);
        }

        public void Ball(Vector3 pos, float size, Color color)
        {
            Dot(pos, size*6, color, .39f);
            Dot(pos, size*3, color, .9f);
            Dot(pos, size*1.9f, Color.Lerp(color, Color.white, .4f), 1);
            Dot(pos, size, Color.white, 1);
        }

        public void Gather(Vector3 orb, Vector3 dir, float time, float power, Color color, FishmanHands hands)
        {
            var side = Vector3.Cross(Vector3.up, dir);
            if (hands != null)
                for (int h = 0; h < 2; h++)
                {
                    var palm = hands.Palm(h) + dir*.055f;
                    for (int j = 1; j < 12; j++)
                    {
                        float v = j/12f;
                        float pulse = .6f + .4f*Mathf.Cos(v*7-time*14);
                        Dot(Vector3.Lerp(palm,orb,v) + Vector3.up*Mathf.Sin(v*Mathf.PI)*.03f, .074f*power*pulse, color, .76f);
                    }
                }
            for (int j = 0; j < 14; j++)
            {
                float p = Mathf.Repeat(time*1.25f+j*.371f,1);
                float a = j*2.4f+time*3;
                var offset = side*Mathf.Cos(a) + Vector3.up*Mathf.Sin(a) + dir*.25f*Mathf.Sin(a*3);
                Dot(orb + offset*.49f*(1-p), .085f*power*Mathf.Sin(p*Mathf.PI), color, .84f);
            }
        }

        public void Burst(Vector3 pos, Vector3 dir, Color color, float hit, float rise, bool support)
        {
            var side = Vector3.Cross(Vector3.up, dir);
            Dot(pos, .95f*hit, color, .52f);
            for (int j = 0; j < 24; j++)
            {
                float a = j*2.4f;
                var offset = (side*Mathf.Sin(a)+dir*Mathf.Cos(a))*(.25f+.32f*Mathf.Sin(j*34f))
                    + Vector3.up*(.45f*Mathf.Cos(a*7)+(support ? .64f : 0));
                Dot(pos + offset*rise, .09f*hit, Color.Lerp(color, Color.white, .5f), .91f);
            }
        }

        public void Heal(Vector3 pos, Color color, float hit, float rise)
        {
            var center = pos + Vector3.up*(.52f+.56f*rise);
            var light = Color.Lerp(color, Color.white, .45f);
            for (int n = -5; n <= 5; n++)
            {
                Dot(center + up*n*.05f, .135f*hit, light, .98f);
                Dot(center + right*n*.05f, .135f*hit, light, .98f);
            }
        }

        public void Ring(Vector3 pos, Color color, float hit, float rise, bool healing)
        {
            var center = pos + Vector3.up*(rise*(healing ? .37f : .97f)-.77f);
            for (int j = 0; j < 70; j++)
            {
                float a = 2*Mathf.PI*j/70;
                Dot(center + new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a))*.56f, .15f*hit, color, .88f);
            }
        }

        public void EndFrame()
        {
            mesh.Clear();
            if (vertices.Count == 0) return;
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
        }

        public void Clear()
        {
            if (mesh) mesh.Clear();
        }

        public void Dispose()
        {
            if (root) Object.Destroy(root);
            if (material) Object.Destroy(material);
            if (texture) Object.Destroy(texture);
            if (mesh) Object.Destroy(mesh);
        }
    }
}
