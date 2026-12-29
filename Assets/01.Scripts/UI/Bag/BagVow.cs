using System.Collections;
using Dungeon;
using OZGL4.BattleCore;
using UnityEngine;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    public sealed partial class TalkingBag
    {
        VowSeam seam;
        internal bool Stitched=>worn?.sewn==true;
        static readonly int Dusk=Shader.PropertyToID("_Dusk");

        void FitSeam()
        {
            SetGap(0);
            if(!Stitched){
                if(seam)seam.enabled=false;
                return;
            }
            // 다른 화면의 가방에도 같은 실밥이 남는다. 지퍼 애니메이션과 말풍선은 여기서 끊는다.
            Say("",true);
            face.ShowMeal(default,0);
            ShowSeam();
        }

        internal void ShowSeam(float count=VowSeam.Count,float strain=0,float cut=0,
            float life=1,float dye=1,bool needle=false)
        {
            if(!seam){
                var go=new GameObject("Vow stitches",typeof(RectTransform),typeof(CanvasRenderer),typeof(VowSeam));
                seam=go.GetComponent<VowSeam>();
                seam.raycastTarget=false;
                var rt=seam.rectTransform;
                rt.SetParent(face.jaw.rectTransform,false);
                rt.anchorMin=Vector2.zero;rt.anchorMax=Vector2.one;
                rt.offsetMin=rt.offsetMax=Vector2.zero;
            }
            if(!seam.enabled)seam.enabled=true;
            seam.Set(count,strain,cut,life,needle);
            if(Stitched && worn.hide && Abs(worn.hide.GetFloat(Dusk)-dye)>.0001f)worn.hide.SetFloat(Dusk,dye);
        }

        internal void SetGap(float value)
        {
            if(seam)seam.SetGap(value);
        }

        internal void ResetSeam()
        {
            SetGap(0);
            if(Stitched)ShowSeam();
            else if(seam)seam.enabled=false;
        }

        void QuietWatch(float dt,bool reduced)
        {
            var pose=new BagPose{gaze=face.Aim(),brow=-.24f,squint=.24f};
            float strain=0;
            if(InStoryBattle){
                var run=Owner.Run;
                if(!Folded && !reduced && run.Route=="battle"){
                    CombatLook(ref pose,run.Conversation);
                    if(run.IsLastVowFight){
                        float effort=run.DuringVowHit;
                        strain=.12f+.08f*Sin(time*2.3f)+.68f*effort;
                        pose.squint+=effort*.16f;
                        pose.brow-=effort*.32f;
                    }
                }
            }else if(!face.Directed && !Folded){
                pose.gaze=Vector2.Lerp(pose.gaze,new Vector2(.07f,.63f),.45f);
            }
            if(replyBlink>0){
                replyBlink=Max(0,replyBlink-dt);
                if(!reduced)pose.blink=BagPose.Blink(.48f-replyBlink,0,.48f);
            }
            pose.smile=pose.mouth=pose.zip=0;
            face.Tick(dt,reduced,pose,replyBlink>0);
            if(seam)seam.Set(VowSeam.Count,strain,0,1);
        }
    }

    public sealed partial class RunSession
    {
        AudioClip sleeveFirst,sleeveSecond;
        BagStory warnedJourney;
        float lastVowHit=-100;
        bool warnedFight;
        internal bool IsLastVowFight=>story?.MouthSewn==true && map.Current?.Type==NodeType.FinalBoss;
        internal float DuringVowHit=>1-SmoothStep(0,1,(Time.unscaledTime-lastVowHit)/1.12f);

        // 7층을 지난 동행의 실제 위험한 공격과, 입을 꿰맨 뒤 마지막 보스 때만 한 번씩.
        // 전투의 판정에는 관여하지 않는다. 코어가 결정한 공격을 화면에 올리는 시점이다.
        void ListenForStrike()
        {
            warnedFight=false;lastVowHit=-100;
            if(story==null || story.Middle!="bread1" || !story.Read(7) ||
                (!IsLastVowFight && (story.Final!=null || story==warnedJourney)))return;
            if(!sleeveFirst)sleeveFirst=Resources.Load<AudioClip>("GameLab/StoryMix/Tug");
            if(!sleeveSecond)sleeveSecond=Resources.Load<AudioClip>("GameLab/StoryMix/Reply");
            battle.EnemyActed+=WarnBeforeStrike;
        }

        void WarnBeforeStrike(EnemyTurnStep step)
        {
            if(!fighting || !isActiveAndEnabled || !battlePanel.bag || step.PlayerDamage<=0)return;
            lastVowHit=Time.unscaledTime;
            if(warnedFight || (!IsLastVowFight && (step.PlayerDamage*5<player.MaxHp &&
                player.CurrentHp*3>player.MaxHp)))return;
            warnedFight=true;
            warnedJourney=story;
            battlePanel.bag.face.Look(new Vector2(.68f,-.28f),.72f);
            if(sleeveFirst && sleeveSecond)StartCoroutine(SleeveReply(battle));
        }

        IEnumerator SleeveReply(BattleController source)
        {
            Root.PlayAccent(sleeveFirst,.245f);
            yield return new WaitForSecondsRealtime(.36f);
            if(isActiveAndEnabled && source==battle && Route=="battle" && !inMenu)
                Root.PlayAccent(sleeveSecond,.213f);
        }
    }
}
