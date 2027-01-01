using UnityEngine;
using Move = OZGL4.Monsters.EncounterSet.Move;
using Take = OZGL4.Monsters.FishmanArt.Take;

namespace OZGL4.Monsters
{
    // 멀록의 발가락은 발목보다 훨씬 길다. 골반과 손이 최종 자세에 도착한 뒤에
    // 땅을 딛는 발만 편성 자리 기준으로 맞춘다. 이동하는 본체와 전투 판정은 그대로 둔다.
    internal sealed partial class FishmanStance
    {
        internal bool UseSteps { get; set; }
        internal Vector3 StopPoint { get; set; }
        readonly struct Sole
        {
            internal readonly Vector3 ankle;
            internal readonly Quaternion angle;
            internal readonly Vector3 toe;
            internal Sole(Vector3 basePoint, Quaternion facing, Vector3 tip)
            {
                ankle = basePoint;
                angle = facing;
                toe = tip;
            }
        }

        Sole leadPad, rearPad;
        bool measured, previous;
        float stoneRecovery = -1f;
        float previousHit = -1;
        Vector3 restHip, previousHip, struckHip, stepLeft, stepRight;
        Quaternion[] previousPose, incoming;
        Vector3 lastLeft, lastRight;
        Transform[] toes;
        Quaternion[] toeRest;
        Take previousTake;
        float enterFrame;
        Vector3 preparedHip;
        float legBlend;
        Vector3 planted;
        float previousFrame;
        int[] leftThrow;
        readonly System.Collections.Generic.List<int> shoulders = new();

        // 원본 스킨은 체형과 발톱 길이가 다르다. 처음 완성된 대기 자세에서 딱 한 번 잰다.
        void ReadPads(Mesh sample)
        {
            if (!UseSteps || measured || !hasBase || !sample) return;
            var inverse = Quaternion.Inverse(pivot.rotation);
            var size = Mathf.Abs(pivot.lossyScale.y);
            float l = float.PositiveInfinity, r = l;
            Vector3 lt = default, rt = default;
            foreach (var sole in soles)
            {
                if (!sole.skin || !sole.skin.enabled || !sole.skin.gameObject.activeInHierarchy) continue;
                sole.skin.BakeMesh(sample, false);
                sample.GetVertices(vertices);
                var matrix = sole.skin.transform.localToWorldMatrix;
                void Toe(System.Collections.Generic.List<int> keys, Transform foot, ref float low, ref Vector3 last)
                {
                    foreach (int index in keys)
                    {
                        var p = inverse * (matrix.MultiplyPoint3x4(vertices[index]) - foot.position);
                        low = Mathf.Min(low, p.y);
                        if (p.z * .20f - p.y > last.z * .20f - last.y) last = p;
                    }
                }
                Toe(sole.left, left, ref l, ref lt);
                Toe(sole.right, right, ref r, ref rt);
            }
            if (!float.IsFinite(l) || !float.IsFinite(r) || l >= 0 || r >= 0) return;
            leadPad = new Sole(new Vector3(leftBase.x * size, -l, leftBase.z * size), leftBasis, lt);
            rearPad = new Sole(new Vector3(rightBase.x * size, -r, rightBase.z * size), rightBasis, rt);
            restHip = hipBase * size;
            restHip.y += (-l - leftBase.y * size);
            var pads = new System.Collections.Generic.List<Transform>();
            foreach (var foot in new[] { left, right })
                foreach (var joint in foot.GetComponentsInChildren<Transform>(true))
                    if (joint != foot) pads.Add(joint);
            var throwSide = new System.Collections.Generic.List<int>();
            for (int i = 0; i < joints.Length; ++i)
            {
                var name = joints[i].name;
                if (name is "LeftArm" or "LeftForeArm") throwSide.Add(i);
                if (name is "LeftArm" or "LeftForeArm" or "LeftHand" or "RightArm" or "RightForeArm" or "RightHand")
                    shoulders.Add(i);
            }
            leftThrow = throwSide.ToArray();
            toes = pads.ToArray();
            toeRest = new Quaternion[toes.Length];
            for (int i = 0; i < toes.Length; ++i) toeRest[i] = toes[i].localRotation;
            previousPose = new Quaternion[joints.Length];
            incoming = new Quaternion[joints.Length];
            measured = true;
        }

