using UnityEngine;

// 모험가의 방패와 피격 동작. 대기 자세 위에서 관절만 움직이고, 실제 피해와 명중은 기존 전투 이벤트를 따른다.
[DefaultExecutionOrder(-35)]
internal sealed class AdventurerGuard : MonoBehaviour
{
    enum Action { Equip, Ready, Block, Break, Hurt }
    Action action;
    readonly AdventurerMotion.Limb front = new(), rear = new(), arm = new(), sword = new();
    Animator rig;
    Transform root, hips, chest, head;
    PlayerWeaponVisual gear;
    PlayerAttackMotion attack;
    MeshRenderer face;
    Quaternion grip;
    Vector3 edge, threat;
    internal bool TurningToAttack => action == Action.Ready && threat.sqrMagnitude > .0001f;
    float began, hold, bearing, power, lift, initialLift, stride, initialStride;
    bool heavy;

    internal bool HasGuard => enabled && (action == Action.Block || action == Action.Break);
    internal Vector3 Surface => face ? face.transform.TransformPoint(face.localBounds.center) +
        face.transform.up * .038f : arm.end.position;

    internal void Bind(Animator avatar, PlayerWeaponVisual equipment)
    {
        enabled = false;
        rig = avatar;
        root = rig.transform;
        gear = equipment;
        attack = GetComponent<PlayerAttackMotion>();
        hips = rig.GetBoneTransform(HumanBodyBones.Hips);
        chest = rig.GetBoneTransform(HumanBodyBones.Chest);
        head = rig.GetBoneTransform(HumanBodyBones.Head);
        face = gear.Shield.GetComponentInChildren<MeshRenderer>(true);
    }

    bool Begin(Action next)
    {
        if (!rig || !rig.isActiveAndEnabled || !gear || !gear.HasLoadout || (attack && attack.IsAttacking))
            return false;
        if (!enabled)
        {
            front.Bind(rig, HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot);
            rear.Bind(rig, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot);
            arm.Bind(rig, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand);
            sword.Bind(rig, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand);
            grip = face ? Quaternion.Inverse(arm.end.rotation) * face.transform.rotation : Quaternion.identity;
            var blade = gear.EquippedBlade;
            edge = blade ? sword.end.InverseTransformDirection(blade.bounds.center - sword.end.position) : Vector3.zero;
            stride = lift = bearing = 0;
        }
        initialLift = lift;
        initialStride = stride;
        action = next;
        began = Time.time;
        hold = 0;
        power = 1;
        heavy = false;
        enabled = true;
        return true;
    }

    internal void Raise(Transform enemy, bool equip)
    {
        if (equip && enabled && action != Action.Equip) return;
        if (!Begin(equip ? Action.Equip : Action.Ready)) return;
        threat = enemy ? enemy.position - root.position : Vector3.zero;
        bearing = enemy ? Bearing(threat) : 0;
    }

    float Bearing(Vector3 direction) => Mathf.Clamp(Vector3.SignedAngle(root.forward,
        Vector3.ProjectOnPlane(direction, root.up), root.up), -40, 40);

    internal void Receive(int block, int damage)
    {
        if (!Begin(block <= 0 ? Action.Hurt : damage > 0 ? Action.Break : Action.Block)) return;
        power = block == 0 ? Mathf.Lerp(.88f, 1.12f, Mathf.InverseLerp(2, 10, damage)) :
            damage > 0 ? Mathf.Lerp(.85f, 1.08f, damage / (float)(block + damage)) : 1;
    }

    internal void Accent(Vector3 direction, bool strong, float pause)
    {
        if (action == Action.Hurt) bearing = Bearing(direction);
        hold = pause;
        heavy = strong;
        if (heavy) power *= 1.13f;
    }

    static float Ease(float from, float to, float t) =>
        Mathf.SmoothStep(0, 1, Mathf.InverseLerp(from, to, t));

    static float Beat(float from, float peak, float leave, float end, float t) =>
        Ease(from, peak, t) * (1 - Ease(leave, end, t));

