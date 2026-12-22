using UnityEngine;

namespace OZGL4.Monsters
{
    // All references are serialized. Neither the package nor an editor asset lookup is needed.
    public sealed class DragonVfx : ScriptableObject
    {
        public Shader light, scales, mist;
        public Texture2D smoke;
        public Shader breathShader, boonShader, crestShader;
        [Range(0, 3)] public float flightDust = 1.72f;
        [Range(0, 1.5f)] public float landingDust = .8f;
        [Range(0, 2)] public float dragonDust = 1f;
        [Range(0, 2)] public float bossDust = 1f;

        public float DustGain(bool boss) => boss ? bossDust : dragonDust;

        public Texture2D warp, cloud, fiber, flake;
        public Texture2D sand, gust, healMark, healDetail, buffMark, buffDetail;
        public GameObject[] sprays, bursts;
        public float[] aperture;
        public string[] rig;
    }

    internal enum DragonTechnique
    {
        Gale, Frost, Bolt, ChargedBolt, Dive, Inferno, Scale, Shell, Mantle,
        Power, Guard, Reflect, Drain, Siphon, Plunder, Curse, Heal, Rally
    }

    [System.Serializable]
    internal sealed class DragonCast
    {
        public MonsterActionKey action;
        public DragonTechnique kind;
        public TextAsset motion;
        public Vector3 heading;
        public float reach, size;
        public int eventFrame, hitFrame, landFrame;
        public float release, contact;
        public int breath;
        public bool boss;
        public int sampleRate;
        public bool elite;
        public TextAsset receiverMotion;

        public bool Crest => sampleRate > 0 && kind is DragonTechnique.Power or DragonTechnique.Reflect;
        public bool HasDust => landFrame > 0 || receiverMotion || kind == DragonTechnique.Power;

        public bool Ready(DragonVfx library)
        {
            if (!motion) return false;
            if (sampleRate == 0) return first && second;
            if (Crest && (!library.crestShader || !library.warp)) return false;
            return library.breathShader && (!receiverMotion || library.boonShader);
        }
        public Color tint;
        public int surface;
        public GameObject first, second;
        public float firstScale, secondScale;
        public bool Strike => hitFrame >= 0;
        public bool Reactive => !Strike && action is not (MonsterActionKey.Heal or MonsterActionKey.AllyDamageUp);
    }
}
