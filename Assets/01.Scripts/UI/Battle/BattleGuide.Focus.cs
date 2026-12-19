using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace GameLab.UI
{
    internal sealed partial class BattleGuide
    {
        readonly RectTransform slot, readout, tip;
        readonly UiRoot root;
        readonly UiWidget hero;
        readonly Vector2 heroHome;
        readonly BattleRibbon ribbon;
        const float MaxGrowth=.28f;
        const float BagLift=7;

        BattleRibbon SetBattleRow(UiWidget card)
        {
            hero.anchor.anchoredPosition=heroHome+new Vector2(58,-13);
            for(int i=0;i<5;i++)
            {
                var anchor=hero.texts[i].rectTransform;
                anchor.anchoredPosition=new Vector2(anchor.anchoredPosition.x,i<2?-13:-57);
            }
            card.graphic.enabled=false;
            card.anchor.anchoredPosition=hero.anchor.anchoredPosition+new Vector2(514,-3);
            UiWidget.Place(fixedIcon.rectTransform,new Rect(39,12,28,28));
            HudLayout.Line(fixedText[0],77,26,180,21,min:16);
            HudLayout.Line(fixedText[1],241,26,56,25,TextAlignmentOptions.MidlineRight,18);
            HudLayout.Line(fixedText[2],301,26,24,19,TextAlignmentOptions.Midline);
            HudLayout.Line(fixedText[3],308,26,126,25,TextAlignmentOptions.MidlineRight);
            HudLayout.Line(fixedText[4],43,66,204,18.7f,min:14);
            HudLayout.Line(fixedText[5],43,106,204,18.7f,min:14);
            HudLayout.Line(fixedText[6],254,66,180,18.7f,TextAlignmentOptions.MidlineRight,14);
            HudLayout.Line(fixedText[7],254,106,180,18.7f,TextAlignmentOptions.MidlineRight,14);
            fixedText[6].color=Quiet;
            return BattleRibbon.Attach(hero,card);
        }
        readonly Vector2 slotHome, readoutHome;
        readonly Vector3 slotScale;
        readonly BattleItemTip forecast;
        readonly Quaternion homeRotation;
        readonly Canvas canvas;
        float focus,velocity,quietUntil;
        bool engaging;
        bool drawingTip;
        bool PlayerReady => battle.Phase==OZGL4.BattleCore.BattlePhase.PlayerTurn && !battle.Finished &&
            !(status.turnBanner && status.turnBanner.ShowingEnemy) && !showingResult;

        void Spring(bool ready)
        {
            float goal=ready?1:0;
            if(root && root.reduceMotion)
            {
                focus=goal;
                velocity=0;
                engaging=ready;
            }
            if (engaging!=ready)
            {
                engaging=ready;
                if(!status.panel.bag.Arriving && !status.panel.bag.Folded)
                    status.panel.bag.React(ready?BagReaction.Open:BagReaction.Close,false);
            }
            float dt=Mathf.Min(.05f,Time.unscaledDeltaTime);
            float rate=ready?8.8f:11.5f;
            float freq=ready?13f:15f;
            float decay=Mathf.Exp(-dt*rate),c=Mathf.Cos(freq*dt),s=Mathf.Sin(freq*dt);
            float delta=focus-goal, b=(velocity+rate*delta)/freq;
            float offset=decay*(delta*c+b*s);
            velocity=decay*freq*(b*c-delta*s)-rate*offset;
            focus=goal+offset;
            if(Mathf.Abs(offset)<.0006f && Mathf.Abs(velocity)<.01f){focus=goal;velocity=0;}

            float height=slot.rect.height*slotScale.y;
            float available=((RectTransform)slot.parent).rect.height+slotHome.y+BagLift-36;
            float extra=Mathf.Clamp((available/height-1)/1.13f,0,MaxGrowth);
            float stretch=extra*focus;
            float swing=extra*velocity;
            var turn=Quaternion.Euler(0,0,-.94f*swing);
            var center=new Vector3(slot.rect.center.x*slotScale.x,slot.rect.center.y*slotScale.y)*(1+stretch);
            slot.localRotation=homeRotation*turn;
            slot.localScale=new Vector3(slotScale.x*(1+stretch),slotScale.y*(1+stretch),slotScale.z);
            slot.anchoredPosition=slotHome+(Vector2)(center-turn*center)
                +new Vector2(-slot.rect.width*slotScale.x*stretch*.50f,BagLift*focus+3.3f*swing);
        }

        void PositionGuide(bool presenting)
        {
            bool show=PlayerReady && grid && !status.panel.bag.Folded && !status.panel.bag.Arriving;
            if (slot) Spring(show);
            bool inspecting=show && !presenting && Time.unscaledTime>=quietUntil && inspected?.definition &&
                (!root || (!root.HasModal && !root.IsBlocked));
            PreviewHealth(inspecting,presenting);
            PreviewLinks(inspecting);
            if(!tip)return;
            bool active=inspecting && status.ItemTips;
            if (tip.gameObject.activeSelf!=active)
            {
                tip.gameObject.SetActive(active);
                if(active)tip.SetAsLastSibling();
            }
            if (!active)return;
            var area=(RectTransform)tip.parent;
            var camera=canvas && canvas.renderMode!=RenderMode.ScreenSpaceOverlay?canvas.worldCamera:null;
            Vector2 cursor=Mouse.current?.position.ReadValue()??Vector2.zero;
            if(!RectTransformUtility.ScreenPointToLocalPointInRectangle(area,cursor,camera,out var point))return;
            if (!RectTransformUtility.RectangleContainsScreenPoint(slot,cursor,camera))
            {
                foreach(var view in grid.Items)
                    if(view.isActiveAndEnabled && view.entry.source==inspected.source)
                    {
                        point=area.InverseTransformPoint(view.icon.transform.position);
                        break;
                    }
            }
            var half=tip.rect.size*.5f;
            var bounds=area.rect;
            const float dx=20, dy=16, inset=12;
            float x=point.x+dx+half.x;
            float y=point.y+dy+half.y;
            if (x+half.x>bounds.xMax-inset) x=point.x-dx-half.x;
            if (y+half.y>bounds.yMax-inset) y=point.y-dy-half.y;
            if(ProtectGrid)
            {
                var cells=grid.content;
                float edge=area.InverseTransformPoint(cells.TransformPoint(new Vector2(cells.rect.xMax,cells.rect.center.y))).x;
                x=Mathf.Max(x,edge+half.x+14);
            }
            x=Mathf.Clamp(x,bounds.xMin+half.x+inset,bounds.xMax-half.x-inset);
            y=Mathf.Clamp(y,bounds.yMin+half.y+inset,bounds.yMax-half.y-inset);
            tip.localPosition=new Vector3(x,y,0);
        }

        void RestoreGuide()
        {
            if(slot){slot.anchoredPosition=slotHome;slot.localScale=slotScale;slot.localRotation=homeRotation;}
            if(readout)
            {
                readout.anchoredPosition=readoutHome;
                status.panel.Find("hud_readout_0").graphic.enabled=true;
            }
            if(hero.anchor)
            {
                hero.anchor.anchoredPosition=heroHome;
                HudLayout.Traveller(hero.texts);
            }
            if(ribbon){ribbon.enabled=false;Object.Destroy(ribbon.gameObject);}
            if(tip)tip.gameObject.SetActive(false);
        }
    }
}
