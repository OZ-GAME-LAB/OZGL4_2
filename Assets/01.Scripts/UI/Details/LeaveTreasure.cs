using UnityEngine;
using static GameLab.UI.Details.Inlay;

namespace GameLab.UI.Details
{
    public sealed partial class UiDetails
    {
        void LeftBehind(InventoryDesk desk)
        {
            var divider = Accent(desk.LeaveRule, "What stays", 576, 14, (g, t) =>
            {
                g.Rule(0, 0, 484, Amber, .58f);
                if (desk.ShowsCoin)
                    g.Glint(0, 0, 125, .78f * Rise(t), Honey);
            });
            var lights = new Inlay[desk.promptIcons.Length];
            for (int i = 0; i < lights.Length; i++)
            {
                int id = i;
                lights[i] = Accent(desk.promptIcons[i].transform.parent, "Unclaimed", 90, 90, (g, t) =>
                {
                    if (!desk.promptIcons[id].enabled || !desk.LeavingLoot)
                        return;
                    float p = Part(t, .084f * id, .48f + .084f * id);
                    g.Glow(0, -23, 44, 26, Amber, .26f * Rise(p));
                    g.Glint(-24 + 48 * Ease(p), -40, 39, .95f * Rise(p), Honey);
                });
                lights[i].transform.SetAsFirstSibling();
                lights[i].Show(false);
            }

            Listen(desk.LeaveRule, first =>
            {
                if (!first) return;
                divider.Play(.63f);
                for (int i = 0; i < lights.Length; i++)
                {
                    bool visible = desk.promptIcons[i].isActiveAndEnabled;
                    lights[i].Show(visible);
                    if (visible) lights[i].Play(.84f);
                }
            }, () =>
            {
                foreach (var light in lights) light.Show(false);
            });
        }
    }
}
