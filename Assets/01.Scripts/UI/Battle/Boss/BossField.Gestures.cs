using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    internal sealed partial class BossField
    {
        // Render-scoped joint offsets. Always let the existing animation evaluate the next sample.
        readonly Dictionary<Transform, Quaternion> jointPose = new Dictionary<Transform, Quaternion>();
        readonly Dictionary<(Transform, string), Transform> jointCache = new Dictionary<(Transform, string), Transform>();
        void RestoreJoints()
        {
            foreach (var snapshot in jointPose)
                if (snapshot.Key)
                    snapshot.Key.localRotation = snapshot.Value;
            jointPose.Clear();
        }

        Transform Joint(Transform r, string id)
        {
            if (!r)
                return null;
            if (jointCache.TryGetValue((r, id), out var bone))
                return bone;
            foreach (var joint in r.GetComponentsInChildren<Transform>(true))
                jointCache[(r, joint.name)] = joint;
            jointCache.TryGetValue((r, id), out bone);
            jointCache[(r, id)] = bone;
            return bone;
        }

        void RotateJoint(Transform bone, Quaternion rot)
        {
            if (!bone)
                return;
            if (!jointPose.ContainsKey(bone))
                jointPose[bone] = bone.localRotation;
            bone.rotation = rot * bone.rotation;
        }

        void Tilt(Transform b, Vector3 ax, float tilt)
        {
            if (!b || ax.sqrMagnitude < .000001f || Abs(tilt) < .001f)
                return;
            RotateJoint(b, Quaternion.AngleAxis(tilt, ax.normalized));
        }

        void AimJoint(Transform pivot, Transform tip, Vector3 target, float amount, float maxDeg)
        {
            if (!pivot || !tip || amount < .001f)
                return;
            Vector3 rest = tip.position - pivot.position, aim = target - pivot.position;
            if (rest.sqrMagnitude < .0001f || aim.sqrMagnitude < .0001f)
                return;
            var arc = Quaternion.FromToRotation(rest, aim);
            var capped = Quaternion.RotateTowards(Quaternion.identity, arc, maxDeg);
            RotateJoint(pivot, Quaternion.Slerp(Quaternion.identity, capped, Clamp01(amount)));
        }

        void LiftWing(Transform palm, float angle)
        {
            if (!palm || !palm.parent || !palm.parent.parent)
                return;
            var b = palm.parent.parent;
            Tilt(b, Vector3.Cross(palm.position - b.position, Vector3.up), angle);
        }

        void PullItem(Transform actorRoot, float t)
        {
            if (!actorRoot || t < .07f || t >= 1.74f)
                return;
            var tip = Joint(actorRoot, "TreantLPalm");
            if (!tip)
                return;
            Vector3 up = Vector3.up;
            var axis = Vector3.ProjectOnPlane(bagPoint - actorRoot.position, up).normalized;
            var lean = Vector3.Cross(up, axis);
            var coil = Ease(.07f, .257f, t) * (1 - Ease(.257f, .474f, t));
            var send = Ease(.228f, .549f, t) * (1 - Ease(.716f, 1.088f, t));
            var pull = Ease(.681f, 1.06f, t) * (1 - Ease(1.082f, 1.511f, t));
            var check = Ease(1.087f, 1.329f, t) * (1 - Ease(1.343f, 1.698f, t));
            float pitch = -5.6f * coil + 8.67f * send - 9.3f * pull + 2.57f * check;
            Tilt(Joint(actorRoot, "TreantSpine2"), lean, pitch);
            Tilt(Joint(actorRoot, "TreantSpine3"), lean, .55f * pitch);
            Tilt(Joint(actorRoot, "TreantNeck"), lean, -pitch * .66f);
            var arm = Joint(actorRoot, "TreantLUpperarm");
            AimJoint(arm, tip, bagPoint, .93f * send, 42f);
            AimJoint(Joint(actorRoot, "TreantLForearm"), tip, bagPoint, send * .72f, 28);
            Tilt(arm, -lean, 16f * pull + 7.8f * coil);
            Tilt(Joint(actorRoot, "TreantRUpperarm"), lean, 11.45f * (pull - send));
        }

        void Inhale(float t)
        {
            if (t < 0 || t > 1.439f)
                return;
            var neckRoot = head;
            var baseNeck = beat.Pelvis;
            if (!baseNeck || !neckRoot)
                return;
            var flat = Vector3.ProjectOnPlane(heroAnchor - origin, Vector3.up).normalized;
            var rise = Vector3.Cross(flat, Vector3.up);
            float inhale = Ease(.054f, .348f, t) * (1 - Ease(.397f, .751f, t));
            float arch = Ease(.431f, .823f, t) * (1 - Ease(.916f, 1.293f, t));
            float settle = Ease(.924f, 1.113f, t) * (1 - Ease(1.158f, 1.368f, t));
            float recoil = Ease(.805f, .876f, t) * (1 - Ease(.879f, 1.046f, t));
            float stress = arch * .62f * Sin(34 * t);
            float pitch = -13.3f * inhale + 18.4f * arch + 3.87f * recoil + stress - 2.3f * settle;
            Tilt(Joint(baseNeck, "YoungDragonNeck1"), rise, pitch * .69f);
            Tilt(Joint(baseNeck, "YoungDragonNeck2"), rise, pitch * .31f);
            Tilt(Joint(baseNeck, "YoungDragonNeck3"), rise, pitch * .18f);
            Tilt(neckRoot, rise, -pitch * .64f);
            float lifting = Ease(.129f, .745f, t) * (1 - Ease(.898f, 1.36f, t));
            LiftWing(beat.WingPalm(false), 21.47f * lifting + 4.75f * recoil);
            LiftWing(beat.WingPalm(true), 18.11f * lifting + 3.84f * recoil);
            Tilt(Joint(baseNeck, "YoungDragonTail1"), Vector3.up, -4.5f * inhale + 6.21f * arch);
        }

        void ManaPulse(Vector3 core, float t)
        {
            if (t < .696f || t > 1.32f)
                return;
            float u = Ease(.716f, 1.288f, t);
            float bright = Ease(.71f, .853f, t) * (1 - Ease(.947f, 1.307f, t));
            var tr = lens.transform;
            Vector3 center = core - tr.forward * .11f;
            var pale = new Color(1.018f, 1.28f, 1.69f);
            var blue = new Color(.12f, .59f, 1.36f);
            for (int k = 0; k < 19; k++)
            {
                float r = Scatter(k * .97f + 14.7f);
                float a = k * 2.379f + u * .92f;
                float h = Clamp01((u - r * .13f) * 1.18f);
                var axis = tr.right * Cos(a) + tr.up * Sin(a);
                var tail = axis * .25f + Vector3.up * h * .29f;
                var dot = center + axis * (.071f + (.48f + r * .48f) * h) + tr.up * (.73f * h * h) + tr.forward * (.35f * h);
                float k0 = bright * Sin(h * 3.14f);
                if (k0 > .004f)
                {
                    Trace(q => dot - tail * (1 - q), .016f, 7, 0, blue, k0 * .84f, 5);
                    Glint(dot, .059f + .068f * r, 0, 5, h, pale, k0 * .85f);
                }
            }

            Glint(center, 1.31f + u * .31f, 0, 5, u, blue, .54f * bright);
        }

        Vector3 Offer(Vector3 source, bool hit, bool ward, float sub)
        {
            var ally = beat.Member;
            if (!ally || sub < 0)
                return source;
            var tr = ally.transform;
            var up = Vector3.up;
            var axis = Vector3.ProjectOnPlane(breast - source, up).normalized;
            var raise = Vector3.Cross(axis, up);
            float lean = Ease(.034f, .262f, sub) * (1 - Ease(.42f, hit ? .952f : 1.101f, sub));
            float finish = Ease(.33f, .605f, sub) * (1 - Ease(.633f, .977f, sub));
            if (hit)
            {
                var bend = Joint(tr, "TreantSpine2");
                var back = Joint(tr, "TreantSpine3");
                var neck = Joint(tr, "TreantNeck");
                float angle = Vector3.SignedAngle(Vector3.ProjectOnPlane(heroAnchor - source, up), axis, up);
                var yaw = Clamp(angle, -29, 29);
                Tilt(bend, up, yaw * lean * .56f);
                Tilt(back, up, yaw * lean * .44f);
                Tilt(neck, up, yaw * lean * .37f);
                Tilt(bend, raise, 6.2f * lean - 4.9f * finish);
                Tilt(neck, raise, 7.4f * lean);
                var palm = Joint(tr, "TreantRPalm");
                var l = Joint(tr, "TreantLPalm");
                var right = Joint(tr, "TreantRUpperarm");
                var left = Joint(tr, "TreantLUpperarm");
                AimJoint(right, palm, breast + up * 2.76f, lean, 53);
                AimJoint(left, l, breast + up * 2.71f, lean, ward ? 49 : 25);
                if (l && palm)
                {
                    var emitter = ward ? (palm.position + l.position) * .5f : palm.position;
                    source = Vector3.Lerp(source, emitter, lean * .87f) + up * .104f * lean;
                }
            }
            else if (ward)
            {
                var b = Joint(tr, "YoungDragonNeck1");
                var h = Joint(tr, "YoungDragonHead");
                if (b && h)
                {
                    Tilt(b, Vector3.Cross(h.position - b.position, up), 10.9f * lean - 3.1f * finish);
                    LiftWing(Joint(tr, "YoungDragonLWingPalm"), 13.7f * lean);
                    LiftWing(Joint(tr, "YoungDragonRWingPalm"), 15.7f * lean);
                    source = Vector3.Lerp(source, h.position, lean * .59f);
                }
            }

            return source;
        }
    }
}
