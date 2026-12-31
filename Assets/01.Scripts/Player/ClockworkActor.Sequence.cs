using GameLab.UI;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Rendering;
using System.Collections.Generic;
using Object = UnityEngine.Object;

public sealed partial class ClockworkActor
{
    sealed partial class Meridian
    {
        // 클립별 가속과 감속을 보존한다. 같은 곡선은 모든 연쇄에서 공유한다.
        static readonly (float f, float x)[] BladeArc =
        {
            (-17, 0),
            (-14, 3.8f),
            (-12, 6.6f),
            (-8, 13.1f),
            (-6, 19.2f),
            (-4, 27.2f),
            (-3, 30.45f),
            (-2, 32.13f),
            (-1, 33.49f),
            (0, 35),
            (1, 35.65f),
            (5, 39.6f),
            (9, 44.1f),
            (15, 58.6f),
            (21, 68.1f),
            (26, 76)
        };
        static readonly (float f, float x)[] ArrowFlightNear =
        {
            (-9f - 17, 0),
            (-9f - 13, 7),
            (-9f - 7, 16),
            (-9f - 3, 21),
            (-9f, 25),
            (-9f * .62f, 31),
            (0, 39),
            (7, 50),
            (12, 56),
            (19, 64),
            (24, 68)
        };
        static readonly (float f, float x)[] ArrowFlightFar =
        {
            (-12f - 17, 0),
            (-12f - 13, 7),
            (-12f - 7, 16),
            (-12f - 3, 21),
            (-12f, 25),
            (-12f * .62f, 31),
            (0, 39),
            (7, 50),
            (12, 56),
            (19, 64),
            (24, 68)
        };
        static readonly (float f, float x)[] SpellCast =
        {
            (-23, 0),
            (-17, 8),
            (-13, 14),
            (-9, 19.1f),
            (-6, 22),
            (-2, 25.7f),
            (0, 28),
            (7, 38),
            (11, 45),
            (18, 58),
            (25, 71)
        };
        static readonly (float f, float x)[] ReverseArc =
        {
            (-22, 3),
            (-16, 9),
            (-12, 16),
            (-7, 19.8f),
            (-4, 21.4f),
            (-2, 23.6f),
            (0, 26),
            (3, 29.7f),
            (8, 36),
            (11, 41),
            (15, 50),
            (21, 61),
            (25, 69)
        };
        static readonly (float f, float x)[] Thrust =
        {
            (-22, 8),
            (-16, 16),
            (-11, 21),
            (-6, 24),
            (-3, 27),
            (-1, 29.75f),
            (0, 30.94f),
            (2, 32.86f),
            (6, 37),
            (10, 43),
            (15, 52),
            (20, 61),
            (25, 69)
        };
        static readonly (float f, float x)[] SecondShotNear =
        {
            (-9f - 16, 0),
            (-9f - 6, 15),
            (-9f - 3, 22),
            (-9f, 27),
            (-9f + 3, 30),
            (0, 37),
            (8, 48),
            (12, 54),
            (20, 64),
            (25, 66)
        };
        static readonly (float f, float x)[] SecondShotFar =
        {
            (-12f - 16, 0),
            (-12f - 6, 15),
            (-12f - 3, 22),
            (-12f, 27),
            (-12f + 3, 30),
            (0, 37),
            (8, 48),
            (12, 54),
            (20, 64),
            (25, 66)
        };
        static readonly (float f, float x)[] SecondSpell =
        {
            (-22, 0),
            (-16, 10),
            (-11, 17),
            (-6, 20),
            (0, 23.5f),
            (6, 33),
            (11, 44),
            (18, 56),
            (25, 63)
        };
        static readonly (float f, float x)[] Dash =
        {
            (-34, 0),
            (-32, 5),
            (-30, 10.8f),
            (-25, 15),
            (-18.5f, 21),
            (-16, 31),
            (-14, 45)
        };
        static readonly (float f, float x)[] Retreat =
        {
            (0, 0),
            (3, 5.7f),
            (5, 9),
            (16, 23),
            (18, 26.9f),
            (20, 30.1f),
            (23, 33.65f),
            (26, 35.2f)
        };
        static readonly (float f, float x)[] BladeBlend =
        {
            (-19.2f, 20.1f),
            (-17, 24),
            (-14, 32),
            (-12, 45)
        };
        Vector3 Flat(Vector3 v) => Vector3.ProjectOnPlane(v, groundUp);
        float C(float k) => Mathf.Clamp01(k);
        float Map(float k, float a, float b, float x, float y) => Mathf.Lerp(x, y, Mathf.InverseLerp(a, b, k));
        int HandType(BagItem item) => item.Data.AttackStyle == AttackStyle.Ranged ? 1 : item.Data.AttackStyle == AttackStyle.Magic ? 2 : 0;
        float ClockKey(float k, (float f, float x)[] v)
        {
            if (k <= v[0].f)
                return v[0].x;
            int i = 1;
            while (i < v.Length && k > v[i].f)
                i++;
            if (i >= v.Length)
                return v[v.Length - 1].x;
            float D(int a, int b) => (v[b].x - v[a].x) / (v[b].f - v[a].f);
            float T(int a)
            {
                if (a == 0 || a == v.Length - 1)
                    return 0;
                float m = D(a - 1, a), p = D(a, a + 1);
                return m * p <= 0 ? 0 : 2 * m * p / (m + p);
            }

            float h = v[i].f - v[i - 1].f, u = (k - v[i - 1].f) / h, s = 1 - u;
            return v[i - 1].x * (1 + 2 * u) * s * s + v[i].x * (1 + 2 * s) * u * u + h * u * s * (T(i - 1) * s - T(i) * u);
        }

