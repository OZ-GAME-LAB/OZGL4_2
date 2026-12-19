using UnityEngine;

namespace OZGL4.Monsters
{
    // C2 촬영과 같은 시각에 평가한 Blender 접지, 무기, 디졸브 곡선.
    [PreferBinarySerialization]
    public sealed class KnightVeilMotion : ScriptableObject
    {
        [System.Serializable]
        public struct Sample
        {
            public Vector3 offset;
            public float travel, fade, haze, light, wave;
        }

        public int contact, returning;
        public float distance, modelScale;
        public Vector3 arrival, departure, strikePoint;
        public string[] paths;
        public Sample[] samples;
        public Vector3[] positions;
        public Quaternion[] rotations;
        public Shader dissolve, thread;
        public GameObject smokeIn, smokeOut;
        public int Last => samples.Length - 1;

        internal Transform[] Bind(Transform model)
        {
            if (!dissolve || !thread || !smokeIn || !smokeOut || paths == null || paths.Length == 0 ||
                modelScale <= 0 || samples == null || contact <= 0 || returning <= contact || returning >= Last ||
                positions?.Length != paths.Length * samples.Length || rotations?.Length != positions.Length)
                return null;
            var bones = new Transform[paths.Length];
            for (int i = 0; i < bones.Length; i++)
            {
                bones[i] = model.Find(paths[i]);
                if (!bones[i]) return null;
            }
            return bones;
        }

        internal Sample Evaluate(float at, Transform[] joints, Transform facing, float size, float weight)
        {
            int a = (int)at, b = Mathf.Min(Last, a + 1);
            float t = at - a;
            int count = paths.Length;
            for (int i = 0; i < count; i++)
            {
                var bone = joints[i];
                int x = a * count + i, y = b * count + i;
                var p = Vector3.Lerp(positions[x], positions[y], t);
                var q = Quaternion.Lerp(rotations[x], rotations[y], t);
                // 골반은 장비와 모델의 루트 이동을 이미 포함한 방향 노드 기준 좌표다.
                if (i == 0)
                {
                    p = bone.parent.InverseTransformPoint(facing.position + facing.rotation * (p * size));
                    q = Quaternion.Inverse(bone.parent.rotation) * facing.rotation * q;
                }
                if (weight < 1)
                {
                    p = Vector3.Lerp(bone.localPosition, p, weight);
                    q = Quaternion.Lerp(bone.localRotation, q, weight);
                }
                bone.SetLocalPositionAndRotation(p, q);
            }

            var f = samples[a];
            var g = samples[b];
            f.offset = Vector3.Lerp(f.offset, g.offset, t);
            f.travel = Mathf.Lerp(f.travel, g.travel, t);
            f.fade = Mathf.Lerp(f.fade, g.fade, t);
            f.haze = Mathf.Lerp(f.haze, g.haze, t);
            f.light = Mathf.Lerp(f.light, g.light, t);
            f.wave = Mathf.Lerp(f.wave, g.wave, t);
            return f;
        }
    }
}
