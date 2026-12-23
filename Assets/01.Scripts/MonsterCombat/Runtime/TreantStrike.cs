using UnityEngine;
using static UnityEngine.Mathf;

namespace OZGL4.Monsters
{
    // 그림자, 먼지, 타격 섬광 모두 기존 전투 카메라를 사용한다.
    internal sealed class TreantStrike : DragonCanvas
    {
        readonly TreantVfx art;
        readonly TreantGround ground;
        readonly ChaTierView stage;
        static readonly Color Honey = new Color(1, .58f, .22f), Pale = new Color(1, .855f, .52f);
        Vector3 forward, sideways, bias;
        float floor;
        Vector3 home, end, claw;
        Transform palm;
        Transform[] joints;
        TreantVfx.Track track;

        // 모델 루트를 기준으로 저장한 관절만 덮고, 이동은 전장의 실제 거리로 계산한다.
        internal bool Bind(MonsterAppearance view, MonsterPerformance motion)
        {
            track = art.Find(motion.action);
            if (track == null || track.motion != motion) return false;
            var root = view.Model.transform;
            if (joints != null && joints[0] && joints[0].IsChildOf(root)) return true;
            joints = new Transform[art.paths.Length];
            palm = null;
            for (int i = 0; i < joints.Length; i++)
            {
                joints[i] = root.Find(art.paths[i]);
                if (!joints[i])
                {
                    Debug.LogError($"Missing Treant joint {art.paths[i]}", view);
                    joints = null;
                    return false;
                }
                if (joints[i].name == art.strikingPalm) palm = joints[i];
            }
            return true;
        }

        internal void Sample(float frame)
        {
            int row = (int)frame;
            int first = row * joints.Length;
            int next = Min(row + 1, track.motion.Last) * joints.Length;
            float blend = frame - row;
            for (int i = 0; i < joints.Length; i++)
            {
                var a = track.poses[first + i];
                var b = track.poses[next + i];
                joints[i].SetLocalPositionAndRotation(Vector3.LerpUnclamped(a.position, b.position, blend),
                    Quaternion.SlerpUnclamped(a.rotation, b.rotation, blend));
            }
        }

        public TreantStrike(ChaTierView stage, TreantVfx art) : base(stage.transform, art.particles, art.particles.breathShader)
        {
            this.stage = stage;
            this.art = art;
            ground = new TreantGround(stage.transform, art);
        }

        internal bool Matches(TreantVfx assets) => art == assets;
        internal void Prepare(MonsterPerformance motion, MonsterAppearance view, Vector3 delta, float radius, float scale)
        {
            home = view.transform.position;
            floor = stage.GroundAt(home);
            home.y = floor;
            forward = delta.normalized;
            if (forward.sqrMagnitude < .001f)
                forward = view.Facing.forward;
            claw = home + Quaternion.LookRotation(forward) * (art.rootOrigin * (scale / motion.bakedFootScale));
            end = home + motion.Offset(motion.contact, delta, radius, scale);
        }

        internal void Clear()
        {
            ground.Clear();
            Hide();
        }

        internal void Release()
        {
            ground.Dispose();
            Dispose();
        }

        Vector3 FloorAt(Vector3 p)
        {
            p.y = floor + .06f;
            return p;
        }

        void Illuminate(Vector3 p, Color tint, float strength, float radius)
        {
            if (strength < .01f)
                return;
            lamp.transform.position = p;
            lamp.color = tint;
            lamp.intensity = strength;
            lamp.range = radius;
            lamp.enabled = true;
        }

        void ScatterSoil(Vector3 p, float tick, float size, int seed, bool big)
        {
            if (tick < 0 || tick > 51)
                return;
            for (int i = 0; i < (big ? 80 : 28); i++)
            {
                int n = seed + i * 63;
                bool splinter = i % 3 == 1;
                float t = (tick - 6 * R(n + 3)) / (splinter ? 15 + R(n + 5) * 14 : 24 + R(n + 5) * 20);
                if (t <= 0 || t >= 1)
                    continue;
                float x = R(n + 2) * PI * 2;
                var dir = forward * Cos(x) + sideways * Sin(x);
                float fade = S(0, .11f, t) * S(1, .25f, t);
                float u = 1 - Pow(1 - t, 3);
                Vector3 a = p + dir * (R(n + 4) * .33f + (.24f + R(n + 1) * 1.24f) * u) * size;
                if (splinter)
                {
                    var l = .04f + .073f * R(n + 9);
                    a += up * (.085f + 4 * t * (1 - t) * (.24f + .51f * R(n + 8))) * size;
                    Sprite(a, dir + up * Cos(t * 6.28f + x), l * size, l * size * .36f, Color.Lerp(new Color(.14f, .085f, .043f), new Color(.52f, .38f, .19f), R(n)), fade * .95f, 5, t);
                }
                else
                {
                    a += up * (.05f + .23f * t) * size;
                    var color = Color.Lerp(new Color(.105f, .086f, .064f), new Color(.425f, .332f, .209f), R(n + 11));
                    Sprite(a, lens.transform.right + .28f * dir, (.23f + .44f * u) * size, (.12f + .26f * t) * size, color, fade * (big ? .49f : .38f), 6, R(n + 6) * .6f + t * .28f);
                }
            }
        }

