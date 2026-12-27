using System.Collections.Generic;
using UnityEngine;

namespace OZGL4.Monsters
{
    // 전투 루트와 콜라이더는 그대로 두고 외형만 이동한다.
    [DisallowMultipleComponent, DefaultExecutionOrder(110)]
    public sealed class KnightVeil : MonoBehaviour
    {
        [SerializeField] internal KnightVeilMotion motion;
        [SerializeField, Min(.01f)] internal float smokeScale = 1;
        [SerializeField] internal Transform head, neck;

        [SerializeField] KnightRegalia regalia;
        KnightWardrobe wardrobe;
        float emberFrame, entryFade;
        Vector4 rootVector, veilSpace;
        int clothFrame;

        internal void AttachToDefeat(MonsterAppearance copy)
        {
            if (!regalia || wardrobe == null) return;
            var knight = copy.gameObject.AddComponent<KnightVeil>();
            knight.regalia = regalia;
            knight.view = copy;
            knight.wardrobe = new KnightWardrobe(regalia, copy, wardrobe.Scale);
        }

        void Prepare(MonsterAppearance look)
        {
            view = look;
            if (regalia && view && view.Model && wardrobe == null)
                wardrobe = new KnightWardrobe(regalia,view);
        }

        internal void BeginEntry(MonsterAppearance look)
        {
            Prepare(look);
            Entering = true;
            entryFade = 1;
        }

        internal void Reveal(Vector3 hip, float y, float scale, float progress)
        {
            entryFade = 1 - progress;
            rootVector = new Vector4(hip.x,y,hip.z,-1);
            var forward = view.Facing.forward;
            veilSpace = new Vector4(forward.x,forward.z,1/scale,0);
        }

        internal void EndEntry() => Entering = false;
        internal void CaptureStance(bool repeating) => wardrobe?.CaptureStance(repeating);
        internal void Recoil(float time, float weight) => wardrobe?.Recoil(time, weight);
        internal Vector3 FootCenter() => wardrobe?.FootCenter() ?? transform.position;
        internal bool DrawSeal(ChaTierView stage,float frame) => wardrobe?.DrawSeal(stage,frame) ?? false;
        internal void EndSeal() => wardrobe?.Reset();

        readonly List<(Renderer skin, Material original, Material veil)> armor = new();
        static readonly int Phase = Shader.PropertyToID("_Phase");
        static readonly int Root = Shader.PropertyToID("_Root");
        static readonly int Space = Shader.PropertyToID("_VeilSpace");
        static readonly Color Ice = new(.28f, .84f, 1);
        MonsterAppearance view;
        ChaSpellGlow wisp;
        Transform[] bones;
        Terrain terrain;
        Quaternion direction;
        Vector3 home, correction;
        float size, fade, clock;
        bool active;
        internal bool Entering { get; set; }

        Transform swordHand, swordElbow;
        float pitch;

        // 원래 자세를 읽은 뒤 명중 직전부터 짧게 적용한다. 검과 검기가 함께 따라간다.
        void AngleSword(float at)
        {
            float span = at - motion.contact;
            if (pitch <= 0 || span <= -10 || span >= 10) return;
            if (!swordHand)
            {
                swordHand = System.Array.Find(bones, bone => bone && bone.name == "R_hand");
                if (!swordHand) return;
                swordElbow = System.Array.Find(bones, bone => bone && bone.name == "R_elbow");
            }
            float amount = Mathf.SmoothStep(0, 1, 1 - Mathf.Abs(span) / 10);
            float elbow = swordElbow ? Mathf.Max(0, pitch - 7) * .48f : 0;
            var axis = view.Facing.right;
            if (elbow > 0)
                swordElbow.rotation = Quaternion.AngleAxis(elbow * amount, axis) * swordElbow.rotation;
            swordHand.rotation = Quaternion.AngleAxis((pitch - elbow) * amount, axis) * swordHand.rotation;
        }

