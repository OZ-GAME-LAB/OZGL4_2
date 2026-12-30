using System.Collections.Generic;
using UnityEngine;

namespace OZGL4.Monsters
{
    [DisallowMultipleComponent]
    public sealed class MonsterSpeedProfile : MonoBehaviour
    {
        [System.Serializable]
        public sealed class Motion
        {
            public AnimationClip clip, travel;
            public float peak, reach, lateral, impact, stride;
            public bool shot, breath, tail, hover, leap, hands;
        }

        [SerializeField] internal MonsterEntrance entrance;
        [SerializeField] internal AllyTurnMotion supportTurn;
        [SerializeField] internal DragonVfx dragonVfx;
        [SerializeField] internal TreantVfx treantVfx;
        [SerializeField] internal BossPhaseAsset phaseAsset;
        [SerializeField] internal Shader phaseShader;
        [SerializeField] internal TextAsset spiral;
        [SerializeField] internal TextAsset leafGuard;
        [SerializeField] internal Shader guardShader;
        [SerializeField] DragonCast[] dragonCasts;

        internal DragonCast CastFor(MonsterActionKey key)
        {
            if (!dragonVfx || dragonCasts == null) return null;
            foreach (var cast in dragonCasts)
                if (cast != null && cast.action == key && cast.Ready(dragonVfx))
                    return cast;
            return null;
        }

        [SerializeField] MonsterPerformance[] performances;
        [SerializeField] internal string[] contactMeshes;
        [SerializeField] Shader bladeShader;
        [SerializeField, Range(0, 20)] float strikeLean;
        Transform spine;

        internal void LeanIntoStrike(Vector3 direction, float weight)
        {
            if (!spine || weight <= 0 || direction.sqrMagnitude < .001f) return;
            spine.rotation = Quaternion.AngleAxis(strikeLean * weight, Vector3.Cross(Vector3.up, direction.normalized)) * spine.rotation;
        }
        Material bladeMaterial;
        internal Material BladeMaterial => bladeMaterial;
        internal void SetTip(Vector3 tip)
        {
            if (origin) localTip = origin.InverseTransformPoint(tip);
        }
        static readonly int Charge = Shader.PropertyToID("_Charge");
        static readonly int Grip = Shader.PropertyToID("_Grip");
        static readonly int PhaseId = Shader.PropertyToID("_Phase");

        internal MonsterPerformance Performance(MonsterActionKey key)
        {
            if (treantVfx && treantVfx.Find(key) is { } track) return track.motion;
            if (performances == null) return null;
            foreach (var performance in performances)
                if (performance && performance.clip && performance.action == key) return performance;
            return null;
        }

        internal void DipSpear(Transform facing, float amount)
        {
            if (!origin || amount <= 0) return;
            origin.rotation = Quaternion.AngleAxis(-3.45f * amount, Vector3.up) *
                Quaternion.AngleAxis(4.6f * amount, facing.right) * origin.rotation;
        }

        internal Vector3 Emitter => origin ? origin.position : transform.position + Vector3.up;

        internal void SetBlade(float power, float wave = 0)
        {
            if (!bladeMaterial || !origin) return;
            bladeMaterial.SetVector(Grip, origin.position);
            bladeMaterial.SetFloat(Charge, power);
            bladeMaterial.SetFloat(PhaseId, wave);
        }

        void OnDestroy()
        {
            if (bladeMaterial) Destroy(bladeMaterial);
        }

        void AttachBlade(SkinnedMeshRenderer skin)
        {
            if (!bladeShader || bladeMaterial) return;
            bladeMaterial = new Material(bladeShader);
            bladeMaterial.SetVector("_Hue", sword ? new Vector4(.037f,.285f,.59f,1) : new Vector4(.62f,.39f,.084f,1));
            var materials = new List<Material>(skin.sharedMaterials) { bladeMaterial };
            skin.SetSharedMaterials(materials);
        }

        public AnimationClip back;
        public AnimationClip fastBite;
        public float backStride;
        public bool stabilize, dragon, sword;
        public Motion[] attacks, support;

