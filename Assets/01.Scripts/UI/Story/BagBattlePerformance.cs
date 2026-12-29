using OZGL4.BattleCore;
using UnityEngine;
using static GameLab.UI.BagFeeling;

namespace GameLab.UI
{
    public sealed partial class RunSession
    {
        internal BagStory Conversation=>story;
        internal bool CanSpeakInBattle
        {
            get
            {
                if(!fighting || resolving || inMenu || sequence!=null || battle==null ||
                   battle.Phase!=BattlePhase.PlayerTurn || player.IsDead || Root.CapturesGameInput)return false;
                var hud=battlePanel.battle;
                var banner=hud.turnBanner;
                return !(banner && (banner.ShowingEnemy || banner.WaitingForImpact || banner.opacity && banner.opacity.alpha>.04f))
                    && !(hud.itemCue && hud.itemCue.Presenting) && !(hud.itemTip && hud.itemTip.gameObject.activeInHierarchy);
            }
        }
        // 이미 시작한 짧은 한마디는 평타를 눌러도 끝까지 들린다. 전투 안내와 팝업에는 즉시 양보한다.
        internal bool DuringStrike {
            get {
                if(!fighting || resolving || inMenu || sequence!=null || battle==null || player.IsDead ||
                   battle.Phase!=BattlePhase.PlayerTurn || Root.CapturesGameInput || story?.Hunt!=true)return false;
                var hud=battlePanel.battle;
                var banner=hud.turnBanner;
                return !(banner && (banner.ShowingEnemy || banner.WaitingForImpact)) &&
                    !(hud.itemTip && hud.itemTip.gameObject.activeInHierarchy) &&
                    !(ui.tooltip && ui.tooltip.panel.gameObject.activeInHierarchy);
            }
        }

        internal AudioClip BagSyllable(char c,int step)=>dialogue?dialogue.Syllable(c,step):null;
    }

    public sealed partial class TalkingBag
    {
        internal BagStoryView Direction {get;set;}
        enum Remark { None, Danger, Recovery, Mana, Guard, Strike, Roots, Dragon, Asked }
        Remark remark;
        int fight=-1;
        BagMurmur voice;
        float safeTime,dryTime,waitForRemark;
        bool warned,recovered,spent,opened,asked;
        bool InStoryBattle=>Owner && Owner.Run && Owner.Run.battlePanel.bag==this && Owner.Run.Conversation!=null;

        bool pulseSent, pulseArmed;
        float pulseTime;

        internal void BeginHealthCue(bool alreadyLow)
        {
            pulseArmed = !alreadyLow;
            pulseSent = false;
            pulseTime = 0;
        }

        // 공격과 대사가 끝난 뒤에도 체력이 낮을 때만 전투당 한 번 울린다.
        void CheckHealthCue(float dt)
        {
            var run=Owner ? Owner.Run : null;
            if(!run || !run.battlePanel || run.battlePanel.bag!=this)return;
            if(pulseSent)return;
            if(!Owner.LowHealth){
                pulseArmed=true;
                pulseTime=0;
                return;
            }
            bool takingHit=lastReaction==BagReaction.Hurt && motionTime<.40f;
            bool waitingForLine=InStoryBattle && !warned;
            if(!pulseArmed || takingHit || waitingForLine || !run.CanSpeakInBattle || run.Guiding ||
               Arriving || Poked || aside || Folded || face.Speaking || grid.IsDragging){
                pulseTime=0;
                return;
            }
            pulseTime+=dt;
            if(pulseTime<.24f)return;
            pulseSent=true;
            root.PlayAccent(root.Sounds?.lowPulse,1.06f);
        }

        bool AskInBattle()
        {
            if(!InStoryBattle)return false;
            if(!Folded && !Poked && !aside && !face.Speaking && Owner.Run.CanSpeakInBattle)
                asked=true;
            return true;
        }