        void ClearMix()
        {
            if (!owner.graph.IsValid())
                return;
            for (int i = 0; i < owner.clips.Length; i++)
                owner.mixer.SetInputWeight(i, 0);
        }

        void SetMotion((string clip, float frame, Vector3 pos, Quaternion face) a, (string clip, float frame, Vector3 pos, Quaternion face) b, float weight)
        {
            ClearMix();
            void Give(string label, float f, float w)
            {
                if (w <= 0)
                    return;
                int slot = owner.slots[label];
                owner.clips[slot].SetTime(f / 30.0);
                owner.mixer.SetInputWeight(slot, w);
            }

            if (a.clip == b.clip)
                Give(a.clip, Mathf.Lerp(a.frame, b.frame, weight), 1);
            else
            {
                Give(a.clip, a.frame, 1 - weight);
                Give(b.clip, b.frame, weight);
            }

            kt.SetPositionAndRotation(Vector3.Lerp(a.pos, b.pos, weight), Quaternion.Slerp(a.face, b.face, weight));
            owner.graph.Evaluate(0);
        }

        Vector3 LandingOf(int id)
        {
            var prev = banks[id];
            return prev.clip == "Heavy" ? prev.origin + prev.face * Vector3.forward * 1.71f : prev.clip == "Gyro" ? prev.origin + prev.face * Vector3.forward * .23f : prev.clip == "Attack" ? prev.origin + prev.face * Vector3.forward * .42f : prev.origin;
        }

