using UnityEngine;
using System.Linq;
using Rig = OZGL4.Monsters.AllyTurnMotion.Rig;

namespace OZGL4.Monsters
{
    internal sealed class AllyTurn
    {
        readonly Vector3[] samples;
        readonly Transform[] feet;
        readonly Transform head, neck;
        readonly Transform[] dragon;
        readonly Rig species;
        readonly Vector3[] anchors;
        readonly Quaternion[] restRot;
        readonly float yaw;
        readonly Quaternion start;
        readonly MonsterAppearance view;
        internal static AllyTurn Prepare(Transform owner, MonsterUnit source, MonsterAppearance view, MonsterUnit recipient, MonsterActionKey key, Transform[] dragon = null)
        {
            if (key != MonsterActionKey.Heal && key != MonsterActionKey.AllyDamageUp)
                return null;
            if (!view.TryGetComponent<MonsterSpeedProfile>(out var profile) || !profile.supportTurn)
                return null;
            var motion = profile.supportTurn;
            if (motion.samples == null || motion.samples.Length < 2 || (motion.rig == Rig.Dragon) != (dragon != null))
                return null;
            Vector3 home = view.Facing.forward;
            home.y = 0;
            home.Normalize();
            var center = Vector3.zero;
            if (key == MonsterActionKey.Heal)
            {
                if (!recipient || recipient == source || recipient.IsDead)
                    return null;
                center = Vector3.ProjectOnPlane(recipient.transform.position - source.transform.position, Vector3.up);
            }
            else
            {
                var demo = owner ? owner.GetComponent<BattleDemo>() : null;
                if (!demo || demo.Battle == null)
                    return null;
                bool left = false, right = false;
                foreach (var enemy in demo.Battle.Enemies)
                {
                    var other = demo.Stage.GetUnit(enemy.Slot);
                    if (!other || other == source || other.IsDead || demo.EncounterPreview?.ItemTarget?.HasAllyPower(enemy.Slot) != true)
                        continue;
                    var delta = Vector3.ProjectOnPlane(other.transform.position - source.transform.position, Vector3.up).normalized;
                    float side = Vector3.Dot(view.Facing.right, delta);
                    left |= side < -.01f;
                    right |= side > .01f;
                    center += delta;
                }

                if (left && right)
                    return null;
            }

            if (center.sqrMagnitude < .00001f)
                return null;
            return new AllyTurn(motion, view, Vector3.SignedAngle(home, center, Vector3.up), dragon);
        }

        AllyTurn(AllyTurnMotion motion, MonsterAppearance v, float y, Transform[] rig)
        {
            view = v;
            start = v.Facing.rotation;
            yaw = y;
            dragon = rig;
            species = motion.rig;
            samples = motion.samples;
            var bones = v.Model.GetComponentsInChildren<Transform>(true);
            Transform Bone(string n) => bones.First(x => x.name == n);
            feet = species == Rig.Dragon ? new[]
            {
                rig[18],
                rig[33],
                rig[48],
                rig[77]
            }

            : species == Rig.Knight ? new[]
            {
                Bone("L_ankle"),
                Bone("R_ankle")
            }

            : new[]
            {
                Bone("LeftFoot"),
                Bone("RightFoot")
            };
            anchors = feet.Select(x => x.position - view.transform.position).ToArray();
            restRot = feet.Select(x => x.rotation).ToArray();
            head = species == Rig.Dragon ? rig[70] : Bone(species == Rig.Knight ? "head" : "Head");
            neck = species == Rig.Dragon ? rig[66] : Bone(species == Rig.Knight ? "neck" : "Neck");
        }

        static Quaternion Rotate(float a) => Quaternion.AngleAxis(a, Vector3.up);
        float phase, airLock;
        internal bool Airborne;
        internal void Flight()
        {
            var delta = Vector3.ProjectOnPlane(dragon[44].position - dragon[15].position, Vector3.up);
            var want = Rotate(curve.x * yaw) * (start * Vector3.forward);
            dragon[0].RotateAround(view.transform.position, Vector3.up, Vector3.SignedAngle(delta, want, Vector3.up));
        }