        // 저체력과 회복은 실제로 말을 건 순서대로 기억한다. 적 연출 중 상태가 풀리면 지나간 경고는 하지 않는다.
        Remark NextRemark(RunSession run,bool low,bool dry)
        {
            if(low && !warned)return Remark.Danger;
            if(asked)return Remark.Asked;
            if(!low && warned && !recovered)return Remark.Recovery;
            // 마나를 다 쓰고 바로 턴을 넘길 때는 말을 걸지 않는다.
            if(dry && dryTime>=1.12f && !spent && !low && run.FightNumber>=run.Conversation.NextManaFight &&
               run.Floor is not (7 or 15))return Remark.Mana;
            if(!opened && run.combat.Battle.Turn==1 && run.combat.Battle.EnemyHp==run.combat.Battle.EnemyMaxHp){
                if(run.Floor==15)return run.Conversation.Voice=="bread"?Remark.None:Remark.Dragon;
                if(run.Floor==7)return Remark.Roots;
                if(run.FightNumber<run.Conversation.NextPactFight)return Remark.None;
                if(run.Conversation.BattleLoan==1 && run.player.CurrentBlock>0)return Remark.Guard;
                if(run.Conversation.BattleLoan==2 && run.combat.Battle.Pack!=null)return Remark.Strike;
            }
            return Remark.None;
        }

        (string,BagFeeling) BattleLine(Remark next,BagStory story,int number)
        {
            bool second=next==Remark.Mana?(story.ManaRemarks&1)!=0:(number&1)==0;
            if(!story.Read(3)){
                return next switch{
                    Remark.Danger=>("야, 내 끈 잡아. 넘어지겠다.",Worried),
                    Remark.Recovery=>("어휴. 나까지 다 떨렸어.",Relieved),
                    Remark.Mana=>("어? 벌써 다 썼어?",Drained),
                    _=>(story.Gripped?"끈은 살살 잡아 줘.":"세 번. 기억하지?",Tease)
                };
            }
            return next switch{
                Remark.Danger=>(
                    story.Tone(story.Read(6) && !second?"야, 빵 먹으러 가야지.":story.Gripped?"내 끈 잡아. 꽉.":"야, 나 봐. 괜찮아?",
                               second?"한 번만 더 일어나 줘.":"눈 떠 봐. 나 여기 있어.",
                               story.Read(12)?"아직 쓰러지면 안 돼.":second?"힘들지? 손 이리 줘.":"손에 힘 빼. 내가 쥘게."),
                    story.Mood(Worried,Listen,Threat)),
                Remark.Recovery=>(
                    story.Tone(story.Read(6) && !second?"…빵 얘기엔 눈을 뜨네.":"놀랐잖아, 진짜.",
                               "하아…… 진짜 놓칠 뻔했네.","그래. 손에 힘이 좀 도네."),
                    story.Mood(Relieved,Warm,Watch)),
                Remark.Mana=>(
                    story.Tone(second?"탈탈 털어도 안 나와.":"나도 바닥까지 뒤져 봤어.",
                               second?"아직 안 찼어. 잠깐만.":"하나 남았… 아, 단추네.",
                               story.Read(12)?"아직 손가락은 움직여.":second?"더는 안 나와.":"다 썼어. 손에 힘 좀 풀어."),
                    story.Mood(Drained,Listen,Watch)),
                Remark.Guard=>(
                    story.Tone((story.PactSpoken&1)==0?"등은 내가 봐 줄게.":"딱 붙어. 내 안감 두껍잖아.", "엎드려. 내가 막을게.",story.Read(10)?"가만있어. 내가 막을게.":"내 쪽으로 몸 돌려."),
                    story.Mood(Warm,Listen,Watch)),
                Remark.Strike=>(
                    story.Tone("손목 꺾지 마. 같이 쥐자.","한 번만 더 같이 쥐자.",story.Read(12)?"힘 빼. 네 손은 내가 쓸게.":(story.PactSpoken&1)==0?"네 손에 좀 익숙해졌어.":"이번엔 내가 먼저 칠게."),
                    story.Mood(Worried,Listen,Threat)),
                Remark.Roots=>(
                    story.Tone("저 팔 좀 봐. 여기까지 닿겠어.","뒤로 빠져. 저 팔, 여기까지 닿아.","저 녀석도 손에 힘이 잔뜩 들었네."),
                    story.Mood(Worried,Startle,Watch)),
                Remark.Dragon=>(
                    story.Hunt?"눈 감아도 돼. 내가 보고 있어.":"불길만 봐. 뒤는 내가 볼게.",
                    story.Mood(Relieved,Worried,Threat)),
                _=>(
                    story.Tone(story.Read(6)?"엄지는? 꿰맨 데 안 쓸려?":"지도는 잘 넣어 뒀어.",
                               "오른쪽 끈이 거슬리면 말해.",story.Read(12)?"응. 내 목소리 아직 들리지?":"또 손 저려?"),
                    story.Mood(Warm,Listen,Watch))
            };
        }

