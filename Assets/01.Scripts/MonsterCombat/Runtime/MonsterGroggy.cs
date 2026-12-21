using UnityEngine;

namespace OZGL4.Monsters
{
    // 시안의 로컬 관절 자세를 저장해 Humanoid 리타게팅에도 손과 무릎의 접점을 유지한다.
    [PreferBinarySerialization]
    public sealed class MonsterGroggy : ScriptableObject
    {
        public float fps;
        public int hold, recover;
        public string[] paths;
        public Vector3[] hips;
        public Quaternion[] rotations;

        internal Transform[] Bind(Transform model)
        {
            if (fps <= 0 || hold <= 0 || recover <= hold || hips == null || recover >= hips.Length ||
                paths == null || paths.Length == 0 || rotations?.Length != paths.Length * hips.Length) return null;
            var joints = new Transform[paths.Length];
            for (int i = 0; i < paths.Length; i++)
            {
                joints[i] = model.Find(paths[i]);
                if (!joints[i])
                {
                    Debug.LogError($"Missing groggy joint {paths[i]}", model);
                    return null;
                }
            }
            return joints;
        }

        internal float Last => hips.Length - 1;

        internal void Apply(Transform[] joints, float frame, float weight)
        {
            int a = (int)frame, b = Mathf.Min(a + 1, hips.Length - 1);
            float t = frame - a;
            var hip = joints[0];
            hip.localPosition = Vector3.Lerp(hip.localPosition, Vector3.Lerp(hips[a], hips[b], t), weight);
            for (int i = 0; i < joints.Length; i++)
            {
                var q = Quaternion.Lerp(rotations[a * joints.Length + i], rotations[b * joints.Length + i], t);
                joints[i].localRotation = weight >= 1 ? q : Quaternion.Lerp(joints[i].localRotation, q, weight);
            }
        }
    }
}
