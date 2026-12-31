using UnityEngine;
using TMPro;

namespace GameLab.UI
{
    public sealed class CombatReadout : MonoBehaviour
    {
        public RectTransform healthFill;
        [SerializeField] internal HudTrim portrait;
        [SerializeField] RectTransform namePlate;
        TMP_Text job, level;
        string lastJob, lastLevel;
        internal void Bind(BattleHud hud)
        {
            var hero=hud.panel.Find("hud_traveller_0");
            job = hero.texts[0];
            level = hero.texts[1];
            lastJob = null;
            if (healthFill && healthFill.parent==transform)
            {
                healthFill.SetParent(hud.lifeTrail.GetChild(0),false);
                healthFill.anchorMin=Vector2.zero;
                healthFill.anchorMax=Vector2.one;
                healthFill.offsetMin=healthFill.offsetMax=Vector2.zero;
            }
        }

        void LateUpdate()
        {
            if (!job || !level || !namePlate || (lastJob == job.text && lastLevel == level.text)) return;
            lastJob = job.text;
            lastLevel = level.text;
            float nameWidth = Mathf.Min(116, Mathf.Ceil(job.GetPreferredValues(lastJob).x) + 2);
            float levelWidth = Mathf.Min(71, Mathf.Ceil(level.GetPreferredValues(lastLevel).x) + 2);
            UiWidget.Place(job.rectTransform, new Rect(159, 1, nameWidth, 33));
            UiWidget.Place(level.rectTransform, new Rect(172 + nameWidth, 2, levelWidth, 33));
            UiWidget.Place(namePlate, new Rect(143, 1, 51 + nameWidth + levelWidth, 33));
        }
    }
}
