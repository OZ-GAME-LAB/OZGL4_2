using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace GameLab.UI
{
    public static partial class InventoryChecks
    {
        static void CheckFloorPicking(UiShowcase ui)
        {
            var desk=ui.inventory;
            desk.Stage.Settle(desk.picks);
            var potion=desk.picks[0];
            var hook=desk.picks[1];
            var center=Vector2.Scale(desk.floor.rect.size,new Vector2(.5f,-.5f));
            hook.Project(center,Quaternion.Euler(0,0,-90),1,0);
            var inside=center-Vector2.Scale(hook.Extent,new Vector2(.2f,.22f));
            potion.Project(inside,Quaternion.identity,1,0);
            Canvas.ForceUpdateCanvases();
            var e=new PointerEventData(EventSystem.current){
                position=RectTransformUtility.WorldToScreenPoint(null,potion.transform.position),
                scrollDelta=Vector2.up
            };
            var hits=new List<RaycastResult>();
            EventSystem.current.RaycastAll(e,hits);
            Check(potion.IsRaycastLocationValid(e.position,null) && !hook.IsRaycastLocationValid(e.position,null),
                "through empty space inside scythe");
            Check(hits.Count>0 && hits[0].gameObject.GetComponentInParent<InventoryPickButton>()==potion,
                "potion is first pointer target in scythe bounds");
            potion.ShowArt(false);
            Check(!potion.IsRaycastLocationValid(e.position,null),"hidden pickup cannot intercept drag");
            potion.ShowArt(true);
            potion.OnPointerEnter(e);
            potion.OnScroll(e);
            Check(potion.Item.QuarterTurns==1 && ui.tooltip.panel.gameObject.activeInHierarchy &&
                ui.tooltip.title.text.Contains(potion.Item.Record.displayName),"wheel keeps pickup tooltip");
            for(int frame=0;frame<24;frame++){
                desk.AdvancePresentation(1f/60);
                CheckFloorTip(ui,potion);
            }
            potion.OnPointerExit(e);
            desk.CancelTray();
        }

        static void ConfirmReset(UiShowcase ui)
        {
            var d=ui.inventory;
            int count=d.Model.Items.Count;
            d.cancel.onClick.Invoke();
            Check(ui.root.HasModal && !d.LeavingLoot && d.discardPrompt.activeInHierarchy &&
                d.Model.Items.Count==count,"reset waits for confirmation");
            d.discardAccept.onClick.Invoke();
            Check(!ui.root.HasModal,"reset closes confirmation");
        }

        static void CheckPlacement(UiShowcase ui)
        {
            var d=ui.inventory;
            var grid=ui.Bag.grid;
            var live=d.Model;
            var evt=new PointerEventData(EventSystem.current);
            Vector2 Point(Component v)=>RectTransformUtility.WorldToScreenPoint(null,v.transform.position);
            void Capture(string tag)=>UiCapture.Capture(ui.root,1920,1080,Output+"-"+tag+".png");
            void Start(BagItemView view){
                evt.position=evt.pressPosition=Point(view);
                view.OnBeginDrag(evt);
            }

            var cells=new List<Vector2Int>();
            for(int x=0;x<5;x++)for(int y=0;y<4;y++)if(y<3 || x>=2)cells.Add(new Vector2Int(x,y));
            live.ResetGrid(cells);
            void Put(int index,int x,int y){
                if(!live.TryAddAt(d.library.entries[index].item,new Vector2Int(x,y),out _))
                    throw new InvalidOperationException("Initial item "+index);
            }
            Put(0,0,0);Put(13,1,2);Put(3,2,2);Put(24,4,2);
            d.OpenModels();
            InventoryPickButton Find(int id){
                while(d.previous.interactable)d.previous.onClick.Invoke();
                for(;;){
                    var pick=d.picks.FirstOrDefault(p=>p.Item?.Record.id==id);
                    if(pick)return pick;
                    if(!d.following.interactable)throw new InvalidOperationException("Missing model "+id);
                    d.following.onClick.Invoke();
                }
            }
            Vector2 Cell(int x,int y){
                var t=(RectTransform)grid.Items[0].transform;
                return RectTransformUtility.WorldToScreenPoint(null,t.TransformPoint(t.rect.center+new Vector2(x,.5f-y)*grid.CellStep));
            }
            void Drag(int id,int x,int y){
                var pick=Find(id);
                evt.position=evt.pressPosition=Point(pick);
                pick.OnBeginDrag(evt);
                evt.position=Cell(x,y);pick.OnDrag(evt);pick.OnEndDrag(evt);
                d.AdvancePresentation(.5f);
                Check(d.Model.ItemAt(new Vector2Int(x,y))?.Record.id==id,"stage at "+x+","+y);
            }
            Drag(13005,4,3);Drag(12006,0,2);Drag(13007,4,1);
            var hook=Find(11009);
            d.Stage.Settle(d.picks);
            Check(d.Model.UsedCount==11 && d.Model.OpenCount==18 && hook.isActiveAndEnabled,"three picks in 18-cell layout");
            Capture("Slot18Before");
            hook.onClick.Invoke();
            d.AdvancePresentation(.6f);
            Check(d.Model.UsedCount==15 && d.Model.ItemAt(Vector2Int.right)?.Record.id==11009 &&
                d.Model.ItemAt(new Vector2Int(2,1))==null,"fourth click fits the three-wide gap");
            Capture("Slot18Click");
            grid.Items[7].button.onClick.Invoke();
            d.Stage.Settle(d.picks);
            evt.position=evt.pressPosition=Point(hook);
            hook.OnBeginDrag(evt);
            evt.position=Cell(3,0);
            hook.OnDrag(evt);
            Check(!grid.PreviewValid,"upright shape would overlap");
            grid.RotatePreview(1);
            d.AdvancePresentation(.31f);
            Check(grid.PreviewValid && grid.Preview.Position==Vector2Int.right,"fourth pick fits when rotated in hand");
            Capture("Slot18Snap");
            hook.OnEndDrag(evt);
            d.AdvancePresentation(.45f);
            Check(d.Model.UsedCount==15 && live.UsedCount==8,"15 of 18 staged without changing source");
            Capture("Slot18Filled");
            grid.Items[7].OnPointerEnter(evt);
            Capture("Slot18Tip");
            grid.Items[7].OnPointerExit(evt);
            d.confirm.onClick.Invoke();
            Check(d.LeavingLoot && live.UsedCount==8,"review warning protects staged loot");
            d.discardAccept.onClick.Invoke();
            Check(!d.Sorting && live.UsedCount==15 && live.Items.Count==8,"fourth pick commits");
            d.ResetBag();

            var first=grid.Items[0];
            var owned=live.Items[0];
            live.TryAdd(owned.Data,out var duplicate);
            first.button.onClick.Invoke();
            d.enhance.onClick.Invoke();
            d.discard.onClick.Invoke();
            Check(ui.root.HasModal && d.discardPrompt.activeInHierarchy && d.discardName.text.Contains("+1") &&
                EventSystem.current.currentSelectedGameObject==d.discardCancel.gameObject,"discard identifies item and focuses cancel");
            Capture("DiscardBag");
            ui.root.Cancel();
            d.discardAccept.onClick.Invoke();
            Check(!ui.root.HasModal && live.Find(owned.Uid)==owned,"escape invalidates discard");
            d.discard.onClick.Invoke();
            d.discardCancel.onClick.Invoke();
            Check(!ui.root.HasModal && live.Find(owned.Uid)==owned,"button cancels discard");
            d.discard.onClick.Invoke();
            d.discardAccept.onClick.Invoke();
            Check(duplicate!=null && live.Find(owned.Uid)==null && live.Find(duplicate.Uid)==duplicate &&
                d.Selected==null && !d.discard.interactable,"discard affects one instance");
            d.ResetBag();
            owned=live.Items[0];
            int removed=0;
            void Removed(BagItem item){if(item==owned)removed++;}
            live.ItemRemoved+=Removed;
            try{
                d.OpenSample();
                Start(first);
                evt.position=Point(d.floor);first.OnEndDrag(evt);
                Check(!ui.root.HasModal && !ui.root.Dragging && d.OnGround && !d.trayDiscard.gameObject.activeSelf,"return to shared floor");
                d.Stage.Settle(d.picks);
                var back=d.picks.Single(v=>v.isActiveAndEnabled && v.Item.Uid==owned.Uid);
                var point=back.transform.position;
                Capture("SharedFloor");
                d.skip.onClick.Invoke();
                Check(d.LeavingLoot && removed==0 && d.Model.Items.Count==3 && !d.randomDrop.interactable &&
                    live.Find(owned.Uid)==owned,"leaving warns before changes");
                Capture("LeaveWarning");
                d.discardCancel.onClick.Invoke();
                Check(back.transform.position==point && d.OnGround,"review keeps the drop in place");
                ConfirmReset(ui);
                Check(removed==0 && d.Model.Items.Count==4 && d.Model.Find(owned.Uid)!=null,"restart restores original");
                first.button.onClick.Invoke();
                d.CancelTray();
                Check(removed==0 && live.Find(owned.Uid)==owned,"cancel restores original");
                d.OpenSample();
                var pick=d.picks[4];
                pick.onClick.Invoke();
                grid.Items[4].button.onClick.Invoke();
                Check(pick.isActiveAndEnabled && !ui.root.HasModal && d.Model.Items.Count==4,"pending reward returns to floor");
                first.button.onClick.Invoke();
                d.skip.onClick.Invoke();d.skip.onClick.Invoke();
                Check(d.LeavingLoot && removed==0,"double click cannot bypass warning");
                d.discardAccept.onClick.Invoke();d.discardAccept.onClick.Invoke();
                Check(removed==1 && live.Find(owned.Uid)==null && live.Items.Count==3,"leave only commits once");
            }finally{live.ItemRemoved-=Removed;}
            d.ResetBag();
            var root=ui.root;
            bool muted=root.muted,reduced=root.reduceMotion;
            try{
                root.reduceMotion=false;
                bool sound=!muted && root.volume>0 && root.voice && root.style.sounds.volume>0;
                d.OpenRewards(new[]{d.library.entries[13].item,d.library.entries[24].item},1,null);
                d.TurnOffer(d.picks[0].Item,1);
                Check(!sound || !d.sounds || !d.sounds.turn.gem || d.LastBagSound==d.sounds.turn.gem,"gem turn on the floor");
                d.TurnOffer(d.picks[1].Item,-1);
                Check(!sound || !d.sounds || !d.sounds.turn.consumable || d.LastBagSound==d.sounds.turn.consumable,
                    "glass turn on the floor");
                var draftGem=d.Model.Items[1];
                Start(grid.Items[1]);
                evt.position=Cell(1,2);
                grid.Items[1].OnDrag(evt);
                grid.Items[1].OnEndDrag(evt);
                d.AdvancePresentation(.4f);
                Check(draftGem.Position==new Vector2Int(1,2) && live.Items[1].Position==Vector2Int.right &&
                    d.UndoMove() && draftGem.Position==Vector2Int.right && !d.UndoMove(),"undo affects draft only");
                d.CancelTray();
                Check(!d.UndoMove() && live.Items[1].Position==Vector2Int.right,"undo cannot cross inventory sessions");

                live.ResetGrid(3,2);
                Put(0,0,0);Put(0,2,0);
                int calls=0;
                d.OpenRewards(new[]{d.library.entries[13].item},1,picked=>calls++);
                int initialCues=d.BagSoundCount;
                d.picks[0].onClick.Invoke();
                d.AdvancePresentation(.2f);
                Check(grid.Items[0].Linked && grid.Items[1].Linked && !d.links.Sweeping &&
                    d.BagSoundCount==initialCues+(sound?1:0),"both partners preview silently until contact");
                d.AdvancePresentation(.3f);
                Check(d.links.RisingCount==2 && d.links.MarkerCount==2 && d.BagSoundCount==initialCues+(sound?3:0),
                    "two affected swords, one sound on arrival");
                d.links.Advance(.24f);
                d.AdvancePresentation(.24f);
                Capture("TwinRise");
                CheckLinkPaths(d.links,3);
                d.ConfirmTray();
                d.ConfirmTray();
                Check(calls==1 && live.Items.Count==3 && d.links.PulseCount==1 && d.tray.activeSelf,
                    "one callback and one reward glint during fade");
                d.OpenSample();
                d.AdvancePresentation(.45f);
                Check(d.Sorting && d.tray.activeSelf && d.links.PulseCount==0 && calls==1,
                    "new rewards safely interrupt an outgoing tray");
                d.CancelTray();
                foreach(bool silence in new[]{muted,true}){
                    root.muted=silence;
                    root.reduceMotion=true;
                    int cue=!silence && root.volume>0 && root.voice && root.style.sounds.volume>0?1:0;
                    live.ResetGrid(3,2);
                    Put(0,0,0);Put(0,2,0);
                    d.OpenRewards(new[]{d.library.entries[13].item},1,null);
                    int before=d.BagSoundCount;
                    d.picks[0].onClick.Invoke();
                    Check(d.Model.Items.Count==3 && d.Model.Items.Take(2).All(i=>d.Actions.Bonus(i)>0) &&
                        d.BagSoundCount==before+3*cue,"two links share one cue with reduced motion, muted="+silence);
                    Check(d.links.MarkerCount==2 && !d.links.Sweeping && d.links.RisingCount==0,
                        "reduced motion shows both contacts without moving arrows");
                    d.confirm.onClick.Invoke();
                    Check(!d.Sorting && d.BagSoundCount==before+4*cue,"confirm never repeats the link cue");
                    Check(!d.tray.activeSelf && d.links.PulseCount==0,"reduced motion skips reward fade and glints");
                }
            }finally{
                root.muted=muted;
                root.reduceMotion=reduced;
                d.ResetBag();
            }
        }
    }
}