        [System.Serializable]
        public class Pattern
        {
            public MonsterActionKey action;
            [Min(1)] public int frames;
            public Motion normal, fast;
        }
        public Pattern[] patterns;
        internal Pattern FindPattern(MonsterActionKey key)
        {
            if (patterns != null)
                foreach (var p in patterns)
                    if (p != null && p.action == key && p.frames > 0 && p.normal?.clip && p.fast?.clip && p.normal.travel && p.fast.travel) return p;
            return null;
        }

        internal IEnumerable<AnimationClip> Clips()
        {
            if (performances != null)
                foreach (var p in performances)
                    if (p && p.clip) yield return p.clip;
            yield return back;
            if (fastBite) yield return fastBite;
            if (patterns != null)
                foreach (var p in patterns)
                {
                    if (p?.normal == null || p.fast == null) continue;
                    yield return p.normal.clip;
                    yield return p.normal.travel;
                    yield return p.fast.clip;
                    yield return p.fast.travel;
                }
            foreach (var group in new[] { attacks, support })
                foreach (var motion in group)
                {
                    yield return motion.clip;
                    yield return motion.travel;
                }
        }

        internal Motion Select(MonsterActionKey action, int index)
        {
            if (FindPattern(action) is { } p) return index == 2 ? p.fast : p.normal;
            if (action is MonsterActionKey.HeavyAttack or MonsterActionKey.Defend or MonsterActionKey.SelfBuff) return null;
            var group = action == MonsterActionKey.Attack ? attacks : support;
            if (!back || group == null || index < 0 || index >= group.Length) return null;
            var m = group[index];
            return m != null && m.clip && m.travel && m.stride > 0 ? m : null;
        }

        Transform anchor, origin;
        Vector3 reference, localTip;
        internal bool HasBlade => origin && localTip.sqrMagnitude > 0;
        internal Vector3 SwordTip => origin.TransformPoint(localTip);
        bool bound;

        internal void Bind(MonsterAppearance view)
        {
            if (bound) return;
            bound = true;
            if (strikeLean > 0)
                foreach (var bone in view.Model.GetComponentsInChildren<Transform>(true))
                    if (bone.name is "Spine" or "spine") { spine = bone; break; }
            foreach (var bone in view.Model.GetComponentsInChildren<Transform>(true))
                if (dragon ? bone.name == "Tongue2" : bone.name is "R_hand" or "RightHand" or "R_Hand")
                {
                    origin = bone;
                    break;
                }
            if ((sword || bladeShader) && origin)
            {
                // 검은 한 손에 고정되어 있다. 첫 자세에서만 끝점을 측정한다.
                foreach (var skin in view.Model.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    if (!skin.enabled || skin.name != "Sword" || !skin.sharedMesh) continue;
                    AttachBlade(skin);
                    var mesh = new Mesh();
                    skin.BakeMesh(mesh);
                    foreach (var point in mesh.vertices)
                    {
                        var local = origin.InverseTransformPoint(skin.transform.TransformPoint(point));
                        if (local.sqrMagnitude > localTip.sqrMagnitude) localTip = local;
                    }
                    Destroy(mesh);
                    break;
                }
            }
            if (patterns is { Length: > 0 })
            {
                stance = new();
                foreach (var bone in view.Model.GetComponentsInChildren<Transform>(true))
                {
                    string n = bone.name;
                    if (dragon)
                    {
                        if (n == "YoungDragonHead") head = bone;
                        if (n == "YoungDragonNeck1") neck = bone;
                        if (n == "YoungDragonNeck2") upperNeck = bone;
                        bool aim = n.Contains("Neck") || n.Contains("Head");
                        if (aim || n.Contains("Jaw")) jawJoints.Add(bone);
                        float fraction = n.Contains("Wing") ? .37f : aim ? .72f : n.Contains("Tail") ? .04f :
                            n.Contains("Arm") || n.Contains("Leg") || n.Contains("Spine") || n.Contains("Pelvis") ||
                            n.Contains("Ribcage") || n.Contains("Root") ? 0 : 1;
                        stance.Add((bone, bone.localPosition, bone.localRotation, fraction));
                        continue;
                    }
                    if (n == "TreantNeck") neck = bone;
                    if (n.Contains("Foot") || n.Contains("Thigh") || n.Contains("Calf") ||
                        n.Contains("Toe") || n.Contains("Pelvis") || n.Contains("Spine"))
                        stance.Add((bone, bone.localPosition, bone.localRotation, n.Contains("Spine") ? .47f : 0f));
                }
            }
            if (jawJoints.Count > 0) jawRotations = new Quaternion[jawJoints.Count];
            if (!stabilize) return;
            int count = 0;
            foreach (var skin in view.Model.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (!skin.enabled || !skin.rootBone || !skin.sharedMesh) continue;
                bool body = skin.name is "Body" or "Knight";
                if (!body && skin.sharedMesh.vertexCount <= count) continue;
                count = skin.sharedMesh.vertexCount;
                anchor = skin.rootBone;
                if (body) break;
            }
            if (anchor) reference = view.Facing.InverseTransformPoint(anchor.position);
        }

