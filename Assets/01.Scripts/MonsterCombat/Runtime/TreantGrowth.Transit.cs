using UnityEngine;
using static UnityEngine.Mathf;
using static UnityEngine.Vector3;

namespace OZGL4.Monsters
{
    public enum TreantTravel { Default, Tunnel, Wheel, Leap }

    public sealed partial class TreantGrowth
    {
        internal bool InTransit => IsMoving && route != TreantTravel.Default;
        TreantTravel route;
        float[] profileFracture;
        TreantGround soil;
        TreantVfx.Track burrow;
        Transform[] travelBones;
        Quaternion heading;
        Vector3 home, away;
        float inbound, outbound, retreat, size, tail;
        bool turning;
        bool Ram => role == TreantRole.Husk && route != TreantTravel.Default;
        float turns;
        const float Landing = .142f;

        void PlanTransit(float contact)
        {
            Upright();
            tail = 0;
            soil?.Clear();
            if (!TryGetComponent<MonsterSpeedProfile>(out var profile) || !profile.treantVfx ||
                profile.treantVfx.Find(MonsterActionKey.HeavyAttack) is not { } source) return;
            var art = profile.treantVfx;
            if (travelBones == null)
            {
                var bones = new Transform[art.paths.Length];
                for (int i = 0; i < bones.Length; i++)
                {
                    bones[i] = model.Model.transform.Find(art.paths[i]);
                    if (!bones[i]) return;
                }
                travelBones = bones;
            }
            burrow = source;
            profileFracture = art.fracture;
            soil ??= new TreantGround(stage.transform, art);
            heading = model.Facing.rotation;
            size = Abs(model.Model.transform.lossyScale.y);
            home = transform.position;
            home.y = stage.GroundAt(home);
            away = home + advance;
            away.y = stage.GroundAt(away);
            route = travel;
            if (route == TreantTravel.Default || route == TreantTravel.Wheel && !tuck ||
                route == TreantTravel.Leap && (!leap || leap.leap?.Length != leap.path.Length * travelBones.Length))
                route = TreantTravel.Tunnel;
            float distance = advance.magnitude;
            switch (route)
            {
                case TreantTravel.Wheel:
                    // 접고 내뻗는 동안에도 전진한다. 손이 닿는 순간이 전진의 끝이다.
                    // 3배속에서는 프레임 사이에 같은 면만 보이지 않게 바퀴 수를 낮춘다.
                    turns = FastAction ? 1 : 2;
                    inbound = Clamp(.268f + distance * .014f, .305f, .391f) + (Ram ? .029f : 0);
                    outbound = inbound * .926f;
                    float meet = inbound + (Ram ? .041f : .149f);
                    windup = meet - contact;
                    retreat = meet + Min(Ram ? .186f : .263f, swing - contact - .039f);
                    break;
                case TreantTravel.Leap:
                    inbound = Clamp(.624f + distance * .026f, .695f, .843f);
                    outbound = inbound * .84f;
                    windup = inbound - contact + .048f;
                    retreat = windup + swing - .16f;
                    break;
                default:
                    inbound = .772f;
                    outbound = .558f;
                    windup = inbound - Min(.309f, contact - .065f);
                    retreat = windup + swing - .197f;
                    break;
            }
            length = retreat + outbound + (route == TreantTravel.Wheel ? Landing : 0);
            BeginPass();
        }

