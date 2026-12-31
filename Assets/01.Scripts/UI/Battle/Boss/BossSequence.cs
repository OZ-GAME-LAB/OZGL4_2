using System;
using System.Collections.Generic;
using OZGL4.BattleCore;
using OZGL4.Monsters;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using static UnityEngine.Mathf;
using static UnityEngine.Object;

namespace GameLab.UI
{
    internal enum BossShot { Intro, Fall, Triumph, Shift }

    public sealed partial class RunSession
    {
        BossSequence sequence;
        BossField field;
        internal bool InBossShot=>sequence!=null || (resolving && SavingBags);
        ChaTierView shiftView;

        bool IsBossBattle => battle.Setup.Grade is MonsterGrade.MidBoss or MonsterGrade.FinalBoss;

        void BeginSequence(BossShot shot)
        {
            StopSequence(shot==BossShot.Shift);
            if (battle == null || !combat || battle != combat.Battle || !IsBossBattle ||
                combat.Stage.Spawned.Count != 1) return;
            if (shot == BossShot.Intro && combat.TryGetComponent(out shiftView))
                shiftView.BossShiftStarting += BeginShift;
            if (shot==BossShot.Intro)
            {
                try { field=BossField.Begin(this); }
                catch (Exception e) { Debug.LogException(e); }
            }
            if (Root.reduceMotion) return;
            if (shot == BossShot.Intro && battle.Finished ||
                shot == BossShot.Shift && (battle.Finished || Root.HasModal || Root.IsBlocked) ||
                shot == BossShot.Fall && battle.Phase != BattlePhase.Won ||
                shot == BossShot.Triumph && (battle.Phase != BattlePhase.Lost || battle.EnemyHp <= 0)) return;

            var grade = battle.Setup.Grade;
            var unit = combat.Stage.Spawned[0].Unit;
            if (!unit || unit.Grade != grade || !unit.TryGetComponent<MonsterAppearance>(out var model) ||
                !model.Attack || !model.Move || !combat.TryGetComponent<BattleStageDirector>(out var stage) ||
                !stage.view || !combat.TryGetComponent<ChaTierView>(out var actors) || !actors.ground) return;

            bool dragon = grade == MonsterGrade.FinalBoss;
            // 실제 편성에 다른 보스가 들어오면 그 모델에 맞지 않는 동작을 재생하지 않는다.
            unit.TryGetComponent<BernKnight>(out var knight);
            if (!knight && model.Attack.name != (dragon ? "BreatheFire" : "PunchBigLeft")) return;
            if (knight && (!knight.procession || !knight.vow)) return;
            var body = shot == BossShot.Fall ? model.DefeatVisual : model;
            if (!body || !body.isActiveAndEnabled || !body.Model || !body.Facing) return;
            sequence = new BossSequence();
            try { sequence.Begin(this, stage, actors, body, dragon, shot, knight); }
            catch (Exception e) { Debug.LogException(e); StopSequence(); }
        }

        // HUD가 발밑 표식을 그리기 전에 한 번만 전환한다. 건너뛴 연출은 다시 시작하지 않는다.
        void BeginShift()
        {
            if (sequence == null && fighting && !resolving) BeginSequence(BossShot.Shift);
        }

        void LateUpdate()
        {
            if (sequence == null) return;
            try
            {
                if (combat && battle == combat.Battle && sequence.Advance()) return;
            }
            catch (Exception e) { Debug.LogException(e); }
            bool resolved = sequence.Revealed && combat && combat.Battle == battle && resolving;
            ReleaseShot();
#if UNITY_EDITOR
            if (InTrial) return;
#endif
            if (resolved) FinishResolution();
        }

        void StopSequence(bool holdField=false)
        {
            if (!holdField) { field?.Release(); field = null; }
            if (shiftView) shiftView.BossShiftStarting -= BeginShift;
            shiftView = null;
            ReleaseShot();
        }

        void ReleaseShot()
        {
            var previous = sequence;
            sequence = null;
            previous?.Restore();
        }
    }

    public sealed partial class UiShowcase
    {
        // 전투 패널을 끄면 머리말이 별도 계층에서 0.184초 동안 퇴장한다.
        // 변신 첫 화면 위에 버튼과 층수가 남지 않도록 이번 퇴장만 즉시 마친다.
        internal void FinishBossHeaders()
        {
            headers?.Advance(0);
            headers?.Finish();
        }
    }

