using UnityEngine;
using static UnityEngine.Mathf;

namespace OZGL4.Monsters
{
    // 트렌트의 피격 클립에는 크게 뒷걸음치는 동작이 들어 있다. 몸통은 그대로 두고
    // 다리의 회전만 피격 직전 자세와 섞는다. 발 위치를 고정하거나 무릎을 다시 풀지 않는다.
    internal sealed class TreantStance
    {
        readonly Transform basis;
        readonly Transform[] joints;
        readonly Vector3[] hips = new Vector3[2];
        readonly float[] height = new float[2];
        readonly Quaternion[] rest = new Quaternion[6], sample = new Quaternion[6];

        public TreantStance(Transform model, Transform facing)
        {
            basis = facing;
            var rig = model.GetComponentsInChildren<Transform>(true);
            var left = System.Array.Find(rig, t => t.name == "TreantLFoot");
            var right = System.Array.Find(rig, t => t.name == "TreantRFoot");
            if (!left || !right || !left.parent || !right.parent || !left.parent.parent || !right.parent.parent) return;
            joints = new[] { left.parent.parent, left.parent, left, right.parent.parent, right.parent, right };
        }

        bool held;

        public void Begin()
        {
            if (held || joints == null) return;
            held = true;
            var local = Quaternion.Inverse(basis.rotation);
            for (int i = 0; i < joints.Length; i++) rest[i] = local * joints[i].rotation;
            for (int side = 0; side < 2; side++)
            {
                int k = 3 * side;
                var hip = joints[k].position;
                hips[side] = local * (hip - basis.position);
                height[side] = Mathf.Max(.1f, hip.y - joints[k + 2].position.y);
            }
        }

