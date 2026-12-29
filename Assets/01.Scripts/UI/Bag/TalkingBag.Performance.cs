using UnityEngine;
using UnityEngine.InputSystem;

namespace GameLab.UI
{
    public sealed partial class TalkingBag
    {
        internal UiShowcase Owner { get; set; }
        public BagExpression Expression { get; private set; }
        const float QuietSeconds=8f;
        float expressionTime,quiet,dragTime,sincePlaced;
        bool quietSpent,empty,hurt,rare,aside,spoken,wasOpening;
        Vector2 placedAt,lastPointer,previousSize,previousPosition;
        float emptyAgain,hurtAgain;
        float lastTouch,battleSpeech;
        float mealTime;
        string lastMealLine;
        int pokes;
        bool Poked=>Expression is BagExpression.Flinch or BagExpression.Protest or BagExpression.Sulk;

        void TouchFace()
        {
            if(!root || root.CapturesGameInput || Arriving || Owner && Owner.Loot?.Opening==true)return;
            if(InEndlessBattle && QuietSkin){AnswerInBattle();return;}
            if(Stitched){if(!Folded)face.Look(new Vector2(0,.83f),.48f);return;}
            var cursor=Pointer.current;
            if(!Owner || Owner.active?.screen=="dialogue" || Folded || cursor==null ||
               !cursor.press.wasReleasedThisFrame || !face.HitsEye(cursor.position.ReadValue())){
                if(AskInBattle())return;
                Requested?.Invoke("talk");
                return;
            }
            float now=Time.unscaledTime;
            if(pokes>0 && (now-lastTouch<.14f || Expression==BagExpression.Sulk && expressionTime<1.55f))return;
            pokes=now-lastTouch>3.6f?1:Mathf.Min(3,pokes+1);
            lastTouch=now;
            sincePlaced=10;
            Say("",true);
            BeginExpression(pokes==1?BagExpression.Flinch:pokes==2?BagExpression.Protest:BagExpression.Sulk);
            root.Play(root.Feedback.blink ? root.Feedback.blink : face.timing.blink);
        }

#if UNITY_EDITOR
        public void PreviewExpression(BagExpression value)
        {
            if (!Owner || Owner.Run || !isActiveAndEnabled || root.reduceMotion) return;
            EndExpression();
            Say("",true);
            sincePlaced=10;
            BeginExpression(value);
            preview=true;
        }
#endif
        bool preview;

        void ResetPerformance()
        {
            EndExpression();
            lastMealLine=null;
            replyBlink=0;
            if(battleSpeech>0){Say("",true);battleSpeech=0;}
            face.ResetPose();
            quiet=dragTime=0;
            sincePlaced=10;
            quietSpent=empty=hurt=rare=wasOpening=false;
            pokes=0;
            lastPointer=Pointer.current?.position.ReadValue()??Vector2.zero;
        }

        // 확정된 배치만 반응. 미리보기 취소나 거래 거절 제외
        internal void Received(BagItem item)
        {
            if(item==null || !isActiveAndEnabled || !root || root.reduceMotion)return;
            foreach(var view in grid.Items){
                if(!view.isActiveAndEnabled || view.entry.source!=item)continue;
                placedAt=face.FollowItem(view.icon.transform.position);
                sincePlaced=0;
                rare=(int)item.Record.tier>=2;
                break;
            }
        }

        void BeginExpression(BagExpression value)
        {
            EndExpression();
            quiet=expressionTime=0;
            spoken=false;
            Expression=value;
        }

        void EndExpression()
        {
            treasure=null;
            mealTime=0;
            JourneySpeaking=false;
            remark=Remark.None;
            Expression=BagExpression.None;
            preview=false;
            if(!aside)return;
            aside=false;
            speechAnchor.sizeDelta=previousSize;
            speechAnchor.anchoredPosition=previousPosition;
            speechAnchor.gameObject.SetActive(false);
            face.Say("",speech,true);
        }

