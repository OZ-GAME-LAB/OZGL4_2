using UnityEngine;

[RequireComponent(typeof(Animator))]
public sealed partial class BerserkerActor : MonoBehaviour
{
    public static BerserkerActor Model => Resources.Load<BerserkerActor>("Berserker05");
    public const float Cut = .36f, Slam = .45f, Wave = .40f, Cast = .32f;
    internal static readonly int HeavyState = Animator.StringToHash("AttackHeavy");
    static readonly int Stow = Animator.StringToHash("Victory");
    static readonly int Draw = Animator.StringToHash("BattleStart");
    static readonly int Rest = Animator.StringToHash("Sheathed");
    internal const float PlantSeconds = .536f;
    // P09 남성 기본 자세의 장화 밑창부터 정수리까지 1.55158 m.
    internal const float Size = 1.75f / 1.55158f;
    public Transform blade;
    internal BerserkerEffects Effects { get; private set; }
    internal PlayerProjectileEffect Projectile { get; private set; }

    internal const float WindupSeconds = .204f, ReturnSeconds = .516f, RunThreshold = 1.32f;
    static readonly AnimationCurve Dodge = new(
        new Keyframe(0, 0, 0, 0),
        new Keyframe(.27f, .108f, .86f, .86f),
        new Keyframe(.62f, .597f, 1.72f, 1.72f),
        new Keyframe(.86f, .94f, .8f, .8f),
        new Keyframe(1, 1, 0, 0));
    static readonly AnimationCurve Leap = new(
        new Keyframe(0, 0, 0, 0),
        new Keyframe(.22f, .067f, .72f, .72f),
        new Keyframe(.63f, .565f, 1.35f, 1.35f),
        new Keyframe(.9f, .953f, .92f, .92f),
        new Keyframe(1, 1, 0, 0));

    internal static float Approach(float elapsed, float distance)
    {
        bool far = distance > RunThreshold;
        float fraction = far ? 1f - Mathf.Min(2.035f / distance, .527f) : 1f;
        float lead = far ? WindupSeconds : 0f;
        float first = far ? Dodge.Evaluate(Mathf.Clamp01(elapsed / (lead + .059f))) : 0f;
        float launch = Mathf.Clamp01((elapsed - lead) / PlantSeconds);
        launch *= Mathf.Lerp(.27f, 1f, Mathf.SmoothStep(0, 1, launch / .54f));
        return (1f - fraction) * first + fraction * Leap.Evaluate(launch);
    }

    Vector3 bladeEnd;
    internal Vector3 BladeTip => blade.TransformPoint(bladeEnd);

    internal static readonly AnimationCurve Recovery = new(
        new Keyframe(0f, 0f, 0f, 0f),
        new Keyframe(.185f, .049f, .81f, .81f),
        new Keyframe(.49f, .53f, 2.11f, 2.11f),
        new Keyframe(.787f, .965f, .57f, .57f),
        new Keyframe(1f, 1f, 0f, 0f));

    PlayerAnimation host;
    Animator actor;
    PlayerModelVisibility visibility;
    Transform target;
    Quaternion rest;
    bool attacking;

    internal static void Select(PlayerStatus player, BerserkerActor model)
    {
        var current = player.GetComponentInChildren<BerserkerActor>(true);
        if (!model)
        {
            if (!current || !current.gameObject.activeSelf) return;
            current.Focus(null);
            current.gameObject.SetActive(false);
            var original = player.GetComponent<Animator>();
            original.enabled = true;
            current.host.SetVisualAnimator(original);
            current.visibility.Restore();
            return;
        }
        if (current && current.gameObject.activeSelf) return;
        var previous = new PlayerModelVisibility(player, current);
        if (!current)
        {
            current = Instantiate(model, player.transform, false);
            current.Projectile = current.gameObject.AddComponent<PlayerProjectileEffect>();
            current.transform.localScale = model.transform.localScale * (Size / player.transform.lossyScale.x);
        }
        current.host = player.GetComponent<PlayerAnimation>();
        current.actor = current.GetComponent<Animator>();
        current.visibility = previous;
        current.rest = player.transform.rotation;
        current.ResetSupport();
        current.attacking = false;
        previous.Hide();
        player.GetComponent<Animator>().enabled = false;
        current.gameObject.SetActive(true);
        current.host.SetVisualAnimator(current.actor);
    }