        internal void PlanStroke(BagItem item, Transform enemy, Vector3 target, int legs, bool active, int slot = -1)
        {
            var id = item.Record.FamilyId;
            var k = HandType(item);
            var prev = banks.Count > 0 ? banks[banks.Count - 1] : default;
            bool close = banks.Count > 0 && prev.near;
            Vector3 baseAt = close ? LandingOf(banks.Count - 1) : home;
            bool turn = close && prev.target && prev.target != enemy;
            var footPoint = close && turn ? baseAt : home;
            var ft = Flat(target - footPoint);
            Quaternion face = ft.sqrMagnitude > .0001f ? Quaternion.LookRotation(ft) : kt.rotation;
            Vector3 front = face * Vector3.forward;
            bool carried = close && (!turn || ft.magnitude < 2.89f);
            // Root offsets are authored in the moves. Their common reference is the planted right toe.
            bool firstBlade = k == 0 && !carried;
            string name = k == 0 ? (firstBlade ? "Heavy" : (hammer % 2 == 1 ? "Gyro" : "Attack")) : k == 1 ? ((volleys & 1) == 0 ? "Trio" : "Sighting") : ((spirals & 1) == 0 ? "AttackMagic" : "Buff");
            if (k == 0)
            {
                if (firstBlade)
                    hammer = 0;
                hammer++;
            }

            if (k == 1)
                volleys++;
            if (k == 2)
                spirals++;
            Vector3 pos = home;
            if (firstBlade)
                pos = footPoint + front * Mathf.Max(0, ft.magnitude - 2.65f);
            else if (close)
            {
                if (k == 0)
                    pos = footPoint + front * (ft.magnitude - (name == "Gyro" ? 1.53f : 1.84f));
                else
                    pos = baseAt;
            }

            int travel = k == 0 ? 6 : k == 1 ? (carried ? 9 : 12) : 6;
            int minLead = firstBlade ? 30 : k == 0 ? 20 : k == 1 ? 20 : 21;
            // 방어구를 지날 때 흘러간 시간과 검의 실제 타점을 구분한다.
            int fromTick = Supporting ? Mathf.Max(prev.hit, Mathf.FloorToInt(nowTick) - 4) : prev.hit;
            int launch = (banks.Count == 0 ? 0 : fromTick + (firstBlade ? 7 : 3)) + minLead + Mathf.Clamp(legs - 1, 0, 4) * 2;
            int contact = launch + travel;
            banks.Add(new Stroke { clip = name, kind = k, reload = fromTick, launch = launch, hit = contact, target = enemy, goal = target, face = face, origin = pos, near = k == Blade || close, id = id });
            stroke = banks.Count - 1;
            Waiting = !active;
            priorFinished = stroke == 0 || Supporting;
            Supporting = false;
            reachAdvance = reachSample = 0;
            reachSlot = slot;
            if (!active && k == Spell)
                effects.TrackSpire(owner.marker, enemy);
        }

        int reachSlot;
        float reachSample, reachAdvance;
        void SizeStride(int i)
        {
            if (i == 0 || reachSlot < 0)
                return;
            var s = banks[i];
            if (s.kind != Blade || !s.target)
                return;
            float age = nowTick - Reload(i);
            bool close = s.clip != "Heavy";
            int sample = close ? 6 : 10;
            int settle = close ? 16 : 19;
            if (age < sample || lastTick - Reload(i) >= settle)
                return;
            Vector3 forward = s.face * Vector3.forward;
            bool start = Crossed(Reload(i) + sample), end = Crossed(Reload(i) + sample + 4);
            if ((start || end) && owner.host.TryGetComponent<PlayerBattlePresenter>(out var presenter) && presenter.TryClockworkAim(reachSlot, AttackStyle.Melee, out var target, out var surface) && target == s.target)
            {
                float depth = Vector3.Dot(Flat(surface - s.goal), forward);
                if (start)
                    reachSample = depth;
                if (end)
                {
                    float speed = (depth - reachSample) * .25f;
                    float path = depth + Mathf.Max(0, speed) * Mathf.Min(14, s.launch - nowTick);
                    float bound = Vector3.Dot(Flat(s.target.position - s.goal), forward);
                    reachAdvance = Mathf.Clamp(path, 0, Mathf.Clamp(bound, 0, .48f));
                    if (!close)
                        reachAdvance += .145f;
                }
            }

            if (age <= sample + 4 || reachAdvance < .002f)
                return;
            float change = Ramp(age, sample + 4, settle) - Ramp(lastTick - Reload(i), sample + 4, settle);
            s.origin += forward * (change * reachAdvance);
            banks[i] = s;
        }

        Vector3 SparkAt(int i)
        {
            var s = banks[i];
            if (s.kind != 0)
                return s.goal;
            // The downward cut meets the torso above the horizontal stroke. Align only the local burst.
            var tip = bladeHand.TransformPoint(edgeLocal);
            var diff = tip - s.goal;
            var horizontal = Flat(diff);
            var join = s.goal + groundUp * Mathf.Clamp(diff.y, -.08f, .37f) + Vector3.ClampMagnitude(horizontal, .105f);
            return join;
        }

