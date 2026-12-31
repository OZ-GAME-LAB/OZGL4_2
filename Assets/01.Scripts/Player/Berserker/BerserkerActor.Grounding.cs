using UnityEngine;
using SolePoint = LuciaMovement.SolePoint;

public sealed partial class BerserkerActor
{
    [SerializeField] SolePoint[] leftBoot, rightBoot;
    [SerializeField] Quaternion leftRest, rightRest;

    static readonly int Ready = Animator.StringToHash("Idle");
    static readonly int Forward = Animator.StringToHash("Advance");
    static readonly int Back = Animator.StringToHash("Retreat");
    static readonly int Regular = Animator.StringToHash("Attack");
    static readonly int Sweep = Animator.StringToHash("AttackRanged");
    static readonly int Lift = Animator.StringToHash("AttackMagic");
    static readonly int Raise = Animator.StringToHash("GuardReady");
    static readonly int Parry = Animator.StringToHash("GuardHit");
    static readonly int Boost = Animator.StringToHash("Buff");
    static readonly int Fall = Animator.StringToHash("Die");

    static readonly int Recoil = Animator.StringToHash("Hit");
    static readonly int Shatter = Animator.StringToHash("GuardBreak");

    Vector3 origin;
    Transform pelvis, spine, neck;
    Terrain floor;
    Leg left, right;
    float seat, turnTime, turnSpan, angle;
    Quaternion turnFrom, turnTo;
    bool rightFirst;

