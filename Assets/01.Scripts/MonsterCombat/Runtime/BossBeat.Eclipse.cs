using UnityEngine;
using static UnityEngine.Mathf;

namespace OZGL4.Monsters
{
    internal sealed partial class BossBeat
    {
        // 광선은 한 번만 쏜다. 실제로 확정된 타격까지만 유지한 뒤 원본의 착지로 잇는다.
        internal const float RayLaunch = 2.48f, FirstRay = 2.63f, RayInterval = 1f / 15f;
        internal readonly int EclipseHits;
        internal float LastRay => FirstRay + Max(0, EclipseHits - 1) * RayInterval;
        // 이륙 시점은 고정하고 일식을 씹어 삼키는 준비 동작만 앞에 붙인다.
        float Intake => reduced || EclipseHits == 0 ? 0 : .8f;
        float EclipseLength => Intake + LastRay + 1.78f;
        internal float EclipseTime => Phase * EclipseLength - Intake;
        float RayContact(int index) => (Intake + FirstRay + index * RayInterval) / EclipseLength;
        internal float Recoil => EclipseHits < 8 ? 0 :
            Ease(-.19f, .024f, EclipseTime - LastRay) * (1 - Ease(.07f, .52f, EclipseTime - LastRay));
        internal DragonVfx FlightArt { get; private set; }
        internal TextAsset FlightMotion { get; private set; }
        internal float FlightFrame { get; private set; }
        internal Vector3? EclipseAim => flightRig != null && head ? head.position : null;
        Transform[] flightRig;
        UnityEngine.Pose[] restPose;
        DragonCast airCast;
        Transform lowerJaw;
        Vector3 flightBase, sweep;
        Quaternion heading;

        void BindFlight()
        {
            if (!Actor.TryGetComponent<MonsterSpeedProfile>(out var profile)) return;
            airCast = profile.CastFor(MonsterActionKey.Attack);
            if (airCast == null || !airCast.boss || !airCast.motion || airCast.landFrame <= airCast.hitFrame ||
                !profile.dragonVfx || !profile.phaseAsset) return;
            FlightArt = profile.dragonVfx;
            if (FlightArt.rig == null || FlightArt.rig.Length == 0) return;
            int stride = FlightArt.rig.Length * 7 + 16;
            var data = airCast.motion.GetData<float>();
            if (data.Length % stride != 0 || data.Length / stride <= airCast.landFrame + 30) return;
            flightRig = DragonPlayback.Resolve(body.Facing, FlightArt.rig);
            if (flightRig == null) return;
            restPose = DragonPlayback.Capture(flightRig);
            lowerJaw = System.Array.Find(flightRig, joint => joint.name == "JawBone");
            FlightMotion = airCast.motion;
            flightBase = Actor.transform.position;
            flightBase.y = stage.GroundAt(flightBase) + profile.phaseAsset.groundedLift * body.Facing.lossyScale.y;
            var lens = stage.GetComponent<GameLab.UI.BattleStageDirector>()?.view;
            sweep = lens ? Vector3.ProjectOnPlane(lens.transform.right, Vector3.up).normalized : Vector3.zero;
            var forward = Vector3.ProjectOnPlane(player.position - flightBase, Vector3.up);
            heading = Quaternion.LookRotation(forward) * Quaternion.Inverse(Quaternion.LookRotation(airCast.heading));
        }

        internal void ReleaseFlight()
        {
            if (flightRig == null) return;
            DragonPlayback.Restore(flightRig, restPose);
            flightRig = null;
            FlightMotion = null;
        }