    internal void Focus(Transform enemy)
    {
        if (target == enemy) return;
        if (!target && enemy && !attacking && turnTime <= 0) rest = host.transform.rotation;
        target = enemy;
        if (!attacking && host) Aim();
    }

    Vector3 handPosition;
    Quaternion handRotation;
    Transform chest, headBone, shoulder, elbow, wrist;
    Transform otherShoulder, otherElbow, otherHand;
    bool offHand;

    void Awake()
    {
        Effects = GetComponent<BerserkerEffects>();
        var bounds = blade.GetComponent<MeshFilter>().sharedMesh.bounds;
        bladeEnd = new Vector3(bounds.center.x, bounds.center.y, bounds.min.z);
        handPosition = blade.localPosition;
        handRotation = blade.localRotation;
        actor = GetComponent<Animator>();
        chest = actor.GetBoneTransform(HumanBodyBones.Chest);
        headBone = actor.GetBoneTransform(HumanBodyBones.Head);
        shoulder = actor.GetBoneTransform(HumanBodyBones.RightUpperArm);
        elbow = actor.GetBoneTransform(HumanBodyBones.RightLowerArm);
        wrist = blade.parent;
        otherShoulder = actor.GetBoneTransform(HumanBodyBones.LeftUpperArm);
        otherElbow = actor.GetBoneTransform(HumanBodyBones.LeftLowerArm);
        otherHand = actor.GetBoneTransform(HumanBodyBones.LeftHand);
        BindLegs();
    }

    Quaternion guardWrist;
    Vector3 guardArc;
    float settleGrip;

    void RestAfterGuard(int id)
    {
        bool blending = actor.IsInTransition(0);
        bool fromGuard = id == Ready && blending && actor.GetCurrentAnimatorStateInfo(0).shortNameHash == Parry;
        if (id != Ready || (blending && !fromGuard) || (!fromGuard && settleGrip <= 0))
        {
            settleGrip = 0;
            return;
        }
        // 손목을 직선으로 섞으면 검이 머리를 스친다. 검날에서 머리와 가까운 점을 따라 호를 잇는다.
        var crown = headBone.position + headBone.up * (.112f * Size);
        Vector3 Arc()
        {
            var start = blade.position - crown;
            float depth = Mathf.Clamp(Vector3.Dot(start, blade.forward), .07f * Size, 1.166f * Size);
            return start - blade.forward * depth;
        }
        float weight = fromGuard ? Ease(.41f, .72f, actor.GetAnimatorTransitionInfo(0).normalizedTime) :
            Ease(0, .106f, settleGrip);
        float ticks = Time.deltaTime * 60;
        if (settleGrip > 0 && weight > 0 && ticks > 0)
        {
            var arc = Arc();
            var target = Vector3.Slerp(arc, transform.rotation * guardArc, weight * Mathf.Pow(.49f, ticks));
            var rotation = Quaternion.Slerp(wrist.rotation, transform.rotation * guardWrist,
                weight * Mathf.Pow(.64f, ticks));
            var delta = rotation * Quaternion.Inverse(wrist.rotation);
            var reach = crown + target - delta * (crown + arc - wrist.position);
            ShiftGrip(shoulder, elbow, wrist, reach - wrist.position);
            wrist.rotation = rotation;
        }
        settleGrip = fromGuard ? .12f : Mathf.Max(0, settleGrip - Time.deltaTime);
        guardWrist = Quaternion.Inverse(transform.rotation) * wrist.rotation;
        guardArc = Quaternion.Inverse(transform.rotation) * Arc();
    }

    void CarryBlade()
    {
        var state = actor.IsInTransition(0) ? actor.GetNextAnimatorStateInfo(0) : actor.GetCurrentAnimatorStateInfo(0);
        int id = state.shortNameHash;
        float t = state.normalizedTime;
        float onBack = id == Rest ? 1f :
            id == Stow ? Mathf.InverseLerp(.095f, .394f, t) :
            id == Draw ? 1f - Mathf.InverseLerp(.31f, .68f, t) : 0f;
        if (offHand || onBack > 0) blade.SetLocalPositionAndRotation(handPosition, handRotation);
        if (host && onBack < 1f) GuideSword(id, t);
        offHand = onBack > 0f;
        if (!offHand)
        {
            if (host)
            {
                EaseGrip(id, t);
                RestAfterGuard(id);
                ClearBlade(id, t);
            }
            return;
        }

        // 손을 놓는 구간만 보간한다. 검 하나를 그대로 써서 승리 중에도 중복되지 않는다.
        float w = Mathf.SmoothStep(0f, 1f, onBack);
        var pivot = chest.position + transform.rotation * new Vector3(.265f, .263f, -.258f) * Size;
        var axis = transform.rotation * new Vector3(.59f, .808f, .028f);
        var mount = Quaternion.LookRotation(axis, -transform.forward);
        var lift = (transform.right * .083f - transform.forward * .087f) * (Size * Mathf.Sin(w * Mathf.PI));
        blade.SetPositionAndRotation(Vector3.Lerp(blade.position, pivot, w) + lift,
            Quaternion.Slerp(blade.rotation, mount, w));
    }

