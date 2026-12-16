using UnityEngine;

namespace GameLab.UI
{
    public enum ButtonArt
    {
        Action, Secondary, Danger, Muted, Gate, Foot, Tab, Link, Strip, Ring, Line, Event, Field
    }

    // Variants share a motif, but have different corner, rivet and outline proportions.
    public sealed class ButtonPalette : ScriptableObject
    {
        [System.Serializable]
        public struct Cut
        {
            public ButtonArt art;
            public Vector2 size;
            public Sprite sprite;
        }
        public Cut[] cuts;

        public Sprite Fit(ButtonArt art, Vector2 size)
        {
            float best = float.PositiveInfinity;
            Sprite match = null;
            foreach (var cut in cuts)
            {
                if (cut.art != art) continue;
                float x = (size.x - cut.size.x) / Mathf.Max(1, size.x);
                float y = (size.y - cut.size.y) / Mathf.Max(1, size.y);
                float error = x * x + y * y;
                if (error >= best) continue;
                best = error;
                match = cut.sprite;
                if (error < .000001f) break;
            }
            // Disabled art is size-specific. Keep the authored silhouette if a cut is unavailable.
            return art == ButtonArt.Muted && best > .001f ? null : match;
        }
    }
}