        float HitAge(int i, float f)
        {
            if (f < 0)
                return f;
            float stop = banks[i].delay;
            return f < stop ? 0 : f - stop * (1 - Ramp(f, stop, stop + 14.7f));
        }

        float Local(int i) => HitAge(i, nowTick - banks[i].hit);
        float Reload(int i) => banks[i].reload;
        float ActionFrame(int i)
        {
            var p = banks[i];
            float d = Local(i);
            if (p.kind == 0)
                return ClockKey(d, BladeArc);
            if (p.kind == 1)
            {
                float n = p.hit - p.launch;
                return ClockKey(d, n == 9 ? ArrowFlightNear : ArrowFlightFar);
            }

            return ClockKey(d, SpellCast);
        }

        float LimbPhase(int i)
        {
            var p = banks[i];
            float d = Local(i);
            if (p.clip == "Gyro")
                return ClockKey(d, ReverseArc);
            if (p.clip == "Attack")
                return ClockKey(d, Thrust);
            if (p.clip == "Sighting")
            {
                float n = p.hit - p.launch;
                return ClockKey(d, n == 9 ? SecondShotNear : SecondShotFar);
            }

            if (p.clip == "Buff")
                return ClockKey(d, SecondSpell);
            return ActionFrame(i);
        }

        float SlideAmount(float a)
        {
            float v = 2 * C(a) - 1;
            return .5f + v * (.625f - .125f * v * v * v * v);
        }

        (string clip, float frame, Vector3 pos, Quaternion face) MainPose(int i)
        {
            var p = banks[i];
            float d = Local(i);
            if (p.clip == "Heavy" && d < -14)
            {
                float frame = ClockKey(d, Dash);
                Vector3 begin = i > 0 ? LandingOf(i - 1) : home;
                var pos = Vector3.Lerp(begin, p.origin, SlideAmount(Mathf.InverseLerp(-30, -18.5f, d)));
                return ("Approach", frame, pos, p.face);
            }

            float pose = LimbPhase(i);
            Vector3 shift = p.origin;
            return (p.clip, pose, shift, p.face);
        }

        float ReturnHead(int i) => banks[i].clip == "Heavy" ? 22 : 15;
        float ReturnAge(int i) => Local(i) - ReturnHead(i);
        (string clip, float frame, Vector3 pos, Quaternion face) LeavePose(int i)
        {
            var p = banks[i];
            float age = ReturnAge(i);
            Vector3 point = p.origin;
            if (p.clip != "Heavy")
            {
                float z = p.clip == "Attack" ? .29f : 0;
                point = point + p.face * Vector3.forward * (z - 1.71f);
            }

            float f = ClockKey(age, Retreat);
            return ("Return", f, Vector3.Lerp(point, home, SlideAmount((age - 5) / 11)), p.face);
        }

        void Body(int i)
        {
            var p = banks[i];
            float t = Local(i);
            var main = MainPose(i);
            var a = main;
            var b = main;
            int prev = i - 1;
            float w = 1;
            if (i == 0 && nowTick < 10)
            {
                a = ("Idle", Mathf.Repeat(initialIdle + .5f * nowTick, 80), home, startAim);
                var ready = ("SetFeet", Map(nowTick, 0, 6, 1, 16), home, p.face);
                if (nowTick < 4)
                {
                    b = ready;
                    w = Ramp(nowTick, -1, 4);
                }
                else
                {
                    a = ready;
                    w = Ramp(nowTick, 4, 8);
                }
            }
            else if (i > 0)
            {
                int gap = p.hit - p.reload;
                float begin = p.clip == "Heavy" ? 4 : banks[i - 1].kind == 0 ? 6 : 4;
                float endTime = p.clip == "Heavy" ? gap - 29 : p.kind == 1 ? gap - (p.hit - p.launch) - 6 : p.kind == 0 ? gap - 12 : gap - 11;
                w = Ramp(nowTick - Reload(i), begin, Mathf.Max(begin + 7, endTime));
                if (w < 1)
                    a = MainPose(i - 1);
            }

            if (p.clip == "Heavy" && t >= -19 && t <= -12)
            {
                a = ("Approach", ClockKey(t, BladeBlend), main.pos, p.face);
                b = ("Heavy", LimbPhase(i), main.pos, p.face);
                w = Ramp(t, -19, -12.8f);
            }

            float settling = doneTick > 0 ? doneTick - nowTick : 120;
            if (doneTick > 0 && p.near && ReturnAge(i) >= 0)
            {
                b = LeavePose(i);
                w = Ramp(ReturnAge(i), 0, 5);
            }

            if (settling <= 12)
            {
                a = b;
                b = ("EaseFeet", Map(settling, 12, 0, 0, 16), home, p.face);
                w = 1 - Ramp(settling, 2, 12);
            }

            SetMotion(a, b, w);
            SetFeet(i);
        }