    // 얼굴을 스치는 직선 보간을 피한다. 방어할 때는 팔을 먼저 들고 검이 이마를 넘은 뒤 내린다.
    void GuideSword(int id, float t)
    {
        // 검기를 보낸 뒤와 지면 파열을 준비할 때 손잡이가 허리띠를 피해 가도록 손목을 돌린다.
        float outward = id == Sweep ? -29f * (Ease(.488f, .589f, t) - Ease(.63f, .727f, t)) :
            id == Lift ? 19f * (Ease(.023f, .077f, t) - Ease(.088f, .146f, t)) : 0;
        if (outward != 0) wrist.rotation = Quaternion.AngleAxis(outward, Vector3.up) * wrist.rotation;
        float cover = 0;
        if (actor.IsInTransition(0))
        {
            int from = actor.GetCurrentAnimatorStateInfo(0).shortNameHash;
            if (id == Parry || id == Shatter || (from == Parry && id == Ready))
            {
                float phase = Mathf.Clamp01(actor.GetAnimatorTransitionInfo(0).normalizedTime);
                float lift = Mathf.Sin(phase * Mathf.PI);
                cover = lift * lift;
            }
        }

        float draw = id == Draw ? Ease(.33f, .527f, t) - Ease(.667f, .814f, t) :
            id == Stow ? Ease(.047f, .154f, t) - Ease(.249f, .394f, t) : 0f;
        // 머리와 검 사이의 간격은 원본 모델 단위로 계산한다.
        var toHead = (headBone.position - wrist.position) / Size + headBone.up * .112f;
        if (toHead.sqrMagnitude > 1.96f && cover == 0 && draw == 0) return;
        var delta = Vector3.up * (.126f * cover) - transform.forward * (.082f * draw);
        var turn = Quaternion.AngleAxis(-24 * cover, transform.forward) *
            Quaternion.AngleAxis(16 * draw, transform.right);
        var axis = turn * -blade.forward;
        var hilt = turn * (blade.position - wrist.position) / Size;
        float depth = Vector3.Dot(toHead - delta - hilt, axis);
        var offset = delta + hilt + axis * Mathf.Clamp(depth, .07f, 1.166f) - toHead;
        float distance = offset.magnitude;
        if ((distance > .40f || depth < -.066f) && cover == 0 && draw == 0) return;

        // GRS038은 검날보다 코등이가 넓다. 가까운 부분의 폭과 두께만큼 여유를 둔다.
        var normal = distance > .001f ? offset / distance : Vector3.up;
        float guard = 1f - Ease(.227f, .309f, depth);
        float width = (.081f + .071f * guard) * Mathf.Abs(Vector3.Dot(normal, turn * blade.right));
        float thickness = (.029f + .017f * guard) * Mathf.Abs(Vector3.Dot(normal, turn * blade.up));
        float space = .142f + .034f * Mathf.Abs(Vector3.Dot(normal, headBone.up)) + width + thickness;
        float room = SoftClearance(space - distance, .025f) * Ease(-.066f, .04f, depth);
        if (room <= .0001f && cover == 0 && draw == 0) return;

        // 손잡이는 손에 그대로 붙인다. 팔로 밀 수 있는 만큼만 옮기고 나머지는 손목으로 돌린다.
        float upper = Vector3.Distance(shoulder.position, elbow.position);
        float lower = Vector3.Distance(elbow.position, wrist.position);
        float share = Mathf.Clamp((.45f - depth) * 2.43f, .235f, 1);
        var hand = wrist.position + delta * Size;
        var reach = hand + normal * (Size * Mathf.Min(.132f, share * room)) - shoulder.position;
        var target = shoulder.position + Vector3.ClampMagnitude(reach, upper + lower - .005f);
        float rest = Mathf.Max(0, room - Vector3.Dot(target - hand, normal) / Size);
        float span = Mathf.Max(.11f, (hilt + axis * depth).magnitude);
        float tilt = Mathf.Min(27, Mathf.Atan(rest / span) * Mathf.Rad2Deg * 1.075f);
        if (tilt > .001f) turn = Quaternion.AngleAxis(tilt, Vector3.Cross(axis, normal)) * turn;
        var pole = Vector3.ProjectOnPlane(elbow.position - shoulder.position, wrist.position - shoulder.position);
        BendLimb(shoulder, elbow, wrist, target, pole, upper, lower, upper + lower - .005f, turn * wrist.rotation);
    }

