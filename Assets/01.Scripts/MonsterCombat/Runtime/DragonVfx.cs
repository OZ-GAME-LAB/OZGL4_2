using UnityEngine;

namespace OZGL4.Monsters
{
    // All references are serialized. Neither the package nor an editor asset lookup is needed.
    public sealed class DragonVfx : ScriptableObject
    {
        public Shader light, scales, mist;
        public Texture2D smoke;
        public GameObject[] sprays, bursts;
        public float[] aperture;
        public string[] rig;
    }

    internal enum DragonTechnique
    {
        Gale, Frost, Bolt, ChargedBolt, Dive, Inferno, Scale, Shell, Mantle,
        Power, Guard, Reflect, Drain, Siphon, Plunder, Curse, Heal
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
        public Color tint;
        public int surface;
        public GameObject first, second;
        public float firstScale, secondScale;
        public bool Strike => hitFrame >= 0;
        public bool Reactive => !Strike && action != MonsterActionKey.Heal;
    }
}