    void LateUpdate()
    {
        if (!rig || !rig.isActiveAndEnabled || !gear || !gear.HasLoadout || (attack && attack.IsAttacking))
        {
            enabled = false;
            return;
        }
        bool equip = action == Action.Equip, ready = action == Action.Ready;
        bool brace = action == Action.Block, broken = action == Action.Break;
        bool hurt = action == Action.Hurt;
        float t = PlayerHitStop.PoseTime(Time.time - began, hold, 1f / 30);
        if (heavy) t *= .94f;
        float end = equip ? .64f : ready ? 4f : brace ? .49f : broken ? .626f : .59f;
        if (t >= end) { enabled = false; return; }

        // 방패를 끌어당기고 내민 뒤 팔꿈치로 충격을 흡수한다. 막기가 풀리면 왼손이 바깥으로 밀린다.
        float settle = 1 - Ease(equip ? .316f : ready ? 3.74f : brace ? .208f : .342f, end, t);
        float set = equip || ready ? Ease(.025f, equip ? .16f : .218f, t) : Ease(0, .062f, t);
        lift = hurt ? 0 : Mathf.Lerp(initialLift, 1, set) * settle;
        float prep = (equip || ready) ? Beat(0,.062f,.068f,.16f,t) * (1 - initialLift) : 0;
        float press = equip ? Beat(.078f,.16f,.17f,.278f,t) : ready ? Beat(.12f,.222f,.239f,.415f,t) : 0;
        float shock = equip || ready ? 0 : power * Beat(-.012f,.056f,.075f,brace ? .175f : .262f,t);
        float returnForce = brace ? Beat(.072f,.188f,.207f,.335f,t) : 0;
        float stagger = hurt || broken ? power * Beat(.018f,.136f,.186f,.50f,t) : 0;
        float gather = hurt || broken ? Beat(.134f,.29f,.327f,.525f,t) : 0;
        float open = broken ? power * Beat(.026f,.144f,.223f,.466f,t) : 0;
        float impact = hurt ? shock : 0;
        float plant = Mathf.Max(lift, Mathf.Max(prep, Mathf.Max(shock, stagger)));

        // 무게를 뒷발에 싣고, 크게 밀렸을 때만 뒤로 반 걸음 물러난다.
        float step = hurt || broken ? power * Beat(.048f,.165f,.283f,.527f,t) : 0;
        float foot = step > 0 ? Beat(.037f,.106f,.113f,.18f,t) + Beat(.302f,.405f,.424f,.531f,t) : 0;
        float load = .063f * lift + .039f * press - (brace ? .119f : .063f) * shock -
            .146f * stagger - .043f * prep + .039f * returnForce;
        Vector3 offset = new(.018f * lift + .058f * stagger, -.026f * lift - .04f * prep -
            .055f * shock + .014f * stagger - .079f * gather, load);
        // 발을 옮긴 각도만큼 상체에 남은 회전을 덜어 낸다.
        if (TurningToAttack) bearing = Bearing(threat);
        float turn = bearing * (lift * .71f + (hurt ? stagger * .41f : 0));
        hips.position += root.TransformVector(offset);
        hips.rotation = root.rotation * Quaternion.Euler(0, turn * .41f - 9 * lift + 14 * stagger, 0)
            * Quaternion.Inverse(root.rotation) * hips.rotation;
        // 방패를 세울 때 앞발을 먼저 딛는다. 방어가 풀리면 뒷발이 닿고 나서 앞발을 거둔다.
        float close = broken ? Ease(.178f, .329f, t) :
            Ease(equip ? .36f : ready ? 3.75f : .257f, end - .023f, t);
        stride = hurt ? 0 : (equip || ready ? Mathf.Lerp(initialStride, 1, Ease(.004f, equip ? .157f : .201f, t))
            : initialStride) * (1 - close);
        var lead = front.stand + new Vector3(.193f * stride, .052f * 4 * stride * (1 - stride), .079f * stride);
        Vector3 trailing = rear.stand + new Vector3(.044f * step, .061f * foot, -.176f * step);
        float lockFeet = Mathf.Clamp01(Mathf.Max(Mathf.Max(plant, stride), Mathf.Max(step, foot)) * 1.5f);
        float pelvis = root.InverseTransformPoint(hips.position).y;
        float ceiling = Mathf.Min(front.Height(root, lead, pelvis, Vector3.zero),
            rear.Height(root, trailing, pelvis, Vector3.zero));
        hips.position += root.up * (Mathf.Min(0, ceiling - pelvis) * root.lossyScale.y * lockFeet);
        front.Plant(root, lead, lockFeet, -.44f + .38f * stride);
        rear.Plant(root, trailing, lockFeet, .65f);

        // 골반보다 상체가 먼저 꺾이고, 고개는 한 박자 늦게 돌아온다.
        float twist = 11 * lift + turn * .59f + 20 * open - 37 * impact - 21 * stagger;
        float lean = 7 * lift + 4 * press - (brace ? 11 : 18) * shock - 6 * stagger + 16 * gather;
        chest.rotation = root.rotation * Quaternion.Euler(lean, twist, -5 * lift - 9 * stagger + 4 * returnForce)
            * Quaternion.Inverse(root.rotation) * chest.rotation;
        head.rotation = Quaternion.AngleAxis(5 * lift - 9 * shock + 8 * gather, root.right) *
            Quaternion.AngleAxis(-twist * .36f, root.up) * head.rotation;

        Vector3 palm = new(.046f + bearing * .004f - .417f * open - .376f * impact,
            .925f + .057f * press - .041f * shock - .225f * open - .16f * stagger,
            .539f + .088f * press + .054f * returnForce - .183f * shock - .178f * open - .25f * stagger);
        float weight = Mathf.Clamp01(Mathf.Max(lift, Mathf.Max(shock, stagger)));
        var hand = arm.end.rotation;
        arm.Place(Vector3.Lerp(arm.end.position, root.TransformPoint(palm), weight),
            -root.right * .81f - root.up - root.forward * .3f, weight * .87f);
        var shield = root.rotation * Quaternion.Euler(-7 - 12 * shock + 33 * open,
            bearing - 6 - 67 * open - 27 * impact, -7 * lift + 12 * open) * Vector3.forward;
        var align = Quaternion.FromToRotation(hand * grip * Vector3.up, shield);
        arm.end.rotation = Quaternion.Slerp(Quaternion.identity, align, weight) * hand;

        // 검은 방패를 비켜 들고 관성에 따라 조금 늦게 따라온다.
        float lag = hurt || broken ? power * Beat(.043f,.172f,.239f,.504f,t) : 0;
        var swordHand = sword.end.rotation;
        var rest = new Vector3(.314f + .14f * lag, .836f - .099f * lag + .039f * press, -.187f - .125f * lag);
        float carry = Mathf.Clamp01(lift * .84f + lag);
        sword.Place(Vector3.Lerp(sword.end.position, root.TransformPoint(rest), carry),
            root.right - root.up - root.forward, carry * .63f);
        var line = root.rotation * Quaternion.Euler(25 * lift - 8 * press + 11 * lag,
            36 + turn * .32f + 38 * lag - 10 * returnForce, 0) * Vector3.forward;
        if (edge.sqrMagnitude > .001f)
            sword.end.rotation = Quaternion.Slerp(Quaternion.identity,
                Quaternion.FromToRotation(swordHand * edge, line), carry) * swordHand;
    }
}
