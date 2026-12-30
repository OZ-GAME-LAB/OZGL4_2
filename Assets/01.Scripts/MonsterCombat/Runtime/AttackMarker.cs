using System;
using GameLab.UI;
using UnityEngine;

namespace OZGL4.Monsters
{
    // 적 턴의 원만 잠시 빌린다. 실제 선택, 명패 강조, 플레이어 방향은 전투 브리지가 소유한다.
    internal sealed class AttackMarker
    {
        BattleHud hud;
        int shown = -1;
        int selected = -1;
        bool borrowed;

        // 브리지가 선택과 함께 넘긴 명패를 참조한다. 전투 중 사망·도발로 바뀐 선택도 반영한다.
        int Selection()
        {
            if (!hud.panel || !hud.panel.bag || !hud.panel.bag.face) return -1;
            var plate = hud.panel.bag.face.target;
            return plate ? Array.IndexOf(hud.plates, plate) : -1;
        }

        internal void Follow(int index)
        {
            if (index < 0) { Restore(); return; }
            if (!hud) hud = UnityEngine.Object.FindFirstObjectByType<BattleHud>();
            if (!hud || !hud.isActiveAndEnabled || hud.GroundMarker == null) return;
            int original = Selection();
            if (original < 0 || index >= hud.plates.Length) { Restore(); return; }
            int desired = index;
            if (desired == original) { Restore(); return; }
            if (!borrowed || shown != desired || original != selected)
            {
                selected = original;
                shown = desired;
                borrowed = true;
                hud.Focus(shown, true);
                hud.Guide?.Focus(selected);
            }
        }

        internal void Restore()
        {
            if (!borrowed) return;
            borrowed = false;
            if (hud && hud.isActiveAndEnabled)
            {
                int current = Selection();
                hud.Focus(current, current >= 0);
            }
            selected = shown = -1;
        }
    }
}
