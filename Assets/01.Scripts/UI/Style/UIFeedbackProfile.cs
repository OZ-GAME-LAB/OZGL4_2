using UnityEngine;

namespace GameLab.UI
{
    [CreateAssetMenu(menuName="GameLab/UI/UIFeedbackProfile")]
    public sealed class UIFeedbackProfile : ScriptableObject
    {
        [Range(1,1.1f)] public float focusScale = 1.02f;
        [Range(.8f,1)] public float pressScale = .965f;
        [Min(.1f)] public float glintDuration = .46f, manaBreath = 3.6f, flashDuration = .23f;
        public Sprite glint, halo, orbit, wisp;
    }
}