        internal bool Begin(MonsterAppearance look, Collider target, Transform ground)
        {
            if (!motion || !target || !ground || !isActiveAndEnabled || !look.Model) return false;
            Prepare(look);
            bones ??= motion.Bind(look.Model.transform);
            if (bones == null)
            {
                Debug.LogError("기사 디졸브의 리그 또는 리소스 연결을 확인하세요.", this);
                return false;
            }
            home = new Vector3(transform.position.x, ground.position.y, transform.position.z);
            terrain = ground.GetComponent<Terrain>();
            home.y += Elevation(home);
            var delta = Vector3.ProjectOnPlane(target.bounds.center - home, Vector3.up);
            if (delta.sqrMagnitude < .001f) return false;
            direction = Quaternion.LookRotation(delta);
            size = Mathf.Abs(look.Model.transform.lossyScale.y) / motion.modelScale;
            // 시안의 반지름 0.5m 표적을 실제 플레이어의 앞면으로 옮긴다.
            var surface = target.ClosestPoint(target.bounds.center - delta);
            float distance = Vector3.Dot(surface - home, delta.normalized);
            correction = Vector3.forward * (distance - (motion.distance - .5f) * size);
            // 캡슐 윗부분은 가슴보다 좁다. 도착 전에 검끝 높이에서 필요한 전진량만 보정한다.
            var forward = direction * Vector3.forward;
            var probe = home + Vector3.up * (motion.strikePoint.y * size + Elevation(World(motion.arrival, 1)) - Elevation(home))
                + direction * Vector3.right * (motion.strikePoint.x * size);
            if (target.Raycast(new Ray(probe, forward), out var hit, delta.magnitude + target.bounds.size.magnitude))
            {
                float reach = motion.strikePoint.z * size + correction.z;
                correction.z += Mathf.Max(0, hit.distance + .02f * size - reach);
            }
            pitch = 0;
            if (TryGetComponent<MonsterUnit>(out var source))
            {
                float advance = 0;
                // 이미 캡슐에 맞춰져 있는 도착점에서 칼끝과 몸 사이에 남은 거리만 좁힌다.
                float radius = Mathf.Min(target.bounds.extents.x, target.bounds.extents.z);
                float room = delta.magnitude - motion.strikePoint.z * size - correction.z;
                if (source.Grade == MonsterGrade.Elite && source.Type != MonsterType.Support)
                {
                    advance = Mathf.Clamp(room - .145f * radius, 0, .24f * size);
                    pitch = 5.4f;
                }
                if (source.Grade == MonsterGrade.Normal)
                {
                    bool thrust = source.Type == MonsterType.Support;
                    advance = Mathf.Clamp(room - .12f * radius, 0, thrust ? .26f : .275f);
                    if (!thrust) pitch = 2.2f;
                }
                float dip = ChaSpellView.LowStance(target);
                if (dip > 0)
                {
                    // 낮은 상대에게 큰 각도로 베면 덜 들어가야 칼끝이 몸을 지나치지 않는다.
                    bool high = source.Grade == MonsterGrade.Elite;
                    bool stab = source.Type == MonsterType.Support;
                    float aim = stab ? (high ? 14f : 8.7f) : (high ? 15f : 11.6f);
                    float step = stab ? (high ? 0 : .055f) : (high ? .15f : .16f);
                    pitch = Mathf.Lerp(pitch, aim, dip);
                    advance = Mathf.Lerp(advance, step, dip);
                }
                correction.z += advance;
            }

            if (armor.Count == 0)
            {
                foreach (var skin in look.Model.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    if (!skin.enabled || !skin.sharedMaterial) continue;
                    var mat = new Material(motion.dissolve);
                    mat.CopyPropertiesFromMaterial(skin.sharedMaterial);
                    mat.SetColor("_Vein", new Color(.46f, .49f, 1.07f));
                    armor.Add((skin, skin.sharedMaterial, mat));
                }
            }
            foreach (var part in armor) part.skin.sharedMaterial = part.veil;
            look.ActionFeet = null;
            active = true;
            clothFrame = 0;
            return true;
        }

        float Elevation(Vector3 at) => terrain ? terrain.SampleHeight(at) : 0;

        Vector3 World(Vector3 offset, float travel) =>
            home + direction * (offset * size + correction * travel);