    // 내려찍고 일어날 때는 양손을 함께 낮춰 허리 장식을 피한다.
    // 검을 어깨로 돌릴 때는 코등이가 흉갑 위로 지나가게 한다.
    void EaseGrip(int id, float t)
    {
        float low = id == HeavyState ? Ease(.475f, .54f, t) - Ease(.603f, .676f, t) : 0f;
        float lift = id == HeavyState ? Ease(.793f, .86f, t) :
            id == Back ? 1 - Ease(0, .11f, t) :
            id == Lift ? 1.75f * (Ease(.681f, .754f, t) - Ease(.783f, .871f, t)) :
            id == Shatter ? 1.45f * (Ease(.592f, .701f, t) - Ease(.743f, .834f, t)) :
            id == Fall ? 1.8f * (Ease(0, .08f, t) - Ease(.12f, .196f, t)) : 0f;
        if (low + lift <= 0) return;
        Vector3 shift = Vector3.up * (.04f * lift - .039f * low) + transform.forward * (.016f * lift);
        Vector3 before = wrist.position;
        ShiftGrip(shoulder, elbow, wrist, shift * Size);
        if (low > 0) ShiftGrip(otherShoulder, otherElbow, otherHand, wrist.position - before);

        // 팔을 접어 버틸 때 검과 손을 함께 돌려 코등이가 소매를 비껴 가게 한다.
        if (id == Shatter || id == Fall)
            wrist.rotation = Quaternion.AngleAxis(4f * lift, blade.up) * wrist.rotation;
    }

    static void ShiftGrip(Transform arm, Transform forearm, Transform hand, Vector3 shift)
    {
        Vector3 pole = Vector3.ProjectOnPlane(forearm.position - arm.position, hand.position - arm.position);
        float upper = Vector3.Distance(arm.position, forearm.position);
        float lower = Vector3.Distance(forearm.position, hand.position);
        BendLimb(arm, forearm, hand, hand.position + shift, pole, upper, lower, upper + lower - .003f, hand.rotation);
    }

    static float SoftClearance(float gap, float margin)
    {
        if (gap < -margin) return 0;
        if (gap > margin) return gap;
        return (margin + gap) * (margin + gap) / (4f * margin);
    }

    internal PlayerCombo Combo => host ? host.Combo : null;

    void LateUpdate()
    {
        if (Combo) return;
        if (!actor || !actor.isActiveAndEnabled) return;
        if (host) GroundPose();
        CarryBlade();
    }

    // 내려찍기 전에 검을 돌릴 때 손과 검을 함께 기울여 칼끝이 땅을 파고들지 않게 한다.
    void ClearBlade(int id, float t)
    {
        var tip = BladeTip;
        if (tip.y > transform.position.y + .45f) return;
        float gap = (tip.y - Floor(tip)) / Size - .043f;
        const float margin = .074f;
        if (gap > .35f) return;
        float press = id == HeavyState ? Ease(.43f, .45f, t) - Ease(.552f, .63f, t) :
            id == Regular ? Ease(.34f, .366f, t) - Ease(.43f, .55f, t) : 0f;
        if (gap > margin && press <= 0) return;
        var hand = blade.parent;
        var axis = tip - hand.position;
        float span = axis.magnitude;
        var hinge = Vector3.Cross(axis, Vector3.up);
        if (span < .01f || hinge.sqrMagnitude < .0001f) return;
        float rise = SoftClearance(-gap, margin);
        // 내려찍는 순간에만 검끝을 바닥 가까이 누른다. 턱이나 경사 위에서도 날의 두께만큼 띄운다.
        rise -= press * (1f - Ease(.208f, .35f, gap)) * Mathf.Clamp(gap + rise - .012f, 0, .154f);
        float start = Mathf.Asin(Mathf.Clamp(axis.y / span, -1f, 1f));
        float end = Mathf.Asin(Mathf.Clamp((axis.y + rise * Size) / span, -1f, 1f));
        hand.rotation = Quaternion.AngleAxis((end - start) * Mathf.Rad2Deg, hinge) * hand.rotation;
    }

