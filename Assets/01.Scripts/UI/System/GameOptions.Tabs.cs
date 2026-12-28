using UnityEngine;
using UnityEngine.Sprites;

namespace GameLab.UI
{
    public sealed partial class GameOptions
    {
        // The selected tab owns the star. Pointer and keyboard focus only light the line.
        sealed class TabLight
        {
            static readonly int Area = Shader.PropertyToID("_Control");
            static readonly int Crop = Shader.PropertyToID("_Crop");
            static readonly int Touch = Shader.PropertyToID("_Touch");
            static readonly int Sweep = Shader.PropertyToID("_Sweep");
            readonly UiControl tab;
            readonly Material ink;
            readonly Material shared;
            float selected, glow, sweep;
            bool wasLit;

            public TabLight(UiControl control)
            {
                tab = control;
                shared = tab.frame.material;
                ink = new Material(shared);
                ink.SetVector(Crop, DataUtility.GetOuterUV(tab.frame.sprite));
                tab.frame.material = ink;
                Update(true);
            }

            public void Update(bool instant)
            {
                bool lit = tab.Highlighted && tab.button.IsInteractable();
                bool down = tab.Pressed;
                float dt = Time.unscaledDeltaTime;
                float target = down ? .19f : lit ? 1 : 0;
                float active = tab.selected ? 1 : 0;
                if (lit && !wasLit) sweep = 0;
                wasLit = lit;
                sweep = instant || !lit || down ? 1 : Mathf.Min(1, sweep + dt / .38f);
                selected = instant ? active : Mathf.MoveTowards(selected, active, dt / .144f);
                glow = instant ? target : Mathf.MoveTowards(glow, target, dt / .134f);
                var size = tab.frame.rectTransform.rect.size;
                var area = new Vector4(size.x, size.y, 0, selected);
                if (ink.GetVector(Area) != area) ink.SetVector(Area, area);
                if (ink.GetFloat(Touch) != glow) ink.SetFloat(Touch, glow);
                if (ink.GetFloat(Sweep) != sweep) ink.SetFloat(Sweep, sweep);
                Color gold = new Color32(255, 211, 134, 255);
                Color idle = Color.Lerp(tab.style.theme.text, gold, active);
                tab.label.color = down ? (Color)new Color32(243, 209, 153, 255)
                                       : Color.Lerp(idle, Color.white, glow * .8f);
            }

            public void Release()
            {
                if (tab && tab.frame) tab.frame.material = shared;
                Object.Destroy(ink);
            }
        }

        TabLight[] lights;
        bool firstFrame;

        void OnEnable() => firstFrame = true;

        void LateUpdate()
        {
            if (lights == null) lights = System.Array.ConvertAll(tabs, control => new TabLight(control));
            bool instant = firstFrame || (ui && ui.root.reduceMotion);
            foreach (var light in lights) light.Update(instant);
            firstFrame = false;
        }

        void OnDestroy()
        {
            if (lights != null)
                foreach (var light in lights) light.Release();
        }
    }
}