        void SpeakInBattle(Remark next,BagStory story)
        {
            var (text,acting)=BattleLine(next,story,Owner.Run.FightNumber);
            Comment(text,null);
            if(!aside)return;
            remark=next;
            attitude=acting;
            voice=default;
            expressionTime=0;
            Owner.Run.GiveBagTime(12);
            warned|=next==Remark.Danger;
            recovered|=next==Remark.Recovery;
            if(next==Remark.Mana){
                spent=true;
                if(story.Read(3))story.ManaRemarks++;
                story.NextManaFight=Owner.Run.FightNumber+3;
            }
            if(next is Remark.Guard or Remark.Strike){
                story.NextPactFight=Owner.Run.FightNumber+3;
                story.PactSpoken++;
            }
            opened=true;
            waitForRemark=next==Remark.Danger?3.4f:5.6f;
        }

        BagFeeling attitude;
        // 같은 타격 프레임을 쓴다. 방어와 피격이 연달아 오면 마지막 동작으로 넘어간다.
        BagReaction lastReaction;
        void CombatLook(ref BagPose pose,BagStory story)
        {
            float t=motionTime;
            if(t<0 || t>=.86f || lastReaction is not (BagReaction.Attack or BagReaction.Guard or BagReaction.Hurt))return;
            float settle=Mathf.SmoothStep(0,1,(t-.26f)/.55f);
            float force=1-settle;
            bool protect=story.Voice=="release";
            bool hungry=story.Voice=="hunger";
            bool hit=lastReaction==BagReaction.Hurt;
            bool guard=lastReaction==BagReaction.Guard;
            if(protect && (guard || hit)){
                // 방패를 들자 먼저 안감을 확인하고, 충격이 가시면 다시 적을 본다.
                pose.gaze=Vector2.Lerp(pose.gaze,new Vector2(-.24f,.86f),force);
                pose.lean=-1.35f*force;
                pose.brow=-.65f*force;
                pose.squint=(guard?.79f:.46f)*force;
                pose.smile=-.49f*force;
                pose.blink=BagPose.Blink(t,.21f,.19f);
            }else if(hungry){
                float grin=Mathf.SmoothStep(0,1,(t-.09f)/.18f)*force;
                pose.pupil=-.32f*force;
                pose.wide=.48f*(force-grin);
                pose.squint=.82f*grin;
                pose.smile=.98f*grin;
                pose.rise=-1.87f*grin;
                pose.lean=.84f*grin;
                if(hit)pose.gaze=Vector2.Lerp(pose.gaze,new Vector2(.48f,.75f),force);
            }else if(hit){
                pose.gaze=Vector2.Lerp(pose.gaze,new Vector2(.33f,.9f),force);
                pose.wide=.88f*force;pose.pupil=-.21f*force;
                pose.brow=-.65f*force;pose.smile=-.73f*force;
            }else{
                pose.squint=(guard?.76f:.48f)*force;
                pose.brow=(protect?-.72f:.49f)*force;
                pose.smile=(protect?-.38f:.62f)*force;
                pose.lean=(guard?-1.24f:.95f)*force;
                pose.blink=BagPose.Blink(t,.17f,.115f);
            }
        }

