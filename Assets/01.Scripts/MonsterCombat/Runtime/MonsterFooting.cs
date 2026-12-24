using UnityEngine;

namespace OZGL4.Monsters
{
    // 외형마다 바닥에 닿는 몸체와 발 관절을 지정한다. 꼬리, 날개, 장비는 높이 계산에서 제외한다.
    [DisallowMultipleComponent]
    public sealed class MonsterFooting : MonoBehaviour
    {
        [SerializeField] SkinnedMeshRenderer body;
        [SerializeField] Transform[] joints;
        [Tooltip("현재 모델 배율에서 측정한 발바닥과 베이크된 메시 밑면의 차이 (모델 로컬 단위)")]
        [SerializeField] float soleOffset;
        [SerializeField, Min(0)] float releaseDistance = .12f;
        [Tooltip("피격 시작 시 지지하는 발로 인정할 최대 회전각 (0이면 사용하지 않음)")]
        [SerializeField, Min(0)] float supportAngle;
        Pose[] rest;

        internal SkinnedMeshRenderer Body => body;
        internal float SoleOffset => soleOffset * transform.lossyScale.y;

        // 이동 중에는 피벗이 아닌 월드 좌표에 디딘 발을 고정한다.
        internal sealed class ActionIK
        {
            struct Leg
            {
                public Transform tip;
                public float length, restHeight, lift, weight;
                public Vector3 anchor, correction;
                public bool planted;
            }

            readonly Leg[] legs;
            static readonly Unity.Profiling.ProfilerMarker marker = new("MonsterFooting.ActionIK");

            internal static ActionIK Bind(Animator rig)
            {
                if (!rig) return null;
                if (rig.TryGetComponent<MonsterFooting>(out var feet) && feet.joints is { Length: > 0 })
                    return new ActionIK(feet.joints);

                // 별도 접지 컴포넌트가 없는 두 발 리그는 바인딩할 때 한 번만 찾는다.
                Transform left = null, right = null;
                if (rig.isHuman)
                {
                    left = rig.GetBoneTransform(HumanBodyBones.LeftFoot);
                    right = rig.GetBoneTransform(HumanBodyBones.RightFoot);
                }
                else
                {
                    foreach (var bone in rig.GetComponentsInChildren<Transform>(true))
                    {
                        if (bone.name == "LeftFoot") left = bone;
                        if (bone.name == "RightFoot") right = bone;
                    }
                }
                return left && right ? new ActionIK(new[] { left, right }) : null;
            }

            ActionIK(Transform[] tips)
            {
                legs = new Leg[tips.Length];
                for (int i = 0; i < tips.Length; i++)
                {
                    var tip = tips[i];
                    if (!tip || !tip.parent || !tip.parent.parent) continue;
                    var knee = tip.parent;
                    float length = Vector3.Distance(tip.position, knee.position)
                                 + Vector3.Distance(knee.position, knee.parent.position);
                    if (length < .0001f) continue;
                    legs[i] = new Leg { tip = tip, length = length, restHeight = tip.position.y };
                }
            }

            internal void Reset()
            {
                for (int i = 0; i < legs.Length; i++)
                {
                    legs[i].planted = false;
                    legs[i].weight = 0;
                    legs[i].correction = Vector3.zero;
                }
            }

            internal void Apply(float dt, Vector3 offset)
            {
                using var timing = marker.Auto();
                // 연출에서 몸을 띄우는 동안에는 이륙 직전의 발 위치로 끌어당기지 않는다.
                if (offset.y > .001f)
                {
                    Reset();
                    return;
                }
                // 좌우 발목의 기준 높이가 다르므로 대기 자세에 대한 상대 높이로 디딤을 판정한다.
                float lowest = float.PositiveInfinity;
                for (int i = 0; i < legs.Length; i++)
                {
                    ref var leg = ref legs[i];
                    if (!leg.tip) continue;
                    leg.lift = leg.tip.position.y - leg.restHeight;
                    lowest = Mathf.Min(lowest, leg.lift);
                }
                for (int i = 0; i < legs.Length; i++)
                    if (legs[i].tip) Solve(ref legs[i], dt, offset, lowest);
            }

