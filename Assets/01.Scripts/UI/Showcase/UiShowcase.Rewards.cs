using UnityEngine;
using UnityEngine.InputSystem;

namespace GameLab.UI
{
    public sealed partial class UiShowcase
    {
        VictoryView victory;
        bool advanced;
        // The workbench supplies the win signal. Combat and drop rolls belong to the game.
        public void FinishBattle()
        {
            if(!InBattle || Current=="battle/menu" || root.HasModal)return;
            wins++;
            if(Current=="enemy/final"){Show("result");return;}
            rewardExit=Current switch {"enemy"=>"enemy/final","enemy/elite"=>"map/boss",_=>"map/camp"};
            Show(Current=="enemy/elite"?"reward/elite":"reward",true);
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
                victory.Bind(active.mode=="elite"?"엘리트 전투 승리":"전투 승리",counts,active.experience);
            }
            victory.gameObject.SetActive(true);
            victory.transform.SetAsLastSibling();
            victory.Sample(0,root.reduceMotion);
            root.Play(root.style.sounds.jingle);
        }

        void UpdateRewards(Keyboard keys)
        {
            victory.Sample(clock,root.reduceMotion);
            var pointer=Pointer.current;
            if(clock>.12f && (pointer?.press.wasPressedThisFrame==true ||
                keys?.enterKey.wasPressedThisFrame==true || keys?.spaceKey.wasPressedThisFrame==true ||
                keys?.escapeKey.wasPressedThisFrame==true))advanced=true;
            // Wait for release: never let the gesture that skips the title also take a drop.
            if((advanced || clock>=VictoryView.Duration) && pointer?.press.isPressed!=true)
                ContinueVictory();
        }

        public void ContinueVictory()
        {
            if(!victory)return;
            var result=active;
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
            inventory.OpenEncounter(result.mode=="level",Offer);
        }
    }
}