    internal bool HasFocus => target;
    // 명중 직후 다음 적으로 자동 전환되기 전에 지면 종착점을 정한다.
    internal Vector3 RuptureFoot(Vector3 contact) =>
        target ? Vector3.Lerp(contact, target.position, .915f) : contact;

    float restSpeed;
    bool pacing;

    // 내려찍기와 타격 정지는 원속도로 둔다. 힘이 풀릴 때 검을 뽑고 복귀 발걸음과 맞춘다.
    void Update()
    {
        if (!pacing || !actor || !actor.isActiveAndEnabled) return;
        var state = actor.IsInTransition(0) ? actor.GetNextAnimatorStateInfo(0) : actor.GetCurrentAnimatorStateInfo(0);
        float t = state.normalizedTime;
        int action = state.shortNameHash;
        float rate = 1f;
        if (action == HeavyState)
            rate += .26f * Ease(.525f, .67f, t) * (1 - Ease(.785f, .90f, t));
        else if (action == Back)
        {
            // 어깨로 넘어갈 때 먼저 감고, 양발이 머리를 지나는 구간을 넓힌다.
            // 검을 뽑는 시점과 복귀 이동 시간은 그대로 둔다.
            float tuck = Ease(.192f, .307f, t) - Ease(.354f, .495f, t);
            float roll = Ease(.352f, .491f, t) - Ease(.576f, .657f, t);
            float rise = Ease(.57f, .681f, t) - Ease(.75f, .848f, t);
            rate += .334f * Ease(.018f, .161f, t) * (1 - Ease(.544f, .706f, t))
                  + .31f * tuck - .472f * roll + .36f * rise;
        }
        if (host)
        {
            float contact = action == HeavyState ? Slam : action == Regular ? Cut :
                action == Sweep ? Wave : action == Lift ? Cast : 0;
            if (contact > 0) rate *= host.AttackRate((contact - t) * state.length);
            else if (action == Forward || action == Back) rate *= host.TravelRate;
        }
        actor.speed = restSpeed * rate;
    }

    void EndPace()
    {
        if (pacing && actor) actor.speed = restSpeed;
        pacing = false;
    }

    void OnDisable() => EndPace();

    internal void BeginMove(bool close, bool standing)
    {
        EndPace();
        if (actor && actor.speed > 0)
        {
            restSpeed = actor.speed;
            pacing = true;
        }
        if (!target) rest = host.transform.rotation;
        origin = host.transform.position;
        left?.Push();
        right?.Push();
        attacking = true;
        if (standing && turnTime > 0)
        {
            // 검기와 균열은 제자리에서 쓴다. 진행 중인 두 번째 발도 준비 동작 안에서 딛는다.
            float scale = Mathf.Min(1f, .165f / turnTime);
            turnSpan *= scale;
            turnTime *= scale;
        }
        else turnTime = 0;
        if (close) actor.CrossFadeInFixedTime("Advance", .092f, 0, 0f);
    }

    internal void Retreat()
    {
        left?.Push();
        right?.Push();
        actor.CrossFadeInFixedTime("Retreat", .148f, 0, 0f);
    }

    internal void EndMove()
    {
        EndPace();
        attacking = false;
        if (!target && host) host.transform.rotation = rest;
        if (target && host) Aim();
    }

    internal void Use(string state)
    {
        if (actor && !attacking && actor.isActiveAndEnabled)
            actor.CrossFadeInFixedTime(state, .095f, 0, 0f);
    }

    public void OnAttackImpacted()
    {
        var st = actor.IsInTransition(0) ? actor.GetNextAnimatorStateInfo(0) : actor.GetCurrentAnimatorStateInfo(0);
        if (Effects && (st.shortNameHash == HeavyState || st.IsName("Base Layer.Attack")))
            Effects.Shock(st.shortNameHash == HeavyState);
        host?.OnAttackImpacted();
    }
    public void OnAttackFinished() => host?.OnAttackFinished();
    public void OnBattleStartFinished() => host?.OnBattleStartFinished();
}
