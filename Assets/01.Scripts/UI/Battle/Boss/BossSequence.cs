using System;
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
    internal enum BossShot { Intro, Fall, Triumph }

    public sealed partial class RunSession
    {
        BossSequence sequence;

        bool IsBossBattle => battle.Setup.Grade is MonsterGrade.MidBoss or MonsterGrade.FinalBoss;

        void BeginSequence(BossShot shot)
        {
            StopSequence();
            if (Root.reduceMotion || battle == null || battle != combat.Battle || !IsBossBattle ||
                combat.Stage.Spawned.Count != 1) return;
            if (shot == BossShot.Intro && battle.Finished ||
                shot == BossShot.Fall && battle.Phase != BattlePhase.Won ||
                shot == BossShot.Triumph && (battle.Phase != BattlePhase.Lost || battle.EnemyHp <= 0)) return;

            var grade = battle.Setup.Grade;
            var unit = combat.Stage.Spawned[0].Unit;
            if (!unit || unit.Grade != grade || !unit.TryGetComponent<MonsterAppearance>(out var model) ||
                !model.Attack || !model.Move || !combat.TryGetComponent<BattleStageDirector>(out var stage) ||
                !stage.view || !combat.TryGetComponent<ChaTierView>(out var actors) || !actors.ground) return;

            bool dragon = grade == MonsterGrade.FinalBoss;
            // 실제 편성에 다른 보스가 들어오면 그 모델에 맞지 않는 동작을 재생하지 않는다.
            if (model.Attack.name != (dragon ? "BreatheFire" : "PunchBigLeft")) return;
            var body = shot == BossShot.Fall ? model.DefeatVisual : model;
            if (!body || !body.isActiveAndEnabled || !body.Model || !body.Facing) return;
            sequence = new BossSequence();
            try { sequence.Begin(this, stage, actors, body, dragon, shot); }
            catch (Exception e) { Debug.LogException(e); StopSequence(); }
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
            StopSequence();
            if (resolved) FinishResolution();
        }

        void StopSequence()
        {
            var previous = sequence;
            sequence = null;
            previous?.Restore();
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
        CinematicBars bars;
        bool playerHidden, dragon, blocked, showHud, started;
        BossShot shot;
        bool ending => shot != BossShot.Intro;
        AnimationClip celebration;
        Vector3 origin, home;
        Quaternion basis, rotation;
        float lens, near, clock, duration;
        GameObject rig;
        AudioSource voice;
        Volume volume;
        VolumeProfile profile;
        DepthOfField focus;
        float keyPower, rimPower;

        Light key, edge, heat, bounce;
        BossParticles particles;

        Vector3 World(float x, float y, float z) => origin + basis * new Vector3(x, y, z);
        Vector3 Local(Transform joint) => Quaternion.Inverse(basis) * (joint.position - origin);
        float Ground(Vector3 point) => terrain.transform.position.y + terrain.SampleHeight(point);
        static float Ease(float a,float b,float t) => SmoothStep(0,1,InverseLerp(a,b,t));

        internal void Begin(RunSession owner, BattleStageDirector stage, ChaTierView actors,
            MonsterAppearance subject, bool fire, BossShot mode)
        {
            run = owner;
            root = owner.ui.root;
            body = subject;
            dragon = fire;
            shot = mode;
            if (shot == BossShot.Triumph)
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
            if (!terrain || (dragon && !jaw) || !head || !hand || !footL || !footR) return;
            origin = subject.transform.position;
            origin.y = Ground(origin);
            basis = Quaternion.LookRotation(Vector3.ProjectOnPlane(actors.player.position - origin, Vector3.up));
            player = actors.player.GetComponent<Renderer>();
            if (player) { playerHidden = player.forceRenderingOff; if (!ending) player.forceRenderingOff = true; }
            if (ending)
            {
                if (shot == BossShot.Fall) body.DefeatTime = 0;
                duration = shot == BossShot.Fall ? 2.8f : 3.6f;
            }
            else
            {
                duration = 6.4f;
                showHud = run.battlePanel.gameObject.activeSelf;
                run.battlePanel.battle.HideForSettings();
            }

            bars = new CinematicBars(root.screens);
            rig = new GameObject("Boss shot");
            rig.transform.SetParent(run.transform, false);
            voice = rig.AddComponent<AudioSource>();
            voice.playOnAwake = false;
            voice.clip = Resources.Load<AudioClip>("GameLab/Boss/" +
                (shot == BossShot.Triumph ? (fire ? "Dominion" : "TimberRoar") :
                 ending ? (fire ? "Ash" : "Break") : (fire ? "Furnace" : "Timber")));
            voice.outputAudioMixerGroup = root.voice ? root.voice.outputAudioMixerGroup : null;
            particles = new BossParticles(camera, terrain);
            Lighting();
            if (ending) rig.SetActive(false);
            camera.nearClipPlane = .08f;
        }

        internal bool Revealed { get; private set; }
        internal void Reveal()
        {
            if (player) player.forceRenderingOff = true;
            Revealed = true;
        }

        internal bool Advance()
        {
            if (!rig || !body || !body.isActiveAndEnabled || !camera || !terrain || root.reduceMotion ||
                !run.combat.isActiveAndEnabled || run.combat.Battle.Finished != ending) return false;

            if (ending && !Revealed) return true;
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
                else clock += Time.unscaledDeltaTime;
            }
            if (clock >= duration) return false;
            float enter = Ease(0,ending?.32f:.56f,clock);
            float leave = Ease(duration-(ending?.38f:.58f),duration,clock);
            bars.Draw(.096f*enter*(1-leave));

            if (shot == BossShot.Triumph) Triumph(clock);
            else if (ending) Fall(clock);
            else if (dragon) Breath(clock);
            else Punch(clock);
            particles.Draw(clock);
            return true;
        }

        internal void Restore()
        {
            bars?.Release();
            bars = null;
            if (camera)
            {
                camera.transform.SetPositionAndRotation(home, rotation);
                camera.fieldOfView = lens;
                camera.nearClipPlane = near;
            }
            if (player) player.forceRenderingOff = playerHidden;
            if (body && body.isActiveAndEnabled && (shot != BossShot.Fall || body.DefeatTime.HasValue))
            {
                if (shot == BossShot.Fall) body.EndDefeat();
                else if (!body.Reacting) body.SamplePresentation(null,0,0,null,0,0,Vector3.zero);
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
            key = Lamp("Firelight",new Color(1,.59f,.26f),10,60);
            key.transform.position = World(-3.1f,3.3f,3.45f);
            edge = Lamp("Canopy",new Color(.31f,.61f,1),11,105);
            keyPower = key.intensity;
            rimPower = edge.intensity;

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
            var grade = profile.Add<ColorAdjustments>();
            grade.contrast.Override(12);
            grade.saturation.Override(-7);
            var bloom = profile.Add<Bloom>();
            bloom.threshold.Override(1.05f);
            bloom.intensity.Override(.38f);
            bloom.scatter.Override(.59f);
            focus = profile.Add<DepthOfField>();
            focus.mode.Override(DepthOfFieldMode.Gaussian);
            focus.gaussianMaxRadius.Override(1.35f);
        }

        void Frame(Vector3 eye,Vector3 at,float fov,float roll=0,float shock=0,float exit=0)
        {
            var position = origin + basis * eye;
            position.y = Max(Ground(position)+.29f,position.y);
            var target = origin + basis * at;
            var look = Quaternion.LookRotation(target-position);
            position += look * new Vector3(Sin(clock*97)*.042f,Sin(clock*68)*.069f,0)*shock;
            look *= Quaternion.Euler(0,0,roll+.7f*Sin(clock*39)*shock);
            float distance = Vector3.Distance(position,target);
            // 전투 조명으로 돌아갈 때 바닥과 등을 비추던 빛이 한 프레임에 꺼지지 않게 한다.
            if (!ending && exit > 0)
            {
                float power = (1 - exit) * (1 - exit);
                key.intensity = keyPower * power;
                edge.intensity = rimPower * power;
            }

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
            focus.gaussianStart.Override(distance+1.6f);
            focus.gaussianEnd.Override(distance+8);
            volume.weight = 1-exit;
            camera.transform.SetPositionAndRotation(eyeWorld, facing);
            camera.fieldOfView = field;
        }
    }
}
