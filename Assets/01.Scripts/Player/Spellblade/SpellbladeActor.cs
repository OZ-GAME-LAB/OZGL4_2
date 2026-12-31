using UnityEngine;

// 3번 모험가의 장비와 애니메이션 이벤트만 담당한다. 전투와 가방은 기존 플레이어가 소유한다.
[DefaultExecutionOrder(150)]
[RequireComponent(typeof(Animator))]
public sealed class SpellbladeActor : MonoBehaviour
{
    public Transform sword, bow, arrow;
    public SkinnedMeshRenderer limbs;
    public LineRenderer cord;
    public Transform chest, leftGrip, rightGrip, nockHand;
    internal const float ShotSeconds = 2.7f;
    public const float Release = 1.24f / ShotSeconds;
    internal const float MeleeImpact = .34f;
    internal const float MagicImpact = .50f;
    SpellbladeEffects effects;
    internal const float RangedImpact = 1.39f / ShotSeconds;
    internal Vector3? Target { get; set; }
    const float BowScale = .92f;
    static readonly int Ranged = Animator.StringToHash("AttackRanged");
    static readonly int Buff = Animator.StringToHash("Buff");
    static readonly int Hit = Animator.StringToHash("Hit");
    static readonly int GuardBreak = Animator.StringToHash("GuardBreak");
    static readonly int ShieldUse = Animator.StringToHash("ShieldUse");
    static readonly int GuardReady = Animator.StringToHash("GuardReady");
    static readonly int GuardHit = Animator.StringToHash("GuardHit");
    static readonly int Victory = Animator.StringToHash("Victory");
    static readonly int Style = Animator.StringToHash("WeaponStyle");
    static readonly int Opening = Animator.StringToHash("BattleStart");
    static readonly int Idle = Animator.StringToHash("Idle");
    Animator actor;
    Transform hips, forearm, drawWrist, shoulder, bowShoulder, bowElbow, bowWrist;
    Transform head;
    Quaternion gaze;
    bool hasGaze;
    static readonly int Fall = Animator.StringToHash("Die");
    static readonly int Slash = Animator.StringToHash("Attack");
    static readonly int Magic = Animator.StringToHash("AttackMagic");
    PlayerAnimation host;
    PlayerModelVisibility visibility;
    Vector3 releasePosition, arrivalPosition;
    Quaternion releaseRotation;
    bool fired;

    // 회전 베기와 후방 회피는 한 클립으로 재생한다.
    Transform mover;
    Vector3 origin, contact;
    Quaternion facing, aimRotation;

    Transform selected;
    Quaternion neutral, turnFrom, turnTo;
    float turnTime, turnLength;
    float aimLead;
    bool focused;
    float toeAngleL, toeAngleR, stepL, stepR, weightShift;
    Vector2 plantedTurn, priorLift;
    float priorShift;

    void RememberFeet()
    {
        plantedTurn = new Vector2(toeAngleL, toeAngleR);
        priorLift = new Vector2(stepL, stepR);
        priorShift = weightShift;
    }

    internal bool HasFocus => focused && selected;

    internal void Focus(Transform enemy)
    {
        if (!host) return;
        if (!enemy)
        {
            selected = null;
            if (focused && !mover) host.transform.rotation = neutral;
            focused = false;
            turnLength = 0;
            toeAngleL = toeAngleR = stepL = stepR = weightShift = 0f;
            return;
        }
        if (!focused) neutral = host.transform.rotation;
        if (focused && selected == enemy) return;
        focused = true;
        selected = enemy;
        if (!mover) BeginTurn();
    }

    void BeginTurn()
    {
        if (!selected || !host) return;
        var aim = Vector3.ProjectOnPlane(selected.position - host.transform.position,Vector3.up);
        if (aim.sqrMagnitude < .01f) return;
        RememberFeet();
        turnFrom = host.transform.rotation;
        turnTo = Quaternion.LookRotation(aim);
        turnTime = 0;
        float delta = Quaternion.Angle(turnFrom,turnTo);
        turnLength = delta < .1f ? (plantedTurn.sqrMagnitude > .04f ? .124f : 0f)
            : Mathf.Clamp(.137f + delta*.0047f, .18f, .46f);
    }

    // 축발을 먼저 고정하고, 반대 발이 체중을 받은 다음에 따라 돌린다.
    void FaceSelection()
    {
        stepL = stepR = toeAngleL = toeAngleR = weightShift = 0;
        if (!host || turnLength <= 0) return;
        turnTime += Time.deltaTime;
        float t = Mathf.Clamp01(turnTime/turnLength);
        if (mover)
        {
            // 공격을 시작해도 들었던 발이 한 프레임에 떨어지지 않도록 한다.
            float hold = 1 - Ramp(0, 1, t);
            stepL = priorLift.x * hold;
            stepR = priorLift.y * hold;
            weightShift = priorShift * hold;
            toeAngleL = plantedTurn.x * hold;
            toeAngleR = plantedTurn.y * hold;
            if (t >= 1) turnLength = 0;
            return;
        }
        var angle = Mathf.DeltaAngle(turnFrom.eulerAngles.y,turnTo.eulerAngles.y);
        float body = Ramp(.025f,.975f,t);
        host.transform.rotation = Quaternion.Slerp(turnFrom,turnTo,body);
        float lead = Ramp(0,.57f,t), trail = Ramp(.43f,1f,t);
        float lift = Mathf.Min(.034f,.00126f*Mathf.Abs(angle));
        // 반대쪽 적을 눌렀을 때 각 발이 원래 딛고 있던 방향에서 차례로 회전한다.
        float remain = 1 - Ramp(0, .108f, turnTime);
        weightShift = Mathf.Max(priorShift * remain, .69f * lift * Mathf.Sin(Mathf.PI*t));
        float l = angle>0 ? trail : lead, r = angle>0 ? lead : trail;
        float liftL = Mathf.Min(.034f, .00126f * Mathf.Abs(angle - plantedTurn.x));
        float liftR = Mathf.Min(.034f, .00126f * Mathf.Abs(angle - plantedTurn.y));
        stepL = Mathf.Max(priorLift.x * remain, liftL * Mathf.Pow(4*l*(1-l), 1.55f));
        stepR = Mathf.Max(priorLift.y * remain, liftR * Mathf.Pow(4*r*(1-r), 1.55f));
        toeAngleL = angle*(l-body) + plantedTurn.x * (1-l);
        toeAngleR = angle*(r-body) + plantedTurn.y * (1-r);
        if (t>=1) turnLength=0;
    }

