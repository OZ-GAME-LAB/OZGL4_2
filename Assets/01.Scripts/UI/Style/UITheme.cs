using UnityEngine;

namespace GameLab.UI
{
    [CreateAssetMenu(menuName="GameLab/UI/UITheme")]
    public sealed class UITheme : ScriptableObject
    {
        public Color text = new Color32(255,239,205,255), brass = new Color32(216,166,89,255);
        public Color backing = new Color32(41,26,29,245), warning = new Color32(243,120,87,255);
        public Color mana = new Color32(126,225,220,255), resonance = new Color32(237,187,255,255);
        public Material wordmark;
    }
}
