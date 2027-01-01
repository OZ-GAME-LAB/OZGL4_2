using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace OZGL4.Monsters
{
    // 전투가 결정한 접촉 시각에 포즈만 맞춘다. 피해와 턴은 기존 호출자가 처리한다.
    [DisallowMultipleComponent]
    public sealed class MonsterAppearance : MonoBehaviour
    {
        [SerializeField] Animator animator;
        [SerializeField] Transform facing;
        [SerializeField] AnimationClip idle, attack, move, hit, death;
        [SerializeField, Range(.05f, .95f)] float contact = .5f;
        [SerializeField, Min(.01f)] float attackSeconds = 1;
        [SerializeField, Min(.01f)] float blendSeconds = .16f;
        [SerializeField, Min(.01f)] float speed = 5.6f;
        [SerializeField, Min(0)] float strikeReach;
        [SerializeField] AnimationClip charge;
        [SerializeField] Mesh horns;
        [SerializeField] Material glow;

        [SerializeField] MonsterGroggy groggy;
        Transform[] groggyJoints;
        float groggyFrame, releaseFrom;
        // 12/26 전찬우 · 그로기 진입과 피격 반동을 명중 시점에 맞춤. AI 검토 시 사용자에게 공유.
        // bool releasing;
        bool releasing, stagedBoss;
        float entryFrames, defeatHold;
        // 그로기 상태에서 쓰러졌는지
        bool fellGroggy;

        // 공격이 닿은 프레임에만 호출한다. 보스 컷신은 별도의 DefeatTime을 그대로 쓴다.
        internal void AccentContact(bool stagger, bool boss)
        {
            if (stagger)
            {
                if (!IsGroggy || releasing || groggyFrame >= 0) return;
                entryFrames = Mathf.Min(entryFrames, .05f * groggy.fps);
                groggyFrame = -entryFrames;
                return;
            }
            var body = isActiveAndEnabled ? this : DefeatVisual;
            if (body && body.Dying && !body.DefeatTime.HasValue)
                body.defeatHold = boss ? .058f : .042f;
        }
        public bool IsGroggy { get; private set; }

        // 전투 판정과 지속 턴은 호출자가 결정한다. 같은 요청을 반복해도 다시 시작하지 않는다.
        public bool SetGroggy(bool active)
        {
            if (!graph.IsValid() || Dying || !groggy) return false;
            if (active)
            {
                if (IsGroggy && !releasing) return true;
                groggyJoints ??= groggy.Bind(animator.transform);
                if (groggyJoints == null) return false;
                SetCharging(false);
                Set(Pose.Idle);
                // groggyFrame = -Mathf.Ceil(blendSeconds * groggy.fps);
                entryFrames = Mathf.Ceil(blendSeconds * groggy.fps);
                groggyFrame = -entryFrames;
                releasing = false;
                IsGroggy = true;
            }
            else if (IsGroggy && !releasing)
            {
                releaseFrom = groggyFrame;
                groggyFrame = groggy.recover;
                releasing = true;
            }
            return true;
        }

        [ContextMenu("Groggy/Enter")]
        void EnterGroggy() => SetGroggy(true);

        [ContextMenu("Groggy/Recover")]
        void RecoverGroggy() => SetGroggy(false);

        void ApplyGroggy()
        {
            float blend = Mathf.Max(.001f, blendSeconds * groggy.fps);
            if (releasing)
            {
                float t = Mathf.Approximately(releaseFrom, groggy.hold) ? 1 : Mathf.SmoothStep(0, 1, (groggyFrame - groggy.recover) / blend);
                if (t < 1) groggy.Apply(groggyJoints, Mathf.Max(0, releaseFrom), Mathf.SmoothStep(1, 0, -releaseFrom / blend));
                groggy.Apply(groggyJoints, Mathf.Min(groggyFrame, groggy.Last), t * Mathf.SmoothStep(1, 0, (groggyFrame - groggy.Last) / blend));
            }
            // else groggy.Apply(groggyJoints, Mathf.Max(0, groggyFrame), Mathf.SmoothStep(1, 0, -groggyFrame / blend));
            else
            {
                float frame = Mathf.Max(0, groggyFrame);
                // 쓰러지기 시작하는 구간만 앞당기고, 버티기와 회복은 원래 키에 합류한다.
                if (entryFrames < blend && frame < groggy.hold)
                {
                    float remaining = 1 - frame / groggy.hold;
                    frame += .86f * frame * remaining * remaining;
                }
                groggy.Apply(groggyJoints, frame, Mathf.SmoothStep(1, 0, -groggyFrame / Mathf.Max(.001f, entryFrames)));
            }

            float step = Time.deltaTime * groggy.fps;
            groggyFrame += Mathf.Approximately(step, 1f) ? 1f : step;
            if (releasing)
            {
                if (groggyFrame >= groggy.Last + blend) IsGroggy = false;
            }
            else if (groggyFrame >= groggy.recover)
                groggyFrame = groggy.hold + Mathf.Repeat(groggyFrame - groggy.hold, groggy.recover - groggy.hold);
        }

        enum Pose { Idle, Attack, Move, Hit, Death, Charge }
        float[] previous;
        float transition, attackTime, chargingTime;
        bool charging, reverse;
        internal const float ChargePoseTime = .84f;
        SkinnedMeshRenderer[] skins;
        SkinnedMeshRenderer lightMesh;
        MaterialPropertyBlock lightColor;
        TreantStance treeStance;

        MonsterFooting footing;
        TreantGrowth treant;
        SkinnedMeshRenderer fallenBark;
        float lastBarkWeight;
        SkinnedMeshRenderer[] contactSkins;
        Mesh sampleMesh;
        // 12/18 전찬우 수정 · 전투 맵별 모델 배율에 맞춘 접지
        // 후속 AI 인계 · 이 파일 검토 시 사용자에게 변경 내용과 이유 안내
        internal bool MeasureSoles { get; set; }
        internal bool EnteringField { get; set; }
        System.Collections.Generic.List<Vector3> soleVertices;
        float floorOffset;
        Vector3 originalPosition;
        static readonly int ChargePulse = Shader.PropertyToID("_Pulse");
        public bool Charging => charging;
        public float Windup => attackSeconds * contact / PlaybackRate;
        public float FollowThrough => attackSeconds / PlaybackRate - Windup;
        float PlaybackRate => directModel ? RoleTempo : 1f;
        public float TravelTime(float distance) => distance / (speed * PlaybackRate);

        Pose pose;
        AnimationClipPlayable[] tracks;
        AnimationMixerPlayable mixer;
        PlayableGraph graph;
        float elapsed;
        internal float IdlePhase { get; set; }
        bool hideAfterDeath, temporaryVisual;

        // 보스가 쓰러질 때는 이미 분리된 외형의 시간만 제어한다.
        internal MonsterAppearance DefeatVisual { get; private set; }
        internal float? DefeatTime { get; set; }
        // 마지막 일격의 정지 구간을 포함해 이번에 화면에 내보낸 자세의 시각을 읽는다.
        internal float FallTime => Dying ? (float)tracks[(int)Pose.Death].GetTime() : 0;

        internal float DeathLength => death.length;
        internal void EndDefeat()
        {
            gameObject.SetActive(false);
            if (temporaryVisual) Destroy(gameObject);
        }
        public bool Dying => pose == Pose.Death && graph.IsValid();

        [Header("Tier presentation")]
        [SerializeField] bool directModel, twoHandCast, roleMotion;
        [SerializeField] AnimationClip magic, heal, buff, flight;
        [SerializeField, Min(0)] float hoverHeight;
        [SerializeField, Range(.75f, 1.6f)] float roleTempo = 1.32f;
        [SerializeField, Min(.1f)] float strideLength = 3.2f;
        internal float RoleTempo => Mathf.Clamp(roleTempo, .75f, 1.6f);
        internal float StrideLength => Mathf.Max(.1f, strideLength);

        internal bool TwoHandCast => twoHandCast;
        internal bool HasRoleMotion => roleMotion;
        internal AnimationClip Magic => magic;
        internal AnimationClip Heal => heal;
        internal AnimationClip Buff => buff;
        internal AnimationClip Flight => flight;
        internal float HoverHeight => hoverHeight;
        internal AnimationClip Attack => attack;
        internal AnimationClip Move => move;
        internal float Reach => strikeReach;

        internal void SetGround(float height)
        {
            if (!directModel || !facing) return;
            facing.localPosition = originalPosition;
            floorOffset = height - facing.position.y;
            ResetPose();
        }

        // 보스가 이긴 경우에만 전용 동작을 기존 그래프에 추가한다.
        internal bool AddPresentationClip(AnimationClip clip)
        {
            if (!clip || !graph.IsValid() || Reacting) return false;
            foreach (var track in tracks)
                if (track.GetAnimationClip() == clip) return true;
            int slot = tracks.Length;
            var extra = AnimationClipPlayable.Create(graph, clip);
            extra.SetSpeed(0);
            mixer.SetInputCount(slot + 1);
            graph.Connect(extra, 0, mixer, slot);
            mixer.SetInputWeight(slot, 0);
            System.Array.Resize(ref tracks, slot + 1);
            System.Array.Resize(ref previous, slot + 1);
            tracks[slot] = extra;
            return true;
        }

        // 기존 그래프에서 대기, 이동, 행동을 합성한다. 피해 판정과 루트 위치는 바꾸지 않는다.
        // 다음 전체 자세 평가 전에 보조 클립의 관절 회전만 읽는다.
        internal bool SampleRotations(AnimationClip clip, float phase, System.Collections.Generic.List<Transform> joints, Quaternion[] rotations)
        {
            if (!graph.IsValid() || Reacting || IsGroggy) return false;
            int index = -1;
            for (int i = 0; i < tracks.Length; i++)
                if (tracks[i].GetAnimationClip() == clip) { index = i; break; }
            if (index < 0) return false;
            for (int i = 0; i < tracks.Length; i++) mixer.SetInputWeight(i, i == index ? 1 : 0);
            tracks[index].SetTime(clip.length * Mathf.Clamp01(phase));
            graph.Evaluate(0);
            for (int i = 0; i < joints.Count; i++) rotations[i] = joints[i].localRotation;
            return true;
        }

        internal void SamplePresentation(AnimationClip travel, float travelTime, float travelWeight,
            AnimationClip action, float actionTime, float actionWeight, Vector3 offset,
            MonsterSpeedProfile profile = null, bool airborne = false)
        {
            if (!graph.IsValid() || Reacting || IsGroggy) return;
            if (action == idle) actionWeight = 0;
            float rest = 1 - actionWeight;
            // 피격 직후 바로 행동하면 아직 대기로 돌아오는 중인 자세를 이어받는다.
            float baseWeight = rest * (1 - travelWeight);
            float recovery = fishMotion && pose == Pose.Idle && transition < blendSeconds
                ? mixer.GetInputWeight(hitTrack) * baseWeight : 0f;
            for (int i = 0; i < tracks.Length; i++)
            {
                if (i == hitTrack && recovery > 0f)
                {
                    mixer.SetInputWeight(i, recovery);
                    continue;
                }
                if (hitTiming != null && (i == hitReserve || i == hitReserve + 1))
                {
                    mixer.SetInputWeight(i, 0);
                    continue;
                }
                var clip = tracks[i].GetAnimationClip();
                float mix = 0;
                if (clip == idle) mix = baseWeight - recovery;
                else if (clip == action)
                {
                    tracks[i].SetTime(actionTime);
                    mix = actionWeight;
                }
                else if (clip == travel)
                {
                    tracks[i].SetTime(travelTime);
                    mix = rest * travelWeight;
                }
                mixer.SetInputWeight(i, mix);
            }
            facing.localPosition = originalPosition;
            graph.Evaluate(0);
            if (profile) offset += profile.Correction(facing);
            GroundModel(airborne || (travelWeight > 0 && travel == flight), rest * (1 - travelWeight), offset);
            facing.position += offset;
        }

        internal Animator Model => animator;
        internal Transform Facing => facing;
        // 12/18 전찬우 수정 · 돌진 중 명패에 수평 이동만 전달
        // 12/18 전찬우 수정 · 상위 노드 이동도 포함해 소환 위치 기준으로 계산
        // internal Vector3 HudTravel => facing && facing.parent
        //     ? Vector3.ProjectOnPlane(facing.position - facing.parent.TransformPoint(originalPosition), Vector3.up)
        internal Vector3 HudTravel => facing
            ? Vector3.ProjectOnPlane(facing.position - transform.position, Vector3.up)
            : Vector3.zero;
        internal ChaTierView MotionStage { get; set; }
        internal bool Reacting => pose == Pose.Hit || pose == Pose.Death;

        KnightVeil knight;
        // 베른의 피격은 들고 있는 무기의 자세로 복귀한다.
        internal AnimationClip HitGuard { get; set; }
        internal float RecoilTime => pose == Pose.Hit ? transition : -1f;
        FishmanMotion fishMotion;
        internal Vector3? StationaryCrown => fishMotion ? fishMotion.StationaryCrown : null;
        AnimationCurve hitTiming;
        int hitTrack, hitReserve;
        float hitBlend, hitStop;

        // 연속 찌르기 지원이 확정되면 피격 자세에서 바로 준비 자세로 섞는다.
        // ResetPose는 블렌드를 건너뛰므로 현재 피격 가중치를 유지하는 전환을 쓴다.
        internal void RecoverForFishmanVolley()
        {
            if (fishMotion && pose == Pose.Hit && !IsGroggy && graph.IsValid())
                Set(Pose.Idle);
        }

        // 12/25 전찬우 · 첫 반동이 보인 뒤 피격 자세만 잠깐 유지한다. 전투 시계와 종료 시각은 유지한다.
        internal void HoldReaction(float seconds)
        {
            if (pose == Pose.Hit && !IsGroggy && graph.IsValid())
                hitStop = Mathf.Max(hitStop, seconds);
            else if (!enabled && TryGetComponent<Knights.KnightRole>(out var role))
                role.Actor?.HoldHit(seconds);
        }

        void OnEnable()
        {
            if (!animator || !facing || !idle || !attack || !move || !hit || !death) return;
            knight = GetComponent<KnightVeil>();
            TryGetComponent(out fishMotion);
            if (directModel) animator.fireEvents = false;
            graph = PlayableGraph.Create(name);
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            var clips = charge ? new[] { idle, attack, move, hit, death, charge }
                               : new[] { idle, attack, move, hit, death };
            if (directModel)
                foreach (var clip in new[] { magic, heal, buff, flight })
                {
                    if (!clip || System.Array.IndexOf(clips, clip) >= 0) continue;
                    System.Array.Resize(ref clips, clips.Length + 1);
                    clips[clips.Length - 1] = clip;
                }
            if (directModel && TryGetComponent<MonsterSpeedProfile>(out var speedProfile))
            {
                stagedBoss = speedProfile.treantVfx || speedProfile.phaseAsset;
                if (speedProfile.treantVfx && treeStance == null)
                    treeStance = new TreantStance(animator.transform, facing);

                var all = new System.Collections.Generic.List<AnimationClip>(clips);
                foreach (var clip in speedProfile.Clips())
                    if (clip && !all.Contains(clip)) all.Add(clip);
                clips = all.ToArray();
            }
            // 12/25 전찬우 · 연타 중에도 직전 피격 자세를 유지한다. AI 검토 시 사용자에게 전환 방식 공유
            hitTrack = (int)Pose.Hit;
            hitReserve = clips.Length;
            hitTiming = directModel ? MonsterHitTiming.For(this, knight, hit) : null;
            if (hitTiming != null)
            {
                System.Array.Resize(ref clips, hitReserve + 2);
                clips[hitReserve] = clips[hitReserve + 1] = hit;
            }
            previous = new float[clips.Length];
            originalPosition = facing.localPosition;
            if (skins == null)
            {
                if (directModel) footing = animator.GetComponent<MonsterFooting>();
                TryGetComponent(out treant);
                skins = facing.GetComponentsInChildren<SkinnedMeshRenderer>();
                if (TryGetComponent<MonsterSpeedProfile>(out var profile) && profile.contactMeshes?.Length > 0)
                    contactSkins = System.Array.FindAll(skins, skin =>
                        System.Array.IndexOf(profile.contactMeshes, skin.name) >= 0);
                sampleMesh = new Mesh { name = "Ground sample" };
                var body = GetComponentInChildren<BoxCollider>();
                if (body) floorOffset = body.bounds.min.y - facing.position.y;
                if (charge && horns && glow) CreateHorns();
            }
            tracks = new AnimationClipPlayable[clips.Length];
            mixer = AnimationMixerPlayable.Create(graph, clips.Length);
            for (int i = 0; i < clips.Length; i++)
            {
                tracks[i] = AnimationClipPlayable.Create(graph, clips[i]);
                tracks[i].SetSpeed(0);
                graph.Connect(tracks[i], 0, mixer, i);
            }
            AnimationPlayableOutput.Create(graph, "Monster", animator).SetSourcePlayable(mixer);
            graph.Play();
            ResetPose();
        }

        void OnDisable()
        {
            IsGroggy = false;
            treeStance?.Apply(0);

            if (graph.IsValid()) graph.Destroy();
            if (skins != null && facing) facing.localPosition = originalPosition;
            SetCharging(false);
        }

        void OnDestroy()
        {
            if (sampleMesh) Destroy(sampleMesh);
        }

        void CreateHorns()
        {
            var skin = System.Array.Find(skins, r => r.bones.Length == horns.bindposeCount);
            if (!skin) return;
            lightMesh = new GameObject("Charge Light").AddComponent<SkinnedMeshRenderer>();
            lightMesh.transform.SetParent(skin.transform, false);
            lightMesh.gameObject.layer = skin.gameObject.layer;
            lightMesh.sharedMesh = horns;
            lightMesh.bones = skin.bones;
            lightMesh.rootBone = skin.rootBone;
            lightMesh.localBounds = skin.localBounds;
            lightMesh.sharedMaterial = glow;
            lightMesh.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lightMesh.enabled = false;
            lightColor = new MaterialPropertyBlock();
        }

        public void SetCharging(bool active)
        {
            charging = active && !IsGroggy && charge && graph.IsValid() && !Dying;
            chargingTime = 0;
            if (lightMesh) lightMesh.enabled = charging;
            if (charging) Set(Pose.Charge);
            else if (graph.IsValid() && pose == Pose.Charge) Set(Pose.Idle);
        }

        public void Face(Vector3 target)
        {
            if (!facing) return;
            var direction = Vector3.ProjectOnPlane(target - transform.position, Vector3.up);
            if (direction.sqrMagnitude > .0001f) facing.rotation = Quaternion.LookRotation(direction);
        }

        public void ResetPose()
        {
            IsGroggy = false;
            hideAfterDeath = false;
            if (!graph.IsValid()) return;
            SetCharging(false);
            Set(Pose.Idle);
            transition = blendSeconds;
            Sample(0);
        }

        internal void React(bool dead)
        {
            if (IsGroggy && !dead) return;
            if (dead) fellGroggy = IsGroggy && !releasing;
            IsGroggy = false;
            if (dead) SetCharging(false);
            if (!graph.IsValid()) return;
            if (!dead)
            {
                bool repeating = pose == Pose.Hit;
                if (hitTiming != null) treeStance?.Begin();

                if (knight) knight.CaptureStance(repeating);
                hitBlend = blendSeconds;
                if (hitTiming != null)
                {
                    // 그래프의 시계는 수동이다. 앞선 자세는 그 시각에 두고 빈 트랙으로 다음 타격을 시작한다.
                    hitTrack = (int)Pose.Hit;
                    float remaining = mixer.GetInputWeight(hitTrack);
                    for (int i = hitReserve; i < hitReserve + 2; i++)
                    {
                        float weight = mixer.GetInputWeight(i);
                        remaining += weight;
                        if (weight < mixer.GetInputWeight(hitTrack)) hitTrack = i;
                    }
                    hitBlend = repeating || remaining > 0 ? .095f : .08f;
                }
            }
            Set(dead ? Pose.Death : Pose.Hit);
        }

        // 스포너가 즉시 비활성화한 경우에만 외형을 분리해 기존 사망 그래프로 재생한다.
        // stand 이면 쓰러지지 않고 서서 기다리며, Collapse 를 부를 때 넘어진다.
        // internal GameObject PlayDefeatVisual(Transform parent, float floor)
        internal GameObject PlayDefeatVisual(Transform parent, float floor, bool stand = false)
        {
            if (!directModel || !facing || !death || gameObject.activeInHierarchy) return null;

            var visual = new GameObject("Defeat Visual");
            visual.SetActive(false);
            visual.transform.SetParent(parent, false);
            visual.transform.SetPositionAndRotation(facing.position, facing.rotation);
            var copy = visual.AddComponent<MonsterAppearance>();
            copy.facing = Instantiate(facing, visual.transform, true);
            copy.animator = copy.facing.GetComponentInChildren<Animator>(true);
            if (treant)
            {
                copy.fallenBark = treant.DressFall(copy.facing);
                if (copy.fallenBark && copy.fallenBark.enabled)
                    copy.lastBarkWeight = copy.fallenBark.GetBlendShapeWeight(0);
            }
            copy.directModel = true;
            copy.MeasureSoles = MeasureSoles || fishMotion;
            copy.idle = idle;
            copy.move = move;
            copy.attack = attack;
            copy.hit = hit;
            copy.death = death;
            copy.blendSeconds = blendSeconds;

            if (knight) knight.AttachToDefeat(copy);
            visual.SetActive(true);
            copy.SetGround(floor);
            // copy.React(true);
            // copy.HideAfterDeath();
            if (stand) copy.StandLike(this);
            else copy.Collapse();
            copy.temporaryVisual = true;
            DefeatVisual = copy;
            return visual;
        }

        // 사망 동작을 시작하고 끝나면 모습을 감춘다.
        internal void Collapse()
        {
            React(true);
            HideAfterDeath();
        }

        // 쓰러지기 직전의 대기 박자와 그로기 자세를 이어받는다.
        void StandLike(MonsterAppearance origin)
        {
            IdlePhase = origin.IdlePhase;
            groggy = origin.groggy;
            stagedBoss = origin.stagedBoss || origin.knight;
            if (origin.fellGroggy && SetGroggy(true)) groggyFrame = origin.groggyFrame;
            AdvancePose(0);
        }

        public void HideAfterDeath()
        {
            if (Dying && elapsed < death.length) hideAfterDeath = true;
            else gameObject.SetActive(false);
        }

        void Set(Pose next)
        {
            pose = next;
            // hitStop = 0;
            hitStop = defeatHold = 0;
            elapsed = transition = 0;
            for (int i = 0; i < tracks.Length; i++) previous[i] = mixer.GetInputWeight(i);
        }

        void Sample(float time)
        {
            int target = pose == Pose.Hit ? hitTrack : (int)pose;
            float duration = pose == Pose.Hit ? hitBlend : blendSeconds;
            if (pose == Pose.Death && defeatHold > 0 && !DefeatTime.HasValue)
            {
                duration = Mathf.Min(.074f, duration);
                time = PlayerHitStop.PoseTime(time, defeatHold, .061f);
            }
            float weight = Mathf.SmoothStep(0, 1, transition / duration);
            for (int i = 0; i < tracks.Length; i++)
                mixer.SetInputWeight(i, Mathf.Lerp(previous[i], i == target ? 1 : 0, weight));
            tracks[target].SetTime(time);
            if (pose == Pose.Hit && HitGuard)
            {
                float bend = Mathf.SmoothStep(0, 1, transition / .088f);
                float hold = Mathf.SmoothStep(1, 0, (transition - .089f) / .312f);
                float amount = .31f * bend * hold;
                for (int i = 0; i < tracks.Length; i++)
                {
                    bool brace = tracks[i].GetAnimationClip() == HitGuard;
                    if (brace) tracks[i].SetTime(Time.time % HitGuard.length);
                    mixer.SetInputWeight(i, brace ? 1 - amount : i == target ? amount : 0);
                }
            }
            facing.localPosition = originalPosition;
            graph.Evaluate(0);
            if (treeStance != null && hitTiming != null)
            {
                float recoil = mixer.GetInputWeight((int)Pose.Hit) +
                    mixer.GetInputWeight(hitReserve) + mixer.GetInputWeight(hitReserve + 1);
                if (IsGroggy || pose == Pose.Death) treeStance.Apply(0);
                else if (pose != Pose.Hit || recoil > 0) treeStance.Apply(recoil);
            }

            if (IsGroggy) ApplyGroggy();
            if (fallenBark && lastBarkWeight > 0 && pose == Pose.Death)
            {
                float part = Mathf.SmoothStep(1, 0, time / .235f);
                fallenBark.enabled = part > .004f;
                if (fallenBark.enabled) fallenBark.SetBlendShapeWeight(0, lastBarkWeight * part);
            }
            // 전용 멀록 동작은 같은 프레임의 SamplePresentation에서 최종 자세에 한 번만 접지한다.
            if (pose == Pose.Idle && !IsGroggy && fishMotion && fishMotion.SamplesPose) return;
            GroundModel(false, mixer.GetInputWeight((int)Pose.Idle));
        }

        // 보간된 자세의 최저점을 맞춘다. 루트, 피격 판정과 HP 위치는 그대로 둔다.
        internal MonsterFooting.ActionIK ActionFeet { get; set; }

        void GroundModel(bool airborne, float idleWeight, Vector3? travelOffset = null)
        {
            if (fishMotion && !IsGroggy && !airborne && pose != Pose.Death &&
                fishMotion.Place(contactSkins, sampleMesh, travelOffset, mixer.GetInputWeight((int)Pose.Idle),
                    Reacting ? null : ActionFeet)) return;

            bool planted = !IsGroggy && footing && footing.Body && footing.Body.enabled && footing.Body.gameObject.activeInHierarchy &&
                           pose != Pose.Death && !airborne;
            if (planted) footing.Plant(facing, idleWeight);
            // 역할 모션은 대기 샘플을 덮어쓴다. 최종 자세에서만 IK를 풀고 발바닥 높이는 아래에서 한 번 맞춘다.
            if (!IsGroggy && !airborne && !Reacting && (travelOffset.HasValue || !HasRoleMotion))
                ActionFeet?.Apply(Time.deltaTime, travelOffset.GetValueOrDefault());

            // 발톱이 몸체와 분리된 모델은 지정한 메시를 함께 측정한다.
            // 월드 변환에서 배율이 적용되므로 BakeMesh에서는 중복 적용하지 않는다.
            if ((planted || IsGroggy) && treant && treant.TrySole(out float soles))
            {
                facing.position += Vector3.up * (facing.position.y + floorOffset - soles);
                return;
            }
            bool useContactSkins = !IsGroggy && contactSkins?.Length > 0 && pose != Pose.Death && !airborne;
            float lowest = float.PositiveInfinity;
            foreach (var skin in useContactSkins ? contactSkins : skins)
            {
                if (!skin || !skin.enabled || !skin.gameObject.activeInHierarchy) continue;
                if (!useContactSkins && planted && skin != footing.Body) continue;
                if ((treant && skin == treant.bark) || skin == fallenBark) continue;
                if (fallenBark)
                {
                    // BakeMesh(false)는 이미 리그의 크기를 반영한다. 회전과 위치만 월드에 적용한다.
                    skin.BakeMesh(sampleMesh, false);
                    soleVertices ??= new System.Collections.Generic.List<Vector3>(sampleMesh.vertexCount);
                    sampleMesh.GetVertices(soleVertices);
                    var height = Matrix4x4.TRS(skin.transform.position, skin.transform.rotation, Vector3.one).GetRow(1);
                    foreach (var v in soleVertices)
                        lowest = Mathf.Min(lowest, height.x * v.x + height.y * v.y + height.z * v.z + height.w);
                    continue;
                }
                if (IsGroggy || MeasureSoles || useContactSkins)
                {
                    // skin.BakeMesh(sampleMesh, useScale: !IsGroggy && !useContactSkins);
                    // 그로기 중에도 전투 화면의 발밑 높이는 대기 때와 같은 배율로 잰다.
                    bool scaled = !IsGroggy || fishMotion || (MeasureSoles && (stagedBoss || knight));
                    skin.BakeMesh(sampleMesh, useScale: scaled && !useContactSkins);
                    soleVertices ??= new System.Collections.Generic.List<Vector3>(sampleMesh.vertexCount);
                    sampleMesh.GetVertices(soleVertices);
                    var row = skin.localToWorldMatrix.GetRow(1);
                    foreach (var v in soleVertices)
                        lowest = Mathf.Min(lowest, row.x * v.x + row.y * v.y + row.z * v.z + row.w);
                    continue;
                }
                // localToWorldMatrix에서 모델 배율을 한 번만 적용한다.
                skin.BakeMesh(sampleMesh, useScale: !directModel);
                sampleMesh.RecalculateBounds();
                var bounds = sampleMesh.bounds;
                var matrix = skin.transform.localToWorldMatrix;
                var size = bounds.extents;
                float half = Mathf.Abs(matrix.m10) * size.x + Mathf.Abs(matrix.m11) * size.y
                           + Mathf.Abs(matrix.m12) * size.z;
                lowest = Mathf.Min(lowest, matrix.MultiplyPoint3x4(bounds.center).y - half);
            }
            // 12/18 전찬우 수정 · 원본 배율용 보정 중복 방지
            // if (planted) lowest += footing.SoleOffset;
            if (planted && !MeasureSoles && !useContactSkins) lowest += footing.SoleOffset;
            if (planted && pose == Pose.Hit && idleWeight > 0) lowest = footing.SupportHeight(facing, lowest);
            if (float.IsFinite(lowest))
                facing.position += Vector3.up * (facing.position.y + floorOffset - lowest);
        }

        void Run(bool returning)
        {
            if (!graph.IsValid() || IsGroggy || Dying || (directModel && pose == Pose.Hit)) return;
            if (pose != Pose.Move) Set(Pose.Move);
            reverse = returning;
        }

        public void AttackAt(float seconds)
        {
            if (!graph.IsValid() || IsGroggy || Dying || (directModel && pose == Pose.Hit)) return;
            if (pose != Pose.Attack) Set(Pose.Attack);
            attackTime = Mathf.Min(attack.length - .0001f, attack.length * Mathf.Clamp01(seconds * PlaybackRate / attackSeconds));
        }

        // 타격 자세에서 몸이 앞으로 뻗는 거리만큼 일찍 멈춘다.
        public Vector3 LimitApproach(Bounds source, Bounds target, Vector3 offset)
        {
            if (strikeReach <= 0 || offset.sqrMagnitude < .000001f) return offset;
            Vector3 delta = target.center - source.center;
            delta.y = 0;
            var direction = delta.normalized;
            float radius = 1 / Mathf.Max(Mathf.Abs(direction.x) / Mathf.Max(.001f, target.extents.x),
                                         Mathf.Abs(direction.z) / Mathf.Max(.001f, target.extents.z));
            float reach = strikeReach * Mathf.Abs(facing.lossyScale.z);
            return Vector3.ClampMagnitude(offset, Mathf.Max(0, delta.magnitude - radius - reach));
        }

        static float Glide(float progress)
        {
            const float ramp = .16f;
            float p = Mathf.Clamp01(progress);
            if (p > 1 - ramp) return 1 - Glide(1 - p);
            return p < ramp ? p * p / (2 * ramp * (1 - ramp)) : (p - ramp / 2) / (1 - ramp);
        }

        public float Advance(float seconds, float travel)
        {
            if (seconds < travel)
            {
                Run(false);
                return Glide(seconds / travel);
            }
            AttackAt(Mathf.Min(Windup, seconds - travel));
            return 1;
        }

        public float Return(float seconds, float travel)
        {
            if (seconds < FollowThrough || travel <= 0)
            {
                AttackAt(Windup + seconds);
                return 0;
            }
            Run(true);
            return Glide((seconds - FollowThrough) / travel);
        }

        public void FinishAction()
        {
            if (graph.IsValid() && (pose == Pose.Move || pose == Pose.Attack)) Set(Pose.Idle);
        }

        // 12/26 전찬우 · 반격 중에도 공격 동작은 계속 재생한다. 복귀 이동만 기다린다. AI 검토 시 사용자에게 공유.
        internal bool HoldingRiposte { get; private set; }
        // float[] strikeWeights;
        // Vector3 contactPosition;
        // Quaternion contactRotation;

        // 12/26 전찬우 · 돌진 자세와 마법 시전 자세 모두 몸통을 한 번만 찾아 반격 위치로 쓴다. AI 검토 시 사용자에게 공유.
        internal Vector3 RipostePoint { get; private set; }
        Transform strikeChest;
        // bool chestChecked, worldStrike;
        // float recoilWeight;
        bool chestChecked;

        // internal void HoldStrike()
        internal void HoldStrike(Vector3? worldPoint)
        {
            RipostePoint = worldPoint ?? (facing ? facing.position : transform.position) + Vector3.up;
            if (!graph.IsValid() || !facing || Dying) return;
            HoldingRiposte = true;
            TrackRiposte(worldPoint);
        }

        // 12/26 전찬우 · 거두는 무기와 움직이는 몸통을 따라 반격 지점을 갱신한다. AI 검토 시 사용자에게 공유.
        internal void TrackRiposte(Vector3? worldPoint)
        {
            if (!HoldingRiposte || !facing) return;
            if (worldPoint.HasValue)
            {
                RipostePoint = worldPoint.Value;
                return;
            }
            // contactPosition=facing.position;
            // contactRotation=facing.rotation;
            // worldStrike = worldPoint.HasValue;
            // recoilWeight = 0;
            // if (worldStrike) return;
            // if (worldPoint.HasValue) return;
            var contactPosition = facing.position;
            if (!chestChecked)
            {
                chestChecked = true;
                if (animator.isHuman) strikeChest = animator.GetBoneTransform(HumanBodyBones.Chest);
                if (!strikeChest)
                    foreach (var joint in animator.GetComponentsInChildren<Transform>(true))
                        if (joint.name is "Spine1" or "spine1" or "Chest" or "spine_02" or "Bip01 Spine2")
                        {
                            strikeChest = joint;
                            break;
                        }
            }
            if (strikeChest)
                RipostePoint = Vector3.Lerp(strikeChest.position, contactPosition, .21f);
            else if (TryGetComponent(out MonsterUnit unit))
            {
                var height = unit.HitPoint(transform.position + Vector3.up).y - transform.position.y;
                RipostePoint = contactPosition + Vector3.up * Mathf.Clamp(height, .72f, 1.6f) + facing.forward * .32f;
            }
            // if (strikeWeights==null || strikeWeights.Length!=tracks.Length) strikeWeights=new float[tracks.Length];
            // for (int i=0;i<tracks.Length;i++) strikeWeights[i]=mixer.GetInputWeight(i);
        }

        /* 12/26 전찬우 · 공격 도중 피격 동작과 뒤로 미는 반동이 겹쳐 몸이 꺾이므로 반격에서 제외. AI 검토 시 사용자에게 공유.
        internal void SampleRiposte(float seconds)
        {
            if (!HoldingRiposte || !graph.IsValid() || !facing || Dying) return;
            // 12/26 전찬우 · 접촉 때 잠깐 멈춘 뒤 몸을 틀어 받고 0.2초 안에 복귀 자세를 잇는다. AI 검토 시 사용자에게 공유.
            // float rise=Mathf.SmoothStep(0,1,seconds/.055f);
            // float weight=rise*(1-Mathf.SmoothStep(0,1,(seconds-.078f)/.122f));
            float rise = Mathf.SmoothStep(0, 1, (seconds - .022f) / .04f);
            float weight = rise * (1 - Mathf.SmoothStep(0, 1, (seconds - .09f) / .11f));
            // 12/26 전찬우 · 비행 트랙 위에 지상 피격 클립을 덮으면 용이 사라진다.
            // 선택 원이 매 프레임 옮기는 루트에 반동의 변화량만 더한다. AI 검토 시 사용자에게 공유.
            if (worldStrike)
            {
                var retreat = Vector3.ProjectOnPlane(contactRotation * Vector3.back, Vector3.up);
                facing.position += retreat * (.16f * (weight - recoilWeight));
                recoilWeight = weight;
                return;
            }
            int index=(int)Pose.Hit;
            for (int i=0;i<tracks.Length;i++)
                mixer.SetInputWeight(i,Mathf.Lerp(strikeWeights[i],i==index?1f:0f,weight*.82f));
            tracks[index].SetTime(Mathf.Min(seconds*1.3f,hit.length));
            graph.Evaluate(0);
            var back=Vector3.ProjectOnPlane(contactRotation*Vector3.back,Vector3.up);
            // facing.SetPositionAndRotation(contactPosition + back*(.105f*weight),contactRotation);
            var twist = Quaternion.AngleAxis(6f * weight, Vector3.up);
            facing.SetPositionAndRotation(contactPosition + back * (.13f * weight), twist * contactRotation);
        }
        */

        internal void ReleaseStrike()
        {
            // if (!HoldingRiposte) return;
            // SampleRiposte(.21f);
            HoldingRiposte = false;
        }

        // 12/26 전찬우 · 공격 후반에 발이 떠나기 직전만 부드럽게 늦춘다. AI 검토 시 사용자에게 공유.
        // 몸과 발은 같은 클립 시각으로 평가해야 미끄러지지 않는다.
        internal float BeforeRetreat(float current, float next, float contactFrame, float retreatFrame)
        {
            if (!HoldingRiposte || Dying || retreatFrame <= contactFrame || next <= current) return next;
            float tail = (retreatFrame - contactFrame) / 3f;
            float start = retreatFrame - tail;
            if (next <= start) return next;
            float from = Mathf.Max(current, start);
            return retreatFrame - (retreatFrame - from) * Mathf.Exp((from - next) / tail);
        }

        // 12/26 전찬우 · 반격을 기다리는 동안에도 공격 후속 동작과 대기 자세를 갱신한다. AI 검토 시 사용자에게 공유.
        // void LateUpdate()
        // {
        //     if (!HoldingRiposte || Dying) AdvancePose(Time.deltaTime);
        // }
        void LateUpdate()
        {
            // 피격의 첫 멈춤과 사망 연출은 그대로 두고 반격을 기다리는 뒷부분만 줄인다.
            float rate = pose == Pose.Hit && MotionStage
                ? GameLab.UI.BattlePace.After(MotionStage.ActionSpeed, elapsed) : 1f;
            AdvancePose(Time.deltaTime * rate);
        }

        void AdvancePose(float delta)
        {
            if (!graph.IsValid()) return;
            if (Dying && DefeatTime is float seconds)
            {
                transition = seconds;
                Sample(Mathf.Min(seconds, death.length - .0001f));
                return;
            }
            elapsed += delta;
            if (charging)
            {
                chargingTime += delta;
                if (lightMesh)
                {
                    float pulse = .5f - .5f * Mathf.Cos(5.6f * chargingTime);
                    lightColor.SetFloat(ChargePulse, pulse);
                    lightMesh.SetPropertyBlock(lightColor);
                }
            }
            if (pose == Pose.Hit && elapsed >= hit.length) Set(charging ? Pose.Charge : Pose.Idle);
            transition += delta;
            if (pose == Pose.Hit)
                transition = PlayerHitStop.PoseTime(elapsed, hitStop, .05f);
            float length = tracks[(int)pose].GetAnimationClip().length;
            float stride = elapsed * PlaybackRate * Mathf.Clamp(speed / 4, .8f, 1.8f) % length;
            float time = pose switch
            {
                Pose.Attack => attackTime,
                Pose.Move => reverse ? length - stride : stride,
                Pose.Hit => Mathf.Min(hitTiming?.Evaluate(transition) ?? transition, length - .0001f),
                Pose.Death => Mathf.Min(elapsed, length - .0001f),
                Pose.Charge => .08f + Mathf.SmoothStep(0, 1, chargingTime / ChargePoseTime)
                              * (1.18f + .12f * Mathf.Sin(chargingTime * 4)),
                // 같은 무리의 호흡이 한 박자에 겹치지 않게 대기 클립만 조금씩 앞서 읽는다.
                _ => (elapsed * (treant ? treant.IdleRate : 1f) + IdlePhase * length) % length
            };
            Sample(time);
            if (knight) knight.Recoil(pose == Pose.Hit ? time / length : -1, mixer.GetInputWeight(hitTrack));
            // 12/22 전찬우 · 기사 반동 유지 및 임시 사망 모델 회수 · AI 검토 시 사용자에게 공유
            // if (hideAfterDeath && elapsed >= length) gameObject.SetActive(false);
            if (hideAfterDeath && elapsed >= length) EndDefeat();
        }
    }
}