        // 양쪽 모두 보스의 도약을 순서대로 쓴다. 짧은 복귀에는 발이 뜬 시간에 맞춰 높이를 낮춘다.
        // 잠행은 보스의 진입과 복귀 두 구간을 각각 쓴다. 공격은 역할별 원본 클립이 맡는다.
        void TravelAndStrike(float time, float at)
        {
            Upright();
            if (route == TreantTravel.Wheel)
            {
                Roll(time, at);
                return;
            }
            bool back = time > (inbound + retreat) * .5f;
            float span = back ? outbound : inbound;
            float local = back ? time - retreat : time;
            float t = Clamp01(local / span);
            float progress, lift = 0, fracture = 0, pose = 0, frame = 0;
            float arm = Ease(-.053f, .091f, time - windup) * Ease(.086f, -.083f, time - retreat);
            {
                bool jump = route == TreantTravel.Leap;
                var under = burrow.motion;
                frame = jump ? t * leap.landing : back ? Lerp(under.returning, under.Last, t) : t * under.landing;
                int i = (int)frame;
                int j = Min(i + 1, jump ? leap.path.Length - 1 : under.Last);
                float w = frame - i;
                var path = jump ? leap.path : under.path;
                var amount = jump ? leap.progress : under.progress;
                progress = Lerp(amount[i], amount[j], w);
                if (!jump && back) progress = 1 - progress;
                lift = (Lerp(path[i].y, path[j].y, w) - path[0].y) * (jump ? Min(size, 1.08f) : size / under.bakedFootScale);
                if (jump)
                {
                    if (back)
                    {
                        float ratio = outbound / inbound;
                        lift *= ratio * ratio;
                    }
                    // 돌아올 땐 정점부터 손을 천천히 내린다. 착지 직전에 손이 뚝 떨어지지 않게 한다.
                    pose = Ease(0, 8, frame) * (back ? Ease(54, 25, frame) : Ease(39, 26, frame));
                    if (!back) arm = Ease(24, 32, frame);
                }
                else
                {
                    fracture = Lerp(profileFracture[i], profileFracture[j], w);
                    pose = back ? Ease(127, 135, frame) * Ease(under.Last, under.Last - 10, frame) :
                        Ease(0, 7, frame) * Ease(34, 26, frame);
                    if (!back) arm = Ease(24, 33, frame);
                    else arm = Ease(134, 126, frame);
                }
            }
            Vector3 from = back ? away : home;
            Vector3 to = back ? home : away;
            var spot = Vector3.Lerp(from, to, progress);
            // 겹껍질은 가슴을 감싼 두 팔이 부딪힐 때까지 마지막 한 걸음만큼 더 밀고 들어간다.
            if (Ram && !back)
            {
                float drive = Ease(inbound - .259f, contactTime * length, time);
                const float last = 1.17f;
                spot -= ClampMagnitude(advance, last) * (progress * (1 - drive));
            }
            var shift = spot - home + up * lift;
            bool planted = t == (back ? 0 : 1) && arm > .5f;
            if (planted && model.ActionFeet == null) feet?.Reset();
            model.ActionFeet = planted ? feet : null;
            model.SamplePresentation(null, 0, 0, action, at, arm, shift);
            if (pose > 0) BossTravel(frame, pose);
            PassBeat(time);
            GroundPass(from, to, spot, local, span, back, fracture, lift);
        }

        void BossTravel(float frame, float weight)
        {
            var poses = route == TreantTravel.Leap ? leap.leap : burrow.poses;
            int i = (int)frame;
            int first = i * travelBones.Length;
            int next = Min(first + travelBones.Length, poses.Length - travelBones.Length);
            for (int n = 0; n < travelBones.Length; n++)
            {
                var joint = travelBones[n];
                var a = poses[first + n];
                var b = poses[next + n];
                var p = Vector3.Lerp(a.position, b.position, frame - i);
                var q = Quaternion.Slerp(a.rotation, b.rotation, frame - i);
                joint.SetLocalPositionAndRotation(Vector3.Lerp(joint.localPosition, p, weight),
                    Quaternion.Slerp(joint.localRotation, q, weight));
            }
            // 보스와 작은 개체의 발 길이가 다르므로 양발이 디디는 구간에만 발바닥의 오차를 없앤다.
            if (TrySole(out float low))
            {
                float plane = stage.GroundAt(model.Facing.position);
                float contact = route == TreantTravel.Leap ? Ease(22, 18, frame) : Ease(.13f, 0, Abs(low - plane));
                model.Facing.position += up * ((plane - low) * contact * weight);
            }
        }

        // 몸을 모으는 동안에는 가속하고, 다리를 펴는 마지막 반 바퀴에서 감속한다.
        internal static float WheelPhase(float t)
        {
            t = Clamp01(t);
            const float edge = .246f;
            float x = Min(t, 1 - t);
            float y = (x < edge ? x * x * .5f / edge : x - edge * .5f) / (1 - edge);
            return t < .5f ? y : 1 - y;
        }

