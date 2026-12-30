using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace GameLab.UI
{
    public sealed partial class InventoryDesk
    {
        // Model.Changed synchronously refreshes the desk. Only a successful manual move
        // installs a new undo pose after that refresh, including in a temporary arrangement.
        BagItem movedItem,previousPose,swappedItem;
        void RememberMove(BagItem item,BagItem before,string message)
        {
            movedItem=item;
            previousPose=before;
            Note(message+"    ·    Ctrl+Z 되돌리기");
        }
        void Update()
        {
            if(movedItem==null)return;
            var keys=Keyboard.current;
            if(keys!=null && keys.ctrlKey.isPressed && keys.zKey.wasPressedThisFrame)UndoMove();
        }
        public bool UndoMove()
        {
            if(!bound || movedItem==null || Expanding || committing || choosingDiscard ||
                Show.root.CapturesGameInput || (Show.currentPanel.search && Show.currentPanel.search.isFocused))return false;
            var item=movedItem;
            if(Model.Find(item.Uid)!=item)return false;
            if(swappedItem!=null ? !Model.TrySwap(item,previousPose,swappedItem) : !Model.TryMoveAs(item,previousPose))return false;
            PlaceSound(item,false);
            Note("이전 자리와 방향으로 되돌렸습니다.");
            return true;
        }

        float lastTurn=-1;
        ItemCategory lastMaterial;
        void TurnSound(BagItem item)
        {
            float now=Time.unscaledTime;
            var category=item.Record.category;
            if(lastMaterial==category && now-lastTurn<.055f)return;
            lastTurn=now;
            lastMaterial=category;
            PlayBag(sounds?sounds.turn.For(category):null,Show.root.style.sounds.select,category==ItemCategory.Consumable?1.17f:1f);
        }

        // Scale artwork only. Hit boxes, drag offsets and the shape used by the grid stay fixed.
        readonly List<(RectTransform art,Vector3 scale,float delay,float depth)> accents=new();
        float elapsed;
        const float Beat=.094f;
        void ResetFeedback()
        {
            movedItem=previousPose=swappedItem=null;
            EndAccents();
        }
        void EndAccents()
        {
            foreach(var a in accents)if(a.art)a.art.localScale=a.scale;
            accents.Clear();
            elapsed=0;
            if(links)links.ClearPulses();
        }
        void Accent(RectTransform art,float delay,float depth)
        {
            accents.Add((art,art.localScale,delay,depth));
            art.localScale*=1-depth;
        }
        void Settle(BagItem item)
        {
            if(Show.root.reduceMotion)return;
            foreach(var view in Grid.Items){
                if(!view.gameObject.activeSelf || view.entry.source!=item)continue;
                Accent(view.icon.rectTransform,0,.065f);
                break;
            }
        }
        void RevealCells(List<Vector2Int> opened)
        {
            if(Show.root.reduceMotion)return;
            for(int i=0;i<opened.Count;i++){
                var tile=Grid.TileAt(opened[i]);
                if(!tile)continue;
                // Let the gleam lead the material as each new cell settles.
                links.Pulse(tile.rectTransform,Grid.CellStep,i*Beat,true);
                Accent(tile.rectTransform,i*Beat+.035f,.085f);
            }
        }

        CanvasGroup oldTray,newControls;
        Image fadingFloor;
        float fadeTime;
        bool fading;
        void RevealRewards(int count)
        {
            // The transaction and callback are already independent of the fading view.
            if(!tray.TryGetComponent(out oldTray))oldTray=tray.AddComponent<CanvasGroup>();
            if(!controls.TryGetComponent(out newControls))newControls=controls.AddComponent<CanvasGroup>();
            // Keep the outgoing ground behind the bag while the two panels exchange focus.
            var room=Show.currentPanel.Find("room_journey_0").graphic;
            if(!fadingFloor){
                fadingFloor=new GameObject("Reward fade",typeof(RectTransform),typeof(Image),typeof(UiBackdrop)).GetComponent<Image>();
                fadingFloor.raycastTarget=false;
                var r=fadingFloor.rectTransform;
                r.SetParent(room.rectTransform,false);
                r.anchorMin=Vector2.zero;
                r.anchorMax=Vector2.one;
                r.offsetMin=r.offsetMax=Vector2.zero;
            }
            fadingFloor.sprite=ground;
            fadingFloor.color=room.color;
            fadingFloor.preserveAspect=room.preserveAspect;
            fadingFloor.gameObject.SetActive(true);
            room.overrideSprite=null;
            oldTray.interactable=oldTray.blocksRaycasts=false;
            newControls.alpha=0;
            newControls.blocksRaycasts=false;
            fadeTime=0;
            fading=true;
            int start=Live.Items.Count-count;
            for(int i=start;i<Live.Items.Count;i++){
                float delay=.04f+Mathf.Min(i-start,5)*.055f;
                Accent(Grid.Items[i].icon.rectTransform,delay,.05f);
                foreach(var cell in Live.Items[i].OccupiedCells()){
                    var tile=Grid.TileAt(cell);
                    if(tile)links.Pulse(tile.rectTransform,Grid.CellStep,delay,false);
                }
            }
        }
        void HideTray()
        {
            tray.SetActive(false);
            Show.currentPanel.Find("room_journey_0").graphic.overrideSprite=null;
            Show.currentPanel.Find("panel_j-header_0").texts[1].text="가방 배치";
        }
        void FinishRewardFade()
        {
            if(!fading)return;
            fading=false;
            if(tray.activeSelf)HideTray();
            fadingFloor.gameObject.SetActive(false);
            oldTray.alpha=newControls.alpha=1;
            oldTray.interactable=oldTray.blocksRaycasts=newControls.blocksRaycasts=true;
        }
        void AdvanceFeedback(float dt)
        {
            if(Show.root.reduceMotion){
                if(accents.Count>0)EndAccents();
                FinishRewardFade();
                return;
            }
            if(fading){
                fadeTime+=dt;
                oldTray.alpha=1-Mathf.SmoothStep(0,1,fadeTime/.18f);
                fadingFloor.canvasRenderer.SetAlpha(1-Mathf.SmoothStep(0,1,fadeTime/.27f));
                if(fadeTime>=.18f && tray.activeSelf){
                    HideTray();
                    newControls.blocksRaycasts=true;
                }
                newControls.alpha=Mathf.SmoothStep(0,1,(fadeTime-.13f)/.17f);
                if(fadeTime>=.3f)FinishRewardFade();
            }
            if(accents.Count==0)return;
            elapsed+=dt;
            for(int i=accents.Count-1;i>=0;i--){
                var a=accents[i];
                float t=elapsed-a.delay;
                if(t<0)continue;
                if(t>=.21f){
                    a.art.localScale=a.scale;
                    accents.RemoveAt(i);
                    continue;
                }
                float offset=t<.085f?Mathf.SmoothStep(-1,.36f,t/.085f):Mathf.SmoothStep(.36f,0,(t-.085f)/.125f);
                a.art.localScale=a.scale*(1+a.depth*offset);
            }
        }
    }
}
