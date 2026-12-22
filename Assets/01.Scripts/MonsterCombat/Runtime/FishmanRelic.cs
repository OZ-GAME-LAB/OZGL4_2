using UnityEngine;

namespace OZGL4.Monsters
{
    // 장비 원점과 시전 자세는 해당 프리팹에서 직접 연결한다.
    [DisallowMultipleComponent]
    public sealed class FishmanRelic : MonoBehaviour
    {
        public SkinnedMeshRenderer weapon;
        public Transform mount, chest;
        public Vector3 head, tail, normal, receivingPoint;
        public MeshRenderer crest;
        public Transform[] joints;
        public FishmanRite rite;

        internal bool Matches(MonsterPerformance motion) =>
            isActiveAndEnabled && weapon && mount && rite && rite.source == motion &&
            motion && motion.IsCast && joints.Length > 0 && rite.localPose.Length == (motion.Last + 1) * joints.Length;
    }
}