        internal static float Track(float t, float impact)
        {
            // 등과 발이 먼저 도착해도 주먹이 멈추지 않게 마지막 거리를 남긴다.
            return WheelPhase(t) * .798f + Ease(.446f, impact - .087f, t) * .202f;
        }

        void Roll(float time, float at)
        {
            bool back = time > (inbound + retreat) * .5f;
            float t = Clamp01(back ? (time - retreat) / outbound : time / inbound);
            float u = WheelPhase(t);
            float hitAt = contactTime * length;
            float distance = back ? 1 - u : Track(time / inbound, hitAt / inbound);
            var center = Vector3.Lerp(home, away, distance);
            float launch = Ease(0, .103f, time);
            float settle = Ease(length, length - .198f, time);
            // 한 동작이 끝나면 다음 동작이 바로 이어져야 한다. 이동 중간에 대기를 넣지 않는다.
            float grip = launch * settle;
            float open = Ram ? Ease(inbound - .078f, hitAt - .012f, time) : Ease(inbound - .068f, inbound + .064f, time);
            float strikeWeight = open * Ease(retreat + .066f, retreat - .079f, time);
            float tuckTime = Lerp(.434f, .663f, t) * tuck.length;
            bool grounded = strikeWeight > .89f && time >= inbound && time < retreat;
            if (grounded && model.ActionFeet == null) feet?.Reset();
            model.ActionFeet = grounded ? feet : null;
            model.SamplePresentation(tuck, tuckTime, grip, action, at, strikeWeight, center - home);
            if (t > 0 && t < 1)
                Wheel(center, 360 * turns * (back ? -u : u));
            PassBeat(time);
            GroundPass(home, away, center, time, inbound, back, 0, 0);
        }

        // 방어 애니메이션에서 원목의 중심을 축으로 쓴다. 전투 루트와 각 관절의 회전은 유지한다.
        void Wheel(Vector3 center, float degrees)
        {
            var axis = Cross(up, advance.normalized);
            var pivot = center + (up * 1.393f + direction * .43f) * size;
            model.Facing.RotateAround(pivot, axis, degrees);
            float lowest = WheelBottom();
            // 접힌 팔과 자란 옹이의 지름이 달라진다. 정해진 반경을 쓰지 않고 현재 닿은 외곽으로 굴린다.
            if (float.IsFinite(lowest)) model.Facing.position += up * (stage.GroundAt(center) - lowest);
            turning = true;
        }

        void Update()
        {
            // 다음 프레임에 지면을 검사하기 전에 이번 프레임의 굴림만 푼다.
            if (turning) Upright();
        }

        void Upright()
        {
            if (turning && model && model.Facing) model.Facing.rotation = heading;
            turning = false;
        }

        void GroundPass(Vector3 from, Vector3 to, Vector3 spot, float time, float span, bool back, float fracture, float lift)
        {
            if (!battleLens || quiet || (stage.CombatAudio && stage.CombatAudio.HasModal)) { soil.Clear(); return; }
            if (route == TreantTravel.Wheel)
                soil.Roll(battleLens, home, away, time, inbound, contactTime * length, retreat, outbound, turns, size, Ram);
            else
                soil.Passage(battleLens, route, from, to, spot, time, span, back, Clamp(size, .74f, 1.18f), fracture, lift);
        }

        void Arrive()
        {
            Upright();
            // 끝 프레임의 (전체 길이 - 복귀 시작) / 복귀 길이는 반올림으로 1보다 작을 수 있다.
            if (route is TreantTravel.Wheel or TreantTravel.Leap) tail = .418f;
            else if (route == TreantTravel.Tunnel) soil?.Clear();
        }

        void SettleGround()
        {
            if (tail <= 0 || soil == null) return;
            tail -= Time.deltaTime;
            if (tail <= 0 || quiet) soil.Clear();
            else
            {
                float start = route == TreantTravel.Wheel ? length : outbound;
                GroundPass(away, home, home, start + .418f - tail, outbound, true, 0, 0);
            }
        }

        void EndTransit()
        {
            Upright();
            soil?.Dispose();
            soil = null;
            tail = 0;
            travelBones = null;
            burrow = null;
            profileFracture = null;
        }
    }
}