        internal void MealComment(string text)
        {
            if(aside || Expression!=BagExpression.None || text==lastMealLine || Direction && Direction.Busy)return;
            Comment(text,null);
            if(!aside)return;
            lastMealLine=text;
            mealTime=1.8f;
        }

        // 같은 전투 패널을 다시 써도 순서를 이어 간다. 표시를 건너뛴 말은 세지 않는다.
        int emptyLines,hurtLines,idleLines,answers;
        BagLook lastBattleLook;
        float replyBlink;
        bool InEndlessBattle=>Owner && Owner.Run && Owner.Run.battlePanel && Owner.Run.battlePanel.bag==this && Owner.Run.Endless;
        BagLook BattleLook=>runGear ? runGear.look : null;
        (BagBattleLines voice,string first) battleLines=BagBattleLines.For(null);
        bool QuietSkin=>BattleVoice().voice==null || Stitched;

        (BagBattleLines voice,string first) BattleVoice()
        {
            var look=BattleLook;
            if(look!=lastBattleLook){
                lastBattleLook=look;
                battleLines=BagBattleLines.For(look);
                emptyLines=hurtLines=idleLines=answers=0;
            }
            return battleLines;
        }

        internal void AnswerInBattle()
        {
            if(!InEndlessBattle){Say("다음엔 뭘 꺼낼까?");return;}
            if(Folded || Arriving || Poked || face.Speaking || speechAnchor.gameObject.activeSelf ||
               !Owner.Run.CanSpeakInBattle)return;
            if(QuietSkin){
                if(root.reduceMotion)return;
                if(Stitched || BattleLook?.id=="release"){
                    face.Look(new Vector2(0,.83f),.48f);
                    replyBlink=.48f;
                }else if(runGear)runGear.Tug(.32f);
                return;
            }
            var (voice,first)=BattleVoice();
            Say(voice.Reply(answers++,first));
        }

        string BattleAside(string line)
        {
            var (voice,_)=BattleVoice();
            return Expression switch{
                BagExpression.Empty=>voice.Empty(emptyLines++),
                BagExpression.Hurt=>voice.Hurt(hurtLines++),
                BagExpression.Idle when (idleLines++&1)!=0=>"눈싸움이야? 나 눈 하나인데?",
                _=>line
            };
        }

        void Comment(string text,AudioClip voice)
        {
            spoken=true;
            if(Stitched || !Owner || !root || root.CapturesGameInput ||
               speechAnchor.gameObject.activeSelf || face.Speaking || Folded || Arriving)return;
            bool endless=!preview && InEndlessBattle;
            if(endless && QuietSkin)return;
            float now=Time.unscaledTime;
            if(!preview){
                if(Expression==BagExpression.Empty && now<emptyAgain ||
                   Expression==BagExpression.Hurt && now<hurtAgain)return;
                if(Expression==BagExpression.Empty)emptyAgain=now+12;
                if(Expression==BagExpression.Hurt)hurtAgain=now+12;
            }
            previousSize=speechAnchor.sizeDelta;
            previousPosition=speechAnchor.anchoredPosition;
            bool battle=Owner.Run ? Owner.Run.battlePanel.bag==this : Owner.currentPanel && Owner.currentPanel.battle;
            UiWidget.Place(speechAnchor,battle ? new Rect(492,121,260,56) : new Rect(348,-76,244,54));
            Say(endless?BattleAside(text):text);
            aside=true;
            battleSpeech=0;
            root.Play(voice);
        }