        void Scatter(Vector3 p, float time, int seed, float spread, Color tint)
        {
            if (time < 0 || time > 32)
                return;
            for (int i = 0; i < 36; i++)
            {
                int n = seed + i * 289;
                float a = (time - R(n + 6) * 3) / (11 + R(n + 5) * 19);
                if (a <= 0 || a > 1)
                    continue;
                float d = R(n + 3) * 6.2832f;
                var dir = forward * Cos(d) + sideways * Sin(d);
                var point = p + spread * (dir * a * (.6f + R(n + 1) * 1.17f) + up * ((.34f + R(n + 4) * 1.15f) * a * 3.4f - 3.75f * a * a));
                if (point.y < floor + .045f)
                    continue;
                var color = i % 3 == 0 ? new Color(.13f, .075f, .046f) : tint;
                float scale = (.038f + .108f * R(n + 8)) * spread;
                Sprite(point + (.12f + .085f * R(n + 2)) * bias, dir + up * (.9f - 1.8f * a), scale * (1.35f - a), scale * (.125f + .17f * R(n + 12)), color, S(1, .06f, a), i % 3 == 0 ? 8 : 5, R(n + 21));
            }
        }

        void Flash(Vector3 p, float tick, Color c, float size)
        {
            if (tick < 0 || tick > 17)
                return;
            float e = S(17, 0, tick);
            Sprite(p + bias * .19f, sideways, .83f * size, .64f * size, c, .55f * e * e, 3, .45f);
            for (int i = 0; i < 10; i++)
            {
                float u = R(8701 + i), a = u * 6.283f;
                var v = lens.transform.right * Cos(a) + lens.transform.up * Sin(a);
                Sprite(p + v * (1.2f - e) * .52f * size + bias * .26f, v, (.26f + .48f * R(97 + i)) * e * size, (.035f + .065f * R(i + 111)) * size, c, .62f * e * e, 2, u);
            }
        }

        internal void Draw(MonsterPerformance motion, float frame, Vector3 point)
        {
            var cam = Camera.main;
            if (!cam)
            {
                Clear();
                return;
            }

            BeginFrame(cam);
            forward = Vector3.ProjectOnPlane(point - home, up).normalized;
            sideways = Vector3.Cross(up, forward);
            bias = -cam.transform.forward;
            ground.Show(cam, motion, frame, home, end, claw, point);
            float t = frame - motion.contact;
            if (motion.action == MonsterActionKey.Attack)
            {
                var p = point + up * .32f + bias * .2f;
                float beat = frame - motion.release;
                ScatterSoil(FloorAt(claw), beat, .77f, 1059, false);
                if (palm && beat >= -7 && beat <= 7)
                {
                    var a = palm.position;
                    float u = S(-7, 0, beat) * S(7, 0, beat);
                    var v = (-up + sideways * .05f + forward * .28f).normalized;
                    Sprite(a + .22f * bias - .45f * v, v, 1.17f, .19f, Honey, .37f * u, 10, (beat + 7) * .056f);
                    Sprite(a + .26f * bias - .15f * v, v, .86f, .085f, Pale, .48f * u, 4, (beat + 7) * .065f);
                }

                Flash(p, t, Pale, .79f);
                Scatter(p, t, 14142, 1.09f, Honey);
                ScatterSoil(FloorAt(point), t + 1, .83f, 873, false);
                Illuminate(p + up * .69f, Honey, 2.2f * S(-3, 0, t) * S(14, 0, t), 3);
            }
            else
            {
                var p = FloorAt(point) - forward * .23f;
                ScatterSoil(p + .32f * sideways, t, 1.36f, 3085, true);
                ScatterSoil(p - .44f * sideways, t - 1, 1.30f, 1567, true);
                Flash(p + up * .29f, t, Honey, 1.12f);
                Scatter(p + up * .12f, t, 12744, 1.72f, Honey);
                Illuminate(p + up * 1.1f, Honey, 4.2f * S(-2, 0, t) * S(22, 0, t), 4);
            }

            Flush();
        }
    }
}
