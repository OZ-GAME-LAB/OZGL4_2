using UnityEngine;

namespace OZGL4.Monsters
{
    // 편성 레코드에는 전투 수치만 둔다. 이 에셋은 한 개체의 리그에 맞춘 60 Hz 연출이다.
    [PreferBinarySerialization]
    public sealed class FishmanArt : ScriptableObject
    {
        public const float FramesPerSecond = 60f;

        [System.Serializable]
        public sealed class Take
        {
            public AnimationClip clip;
            public int release, contact, second;
            public float distance;
            public Vector3 target;
            public Vector3[] path;
            public float[] advance;
            public Stroke[] effects;
            public int Last => path.Length - 1;

            public Vector3 Travel(float frame, Vector3 correction)
            {
                int a = (int)frame, b = Mathf.Min(a + 1, Last);
                var position = Vector3.Lerp(path[a], path[b], frame - a);
                position += correction * Mathf.Lerp(advance[a], advance[b], frame - a);
                return position;
            }
        }

        public Take attack, alternate, special, reverse;
        public int prepareFrame, guardFrame;

        [System.Serializable]
        public sealed class Stroke
        {
            public Mesh mesh;
            public Material material;
            public Particle[] particles;
        }

        [System.Serializable]
        public sealed class Particle
        {
            public int start;
            public Sample[] frames;
            public bool impact;
        }

        [System.Serializable]
        public struct Sample
        {
            public Vector3 position, scale;
            public Quaternion rotation;
            public float travel;
        }
    }
}