        void Act(ref BagPose pose,float dt)
        {
            // 체력 판정이 먼저 끝나도 실제로 맞기 전에는 가방이 피격 대사를 시작하지 않는다.
            if(Expression==BagExpression.Hurt && !spoken && Owner && Owner.Run){
                var panel=Owner.Run.battlePanel;
                if(panel && panel.bag==this && panel.battle && panel.battle.turnBanner &&
                   panel.battle.turnBanner.WaitingForImpact)
                    dt=Mathf.Min(dt,Mathf.Max(0,1.25f-expressionTime)*(1-Mathf.Exp(-4f*dt)));
            }
            expressionTime+=dt;
            var profile=face.timing;
            var (delay,duration,line,clip)=Expression switch{
                BagExpression.Idle=>(1.84f,3.92f,"왜 그렇게 봐?",profile.idleVoice),
                BagExpression.Empty=>(1.21f,3.5f,"조금 더 빌려줄까?",profile.emptyVoice),
                BagExpression.Hurt=>(1.35f,3.64f,"잠깐. 숨 좀 골라.",profile.hurtVoice),
                BagExpression.Strap=>(.52f,4.2f,"오른쪽 끈 좀 당겨 줘.",profile.strapVoice),
                BagExpression.Flinch=>(1f,.93f,"",null),
                BagExpression.Protest=>(.32f,2.72f,"야, 눈 찌르지 마.",profile.hurtVoice),
                BagExpression.Sulk=>(.29f,2.48f,"아, 진짜!",profile.emptyVoice),
                _=>(0f,0f,"",null)
            };
            if(expressionTime>=duration){EndExpression();return;}
            pose.Act(Expression,expressionTime);
            if(!spoken && expressionTime>=delay)Comment(line,clip);
        }

        BagItem treasure;
        bool coveted;
        // 정리 중인 내 짐과 이번에 주운 물건을 구분한다. 집는 소리 다음에 감탄이 따라온다.
        internal void Admire(BagItem item,bool top,bool first)
        {
            if(!isActiveAndEnabled || !root || root.reduceMotion || Folded || Arriving)return;
            EndExpression();
            var story=Owner.Run?Owner.Run.Conversation:null;
            if(first && top){
                string line=story?.Tone("오! 그건 꼭 챙기자.","얘들아, 저거 좀 봐!","오. 그거 나 줘.")??"오! 그건 꼭 챙기자.";
                Comment(line,story==null?face.timing.idleVoice:null);
            }
            treasure=item;
            coveted=top;
            expressionTime=dragTime=quiet=0;
            sincePlaced=10;
            voice=default;
        }

        bool Admiring(float dt,bool reduced)
        {
            if(treasure==null)return false;
            bool held=grid.Preview!=null && root.Dragging;
            if(reduced || Folded || Arriving || root.HasModal || root.IsBlocked || !Owner.inventory ||
               !Owner.inventory.ShowingPrize(treasure) || root.Dragging && !held){
                EndExpression();
                return false;
            }
            var pose=new BagPose{gaze=face.Aim()};
            expressionTime+=dt;
            if(held){
                dragTime+=dt;
                pose.gaze=face.FollowItem(root.dragLayer.TransformPoint(grid.PointerCenter));
                pose.Prize(dragTime,coveted);
            }else{
                sincePlaced+=dt;
                if(sincePlaced<1.66f)pose.Land(sincePlaced,coveted,placedAt);
                else pose.Prize(expressionTime,coveted);
                if(!aside && sincePlaced<1.66f){treasure=null;return false;}
            }
            face.Tick(dt,false,pose,expressionTime<1.24f || face.Speaking);
            if(aside && Owner.Run && Owner.Run.Conversation!=null)
                voice.Tick(Owner.Run,speech.text,speech.maxVisibleCharacters,dt,false,.74f,face.timing.idleVoice);
            if(expressionTime>=2.06f && !face.Speaking){
                EndExpression();
                dragTime=2;
            }
            return true;
        }