        List<(Transform bone, Vector3 position, Quaternion rotation, float weight)> stance;
        Transform neck, upperNeck, head;
        readonly List<Transform> jawJoints = new();
        Quaternion[] jawRotations;
        float biteWeight;
        bool planted;
        float neckAngle;

        // 방어와 자버프는 상체만 움직이고 기존 발 접지 계산 전에 하체를 고정한다.
        internal Vector3 Correction(Transform facing)
        {
            if (biteWeight > 0)
                for (int i = 0; i < jawJoints.Count; i++)
                    jawJoints[i].localRotation = Quaternion.Slerp(jawJoints[i].localRotation, jawRotations[i], biteWeight);
            if (planted && stance != null)
            {
                foreach (var joint in stance)
                {
                    joint.bone.localPosition = joint.position;
                    joint.bone.localRotation = Quaternion.Slerp(joint.rotation, joint.bone.localRotation, joint.weight);
                }
                if (neck) neck.rotation = Quaternion.AngleAxis(neckAngle, facing.right) * neck.rotation;
                if (upperNeck) upperNeck.rotation = Quaternion.AngleAxis(neckAngle*.45f, facing.right) * upperNeck.rotation;
            }
            return anchor ? Vector3.ProjectOnPlane(facing.TransformPoint(reference) - anchor.position, Vector3.up)
                : Vector3.zero;
        }

        // 시안 156프레임의 표시 시간을 누적한 뒤 역으로 샘플링한다.
        const int Frames = 156;
        static readonly Dictionary<(int, int), float[]> curves = new();

        internal static float Phase(float elapsed, float impact, int speed)
        {
            int hit = Mathf.RoundToInt(impact * (Frames - 1));
            if (!curves.TryGetValue((hit, speed), out var times))
            {
                times = new float[Frames + 1];
                for (int i = 0; i < Frames; i++)
                {
                    float Bell(float center, float width)
                    {
                        float x = (i - center) / width;
                        return Mathf.Exp(-.5f * x * x);
                    }
                    times[i+1] = times[i] + 1 + (.48f + .17f * speed) * Bell(hit, 5.6f)
                        + .16f * Bell(hit-20, 7) - .24f * Bell(hit*.53f, 12)
                        - .25f * Bell(Frames*.81f, 16) - .18f * Bell(0, 7);
                }
                curves.Add((hit, speed), times);
            }
            float time = Mathf.Clamp01(elapsed * (1 + .5f * speed) * 60 / Frames) * times[Frames];
            int lo = 0, hi = Frames;
            while (hi - lo > 1)
            {
                int mid = (lo + hi) / 2;
                if (times[mid] > time) hi = mid;
                else lo = mid;
            }
            return (lo + Mathf.InverseLerp(times[lo], times[hi], time)) / Frames;
        }

