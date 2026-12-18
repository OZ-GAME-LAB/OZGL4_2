using UnityEngine;

namespace OZGL4.Monsters
{
    // 로컬 전투 시안에서 추출한 60 Hz 자세와 이동 경로. 등급과 전투 수치는 포함하지 않는다.
    [PreferBinarySerialization]
    public sealed class MonsterPerformance : ScriptableObject
    {
        public enum Effect { Contact, Sword, Breath, Wind, Bolt, Heal, Charge }
        public AnimationClip clip;
        public MonsterActionKey action;
        public Effect effect;
        public int contact, release, departure, returning, landing;
        public float targetDistance;
        public Vector3[] path;
        public float[] light, progress;
        public bool Flying => effect is Effect.Breath or Effect.Wind or Effect.Bolt;
        public int Last => path.Length - 1;

        public Vector3 Offset(float frame, Vector3 delta, float radius)
        {
            int i = Mathf.Clamp((int)frame, 0, Last);
            var point = Vector3.Lerp(path[i], path[Mathf.Min(i + 1, Last)], frame - i);
            var forward = delta.normalized;
            // 이동 곡선만 대상 거리에 맞춘다. 클립 내부의 루트 보정은 그대로 둔다.
            float phase = Mathf.Lerp(progress[i], progress[Mathf.Min(i + 1, Last)], frame - i);
            float correction = delta.magnitude - targetDistance;
            if (!Flying) correction += .5f - radius;
            point.z += correction * phase;
            return forward * point.z + Vector3.Cross(Vector3.up, forward) * point.x + Vector3.up * point.y;
        }
    }
}