    internal void StartStep(Transform root, Vector3 destination, Quaternion direction)
    {
        aimLead = 0;
        if (turnLength > 0)
        {
            // 다음 적을 보던 도중 활이나 주문으로 바뀌면 돌던 방향만 이어받는다.
            float remaining = Mathf.DeltaAngle(root.eulerAngles.y, direction.eulerAngles.y);
            float angle = Mathf.DeltaAngle(turnFrom.eulerAngles.y, turnTo.eulerAngles.y);
            float u = Mathf.InverseLerp(.025f, .975f, turnTime / turnLength);
            if (Mathf.Abs(remaining) > 1 && angle * remaining > 0)
                aimLead = Mathf.Min(14, 6 * u * (1 - u) * angle / (.95f * turnLength * remaining));
            RememberFeet();
            turnTime = 0;
            turnLength = .106f;
        }
        mover = root;
        origin = root.position;
        contact = destination;
        facing = root.rotation;
        aimRotation = direction;
    }

    // 도약할 때 가속하고, 허리를 낮춰 검을 모은 뒤 한 번에 벤다.
    // 명중 직후에 짧게 감속하고 몸이 검을 따라 돌아가도록 한다.
    static readonly AnimationCurve Tempo = new AnimationCurve(
        new Keyframe(0, 1.35f), new Keyframe(.054f, 1.42f),
        new Keyframe(.159f, .936f, -3.2f, -3.2f), new Keyframe(.205f, .744f, -6f, -6f),
        new Keyframe(.225f, .57996f, -9.2428f, -1.8f), new Keyframe(.259f, 0.5440f, -1.7f, -1.7f),
        new Keyframe(.28f, 0.398f, -3.6f, -3.6f), new Keyframe(.287f, .375f, 0f, 6f), new Keyframe(.313f, 1.115f, 10f, 10f),
        new Keyframe(.326f, 1.16f), new Keyframe(.34f, .81f, -24f, -24f),
        new Keyframe(.351f, .435f), new Keyframe(.358f, .446f, 3f, 3f),
        new Keyframe(.384f, .76f, 4f, 4f), new Keyframe(.402f, .723f),
        new Keyframe(.437f, .533f), new Keyframe(.46f, .661f, 9f, 9f),
        new Keyframe(.502f, .91f), new Keyframe(.555f, .821f, -1.5f, -1.5f),
        new Keyframe(.624f, .74f, -.6f, -.6f), new Keyframe(.702f, .703f),
        new Keyframe(.764f, .612f), new Keyframe(.833f, .886f),
        new Keyframe(.89f, .939f));

    // 사격 클립의 초 단위. 활을 쥐는 순간은 지키고 조준이 끝날 때 활시위를 놓는다.
    // 활을 걸고 검을 잡을 때는 천천히, 검을 뽑을 때는 빠르게 움직인 뒤 자세를 잡는다.
    static readonly AnimationCurve ExchangeTempo = new AnimationCurve(
        new Keyframe(0, 1.93f), new Keyframe(.154f, 2.76f),
        new Keyframe(.31f, 2.25f), new Keyframe(.396f, 2.48f),
        new Keyframe(.53f, 1.425f), new Keyframe(.587f, 1.44f),
        new Keyframe(.732f, 2.48f), new Keyframe(.812f, 2.51f),
        new Keyframe(.969f, 1.60f), new Keyframe(1.115f, 1.35f),
        new Keyframe(1.204f, 1.29f), new Keyframe(1.315f, 1.62f), new Keyframe(1.405f, 1.39f),
        new Keyframe(1.516f, 2.39f), new Keyframe(1.633f, 2.26f),
        new Keyframe(1.829f, 2.91f), new Keyframe(1.944f, 2.4f, -7f, -7f),
        new Keyframe(2.04f, 1.45f), new Keyframe(2.117f, 1.38f),
        new Keyframe(2.259f, 2.06f), new Keyframe(2.365f, 1.84f),
        new Keyframe(2.462f, 1.93f), new Keyframe(2.565f, 1f));

    // 검이 닿기 직전에 전진을 멈추고, 반동을 받아 뒤로 뛴다.
    static readonly AnimationCurve Travel = new AnimationCurve(
        new Keyframe(.035f, 0f),
        new Keyframe(.094f, .099f, 3.3f, 3.3f),
        new Keyframe(.164f, .457f, 6.24f, 6.24f),
        new Keyframe(.233f, .835f, 3.04f, 3.04f),
        new Keyframe(.274f, .908f, .75f, .75f),
        new Keyframe(.311f, .978f, 1.87f, 1.87f),
        new Keyframe(.337f, 1f),
        new Keyframe(.54f, 1f),
        new Keyframe(.59f, .837f, -5.3f, -5.3f),
        new Keyframe(.65f, .436f, -6.47f, -6.47f),
        new Keyframe(.721f, .078f, -3.05f, -3.05f),
        new Keyframe(.776f, 0f));
    static readonly Vector2 RearToe = new Vector2(.204f, -.225f);

