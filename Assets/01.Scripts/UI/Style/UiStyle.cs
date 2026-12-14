using UnityEngine;

namespace GameLab.UI
{
    [CreateAssetMenu(menuName="GameLab/UI/UiStyle")]
    public sealed class UiStyle : ScriptableObject
    {
        public UITheme theme;
        public UITypography typography;
        public UIMotionProfile motion;
        public UIFeedbackProfile feedback;
        public UISoundProfile sounds;
        public BagMotionProfile bag;
    }
}