        Vector3 curve;
        static float Smooth(float x) => Mathf.SmoothStep(0, 1, x);
        internal Quaternion Aim(float f, float release, float contact, float end, Quaternion baseline)
        {
            airLock = Smooth((f - 56) / 20) * (1 - Smooth((f - 100) / 13));
            float leave = Mathf.Min(release * .92f, species == Rig.Dragon ? 68 : 48);
            float back = Mathf.Min(end - 24, Mathf.Max(contact + 4, end - (species == Rig.Dragon ? 68 : 44)));
            if (species == Rig.Knight && end < 106)
                back = contact - 1;
            if (Airborne)
                back = 120;
            else if (species == Rig.Dragon)
                back = Mathf.Min(end - 46, contact + 46);
            phase = Mathf.Clamp01(Mathf.Min(f / leave, 1 - (f - back) / Mathf.Max(1, Mathf.Min(end - back, species == Rig.Dragon ? 65 : 44))));
            float n = (samples.Length - 1) * phase;
            curve = Vector3.Lerp(samples[(int)n], samples[Mathf.Min((int)n + 1, samples.Length - 1)], n % 1);
            if (species == Rig.Knight && f >= back && end < 106)
            {
                float ease = Smooth(phase);
                curve.x = Mathf.Lerp(curve.x, ease, .88f);
                curve.y = Mathf.Lerp(curve.y, ease, .63f);
            }

            return Rotate(yaw * curve.x) * baseline;
        }

        internal void Pose()
        {
            if (phase < .0001f && species != Rig.Knight)
                return;
            float headLead = Mathf.Clamp(yaw * (curve.y - curve.x), -26, 26);
            if (species == Rig.Dragon)
            {
                Vector3 axis = Vector3.ProjectOnPlane(head.position - neck.position, Vector3.up);
                float error = Vector3.SignedAngle(axis, Rotate(yaw * curve.x) * (start * Vector3.forward), Vector3.up);
                float correction = Mathf.Clamp(headLead + Mathf.Clamp(error, -47, 47) * curve.x * (Airborne ? airLock : 1), -50, 50);
                neck.rotation = Rotate(correction * .62f) * neck.rotation;
                dragon[67].rotation = Rotate(correction * .25f) * dragon[67].rotation;
                dragon[68].rotation = Rotate(correction * .13f) * dragon[68].rotation;
            }
            else
            {
                neck.rotation = Rotate(headLead * .54f) * neck.rotation;
                head.rotation = Rotate(headLead * .46f) * head.rotation;
            }

            if ((phase >= .9999f && species != Rig.Knight) || Airborne)
                return;
            float strength = Mathf.Clamp01(Mathf.Abs(yaw) / 70);
            float load = curve.z * strength;
            Vector3 pivot = view.Facing.position;
            var pelvis = species == Rig.Dragon ? dragon[15] : view.Facing;
            pelvis.position -= Vector3.up * load;
            for (int i = 0; i < feet.Length; i++)
            {
                var foot = feet[i];
                bool lead = (i == 0 || i == 3) == (yaw < 0);
                float f = curve.x;
                float a = lead ? 0 : .5f;
                float v = Mathf.Clamp01((f - a) * 2);
                float fraction = Smooth(v);
                if (species == Rig.Dragon)
                {
                    float segment = lead ? 0 : .25f;
                    float u = Mathf.Clamp01((f - segment) * 4);
                    float w = Mathf.Clamp01((f - segment - .5f) * 4);
                    fraction = (Smooth(u) + Smooth(w)) * .5f;
                    v = u + w;
                }

                var yawChange = Rotate((fraction - f) * yaw);
                Vector3 shift = yawChange * (foot.position - pivot) - (foot.position - pivot);
                float lift = Mathf.Pow(Mathf.Sin(Mathf.PI * v), 2) * (species == Rig.Dragon ? .083f : .062f) * strength;
                var goal = foot.position + Vector3.up * (lift + load) + Vector3.ClampMagnitude(shift, species == Rig.Dragon ? .17f : .124f);
                if (species == Rig.Knight)
                {
                    var q = Rotate(fraction * yaw);
                    goal = view.transform.position + q * anchors[i] + Vector3.up * lift;
                    MonsterFooting.Bend(foot, goal, q * restRot[i]);
                }
                else
                    MonsterFooting.Bend(foot, goal, yawChange * foot.rotation);
            }
        }
    }
}
