using UnityEngine;

namespace GameLab.UI
{
    // 전류로 이어지는 무기마다 캐릭터가 그 적에게 다가가 공격하게 하고, 피해 표시를 실제로 닿는 순간에 맞춘다.
    public sealed partial class BattleItemCue
    {
        // 무기 하나의 공격 동작을 시작한다. 동작을 시작하지 못하면 false 를 돌려준다.
        internal delegate bool StrikeStarter(BagItem item,int slot,System.Action onContact);

        PlayerBattlePresenter striker;
        StrikeStarter startStrike;
        // 다음에 등록할 장비가 노리는 적의 slot
        int strikeSlot=-1;
        // 공격 동작을 기다리는 동안 전류를 붙잡아 두는 시각. 이 시각이 지나야 다음 장비로 빛이 흐른다.
        float flowAt;
        bool flowing;
        // 지금 연쇄의 두 번째 이후 공격 동작을 재생 중인지
        bool chainSwing;
        // 지금 공격이 닿을 때 점화 효과를 보여 줄지
        bool strikeFire;

        internal void BindStrikes(PlayerBattlePresenter actor,StrikeStarter starter)
        {
            striker=actor;
            startStrike=starter;
        }

        internal void StrikeAt(int slot)=>strikeSlot=slot;

        // 캐릭터가 직접 다가가 공격해야 하는 장비인지 확인한다. 방어구와 소모품은 가방 연출만 재생한다.
        bool NeedsMotion(BagItem item,int slot)=>striker && startStrike!=null && striker.RepeatsStrikes &&
            slot>=0 && item.Record.category==ItemCategory.Weapon;

        // 아직 시작하지 않은 공격이 연쇄에 남아 있는지 확인한다.
        internal bool HasPendingStrike
        {
            get
            {
                if(!isActiveAndEnabled)return false;
                foreach(var next in chain)if(NeedsMotion(next.item,next.slot))return true;
                return false;
            }
        }

        // 연쇄 공격이 남아 있거나 마지막 공격에서 돌아오는 중인지 확인한다.
        internal bool Striking=>HasPendingStrike || isActiveAndEnabled && chainSwing && striker && striker.IsPlayingAction;

        // 지금 판정하는 장비가 바로 닿지 않고 연쇄 차례를 기다리는지 확인한다.
        internal bool NextStrikeWaits=>isActiveAndEnabled && striker && striker.RepeatsStrikes &&
            chainHead!=null && chainFrame==Time.frameCount && pulseContactFrame!=Time.frameCount;

        // 앞선 공격에서 돌아올 때까지 전류를 붙잡는다. 캐릭터가 제자리에 서는 순간 빛이 다음 무기에 닿는다.
        bool HoldFlow(float flow)
        {
            if(flowing)return false;
            // 공격 동작은 게임 배속을 따르고 가방 연출은 실제 시간을 따른다.
            float wait=striker.ActionRemaining/Mathf.Max(.01f,Time.timeScale);
            if(!reduced && wait>flow)
            {
                // 한 프레임이 길어도 빛이 먼저 새어 나가지 않게 넉넉히 미뤄 둔다.
                flowAt=elapsed+1;
                return true;
            }
            // 붙잡고 있었다면 지금부터 빛이 흐른다.
            flowAt=Mathf.Min(flowAt,elapsed);
            return false;
        }

        // 무기가 적에게 닿는 순간 아이콘의 타격과 피해, 남은 마나 숫자를 함께 보여 준다.
        void LandStrike(BagItem item)
        {
            if(!swinging || chainHead==null || entry?.source!=item)return;
            swinging=null;
            if(consumedEcho>0)Indicators?.Spend(item,consumedEcho,0);
            if(strikeFire)Ignite();
            elapsed=ContactAt;
            PlayDue(elapsed);
            Land();
        }
    }
}
