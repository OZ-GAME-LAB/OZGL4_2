using UnityEngine;

namespace OZGL4.Monsters
{
    // 시안에서 사용한 자세와 발 접지 보정을 종족별로 한 번만 저장한다.
    [PreferBinarySerialization]
    public sealed class MonsterEntrance : ScriptableObject
    {
        public enum Style { Tide, Seal, Gale }

        [System.Serializable]
        public struct Sample
        {
            public Vector3 offset;
            public float power, reveal;
        }

        public Style style;
        public float fps, modelScale;
        public int stagger, blendFrames;
        public Shader particles, dissolve;
        public Sample[] samples;
        public string[] paths;
        public Vector3[] positions;
        public Quaternion[] rotations;

        internal Transform[] Bind(Transform model)
        {
            if (!particles || (style == Style.Seal && !dissolve) || fps <= 0 || modelScale <= 0 ||
                samples == null || samples.Length < 2 || paths == null || paths.Length == 0 ||
                positions?.Length != samples.Length * paths.Length || rotations?.Length != positions.Length)
                return null;
            var joints = new Transform[paths.Length];
            for (int i = 0; i < paths.Length; i++)
            {
                joints[i] = model.Find(paths[i]);
                if (!joints[i]) return null;
            }
            return joints;
        }

        // 골반은 방향 노드 기준, 자식은 부모 관절 기준으로 기록한다.
        internal void SamplePose(Transform[] joints, Transform face, Vector3 origin, float scale,
            float frame, float weight, out float power, out float reveal)
        {
            int a = (int)frame;
            int b = Mathf.Min(a + 1, samples.Length - 1);
            float t = frame - a;
            var from = samples[a];
            var to = samples[b];
            power = Mathf.Lerp(from.power, to.power, t);
            reveal = Mathf.Lerp(from.reveal, to.reveal, t);
            var offset = Vector3.Lerp(from.offset, to.offset, t);
            face.position = Vector3.Lerp(face.position, origin + face.rotation * (offset * scale), weight);
            for (int i = 0; i < joints.Length; i++)
            {
                int x = a * joints.Length + i, y = b * joints.Length + i;
                var p = Vector3.Lerp(positions[x], positions[y], t);
                var q = Quaternion.Lerp(rotations[x], rotations[y], t);
                var bone = joints[i];
                if (i == 0)
                {
                    p = bone.parent.InverseTransformPoint(face.position + face.rotation * (p * scale));
                    q = Quaternion.Inverse(bone.parent.rotation) * face.rotation * q;
                }
                if (weight < 1)
                {
                    p = Vector3.Lerp(bone.localPosition, p, weight);
                    q = Quaternion.Lerp(bone.localRotation, q, weight);
                }
                bone.SetLocalPositionAndRotation(p, q);
            }
        }
    }
}

