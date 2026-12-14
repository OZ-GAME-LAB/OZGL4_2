using UnityEngine;

namespace GameLab.UI
{
    [CreateAssetMenu(menuName="GameLab/UI/UIMotionProfile")]
    public sealed class UIMotionProfile : ScriptableObject
    {
        [Min(0)] public float enter = .16f, exit = .12f, hover = .1f, recoil = .37f;
        public AnimationCurve ease = AnimationCurve.EaseInOut(0,0,1,1);
        public AnimationCurve swing = new AnimationCurve(new Keyframe(0,0),new Keyframe(.22f,1),new Keyframe(.52f,-.43f),new Keyframe(.78f,.15f),new Keyframe(1,0));
    }
}