        void SampleEclipse(Vector3 axis)
        {
            float t = EclipseTime, end = LastRay, since = t - end;
            // 짧은 광선도 입을 벌린 자세를 건너뛰지 않고 같은 착지 프레임에 발을 붙인다.
            float lastFire = 114 + Min(40, (end - FirstRay) * 48);
            float f = t < .68f ? 26 * Ease(0, .68f, t) :
                t < 1.68f ? Lerp(26, 80, t - .68f) :
                t < RayLaunch ? Lerp(80, airCast.eventFrame, InverseLerp(1.68f, RayLaunch, t)) :
                t < FirstRay ? Lerp(airCast.eventFrame, 114, InverseLerp(RayLaunch, FirstRay, t)) :
                since <= 0 ? Lerp(114, lastFire, InverseLerp(FirstRay, end, t)) :
                since < 1.21f ? Lerp(lastFire, airCast.landFrame, since / 1.21f) :
                Lerp(airCast.landFrame, airCast.landFrame + 30, InverseLerp(1.21f, 1.78f, since));
            FlightFrame = f;
            float flight = Ease(.83f, 1.66f, t) * (1 - Ease(.42f, 1.25f, since));
            float brace = Ease(1.88f, 2.55f, t) * (1 - Ease(.18f, .94f, since));
            float kick = Ease(RayLaunch, FirstRay, t) * (1 - Ease(FirstRay, FirstRay + .38f, t));
            // 도약 중 전장을 가로질러 선회한다. 두 발이 떠 있는 동안에만 이동한다.
            float sweepOut = Ease(.9f, 2.2f, t) * (1 - Ease(.26f, 1.21f, since));
            Vector3 offset = -axis * (.66f * flight + .74f * brace + kick * .57f);
            offset += sweep * (4.31f * sweepOut + .37f * kick);
            float lean = Ease(FirstRay, FirstRay + .94f, t) * (1 - Ease(.12f, .64f, since));
            offset += Vector3.up * (-.31f * flight + brace * (.42f + .144f * Sin(t * 8.1f))
                + .23f * kick - .94f * lean);
            offset += (-axis * .61f + Vector3.up * .38f + sweep * .22f) * Recoil;
            var bearing = Vector3.ProjectOnPlane(player.position - flightBase, Vector3.up);
            var turn = Quaternion.FromToRotation(bearing, Vector3.ProjectOnPlane(bearing - offset, Vector3.up));
            var data = FlightMotion.GetData<float>();
            DragonPlayback.PoseAt(flightRig, data, f, flightRig.Length * 7 + 16, flightBase + offset,
                Quaternion.SlerpUnclamped(Quaternion.identity, turn, .56f) * heading);
            float weight = Ease(-Intake, .24f - Intake, t) * (1 - Ease(1.41f, 1.78f, since));
            if (weight >= 1) return;
            for (int i = 0; i < flightRig.Length; ++i)
            {
                var bone = flightRig[i];
                bone.SetLocalPositionAndRotation(
                    Vector3.LerpUnclamped(restPose[i].position, bone.localPosition, weight),
                    Quaternion.SlerpUnclamped(restPose[i].rotation, bone.localRotation, weight));
            }
        }

        internal void LightEclipse(ref BossPhaseAsset.LightSample light)
        {
            float t = EclipseTime, exit = t - LastRay;
            float air = Ease(.22f, 1.09f, t) * (1 - Ease(.68f, 1.62f, exit));
            float charge = Ease(1.2f, RayLaunch, t) * (1 - Ease(.07f, .53f, exit));
            float fire = charge * (.93f + .07f * Cos((t - FirstRay) * 2 * PI / RayInterval));
            light.core = Vector4.Lerp(light.core, new Vector4(.23f,.38f,1.36f) * (1.34f + 1.16f * fire), air);
            light.glow = Vector4.Lerp(light.glow, new Vector4(1.14f,.92f,2.09f) * (1 + .82f * fire), air);
            light.ridge = Vector4.Lerp(light.ridge, new Vector4(.44f,.65f,2.6f), air);
            float bite = Ease(.08f,.29f,t) * (1 - Ease(.44f,1.01f,t));
            light.core += new Vector4(2.1f, .31f, .8f, 0) * bite;
            light.glow += new Vector4(1.26f, .13f, .39f, 0) * bite;
            light.phase.z += t * air;
            light.phase.w += fire;
        }

        void AimEclipse()
        {
            if (!head || !neck) return;
            float t = EclipseTime, since = t - LastRay;
            // 고개를 낮춰 문 뒤 아래턱이 먼저 닫히고, 목을 젖히며 삼킨다.
            float stoop = Ease(-.77f, -.18f, t) * (1 - Ease(.03f, .4f, t));
            float gulp = Ease(.12f, .49f, t) * (1 - Ease(.53f, .96f, t));
            float open = Ease(-.56f, -.14f, t) * (1 - Ease(.087f, .19f, t));
            float fire = Ease(1.89f, RayLaunch, t) * (1 - Ease(.12f, .68f, since));
            float aim = Max(fire, Max(stoop, gulp));
            var direction = (player.position + Vector3.up * .87f - head.position).normalized;
            if (stoop + gulp > 0)
            {
                var left = Vector3.ProjectOnPlane(direction, Vector3.up).normalized;
                left = Vector3.Lerp(left, -sweep, .55f * stoop).normalized;
                direction = (left + Vector3.up * (-.54f * stoop + .48f * gulp)).normalized;
            }
            var tilt = Quaternion.FromToRotation(head.forward, direction);
            neck.rotation = Quaternion.Slerp(Quaternion.identity, tilt, .38f * aim) * neck.rotation;
            head.rotation = Quaternion.Slerp(Quaternion.identity,
                Quaternion.FromToRotation(head.forward, direction), aim) * head.rotation;
            if (!lowerJaw) return;
            // YoungDragonHead의 로컬 위쪽은 아래턱을 향한다. 발사는 원본 개구 각도를 유지한다.
            float gape = open * 52 + fire * (1.6f * Sin(34 * t) - Recoil * 4);
            lowerJaw.rotation = Quaternion.AngleAxis(-gape, head.right) * lowerJaw.rotation;
        }
    }
}