        static float EaseStep(float time, float start, float end) =>
            Mathf.SmoothStep(0, 1, Mathf.InverseLerp(start, end, time));
        static float LiftFoot(float phase)
        {
            float s = Mathf.Sin(Mathf.PI * Mathf.Clamp01(phase));
            return s * s;
        }

        // 2초 피격의 원래 뒷걸음 순서대로 지지발을 교대한다.
        // 피격 시간이 멈춘 동안에는 발도 멈춘다. 피격을 다시 받으면 바로 전 동작에서 이어진다.
        void Stagger(float time, Vector3 origin, Quaternion heading, ref Vector3 a, ref Vector3 b)
        {
            if (previousHit < 0 || time < previousHit)
            {
                System.Array.Copy(previousPose, incoming, joints.Length);
                struckHip = previousHip;
                stepLeft = lastLeft;
                stepRight = lastRight;
            }
            var inv = Quaternion.Inverse(heading);
            var delta = inv * (hips.position - origin) - restHip;
            float restore = EaseStep(time, 1.37f, 1.965f);
            var motion = Vector3.Scale(delta, new Vector3(.91f, .79f, .79f)) * (1 - restore);
            var center = origin + heading * (restHip + motion);
            float absorb = .38f * EaseStep(time, -.030f, .042f) + .62f * EaseStep(time, -.01f, .148f);
            if (time < .160f)
            {
                float w = .31f * EaseStep(time, -.023f, .048f) + .69f * EaseStep(time, -.005f, .159f);
                for (int i = 0; i < joints.Length; ++i)
                    joints[i].localRotation = Quaternion.Slerp(incoming[i], joints[i].localRotation, w);
            }
            // 첫 피격에서 양팔이 대기 자세의 반대쪽을 넘어가더라도 한 프레임에 뒤집히지 않게 한다.
            if (time < .34f)
            {
                float dt = time >= previousHit && previousHit >= 0 ? time - previousHit : Mathf.Max(time, 0);
                float step = Mathf.Lerp(12f, 32f, EaseStep(time, .17f, .34f)) * dt * FishmanArt.FramesPerSecond;
                foreach (var i in shoulders)
                    joints[i].localRotation = Quaternion.RotateTowards(previousPose[i], joints[i].localRotation, step);
            }
            hips.position = Vector3.Lerp(struckHip, center, absorb);

            var back = Vector3.back * scale;
            var straight = Vector3.up * scale;
            Vector3 Step(Vector3 from, Vector3 to, float t, float arc)
            {
                float stride = EaseStep(t, .183f, .817f);
                return Vector3.Lerp(from, to, stride) + straight * (arc * LiftFoot(t));
            }
            var lead = a + back * .577f;
            var catchFoot = b + back * .315f;
            var rear = b + back * .645f;
            var from = inv * (stepLeft - origin);
            var support = inv * (stepRight - origin);
            a = time < .85f ? Step(from, lead, (time - .143f) / .36f, .119f)
                : Step(lead, a, (time - .92f) / .46f, .123f);
            b = time < .401f ? Step(support, catchFoot, time / .222f, .093f)
                : time < 1.06f ? Step(catchFoot, rear, (time - .473f) / .318f, .118f)
                : Step(rear, b, (time - 1.26f) / .541f, .158f);
        }