    // 표시는 LateUpdate에서 기존 모델 그래프가 대기 자세를 평가한 뒤에만 덧입힌다.
    // 지도 선택, 전투와 보상 처리는 모두 RunSession이 담당한다.
    internal sealed partial class BossSequence
    {
        RunSession run;
        UiRoot root;
        MonsterAppearance body;
        Camera camera;
        Transform head, hand, footL, footR, jaw;
        Terrain terrain;
        Renderer player;
        Transform hero;
        readonly List<Renderer> concealed = new();
        CinematicBars bars;
        bool playerHidden, dragon, blocked, showHud, started;
        BossShot shot;
        bool ending => shot == BossShot.Fall || shot == BossShot.Triumph;
        ChaTierView shift;
        int renderedFrame = -1;
        AnimationClip celebration;
        Vector3 origin, home;
        Quaternion basis, rotation;
        float lens, near, clock, duration;
        GameObject rig;
        AudioSource voice;
        Volume volume;
        VolumeProfile profile;
        DepthOfField focus;
        ColorAdjustments grade;

        Light key, edge, heat, bounce;
        BossParticles particles;

        Vector3 World(float x, float y, float z) => origin + basis * new Vector3(x, y, z);
        Vector3 Local(Transform joint) => Quaternion.Inverse(basis) * (joint.position - origin);
        float Ground(Vector3 point) => terrain.transform.position.y + terrain.SampleHeight(point);
        static float Ease(float a,float b,float t) => SmoothStep(0,1,InverseLerp(a,b,t));

        internal void Begin(RunSession owner, BattleStageDirector stage, ChaTierView actors,
            MonsterAppearance subject, bool fire, BossShot mode, BernKnight knight)
        {
            run = owner;
            root = owner.ui.root;
            body = subject;
            dragon = fire;
            bern = knight;
            shot = mode;
            if (shot == BossShot.Shift) shift = actors;
            if (!bern && shot == BossShot.Triumph)
            {
                var poses = Resources.Load<BossVictoryMotion>("GameLab/Boss/Triumph");
                if (!poses) return;
                celebration = fire ? poses.dragon : poses.treant;
                takeoff = poses.takeoff;
                if (!body.AddPresentationClip(celebration) || (fire && !body.AddPresentationClip(takeoff))) return;
            }
            terrain = actors.ground.GetComponent<Terrain>();
            camera = stage.view;
            home = camera.transform.position;
            rotation = camera.transform.rotation;
            lens = camera.fieldOfView;
            near = camera.nearClipPlane;
            var bones = body.Model.GetComponentsInChildren<Transform>(true);
            Transform Bone(string name) => Array.Find(bones, b => b.name == name);
            head = Bone(fire ? "YoungDragonHead" : "TreantHead");
            jaw = Bone("JawBone");
            hand = Bone(fire ? "YoungDragonLWingPalm" : "TreantLPalm");
            footL = Bone(fire ? "YoungDragonLArmPalm" : "TreantLFoot");
            footR = Bone(fire ? "YoungDragonRArmPalm" : "TreantRFoot");
            if (bern)
            {
                cortege = subject.Facing.GetComponentInChildren<BernProcession>(true);
                if (!cortege) return;
                head = cortege.soul;
                hand = Bone("hand_r");
                footL = Bone("foot_l");
                footR = Bone("foot_r");
            }
            if (!terrain || (dragon && !jaw) || !head || !hand || !footL || !footR) return;
            origin = subject.transform.position;
            origin.y = Ground(origin);
            basis = Quaternion.LookRotation(Vector3.ProjectOnPlane(actors.player.position - origin, Vector3.up));
            if (dragon && shot == BossShot.Intro)
            {
                var poses = Resources.Load<BossVictoryMotion>("GameLab/Boss/Triumph");
                if (!poses || !PrepareArrival(poses.glide, poses.flight, poses.landing)) return;
            }
            hero = actors.player;
            player = hero.GetComponent<Renderer>();
            if (player) { playerHidden = player.forceRenderingOff; if (!ending) player.forceRenderingOff = true; }
            if (shift || bern && !ending) HideGear(hero);
            if (ending)
            {
                if (shot == BossShot.Fall) body.DefeatTime = 0;
                duration = shot == BossShot.Fall ? 2.8f : 3.6f;
            }
            else
            {
                duration = shift ? 4 : 6.4f;
                showHud = run.battlePanel.gameObject.activeSelf;
                run.battlePanel.battle.HideForSettings();
                if (shift && showHud || bern && shot == BossShot.Intro) run.ui.FinishBossHeaders();
            }

            if (bern) PrepareKnight();
            bars = new CinematicBars(root.screens);
            rig = new GameObject("Boss shot");
            rig.transform.SetParent(run.transform, false);
            voice = rig.AddComponent<AudioSource>();
            voice.playOnAwake = false;
            voice.clip = bern ? KnightSound() : Resources.Load<AudioClip>("GameLab/Boss/" +
                (shift ? (fire ? "Molten" : "Upheaval") :
                 shot == BossShot.Triumph ? (fire ? "Dominion" : "TimberRoar") :
                 ending ? (fire ? "Ash" : "Break") : (fire ? "Furnace" : "Timber")));
            voice.outputAudioMixerGroup = root.voice ? root.voice.outputAudioMixerGroup : null;
            if (!bern) particles = new BossParticles(camera, terrain);
            Lighting();
            if (ending) rig.SetActive(false);
            camera.nearClipPlane = .08f;
            if (shift && dragon) shift.BossShiftPosed += BraceShift;
            if (shift || bern) RenderPipelineManager.beginContextRendering += DrawShift;
        }

