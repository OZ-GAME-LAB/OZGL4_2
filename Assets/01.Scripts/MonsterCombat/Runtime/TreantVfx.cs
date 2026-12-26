using UnityEngine;

namespace OZGL4.Monsters
{
    // 두 공격의 공용 재질과 Blender에서 구운 암편. 전투 수치와 판정은 소유하지 않는다.
    [PreferBinarySerialization]
    public sealed class TreantVfx : ScriptableObject
    {
        [System.Serializable]
        public struct Fragment
        {
            public Vector3[] vertices;
            public int[] indices;
        }

        [System.Serializable]
        public sealed class Track
        {
            public MonsterPerformance motion;
            public Pose[] poses;
        }

        [System.NonSerialized] internal bool leaping;
        public float frameRate;
        public string[] paths;
        public Track[] tracks;

        internal Track Find(MonsterActionKey action)
        {
            if (!Ready || tracks == null || paths == null || paths.Length == 0 || frameRate <= 0) return null;
            foreach (var track in tracks)
            {
                var motion = track?.motion;
                if (motion && motion.action == action && motion.path != null &&
                    (action != MonsterActionKey.HeavyAttack || fracture?.Length == motion.path.Length) &&
                    track.poses?.Length == motion.path.Length * paths.Length) return track;
            }
            return null;
        }

        public DragonVfx particles;
        public Shader rockShader, dustShader;
        public Texture2D noise, debris, leaf, dirt, dust, trail;
        public Fragment[] fragments;
        public Vector3 rootOrigin;
        public float[] fracture;
        public string strikingPalm;

        internal bool Ready => particles && particles.breathShader && rockShader && dustShader
            && noise && debris && leaf && dirt && dust && trail && fragments?.Length > 0;
    }
}