    static float Ease(float a, float b, float t) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, t));

    void BindLegs()
    {
        if (leftBoot == null || rightBoot == null || leftBoot.Length == 0 || rightBoot.Length == 0) return;
        pelvis = actor.GetBoneTransform(HumanBodyBones.Hips);
        spine = actor.GetBoneTransform(HumanBodyBones.Spine);
        neck = actor.GetBoneTransform(HumanBodyBones.Neck);
        left = new Leg(actor, true, leftBoot, leftRest);
        right = new Leg(actor, false, rightBoot, rightRest);
    }

    void ResetSupport()
    {
        floor = Terrain.activeTerrain;
        seat = turnTime = 0;
        left?.Reset();
        right?.Reset();
    }

    internal float Floor(Vector3 at) => floor && floor.isActiveAndEnabled
        ? floor.SampleHeight(at) + floor.transform.position.y
        : (host ? host.transform.position.y : transform.position.y) - .02f;

    void Aim()
    {
        turnFrom = host.transform.rotation;
        Vector3 d = target ? Vector3.ProjectOnPlane(target.position - host.transform.position, Vector3.up) : Vector3.zero;
        turnTo = d.sqrMagnitude > .0001f ? Quaternion.LookRotation(d) : rest;
        angle = Mathf.DeltaAngle(turnFrom.eulerAngles.y, turnTo.eulerAngles.y);
        // 다른 적을 다시 누르면 허공에 있는 발부터 새 착지점으로 보낸다.
        float travel = left == null ? Mathf.Abs(angle) :
            Mathf.Max(left.Remaining(angle), right.Remaining(angle));
        if (travel < .3f && (left == null || left.lift + right.lift < .001f))
        {
            host.transform.rotation = turnTo;
            turnTime = 0;
            return;
        }
        turnSpan = Mathf.Clamp(.153f + .0048f * travel, .185f, .487f);
        turnTime = turnSpan;
        rightFirst = left != null && Mathf.Abs(left.lift - right.lift) > .01f ? right.lift > left.lift : angle > 0;
        left?.BeginTurn();
        right?.BeginTurn();
    }

    void Face(float dt)
    {
        if (turnTime > 0)
        {
            turnTime = Mathf.Max(0, turnTime - dt);
            float t = 1f - turnTime / turnSpan;
            float body = Ease(.025f, .958f, t);
            // 공격 중에는 돌진 코드가 정한 몸 방향에 발의 진행률만 맞춘다.
            if (!attacking) host.transform.rotation = Quaternion.Slerp(turnFrom, turnTo, body);
            else if (Mathf.Abs(angle) > .1f)
                body = Mathf.InverseLerp(0, angle, Mathf.DeltaAngle(turnFrom.eulerAngles.y, host.transform.eulerAngles.y));
            float first = t / .532f, second = (t - .468f) / .532f;
            left?.Pivot(angle, body, rightFirst ? second : first);
            right?.Pivot(angle, body, rightFirst ? first : second);
        }
        else
        {
            left?.Relax(dt);
            right?.Relax(dt);
        }
    }

    // 몸을 지지하는 구간만 지면으로 당긴다. 공중 동작은 밑창이 관통할 때만 올린다.
    static float Support(int id, float t)
    {
        if (id == Forward) return 1 - Ease(.19f, .33f, t);
        if (id == Regular) return Ease(.322f, .385f, t);
        if (id == HeavyState) return 1 - Ease(.08f, .14f, t) + Ease(.419f, .453f, t);
        if (id == Lift) return 1 - Ease(.287f, .343f, t) + Ease(.637f, .695f, t);
        if (id == Back) return 1 - Ease(.199f, .31f, t) + Ease(.55f, .644f, t);
        if (id == Sweep) return 1 - Ease(.32f, .39f, t) + Ease(.423f, .507f, t);
        if (id == Fall) return 1 - Ease(.15f, .248f, t);
        return 1;
    }

    static float Stance(int id, float t)
    {
        if (id == Ready || id == Raise || id == Parry || id == Boost) return 1;
        if (id == Draw) return Ease(.55f, .885f, t);
        if (id == Stow) return 1 - Ease(.018f, .337f, t);
        if (id == Forward) return 1 - Ease(0, .16f, t);
        if (id == Back) return Ease(.71f, .905f, t);
        if (id == Lift) return 1 - Ease(.005f, .175f, t) + Ease(.77f, .923f, t);
        if (id == Sweep) return 1 - Ease(0, .17f, t) + Ease(.8f, .942f, t);
        if (id == Rest || id == Fall || id == Regular || id == HeavyState) return 0;
        return 1 - Ease(.018f, .225f, t) + Ease(.62f, .925f, t);
    }

    // 무기를 거둘 때 이전의 낮은 대기를 거치지 않고 일어나는 흐름을 구르기까지 잇는다.
    float Recover(int id, float t)
    {
        float w = id == Regular ? Ease(.732f, .80f, t) :
            id == HeavyState ? Ease(.81f, .858f, t) : id == Back ? 1f - Ease(.073f, .154f, t) : 0;
        if (w <= 0 || !neck) return 0;
        var torso = neck.position - pelvis.position;
        float lean = Vector3.Angle(torso, Vector3.up);
        if (lean > 30f)
        {
            var axis = Vector3.Cross(torso, Vector3.up);
            float rise = Mathf.Min(16f, (lean - 30f) * .92f);
            pelvis.rotation = Quaternion.AngleAxis(w * rise, axis) * pelvis.rotation;
        }
        float current = pelvis.position.y - Floor(pelvis.position);
        return Mathf.Clamp(.804f * Size - current - seat, 0, .078f * Size) * w;
    }

    // 원본 동작 양끝에도 숙인 대기가 들어 있다. 힘을 쓰는 구간에서는 보정을 풀고
    // 검을 거두거나 일어나는 동안 다시 펴서 대기 전환 때 두 번 숙이지 않게 한다.
    static float UprightWeight(int id, float t)
    {
        if (id == Ready) return 1;
        if (id == Draw) return Ease(.243f, .831f, t);
        if (id == Stow) return 1 - Ease(.019f, .32f, t);
        if (id == Forward) return 1 - Ease(0, .235f, t);
        if (id == Back) return Ease(.67f, .935f, t);
        if (id == Sweep) return 1 - Ease(.065f, .184f, t) + Ease(.759f, .898f, t);
        if (id == Lift) return Ease(.71f, .965f, t);
        if (id == Boost) return 1 - Ease(.036f, .258f, t) + Ease(.658f, .952f, t);
        if (id == Raise) return 1 - Ease(.018f, .328f, t) + Ease(.60f, .915f, t);
        if (id == Parry) return 1 - Ease(0, .143f, t) + Ease(.54f, .941f, t);
        if (id == Recoil || id == Shatter)
            return 1 - Ease(0, .09f, t) + Ease(.598f, .938f, t);
        return 0;
    }

    // 콤보 복귀 시 평소 대기 자세와 같은 발 위치, 골반 높이, 상체 각도와 검의 무게를 쓴다.
    internal void PrepareComboRest()
    {
        if (left == null || !actor.isInitialized || actor.IsInTransition(0) ||
            actor.GetCurrentAnimatorStateInfo(0).shortNameHash != Ready) return;
        GroundPose(false);
        CarryBlade();
    }

    void GroundPose(bool turn = true)
    {
        float dt = Time.deltaTime;
        if (turn) Face(dt);
        if (left == null || !actor.isInitialized) return;
        if (!floor || !floor.isActiveAndEnabled) floor = Terrain.activeTerrain;
        var from = actor.GetCurrentAnimatorStateInfo(0);
        bool blending = actor.IsInTransition(0);
        var st = blending ? actor.GetNextAnimatorStateInfo(0) : from;
        int id = st.shortNameHash;
        float t = st.normalizedTime;
        float support = Support(id, t), pin = Stance(id, t);
        float upright = UprightWeight(id, t);
        if (blending)
        {
            float w = Ease(0, 1, actor.GetAnimatorTransitionInfo(0).normalizedTime);
            support = Mathf.Lerp(Support(from.shortNameHash, from.normalizedTime), support, w);
            pin = Mathf.Lerp(Stance(from.shortNameHash, from.normalizedTime), pin, w);
            upright = Mathf.Lerp(UprightWeight(from.shortNameHash, from.normalizedTime), upright, w);
        }

        // 지지하는 쪽으로 골반을 싣고 앞발과 뒷발의 간격만큼 앞뒤로도 이동한다.
        float shift = (left.lift - right.lift) * pin * Size;
        var balance = transform.rotation * new Vector3(.43f * shift, 0, -.25f * shift);
        left.Measure(this, pin, support, id, t);
        right.Measure(this, pin, support, id, t);
        float low = Mathf.Min(left.gap, right.gap);
        float wanted = Mathf.Clamp(-low, -.066f, .09f) * (low > 0 ? support : .8f);
        wanted -= (left.lift + right.lift) * (.22f * Size);
        // 타격 정지 중에는 딛고 있는 다리와 골반도 같은 자세를 유지한다.
        if (actor.speed > .0001f || (id != Regular && id != HeavyState))
            seat = Mathf.MoveTowards(seat, wanted, dt * 1.01f);
        left.Place(seat);
        right.Place(seat);
        // 디딘 양발이 닿는 높이까지만 골반을 올린다.
        float recovery = Recover(id, t);
        float limit = Mathf.Min(left.Reach(balance), right.Reach(balance));
        var press = balance + Vector3.up * Mathf.Min(seat + recovery, limit);
        pelvis.position += press;
        left.Solve();
        right.Solve();

        // 발과 골반을 유지한 채 상체만 편다. 이미 젖힌 자세는 더 뒤로 당기지 않는다.
        if (upright > 0 && spine && neck)
        {
            if (id != Ready || blending)
            {
                var torso = neck.position - pelvis.position;
                float forward = Vector3.Dot(torso, transform.forward);
                // 이 리그의 대기 보정은 골반에서 목까지 약 14도를 세운다.
                float available = torso.y > 0 ? Mathf.Clamp01(forward / (.25f * torso.y)) : 0f;
                upright = Mathf.Min(upright, available);
            }
            var axis = transform.right;
            spine.rotation = Quaternion.AngleAxis(-16.4f * upright, axis) * spine.rotation;
            chest.rotation = Quaternion.AngleAxis(-1.1f * upright, axis) * chest.rotation;
            neck.rotation = Quaternion.AngleAxis(1.5f * upright, axis) * neck.rotation;
            headBone.rotation = Quaternion.AngleAxis(-upright, axis) * headBone.rotation;
            otherShoulder.rotation = Quaternion.AngleAxis(7.5f * upright, axis) * otherShoulder.rotation;
        }
    }

    // 팔꿈치와 무릎은 원래 움직임의 굽힘 방향을 따른다. 말단의 회전은 따로 보존한다.
    static void BendLimb(Transform root, Transform joint, Transform end, Vector3 target, Vector3 bend,
        float upper, float lower, float reach, Quaternion rotation)
    {
        var axis = (target - root.position).normalized;
        var pole = Vector3.ProjectOnPlane(bend, axis);
        if (pole.sqrMagnitude < 1e-8f || upper < .001f || lower < .001f) return;
        float span = Mathf.Clamp(Vector3.Distance(root.position, target), Mathf.Abs(upper - lower) + .0001f, reach);
        float along = (upper * upper - lower * lower + span * span) / (2 * span);
        var mid = axis * along + pole.normalized * Mathf.Sqrt(Mathf.Max(0, upper * upper - along * along));
        root.rotation = Quaternion.FromToRotation(joint.position - root.position, mid) * root.rotation;
        joint.rotation = Quaternion.FromToRotation(end.position - joint.position, axis * span - mid) * joint.rotation;
        end.rotation = rotation;
    }

    sealed class Leg
    {
        readonly Transform thigh, knee, boot;
        readonly SolePoint[] sole;
        readonly Quaternion restRotation;
        readonly Vector3 mark;
        readonly bool leading;
        Vector3 target, bend, push, guide;
        Quaternion rotation;
        float upper, lower, pin, weight, yaw, startYaw, startLift;
        float lockWeight, stepHeight;
        public float gap, lift;

        public Leg(Animator rig, bool left, SolePoint[] points, Quaternion neutral)
        {
            thigh = rig.GetBoneTransform(left ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg);
            knee = rig.GetBoneTransform(left ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg);
            boot = rig.GetBoneTransform(left ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot);
            sole = points;
            restRotation = neutral;
            leading = left;
            mark = left ? new Vector3(-.286f, 0, .213f) : new Vector3(.221f, 0, -.213f);
        }

        public void Reset() { push = boot.position; lift = yaw = startLift = startYaw = 0; }

        public float Remaining(float angle) => Mathf.Abs(Mathf.DeltaAngle(yaw, angle));
        public void BeginTurn() { startYaw = yaw; startLift = lift; }

        public void Pivot(float angle, float body, float phase)
        {
            // 밑창이 먼저 들린 뒤에만 발목과 발끝을 함께 돌리고 착지 전에는 멈춘다.
            float move = Ease(.145f, .855f, phase);
            yaw = Mathf.DeltaAngle(angle * body, Mathf.LerpAngle(startYaw, angle, move));
            float wave = Mathf.Sin(Mathf.Clamp01(phase) * Mathf.PI);
            float travel = Mathf.Abs(Mathf.DeltaAngle(startYaw, angle));
            float peak = (.034f + .029f * Ease(9, 43, travel)) * Ease(.3f, 12, travel);
            lift = Mathf.Lerp(startLift * (1 - move), peak, wave * wave);
        }

        public void Relax(float dt)
        {
            yaw = Mathf.MoveTowards(yaw, 0, dt * 305f);
            lift = Mathf.MoveTowards(lift, 0, dt * .9f);
        }

        // 착지점은 발목 기준 미터 단위다. 뛰는 동안은 원본 자세를 살리고 각 발이
        // 디딘 시점부터 떼는 순간까지만 고정한다. 무릎의 회전면은 계속 원본에서 얻는다.
        public void Push() => push = boot.position;

        static float Arc(float a, float b, float t)
        {
            float f = Ease(a, b, t);
            return 4f * f * (1f - f);
        }

        void Footwork(BerserkerActor actor, int id, float t, Quaternion facing)
        {
            var center = actor.transform.position;
            Vector3 To(float x, float z) => center + facing * new Vector3(x, 0, z) * Size;
            var home = center + facing * mark * Size;
            var brace = leading ? To(-.37f, .438f) : To(.255f, -.246f);
            guide = home;
            lockWeight = pin;
            stepHeight = lift;
            if (id == Ready || id == Raise || id == Parry || id == Boost)
            {
                lockWeight = 1f;
                return;
            }
            if (id == Recoil || id == Shatter)
            {
                pin = lockWeight = 1;
                // 휘청일 때 앞발로 지탱하고 뒷발을 반보 뺐다가 다시 짚는다.
                if (leading) return;
                float v = Ease(.138f, .369f, t) - Ease(.565f, .778f, t);
                guide += facing * (Vector3.back * (id == Recoil ? .114f : .157f) * (v * Size));
                stepHeight += (Arc(.138f, .369f, t) + Arc(.565f, .778f, t)) * .062f;
            }
            else if (id == Forward)
            {
                float off = leading ? Ease(.196f, .364f, t) : Ease(.026f, .25f, t);
                float gather = Ease(.319f, .598f, t);
                guide = Vector3.Lerp(push, leading ? To(-.202f, -.61f + .44f * gather) :
                    To(.13f, -.36f + .204f * gather), off);
                lockWeight = 1f - .48f * off;
                stepHeight += leading ? .115f * Ease(.174f, .35f, t)
                    : .092f * (Ease(.02f, .216f, t) - Ease(.29f, .42f, t));
            }
            else if (id == Regular || id == HeavyState)
            {
                bool strong = id == HeavyState;
                if (t < .213f)
                {
                    if (strong)
                    {
                        guide = leading ? To(-.28f, .026f) : To(.237f, .031f);
                        lockWeight = Ease(.002f, .045f, t) * (1 - Ease(.085f, .158f, t));
                        stepHeight += .128f * (1f - Ease(0, .049f, t));
                    }
                    else
                    {
                        lockWeight = 0;
                        stepHeight += .093f * (1f - Ease(0, .105f, t));
                    }
                    return;
                }
                var land = strong ? (leading ? To(-.393f, .238f) : To(.299f, -.245f)) :
                    (leading ? To(-.27f, .682f) : To(-.066f, -.26f));
                lockWeight = strong ? Ease(.388f, .454f, t) : Ease(.289f, .365f, t);
                float start = strong ? .636f : leading ? .643f : .475f;
                float end = strong ? .81f : leading ? .802f : .638f;
                guide = Vector3.Lerp(land, brace, Ease(start, end, t));
                if (!strong || leading) stepHeight += .089f * Arc(start, end, t);
                if (strong && leading) stepHeight += .039f * Arc(.366f, .444f, t);
            }
            else if (id == Back)
            {
                if (t < .401f)
                {
                    if (leading)
                    {
                        guide = push;
                        lockWeight = 1f - Ease(.124f, .236f, t);
                        stepHeight += .112f * Ease(.121f, .225f, t) * (1 - Ease(.238f, .34f, t));
                    }
                    else
                    {
                        var plant = push + facing * new Vector3(-.207f, 0, .378f) * Size;
                        guide = Vector3.Lerp(push, plant, Ease(.022f, .193f, t));
                        lockWeight = 1 - Ease(.231f, .312f, t);
                        stepHeight += .096f * Arc(.022f, .193f, t) + .098f * Arc(.244f, .357f, t);
                    }
                }
                else
                {
                    // 발을 내려놓을 때 캐릭터 원점은 아직 복귀 중이다.
                    var settled = actor.origin + facing * mark * Size;
                    var land = actor.origin + facing * new Vector3(-.196f, 0, -.052f) * Size;
                    lockWeight = Ease(.503f, .61f, t);
                    guide = leading ? Vector3.Lerp(land, settled, Ease(.647f, .825f, t)) : settled;
                    if (leading) stepHeight += .094f * Arc(.647f, .825f, t);
                }
            }
            else if (id == Lift)
            {
                lockWeight = 1f - Ease(.331f, .428f, t) + Ease(.536f, .62f, t);
                if (leading && t < .43f)
                {
                    guide = Vector3.Lerp(home, To(-.316f, -.103f), Ease(.124f, .29f, t));
                    stepHeight += .068f * Arc(.124f, .29f, t);
                }
                else if (!leading && t > .48f)
                {
                    guide = Vector3.Lerp(To(.241f, -.406f), home, Ease(.732f, .888f, t));
                    stepHeight += .085f * Arc(.732f, .888f, t);
                }
            }
            else if (id == Sweep)
            {
                // 회전 베기는 발을 교대로 디딘다. 축이 되는 발은 제자리에서 발끝만 돈다.
                if (leading)
                {
                    if (t < .45f)
                    {
                        var pivot = To(.135f, .013f);
                        guide = Vector3.Lerp(home, pivot, Ease(.056f, .185f, t));
                        guide = Vector3.Lerp(guide, To(.302f, -.213f), Ease(.296f, .381f, t));
                        lockWeight = 1 - Ease(.348f, .419f, t);
                        stepHeight += .09f * Arc(.056f, .185f, t) + .076f * Arc(.296f, .381f, t);
                    }
                    else
                    {
                        lockWeight = Ease(.450f, .537f, t);
                        guide = Vector3.Lerp(To(.028f, .484f), home, Ease(.694f, .855f, t));
                        stepHeight += .111f * Arc(.694f, .855f, t);
                    }
                }
                else
                {
                    var pivot = To(-.383f, .202f);
                    var land = To(-.266f, -.28f);
                    guide = Vector3.Lerp(home, pivot, Ease(.174f, .317f, t))
                        - facing * Vector3.forward * (.339f * Size * Arc(.174f, .317f, t));
                    guide = Vector3.Lerp(guide, land, Ease(.351f, .477f, t));
                    guide = Vector3.Lerp(guide, home, Ease(.596f, .736f, t));
                    lockWeight = 1f;
                    stepHeight += .127f * Arc(.174f, .317f, t) + .126f * Arc(.351f, .477f, t)
                        + .086f * Arc(.596f, .736f, t);
                }
            }
        }

        public void Measure(BerserkerActor actor, float stance, float support, int id, float t)
        {
            var tr = actor.transform;
            var step = Quaternion.AngleAxis(yaw, Vector3.up) * tr.rotation;
            pin = stance;
            var joint = boot.position;
            Footwork(actor, id, t, step);
            stepHeight *= Size;
            if (lift > 0f && pin > 0f)
            {
                // 들어 올린 발만 바깥쪽으로 작게 호를 그린다.
                float arc = lift * Ease(.004f, .024f, lift) * pin * Size;
                guide += step * (leading ? new Vector3(-.48f, 0, .21f) : new Vector3(.45f, 0, -.23f)) * arc;
            }
            var offset = Vector3.ProjectOnPlane(guide - joint, Vector3.up);
            target = joint + offset * lockWeight;
            rotation = Quaternion.Slerp(boot.rotation, step * restRotation, pin);
            Quaternion turn = rotation * Quaternion.Inverse(boot.rotation);
            var low = new Vector3(0, float.PositiveInfinity, 0);
            for (int i = 0; i < sole.Length; ++i)
            {
                var p = target + turn * (sole[i].World() - joint);
                if (p.y < low.y) low = p;
            }
            gap = low.y - actor.Floor(low) - .002f;
            // 착지점을 먼저 맞추되 공중에 뜬 발을 아래로 잡아당기지 않는다.
            weight = Mathf.Max(pin, support * (1f - Ease(.022f, .092f, gap)));
            if (id == Regular) weight = Mathf.Max(weight, Ease(.382f, .447f, t));
            if (id == HeavyState) weight = Mathf.Max(weight, leading ? Ease(.404f, .449f, t) : Ease(.461f, .503f, t));
            upper = Vector3.Distance(thigh.position, knee.position);
            lower = Vector3.Distance(knee.position, boot.position);
            var limb = boot.position - thigh.position;
            var plane = Vector3.ProjectOnPlane(knee.position - thigh.position, limb);
            var ahead = tr.forward + tr.right * (leading ? -.34f : .59f);
            float bent = Ease(.009f, .075f, plane.magnitude);
            bend = Vector3.Lerp(ahead.normalized, plane.normalized, bent);
            if (pin > 0 && Mathf.Abs(yaw) > .001f)
                bend = Quaternion.AngleAxis(.7f * pin * yaw, Vector3.up) * bend;
        }

        public void Place(float seat)
        {
            target.y += Mathf.Max(-gap, Mathf.Lerp(seat, -gap, weight)) + stepHeight;
        }

        public float Reach(Vector3 move)
        {
            if (weight < .05f) return float.PositiveInfinity;
            Vector3 v = thigh.position + move - target;
            float reach = upper + lower - Mathf.Lerp(.0035f, .009f, pin);
            float headroom = Mathf.Sqrt(Mathf.Max(0, reach * reach - v.x*v.x - v.z*v.z)) - v.y;
            return Mathf.Lerp(.10f, Mathf.Max(-.091f, headroom), Ease(.05f, .86f, weight));
        }

        public void Solve()
        {
            if ((target - boot.position).sqrMagnitude < .00000005f) { boot.rotation = rotation; return; }
            float reach = upper + lower - Mathf.Lerp(.009f, .0002f, weight);
            BendLimb(thigh, knee, boot, target, bend, upper, lower, reach, rotation);
        }
    }
}