        Quaternion palmFrom;
        void KeepArm(int i)
        {
            var current = brace.localRotation;
            float swing = Quaternion.Angle(palmFrom, current);
            float d = Local(i);
            // Preserve authored grip through the actual swing; remove the isolated wrist flip in the travel keys.
            float limit = banks[i].clip == "Heavy" && d < -12 || d > 15 ? 21f : 42f;
            limit *= Mathf.Clamp(nowTick - lastTick, .08f, 3f);
            if (swing > limit)
                brace.localRotation = Quaternion.RotateTowards(palmFrom, current, limit);
            palmFrom = brace.localRotation;
        }

        // Shoulder ratchet. The graph evaluates the original hand, elbow and foot tracks first.
        // Restore pressure to zero before the release frame. Do not move the timed contact.
        void LoadShoulders(int i)
        {
            var st = banks[i];
            float t = nowTick - st.launch;
            float h = Local(i);
            float age = nowTick - Reload(i);
            float pull = Pulse(t, -16f, -9.8f, -7.8f, -2.5f);
            float catchAt = Pulse(t, -8f, -6.45f, -5.3f, -1.12f);
            float kick = (st.kind == 0 ? Pulse(h, 1, 4.4f, 5.1f, 10) : Pulse(t, .1f, 2.6f, 3.1f, st.kind == 2 ? 5.8f : 8.42f));
            float opening = i == 0 ? Pulse(age, .6f, 3.6f, 5.6f, 9.9f) : 0;
            float prev = 0;
            if (i > 0)
            {
                var old = banks[i - 1];
                if (old.kind == 0)
                    prev = Pulse(Local(i - 1), .6f, 2.1f, 2.5f, 5.7f) * .69f;
            }

            float reverse = (st.clip == "Gyro" || st.clip == "Buff") ? -1 : 1;
            if (st.kind == 0)
            {
                backRoll = reverse * (3.60f * pull - 1.12f * catchAt - 1.32f * kick);
                upperLift = 2.33f * pull - .88f * catchAt - .96f * kick;
            }
            else if (st.kind == 1)
            {
                backRoll = (st.clip == "Trio" ? -1 : 1) * (2.68f * pull - .84f * catchAt - 1.9f * kick);
                upperLift = 1.76f * pull - .82f * catchAt - 3.16f * kick;
            }
            else
            {
                backRoll = reverse * (-2.66f * pull + .69f * catchAt + 1.55f * kick);
                upperLift = 1.19f * pull - 1.72f * catchAt - 1.58f * kick;
            }

            upperLift += 1.98f * opening + 1.12f * prev;
            // Motion is a single shallow compression, a stop on the detent, then a snap
            // back to the artist's original attack. No stepped simulation of the hand.
            var a = upperBody.localRotation;
            var b = neckJoint.localRotation;
            upperBody.localRotation = a * Quaternion.Euler(upperLift, backRoll, -backRoll * .208f);
            neckJoint.localRotation = b * Quaternion.Euler(-upperLift * .53f, -backRoll * .59f, .088f * backRoll);
        }
    }
}
