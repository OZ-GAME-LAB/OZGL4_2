using UnityEngine;

namespace GameLab.UI
{
    public sealed class CombatReadout : MonoBehaviour
    {
        public RectTransform healthFill;
        [SerializeField] internal HudTrim portrait;
        internal void Bind(BattleHud hud)
        {
            if (healthFill && healthFill.parent==transform)
            {
                healthFill.SetParent(hud.lifeTrail.GetChild(0),false);
                healthFill.anchorMin=Vector2.zero;
                healthFill.anchorMax=Vector2.one;
                healthFill.offsetMin=healthFill.offsetMax=Vector2.zero;
            }
        }
    }
}
