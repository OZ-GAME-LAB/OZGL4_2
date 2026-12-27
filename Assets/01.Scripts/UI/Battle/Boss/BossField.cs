using System;
using System.Collections.Generic;
using OZGL4.BattleCore;
using OZGL4.Monsters;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    // 전투당 한 번 연결한다. 턴 배너가 플레이어에게 화면을 돌려준 뒤에만 공개된 명패를 읽는다.
    internal sealed partial class BossField : IDisposable
    {
        readonly RunSession run;
        readonly UiRoot root;
        readonly BattleController battle;
        readonly MonsterEncounter encounter;
        readonly BattleHud hud;
        readonly ChaTierView actors;
        readonly Camera lens;
        readonly Terrain floor;
        readonly Transform boss, head, jaw, heart, leftHand, rightHand;
        readonly BattleCompass compass;
        readonly UiWidget row;
        readonly TMP_Text counter;
        readonly bool dragon;
        readonly Vector3 origin;
        readonly Quaternion facing;
        readonly int limit;
        BossParticles particles;
        int lastFrame=-1, turn, announced, skipped=-1, left=-1;
        string action="", amount="";
        float age, weather, elapsed, notice, debtAge=3, snapAge=3, shift=-1;
        bool locking, showing, second, disposed, still, pressed, reacted, panelInUse;

        internal static BossField Begin(RunSession owner)
        {
            var demo = owner.combat;
            if (!demo || demo.Battle==null || demo.Battle.Finished || demo.Stage.Spawned.Count!=1 ||
                !owner.battlePanel || !owner.battlePanel.battle || !owner.battlePanel.battle.turnBanner ||
                !demo.TryGetComponent<ChaTierView>(out var view) || !view.player || !view.ground ||
                !demo.TryGetComponent<BattleStageDirector>(out var stage) || !stage.view) return null;
            var encounter = demo.EncounterPreview?.ItemTarget;
            var entry=demo.Stage.Spawned[0];
            var panel=owner.battlePanel.GetComponentInChildren<BattleCompass>(true);
            if (!panel || encounter==null || !entry.Unit || entry.MonsterId is not (23001 or 24001)) return null;
            return new BossField(owner,encounter,view,stage.view,entry.Unit.transform,panel,entry.MonsterId==24001);
        }

        BossField(RunSession owner,MonsterEncounter current,ChaTierView view,Camera camera,Transform unit,BattleCompass panel,bool fire)
        {
            run=owner;
            root=owner.ui.root;
            battle=owner.combat.Battle;
            encounter=current;
            hud=owner.battlePanel.battle;
            actors=view;
            lens=camera;
            floor=view.ground.GetComponent<Terrain>();
            boss=unit;
            compass = panel;
            dragon=fire;
            row=hud.panel.Find("enemy_nameplate_0");
            if (fire) counter=owner.battlePanel.Find("hud_place_0").texts[2];
            limit=encounter.ActionsLeft??0;
            var bones=boss.GetComponentsInChildren<Transform>(true);
            Transform Joint(string n) => Array.Find(bones,x=>x.name==n);
            head=Joint(fire?"YoungDragonHead":"TreantHead");
            jaw=fire?Joint("JawBone"):null;
            heart=Joint(fire?"YoungDragonSpine2":"TreantSpine2");
            leftHand=fire?null:Joint("TreantLPalm");
            rightHand=fire?null:Joint("TreantRPalm");
            origin=boss.position;
            var aim=Vector3.ProjectOnPlane(view.player.position-origin,Vector3.up);
            facing=aim.sqrMagnitude>.01f?Quaternion.LookRotation(aim):boss.rotation;
            try
            {
                SetupScene();
                battle.BattleEnded+=Conclude;
                stopListening=WatchContact(actors,Ignite,Contact);
                RenderPipelineManager.beginContextRendering+=Render;
            }
            catch { Dispose(); throw; }
        }
        // 전투가 표시한 시점만 관찰한다. 피해와 모션 대기는 바꾸지 않는다.
        readonly Action stopListening;
        static Action WatchContact(ChaTierView view,Action ignite,Action contact)
        {
            void Cue(MonsterCue cue) { if (cue==MonsterCue.Ember) ignite(); }
            void Hit(ChaTierView.PlayerHit _) => contact();
            view.Cued+=Cue;
            view.HitPresented+=Hit;
            return ()=>{
                if (!view) return;
                view.Cued-=Cue;
                view.HitPresented-=Hit;
            };
        }
        float igniteTime=9, contactTime=9;
        Vector3 impactAt;
        void Ignite()
        {
            if (dragon && !disposed && !still && !root.reduceMotion) igniteTime=0;
        }
        void Contact()
        {
            if (disposed || !actors.player || still || root.reduceMotion) return;
            impactAt=actors.player.position;
            contactTime=0;
        }
        // 마지막 타격에는 예고만 닫는다. 승패 컷신 끝까지 같은 전장을 유지한다.
        bool closing, witnessed, victory, rewardShown;
        float tail, peak;
        internal void Release()
        {
            if (!disposed && battle.Finished && run && run.isActiveAndEnabled && run.combat && run.combat.Battle==battle)
                Conclude(battle.Phase==BattlePhase.Won);
            else Dispose();
        }
        void Conclude(bool won)
        {
            if (disposed || closing) return;
            if (!second || weather<=0) { Dispose(); return; }
            closing=true;
            victory=won;
            peak=weather;
            Suppress();
            pressed=false;
            left=-1;
            if (sound) sound.Stop();
        }
        void EaseOut()
        {
            float dt=BattleOrnament.FrameStep;
            bool inShot=run.InBossShot;
            if (inShot) witnessed=true;
            still=root.reduceMotion;
            float gain=1;
            if (victory && !inShot && run.Route=="reward")
            {
                // 격파 문구는 반투명하다. 전장은 그대로 두고 화면이 닫힐 때 소리만 줄인다.
                rewardShown=true;
                float t=run.ui.clock;
                if (t>=VictoryView.Duration) { Dispose(); return; }
                gain=1-SmoothStep(0,1,InverseLerp(VictoryView.Duration-.46f,VictoryView.Duration,t));
            }
            else if (rewardShown) { Dispose(); return; }
            else if (!inShot && (witnessed || !hud || !hud.isActiveAndEnabled || !run.battlePanel.gameObject.activeInHierarchy))
            {
                // 패배 일러스트로 바뀐 뒤에는 배경과 소리를 함께 정리한다.
                tail+=dt;
                weather=peak*(1-SmoothStep(0,1,InverseLerp(.105f,.565f,tail)));
                if (weather<=.001f) { Dispose(); return; }
            }
            age+=dt;
            Paint(dt);
            Mix(still?0:gain);
        }

        void Render(ScriptableRenderContext _,List<Camera> cameras)
        {
            if (disposed || lastFrame==Time.frameCount) return;
            try
            {
                if (!run || !run.isActiveAndEnabled || !root || !run.combat || run.combat.Battle!=battle ||
                    !lens || (closing && !lens.isActiveAndEnabled) || !run.battlePanel) { Dispose(); return; }
                if (battle.Finished && !closing) Conclude(battle.Phase==BattlePhase.Won);
                if (disposed || !cameras.Contains(lens)) return;
                lastFrame=Time.frameCount;
                if (closing) { EaseOut(); return; }
                if (!hud || !hud.turnBanner || !actors || !actors.isActiveAndEnabled || !boss || !actors.player)
                { Dispose(); return; }
                Show();
            }
            catch(Exception ex){Dispose(); Debug.LogException(ex);}
        }

        void ObserveLimit(float dt)
        {
            if (!dragon) return;
            int value=encounter.ActionsLeft??-1;
            if (left>=0 && value>=0 && value!=left)
            {
                debtAge=0;
                if (value==0 || (value>left && left>0))
                {
                    snapAge=0;
                    if (!still) Sound(chain,.66f);
                }
                else if (value<left && value<=3 && !still) Sound(tick,value==1?.61f:.38f);
            }
            left=value;
            snapAge+=dt;
            debtAge+=dt;
            pressed=snapAge<1.05f;
        }

        void Show()
        {
            float dt=Time.deltaTime;
            float step=BattleOrnament.FrameStep;
            shift=actors.BossShiftTime;
            if (shift>=0)
            {
                if (hud.isActiveAndEnabled && shift<3.98f) skipped=battle.Turn;
                second=true;
            }
            still=root.reduceMotion || skipped==battle.Turn;
            bool blocked=root.HasModal || !hud.isActiveAndEnabled || root.CapturesGameInput;
            if (root.HasModal)
            {
                Suppress();
                Mix(0);
                return;
            }
            ObserveLimit(step);
            if (second)
            {
                age=shift>=0?shift-4f:Max(-dt,age)+dt;
                weather=SmoothStep(0,1,InverseLerp(-1.27f,.24f,age));
                if (shift>=0 && !reacted && shift>=3.44f)
                {
                    reacted=true;
                    if (!still) Sound(arrival,.65f);
                }
            }
            if (turn!=battle.Turn)
            {
                FinishCue();
                turn=battle.Turn;
                elapsed=0;
            }
            bool clear=!blocked && !pressed && shift<0 && battle.Phase==BattlePhase.PlayerTurn && !actors.PlayingActions &&
                !hud.turnBanner.ShowingEnemy && !(hud.itemCue && hud.itemCue.Presenting) && compass.AvailableForForecast;
            if(locking && (!pressed || clear || blocked)) { compass.EndForecast(); locking=false; }
            if (clear)
            {
                elapsed+=step;
                if (turn!=announced && elapsed<.65f && VisibleRow) StartCue();
            }
            if (showing && (!clear || !VisibleRow || action!=row.texts[0].text || amount!=row.texts[2].text ||
                (action=="행동 미공개")!=encounter.IntentHidden || notice>=BattleCompass.ForecastTime))
                FinishCue();

            bool count=dragon && limit>0 && counter && counter.isActiveAndEnabled && !blocked && shift<0 &&
                compass.AvailableForForecast && (left>=0 || pressed);
            if(count && pressed && !clear && !showing && !locking)
                locking=compass.BeginForecast(hud.symbols,true,"턴 강제 종료","",second,limit);
            if (showing || count)
            {
                compass.Forecast(showing?notice:locking?snapAge*1.98f:-1,still,showing?row.graphic.rectTransform:null,
                    count?counter:null,limit,left,debtAge,snapAge,second);
                panelInUse=true;
            }
            else if (panelInUse) Suppress();

            if (!blocked || second) Paint(dt);
            Mix(still?0:1);
            if (showing) notice+=step;
        }

        bool VisibleRow=>row?.texts?.Length>2 && row.graphic && row.graphic.isActiveAndEnabled;

        void StartCue()
        {
            string text=row.texts[0].text;
            string value=row.texts[2].text;
            // 미공개 턴에는 행동, 수치, 색상, 소리 어느 쪽으로도 내부 결정을 드러내지 않는다.
            if (encounter.IntentHidden)
            {
                if (text!="행동 미공개") return;
                value="";
            }
            else if (text is not ("공격" or "강공격" or "반사" or "방어" or "공격 강화") ||
                string.IsNullOrWhiteSpace(value) || value=="?") return;
            if (!compass.BeginForecast(hud.symbols,dragon,text,value,second,limit)) return;
            action=text;amount=value;
            announced=turn;
            showing=true;
            notice=0;
            if (!still)
            {
                var sound=text switch {
                    "강공격"=>heavy, "방어"=>guard, "공격 강화"=>power, "반사"=>reflect,
                    "행동 미공개"=>veil, _=>strike
                };
                Sound(sound,second?.73f:.55f);
            }
        }

        void FinishCue()
        {
            if (!showing) return;
            showing=false;
            if (compass!=null) compass.EndForecast();
        }
        void Suppress()
        {
            FinishCue();
            if (panelInUse && compass!=null) compass.ReleaseForecast();
            panelInUse=locking=false;
        }
        public void Dispose()
        {
            if(disposed)return;
            disposed=true;
            stopListening?.Invoke();
            battle.BattleEnded-=Conclude;
            RenderPipelineManager.beginContextRendering-=Render;
            Suppress();
            FreeScene();
        }
    }
}
