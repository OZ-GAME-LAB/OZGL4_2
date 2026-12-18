using UnityEngine;

namespace GameLab.UI
{
    [CreateAssetMenu(menuName="GameLab/UI/BagMotionProfile")]
    public sealed class BagMotionProfile : ScriptableObject
    {
        // [Min(.01f)] public float blinkSeconds=.145f, syllableTime=.068f, foldSeconds=.36f, lookSmoothing=.055f;
        [Min(.01f)] public float blinkSeconds=.145f, syllableTime=.05f, foldSeconds=.36f, lookSmoothing=.055f;
        public float LetterSeconds(int lines)=>Mathf.Max(.01f,syllableTime)/(1f+.25f*Mathf.Clamp(lines-1,0,4));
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
