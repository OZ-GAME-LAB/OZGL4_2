using UnityEngine;

namespace GameLab.UI
{
    internal sealed partial class BattleGuide
    {
        readonly RectTransform slot,tip;
        readonly UiRoot root;
        const float MaxGrowth=.28f;
        const float BagLift=7;

        readonly Vector2 slotHome;
        readonly Vector3 slotScale;
        readonly BattleItemTip forecast;
        readonly Quaternion homeRotation;
        float focus,velocity,quietUntil;
        bool engaging;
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
            // 무기 교대 표시는 실제 보석 연계와 호버 표시가 우선이다.
            status.bagStatus.PreviewChain(show && !presenting && !inspecting);
            PreviewLinks(inspecting);
            if(!tip)return;
            bool active=inspecting && status.ItemTips;
            if (tip.gameObject.activeSelf!=active)
            {
                tip.gameObject.SetActive(active);
                if(active)tip.SetAsLastSibling();
            }
            if (!active)return;
            Texture pair=null;
            if(inspected.source?.Record.id==11034){
                foreach(var view in grid.Items)
                    if(view.isActiveAndEnabled && view.entry?.source==inspected.source && view.parts){
                        pair=view.parts.DiceImage;
                        break;
                    }
            }
            forecast.ShowDice(pair);
            if (root && root.TooltipAtPointer)
            {
                var anchor=(RectTransform)grid.transform;
                foreach (var view in grid.Items)
                    if (view.isActiveAndEnabled && view.entry==inspected)
                    {
                        anchor=(RectTransform)view.transform;
                        break;
                    }
                forecast.PlaceNearItem(anchor);
                return;
            }
            // The left shrine and the flowering totem share the normal item
            // tooltip lane. Keep their last turn and break reward in view.
            var turn = source?.ItemTarget.Boss;
            RectTransform reward = turn != null && (turn.Bloom || turn.Move == OZGL4.Monsters.BossMove.Altar)
                && turn.Alive(1) && status.plates.Length > 1 ? status.plates[1] : null;
            var mana = status.panel.bag.mana;
            forecast.PlaceBesideBag((RectTransform)grid.transform,status.panel.bag.speechAnchor,reward,
                mana ? mana.transform as RectTransform : null);
        }

        void RestoreGuide()
        {
            if(slot){slot.anchoredPosition=slotHome;slot.localScale=slotScale;slot.localRotation=homeRotation;}
            if(tip)tip.gameObject.SetActive(false);
        }
    }
}