        void BattlePerformance(float dt,bool reduced)
        {
            var run=Owner.Run;
            if(fight!=run.FightNumber){
                EndExpression();
                fight=run.FightNumber;
                warned=recovered=spent=opened=asked=false;
                safeTime=dryTime=waitForRemark=0;
            }
            bool low=Owner.LowHealth;
            bool dry=run.player.MaxMp>0 && run.player.CurrentMp==0;
            bool free=!run.Guiding && !Arriving && !Folded && !grid.IsDragging && run.CanSpeakInBattle;
            safeTime=free?safeTime+dt:0;
            dryTime=free && dry && !aside && !face.Speaking?dryTime+dt:0;
            waitForRemark-=dt;
            bool finish=aside && !Arriving && !Folded && !grid.IsDragging && expressionTime<2.14f && run.DuringStrike;
            if(remark!=Remark.None && (!free && !finish || remark==Remark.Danger && !low ||
                remark==Remark.Mana && (!dry || low) || low && (!warned || remark==Remark.Recovery)))EndExpression();

            // 상태 안내, 조준, 아이템 툴팁이 먼저다. 대기 중이던 말은 현재 상태에서 다시 고른다.
            if(free && !aside && !face.Speaking && !speechAnchor.gameObject.activeSelf &&
                (asked || safeTime>(low || warned && !recovered?.85f:.38f) && (waitForRemark<=0 || low && !warned))){
                var next=NextRemark(run,low,dry);
                if(next!=Remark.None)SpeakInBattle(next,run.Conversation);
            }
            asked=false;
            var pose=new BagPose{gaze=face.Aim()};
            if(aside && remark!=Remark.None){
                expressionTime+=dt;
                if(expressionTime>2.45f && !face.Speaking)EndExpression();
                else{
                    pose=BagActing.Pose(attitude,expressionTime,pose.gaze);
                    if(face.Directed && expressionTime>1.16f)pose.gaze=face.Aim();
                }
            }else if(free && low){
                bool hungry=run.Conversation.Voice=="hunger";
                pose.smile=hungry?.37f:-.43f;
                pose.wide=hungry?0:.36f;
                pose.squint=hungry?.43f:0;
            }
            if(!reduced && !aside && !Folded && !root.CapturesGameInput && run.Route=="battle"){
                // 먼저 장비를 보고, 위협이 가까워지면 플레이어에게 시선을 돌린다.
                if(free && run.Conversation.Hunt && run.Conversation.Read(10) && !face.Directed && !face.Speaking){
                    bool final=run.Conversation.Read(13);
                    float focus=Mathf.SmoothStep(0,1,Mathf.Clamp01((safeTime-1.2f)/.75f));
                    float pulse=BagPose.Blink(safeTime,3.21f,.46f);
                    pose.gaze=Vector2.Lerp(pose.gaze,new Vector2(.04f,.087f),focus*(final?.97f:.58f));
                    pose.pupil-=focus*(final?.29f:.145f);
                    pose.squint+=.21f*focus-.18f*pulse;
                    pose.brow-=.14f*focus;
                    pose.smile+=.21f*focus+.13f*pulse;
                    pose.zip+=.82f*focus+1.5f*pulse;
                }
                CombatLook(ref pose,run.Conversation);
            }
            face.Tick(dt,reduced,pose,aside);
            if(aside && remark!=Remark.None)
                voice.Tick(run,speech.text,speech.maxVisibleCharacters,dt,reduced,.71f,
                    remark==Remark.Danger?face.timing.hurtVoice:face.timing.idleVoice);
        }
    }
}
