using System;
using UnityEngine;

namespace OZGL4.Monsters
{
    // 에디터에서 체형별로 기록한 발바닥 표본. 원본 FBX의 Read/Write 설정을 바꾸지 않는다.
    [PreferBinarySerialization]
    public sealed class TreantSoles : ScriptableObject
    {
        [System.Serializable]
        public struct Point
        {
            public Vector3 position;
            public Vector4 weights;
            public int a, b, c, d;
        }

        // 팔과 뿌리의 실제 표면에서 잘라 낸 파편. 각 마디에서 자라는 위치도 함께 보관한다.
        [Serializable]
        public struct Scale
        {
            public int joint;
            public bool left;
            public Vector3 seed, half, full, normal;
        }
        public Scale[] scales;
        public Mesh splinters;
        public Quaternion[] treePose;
        public Mesh rootSpur;
        public Point[] points, roll;
        public Matrix4x4[] rollBind;
        public int[] joints;
        public Matrix4x4[] bind;

        [Serializable]
        public struct Tip
        {
            public Point skin;
            public Vector3 half, full;
            public bool left;
        }
        public Tip[] rim;
        public int[] rimJoints;
        public Matrix4x4[] rimBind;
    }

    public sealed partial class TreantGrowth
    {
        Transform[] bones;
        Vector4[] height;

        // 대기의 마지막 자세에서 손날 끝이 바닥에 닿으면 그 길이만 제한한다.
        // 발을 들어 올리거나 원래 손목 궤적을 바꾸지 않는다. 공격할 때는 원래 길이를 쓴다.
        void RestEdge()
        {
            if (role != TreantRole.Edge || !bark || !bark.enabled || shown <= .5f ||
                !soles || soles.rim is not { Length: > 0 }) return;
            float limit = shown;
            if (move == null && !model.IsGroggy && !model.Reacting && !stage.PlayingEntrances &&
                bones != null && height != null)
            {
                float floor = stage.GroundAt(rightPalm.position) + .029f;
                ReadRim();
                foreach (ref readonly var tip in soles.rim.AsSpan())
                {
                    ref readonly var p = ref tip.skin;
                    var row = height[p.a] * p.weights.x + height[p.b] * p.weights.y
                            + height[p.c] * p.weights.z + height[p.d] * p.weights.w;
                    var outer = p.position + tip.full;
                    float low = row.x * outer.x + row.y * outer.y + row.z * outer.z + row.w;
                    if (low >= floor) continue;
                    var extra = tip.half - tip.full;
                    float lift = row.x * extra.x + row.y * extra.y + row.z * extra.z;
                    if (lift <= .001f) continue;
                    limit = Mathf.Min(limit, 1 - .5f * Mathf.Clamp01((floor - low) / lift));
                }
            }
            bark.SetBlendShapeWeight(0, limit * 100);
        }

        // 굴러갈 때는 양손과 땅 사이의 거리도 함께 잰다.
        void ReadRim()
        {
            for (int i = 0; i < soles.rimJoints.Length; i++)
            {
                int n = soles.rimJoints[i];
                height[n] = (bones[n].localToWorldMatrix * soles.rimBind[i]).GetRow(1);
            }
        }

        float TipHeight(bool left)
        {
            if (!soles || soles.rim is not { Length: > 0 } || bones == null || height == null) return float.PositiveInfinity;
            ReadRim();
            float low = float.PositiveInfinity;
            // 가시 덩굴목은 손을 벌리고 기다리는 중간 모양이 67% 지점에 있다.
            float halfway = role == TreantRole.Hook ? .67f : .5f;
            foreach (ref readonly var tip in soles.rim.AsSpan())
            {
                if (left != tip.left) continue;
                ref readonly var p = ref tip.skin;
                var at = p.position + (shown < halfway ? tip.half * (shown / halfway) :
                    Vector3.Lerp(tip.half, tip.full, (shown - halfway) / (1 - halfway)));
                var row = height[p.a] * p.weights.x + height[p.b] * p.weights.y
                        + height[p.c] * p.weights.z + height[p.d] * p.weights.w;
                low = Mathf.Min(low, row.x * at.x + row.y * at.y + row.z * at.z + row.w);
            }
            return low;
        }

        // 굴림은 발바닥 외에도 등과 두 팔이 바닥에 닿는다. 방어 모션의 외곽 표본만 검사한다.
        float WheelBottom()
        {
            if (soles.roll is not { Length: > 0 } || bones == null) return float.PositiveInfinity;
            for (int i = 0; i < bones.Length; i++)
                height[i] = (bones[i].localToWorldMatrix * soles.rollBind[i]).GetRow(1);
            float floor = float.PositiveInfinity;
            foreach (ref readonly var p in soles.roll.AsSpan())
            {
                var row = height[p.a] * p.weights.x + height[p.b] * p.weights.y
                        + height[p.c] * p.weights.z + height[p.d] * p.weights.w;
                floor = Mathf.Min(floor, row.x * p.position.x + row.y * p.position.y + row.z * p.position.z + row.w);
            }
            if (TrySole(out float foot)) floor = Mathf.Min(floor, foot);
            if (shown > .04f)
                floor = Mathf.Min(floor, Mathf.Min(TipHeight(true), TipHeight(false)));
            return floor;
        }

        // 지지하는 발 외에 다른 쪽 발바닥의 높이도 같은 표본에서 읽는다.
        bool[] leftJoint;
        float leftLift, rightLift;

        internal bool TrySole(out float floor)
        {
            floor = float.PositiveInfinity;
            if (!soles || !body || !body.enabled || soles.points is not { Length: > 0 }) return false;
            bones ??= body.bones;
            height ??= new Vector4[bones.Length];
            if (leftJoint == null)
            {
                leftJoint = new bool[bones.Length];
                foreach (int id in soles.joints)
                {
                    Transform joint = bones[id];
                    leftJoint[id] = joint && (joint == leftFoot || joint.parent == leftFoot || joint == leftFoot.parent);
                }
            }
            float lowL = float.PositiveInfinity, lowR = float.PositiveInfinity;
            for (int i = 0; i < soles.joints.Length; i++)
            {
                int n = soles.joints[i];
                height[n] = (bones[n].localToWorldMatrix * soles.bind[i]).GetRow(1);
            }
            foreach (ref readonly var p in soles.points.AsSpan())
            {
                var row = height[p.a] * p.weights.x + height[p.b] * p.weights.y
                        + height[p.c] * p.weights.z + height[p.d] * p.weights.w;
                float y = row.x * p.position.x + row.y * p.position.y + row.z * p.position.z + row.w;
                if (leftJoint[p.a]) lowL = Mathf.Min(lowL, y);
                else lowR = Mathf.Min(lowR, y);
            }
            floor = Mathf.Min(lowL, lowR);
            leftLift = lowL - floor;
            rightLift = lowR - floor;
            return float.IsFinite(floor);
        }
    }
}