        static float Pulse(float a, float b, float c, float d, float u) =>
            Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a,b,u)) * Mathf.SmoothStep(1, 0, Mathf.InverseLerp(c,d,u));

        // 12/26 전찬우 · 반격과 이동이 같은 귀환 시점을 참조한다. AI 검토 시 사용자에게 공유.
        internal static float RetreatPhase(Motion motion, int speed, bool hasPattern) =>
            hasPattern ? motion.impact + .083f : motion.impact + .105f - speed * .021f;

        internal Vector3 Sample(MonsterAppearance view, Motion m, int speed, float u, Vector3 destination,
            MonsterActionKey action, FishmanHands hands)
        {
            var facing = view.Facing;
            bool heavy = action == MonsterActionKey.HeavyAttack;
            bool melee = !m.shot && (action == MonsterActionKey.Attack || heavy);
            float h = m.impact;
            var delta = Vector3.ProjectOnPlane(destination - view.transform.position, Vector3.up);
            float range = melee ? Mathf.Max(0, delta.magnitude - m.reach) : 0;
            float a = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.028f+speed*.04f,h-.028f,u));
            // float b = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(h+.105f-speed*.021f,.965f,u));
            bool hasPattern = FindPattern(action) != null;
            float backAt = RetreatPhase(m, speed, hasPattern);
            float b = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(backAt,.965f,u));
            float height = 0;
            if (dragon && melee && !m.tail)
                height = Pulse(.025f,.22f,.68f,.965f,u) * (speed == 0 ? .76f : speed == 1 ? 1.15f : .4f)
                    * (1 - .94f * Pulse(h-.17f,h,h+.038f,h+.2f,u));
            else if (!melee && m.hover) height = .84f * Pulse(.03f,.31f,.69f,.95f,u);
            else if (melee && m.leap) height = .52f * Pulse(.24f,.35f,.356f,h,u);

            float gait = melee ? Mathf.Max(Pulse(.016f,.095f,h-.17f,h-.02f,u), Pulse(h+.069f,h+.20f,.86f,.98f,u)) : 0;
            float weight = melee ? Pulse(h-.27f,h-.074f,h+.09f,h+.27f,u) : Pulse(.03f,.21f,.74f,.975f,u);
            float phase = !melee ? Mathf.InverseLerp(.05f,.94f,u) : u < h
                ? m.peak * Mathf.InverseLerp(h-.25f,h,u) : Mathf.Lerp(m.peak,.99f,Mathf.InverseLerp(h,h+.295f,u));
            float yaw = m.tail ? 150 * Pulse(.225f,h-.03f,h+.04f,.77f,u)
                : (dragon ? 6 : 4) * Mathf.Sin(2*Mathf.PI*u) * gait;
            planted = false;
            biteWeight = 0;
            // 12/26 전찬우 · 공격 패턴을 한 프레임에 한 번만 조회한다. AI 검토 시 사용자에게 공유.
            // bool dragonPattern = dragon && FindPattern(action) != null;
            bool dragonPattern = dragon && hasPattern;
            if (dragonPattern)
            {
                bool quick = speed == 2;
                yaw = 0;
                if (melee)
                {
                    a = Mathf.SmoothStep(0,1,Mathf.InverseLerp(quick ? .105f : .055f,h-.015f,u));
                    // b = Mathf.SmoothStep(0,1,Mathf.InverseLerp(h+.083f,.973f,u));
                    b = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(backAt, .973f, u));
                    height = (quick ? .64f : 1.47f)*Pulse(.03f,.215f,.72f,.97f,u)
                        * (1-.98f*Pulse(.275f,h,h+.026f,.718f,u));
                    gait = Pulse(.01f,.14f,.86f,.99f,u);
                    weight = Pulse(quick ? .30f : .205f,h-.045f,h+.042f,quick ? .645f : .72f,u);
                    phase = u<h ? Mathf.Lerp(.035f,m.peak,Mathf.InverseLerp(quick ? .268f : .175f,h,u))
                        : Mathf.Lerp(m.peak,.98f,Mathf.InverseLerp(h,h+.205f,u));
                    if (quick && weight > 0 && fastBite && jawRotations != null &&
                        view.SampleRotations(fastBite,.34f+(phase-.65f)*.69f,jawJoints,jawRotations))
                        biteWeight = weight*.68f;
                }
                else
                {
                    planted = true;
                    weight = Pulse(.04f,.30f,.65f,.97f,u);
                    phase = .11f+.72f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.02f,.96f,u));
                    neckAngle = -(quick ? 11 : 19)*Pulse(.055f,.235f,.285f,quick ? .485f : .39f,u)
                        + 10*Pulse(.32f,.49f,.71f,.93f,u);
                }
            }
            // else if (FindPattern(action) != null)
            else if (hasPattern)
            {
                yaw = 0;
                if (melee)
                {
                    a = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(heavy ? .105f : .03f, h-.018f, u));
                    // b = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(h+.083f, .973f, u));
                    b = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(backAt, .973f, u));
                    weight = Pulse(h-(heavy ? .33f : .225f), h-.053f, h+.065f, h+.225f, u);
                    gait = Mathf.Max(Pulse(heavy ? .08f : .01f, heavy ? .19f : .09f, h-.16f,h-.022f,u),
                        Pulse(h+.067f,h+.15f,.89f,.98f,u));
                    if (heavy) phase = u < h ? m.peak * Mathf.Pow(Mathf.InverseLerp(.13f,h,u),1.55f)
                        : Mathf.Lerp(m.peak,.995f,Mathf.InverseLerp(h,.886f,u));
                }
                else
                {
                    planted = true;
                    neckAngle = -14*Pulse(.055f,speed == 2 ? .28f : .36f,.56f,.92f,u);
                    if (action == MonsterActionKey.Defend)
                    {
                        neckAngle = 11*Pulse(.13f,.34f,.68f,.94f,u);
                        weight = Pulse(.02f,.30f,.73f,.98f,u);
                        phase = speed == 2 ? .03f + .77f * Mathf.SmoothStep(0,1,Mathf.InverseLerp(.22f,.78f,u)) : .1f+.59f*u;
                    }
                }
            }
            facing.Rotate(0, yaw, 0);
            var travel = b > 0 ? back : m.travel;
            float stride = (b > 0 ? b : a) * range / (b > 0 && backStride > 0 ? backStride : m.stride);
            if (dragonPattern) stride = b > 0 ? (u-.53f)*2.25f : u*m.stride;
            // 비스듬히 휘두르는 무기는 접근할 때부터 타격선을 옆으로 맞춘다.
            var forward = delta.normalized;
            var approach = forward * range + Vector3.Cross(Vector3.up, forward) * (melee ? m.lateral : 0);
            var offset = approach * (a-b) + Vector3.up * height;
            view.SamplePresentation(travel, travel.length * Mathf.Repeat(stride,1), gait,
                m.clip, m.clip.length * Mathf.Min(phase,.9999f), weight, offset, this, height > .01f);
            if (m.hands && hands != null)
            {
                hands.Pose(action, facing.forward, 174*u);
                return (hands.Palm(0) + hands.Palm(1)) * .5f;
            }
            if (dragonPattern && head && origin)
            {
                Vector3 Mouth() => Vector3.Lerp(head.position,origin.position,.62f)+facing.forward*.12f;
                if (melee && neck && weight > 0)
                {
                    // 전장의 모델 배율과 대상 높이에 맞춰 목을 숙이고 수평 접근 거리만 보정한다.
                    var reach = Mouth() - neck.position;
                    float angle = Mathf.Asin(Mathf.Clamp(reach.y / Mathf.Max(.001f,reach.magnitude),-1,1));
                    float goal = Mathf.Asin(Mathf.Clamp((destination.y-neck.position.y) / Mathf.Max(.001f,reach.magnitude),-1,1));
                    float tilt = Mathf.Clamp((angle-goal)*Mathf.Rad2Deg,-42,52);
                    neck.rotation = Quaternion.AngleAxis(tilt*weight,facing.right)*neck.rotation;
                    var correction = Vector3.ProjectOnPlane(destination - Mouth(), Vector3.up);
                    facing.position += Vector3.ClampMagnitude(correction, m.reach)*Pulse(h-.15f,h,h+.025f,h+.19f,u);
                }
                return Mouth();
            }
            return origin ? origin.position : facing.position + Vector3.up * 1.25f + facing.forward * .5f;
        }
    }
}
