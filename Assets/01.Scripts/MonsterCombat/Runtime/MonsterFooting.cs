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
        static void Bend(Transform tip, Vector3 target, Quaternion rotation)
        {
            var knee = tip.parent;
            var hip = knee.parent;
            var upper = knee.position - hip.position;
            var lower = tip.position - knee.position;
            var axis = target - hip.position;
            var bend = Vector3.ProjectOnPlane(upper, axis);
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
