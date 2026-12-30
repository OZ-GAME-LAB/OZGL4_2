using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    // 본편 플레이어의 효과 슬롯에서 재사용한다. 시간과 색은 해당 반응에만 적용한다.
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class PlayerResponse : MonoBehaviour
    {
        readonly List<Vector3> points = new(720);
        readonly List<Vector4> uv = new(720);
        readonly List<Color32> colors = new(720);
        readonly List<int> indices = new(1300);
        PlayerEffectType kind;
        Transform owner;
        UiRoot ui;
        Camera view;
        Mesh mesh;
        MeshRenderer surface;
        Vector3 eye, right, up;
        Matrix4x4 local;
        float start, pixel;
        Color ink, edge;
        Transform sword;
        MeshRenderer blade;
        Vector3 tip;

        internal void Bind(PlayerEffectType type, Transform player)
        {
            kind = type;
            owner = player;
            ui = FindFirstObjectByType<UiRoot>();
            (ink, edge) = type switch
            {
                PlayerEffectType.Heal => (new Color(.018f,.85f,.38f), new Color(.63f,1,.44f)),
                PlayerEffectType.ManaRestored => (new Color(.12f,.23f,1), new Color(.1f,.89f,1)),
                PlayerEffectType.BuffApplied => (new Color(1,.14f,.024f), new Color(1,.71f,.12f)),
                PlayerEffectType.Damaged => (new Color(1,.061f,.013f), new Color(1,.54f,.05f)),
                _ => (new Color(.055f,.31f,1), new Color(.24f,.94f,1))
            };
        }

        void Awake()
        {
            surface = GetComponent<MeshRenderer>();
            mesh = new Mesh { name = "Player response" };
            mesh.MarkDynamic();
            GetComponent<MeshFilter>().sharedMesh = mesh;
        }

        void OnEnable()
        {
            start = Time.time;
            view = Camera.main;
            surface.enabled = false;
            blade = null;
            sword = null;
            if (kind != PlayerEffectType.BuffApplied || !owner ||
                !owner.TryGetComponent(out PlayerAnimation actor) || actor.Adventurer != 1 ||
                !owner.TryGetComponent(out PlayerWeaponVisual gear) || !gear.HasLoadout) return;
            blade = gear.EquippedBlade;
            if (!blade) return;
            sword = gear.Sword;
            tip = gear.BladeTip(blade);
        }

        void OnDestroy() => Destroy(mesh);

        void LateUpdate()
        {
            float t = Time.time - start + .012f;
            if (!owner || !view || (ui && ui.reduceMotion) || t >= 1f)
            {
                surface.enabled = false;
                return;
            }

            var cam = view.transform;
            eye = -cam.forward;
            right = cam.right;
            up = cam.up;
            pixel = (view.orthographic ? view.orthographicSize :
                Vector3.Dot(owner.position - cam.position, cam.forward) * Tan(view.fieldOfView * Deg2Rad * .5f)) / 540f;
            local = transform.worldToLocalMatrix;
            points.Clear();
            uv.Clear();
            colors.Clear();
            indices.Clear();

            if (kind is PlayerEffectType.Damaged or PlayerEffectType.GuardHit)
                Deflect(t, kind == PlayerEffectType.GuardHit);
            else if (kind == PlayerEffectType.BlockGained)
                Ward(t / .62f);
            else
                Recover(t / .92f);

            surface.enabled = points.Count > 0;
            if (!surface.enabled) return;
            mesh.Clear();
            mesh.SetVertices(points);
            mesh.SetColors(colors);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(indices, 0);
        }

        // 둘레를 따라 도는 회복광, 마나가 안으로 모이는 궤적, 위로 솟는 활력을 구분한다.
        void Recover(float t)
        {
            if (t >= 1) return;
            bool mana = kind == PlayerEffectType.ManaRestored;
            bool boost = kind == PlayerEffectType.BuffApplied;
            bool honing = boost && sword && blade && blade.enabled && blade.gameObject.activeInHierarchy;
            if (honing) Sharpen(t);
            int count = honing ? 3 : boost ? 5 : mana ? 3 : 2;
            for (int i = 0; i < count; i++)
            {
                float h = (t - i * (boost ? .036f : .07f)) * (boost ? 1.66f : mana ? 1.39f : 1.24f);
                if (h <= 0 || h >= 1) continue;
                float phase = i * (2 * PI / count) - .84f;
                Color tint = Color.Lerp(ink, edge, (i + .5f) / count);
                float power = Sin(PI * h) * (mana && i == 2 ? .48f : 1);
                Vector3 prev = default;
                const int steps = 20;
                for (int j = 0; j <= steps; j++)
                {
                    float u = (float)j / steps;
                    float f = Max(0, 1 - (1 - h) * (1 - h) - (1 - u) * (boost ? .36f : .48f));
                    Vector3 p;
                    if (mana || boost)
                    {
                        float a = phase + f * (mana ? -3.73f : .77f);
                        float radius = mana ? 1.05f - .98f * f : .42f + .145f * Sin(PI * f);
                        float y = mana ? 1.06f + (.63f - i * .58f) * (1 - f) : .09f + f * 1.98f;
                        p = Orbit(a, radius, y);
                    }
                    else
                    {
                        // 회복은 발끝에서 양옆으로 갈라져 어깨 위에서 잦아든다.
                        float side = i == 0 ? -1 : 1;
                        float x = side * (.19f + (.46f + i * .08f) * Sin(PI * f));
                        float height = .05f + f * (1.96f - i * .41f);
                        p = owner.position + Vector3.up * height + right * x + eye * (.14f + .29f * Cos(PI * f));
                    }
                    if (j > 0) Thread(prev, p, u, steps, boost ? 2.55f : mana ? 3.48f : 2.3f, tint, power * .81f);
                    prev = p;
                }
                Pearl(prev, 3.3f, tint, power, .86f);
            }

            int grains = honing ? 31 : 48;
            for (int i = 0; i < grains; i++)
            {
                float f = (t - .38f * Noise(i, 1)) / (.34f + .28f * Noise(i, 2));
                if (f <= 0 || f >= 1) continue;
                float a = i * 2.39996f + f * (mana ? -2.1f : boost ? .32f : 1.41f);
                float r = .32f + .53f * Noise(i, 3);
                float h = .16f + Noise(i, 4) * 1.78f;
                if (mana)
                {
                    r *= 1.42f - 1.23f * f;
                    h = Lerp(h, 1, f);
                }
                else
                {
                    h = .09f + (boost ? f * f : f * (1.65f - .65f * f)) * (1.26f + .98f * Noise(i, 4));
                    if (!boost) r *= .58f + .54f * Sin(PI * f);
                }
                float power = Sin(PI * f);
                float shine = .5f + .5f * Sin(15 * f + i);
                Vector3 p = Orbit(a, r, h);
                Color tint = Color.Lerp(ink, edge, Noise(i, 5));
                Pearl(p, 1.7f + 1.92f * Noise(i, 6), tint, power, shine);
                if (!mana && !boost && i % 11 == 0)
                {
                    float twinkle = Pow(shine, 3) * power;
                    Thread(p - up * .094f, p + up * .094f, 1, 1, 1.7f, edge, twinkle);
                    Thread(p - right * .058f, p + right * .058f, 1, 1, 1.2f, edge, twinkle);
                }
                if (boost && i % 3 == 0)
                    Thread(p - Vector3.up * (.21f * f), p, 1, 1, 1.28f, tint, power * .82f);
            }
        }

        // 강화의 금빛이 손잡이에서 날끝으로 한 번 흐른다. 날 전체의 재질은 그대로 둔다.
        void Sharpen(float t)
        {
            float f = InverseLerp(.08f, .617f, t);
            if (f <= 0 || f >= 1) return;
            var dir = sword.TransformPoint(tip) - sword.position;
            if (dir.sqrMagnitude < .03f) return;
            float travel = SmoothStep(.16f, .997f, InverseLerp(0, .83f, f));
            float light = SmoothStep(0, 1, f / .23f) * SmoothStep(0, 1, (1 - f) / .29f);
            float peak = Pow(Max(0, 1 - Abs(f - .782f) * 4.4f), 2f);
            var glint = sword.position + dir * travel + eye * (pixel * 5);
            var gold = new Color(1, .556f, .124f);
            var fire = new Color(1, .91f, .657f);
            Thread(glint - dir * .178f, glint + dir * .08f, 1, 1, 2.21f, gold, light * .86f);
            Pearl(glint, 11f + peak * 4.5f, gold, light * .28f, .44f);
            Pearl(glint, 3.2f + peak * 1.4f, fire, light, 1);
            var cross = Vector3.Cross(dir, eye).normalized * pixel;
            float reach = 4.7f + peak * 8.4f;
            Thread(glint - cross * reach, glint + cross * reach, 1, 1, 1.1f, fire, light * .9f);
        }

        Vector3 Orbit(float a, float r, float h) => owner.position + Vector3.up * h +
            right * (Cos(a) * r) + Vector3.Cross(Vector3.up, right) * (Sin(a) * r);

        // 두 겹의 빛이 몸 앞에서 잠긴다. 방어 성공 때는 막아낸 위치에서 파편만 흩어진다.
        void Ward(float t)
        {
            if (t >= 1) return;
            for (int i = 0; i < 2; i++)
            {
                float h = (t - i * .105f) * 1.12f;
                if (h <= 0 || h >= 1) continue;
                float power = SmoothStep(0, 1, h * 6) * SmoothStep(1, 0, (h - .4f) * 1.67f);
                Color tint = i == 0 ? ink : edge;
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 prev = default;
                    const int steps = 24;
                    for (int j = 0; j <= steps; j++)
                    {
                        float u = (float)j / steps;
                        float a = side * (1 - u * SmoothStep(0, 1, h * 2.63f)) * 1.97f;
                        float height = .91f + (i == 0 ? .035f : -.075f) +
                            (.61f - .49f * Abs(a) / 1.97f) * (i == 0 ? 1 : -1);
                        Vector3 p = Orbit(a + PI * .5f, .79f - i * .055f, height);
                        if (j > 0) Thread(prev, p, u, steps, 3.15f - i * .8f, tint, power);
                        prev = p;
                    }
                    if (h < .42f) Pearl(prev, 4.3f, tint, power, .95f);
                }
            }

            for (int i = 0; i < 34; i++)
            {
                float h = (t - Noise(i, 7) * .32f) * 1.56f;
                if (h <= 0 || h >= 1) continue;
                Vector3 p = Orbit(i * 2.39996f + h * .7f, .82f - h * .27f, .2f + h * (1 + Noise(i, 5)));
                Pearl(p, 2.6f, edge, Sin(h * PI), Noise(i, 4));
            }
        }

        void Deflect(float t, bool guarded)
        {
            if (t > .46f) return;
            var center = owner.position + Vector3.up + (guarded ? owner.forward * .56f : eye * .28f);
            for (int i = 0; i < 42; i++)
            {
                float f = t / (.19f + .27f * Noise(i, 3));
                if (f >= 1) continue;
                var tint = Color.Lerp(ink, edge, Noise(i, 4));
                float a = 2.39996f * i;
                Vector3 axis = right * Cos(a) + up * Sin(a) + eye * (.48f * Noise(i, 5));
                float r = .31f + .64f * Noise(i, 7);
                Vector3 p = center + axis * (r * (1 - Pow(1 - f, 3))) - Vector3.up * (f * f * .49f);
                if (i % 4 == 0)
                    Thread(p - axis * (.34f * (1 - f)), p, 1, 1, 1.55f, tint, 1 - f);
                Pearl(p, 2.76f, tint, 1 - f * f, Noise(i, 6));
            }
        }

        static float Noise(int i, int seed) => Repeat(Sin((i + 1) * 21.73f + seed * 9.42f) * 1743.26f, 1);

        // Glints 셰이더는 UV의 세 번째 성분으로 불티와 빛줄기를 구분한다.
        void Pearl(Vector3 p, float size, Color tint, float alpha, float shine)
        {
            var dx = right * (pixel * size);
            var dy = up * (pixel * size);
            tint.a = alpha;
            Pair(p - dx, dy, 0, 1, tint, shine);
            Pair(p + dx, dy, 1, 1, tint, shine);
            Quad();
        }

        void Thread(Vector3 a, Vector3 b, float u, int steps, float width, Color tint, float alpha)
        {
            if ((b - a).sqrMagnitude < .000001f) return;
            var dy = Vector3.Cross(b - a, eye).normalized * (pixel * width);
            tint.a = alpha;
            Pair(a, dy, u - 1f / steps, 2, tint, .67f);
            Pair(b, dy, u, 2, tint, .67f);
            Quad();
        }

        void Pair(Vector3 p, Vector3 half, float u, float style, Color32 tint, float shine)
        {
            points.Add(local.MultiplyPoint3x4(p - half));
            points.Add(local.MultiplyPoint3x4(p + half));
            uv.Add(new Vector4(u, -1, style, shine));
            uv.Add(new Vector4(u, 1, style, shine));
            colors.Add(tint);
            colors.Add(tint);
        }

        void Quad()
        {
            int i = points.Count - 4;
            indices.Add(i); indices.Add(i + 2); indices.Add(i + 1);
            indices.Add(i + 1); indices.Add(i + 2); indices.Add(i + 3);
        }
    }
}
