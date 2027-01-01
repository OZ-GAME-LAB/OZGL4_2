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
        RectTransform turnRibbon;
        Vector2 ribbonHome;
        readonly ChaTierView actors;
        readonly Camera lens;
        readonly Terrain floor;
        readonly Transform boss, head, jaw, heart, leftHand, rightHand;
        readonly Transform footL, footR, palmL, palmR;
        readonly BattleCompass compass;
        readonly UiWidget row;
        readonly TMP_Text counter;
        readonly Transform counterHome;
        readonly int counterOrder;
        readonly Vector2 counterPosition;
        readonly bool dragon;
        internal Transform PlateHead => !dragon && second && !knight ? TreePlate() : head;
        internal float PlateRise => dragon ? 99 : 79;
        internal bool ReserveCue => showing || locking || (!actors.PlayingActions &&
            battle.Phase == BattlePhase.PlayerTurn && (encounter.Boss != null || turn != battle.Turn ||
                turn != announced && elapsed < .65f));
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
            if (!panel || encounter==null || !entry.Unit || entry.MonsterId is not (23001 or 24001 or BernPattern.Id)) return null;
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
            if (fire)
            {
                var header=owner.battlePanel.Find("hud_place_0");
                counter=header.texts[2];
                // 턴 패널의 본문 중앙에 맞춘다. 문구와 보석은 같은 기준점을 쓴다.
                var stamp=owner.battlePanel.Find("hud_turn-stamp_0").anchor;
                var label=counter.rectTransform;
                counterHome=label.parent;
                counterOrder=label.GetSiblingIndex();
                counterPosition=label.anchoredPosition;
                // 왼쪽 층 제목은 94%로 축소된다. 턴 정보와 같은 부모 아래에서 배치한다.
                label.SetParent(stamp,false);
                HudLayout.Line(counter,282.75f-109,91,218,20,
                    TextAlignmentOptions.Midline,18);
                counter.color=new Color32(255,239,213,255);
            }
            limit=encounter.ActionsLeft??0;
            var bones=boss.GetComponentsInChildren<Transform>(true);
            Transform Joint(string n) => Array.Find(bones,x=>x.name==n);
            head=Joint(fire?"YoungDragonHead":"TreantHead");
            jaw=fire?Joint("JawBone"):null;
            heart=Joint(fire?"YoungDragonSpine2":"TreantSpine2");
            leftHand=fire?null:Joint("TreantLPalm");
            rightHand=fire?null:Joint("TreantRPalm");
            footL=Joint(fire?"LLegPoint":"TreantLFoot");
            footR=Joint(fire?"RLegPoint":"TreantRFoot");
            palmL=fire?Joint("YoungDragonLArmPalm"):null;
            palmR=fire?Joint("YoungDragonRArmPalm"):null;
            origin=boss.position;
            heroAnchor=view.player.position;
            var aim=Vector3.ProjectOnPlane(view.player.position-origin,Vector3.up);
            facing=aim.sqrMagnitude>.01f?Quaternion.LookRotation(aim):boss.rotation;
            try
            {
                if (unit.TryGetComponent(out knight))
                {
                    // 베른은 첫 턴부터 행동 예고 문장이 있다.
                    RaiseTurnRibbon();
                    actors.ReducePatternMotion = ShortCast;
                    RenderPipelineManager.beginContextRendering += Render;
                    RenderPipelineManager.endContextRendering += RestoreDive;
                    return;
                }
                SetupScene();
                hud.BossEffects = this;
                actors.BossAccent=VoiceAction;
                actors.ReducePatternMotion=ShortCast;
                battle.BattleEnded+=Conclude;
                stopListening=WatchContact(actors,Ignite,Contact);
                RenderPipelineManager.beginContextRendering+=Render;
                RenderPipelineManager.endContextRendering+=RestoreDive;
            }
            catch { Dispose(); throw; }
        }
        // 전투가 표시한 시점만 관찰한다. 피해와 모션 대기는 바꾸지 않는다.
        readonly Action stopListening;
        static Action WatchContact(ChaTierView view,Action ignite,Action<ChaTierView.PlayerHit> contact)
        {
            void Cue(MonsterCue cue) { if (cue==MonsterCue.Ember) ignite(); }
            void Hit(ChaTierView.PlayerHit hit) => contact(hit);
            view.Cued+=Cue;
            view.HitPresented+=Hit;
            return ()=>{
                if (!view) return;
                view.Cued-=Cue;
                view.HitPresented-=Hit;
            };
        }
        float igniteTime=9, contactTime=9;
        readonly Vector3 heroAnchor;
        Vector3 impactAt;
        void Ignite()
        {
            if (dragon && !disposed && !still && !root.reduceMotion) igniteTime=0;
        }
        void CountEclipse()
        {
            if (performing.name != null && actors.PatternBeat is { EclipseHits: > 0, DropsLanded: > 0 } ray)
                compass.CountAction(performing.tag, performing.name, ray.DropsLanded, ray.EclipseHits);
        }

        void Contact(ChaTierView.PlayerHit hit)
        {
            if (disposed || !actors.player) return;
            // 체력과 연타 수를 같은 프레임에 갱신한다. Render는 캔버스 갱신보다 늦다.
            CountEclipse();
            if (still || root.reduceMotion) return;
            TreeHit(hit.damage<=0);
            impactAt=actors.player.position;
            if (actors.PatternBeat == null) OriginalImpact();
            if (second && !dragon && actors.PlayingMove == BossMove.Fog && actors.PlayingKey == MonsterActionKey.Attack)
                Shake(heroAnchor, .582f, 1.31f, true, false);
            specialContact = second && actors.PatternBeat != null;
            contactTime=0;
        }
        // 마지막 타격부터 승패 컷신 끝까지 같은 전장을 유지한다.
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
            if (!knight && (!second || weather<=0)) { Dispose(); return; }
            // Settle waits for this same playback before the defeat cutscene.
            // The result can arrive while the killing blow is still queued.
            if (!won && battle.Phase == BattlePhase.Lost && actors && actors.Tracks(battle) &&
                actors.PlayingActions && hud && hud.isActiveAndEnabled && run && !run.InBossShot)
                return;
            if (knight)
            {
                // 마지막 일격이 빠르면 나의 턴이 아직 떠 있다. 승리 시 알림의 시간이
                // 멈추므로 제자리로 돌리기 전에 남은 글자만 숨긴다.
                if (won && hud && hud.turnBanner && !hud.turnBanner.ShowingEnemy && hud.turnBanner.opacity)
                    hud.turnBanner.opacity.alpha = 0;
                Dispose();
                return;
            }
            RestoreTurnRibbon();
            ShowLimitNotice(false);
            closing=true;
            victory=won;
            peak=weather;
            Suppress();
            pressed=false;
            left=-1;
            if (sound) sound.Stop();
            if (foley) foley.Stop();
            EndVine();
            relays.Clear();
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

        // Render-only framing. Logic, aim tests and the next ability see the original camera.
        bool framed;
        Vector3 viewHome;
        Quaternion cameraHome;
        void RestoreDive(ScriptableRenderContext _, List<Camera> cameras)
        {
            RestoreJoints();
            RestoreAisle();
            if (framed && lens)
            {
                lens.transform.position = viewHome;
                lens.transform.rotation = cameraHome;
            }
            framed = false;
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
                if (knight)
                {
                    AnnounceKnight();
                    FrameOath();
                    return;
                }
                Show();
                float lift = Max(actors.PatternBeat?.DiveFraming ?? 0, actors.BreathLift);
                if (lift > 0 && !still && !disposed && !framed)
                {
                    var tr = lens.transform;
                    viewHome = tr.position;
                    cameraHome = tr.rotation;
                    framed = true;
                    tr.position += LiftOffset(lift);
                }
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

        // The tenth item can hand control to an enemy before its own animation
        // has finished. Keep the limit notice by the gems, clear of the cast.
        const string LimitNotice = "턴 강제 종료";
        string heldCounter;

        void ShowLimitNotice(bool hold)
        {
            if (hold)
            {
                if (counter && counter.text != LimitNotice)
                {
                    heldCounter = counter.text;
                    counter.text = LimitNotice;
                    counter.ForceMeshUpdate();
                }
                return;
            }

            if (heldCounter == null) return;
            if (counter && counter.text == LimitNotice) counter.text = heldCounter;
            heldCounter = null;
            // A short cast can finish before the burst animation runs out.
            snapAge = Max(snapAge, 1.05f);
            pressed = false;
        }

        bool ShortCast() => !root || root.reduceMotion || skipped==battle.Turn;

        (string tag, string name) performing;
        int forecastTurn = -1;
        float castAge;

        void FinishAction()
        {
            if (performing.name == null) return;
            performing = default;
            compass.EndForecast();
            castAge = 0;
        }

        DragonLight reflection;
        DragonCast mirrorCast;
        float reflectionAge, lightHit;
        int lastVisibleHp;

        void ShowReflection(float dt)
        {
            if (!dragon) return;
            if (second || closing || battle.Finished || encounter.ActiveEffects(0).reflect == 0)
            {
                if (reflection != null)
                {
                    reflection.Dispose();
                    reflection = null;
                }
                return;
            }

            int hp = hud.Guide?.DisplayedHealth(0) ?? 0;
            if (reflection == null)
            {
                bool atCast = actors.PlayingKey == MonsterActionKey.ReflectBuff && actors.PassedCue(MonsterCue.Ward);
                if (!heart || !atCast && (actors.PlayingActions || hud.turnBanner.ShowingEnemy ||
                    battle.Phase != BattlePhase.PlayerTurn)) return;
                var skin = boss.GetComponentInChildren<MonsterAppearance>();
                if (!skin || !skin.TryGetComponent<MonsterSpeedProfile>(out var profile)) return;
                mirrorCast = profile.CastFor(MonsterActionKey.ReflectBuff);
                if (mirrorCast == null) return;
                reflection = new DragonLight(profile.dragonVfx.scales, skin.Facing);
                lastVisibleHp = hp;
                reflectionAge = lightHit = 0;
            }
            // The simulation can be ahead of the attack animation. Flash on presented damage.
            if (hp > 0 && lastVisibleHp - hp >= 2) lightHit = 1;
            lastVisibleHp = hp;
            if (!still) reflectionAge += dt;
            reflection.Sustain(mirrorCast, heart.position, facing * Vector3.forward, -lens.transform.forward,
                still ? 1 : reflectionAge, still ? 0 : lightHit);
            lightHit = MoveTowards(lightHit, 0, dt * 4.6f);
        }

        void Show()
        {
            float dt=Time.deltaTime;
            float step=BattleOrnament.FrameStep;
            shift=actors.BossShiftTime;
            if (shift>=0)
            {
                if (hud.isActiveAndEnabled && shift<3.98f) skipped=battle.Turn;
                if (!second) RaiseTurnRibbon();
                second=true;
            }
            still=ShortCast();
            PrepareArrival();
            if (!root.HasModal) SettleValues(still || encounter.Boss != observed);
            bool blocked=root.HasModal || !hud.isActiveAndEnabled || root.CapturesGameInput;
            if (root.HasModal)
            {
                TreeLight(0);
                Suppress();
                Mix(0);
                return;
            }
            ShowReflection(dt);
            if (!battle.Finished) ObserveLimit(step);
            else { pressed=false; left=-1; }
            if (second)
            {
                PrepareSounds();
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
            bool forced = second && dragon && !battle.Finished && hud.turnBanner.ShowingEnemy &&
                (pressed || heldCounter != null);
            ShowLimitNotice(forced);
            bool acting = second && !blocked && shift < 0 && actors.PlayingActions &&
                compass.AvailableForForecast && (hud.turnBanner.ShowingEnemy || actors.PatternBeat?.Entrance == true);
            var actual = acting ? BossWarning.Performing(actors) : default;
            float subAge = -1, fade = 1;
            if (acting && !still) DescribeBeat(ref actual, out subAge, out fade);
            // 판정은 이미 다음 턴일 수 있다. 실제로 공개한 예고와 같은 적 차례에만 중복 문구를 거둔다.
            if (RepeatedAction(actual.tag)) actual = default;
            if (performing != actual) FinishAction();
            bool clear=!blocked && !pressed && shift<0 && battle.Phase==BattlePhase.PlayerTurn && !actors.PlayingActions &&
                !hud.turnBanner.ShowingEnemy && !(hud.itemCue && hud.itemCue.Presenting) && compass.AvailableForForecast;
            if(locking && (forced || !pressed || clear || blocked || actual.name != null)) { compass.EndForecast(); locking=false; }
            bool tactic = clear && BossWarning.Active(encounter.Boss) && run.player;
            if (clear)
            {
                elapsed += step;
                if (!showing && VisibleRow && (tactic || turn != announced && elapsed < .65f)) StartCue(tactic);
            }
            if (showing && (!clear || !VisibleRow || detail != tactic ||
                !detail && (action != row.texts[0].text || amount != row.texts[2].text ||
                (action == "행동 미공개") != encounter.IntentHidden || notice >= BattleCompass.ForecastTime)))
                FinishCue();
            if (showing && detail) RefreshWarning();

            bool count=dragon && limit>0 && counter && counter.isActiveAndEnabled && !blocked && shift<0 &&
                compass.AvailableForForecast && (left>=0 || pressed);
            if(count && pressed && !forced && actual.name == null && !clear && !showing && !locking)
                locking=compass.BeginForecast(hud.symbols,true,"턴 강제 종료","",second,limit);
            if (actual.name != null)
            {
                if (performing.name == null && actors.PatternBeat?.Entrance == true &&
                    battle.Phase == BattlePhase.PlayerTurn && battle.GetEnemy(0) is { IsDead: false } caster)
                {
                    // This is the new summon itself. Drop the last attack left on the
                    // boss plate, without unlocking input or showing the next forecast.
                    hud.Guide?.Enemy(0, caster, "");
                }
                performing = actual;
                castAge += step;
                var playing = actors.PatternBeat;
                float tail = playing == null ? 1 : 1 - SmoothStep(0, 1, InverseLerp(.907f, 1, playing.Phase));
                if (subAge >= 0) { castAge = subAge; tail = fade; }
                compass.ShowAction(actual.tag, actual.name, castAge, tail, still,
                    forced && count ? counter : null, limit, snapAge);
                CountEclipse();
                panelInUse = true;
            }
            else if (showing || count)
            {
                if (showing && !detail)
                {
                    plateCueTime = notice;
                    plateCueCounter = count;
                }
                else
                    DrawForecast(showing ? notice : locking ? snapAge * 1.98f : -1, count, forced ? 0 : left);
                panelInUse=true;
            }
            else if (panelInUse) Suppress();

            if (!blocked || second) Paint(dt);
            Mix(still?0:1);
            if (showing) notice+=step;
        }

        float plateCueTime = -1;
        bool plateCueCounter;

        // 렌더 콜백에서 만든 UI는 다음 화면에 나온다. 양끝의 빛은 그 화면의 명패를 배치한 직후에 그린다.
        internal void DrawPlateCue()
        {
            if (plateCueTime < 0) return;
            float time = plateCueTime;
            plateCueTime = -1;
            if (!disposed && showing && !detail && compass && VisibleRow && !root.HasModal)
                DrawForecast(time, plateCueCounter, left);
        }

        void DrawForecast(float time, bool count, int remaining)
        {
            compass.Forecast(time, still, showing ? row.graphic.rectTransform : null,
                count ? counter : null, limit, remaining, debtAge, snapAge, second, showing ? row.texts[0] : null);
        }

        bool VisibleRow=>row?.texts?.Length>2 && row.graphic && row.graphic.isActiveAndEnabled;

        bool detail, explainedVeil;
        BattlePack.Outcome lastAim;
        int lastSlot;
        (int, int, int, int, int, int) warningState;
        bool needsText;

        void RefreshWarning()
        {
            var state = encounter.Boss;
            var main = encounter.Condition(0);
            int live = (state.Alive(1) ? 1 : 0) | (state.Alive(2) ? 2 : 0) | (state.Alive(3) ? 4 : 0);
            int flags = live | (state.Alive(4) ? 128 : 0) | (main.SkipAction ? 8 : 0) | (state.Spent ? 16 : 0) |
                (state.Revealed ? 32 : 0) | (state.Cut ? 64 : 0);
            // 베른과 마나가 그대로여도 소환 무기만 기절하거나 화상으로 사라질 수 있다.
            if (knight)
            {
                for (int i = 1; i <= 4; i++)
                {
                    if (!state.Alive(i)) continue;
                    var status = encounter.Condition(i);
                    if (status.SkipAction) flags |= 1 << (7 + i);
                    if (status.BurnsLeft > 0 && state.AfterBurn(i, encounter.UnitAt(i).CurrentHp, status) <= 0)
                        flags |= 1 << (11 + i);
                }
            }
            var key = (flags, state.Gear, state.Direct, main.Stagger, run.player.CurrentBlock, run.player.CurrentMp);
            var aim = hud.Guide?.Aim;
            int slot = hud.Guide?.AimSlot ?? -1;
            if (!needsText && key == warningState && aim == lastAim && slot == lastSlot) return;
            lastAim = aim;
            lastSlot = slot;
            warningState = key;
            needsText = false;
            var forecast = BossWarning.Read(encounter, run.player, battle.PendingDamage, aim, slot);
            if (knight) edict = forecast;
            compass.ShowWarning(forecast, notice);
        }

        void StartCue(bool tactic)
        {
            string text=row.texts[0].text;
            string value=row.texts[2].text;
            bool special = BossTell.Read(encounter, hud.symbols, 0, out var tell);
            // 미공개 턴에는 행동, 수치, 색상, 소리 어느 쪽으로도 내부 결정을 드러내지 않는다.
            if (encounter.IntentHidden)
            {
                if (text!="행동 미공개") return;
                value="";
            }
            // 방어의 감소율은 툴팁에서만 공개한다. 숫자가 비어도 방어 예고는 표시한다.
            else if (!tactic && !special && (text is not ("공격" or "강공격" or "반사" or "방어" or "공격 강화") ||
                value == "?" || (text != "방어" && string.IsNullOrWhiteSpace(value)))) return;
            bool firstVeil = !dragon && !second && encounter.IntentHidden && !explainedVeil;
            if (!compass.BeginForecast(hud.symbols, dragon,
                special && !encounter.IntentHidden ? tell.Title : text, value, second, limit,
                firstVeil ? "세 턴마다 행동을 숨깁니다." : tell.Hint, tell.Icon)) return;
            if (firstVeil) explainedVeil = true;
            bool first = announced != turn;
            detail = needsText = tactic;
            action = text;
            amount = value;
            forecastTurn = encounter.IntentHidden ? -1 : turn;
            announced = turn;
            showing = true;
            notice = first ? 0 : 2.61f;
            if (first && !still && !knight)
            {
                var sound=text switch {
                    "강공격"=>heavy, "방어"=>guard, "공격 강화"=>power, "반사"=>reflect,
                    "행동 미공개"=>veil, _=>strike
                };
                if (special || !tactic)
                    Sound(special && !encounter.IntentHidden ? PatternClip(encounter.Boss.Move) : sound,
                        special ? .48f : second ? .5f : .47f);
            }
        }

        void FinishCue()
        {
            if (!showing) return;
            plateCueTime = -1;
            showing = detail = false;
            if (knight && knight.Chapel) knight.Chapel.Erase();
            if (compass!=null) compass.EndForecast();
        }
        void Suppress()
        {
            FinishCue();
            FinishAction();
            if (panelInUse && compass!=null) compass.ReleaseForecast();
            panelInUse=locking=false;
        }
        // 적이 실제 행동하는 동안만, 그 턴에 보여 준 예고와 겹치는 자막을 거둔다.
        bool RepeatedAction(string tag) =>
            hud.turnBanner.ShowingEnemy && forecastTurn == hud.turnBanner.EnemyTurn &&
            actors.HatchAge < 0 && actors.PatternBeat?.Entrance != true &&
            tag is "발동" or "연계" or "약화" or "흡수";

        void RaiseTurnRibbon()
        {
            if (turnRibbon || hud.turnBanner.transform is not RectTransform ribbon) return;
            turnRibbon = ribbon;
            ribbonHome = ribbon.anchoredPosition;
            ribbon.anchoredPosition = new Vector2(0, -52);
        }

        void RestoreTurnRibbon()
        {
            if (turnRibbon) turnRibbon.anchoredPosition = ribbonHome;
            turnRibbon = null;
        }

        public void Dispose()
        {
            if(disposed)return;
            RestoreTurnRibbon();
            ShowLimitNotice(false);
            if (counter && counterHome)
            {
                var label=counter.rectTransform;
                label.SetParent(counterHome,false);
                label.SetSiblingIndex(counterOrder);
                label.anchoredPosition=counterPosition;
            }
            disposed=true;
            stopListening?.Invoke();
            if (actors && actors.BossAccent == VoiceAction) actors.BossAccent = null;
            if (actors && actors.ReducePatternMotion == ShortCast) actors.ReducePatternMotion = null;
            battle.BattleEnded-=Conclude;
            RenderPipelineManager.beginContextRendering-=Render;
            RenderPipelineManager.endContextRendering-=RestoreDive;
            RestoreDive(default, null);
            Suppress();
            CloseChapel(true);
            if (knight) return;
            ClearProps();
            if (hud && hud.BossEffects == this)
            {
                hud.BossEffects = null;
                hud.bagStatus.PendingVine = null;
            }
            relays.Clear();
            DisposeArrival();
            DisposeWind();
            DisposeGlass();
            heartwood?.Dispose();
            DisposeEarth();
            reflection?.Dispose();
            FreeScene();
        }
    }
}