        internal bool Revealed { get; private set; }
        void HideGear(Transform actor)
        {
            // 무기와 방패는 몸체와 다른 하위 렌더러다. 이미 숨긴 장비의 상태는 바꾸지 않는다.
            if (!actor) return;
            foreach (var part in actor.GetComponentsInChildren<Renderer>(true))
            {
                if (part.forceRenderingOff || !(part is MeshRenderer || part is SkinnedMeshRenderer)) continue;
                part.forceRenderingOff = true;
                concealed.Add(part);
            }
        }

        void RevealGear()
        {
            foreach (var part in concealed)
                if (part) part.forceRenderingOff = false;
            concealed.Clear();
        }

        internal void Reveal()
        {
            if (player) player.forceRenderingOff = true;
            HideGear(hero);
            Revealed = true;
        }

        internal bool Advance()
        {
            if (!rig || !body || !body.isActiveAndEnabled || !camera || !terrain || root.reduceMotion ||
                !run.combat.isActiveAndEnabled || run.combat.Battle.Finished != ending) return false;

            if (ending && !Revealed) return true;
            if (shot == BossShot.Shift)
            {
                if (!shift || !shift.isActiveAndEnabled || shift.BossShiftTime < 0 || root.HasModal) return false;
                clock = shift.BossShiftTime;
                voice.pitch = Clamp(Time.timeScale, 0, 3);
            }
            if (!rig.activeSelf) rig.SetActive(true);
            // RunMapGate가 자신의 입력 차단을 반환한 프레임부터 재생한다.
            bool waiting = !blocked && root.IsBlocked;
            if (!waiting && !blocked && root.inputBlocker)
            {
                root.inputBlocker.gameObject.SetActive(true);
                blocked = true;
            }
            if (!waiting)
            {
                var keys = Keyboard.current;
                if (clock > .12f && (keys?.escapeKey.wasPressedThisFrame == true ||
                    keys?.spaceKey.wasPressedThisFrame == true || Gamepad.current?.buttonSouth.wasPressedThisFrame == true ||
                    Pointer.current?.press.wasPressedThisFrame == true)) return false;
                voice.volume = root.muted || !root.style || !root.style.sounds ? 0 :
                    Clamp01(root.volume) * root.style.sounds.volume * .85f;
                if (!started)
                {
                    if (voice.clip) voice.Play();
                    started = true;
                }
                // In fixed-frame recordings the sound advances with the capture clock.
                else if (!shift) clock += BattleOrnament.FrameStep;
            }
            if (clock >= duration) return false;
            float enter = Ease(0,ending?.32f:.56f,clock);
            float leave = Ease(duration-(ending?.38f:.58f),duration,clock);
            bars.Draw(.096f*enter*(1-leave));
            if (bern) StageKnight();
            else if (!shift) Draw();
            return true;
        }

        // 두 LateUpdate의 호출 순서와 상관없이 변신 자세가 완성된 뒤 전투 카메라만 따라간다.
        void DrawShift(ScriptableRenderContext context, List<Camera> cameras)
        {
            if (!camera || !rig || !rig.activeSelf || (!shift && !bern) || !head || renderedFrame == Time.frameCount || !cameras.Contains(camera)) return;
            renderedFrame = Time.frameCount;
            Draw();
        }