    // 조준할 때 뒷발을 축으로 삼는다. 앞발이 떠 있을 때만 몸의 방향을 바꾼다.
    static float FacingStep(int state, float t)
    {
        if (state == Ranged) return Window(t * ShotSeconds, .31f, .83f, 1.66f, 2.20f);
        return Window(t, .024f, .314f, .62f, .891f);
    }

    void Pivot(int state, float t)
    {
        if (!mover) return;
        float stride = FacingStep(state,t);
        float orient = state == Ranged ? Ramp(.021f,.30f,t) : Ramp(.012f,.288f,t);
        if (aimLead > 0 && orient < 1)
        {
            float lead = .36f * (1 - Mathf.Exp(-aimLead * turnTime / .36f));
            float early = lead * (1 - orient) * (1 - orient);
            // 상체가 먼저 돌아가는 동안 양발은 원래 발자국에서 출발한다.
            float pivot = early * (1 - stride) * Mathf.DeltaAngle(facing.eulerAngles.y, aimRotation.eulerAngles.y);
            toeAngleL -= pivot;
            toeAngleR -= pivot;
            orient += early;
        }
        var turn = Quaternion.Slerp(facing, aimRotation, orient);
        var offset = new Vector3(RearToe.x, 0, RearToe.y) * transform.lossyScale.y;
        var anchor = origin + facing * offset;
        mover.SetPositionAndRotation(Vector3.Lerp(origin,anchor - turn * offset,stride), turn);
    }

    float baseSpeed;
    bool pacing;
    void StopTempo()
    {
        if (pacing && actor) actor.speed = baseSpeed;
        pacing = false;
    }
    void OnDisable()
    {
        hasGaze = false;
        StopTempo();
    }

    internal bool ReturningToIdle
    {
        get
        {
            if (!actor || !actor.isActiveAndEnabled) return false;
            var pose = actor.GetCurrentAnimatorStateInfo(0);
            if (!actor.IsInTransition(0)) return pose.shortNameHash != Idle;
            // 베기 착지와 손목 반동 이후의 대기 블렌드만 다음 동작과 겹친다.
            return pose.shortNameHash != Slash || actor.GetNextAnimatorStateInfo(0).shortNameHash != Idle ||
                   actor.GetAnimatorTransitionInfo(0).normalizedTime < .54f;
        }
    }

    internal void EndStep()
    {
        StopTempo();
        mover = null;
        if (focused) BeginTurn();
    }

    void Pace(float rate)
    {
        if (!pacing) { baseSpeed = actor.speed; pacing = true; }
        actor.speed = baseSpeed * rate;
    }

    void Step(float time)
    {
        if (!mover) return;
        Pace(Tempo.Evaluate(time) * (host ? host.AttackRate(MeleeImpact - time) : 1f));
        float turn = Ramp(0,.133f,time);
        mover.SetPositionAndRotation(Vector3.Lerp(origin,contact,Travel.Evaluate(time)),
            Quaternion.Slerp(facing,aimRotation,turn));
    }

    public static SpellbladeActor Model => Resources.Load<SpellbladeActor>("Spellblade03");

    public static void Select(PlayerStatus player, SpellbladeActor prefab)
    {
        if (!player) return;
        var active = player.GetComponentInChildren<SpellbladeActor>(true);
        if (!prefab)
        {
            if (active && active.gameObject.activeSelf) active.Restore();
            return;
        }
        if (active && active.gameObject.activeSelf) return;

        var original = player.GetComponent<Animator>();
        var previous = new PlayerModelVisibility(player, active);
        if (!active) active = Instantiate(prefab, player.transform, false);
        active.host = player.GetComponent<PlayerAnimation>();
        active.visibility = previous;
        previous.Hide();
        original.enabled = false;
        active.gameObject.SetActive(true);
        active.host.SetVisualAnimator(active.GetComponent<Animator>());
    }

    void Restore()
    {
        Focus(null);
        var original = host.GetComponent<Animator>();
        gameObject.SetActive(false);
        original.enabled = true;
        host.SetVisualAnimator(original);
        visibility.Restore();
    }

    static Vector3 Top(float amount) => Vector3.Lerp(new Vector3(0,.592f,-.303f), new Vector3(0,.461f,-.412f), amount);
    static Vector3 Bottom(float amount) => Vector3.Lerp(new Vector3(0,-.599f,-.286f), new Vector3(0,-.475f,-.400f), amount);

    void Awake()
    {
        actor = GetComponent<Animator>();
        leftFoot = new Foot(actor,true);
        rightFoot = new Foot(actor,false);
        effects = GetComponent<SpellbladeEffects>();
        hips = actor.GetBoneTransform(HumanBodyBones.Hips);
        head = actor.GetBoneTransform(HumanBodyBones.Head);
        forearm = actor.GetBoneTransform(HumanBodyBones.RightLowerArm);
        shoulder = actor.GetBoneTransform(HumanBodyBones.RightUpperArm);
        bowShoulder = actor.GetBoneTransform(HumanBodyBones.LeftUpperArm);
        bowElbow = actor.GetBoneTransform(HumanBodyBones.LeftLowerArm);
        bowWrist = actor.GetBoneTransform(HumanBodyBones.LeftHand);
        drawWrist = actor.GetBoneTransform(HumanBodyBones.RightHand);
        bow.localScale = Vector3.one * BowScale;
    }
    public void OnAttackImpacted() => host?.OnAttackImpacted();
    public void OnAttackFinished()
    {
        RestoreSword();
        host?.OnAttackFinished();
    }

