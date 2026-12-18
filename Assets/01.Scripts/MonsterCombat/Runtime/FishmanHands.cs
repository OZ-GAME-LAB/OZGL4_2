using UnityEngine;

namespace OZGL4.Monsters
{
    // Fishman Generic 리그에만 적용하는 양손 시전 오버레이.
    internal sealed class FishmanHands
    {
        readonly Transform spine, chest, head, left, right, leftFinger, rightFinger;
        readonly float scale;

        public static FishmanHands Bind(Animator model)
        {
            if (!model) return null;
            var rig = new FishmanHands(model);
            if (!rig.spine || !rig.chest || !rig.head || !rig.leftFinger || !rig.rightFinger ||
                !rig.left || !rig.right || !rig.left.parent.parent || !rig.right.parent.parent) return null;
            foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>())
                if (skin.name is "Spear" or "Shield" or "Ropes") skin.enabled = false;
            return rig;
        }

        FishmanHands(Animator model)
        {
            var bones = model.GetComponentsInChildren<Transform>();
            Transform Find(string name) => System.Array.Find(bones, t => t.name == name);
            spine = Find("Spine");
            chest = Find("Spine1");
            head = Find("Head");
            left = Find("LeftHand");
            right = Find("RightHand");
            leftFinger = Find("f_Left_B1");
            rightFinger = Find("f_Right_B1");
            scale = model.transform.lossyScale.y / .88f;
        }

        internal Vector3 Palm(int index) => index == 0 ? left.position : right.position;

        public Vector3 Pose(MonsterActionKey action, Vector3 forward, float frame)
        {
            var side = Vector3.Cross(Vector3.up, forward);
            bool support = action != MonsterActionKey.Attack;
            float release = ChaSpellView.Release;
            float w = support ? Ease(12, release - 23, frame) : Ease(7, release - 42, frame);
            w *= 1 - Ease(release + (support ? 12 : 8), release + 76, frame);
            float push = Ease(release - (support ? 19 : 15), release + 1, frame);
            float recoil = Ease(release, release + 10, frame) * (1 - Ease(release + 10, release + 32, frame));
            float gather = Ease(46, 77, frame);
            float open = Ease(release - 5, release + 11, frame);
            float lean = (support ? Mathf.Lerp(-10, 13, push) : -4 - 7*gather + 21*push - 7*recoil) * w;
            if (!support)
                spine.rotation = Quaternion.AngleAxis(6 * Mathf.Sin(w * Mathf.PI) * Mathf.Cos(frame * .019f), Vector3.up) * spine.rotation;
            chest.rotation = Quaternion.AngleAxis(lean, side) * chest.rotation;
            head.rotation = Quaternion.AngleAxis(-lean * .67f, side) * head.rotation;
            var shoulders = (left.parent.parent.position + right.parent.parent.position) * .5f;

            void Place(Transform hand, Transform finger, float sign)
            {
                var outward = side * sign;
                var offset = support
                    ? forward * .29f + outward * Mathf.Lerp(.1f, .36f, push) +
                      Vector3.up * Mathf.Lerp(-.1f, action == MonsterActionKey.Heal ? .16f : .31f, push)
                    : forward * Mathf.Lerp(.29f - .065f*gather, .46f - .085f*recoil, push) +
                      outward * (.225f - .102f*gather + .115f*open) +
                      Vector3.up * (-.18f + .054f*gather + .056f*push - .078f*recoil + .034f*sign*(1-open));
                var rotation = hand.rotation;
                var from = finger.position - hand.position;
                var to = forward + Vector3.up * Mathf.Lerp(.4f, .13f, push) - outward * Mathf.Lerp(.78f, .18f, push);
                Reach(hand, shoulders + offset * scale, outward * .7f - Vector3.up - forward * .23f, w);
                hand.rotation = Quaternion.Slerp(rotation, Quaternion.FromToRotation(from, to) * rotation, w);
            }
            Place(left, leftFinger, -1);
            Place(right, rightFinger, 1);
            var origin = support ? forward * .265f + Vector3.up * .14f
                : forward * Mathf.Lerp(.135f, .19f, push) + Vector3.up * .042f;
            return (left.position + right.position) * .5f + origin * scale;
        }

        static float Ease(float start, float end, float frame) =>
            Mathf.SmoothStep(0, 1, Mathf.InverseLerp(start, end, frame));

        // 팔 길이를 유지하면서 팔꿈치는 몸 바깥쪽으로 굽힌다.
        static void Reach(Transform hand, Vector3 goal, Vector3 pole, float weight)
        {
            var elbow = hand.parent;
            var shoulder = elbow.parent;
            float a = Vector3.Distance(shoulder.position, elbow.position);
            float b = Vector3.Distance(hand.position, elbow.position);
            if (Mathf.Min(a,b) < .005f) return;
            var axis = (goal - shoulder.position).normalized;
            float distance = Mathf.Clamp(Vector3.Distance(shoulder.position, goal), Mathf.Abs(a-b)+.001f, a+b-.003f);
            float h = (a*a + distance*distance - b*b) / (2*distance);
            var bend = Vector3.ProjectOnPlane(pole, axis).normalized;
            var mid = shoulder.position + axis*h + bend*Mathf.Sqrt(Mathf.Max(0, a*a-h*h));
            var top = shoulder.localRotation;
            var bottom = elbow.localRotation;
            shoulder.rotation = Quaternion.FromToRotation(elbow.position - shoulder.position, mid - shoulder.position) * shoulder.rotation;
            elbow.rotation = Quaternion.FromToRotation(hand.position - elbow.position, shoulder.position + axis*distance - elbow.position) * elbow.rotation;
            shoulder.localRotation = Quaternion.Slerp(top, shoulder.localRotation, weight);
            elbow.localRotation = Quaternion.Slerp(bottom, elbow.localRotation, weight);
        }
    }
}