        void Draw()
        {
            if (bern)
            {
                DrawKnight();
                return;
            }
            if (shot == BossShot.Triumph) Triumph(clock);
            else if (shot == BossShot.Shift) TransformBoss(clock);
            else if (ending) Fall(clock);
            else if (dragon) Arrival(clock);
            else Punch(clock);
            var aim = spine ? Vector3.Lerp(spine.position,head.position,.53f) :
                shot == BossShot.Fall ? head.position :
                Vector3.Lerp(World(0,1.37f,0),head.position,.51f);
            key.transform.LookAt(aim);
            particles.Draw(clock);
        }

        internal void Restore()
        {
            if (bern || shot == BossShot.Shift)
                RenderPipelineManager.beginContextRendering -= DrawShift;
            if (bern) ReturnKnight();
            if (shot == BossShot.Shift)
            {
                if (shift && dragon) shift.BossShiftPosed -= BraceShift;
                // 이미 호출 목록에 담긴 마지막 렌더 콜백은 복구한 렌즈를 다시 덮어쓰지 않는다.
                shift = null;
            }
            RestoreFacing();
            RestoreLens();
            bars?.Release();
            bars = null;
            if (camera)
            {
                camera.transform.SetPositionAndRotation(home, rotation);
                camera.fieldOfView = lens;
                camera.nearClipPlane = near;
            }
            RevealGear();
            if (player) player.forceRenderingOff = playerHidden;
            if (shot != BossShot.Shift && body && body.isActiveAndEnabled && (shot != BossShot.Fall || body.DefeatTime.HasValue))
            {
                if (shot == BossShot.Fall) body.EndDefeat();
                else if (!bern && !body.Reacting) body.SamplePresentation(null,0,0,null,0,0,Vector3.zero);
            }
            if (blocked && root && root.inputBlocker) root.inputBlocker.gameObject.SetActive(false);
            if (showHud && run && run.isActiveAndEnabled && run.battlePanel) run.battlePanel.gameObject.SetActive(true);
            if (rig) { rig.SetActive(false); Destroy(rig); }
            if (profile)
            {
                foreach (var part in profile.components) Destroy(part);
                Destroy(profile);
            }
            particles?.Dispose();
        }

        void Lighting()
        {
            Light Lamp(string name,Color color,float range,float power)
            {
                var lamp = new GameObject(name).AddComponent<Light>();
                lamp.transform.SetParent(rig.transform, false);
                lamp.type = LightType.Point;
                lamp.color = color;
                lamp.range = range;
                lamp.intensity = power;
                return lamp;
            }
            key = Lamp("Firelight",dragon ? new Color(1,.56f,.27f) : new Color(1,.68f,.34f),10,0);
            key.transform.position = World(-3.1f,4.52f,3.45f);
            edge = Lamp("Canopy",dragon ? new Color(.28f,.55f,1) : new Color(.26f,.83f,.94f),11,0);
            edge.transform.position = World(2.6f,5.1f,-1.67f);
            if (dragon)
            {
                heat = Lamp("Throat",new Color(1,.36f,.055f),4,0);
                bounce = Lamp("Flame bounce",new Color(1,.48f,.12f),8,0);
            }
            volume = rig.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 100;
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            volume.sharedProfile = profile;
            var vignette = profile.Add<Vignette>();
            vignette.intensity.Override(.36f);
            vignette.smoothness.Override(.57f);
            grade = profile.Add<ColorAdjustments>();
            grade.contrast.Override(12);
            grade.saturation.Override(3);
            var bloom = profile.Add<Bloom>();
            bloom.threshold.Override(1.09f);
            bloom.intensity.Override(.39f);
            bloom.scatter.Override(.63f);
            bloom.highQualityFiltering.Override(true);
            focus = profile.Add<DepthOfField>();
            focus.mode.Override(DepthOfFieldMode.Bokeh);
            focus.bladeCount.Override(7);
            focus.bladeCurvature.Override(.83f);
            var tones = profile.Add<SplitToning>();
            tones.shadows.Override(dragon ? new Color(.446f,.477f,.546f) : new Color(.447f,.51f,.522f));
            tones.highlights.Override(dragon ? new Color(.552f,.494f,.437f) : new Color(.56f,.517f,.449f));
            // 주광 한 개에만 그림자를 켠다. 점광원 여섯 면 대신 보스 쪽 한 면만 그리면 된다.
            key.type = LightType.Spot;
            key.spotAngle = 116;
            key.innerSpotAngle = 79;
            key.shadows = LightShadows.Soft;
            key.shadowStrength = .55f;
            key.shadowBias = .045f;
            key.shadowNormalBias = .26f;
        }

        UniversalAdditionalCameraData shotCamera;
        AntialiasingMode previousAA;
        AntialiasingQuality previousQuality;
        bool previousDither;