        internal void Sample(float f, float weight, MonsterSpeedProfile profile, KnightShadow shadow, ChaSpellGlow glow)
        {
            var face = view.Facing;
            face.rotation = direction;
            var pose = motion.Evaluate(f, bones, face, size, weight);
            AngleSword(f);
            var goal = World(motion.arrival, 1);
            float slope = Elevation(goal) - Elevation(home);
            var origin = World(pose.offset, pose.travel) + Vector3.up * (slope * pose.travel);
            face.position = Vector3.Lerp(face.position, origin, weight);
            bool outbound = f < motion.returning;
            float t = outbound ? f : f - motion.returning;
            fade = pose.fade;
            clock = f;
            var pelvis = bones[0].position;
            var root = new Vector4(pelvis.x, face.position.y, pelvis.z, t <= 21 ? 1 : -1);
            foreach (var part in armor)
            {
                part.veil.SetFloat(Phase, fade);
                part.veil.SetVector(Root, root);
                part.veil.SetVector(Space, new Vector4(face.forward.x, face.forward.z, 1 / size, 0));
            }
            rootVector = root;
            veilSpace = new Vector4(face.forward.x,face.forward.z,1/size,0);
            profile.SetBlade(fade >= .085f ? 0 : pose.light, pose.wave);

            wardrobe?.Strike(Mathf.RoundToInt(f), f >= motion.contact,fade);
            clothFrame = f > 0 ? Mathf.RoundToInt(f) + 38 : Mathf.Clamp(clothFrame + 1, 24, 38);
            goal.y += slope;
            var exit = World(motion.departure, 1) + Vector3.up * slope;
            var from = home + face.forward * ((motion.positions[0].z - .0247f) * size);
            var to = World(Vector3.forward * (motion.samples[motion.contact].offset.z +
                motion.positions[motion.contact * bones.Length].z - .178f) - Vector3.right * .1f, 1) + Vector3.up * slope;
            shadow.Draw(t, outbound, pose.haze, face, size, smokeScale, home, goal, exit, from, to, glow);
        }

        internal void Finish()
        {
            if (!active) return;
            wardrobe?.Reset();
            active = false;
            fade = 0;
            foreach (var part in armor)
                if (part.skin && part.skin.sharedMaterial == part.veil) part.skin.sharedMaterial = part.original;
        }

        void LateUpdate()
        {
            if (regalia)
            {
                if (!view || wardrobe == null) Prepare(GetComponent<MonsterAppearance>());
                if (wardrobe == null) return;
                float veil = Entering ? entryFade : fade;
                float light = Entering ? Mathf.SmoothStep(0,1,Mathf.InverseLerp(.68f,.98f,1-veil)) :
                    1 - Mathf.SmoothStep(0,1,Mathf.InverseLerp(.03f,.36f,veil));
                if (emberFrame == 0) emberFrame = Mathf.Repeat(transform.position.x*31.7f,89);
                emberFrame += Time.deltaTime*60;
                wisp ??= new ChaSpellGlow(transform);
                wisp.Begin();
                wardrobe.Refresh(veil,rootVector,veilSpace,active ? clothFrame : 0,emberFrame,light,wisp);
                wisp.EndFrame();
                return;
            }
            if (Entering)
            {
                wisp?.Clear();
                return;
            }
            if (!head || !neck) return;
            if (!active) clock += Time.deltaTime * 60;
            float power = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.03f, .36f, fade));
            var origin = Vector3.Lerp(neck.position, head.position + Vector3.up * .05f, .7f);
            if (!view) view = GetComponent<MonsterAppearance>();
            var face = view ? view.Facing : transform;
            wisp ??= new ChaSpellGlow(transform);
            wisp.Begin();
            wisp.Dot(origin, .42f, Ice, power * .34f);
            for (int k = 0; k < 6; k++)
            {
                float t = k / 5f;
                var at = origin + Vector3.up * (t * .124f) + face.right * (.021f * Mathf.Sin(clock * .14f + 2*t)) - face.forward * (.03f*t);
                wisp.Dot(at, .144f * (1 - .75f*t), Ice, power * .57f * (1-t));
            }
            wisp.EndFrame();
        }

        void OnDisable()
        {
            Finish();
            wardrobe?.Hide();
            wisp?.Clear();
        }

        void OnDestroy()
        {
            foreach (var part in armor) Destroy(part.veil);
            wardrobe?.Dispose();
            wisp?.Dispose();
        }
    }
}
