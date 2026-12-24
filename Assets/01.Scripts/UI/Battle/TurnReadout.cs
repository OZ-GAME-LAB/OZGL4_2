using TMPro;
using UnityEngine;

namespace GameLab.UI
{
    public sealed class TurnReadout : MonoBehaviour
    {
        public TMP_Text mode;
        public UiControl menu;
        BattleHud hud;
        void Awake() => menu.Clicked+=_=>hud.OpenSettings?.Invoke();

        internal void Bind(BattleHud view, bool endless, int loop)
        {
            hud=view;
            mode.text=endless?$"무한 {loop}회차":"스토리";
        }
    }
}
