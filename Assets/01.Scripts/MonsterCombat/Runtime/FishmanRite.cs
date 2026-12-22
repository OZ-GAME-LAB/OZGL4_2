using UnityEngine;

namespace OZGL4.Monsters
{
    // 원본 시전 클립과 같은 프레임의 상체 자세. 하체, 회전 방향, 판정은 기존 연출에서 처리한다.
    [PreferBinarySerialization]
    public sealed class FishmanRite : ScriptableObject
    {
        public MonsterPerformance source;
        public Quaternion[] localPose;
        public Material[] trails;
        public Material glow;
        public Color tint;

        internal void Apply(Transform[] joints, float frame)
        {
            int left = (int)frame;
            int right = Mathf.Min(left + 1, source.Last);
            float t = frame - left;
            for (int i = 0; i < joints.Length; i++)
                joints[i].localRotation = Quaternion.Slerp(localPose[left * joints.Length + i],
                    localPose[right * joints.Length + i], t);
        }
    }
}