        // 앞발 선착지와 뒤꿈치 밀기를 끝내고 나면 빠져나가는 쪽 발을 먼저 뗀다.
        void SpearSupport(Take clip, float frame, ref Vector3 a, ref Vector3 b,
            ref float l, ref float r, ref float rightHeel)
        {
            float forward = frame - clip.contact;
            bool twice = clip.second > clip.contact;
            float last = twice ? frame - clip.second : forward;
            float retreat = last - (twice ? 0f : 9f);
            if (forward < -34f)
            {
                l = EaseStep(forward, -38f, -44f);
                r = EaseStep(forward, -38f, -45f);
                a.y += .079f * scale * EaseStep(forward, -51, -43);
                b.y += .112f * scale * EaseStep(forward, -49, -42);
                return;
            }
            if (retreat > 44f)
            {
                l = EaseStep(retreat, 49f, 56f);
                r = EaseStep(retreat, 48f, 55f);
                a.y += scale * .180f * EaseStep(retreat, 61, 53);
                b.y += scale * .164f * EaseStep(retreat, 59, 52);
                return;
            }

            l = EaseStep(forward, -33f, -25f) * EaseStep(retreat, 36f, 26f);
            r = EaseStep(forward, -32f, -24f) * EaseStep(retreat, 39f, 30f);
            float stride = Mathf.InverseLerp(-26, -10, forward);
            float set = EaseStep(stride, .11f, .85f);
            float follow = Mathf.InverseLerp(-13, -3, forward);
            float brace = EaseStep(follow, .129f, .861f);
            a.x = -.253f * scale;
            a.z = Mathf.Lerp(-.232f, .201f, set) * scale;
            a.y += (.11f * LiftFoot(stride) + .115f * EaseStep(retreat, 19, 29)) * scale;
            b.x = .290f * scale;
            b.z = Mathf.Lerp(-.594f, -.27f, brace) * scale;
            b.y += (.113f * LiftFoot(follow) + .110f * EaseStep(retreat, 23, 32)) * scale;
            // 연타 사이 목표가 뒤로 밀려도 이미 디딘 발은 같이 끌려가지 않는다.
            if (forward < -23 || previousTake != clip || frame < previousFrame) planted = StopPoint;
            a += planted;
            b += planted;
            rightHeel = 10 * FishmanMotion.Beat(forward, -7, 1, 11);
            if (twice) rightHeel += 10 * FishmanMotion.Beat(last, -8, 1, 10);
        }


        void PufferSupport(Take clip, float frame, ref Vector3 a, ref Vector3 b, ref float l, ref float r)
        {
            if (clip.contact < 0)
            {
                float step = Mathf.InverseLerp(11, 37, frame) - Mathf.InverseLerp(94, 120, frame);
                a += new Vector3(-.089f, 0, .103f) * (EaseStep(step, .10f, .90f) * scale);
                a.y += LiftFoot(step) * .094f * scale;
                return;
            }
            float t = frame - clip.contact;
            if (t < -20)
            {
                l = EaseStep(t, -26, -33);
                r = EaseStep(t, -30, -37);
                a.y += .133f * scale * EaseStep(t, -37, -31);
                b.y += .094f * scale * EaseStep(t, -39, -33);
            }
            else if (t < 28)
            {
                l = EaseStep(t, 6, 12) * EaseStep(t, 23, 17);
                r = EaseStep(t, 7.5f, 13) * EaseStep(t, 21, 16);
                if (t <= 11 || previousTake != clip || frame < previousFrame) planted = StopPoint;
                a += planted;
                b += planted;
                a.y += scale * (.11f * EaseStep(t, 13, 8) + .12f * EaseStep(t, 14.75f, 20.75f));
                b.y += scale * (.12f * EaseStep(t, 13.75f, 9) + .135f * EaseStep(t, 14.75f, 20.75f));
            }
            else
            {
                l = EaseStep(t, 32, 40);
                r = EaseStep(t, 31, 38);
                a.y += scale * .123f * EaseStep(t, 44, 36);
                b.y += scale * .097f * EaseStep(t, 41, 34);
            }
        }

        void ThrowSupport(Move role, float age, ref Vector3 a, ref Vector3 b, ref float heelL, ref float heelR)
        {
            if (role == Move.Stone)
            {
                float phase = Mathf.InverseLerp(-24, -6, age) - Mathf.InverseLerp(14, 26.6f, age);
                float stride = EaseStep(phase, .115f, .885f);
                b += new Vector3(-.064f, 0, .923f) * (stride * scale);
                b.y += (age < 0 ? .212f : .153f) * LiftFoot(phase) * scale;
                float pivoting = EaseStep(age, -14, -1) * EaseStep(age, 19, 10);
                float off = EaseStep(age, -1, 7) * EaseStep(age, 17, 11);
                heelL = 15 * pivoting + 12 * off;
                a.y += (.083f * off + .010f * pivoting) * scale;
            }
            else
            {
                float phase = Mathf.InverseLerp(-33, -10, age) - Mathf.InverseLerp(25, 52, age);
                a += new Vector3(-.047f, 0, .21f) * (EaseStep(phase, .13f, .88f) * scale);
                a.y += .108f * LiftFoot(phase) * scale;
                heelR = 22 * FishmanMotion.Beat(age, -15, 5, 25);
            }
        }

