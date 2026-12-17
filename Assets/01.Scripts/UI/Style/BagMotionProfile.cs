using UnityEngine;

namespace GameLab.UI
{
    [CreateAssetMenu(menuName="GameLab/UI/BagMotionProfile")]
    public sealed class BagMotionProfile : ScriptableObject
    {
        [Min(.01f)] public float blinkSeconds=.145f, syllableTime=.068f, foldSeconds=.36f, lookSmoothing=.055f;
        public float lunge=5, hurt=8, guard=2;
        public AudioClip idleVoice,emptyVoice,hurtVoice,strapVoice,blink;
        [System.Serializable] public struct Track {
            public string part;
            public float degrees, delay, seconds;
            public bool vertical;
        }
        public Track[] tracks;
    }
}
