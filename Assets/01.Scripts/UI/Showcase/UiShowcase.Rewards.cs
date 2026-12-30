using UnityEngine;
using UnityEngine.InputSystem;

namespace GameLab.UI
{
    public sealed partial class UiShowcase
    {
        VictoryView victory;
        bool advanced;
        float levelStart;
        bool ShowingLevel => victory && victory.levelUp && victory.levelUp.gameObject.activeSelf;
        // The workbench supplies the win signal. Combat and drop rolls belong to the game.
        public void FinishBattle()
        {
            if(!InBattle || Current=="battle/menu" || root.HasModal)return;
            wins++;
            if(Current=="enemy/final"){Show("result");return;}
            rewardExit=Current switch {"enemy"=>"enemy/final","enemy/elite"=>"map/boss",_=>"map/camp"};
            Show(Current switch {"enemy"=>"reward/boss","enemy/elite"=>"reward/elite",_=>"reward"},true);
        }

        void BeginVictory()
        {
            if(arena)arena.ShowClearedArena(useArena);
            victory=currentPanel.GetComponentInChildren<VictoryView>(true);
            if(!victory)return;
            advanced=false;
            if(Run)Run.PresentVictory(victory);
            else{
                var counts=Vector3Int.zero;
                counts[UiRehearsal.ChestGrade(active)-1]=1;
                if(active.mode=="boss"){
                    // 직접 고른 예시는 매번 같은 체력에서 시작하고, 전투에서 넘어오면 현재 체력을 잇는다.
                    const int maxHp=48;
                    int before=PreviousScreen=="enemy"?previewHP:maxHp/4;
                    var health=OZGL4.BattleCore.BattleRewards.RecoveryFor(before,maxHp);
                    victory.Bind("중간 보스 격파",counts,active.experience,root,0,false,health);
                    previewHP=health.Before+health.Gain;
                }else victory.Bind(active.mode=="elite"?"엘리트 전투 승리":"전투 승리",counts,active.experience);
            }
            victory.gameObject.SetActive(true);
            victory.transform.SetAsLastSibling();
            victory.Sample(0,root.reduceMotion);
            root.Play(root.style.sounds.jingle);
        }

        void UpdateRewards(Keyboard keys)
        {
            if(ShowingLevel){
                if(FinishLevelUp())ContinueVictory();
                return;
            }
            victory.Sample(clock,root.reduceMotion);
            var pointer=Pointer.current;
            if(clock>.12f && (pointer?.press.wasPressedThisFrame==true ||
                keys?.enterKey.wasPressedThisFrame==true || keys?.spaceKey.wasPressedThisFrame==true ||
                keys?.escapeKey.wasPressedThisFrame==true))advanced=true;
            // Wait for release: never let the gesture that skips the title also take a drop.
            if((advanced || clock>=VictoryView.Duration) && pointer?.press.isPressed!=true)
                ContinueVictory();
        }

        // 경험치 정산 직후 실제로 늘어난 값만 표시
        internal bool BeginLevelUp(int before,int pending,int manaGain)
        {
            if(testLevel.Level<=before || !victory || !victory.levelUp)return false;
            levelStart=clock;
            advanced=false;
            victory.levelUp.Begin(before,testLevel.Level,testBag.Inventory.PendingCells-pending,manaGain);
            victory.SampleLevel(0,root);
            return true;
        }

        internal bool FinishLevelUp()
        {
            if(!ShowingLevel)return false;
            float t=clock-levelStart;
            victory.SampleLevel(t,root);
            var pointer=Pointer.current;
            var keys=Keyboard.current;
            if(t>=(root.reduceMotion?.35f:1.12f) && (pointer?.press.wasPressedThisFrame==true ||
               keys?.enterKey.wasPressedThisFrame==true || keys?.spaceKey.wasPressedThisFrame==true ||
               keys?.escapeKey.wasPressedThisFrame==true))advanced=true;
            return (advanced || t>=(root.reduceMotion?1.65f:LevelUpView.Duration)) && pointer?.press.isPressed!=true;
        }

        public void ContinueVictory()
        {
            if(!victory || Run)return;
            var result=active;
            if(result.mode=="level" && !ShowingLevel){
                if(inventory.Target==null)inventory.SeedPreview(this);
                var bag=testBag.Inventory;
                if(!bag.IsExpanding && !testLevel.IsMaxLevel && bag.OpenCount<InventoryDesk.MaxSlots){
                    int before=testLevel.Level, cells=bag.PendingCells;
                    testLevel.AddExp(testLevel.ExpToNext-testLevel.Exp);
                    if(BeginLevelUp(before,cells,0))return;
                }
            }
            string destination=rewardExit;
            rewardExit="map/camp";
            bool collected=false;
            void Complete(){
                Loot?.EndOpening();
                ApplyRewardPreview(result,collected);
                if(destination=="enemy/final")finalApproach=true;
                Show(finalApproach?"map/boss":destination);
            }
            victory=null;
            Show(result.mode=="full"?"bag/full":"bag");
            if(result.mode=="full"){
                var model=inventory.Model;
                var fill=inventory.library.entries[24].item;
                while(model.UsedCount<model.OpenCount && model.TryAdd(fill,out _)){}
            }
            void Offer()
            {
                if(result.drops==null || result.drops.Length==0){Complete();return;}
                bool opened=inventory.OpenRewards(result.drops,result.drops.Length,picked=>{
                    Record(UiIntent.Reward,string.Join(",",picked));
                    Complete();
                });
                if(opened && rehearsal){
                    rehearsal.PreviewLoot(this,result,amount=>{collected=true;gold+=amount;},()=>gold);
                }
            }
            inventory.OpenEncounter(false,Offer);
        }
    }
}