            static void Solve(ref Leg leg, float dt, Vector3 offset, float lowest)
            {
                var p = leg.tip.position + offset;
                p.y = 0;
                float lift = (leg.lift - lowest) / leg.length;
                float drift = Vector3.Distance(p, leg.anchor) / leg.length;
                // 접촉과 해제 높이를 분리해 발끝이 경계에서 흔들리지 않게 한다.
                if (lift > .108f || drift > .35f) leg.planted = false;
                if (!leg.planted && lift < .042f)
                {
                    leg.planted = true;
                    leg.anchor = p;
                    drift = 0;
                }
                float hold = leg.planted
                    ? Mathf.SmoothStep(1, 0, Mathf.InverseLerp(.055f, .11f, lift))
                    * Mathf.SmoothStep(1, 0, Mathf.InverseLerp(.16f, .35f, drift)) : 0;
                leg.weight = Mathf.MoveTowards(leg.weight, hold, 11.4f * dt);
                var shift = (leg.anchor - p) * (.96f * Mathf.Min(hold, leg.weight));
                leg.correction = Vector3.MoveTowards(leg.correction, shift, leg.length * 1.74f * dt);
                if (leg.correction.sqrMagnitude > 1e-9f)
                    Bend(leg.tip, leg.tip.position + leg.correction, leg.tip.rotation);
            }
        }

        internal void Plant(Transform pivot, float idleWeight)
        {
            // 대기 자세를 피벗 기준으로 기억해 슬롯 이동과 방향 전환을 따라간다.
            if (idleWeight <= 0 || releaseDistance <= 0 || joints == null) return;
            bool first = rest == null;
            if (first) rest = new Pose[joints.Length];
            for (int i = 0; i < joints.Length; i++)
            {
                var tip = joints[i];
                if (!tip) continue;
                if (first)
                {
                    rest[i] = new Pose(pivot.InverseTransformPoint(tip.position),
                        Quaternion.Inverse(pivot.rotation) * tip.rotation);
                    continue;
                }

                var goal = pivot.TransformPoint(rest[i].position);
                float drift = Vector3.Distance(tip.position, goal) / (releaseDistance * transform.lossyScale.y);
                float weight = idleWeight * Mathf.SmoothStep(1f, 0f, drift);
                if (weight <= 0) continue;
                Bend(tip, Vector3.Lerp(tip.position, goal, weight),
                    Quaternion.Slerp(tip.rotation, pivot.rotation * rest[i].rotation, weight));
            }
        }

        // 피격 전환 중에도 수평으로 남은 발은 원래 접지 높이를 유지한다.
        // 발이 기울거나 들리면 몸체 밑면을 사용해 원본의 반동을 살린다.
        internal float SupportHeight(Transform pivot, float bottom)
        {
            if (supportAngle <= 0 || rest == null) return bottom;
            float closest = float.PositiveInfinity;
            float confidence = 0;
            for (int i = 0; i < joints.Length; i++)
            {
                var tip = joints[i];
                if (!tip) continue;
                float y = tip.position.y - pivot.TransformVector(rest[i].position).y;
                if (y >= closest) continue;
                closest = y;
                float tilt = Quaternion.Angle(tip.rotation, pivot.rotation * rest[i].rotation);
                confidence = Mathf.SmoothStep(1, 0, Mathf.InverseLerp(supportAngle, supportAngle * 1.5f, tilt));
            }
            return confidence > 0 ? Mathf.Lerp(bottom, closest, confidence) : bottom;
        }


        // 원래 무릎 방향과 두 뼈 길이를 보존하면서 발목을 목표에 맞춘다.
        internal static void Bend(Transform tip, Vector3 target, Quaternion rotation, Vector3? pole = null)
        {
            var knee = tip.parent;
            var hip = knee.parent;
            var upper = knee.position - hip.position;
            var lower = tip.position - knee.position;
            var axis = target - hip.position;
            var bend = Vector3.ProjectOnPlane(pole ?? upper, axis);
            if (bend.sqrMagnitude < 1e-8f || axis.sqrMagnitude < 1e-8f) return;
            float a = upper.magnitude, b = lower.magnitude;
            float distance = Mathf.Clamp(axis.magnitude, Mathf.Abs(a - b) + .00001f, a + b);
            float along = (a*a - b*b + distance*distance) / (2 * distance);
            float height = Mathf.Sqrt(Mathf.Max(0, a*a - along*along));
            var direction = axis.normalized * along + bend.normalized * height;
            hip.rotation = Quaternion.FromToRotation(upper, direction) * hip.rotation;
            knee.rotation = Quaternion.FromToRotation(tip.position - knee.position, target - knee.position) * knee.rotation;
            tip.rotation = rotation;
        }
    }
}
