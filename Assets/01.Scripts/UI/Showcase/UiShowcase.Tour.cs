using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GameLab.UI
{
    // The UI test scene drives the same screens, bag and reward callbacks as manual play.
    public sealed partial class UiShowcase
    {
        public bool loopOnPlay;
        public bool Touring=>tour!=null;
        IEnumerator<float> tour;
        float wait;
        bool presenting;

        public void StopTour()
        {
            tour?.Dispose();
            tour=null;
        }

        public void StartTour()
        {
            if(root.HasModal || root.Dragging || inventory && (inventory.Sorting || inventory.Expanding))return;
            StopTour();
            Show(StartRoute);
            tour=Journey();
            wait=3;
        }

        bool TourInput(Keyboard keys)
        {
            if(keys?.f5Key.wasPressedThisFrame==true && !root.IsBlocked && !root.HasModal &&
                !root.Dragging && !(currentPanel.search && currentPanel.search.isFocused)){
                if(Touring)StopTour();else StartTour();
                return true;
            }
            if(!Touring)return false;
            var mouse=Mouse.current;
            if(keys?.anyKey.wasPressedThisFrame==true || Pointer.current?.press.wasPressedThisFrame==true ||
                mouse!=null && (mouse.rightButton.wasPressedThisFrame || mouse.scroll.ReadValue()!=Vector2.zero) ||
                Gamepad.current?.buttonSouth.wasPressedThisFrame==true)StopTour();
            return false;
        }

        void AdvanceTour(float seconds)
        {
            if(!Touring || root.IsBlocked || root.Dragging || (root.HasModal && (!inventory || !inventory.LeavingLoot)) || victory)return;
            wait-=seconds;
            if(wait>0)return;
            presenting=true;
            try{
                if(tour.MoveNext())wait=tour.Current;
                else StopTour();
            }finally{presenting=false;}
        }

        IEnumerator<float> Journey()
        {
            bool reset=false;
            while(true){
                // 자동 진행 중에는 모드 선택 창에서 입력을 기다리지 않는다.
                if(rehearsal)ResetPreview();
                else{
                    Handle("start");yield return 2.5f;
                    Handle("dialogue");yield return 2.6f;
                }
                if(Current!="village")Show("village");
                yield return 2.4f;
                Show("bag",true);
                if(reset)inventory.ResetBag();
                if(rehearsal)inventory.Organize();
                yield return 3;
                Back();yield return .82f;
                Show("codex",true);yield return 2.6f;
                browser.Choose("item:3");yield return 2.6f;
                Back();yield return .75f;
                if(!rehearsal){Show("explore");yield return 2.1f;}
                Show("map");yield return 2.5f;
                Show("battle");yield return 2.2f;
                Show("battle/aim");yield return 1.35f;
                Show("battle/motion");
                PresentResult(System.Array.Find(active.items,x=>x.definition && x.definition.Data.effectKey=="PhysicalDamage"),0);
                yield return 1.2f;
                Show("reward/level");yield return .85f;
                if(inventory.Expanding){
                    var grid=inventory.Model;
                    while(!grid.CanConfirmExpansion){
                        var cell=inventory.NextExpansion();
                        if(!cell.HasValue || !grid.ToggleExpansionCell(cell.Value))yield break;
                        yield return .45f;
                    }
                    inventory.ConfirmExpansion();
                }
                if(inventory.Sorting){
                    yield return 2.3f;
                    if(inventory.picks[2].gameObject.activeInHierarchy)inventory.picks[2].onClick.Invoke();
                    yield return 1.15f;
                    if(inventory.confirm.interactable)inventory.ConfirmTray();
                    else if(inventory.skip.interactable)inventory.skip.onClick.Invoke();
                    if(inventory.LeavingLoot){
                        yield return 1.35f;
                        inventory.discardAccept.onClick.Invoke();
                    }
                    if(inventory.Sorting)yield break;
                }
                yield return 1.9f;
                Show("event");yield return 2.25f;
                Show("rest");yield return 1.65f;
                Show("rest/full");yield return 1.2f;
                Show("shop");yield return 2.65f;
                if(merchant && merchant.Stock.Items.Count>0)merchant.stock.Select(merchant.Stock.Items[0].Uid.ToString());
                yield return 1.55f;
                Show("rest");yield return 1.35f;
                Show("forge");yield return 2.35f;
                Handle("forge");yield return 3.4f;
                Show("map/boss");yield return 2;
                if(rehearsal)Show("result");
                else{
                    Show("enemy/final");yield return 2.8f;
                    FinishBattle();
                }
                yield return 3.1f;
                Show(StartRoute);reset=true;yield return 3;
            }
        }
    }
}