        void RestoreLens()
        {
            if (!shotCamera) return;
            shotCamera.antialiasing = previousAA;
            shotCamera.antialiasingQuality = previousQuality;
            shotCamera.dithering = previousDither;
            shotCamera = null;
        }

        void LightStage(float t)
        {
            // 같은 카메라로 전투를 재개한다. 전역 품질 설정과 렌더 파이프라인 자산은 그대로 둔다.
            if (!shotCamera && camera.TryGetComponent(out shotCamera))
            {
                previousAA = shotCamera.antialiasing;
                previousQuality = shotCamera.antialiasingQuality;
                previousDither = shotCamera.dithering;
                if (previousAA == AntialiasingMode.None || previousAA == AntialiasingMode.FastApproximateAntialiasing)
                {
                    shotCamera.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                    shotCamera.antialiasingQuality = AntialiasingQuality.High;
                }
                shotCamera.dithering = true;
            }
            if (bern)
            {
                ChapelLights(t);
                return;
            }
            float dusk = shot == BossShot.Fall ? Ease(1.18f,2.8f,t) : 0;
            grade.postExposure.Override((dragon ? -.12f : .28f) - .64f*dusk);
            key.intensity = (dragon ? 69 : 121)*(1-.64f*dusk);
            edge.intensity = (dragon ? 184 : 168)*(1-.48f*dusk);
            // 머리가 지면에 닿을 때까지 주광과 역광이 얼굴을 따라간다.
            if (shot != BossShot.Fall) return;
            float follow = Ease(.39f,1.28f,t);
            var at = Local(head);
            key.transform.position = Vector3.Lerp(World(-3.1f,4.52f,3.45f),
                World(at.x+2.1f,at.y+2.5f,at.z+1.5f),follow);
            edge.transform.position = Vector3.Lerp(World(2.6f,5.1f,-1.67f),
                World(at.x-2.7f,at.y+2.7f,at.z-1.2f),follow);
        }

        void Frame(Vector3 eye,Vector3 at,float fov,float roll=0,float shock=0,float exit=0)
        {
            LightStage(clock);
            var position = origin + basis * eye;
            position.y = Max(Ground(position)+.29f,position.y);
            var target = origin + basis * at;
            var look = Quaternion.LookRotation(target-position);
            if (!root.ScreenShake) shock = 0;
            position += look * new Vector3(Sin(clock*97)*.042f,Sin(clock*68)*.069f,0)*shock;
            look *= Quaternion.Euler(0,0,roll+.7f*Sin(clock*39)*shock);
            float distance = Vector3.Distance(position,target);
            // 복귀할 때 조명과 후처리 모두 같은 프레임에 전투 상태에 도달한다.
            var fade = (1-exit)*(1-exit);
            key.intensity *= fade;
            edge.intensity *= fade;

            float field = Lerp(fov, lens, exit);
            var facing = Quaternion.Slerp(look, rotation, exit);
            var eyeWorld = Vector3.Lerp(position, home, exit);
            if (!ending && exit > 0 && exit < 1 && !camera.orthographic)
            {
                // 보스가 화면 아래로 쏠렸다가 튀지 않게 피사체의 화면 위치와 보이는 크기를 잇는다.
                var from = Quaternion.Inverse(look) * (target - position);
                var to = Quaternion.Inverse(rotation) * (target - home);
                float heightA = from.z * Tan(.5f * Deg2Rad * fov);
                float heightB = to.z * Tan(.5f * Deg2Rad * lens);
                if (heightA > .01f && heightB > .01f)
                {
                    float height = 1f / Lerp(1f / heightA, 1f / heightB, exit);
                    var offset = Vector3.Lerp(from / heightA, to / heightB, exit) * height;
                    offset.z = height / Tan(.5f * Deg2Rad * field);
                    eyeWorld = target - facing * offset;
                    distance = offset.magnitude;
                }
            }
            // 얼굴을 가까이 잡을수록 심도를 얕게 하고 전투로 돌아가기 전에 조리개를 닫는다.
            float depth = 1 - Ease(27,44,fov);
            focus.focusDistance.Override(distance);
            focus.focalLength.Override(Lerp(Clamp(Sqrt(distance * (1400+1180*depth)),48,128),16,exit));
            focus.aperture.Override(Lerp(bern ? LensStop(clock) : 2.45f,14,exit));
            volume.weight = 1-exit;
            camera.transform.SetPositionAndRotation(eyeWorld, facing);
            camera.fieldOfView = field;
        }
    }
}