        void Perform(float dt,bool reduced)
        {
            if(Direction && Direction.Busy){Direction.Direct(dt,reduced);return;}
            if(Stitched){QuietWatch(dt,reduced);return;}
            CheckHealthCue(dt);
            if(!Poked && InStoryBattle){BattlePerformance(dt,reduced);return;}
            if(Admiring(dt,reduced))return;
            if(mealTime>0){
                if(!face.Speaking)mealTime-=dt;
                if(root.CapturesGameInput || Folded || mealTime<=0)EndExpression();
                else{
                    face.Tick(dt,reduced,new BagPose{gaze=face.Aim()},true);
                    return;
                }
            }
            if(JourneySpeaking){
                if(!AtCounter || Folded || root.CapturesGameInput || grid.IsDragging ||
                   Owner.tooltip && Owner.tooltip.panel.gameObject.activeInHierarchy)EndExpression();
                else{JourneyPose(dt,reduced);return;}
            }
            bool low=Owner && Owner.LowHealth;
            bool drained=mana.Limit>0 && mana.Value==0;
            bool lostHealth=low && !hurt;
            bool exhausted=drained && !empty;
            hurt=low;empty=drained;
            if(reduced){
                BagPose reducedPose=default;
                if(Poked && !Folded && root && !root.CapturesGameInput)Act(ref reducedPose,dt);
                else EndExpression();
                quiet=dragTime=0;sincePlaced=10;wasOpening=false;
                face.Tick(dt,true,default,false);
                return;
            }

            var pose=new BagPose{gaze=face.Aim(Poked)};
            var pointer=Pointer.current;
            var point=pointer?.position.ReadValue()??lastPointer;
            bool input=(point-lastPointer).sqrMagnitude>1f || pointer?.press.isPressed==true ||
                       Keyboard.current?.anyKey.isPressed==true;
            lastPointer=point;
            bool paused=root && (root.HasModal || root.IsBlocked) || Arriving;
            var from=grid.TradePartner && grid.TradePartner.Preview!=null ? grid.TradePartner : grid;
            var held=from.Preview;
            bool dragging=held!=null || grid.IsDragging || root && root.Dragging;
            bool opening=Owner && Owner.Bag==this && Owner.Loot?.Opening==true;
            bool free=!paused && !dragging && !opening && !face.Directed && !Folded;
            sincePlaced+=dt;
            quiet=free && !input && !Moving && !face.Speaking?quiet+dt:0;
            if(paused || dragging || opening || Folded || !preview && (Expression==BagExpression.Idle && input ||
                Expression==BagExpression.Empty && !empty || Expression==BagExpression.Hurt && !hurt))
                EndExpression();

            if(opening){
                pose.Chest(Owner.Loot.Elapsed);
            }else if(dragging){
                dragTime+=dt;
                sincePlaced=10;
                if(held!=null && root){
                    pose.gaze=face.FollowItem(root.dragLayer.TransformPoint(from.PointerCenter));
                    pose.Carry(dragTime,(int)held.Record.tier>=2);
                }
            }else if(!paused && !Folded){
                if(AtCounter){quiet=0;}
                else if(!preview && wasOpening && Owner && Owner.FirstLoot)BeginExpression(BagExpression.Strap);
                else if(!preview && lostHealth)BeginExpression(BagExpression.Hurt);
                else if(!preview && exhausted && !low)BeginExpression(BagExpression.Empty);
                else if(!quietSpent && quiet>=QuietSeconds && Expression==BagExpression.None && !hurt && !empty){
                    quietSpent=true;
                    BeginExpression(BagExpression.Idle);
                }
                if(sincePlaced<1.66f){
                    EndExpression();
                    pose.Land(sincePlaced,rare,placedAt);
                }else if(Expression!=BagExpression.None){
                    Vector2 focus=pose.gaze;
                    Act(ref pose,dt);
                    if(face.Directed && !Poked)pose.gaze=focus;
                }else if(hurt){pose.smile=-.38f;pose.wide=.32f;pose.brow=-.24f;}
                else if(empty){pose.smile=.48f;pose.squint=.35f;}
            }
            if(!dragging)dragTime=0;
            wasOpening=opening;
            face.Tick(dt,false,pose,Expression!=BagExpression.None || opening || sincePlaced<.42f);
        }
    }
}
