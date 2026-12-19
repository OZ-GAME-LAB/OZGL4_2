using UnityEngine;

namespace OZGL4.Monsters
{
    // 로컬 전투 시안에서 추출한 60 Hz 자세와 이동 경로. 등급과 전투 수치는 포함하지 않는다.
    [PreferBinarySerialization]
    public sealed class MonsterPerformance : ScriptableObject
    {
        public enum Effect { Contact, Sword, Breath, Wind, Bolt, Heal, Charge, Arcane, Empower }
        public AnimationClip clip;
        public MonsterActionKey action;
        public Effect effect;
        public int contact, release, departure, returning, landing;
        public float targetDistance;
        // 발을 고정한 클립의 원본 모델 배율. 0이면 기존 월드 단위 경로를 사용한다.
        public float bakedFootScale;
        public bool HasBakedFootwork => IsCast || bakedFootScale > 0;
        public Vector3[] path;
        public Vector3[] castOrigin;
        public bool IsCast => castOrigin != null && castOrigin.Length > 0 && castOrigin.Length == path.Length;
        public float weaponReach;
        public float[] light, progress;
        public bool Flying => effect is Effect.Breath or Effect.Wind or Effect.Bolt;
        public int Last => path.Length - 1;

        public Vector3 Offset(float frame, Vector3 delta, float radius, float modelScale = 1)
        {
            int i = Mathf.Clamp((int)frame, 0, Last);
            var point = Vector3.Lerp(path[i], path[Mathf.Min(i + 1, Last)], frame - i);
            float scale = bakedFootScale > 0 ? modelScale / bakedFootScale : 1f;
            point *= scale;
            var forward = delta.normalized;
            // 이동 곡선만 대상 거리에 맞춘다. 클립 내부의 루트 보정은 그대로 둔다.
            float phase = Mathf.Lerp(progress[i], progress[Mathf.Min(i + 1, Last)], frame - i);
            float correction = delta.magnitude - targetDistance;
            if (!Flying) correction += .5f - radius;
            // 무기 길이가 바뀌는 전장 배율만큼 돌진의 끝점을 옮긴다.
            if (weaponReach > 0)
                correction = delta.magnitude - radius - path[contact].z * scale - weaponReach * modelScale;
            point.z += correction * phase;
            return forward * point.z + Vector3.Cross(Vector3.up, forward) * point.x + Vector3.up * point.y;
        }
    }
}