        public void Apply(float influence)
        {
            if (!held) return;
            if (influence < .0001f)
            {
                held = false;
                return;
            }
            float brace = SmoothStep(0, 1, influence / .18f);
            var space = basis.rotation;
            // 부모 관절을 움직이기 전에 이번 프레임의 표본을 먼저 읽는다.
            for (int i = 0; i < joints.Length; i++) sample[i] = joints[i].rotation;
            for (int side = 0; side < 2; side++)
            {
                int k = side * 3;
                // 골반이 옆으로 밀리면 다리가 살짝 기울어 무게를 받는다. 발끝은 원본의 기울기를 조금 남긴다.
                var sway = joints[k].position - basis.position - space * hips[side];
                sway.y = 0;
                float angle = Mathf.Min(6, Mathf.Atan2(sway.magnitude, height[side]) * Mathf.Rad2Deg * .8f);
                var lean = angle > .001f
                    ? Quaternion.AngleAxis(angle * brace, Vector3.Cross(Vector3.up, sway))
                    : Quaternion.identity;
                for (int i = k; i <= k + 2; i++)
                {
                    var pose = Quaternion.Slerp(sample[i], space * rest[i], .934f * brace);
                    joints[i].rotation = i == k + 2 ? pose : lean * pose;
                }
            }
        }
    }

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
        Transform leftPalm, rightPalm;
        readonly Vector3[] barkOrigin = new Vector3[12], barkFlight = new Vector3[12];
        Vector3 lastPalmL, lastPalmR;
        float lastSample;
        int shed;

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
            leftPalm = rightPalm = null;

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
                if (joints[i].name == "TreantLPalm") leftPalm = joints[i];
                if (joints[i].name == "TreantRPalm") rightPalm = joints[i];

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
            // 잠행과 타격 프레임은 보존한다. 양발이 제자리에 있는 두 구간에만 대기 호흡을 섞는다.
            float weight = SmoothStep(0, 1, Min(frame / 7f, (track.motion.Last - frame) / 11f));
            for (int i = 0; i < joints.Length; i++)
            {
                var a = track.poses[first + i];
                var b = track.poses[next + i];
                var joint = joints[i];
                var position = Vector3.LerpUnclamped(a.position, b.position, blend);
                var rotation = Quaternion.SlerpUnclamped(a.rotation, b.rotation, blend);
                if (weight < 1 && frame < 7 && track.motion.action == MonsterActionKey.HeavyAttack)
                {
                    // 힘을 모으는 손은 처음부터 움직인다. 시작 자세의 차이만 서서히 걷어 낸다.
                    var firstPose = track.poses[i];
                    position += (joint.localPosition - firstPose.position) * (1 - weight);
                    var delta = joint.localRotation * Quaternion.Inverse(firstPose.rotation);
                    rotation = Quaternion.SlerpUnclamped(delta, Quaternion.identity, weight) * rotation;
                }
                else if (weight < 1)
                {
                    position = Vector3.LerpUnclamped(joint.localPosition, position, weight);
                    rotation = Quaternion.SlerpUnclamped(joint.localRotation, rotation, weight);
                }
                joint.SetLocalPositionAndRotation(position, rotation);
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
            shed = 0;
            lastSample = -10;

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

        // 양손을 치켜들 때 떨어진 껍질은 손을 도로 따라가지 않는다.
        // 접촉 직전에는 손보다 늦게 내려와 지면에서 튀는 파편과 시간차가 난다.
        void ShedBark(float seconds)
        {
            if (!leftPalm || !rightPalm || seconds < -.5f || seconds > .4f) return;
            float dt = seconds - lastSample;
            var left = leftPalm.position;
            var right = rightPalm.position;
            var impulseL = Carry(left - lastPalmL);
            var impulseR = Carry(right - lastPalmR);
            lastPalmL = left;
            lastPalmR = right;
            lastSample = seconds;
            // 손바닥의 궤적에서 분리되는 순간의 속도만 조금 남긴다.
            Vector3 Carry(Vector3 shift) => dt > .0001f && dt < .115f
                ? Vector3.ClampMagnitude(shift * (.088f / dt), 3.3f) : Vector3.zero;
            for (int i = 0; i < barkOrigin.Length; i++)
            {
                int key = 12571 + i * 891;
                float age = seconds + .344f - i * .023f;
                if (age < 0 || age >= .46f) continue;
                float side = (i & 1) == 0 ? 1 : -1;
                int bit = 1 << i;
                if ((shed & bit) == 0)
                {
                    shed |= bit;
                    if (age > .11f) { barkOrigin[i] = up * (floor - 2); continue; }
                    barkFlight[i] = side > 0 ? impulseR : impulseL;
                    barkOrigin[i] = (side > 0 ? right : left) + bias * .49f
                        + sideways * (side * (.13f + .19f * R(key + 5))) + up * (.2f * R(key + 3));
                }
                Vector3 drift = sideways * (side * (.55f + R(key + 1) * 1.65f))
                    + forward * (.24f + 1.3f * R(key + 2));
                Vector3 p = barkOrigin[i] + barkFlight[i] * (age / (1 + 2.8f * age))
                    + age * (drift + up * (.84f * R(key) - 7.6f * age));
                if (p.y < floor) continue;
                float turn = age * (9 + 7 * R(key + 9)) + R(key + 4) * 6.283f;
                float alpha = S(0, .023f, age) * S(.46f, .19f, age);
                float size = .055f + .056f * R(key + 7);
                var axis = sideways * Cos(turn) + up * Sin(turn) + forward * .48f;
                float facet = S(.35f, .97f, Sin(turn * 1.41f));
                var wood = Color.Lerp(new Color(.18f, .087f, .029f), Honey, .17f + .30f * R(key + 6) + .36f * facet);
                Sprite(p, axis, size, size * .41f, wood, .99f * alpha, 5, R(key));
                float glint = alpha * (facet * .88f + .24f * S(.16f, .02f, age));
                if (i % 3 != 0)
                    Sprite(p + bias * .012f + up * (.083f * size), axis, size * .77f, size * .17f, Pale, glint, 4, R(key + 5));
            }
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
                ShedBark(t / art.frameRate);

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
