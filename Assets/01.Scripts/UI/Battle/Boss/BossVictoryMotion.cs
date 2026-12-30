using UnityEngine;

namespace GameLab.UI
{
    // 원본 FBX에 들어 있는 동작을 참조한다. 보스 프리팹은 변경하지 않는다.
    public sealed class BossVictoryMotion : ScriptableObject
    {
        public AnimationClip treant;
        public AnimationClip dragon;
        public AnimationClip takeoff;
        public AnimationClip glide;
        public AnimationClip flight;
        public AnimationClip landing;
    }
}
