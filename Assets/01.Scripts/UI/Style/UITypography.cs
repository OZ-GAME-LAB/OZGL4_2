using UnityEngine;

namespace GameLab.UI
{
    [CreateAssetMenu(menuName="GameLab/UI/UITypography")]
    public sealed class UITypography : ScriptableObject
    {
        public TMPro.TMP_FontAsset body, title;
        public int labelSize = 20, secondarySize = 16, headingSize = 36;
    }
}