    internal void RestoreSword()
    {
        if (!host) return;
        actor.SetFloat(Style, 0);
        if (host.TryGetComponent<PlayerWeaponVisual>(out var visual))
            visual.Equip(AttackStyle.Melee);
    }
    public void OnBattleStartFinished() => host?.OnBattleStartFinished();

    public void PlayBuff() => PlayItem(Buff);
    internal void PlayShieldUse() => PlayItem(ShieldUse);

    void PlayItem(int key)
    {
        if (!actor || !actor.isActiveAndEnabled || !actor.HasState(0,key)) return;
        int from = (actor.IsInTransition(0) ? actor.GetNextAnimatorStateInfo(0) : actor.GetCurrentAnimatorStateInfo(0)).shortNameHash;
        if (from == Idle || from == Buff || from == ShieldUse)
            actor.CrossFadeInFixedTime(key, key == ShieldUse ? .096f : .105f, 0, 0f);
    }

    static float Window(float t, float a, float b, float c, float d) =>
        Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a,b,t)) *
        Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(c,d,t));

    // 장비 포인트가 바뀔 때만 양손을 손잡이에 붙인다. 팔꿈치가 뒤집히지 않게 굽힘 방향을 함께 준다.
    static void Reach(Transform upper, Transform elbow, Transform wrist, Transform grip,
        Vector3 point, Quaternion rotation, Vector3 pole, float weight)
    {
        if (weight <= 0) return;
        var wristRotation = rotation * Quaternion.Inverse(grip.rotation) * wrist.rotation;
        var end = point - rotation * (Quaternion.Inverse(grip.rotation) * (grip.position - wrist.position));
        var reach = end - upper.position;
        var u = elbow.position - upper.position;
        var v = wrist.position - elbow.position;
        float len = Mathf.Clamp(reach.magnitude, Mathf.Abs(u.magnitude - v.magnitude) + .001f, u.magnitude + v.magnitude - .00025f);
        var dir = reach.normalized;
        float lead = (u.sqrMagnitude + len * len - v.sqrMagnitude) / (2 * len);
        var bend = Vector3.ProjectOnPlane(pole, dir).normalized;
        var joint = dir * lead + bend * Mathf.Sqrt(Mathf.Max(0, u.sqrMagnitude - lead * lead));
        var oldUpper = upper.localRotation;
        var oldElbow = elbow.localRotation;
        var oldWrist = wrist.localRotation;
        upper.rotation = Quaternion.FromToRotation(u, joint) * upper.rotation;
        elbow.rotation = Quaternion.FromToRotation(wrist.position - elbow.position, dir * len - joint) * elbow.rotation;
        wrist.rotation = wristRotation;
        upper.localRotation = Quaternion.Slerp(oldUpper, upper.localRotation, weight);
        elbow.localRotation = Quaternion.Slerp(oldElbow, elbow.localRotation, weight);
        wrist.localRotation = Quaternion.Slerp(oldWrist, wrist.localRotation, weight);
    }

    void Imbue(float t)
    {
        float focus = Window(t, .043f, .371f, .562f, .944f);
        if (focus <= 0) return;
        var root = transform.rotation;
        var center = chest.position;
        float scale = transform.lossyScale.y;
        var guard = center + root * new Vector3(.142f, -.143f, .326f) * scale;
        var direction = root * new Vector3(-.29f, .86f, .383f).normalized;
        var turn = Quaternion.FromToRotation(-rightGrip.up, direction) * rightGrip.rotation;
        Reach(shoulder, forearm, drawWrist, rightGrip, guard, turn, root * new Vector3(.65f,-1f,-.24f), focus);
        float slide = Ramp(.256f,.63f,t);
        var palm = guard + (direction * (.14f + .17f*slide) - transform.right*.094f) * scale;
        Reach(bowShoulder, bowElbow, bowWrist, leftGrip, palm, leftGrip.rotation,
            root * new Vector3(-.65f,-1f,-.2f), focus);
    }
    // P09 장화의 뒤축과 앞코, 안쪽과 바깥쪽 모서리. 발목 본 기준 좌표다.
    sealed class Foot
    {
        readonly Transform hip, knee, ankle, toe;
        readonly float mirror;
        Vector3 target, bend;
        Quaternion rotation;
        float upper, lower;
        public float gap;
        public Vector3 Thigh => hip.position;

        public Foot(Animator a, bool left)
        {
            hip = a.GetBoneTransform(left ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg);
            knee = a.GetBoneTransform(left ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg);
            ankle = a.GetBoneTransform(left ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot);
            toe = a.GetBoneTransform(left ? HumanBodyBones.LeftToes : HumanBodyBones.RightToes);
            mirror = left ? 1f : -1f;
        }

        public void Measure(SpellbladeActor rig, Vector2 mark, float weight, float scale, float turn, Vector3 pelvisAxis)
        {
            // 골반 이동 전의 무릎 평면과 발끝이 가리키는 방향을 보존한다.
            var limb = ankle.position - hip.position;
            var raw = Vector3.ProjectOnPlane(knee.position - hip.position, limb);
            var foot = Vector3.ProjectOnPlane(toe ? toe.position-ankle.position : pelvisAxis, Vector3.up);
            var ahead = foot.sqrMagnitude > .00016f ? foot.normalized : pelvisAxis;
            if (Mathf.Abs(turn) > .001f) ahead = Quaternion.AngleAxis(turn,Vector3.up)*ahead;
            var stable = (ahead*.72f + pelvisAxis*.28f).normalized;
            var source = raw.sqrMagnitude > .00001f ? raw.normalized : stable;
            bend = Vector3.Lerp(source,stable,weight);
            rotation = ankle.rotation;
            if (Mathf.Abs(turn) > .001f) rotation = Quaternion.AngleAxis(turn,Vector3.up)*rotation;
            var drift = rig.transform.TransformPoint(new Vector3(mark.x, 0, mark.y)) - (toe ? toe.position : ankle.position);
            drift.y = 0;
            var slide = Vector3.ClampMagnitude(drift, .177f * scale) * weight;
            target = ankle.position + slide;
            if (toe && Mathf.Abs(turn) > .001f)
                target += (Quaternion.AngleAxis(turn,Vector3.up) * (ankle.position-toe.position)) - (ankle.position-toe.position);
            upper = Vector3.Distance(hip.position, knee.position);
            lower = Vector3.Distance(knee.position, ankle.position);
            float sole = float.PositiveInfinity;
            void Edge(float x, float y, float z)
            {
                var p = target + rotation * new Vector3(x * mirror, y, z) * scale;
                sole = Mathf.Min(sole, p.y - rig.Floor(p));
            }
            Edge(.041f,.136f,.001f);
            Edge(-.046f,.134f,.003f);
            Edge(.022f,.052f,.081f);
            Edge(-.019f,.063f,.073f);
            Edge(.002f,.174f,-.074f);
            Edge(-.026f,.172f,-.044f);
            Edge(.025f,.172f,-.044f);
            gap = sole;
        }

        public float Place(float height, float scale)
        {
            target.y += height - gap;
            var d = hip.position - target;
            float reach = upper + lower - .008f * scale;
            return Mathf.Sqrt(Mathf.Max(0, reach * reach - d.x*d.x - d.z*d.z)) - d.y;
        }

        public void Solve()
        {
            var axis = (target - hip.position).normalized;
            var pivot = Vector3.ProjectOnPlane(bend, axis);
            if (pivot.sqrMagnitude < 1e-9f || upper < .001f || lower < .001f) return;
            float span = Mathf.Clamp(Vector3.Distance(hip.position,target), Mathf.Abs(upper-lower)+.0001f, upper+lower-.0001f);
            float along = (upper*upper - lower*lower + span*span)/(2*span);
            var joint = axis*along + pivot.normalized*Mathf.Sqrt(Mathf.Max(0,upper*upper-along*along));
            hip.rotation = Quaternion.FromToRotation(knee.position - hip.position, joint) * hip.rotation;
            knee.rotation = Quaternion.FromToRotation(ankle.position - knee.position, axis*span - joint) * knee.rotation;
            ankle.rotation = rotation;
        }
    }

    Foot leftFoot, rightFoot;
    Terrain floor;

    float Floor(Vector3 point)
    {
        if (floor && floor.isActiveAndEnabled) return floor.SampleHeight(point) + floor.transform.position.y;
        return transform.position.y - .02f;
    }

    static float Ramp(float a, float b, float t) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a,b,t));

    static Vector2 SpinMark(Vector2 mark,float angle)
    {
        var p = Quaternion.AngleAxis(angle,Vector3.up) * new Vector3(mark.x,0,mark.y);
        return new Vector2(p.x,p.z);
    }

    void Footwork(int key, float t)
    {
        if (!host || key == Fall || !hips) return;
        if (!floor || !floor.isActiveAndEnabled) floor = Terrain.activeTerrain;
        float scale = transform.lossyScale.y;
        bool melee = key == Slash;
        var left = new Vector2(-.276f, .212f);
        var right = RearToe;
        float pin = key == Idle || key == Opening || key == Victory || key == ShieldUse || key == Buff || key == Magic ||
            key == GuardReady || key == GuardHit || key == GuardBreak || key == Hit ? 1 : 0;
        // 첫발이 바닥을 떠날 때까지 회전 중 디뎠던 발자국을 천천히 놓는다.
        if (melee && turnLength > 0) pin = 1 - Ramp(.008f, .068f, t);
        float liftL = 0;
        if (key == Ranged)
        {
            // 검을 넣는 동안 앞발을 옮기고, 활을 걸고 나서 원래 보폭을 회복한다.
            float stride = FacingStep(key, t);
            left += new Vector2(.191f, .065f) * stride;
            liftL = .054f * 4 * stride * (1 - stride);
            pin = 1;
        }
        // 피격 시 뒷발에 무게를 싣고 앞발만 들었다 내려놓는다.
        if (key == Hit || key == GuardBreak)
        {
            float flinch = key == GuardBreak ? Window(t,.12f,.265f,.314f,.57f) : Window(t, .016f, .20f, .244f, .595f);
            left += new Vector2(-.063f, .017f) * flinch;
            liftL = .048f * flinch;
        }
        if (key == Magic && mover)
        {
            float stride = FacingStep(key, t);
            float amount = Mathf.Clamp01(Quaternion.Angle(facing, aimRotation) / 25f);
            liftL = .036f * 4 * stride * (1 - stride) * amount;
        }
        if (key == Idle && actor.IsInTransition(0))
        {
            int from = actor.GetCurrentAnimatorStateInfo(0).shortNameHash;
            if (from != Opening && from != ShieldUse && from != Ranged && from != Buff && from != Magic && from != GuardHit && from != GuardReady && from != GuardBreak && from != Hit)
                pin = Ramp(0, .95f, actor.GetAnimatorTransitionInfo(0).normalizedTime);
        }
        // 발은 지면에 둔 채 골반과 상체만 타격 방향으로 관성을 이어간다.
        float follow = melee ? Window(t,.326f,.383f,.397f,.483f) : 0;
        if (Mathf.Abs(toeAngleL)>.001f) left = SpinMark(left,toeAngleL);
        if (Mathf.Abs(toeAngleR)>.001f) right = SpinMark(right,toeAngleR);
        var pelvisAxis = Vector3.Cross(rightFoot.Thigh - leftFoot.Thigh,Vector3.up).normalized;
        leftFoot.Measure(this,left,pin,scale,toeAngleL,pelvisAxis);
        rightFoot.Measure(this,right,pin,scale,toeAngleR,pelvisAxis);
        float low = Mathf.Min(leftFoot.gap, rightFoot.gap);
        float air = 0;
        if (melee)
        {
            // 도약과 뒤로 뛰는 동안만 양발이 뜬다. 이동이 끝나는 순간에 맞춰 착지한다.
            float advance = Window(t,.036f,.172f,.211f,.337f);
            float evade = Window(t,.541f,.629f,.662f,.776f);
            air = Mathf.Max(advance*.121f, evade*.132f)*scale;
            if (advance > 0 || evade > 0) air = Mathf.Max(air,low);
        }
        float planted = air - .002f * scale;
        float toeFree = 1f-pin;
        float l = planted + scale*(liftL + stepL) + Mathf.Max(0,leftFoot.gap-low-.024f*scale)*toeFree;
        float r = planted + scale*stepR + Mathf.Max(0,rightFoot.gap-low-.024f*scale)*toeFree;
        if (melee)
        {
            l -= Mathf.Min(Mathf.Max(0,l-planted),.124f*scale*Window(t,.516f,.60f,.705f,.785f));
            r -= (r-planted)*.355f*Window(t,.798f,.836f,.852f,.886f);
        }
        hips.position += transform.forward * (.058f * scale * follow);
        float ceiling = Mathf.Min(leftFoot.Place(l,scale),rightFoot.Place(r,scale));
        float desired = planted-low;
        if (!melee)
        {
            // 급격한 높이 변화는 완화하되, 어느 다리도 완전히 펴져서 뒤집히지 않게 한다.
            float minHip = key == GuardReady || key == GuardHit || key == GuardBreak ? .814f : .842f;
            desired = Mathf.Max(desired,transform.position.y+minHip*scale-hips.position.y);
        }
        else
        {
            // 착지 후 원본의 빠른 기립을 완화한다. 양발이 닿은 뒤 골반을 서서히 올린다.
            float settle = Window(t,.726f,.778f,.852f,.907f);
            float recover = Mathf.Lerp(.662f,.879f,Ramp(.775f,.8605f,t));
            float baseY = transform.position.y + scale * recover;
            desired = Mathf.Lerp(desired,baseY-hips.position.y,settle);
        }
        float rise = Mathf.Min(desired,ceiling);
        if (melee) rise -= scale*.031f*Window(t,.001f,.062f,.071f,.112f);
        rise -= weightShift * scale;
        hips.position += Vector3.up * rise;
        leftFoot.Solve();
        rightFoot.Solve();

    }

    // P09 견갑의 궤적에 맞춘 양팔 회전. 가슴 기준으로 왼팔과 오른팔의 위팔, 아래팔, 손을 차례로 저장한다.
    [SerializeField, HideInInspector] Quaternion[] exchange;

    void ExchangeArms(float sec)
    {
        const int stride = 6;
        if (exchange == null || exchange.Length < stride * 2) return;
        float weight = Window(sec, 0, .072f, 2.606f, 2.696f);
        if (weight <= 0) return;
        int last = exchange.Length / stride - 1;
        float sample = Mathf.Clamp01(sec / ShotSeconds) * last;
        int frame = Mathf.Min((int)sample, last - 1);
        var basis = chest.rotation;
        void Apply(Transform bone, int slot)
        {
            int index = frame * stride + slot;
            var q = Quaternion.Slerp(exchange[index], exchange[index + stride], sample - frame);
            bone.rotation = Quaternion.Slerp(bone.rotation, basis * q, weight);
        }
        Apply(bowShoulder, 0);
        Apply(bowElbow, 1);
        Apply(bowWrist, 2);
        Apply(shoulder, 3);
        Apply(forearm, 4);
        Apply(drawWrist, 5);
    }

    // 손이 등 위의 손잡이에 닿을 때만 무기의 기준점을 바꾼다.
    void SwapAndDraw(float sec, Quaternion mount)
    {
        ExchangeArms(sec);
        var root = transform.rotation;
        float unit = chest.lossyScale.y;
        // 화살을 보낸 뒤 활 끝이 앞다리를 지날 때 손과 활을 함께 앞으로 보낸다.
        float clear = Window(sec,1.496f,1.716f,1.757f,1.949f);
        if (clear > 0)
            Reach(bowShoulder,bowElbow,bowWrist,leftGrip,
                leftGrip.position+transform.forward*(.042f*unit),leftGrip.rotation,
                bowElbow.position-bowShoulder.position,clear);
        var seat = chest.position + mount * new Vector3(.212f,.215f,-.202f) * unit;
        var seatRotation = mount * Quaternion.Euler(0,0,-36f);
        float carry = Window(sec, .423f, .493f, 2.12f, 2.20f);
        sword.SetPositionAndRotation(Vector3.Lerp(rightGrip.position,seat,carry),
            Quaternion.Slerp(rightGrip.rotation,seatRotation,carry));

        var back = new Vector3(-.077f,-.138f,-.258f);
        var socket = new Vector3(-.207f,.126f,-.192f);
        float draw = Window(sec, .338f,.555f,2.127f,2.32f);
        var anchor = chest.position + mount * Vector3.Lerp(back, socket, draw) * unit;
        var strap = mount * Quaternion.Euler(0,0,34f) * Quaternion.Euler(0,-90f,0);
        float hand = Window(sec, .504f,.556f,2.11f,2.166f);
        float outstretched = Window(sec, .557f,.929f,1.68f,2.118f);
        float aim = Window(sec,.785f,1.106f,1.263f,1.53f);
        var forward = Target.HasValue ? Target.Value-leftGrip.position : transform.forward;
        if (forward.sqrMagnitude < .001f) forward = transform.forward;
        var aimRotation = Quaternion.LookRotation(forward,root * new Vector3(-.168f,1f,0));
        var raised = root * Quaternion.Euler(7f,-13f,18f);
        var aimBow = Quaternion.Slerp(raised,aimRotation,aim);
        var gripRotation = Quaternion.Slerp(strap,aimBow,outstretched);
        // 활 아래쪽이 허벅지 바깥으로 지나가게 한다. 조준을 시작하면 이 회전은 끝난다.
        float arc = Window(sec,.455f,.672f,.779f,.971f) + Window(sec,1.546f,1.799f,1.981f,2.177f);
        var tilt = Quaternion.Euler(-13f*arc,14f*arc,-25f*arc);
        gripRotation = root * tilt * Quaternion.Inverse(root) * gripRotation;
        gripRotation = Quaternion.AngleAxis(-6.5f*clear,transform.right) * gripRotation;
        var releaseClearance = transform.right * (.022f * unit * Window(sec,2.118f,2.203f,2.235f,2.32f));
        bow.SetPositionAndRotation(Vector3.Lerp(anchor,leftGrip.position,hand)-releaseClearance,gripRotation);
    }

    internal void PoseCombo(PlayerCombo combo)
    {
        bool shooting = combo.Style == AttackStyle.Ranged;
        float t = combo.Phase;
        DrawString(shooting && t>=0,t*ShotSeconds,t);
        if (!effects) return;
        var action = t<0 ? SpellbladeEffects.Action.None :
            shooting ? SpellbladeEffects.Action.Arrow : combo.Style == AttackStyle.Melee ?
            SpellbladeEffects.Action.Blade : SpellbladeEffects.Action.Spell;
        effects.Draw(action,Mathf.Max(0,t),shooting ? ShotSeconds : combo.Style == AttackStyle.Melee ? 1.37143f : 1.26f,
            shooting ? RangedImpact : combo.Style == AttackStyle.Melee ? MeleeImpact : MagicImpact);
    }

    void LateUpdate()
    {
        if (host && host.Combo) return;
        var from = actor.GetCurrentAnimatorStateInfo(0);
        var state = actor.IsInTransition(0) ? actor.GetNextAnimatorStateInfo(0) : from;
        int key = state.shortNameHash;
        FaceSelection();
        if (key == Slash) Step(state.normalizedTime);
        else
        {
            if (key == Ranged && mover)
                Pace(ExchangeTempo.Evaluate(state.normalizedTime * ShotSeconds) *
                    (host ? host.AttackRate((Release - state.normalizedTime) * ShotSeconds) : 1f));
            else if (key == Magic && host && host.TravelRate > 1f)
                Pace(host.AttackRate((MagicImpact - state.normalizedTime) * state.length));
            else StopTempo();
            if (key == Ranged || key == Magic) Pivot(key, state.normalizedTime);
        }
        float style = actor.GetFloat(Style);
        Footwork(key, state.normalizedTime);
        // 활을 걸고 검을 내리는 마지막 구간은 대기 자세와 겹쳐 재생한다.
        if (key == Idle && from.shortNameHash == Ranged && from.normalizedTime > .9f)
            ExchangeArms(from.normalizedTime * ShotSeconds);
        float recoil = 0;
        if (key == Idle && from.shortNameHash == Slash)
            recoil = 1 - Ramp(.10f, .79f, actor.GetAnimatorTransitionInfo(0).normalizedTime);
        Pose(key, state.normalizedTime, style, recoil);
        if (head && chest)
        {
            // 몸통은 맞는 즉시 움직이고 고개가 꺾이는 첫 박만 나누어 받는다.
            if (hasGaze && key == Hit && state.normalizedTime < .33f && Time.deltaTime > 0)
            {
                var carry = Mathf.Pow(.57f, 60 * Time.deltaTime) * (1 - Ramp(.1f, .33f, state.normalizedTime));
                head.rotation = Quaternion.Slerp(head.rotation, chest.rotation * gaze, carry);
            }
            gaze = Quaternion.Inverse(chest.rotation) * head.rotation;
            hasGaze = true;
        }
        if (!effects) return;
        effects.Reaction(key);
        effects.UpdateBarrier(key == ShieldUse, state.normalizedTime);
        var action = key == Slash ? SpellbladeEffects.Action.Blade :
            key == Ranged ? SpellbladeEffects.Action.Arrow :
            key == Magic ? SpellbladeEffects.Action.Spell :
            key == Buff ? SpellbladeEffects.Action.Charge : SpellbladeEffects.Action.None;
        float impact = key == Ranged ? RangedImpact : key == Magic ? MagicImpact : MeleeImpact;
        effects.Draw(action, state.normalizedTime, state.length, impact);
    }

    // 손잡이가 반동에 밀려 머리나 망토를 파고들지 않도록 어깨부터 가볍게 연다.
    void SwordArm(int state, float time)
    {
        Vector3 change;
        if (state == GuardHit || state == GuardBreak) change = new Vector3(.04f, 0, .086f) * Window(time, .026f,.115f,.242f,.408f);
        else if (state == Hit) change = new Vector3(.09f, 0, -.035f) * Window(time, .416f,.684f,.845f,.937f);
        else if (state == Magic)
        {
            change = new Vector3(.06f, 0, -.059f) * Window(time,0,.084f,.844f,.977f);
            change += new Vector3(.066f, 0, .063f) * Window(time,.218f,.429f,.529f,.738f);
        }
        else if (state == Slash) change = new Vector3(.102f, 0, -.026f) * Window(time,.66f,.726f,.753f,.818f);
        else return;
        if (change.sqrMagnitude < .0000001f) return;
        var arm = rightGrip.position - shoulder.position;
        var open = Quaternion.FromToRotation(arm, arm + transform.TransformVector(change));
        shoulder.rotation = open * shoulder.rotation;
    }

    public void Pose(int state, float time, float style) => Pose(state,time,style,0);

    void Pose(int state, float time, float style, float recoil)
    {
        bool shooting = state == Ranged;
        float sec = time * ShotSeconds;
        var mount = chest.rotation;
        if (hips)
        {
            var spine = (chest.position - hips.position).normalized;
            mount = Quaternion.FromToRotation(chest.up, Vector3.Slerp(chest.up, spine, .64f)) * mount;
        }
        if (shooting)
            SwapAndDraw(sec, mount);
        else
        {
            if (state == Buff) Imbue(time);
            else SwordArm(state, time);
            sword.SetPositionAndRotation(rightGrip.position, rightGrip.rotation);
            // 검을 든 채 베거나 주문을 쓸 때 아래쪽 활끝과 시위가 팔과 허리 뒤로 지나간다.
            float sweep = state == Slash ? Window(time,0f,.092f,.43f,.59f) : 0;
            float landing = state == Slash ? Window(time,.48f,.605f,.952f,1f) : recoil;
            float cast = state == Magic ? Window(time,.32f,.44f,.56f,.70f) : 0;
            float fall = state == Fall ? Window(time,0,.026f,.123f,.23f) : 0;
            var strap = mount * Quaternion.Euler(0,0,34f+37f*fall);
            var anchor = new Vector3(-.077f + .011f*fall, -.138f + .07f*fall,
                -.258f - .08f*fall - .047f*sweep - .016f*cast - .044f*landing);
            bow.SetPositionAndRotation(chest.position + mount * anchor * chest.lossyScale.y,
                strap * Quaternion.Euler(8f*sweep + 4f*cast + 21f*fall,-90f,0));
        }

        DrawString(shooting,sec,time);
    }

    void DrawString(bool shooting, float sec, float time)
    {
        var pull = shooting ? Window(sec, .777f, .927f, 1.24f, 1.279f) : 0;
        var hand = bow.InverseTransformPoint(nockHand.position);
        // 활시위 양쪽 길이의 합이 일정하게 유지되도록 활대 변형량을 구한다.
        var rest = new Vector3(0, -.0035f, -.2945f);
        var notch = new Vector3(.012f, .002f, .014f);
        var center = Vector3.Lerp(rest, hand + notch, pull);
        float low = 0f, high = 1f;
        if (pull > 0f)
        {
            for (int i = 0; i < 9; i++)
            {
                var k = (low + high) * .5f;
                float span = (Top(k) - center).magnitude + (Bottom(k) - center).magnitude;
                if (span > 1.19112f) low = k;
                else high = k;
            }
        }
        var drawn = low;
        limbs.SetBlendShapeWeight(0,drawn*100);
        var top = Top(drawn);
        var bottom = Bottom(drawn);
        if (shooting && sec > 1.279f)
        {
            float t = sec-1.279f;
            center.z += .028f*Mathf.Sin(t*165f)*Mathf.Exp(-t*33f);
        }
        cord.SetPosition(0,top);
        cord.SetPosition(1,center);
        cord.SetPosition(2,bottom);
        bool loose = shooting && time >= Release;
        if (!loose) fired = false;
        arrow.gameObject.SetActive(shooting && sec >= .80f && time < RangedImpact);
        if (!arrow.gameObject.activeSelf) return;
        if (!fired)
        {
            var p = bow.TransformPoint(center);
            var dir = bow.TransformPoint(.022f,.041f,.036f) - p;
            if (Target.HasValue)
                dir = Vector3.Slerp(dir, (Target.Value-p).normalized * dir.magnitude, Ramp(.971f,1.171f,sec));
            arrow.SetPositionAndRotation(p,Quaternion.LookRotation(dir, bow.up));
            if (loose)
            {
                // 날아간 화살은 이후 손목 회전과 무관하게 타격 이벤트에 맞춰 표적에 도착한다.
                releasePosition = p;
                var target = Target ?? p + arrow.forward * (4f * transform.lossyScale.y);
                var flight = target - p;
                releaseRotation = flight.sqrMagnitude > .0001f ? Quaternion.LookRotation(flight, bow.up) : arrow.rotation;
                float length = .779f * arrow.lossyScale.z;
                arrivalPosition = target - releaseRotation * Vector3.forward * Mathf.Min(length, flight.magnitude);
                fired = true;
            }
        }
        if (loose)
            arrow.SetPositionAndRotation(Vector3.Lerp(releasePosition, arrivalPosition,
                Mathf.InverseLerp(Release, RangedImpact, time)), releaseRotation);
    }
}
