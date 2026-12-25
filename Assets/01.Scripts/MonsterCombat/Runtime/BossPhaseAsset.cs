using UnityEngine;

namespace OZGL4.Monsters
{
    // 공용 모델에서 임포트한 메시와 Blender에서 확정한 포즈. 전투별 상태는 저장하지 않는다.
    [PreferBinarySerialization]
    public sealed class BossPhaseAsset : ScriptableObject
    {
        [System.Serializable]
        public struct Skin
        {
            public string name;
            public Mesh mesh;
            public int shapes;
        }

        [System.Serializable]
        public struct Horn
        {
            public int parent;
            public Vector3 pivot;
            public Mesh mesh;
        }

        [System.Serializable]
        public struct LightSample
        {
            public Vector4 core, glow, phase, gain, ridge;
        }

        public Skin[] skins;
        public Horn[] horns;
        public string[] joints;
        public int first, scaleRoot, head, chest, peak, lead, rate;
        public Pose[] transition;
        public float[] scale, clearance, weights;
        public float groundedLift;
        public LightSample[] lights, strikeLights;
        public int eventFrame, landing, departure, returning;
        public Vector3[] path;
        public float[] progress, fracture;
        public Pose[] leap;

        public bool Flying => leap == null || leap.Length == 0;
        public int Last => scale.Length - 1;

        internal TreantVfx WithLeap(TreantVfx source)
        {
            var result = Instantiate(source);
            var track = result.Find(MonsterActionKey.HeavyAttack);
            var p = track.motion = Instantiate(track.motion);
            p.release = p.contact = eventFrame;
            p.departure = departure;
            p.landing = landing;
            p.returning = returning;
            p.path = path;
            p.progress = progress;
            p.light = new float[path.Length];
            track.poses = leap;
            result.fracture = fracture;
            result.leaping = true;
            return result;
        }
    }
}