        void RememberStep()
        {
            lastLeft = left.position;
            lastRight = right.position;
            for (int i = 0; i < joints.Length; ++i) previousPose[i] = joints[i].localRotation;
            previousHip = hips.position;
            previous = true;
        }

        internal void FinishStep(Vector3 origin, Quaternion heading, Move role, Take clip, float frame, float recoil, float dodge = 0)
        {
            if (!UseSteps || !measured || !hasBase || stage.PlayingEntrances) return;
            // 입장 직후 첫 행동이나 피격부터 시작할 수 있다. 그때는 직전 대기 자세가
            // 없으므로 현재 모델의 골반과 관절을 시작점으로 쓴다.
            if (!previous) RememberStep();
            var a = leadPad.ankle;
            var b = rearPad.ankle;
            float l = 1, r = 1, heelL = 0, heelR = 0;
            if (recoil >= 0)
                Stagger(recoil, origin, heading, ref a, ref b);
            else if (clip != null)
            {
                // 연속 투석은 같은 클립을 바로 다시 쓴다. 마지막 동작에서 고개와 어깨를 이어 받는다.
                if (clip != previousTake || frame < previousFrame)
                {
                    // 회피 중에는 이미 두 클립이 섞이고 있다. 그 직전의 대기 자세로 되감지 않는다.
                    enterFrame = dodge > 0 ? frame - 10 : frame;
                    preparedHip = previousHip;
                    System.Array.Copy(previousPose, incoming, joints.Length);
                }
                // 투창 예고에 이미 올려 둔 손은 이전 프레임에서 이어 받는다.
                if (role != Move.Double && frame < enterFrame + 9 && !recovering)
                {
                    float hold = EaseStep(frame - enterFrame, -1, 9);
                    for (int i = 0; i < joints.Length; ++i)
                        joints[i].localRotation = Quaternion.Slerp(incoming[i], joints[i].localRotation, hold);
                    hips.position = Vector3.Lerp(preparedHip, hips.position, hold);
                }
                if (role == Move.Double)
                {
                    if (!recovering && frame < enterFrame + 7)
                        hips.position = Vector3.Lerp(preparedHip, hips.position, EaseStep(frame - enterFrame, 0, 7));
                    SpearSupport(clip, frame, ref a, ref b, ref l, ref r, ref heelR);
                }
                else if (role == Move.Spike)
                    PufferSupport(clip, frame, ref a, ref b, ref l, ref r);
                else if (role == Move.Stone || role == Move.Spear)
                    ThrowSupport(role, frame - clip.release, ref a, ref b, ref heelL, ref heelR);
            }
            // 돌을 놓은 뒤 팔꿈치와 손목을 차례로 거둔다.
            if (clip != null && role == Move.Stone && previousTake == clip)
            {
                float age = frame - clip.release;
                float follow = EaseStep(age, 0, 1.8f) * EaseStep(age, 26, 18);
                if (follow > 0)
                {
                    float progress = 1 - Mathf.Pow(.67f * follow, Mathf.Max(0,frame - previousFrame));
                    foreach (var i in leftThrow)
                        joints[i].localRotation = Quaternion.Slerp(previousPose[i], joints[i].localRotation, progress);
                }
            }
            // 연속 지원을 위해 피격의 뒷걸음을 도중에 끝낸 경우만 실제로 딛던 곳에서 발을 거둔다.
            // 원래 피격이 끝났거나 이미 던지기 시작했으면 해당 클립의 발 위치를 그대로 따른다.
            if (role == Move.Stone)
            {
                if (recoil >= 0 || clip != null || dodge > 0)
                    stoneRecovery = -1f;
                else if (previousHit >= 0 && previousHit < 1.8f)
                {
                    var inverse = Quaternion.Inverse(heading);
                    stepLeft = inverse * (lastLeft - origin);
                    stepRight = inverse * (lastRight - origin);
                    stoneRecovery = Time.time;
                }
                if (stoneRecovery >= 0)
                {
                    float age = Time.time - stoneRecovery;
                    Vector3 Settle(Vector3 from, Vector3 to, float t)
                    {
                        float rise = Mathf.Min(.053f * scale, .13f * Vector3.Distance(from, to));
                        return Vector3.Lerp(from, to, EaseStep(t, 0, 1)) + Vector3.up * (rise * LiftFoot(t));
                    }
                    a = Settle(stepLeft, a, age / .142f);
                    b = Settle(stepRight, b, (age - .105f) / .15f);
                    if (age >= .255f) stoneRecovery = -1f;
                }
            }
            previousTake = clip;
            previousFrame = frame;
            previousHit = recoil;
            legBlend = Mathf.Min(1, legBlend + Time.deltaTime / .174f);
            l *= legBlend * (1 - dodge);
            r *= legBlend * (1 - dodge);
            for (int i = 0; i < toes.Length; ++i)
            {
                float hold = toes[i].IsChildOf(left) ? l : r;
                toes[i].localRotation = Quaternion.Slerp(toes[i].localRotation, toeRest[i], hold);
            }
            if (l > 0 || r > 0)
            {
                Foot Target(Transform foot, Sole rest, Vector3 local, float heel, float weight)
                {
                    var turn = Quaternion.AngleAxis(heel, Vector3.right);
                    var position = origin + heading * (local + rest.toe - turn * rest.toe);
                    position.y += stage.GroundAt(position) - origin.y;
                    return new Foot {
                        position = Vector3.Lerp(foot.position, position, weight),
                        rotation = Quaternion.Slerp(foot.rotation, heading * turn * rest.angle, weight)
                    };
                }
                var land = Target(left, leadPad, a, heelL, l);
                var brace = Target(right, rearPad, b, heelR, r);
                // 지지점을 멀리 두고 관절을 강제로 펴지 않도록 체중부터 무릎에 받는다.
                var lower = Mathf.Max(l * KneeRoom(left, land.position), r * KneeRoom(right, brace.position));
                if (lower > 0)
                {
                    float give = recoil >= 0 ? lower : Mathf.Min(lower, .040f * scale);
                    hips.position -= Vector3.up * give;
                }
                void Bend(Transform foot, Foot target, float weight, bool front)
                {
                    if (weight <= 0) return;
                    var upper = foot.parent.parent;
                    var leg = foot.parent;
                    var aim = heading * (Vector3.forward + Vector3.right * (front ? -.53f : .49f));
                    var pole = Vector3.Slerp((leg.position - upper.position).normalized, aim.normalized, weight);
                    // 떠 있는 발은 원래 궤도를 따라간다. 공중에서 지지발을 바꿀 때만
                    // 무릎이 한계까지 펴지기 전에 여유를 남겨 착지 자세로 이어 준다.
                    if (weight < 1)
                    {
                        var line = target.position - upper.position;
                        float reach = Vector3.Distance(upper.position, leg.position) + Vector3.Distance(leg.position, foot.position);
                        float cushion = 4f * weight * (1f - weight);
                        float limit = reach * (1f - .15f * cushion);
                        float band = reach * .142f * cushion;
                        float bend = Mathf.Max(0, band - Mathf.Abs(limit - line.magnitude));
                        float distance = Mathf.Min(line.magnitude, limit) - bend * bend / Mathf.Max(.0001f, 4 * band);
                        target.position = upper.position + line.normalized * distance;
                    }
                    upper.rotation = Quaternion.Slerp(upper.rotation, heading * (front ? leftThigh : rightThigh), weight);
                    leg.localRotation = Quaternion.Slerp(leg.localRotation, front ? leftKnee : rightKnee, weight);
                    MonsterFooting.Bend(foot, target.position, target.rotation, pole);
                }
                Bend(left, land, l, true);
                Bend(right, brace, r, false);
            }
            RememberStep();
            if (recoil >= 0 && recovering)
            {
                fromHip = previousHip;
                System.Array.Copy(previousPose, lastPose, joints.Length);
            }
        }
    }
}
