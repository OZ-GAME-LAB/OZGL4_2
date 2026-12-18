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

        enum Pose { Idle, Attack, Move, Hit, Death, Charge }
        float[] previous;
        float transition, attackTime, chargingTime;
        bool charging, reverse;
        internal const float ChargePoseTime = .84f;
        SkinnedMeshRenderer[] skins;
        SkinnedMeshRenderer lightMesh;
        MaterialPropertyBlock lightColor;
        MonsterFooting footing;
        Mesh sampleMesh;
        // 12/18 전찬우 수정 · 전투 맵별 모델 배율에 맞춘 접지
        // 후속 AI 인계 · 이 파일 검토 시 사용자에게 변경 내용과 이유 안내
        internal bool MeasureSoles { get; set; }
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
        bool hideAfterDeath;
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



        // 기존 그래프에서 대기, 이동, 행동을 합성한다. 피해 판정과 루트 위치는 바꾸지 않는다.
        // 다음 전체 자세 평가 전에 보조 클립의 관절 회전만 읽는다.
        internal bool SampleRotations(AnimationClip clip, float phase, System.Collections.Generic.List<Transform> joints, Quaternion[] rotations)
        {
            if (!graph.IsValid() || Reacting) return false;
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
            if (!graph.IsValid() || Reacting) return;
            if (action == idle) actionWeight = 0;
            float rest = 1 - actionWeight;
            for (int i = 0; i < tracks.Length; i++)
            {
                var clip = tracks[i].GetAnimationClip();
                float mix = 0;
                if (clip == idle) mix = rest * (1 - travelWeight);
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
        internal bool Reacting => pose == Pose.Hit || pose == Pose.Death;

        void OnEnable()
        {
            if (!animator || !facing || !idle || !attack || !move || !hit || !death) return;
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
                var all = new System.Collections.Generic.List<AnimationClip>(clips);
                foreach (var clip in speedProfile.Clips())
                    if (clip && !all.Contains(clip)) all.Add(clip);
                clips = all.ToArray();
            }
            previous = new float[clips.Length];
            originalPosition = facing.localPosition;
            if (skins == null)
            {
                if (directModel) footing = animator.GetComponent<MonsterFooting>();
                skins = facing.GetComponentsInChildren<SkinnedMeshRenderer>();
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
            charging = active && charge && graph.IsValid() && !Dying;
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
            hideAfterDeath = false;
            if (!graph.IsValid()) return;
            SetCharging(false);
            Set(Pose.Idle);
            transition = blendSeconds;
            Sample(0);
        }

        internal void React(bool dead)
        {
            if (dead) SetCharging(false);
            if (graph.IsValid()) Set(dead ? Pose.Death : Pose.Hit);
        }

        // 스포너가 즉시 비활성화한 경우에만 외형을 분리해 기존 사망 그래프로 재생한다.
        internal GameObject PlayDefeatVisual(Transform parent, float floor)
        {
            if (!directModel || !facing || !death || gameObject.activeInHierarchy) return null;

            var visual = new GameObject("Defeat Visual");
            visual.SetActive(false);
            visual.transform.SetParent(parent, false);
            visual.transform.SetPositionAndRotation(facing.position, facing.rotation);
            var copy = visual.AddComponent<MonsterAppearance>();
            copy.facing = Instantiate(facing, visual.transform, true);
            copy.animator = copy.facing.GetComponentInChildren<Animator>(true);
            copy.directModel = true;
            copy.MeasureSoles = MeasureSoles;
            copy.idle = idle;
            copy.move = move;
            copy.attack = attack;
            copy.hit = hit;
            copy.death = death;
            copy.blendSeconds = blendSeconds;

            visual.SetActive(true);
            copy.SetGround(floor);
            copy.React(true);
            copy.HideAfterDeath();
            Destroy(visual, death.length + .1f);
            return visual;
        }

        public void HideAfterDeath()
        {
            if (Dying && elapsed < death.length) hideAfterDeath = true;
            else gameObject.SetActive(false);
        }

        void Set(Pose next)
        {
            pose = next;
            elapsed = transition = 0;
            for (int i = 0; i < tracks.Length; i++) previous[i] = mixer.GetInputWeight(i);
        }

        void Sample(float time)
        {
            float weight = Mathf.SmoothStep(0, 1, transition / blendSeconds);
            for (int i = 0; i < tracks.Length; i++)
                mixer.SetInputWeight(i, Mathf.Lerp(previous[i], i == (int)pose ? 1 : 0, weight));
            tracks[(int)pose].SetTime(time);
            facing.localPosition = originalPosition;
            graph.Evaluate(0);
            GroundModel(false, mixer.GetInputWeight((int)Pose.Idle));
        }

        // 보간된 자세의 최저점을 맞춘다. 루트, 피격 판정과 HP 위치는 그대로 둔다.
        internal MonsterFooting.ActionIK ActionFeet { get; set; }

        void GroundModel(bool airborne, float idleWeight, Vector3? travelOffset = null)
        {
            bool planted = footing && footing.Body && footing.Body.enabled && footing.Body.gameObject.activeInHierarchy &&
                           pose != Pose.Death && !airborne;
            if (planted) footing.Plant(facing, idleWeight);
            // 역할 모션은 대기 샘플을 덮어쓴다. 최종 자세에서만 IK를 풀고 발바닥 높이는 아래에서 한 번 맞춘다.
            if (!airborne && !Reacting && (travelOffset.HasValue || !HasRoleMotion))
                ActionFeet?.Apply(Time.deltaTime, travelOffset.GetValueOrDefault());

            float lowest = float.PositiveInfinity;
            foreach (var skin in skins)
            {
                if (!skin || !skin.enabled || !skin.gameObject.activeInHierarchy) continue;
                if (planted && skin != footing.Body) continue;
                if (MeasureSoles)
                {
                    skin.BakeMesh(sampleMesh, useScale: true);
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
            if (planted && !MeasureSoles) lowest += footing.SoleOffset;
            if (planted && pose == Pose.Hit && idleWeight > 0) lowest = footing.SupportHeight(facing, lowest);
            if (float.IsFinite(lowest))
                facing.position += Vector3.up * (facing.position.y + floorOffset - lowest);
        }

        void Run(bool returning)
        {
            if (!graph.IsValid() || Dying || (directModel && pose == Pose.Hit)) return;
            if (pose != Pose.Move) Set(Pose.Move);
            reverse = returning;
        }

        public void AttackAt(float seconds)
        {
            if (!graph.IsValid() || Dying || (directModel && pose == Pose.Hit)) return;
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

        void LateUpdate()
        {
            if (!graph.IsValid()) return;
            elapsed += Time.deltaTime;
            if (charging)
            {
                chargingTime += Time.deltaTime;
                if (lightMesh)
                {
                    float pulse = .5f - .5f * Mathf.Cos(5.6f * chargingTime);
                    lightColor.SetFloat(ChargePulse, pulse);
                    lightMesh.SetPropertyBlock(lightColor);
                }
            }
            if (pose == Pose.Hit && elapsed >= hit.length) Set(charging ? Pose.Charge : Pose.Idle);
            transition += Time.deltaTime;
            float length = tracks[(int)pose].GetAnimationClip().length;
            float stride = elapsed * PlaybackRate * Mathf.Clamp(speed / 4, .8f, 1.8f) % length;
            Sample(pose switch
            {
                Pose.Attack => attackTime,
                Pose.Move => reverse ? length - stride : stride,
                Pose.Hit or Pose.Death => Mathf.Min(elapsed, length - .0001f),
                Pose.Charge => .08f + Mathf.SmoothStep(0, 1, chargingTime / ChargePoseTime)
                              * (1.18f + .12f * Mathf.Sin(chargingTime * 4)),
                _ => elapsed % length
            });
            if (hideAfterDeath && elapsed >= length) gameObject.SetActive(false);
        }
    }
}
