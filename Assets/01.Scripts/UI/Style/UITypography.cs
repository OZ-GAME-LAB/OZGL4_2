using UnityEngine;

namespace GameLab.UI
{
    [CreateAssetMenu(menuName="GameLab/UI/UITypography")]
    public sealed class UITypography : ScriptableObject
    {
        public TMPro.TMP_FontAsset body, title;
        public int labelSize = 24, secondarySize = 19, headingSize = 43;
    }
}
