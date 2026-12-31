using GameLab.UI;
using OZGL4.BattleCore;
using UnityEngine;
using UnityEngine.EventSystems;

public sealed partial class BattleHudBridge
{
    // 클릭은 한 타만 남기고, 길게 누른 입력은 다음 동작을 시작하는 순간에만 읽는다.
    const double HoldTime = .172;
    BagItemView weaponView;
    BagItem pressedWeapon;
    EnemyState pressedTarget;
    int pressTurn, pressSlot;
    int? weaponPointer;
    double weaponDown;
    bool repeatClick;

    bool SameAttack() => bound != null && bound.Turn == pressTurn && bound.Phase == BattlePhase.PlayerTurn &&
        !bound.KnightBusy && (!hud || hud.BossEffects?.Resolving != true) &&
        (!hud || !hud.turnBanner || !hud.turnBanner.ShowingEnemy) &&
        targetSlot == pressSlot && bound.CanTarget(pressSlot) && bound.GetEnemy(pressSlot) == pressedTarget &&
        playerStatus && !playerStatus.IsDead && bag && !bag.grid.CanDrag && !bag.grid.IsDragging && bag.grid.Preview == null &&
        weaponView && weaponView.isActiveAndEnabled && weaponView.button && weaponView.button.IsInteractable() &&
        weaponView.entry?.source == pressedWeapon && (!uiRoot || !uiRoot.CapturesGameInput);

    bool PressWeapon(BagItemView view, PointerEventData pointer)
    {
        if (!playerPresenter || !playerPresenter.CanCombo || !view.button.IsInteractable() ||
            !bag || bag.grid.CanDrag || bag.grid.IsDragging || bag.grid.Preview != null) return false;
        var item = view.entry?.source;
        if (!ItemLinks.Direct(item) || bound?.Pack == null || bound.Pack.CoreOnly(item)) return false;
        if (IsPlayerActing)
        {
            if (weaponView == view && !weaponPointer.HasValue && SameAttack())
            {
                repeatClick = true;
                Hold(pointer.pointerId);
            }
            return true;
        }
        if (!CanAct() || (uiRoot && uiRoot.CapturesGameInput)) return false;
        RefreshTarget();
        if (!bound.CanTarget(targetSlot) || !bound.Pack.Preview(item, targetSlot).Valid) return false;
        weaponView = view;
        pressedWeapon = item;
        pressTurn = bound.Turn;
        pressSlot = targetSlot;
        pressedTarget = bound.GetEnemy(pressSlot);
        repeatClick = false;
        Hold(pointer.pointerId);
        bag.grid.Select(view.entry.id);
        if (!IsPlayerActing) ClearPress();
        return true;
    }

    void Hold(int pointer)
    {
        weaponPointer = pointer;
        weaponDown = Time.unscaledTimeAsDouble;
    }

    void ReleaseWeapon(BagItemView view, int pointer, bool cancel)
    {
        if (weaponView != view || weaponPointer != pointer) return;
        weaponPointer = null;
        if (cancel) ClearPress();
    }

    void ClearPress()
    {
        weaponPointer = null;
        weaponView = null;
        pressedWeapon = null;
        pressedTarget = null;
        repeatClick = false;
    }

    void CheckPress()
    {
        if (pressedWeapon != null && (!IsPlayerActing || !SameAttack())) ClearPress();
    }

    void OnApplicationFocus(bool active)
    {
        if (!active) ClearPress();
    }

    void OnApplicationPause(bool paused)
    {
        if (paused) ClearPress();
    }

    bool WantsNext() => repeatClick || weaponPointer.HasValue && Time.unscaledTimeAsDouble - weaponDown >= HoldTime;

    bool TakeNext(BagItem item)
    {
        if (item != pressedWeapon || !SameAttack() || !CombatOpen() || bound.Pack == null ||
            !WantsNext() ||
            FindItem(weaponView.entry.id) != item || bound.Pack.CoreOnly(item) ||
            !bound.Pack.Preview(item, pressSlot).Valid)
        {
            ClearPress();
            return false;
        }
        repeatClick = false;
        return true;
    }
}
