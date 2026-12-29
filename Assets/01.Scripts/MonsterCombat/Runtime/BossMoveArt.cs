using UnityEngine;

namespace OZGL4.Monsters
{
    public sealed class BossMoveArt : ScriptableObject
    {
        public AnimationClip rootCast, sprout, throwBark, punch, drawSap, smash, guard,
            dive, landing, tail, wing, eclipse, shield, rain, cradle,
            overhand, clap, takeoff, retreat, uncoil, stomp;
        public GameObject bark, thorn, ember, root;
        public ParticleSystem grit, pebbles, smoke, sparks, chips, crack;
        public Mesh shard;
        public Material amber, ice;

        // Tips of the branches, shoulders and hands which form the sapling's
        // upper silhouette. Each point retains all of its original bone weights.
        [System.Serializable]
        public struct Joint
        {
            public int bone;
            public Vector3 local;
            public float weight;
        }

        [System.Serializable]
        public struct Tip
        {
            public Joint[] joints;

            internal Vector3 Position(Transform[] bones)
            {
                Vector3 point = default;
                foreach (var joint in joints)
                    point += bones[joint.bone].TransformPoint(joint.local) * joint.weight;
                return point;
            }
        }

        [SerializeField] Mesh sapling;
        [SerializeField] Tip[] budTips, thornTips, shellTips;

        internal static Tip[] Branches(BossAlly role, SkinnedMeshRenderer skin, Transform[] bones)
        {
            var art = Load();
            if (!art || !art.sapling || art.sapling != skin.sharedMesh) return null;
            // The three prefabs use different blend shapes on the same rig.
            var tips = role switch
            {
                BossAlly.Bud => art.budTips,
                BossAlly.Thorn => art.thornTips,
                BossAlly.Shell => art.shellTips,
                _ => null
            };
            if (tips is not { Length: > 0 }) return null;
            foreach (var tip in tips)
            {
                if (tip.joints is not { Length: > 0 }) return null;
                foreach (var joint in tip.joints)
                    if ((uint)joint.bone >= bones.Length || !bones[joint.bone]) return null;
            }
            return tips;
        }

        internal static BossMoveArt Load() => Resources.Load<BossMoveArt>("GameLab/Companions/Actions");
    }
}
