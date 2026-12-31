using UnityEngine;
using UnityEngine.Animations;

// 기본 모험가의 공격 클립 위에 보폭과 팔 동작을 맞춘다. 피해는 원래 클립의 이벤트에서만 처리한다.
[DefaultExecutionOrder(-45)]
internal sealed class AdventurerMotion : MonoBehaviour
{
    // 기본 모험가의 검 1타만 교체한다. 꺼 두면 기존 클립과 보정을 그대로 사용한다.
    static readonly bool UseSword2 = true;
    AnimatorOverrideController sword2;
    bool diving;
    internal const float Reach = 1.565f;
    internal const float BladeHit = 14f / 45;
    internal const float BowRelease = .198f, BowHit = .2768532f;
    internal const float SpellRelease = .509f, SpellHit = .58997154f;

    static readonly int Slash = Animator.StringToHash("Attack");
    static readonly int Shot = Animator.StringToHash("AttackRanged");
    static readonly int Cast = Animator.StringToHash("AttackMagic");
    static readonly int Idle = Animator.StringToHash("Idle");
    static readonly int Style = Animator.StringToHash("WeaponStyle");

    // 키의 가로축은 클립 진행률, 세로축은 해당 구간의 재생 배율이다.
    static readonly AnimationCurve Cut = new(
        new(0, .78f), new(.062f, .98f), new(.145f, 1.45f), new(.207f, 1.15f),
        new(.246f, .595f), new(.269f, .364f), new(.282f, .35f), new(.294f, .405f),
        new(.305f, .36f), new(BladeHit, .275f), new(.319f, .30f), new(.337f, .62f),
        new(.39f, 1.06f), new(.475f, 1.30f), new(.54f, 1.15f), new(.637f, 1.53f),
        new(.748f, 1.22f), new(.807f, .93f), new(.89f, 1.1f), new(1, 1));
    static readonly AnimationCurve Draw = new(
        new(0, .43f), new(.068f, .29f), new(.138f, .32f), new(.18f, .205f),
        new(.199f, .265f), new(.236f, .52f), new(.28f, .50f), new(.36f, .81f),
        new(.51f, 1.22f), new(.645f, .88f), new(.9f, .92f));
    static readonly AnimationCurve Chant = new(
        new(0, 1.26f), new(.152f, 1.68f), new(.269f, 1.51f), new(.39f, 1.01f),
        new(.444f, .72f), new(.50f, 1.51f), new(.528f, 1.22f), new(.583f, .75f),
        new(.639f, .99f), new(.742f, 1.92f), new(.89f, 1.5f));
    static readonly AnimationCurve Step = new(
        new(.013f, 0), new(.067f, .108f, 3.8f, 3.8f), new(.142f, .496f, 5.84f, 5.84f),
        new(.211f, .855f, 4.0f, 4.0f), new(.255f, .981f, 1.18f, 1.18f),
        new(.291f, 1), new(.515f, 1), new(.582f, .928f, -2.6f, -2.6f),
        new(.662f, .502f, -6.57f, -6.57f), new(.754f, .071f, -2.48f, -2.48f),
        new(.824f, 0));
    readonly Limb left = new(), right = new(), swordArm = new(), shieldArm = new();
    Animator rig;
    Transform root, hips, chest;
    PlayerWeaponVisual gear;
    Transform bladeMount, shieldMount;
    Vector3 home, destination, mark, localTip;
    Quaternion startTurn, aim;
    Quaternion edgeRoll;
    Vector3 edgeAxis;
    Vector3 shieldPos, bowLocal, bowScale;
    Quaternion shieldRot, bowRotation;
    float normalSpeed, duration, hit;
    int action;
    bool started, recovering, keepHeading, changingFoot;
    float transition, turnRate, turnElapsed;
    Vector2 raised, ground, footYaw;
    AnimationCurve pace;
    internal bool Performing => enabled && rig && (!started || rig.IsInTransition(0) ||
        rig.GetCurrentAnimatorStateInfo(0).shortNameHash == action);
    internal Vector3 Tip => gear.Sword.TransformPoint(localTip);

    static float Ease(float lo, float hi, float t) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(lo, hi, t));
    static float Window(float t, float a, float b, float c, float d) => Ease(a,b,t) * (1 - Ease(c,d,t));
    static float Arc(float a, float b, float t)
    {
        float u = Mathf.InverseLerp(a, b, t);
        return 4 * u * (1 - u);
    }

    PlayerAnimation host;
    internal void Begin(Animator avatar, PlayerWeaponVisual equipment, AttackStyle style, Vector3 position, Quaternion turn, Vector3 point, Turn track)
    {
        keepHeading = track != null;
        changingFoot = keepHeading && track.Stepping;
        raised = changingFoot ? track.Lift : Vector2.zero;
        if (TryGetComponent<AdventurerGuard>(out var guard)) guard.enabled = false;
        rig = avatar;
        if (!host) host = GetComponent<PlayerAnimation>();
        root = avatar.transform;
        gear = equipment;
        home = root.position;
        startTurn = root.rotation;
        turnElapsed = 0;
        turnRate = changingFoot ? track.Carry(turn) : 0;
        edgeAxis = Vector3.zero;
        destination = position;
        aim = turn;
        mark = point;
        normalSpeed = rig.speed;
        started = recovering = false;
        action = style == AttackStyle.Melee ? Slash : style == AttackStyle.Ranged ? Shot : Cast;
        pace = action == Slash ? Cut : action == Shot ? Draw : Chant;
        hit = action == Slash ? BladeHit : action == Shot ? BowHit : SpellHit;
        duration = action == Slash ? 1.2f : action == Shot ? .70f : 1.5f;
        hips = rig.GetBoneTransform(HumanBodyBones.Hips);
        chest = rig.GetBoneTransform(HumanBodyBones.Chest);
        left.Bind(rig, HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot);
        right.Bind(rig, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot);
        swordArm.Bind(rig, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand);
        shieldArm.Bind(rig, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand);

        // 컨트롤러가 바뀌면 본이 기본 자세로 돌아가므로 발 위치와 회전부터 기억한다.
        diving = false;
        if (UseSword2 && action == Slash && root.Find("P09_Hero01_Rig"))
        {
            if (!sword2) sword2 = Resources.Load<AnimatorOverrideController>("Hero01Sword2");
            if (sword2 && rig.runtimeAnimatorController == sword2.runtimeAnimatorController)
            {
                rig.runtimeAnimatorController = sword2;
                diving = true;
            }
        }

        // 돌던 중 공격을 누르면 Bind가 마지막 프레임의 두 발을 이미 기억한다.
        if (changingFoot)
        {
            ground = new Vector2(left.stand.y, right.stand.y) - raised;
            if (diving) footYaw = track.FootYaw;
        }
        gear.Sword.gameObject.SetActive(true);
        gear.Shield.gameObject.SetActive(true);
        bladeMount = Back(gear.Sword);
        shieldMount = Back(gear.Shield.parent);
        shieldPos = gear.Shield.localPosition;
        shieldRot = gear.Shield.localRotation;
        bowLocal = gear.Bow.localPosition;
        bowRotation = gear.Bow.localRotation;
        bowScale = gear.Bow.localScale;
        if (action == Shot) gear.Bow.localScale = Vector3.zero;
        var mesh = gear.EquippedBlade;
        localTip = mesh ? gear.BladeTip(mesh) : Vector3.zero;
        rig.speed = normalSpeed * pace.Evaluate(0);
        enabled = true;
    }

    static Transform Back(Transform weapon)
    {
        if (weapon && weapon.TryGetComponent<ParentConstraint>(out var link) && link.sourceCount > 1)
            return link.GetSource(1).sourceTransform;
        return null;
    }

    internal void Follow()
    {
        if (diving && sword2 && rig.runtimeAnimatorController == sword2)
        {
            rig.runtimeAnimatorController = sword2.runtimeAnimatorController;
            rig.Play("Base Layer.Idle",0,.15f);
        }
        diving = false;
        rig.speed = normalSpeed;
        rig.SetFloat(Style,0);
        gear.Equip(AttackStyle.Melee);
        gear.Bow.gameObject.SetActive(action == Shot);
    }

    internal void End() => enabled = false;

    AdventurerBow bowString;
    internal bool HasString => bowString?.Active == true;

    internal void UseString(AdventurerBow value)
    {
        if (bowString != value)
        {
            bowString?.Dispose();
            bowString = value;
        }
        if (!HasString) bowString?.Attach(gear.Bow);
    }

    void OnDestroy() => bowString?.Dispose();

    void OnDisable()
    {
        bowString?.Restore();
        if (!rig) return;
        if (diving && sword2 && rig.runtimeAnimatorController == sword2)
        {
            // 단타는 LateUpdate에서 끝난다. 컨트롤러 교체 직후에도 같은 대기 자세를 그린다.
            var idle = rig.isActiveAndEnabled && rig.isInitialized && !rig.IsInTransition(0)
                ? rig.GetCurrentAnimatorStateInfo(0) : default;
            rig.runtimeAnimatorController = sword2.runtimeAnimatorController;
            if (idle.shortNameHash == Idle)
            {
                rig.Play(idle.fullPathHash, 0, idle.normalizedTime);
                rig.Update(0f);
            }
        }
        diving = false;
        rig.speed = normalSpeed;
        rig.SetFloat(Style, 0);
        if (gear && gear.HasLoadout)
        {
            gear.Equip(AttackStyle.Melee);
            gear.Shield.SetLocalPositionAndRotation(shieldPos, shieldRot);
            gear.Bow.SetLocalPositionAndRotation(bowLocal, bowRotation);
            gear.Bow.localScale = bowScale;
        }
        rig = null;
    }

    // 09는 발을 구르고 솟아오른 뒤 내려벤다. 타점의 감속과 실제 히트스탑은 공통 처리를 따른다.
    static readonly AnimationCurve DiveRate = new(
        new(0, 1), new(.055f, .86f), new(.119f, 1.04f), new(.162f, 1.08f),
        new(.212f, .88f), new(.265f, 1.24f), new(.283f, 1.19f), new(.305f, 1),
        new(.334f, 1), new(.365f, .78f), new(.402f, .97f), new(.445f, 1));

    float Pace(float t) => pace.Evaluate(t) * (diving ? DiveRate.Evaluate(t) : 1);

    // PlayerHitStop이 이번 프레임의 정지 시간을 뺄 수 있도록 먼저 속도를 정한다.
    void Update()
    {
        if (host && host.Combo && !host.Combo.Opening) return;
        if (!rig || !rig.isActiveAndEnabled) { End(); return; }
        bool blend = rig.IsInTransition(0);
        var state = blend ? rig.GetNextAnimatorStateInfo(0) : rig.GetCurrentAnimatorStateInfo(0);
        if (state.shortNameHash != action)
        {
            if (started) rig.speed = normalSpeed;
            return;
        }
        float t = state.normalizedTime;
        float dt = Time.deltaTime * normalSpeed;
        if (dt <= 0) return;
        // 프레임 간격이 길어도 검격의 짧은 감속 구간을 건너뛰지 않도록 적분한다.
        int n = Mathf.Clamp(Mathf.CeilToInt(dt * 240), 1, 24);
        float h = dt / (duration * n);
        float next = t;
        float release = action == Shot ? BowRelease : action == Cast ? SpellRelease : hit;
        for (int i = 0; i < n; i++)
        {
            float speed = host ? host.AttackRate((release - next) * duration) : 1f;
            float step = h * speed;
            next += step * Pace(next + step * .5f * Pace(next));
        }
        // 타점까지 한 프레임의 일부만 남으면 이번 프레임에 붙여 별도의 멈칫거림을 막는다.
        float margin = diving ? (next - t) * .12f : 0;
        if (t < hit && next + margin >= hit) next = hit + .00008f;
        rig.speed = normalSpeed * duration * (next - t) / dt;
        if (!recovering && !blend && action != Shot && t >= (action == Slash ? .854f : .817f))
        {
            recovering = true;
            rig.speed = normalSpeed;
            rig.CrossFadeInFixedTime(Idle, action == Slash ? .155f : .22f, 0, 0);
        }
    }

    void LateUpdate()
    {
        if (host && host.Combo && !host.Combo.Opening) return;
        if (!rig || !gear || !gear.HasLoadout) return;
        bool blend = rig.IsInTransition(0);
        var from = rig.GetCurrentAnimatorStateInfo(0);
        var current = blend ? rig.GetNextAnimatorStateInfo(0) : from;
        bool outgoing = current.shortNameHash != action;
        if (outgoing && from.shortNameHash != action) return;
        started = true;
        float t = (outgoing ? from : current).normalizedTime;
        float fade = outgoing ? 1 - Ease(.01f, .94f, rig.GetAnimatorTransitionInfo(0).normalizedTime) : 1;
        // 첫 공격 자세의 보폭이 실릴 때까지 이전 발자국을 이어 받는다.
        transition = 0;
        if (changingFoot)
        {
            transition = 1 - Ease(.003f, action == Slash ? .05f : action == Shot ? .104f : .195f, t);
            left.stand.y = ground.x + raised.x * transition;
            right.stand.y = ground.y + raised.y * transition;
            // 회전 중에 출발했다면 두 발이 뜬 뒤에만 남은 각도를 풀어 착지 자세로 바꾼다.
            if (diving && t >= .13f)
            {
                left.Unwind(footYaw.x);
                right.Unwind(footYaw.y);
                changingFoot = false;
            }
        }
        if (action == Slash) Melee(t, fade);
        else Shoot(t, fade);
    }

    // 방향을 바꾸던 중이라면 남은 회전의 일부를 들어가는 발에 먼저 싣는다.
    // 발을 다 디뎠거나 정반대를 고른 경우 원래의 준비 동작을 따른다.
    float CarryTurn(float weight)
    {
        if (turnRate <= 0 || weight >= 1) return weight;
        turnElapsed += Time.deltaTime;
        float lead = .42f * (1 - Mathf.Exp(-turnRate * turnElapsed / .42f));
        return weight + lead * (1 - weight) * (1 - weight);
    }

    void Melee(float t, float fade)
    {
        // 도약 중 전진을 조금 늦춰 공중에서 미리 멈추지 않고 칼이 닿을 때 적 앞에 도착한다.
        float stride = diving ? t - .027f * Window(t, .048f, .162f, .263f, .351f) : t;
        float step = Step.Evaluate(stride);
        float angle = keepHeading ? Ease(.008f, .18f, t) : Window(t, .008f,.18f,.583f,.837f);
        float launch = Arc(.05f, .253f, t);
        float hop = Arc(.532f, .806f, t);
        float load = Window(t, .003f,.048f,.057f,.108f);
        float impact = Window(t, .249f,.313f,.394f,.55f);
        float landing = Window(t, .756f,.817f,.837f,.945f);
        float air = .15f * launch + .145f * hop;
        var turn = Quaternion.Slerp(startTurn, aim, CarryTurn(angle));
        // Attack09의 회전은 골격에 남기고, 전진과 복귀는 기존 보폭과 같은 시계로 움직인다.
        if (diving) air = DiveHeight.Evaluate(t) + .145f * hop;
        var lift = turn * new Vector3(.045f * launch - .074f * hop, air, -.066f * load);
        root.SetPositionAndRotation(Vector3.Lerp(home, destination, step) + lift * root.lossyScale.y, turn);

        // 마지막 반 걸음은 골반으로 밀어 준다. 앞발은 베는 순간부터 반동이 끝날 때까지 같은 자리를 딛는다.
        float plant = Window(t, .173f,.268f,.538f,.655f);
        float set = Ease(.469f,.514f,t);
        var shift = new Vector3(.032f * impact, -.069f * load + .054f * impact - .082f * landing,
            -.060f * load + .124f * impact + .052f * launch - .064f * hop);
        float push = Window(t, 0,.044f,.224f,.288f);
        float pin = Mathf.Max(Mathf.Max(plant, set), push);
        Vector3 leftMark = Vector3.Lerp(left.stand, new Vector3(-.323f, .085f, .308f), plant);
        Vector3 rightMark = Vector3.Lerp(right.stand, new Vector3(.146f, .116f, -.264f), plant);
        // 앞 무릎부터 당긴 뒤 뒷발이 따라오며 착지한다.
        leftMark += new Vector3(.068f,.109f,.049f) * Window(t,.071f,.137f,.155f,.246f);
        rightMark += new Vector3(-.072f,.093f,-.073f) * Window(t,.118f,.184f,.205f,.263f);
        leftMark += new Vector3(.085f,.121f,.035f) * Window(t,.582f,.69f,.729f,.824f);
        rightMark += new Vector3(-.085f,.089f,.051f) * Window(t,.524f,.612f,.657f,.777f);
        if (diving) DiveFeet(t, fade, shift, leftMark, rightMark);
        else Support(shift, leftMark, rightMark, pin * fade, fade);

        // 움츠린 어깨는 도약할 때 펴고 착지할 때 살짝 숙인다.
        chest.rotation = Quaternion.AngleAxis(-7 * load + 6 * launch + 8 * hop + 6 * landing * fade, root.right) * chest.rotation;
        if (diving)
        {
            // 회전할 때 칼날을 방패 바깥으로 빼고 내려베는 손과 얼굴 사이에 여유를 둔다.
            float clear = Window(t, .056f, .115f, .211f, .266f);
            if (clear > 0)
            {
                var wrist = swordArm.end;
                var edge = Tip - wrist.position;
                var carry = wrist.rotation;
                swordArm.Place(wrist.position + root.up * (.105f * clear * root.lossyScale.y), Vector3.zero, 0);
                var overhead = Vector3.Slerp(edge.normalized, root.up, clear * .67f);
                wrist.rotation = Quaternion.FromToRotation(edge, overhead) * carry;
            }
            chest.rotation = Quaternion.AngleAxis(-22 * Window(t,.222f,.288f,.334f,.42f), root.right) * chest.rotation;
        }
        Edge(t);
        if (diving)
        {
            // 검을 거두며 손잡이가 가슴을 지나지 않도록 팔꿈치를 조금 더 편다.
            float extendArm = Window(t, .331f, .355f, .37f, .407f);
            if (extendArm > 0)
            {
                var wrist = swordArm.end;
                var carry = wrist.rotation;
                var reach = wrist.position - wrist.parent.parent.position;
                swordArm.Place(wrist.position + reach * (.23f * extendArm), Vector3.zero, 0);
                wrist.rotation = carry;
            }
        }
    }

    // 도약 양끝의 발자국을 월드 좌표에 두고, 공중에서는 09의 원래 다리 동작을 따른다.
    void DiveFeet(float t, float fade, Vector3 shift, Vector3 lf, Vector3 rf)
    {
        float l, r;
        var facing = root.rotation;
        float free = 0;
        float air = Window(t, .038f, .10f, .365f, .492f);
        shift *= 1 - air * .8f;
        if (t < .16f)
        {
            // 앞발로 밀기 전에 뒷발부터 떼고, 지면을 떠나며 무릎을 접는다.
            facing = startTurn;
            var origin = root.InverseTransformPoint(home);
            var back = Quaternion.Inverse(root.rotation) * startTurn;
            lf = origin + back * left.stand + Vector3.up * (.105f * Ease(.042f, .087f, t));
            rf = origin + back * right.stand + Vector3.up * (.14f * Ease(.02f, .074f, t));
            l = 1 - Ease(.056f, .116f, t);
            r = 1 - Ease(.033f, .098f, t);
            free = 1 - Ease(.001f, .044f, t);
        }
        else if (t < .58f)
        {
            // 오른발이 먼저 충격을 받고 왼발이 앞에 닿는다. 골반이 내려가는 동안 발은 고정한다.
            l = Ease(.34f, .405f, t);
            r = Ease(.316f, .35f, t);
            var ground = root.InverseTransformPoint(destination);
            ground.y += .042f * (1 - Ease(.328f, .367f, t)) + .046f * Ease(.51f, .553f, t);
            lf = Vector3.Lerp(ground + new Vector3(-.26f, .085f, .36f), lf, Ease(.53f, .581f, t));
            rf = Vector3.Lerp(ground + new Vector3(.235f, .101f, -.226f), rf, Ease(.526f, .563f, t));
        }
        else
        {
            // 복귀 중 착지할 자리를 먼저 잡고, 대기로 넘어가는 동안에는 무릎 방향부터 풀어 준다.
            l = r = 1;
            facing = keepHeading ? aim : startTurn;
            var origin = root.InverseTransformPoint(home);
            var back = Quaternion.Inverse(root.rotation) * facing;
            lf = Vector3.Lerp(lf, origin + back * left.stand, Ease(.747f, .797f, t)) + Vector3.up * (.045f * Arc(.749f, .816f, t));
            rf = Vector3.Lerp(rf, origin + back * right.stand, Ease(.735f, .785f, t)) + Vector3.up * (.035f * Arc(.729f, .8f, t));
            free = Ease(.818f, .985f, t);
            shift.y -= .045f * Window(t, .803f, .87f, .918f, .986f);
        }
        var local = root.InverseTransformPoint(hips.position);
        shift *= fade;
        float y = local.y + shift.y;
        if (l > 0) y = Mathf.Min(y, Mathf.Lerp(y, left.Height(root, lf, local.y, shift), l));
        if (r > 0) y = Mathf.Min(y, Mathf.Lerp(y, right.Height(root, rf, local.y, shift), r));
        local += shift;
        local.y = y;
        hips.position = root.TransformPoint(local);
        if (l > 0) left.Plant(root, lf, l, -.41f, free, facing);
        if (r > 0) right.Plant(root, rf, r, .65f, free, facing);
        // 땅을 박차고 다리를 접을 때 리타게팅으로 무릎이 한 프레임에 펴졌다 접히는 현상을 줄인다.
        if (t < .245f)
        {
            left.LiftKnee(t);
            right.LiftKnee(t);
        }
    }


    // ApplyRootMotion이 꺼진 전투에서만 쓰는 도약 높이. 28/90에서 검이 몸통을 지난다.
    static readonly AnimationCurve DiveHeight = new(
        new(0, 0), new(.087f, .024f), new(.13f, .12f, 4, 4),
        new(.212f, .61f), new(.268f, .521f, -3, -3), new(BladeHit, .348f, -5, -5),
        new(.356f, .054f, -2, -2), new(.405f, .013f), new(.454f, .004f), new(.50f, 0));

    static readonly AnimationCurve Yaw = new(
        new(.246f, 242, -1440,-1440), new(.267f, 202,-2130,-2130),
        new(.285f, 152,-3550,-3550), new(.298f, 94,-5680,-5680),
        new(BladeHit, -2,-6500,-6500), new(.325f,-58,-2100,-2100),
        new(.353f,-91,-425,-425), new(.405f,-96), new(.535f,-72), new(.63f,-61));
    static readonly AnimationCurve Elevation = new(
        new(.246f,-4),new(.27f,22,1140,1140),new(.29f,35),new(.30f,26,-1410,-1410),
        new(BladeHit,6,-1860,-1860),new(.329f,-17,-620,-620),
        new(.365f,-21),new(.449f,-24),new(.595f,-14));

    void Edge(float t)
    {
        float weight = Window(t, .239f,.28f,.483f,.67f);
        if (weight <= 0 || localTip.sqrMagnitude < .01f) return;
        // 도약 중에는 원본 팔 궤적을 따르고, 베는 순간에만 기존 손목·검끝 보정을 싣는다.
        if (diving) weight *= Window(t, .265f, .30f, .33f, .378f);
        var wrist = swordArm.end;
        var turn = wrist.rotation;
        var blade = Tip - wrist.position;
        float gather = Ease(.242f,.285f,t);
        float extend = Ease(.28f,.312f,t);
        float across = Ease(.308f,.345f,t);
        float rebound = Ease(.352f,.56f,t);
        var hand = Vector3.Lerp(new Vector3(.04f,1.26f,-.12f), new Vector3(.325f,1.228f,.27f), gather);
        hand = Vector3.Lerp(hand, new Vector3(.035f,.987f,.671f), extend);
        hand = Vector3.Lerp(hand, new Vector3(-.514f,.69f,.39f), across);
        hand = Vector3.Lerp(hand, new Vector3(-.343f,.717f,.23f), rebound);
        float contact = Window(t,.293f,.311f,.312f,.333f);
        var desired = root.TransformPoint(hand);
        if (diving)
        {
            float sweep = Ease(.275f, .346f, t);
            desired = root.TransformPoint(new Vector3(Mathf.Lerp(-.20f, .71f, sweep),
                .48f - .105f * Arc(.284f, .341f, t), .83f - .19f * sweep - .61f * Ease(.318f, .359f, t)));
        }
        desired += root.forward * ((mark - desired).magnitude - blade.magnitude) * contact;
        // 관절 길이를 바꾸지 않고 팔꿈치를 바깥으로 연 뒤 검끝을 목표 높이에 맞춘다.
        swordArm.Place(Vector3.Lerp(wrist.position, desired, weight),
            root.right * .68f - root.up - root.forward * .23f, weight);
        // 베고 난 직후 팔뚝 축이 한 프레임 뒤집히는 경우만 이전 굽힘을 잇는다.
        // 손목의 위치와 검의 방향은 이미 구한 값을 그대로 쓴다.
        var forearm = wrist.parent;
        var axis = wrist.position - forearm.position;
        if (t > BladeHit && t < .46f && edgeAxis.sqrMagnitude > .0001f)
        {
            var follow = Quaternion.FromToRotation(edgeAxis, axis) * edgeRoll;
            if (Quaternion.Angle(forearm.rotation, follow) > 125f)
                forearm.rotation = follow;
        }
        edgeAxis = axis;
        edgeRoll = forearm.rotation;
        var normal = root.rotation * Quaternion.Euler(-Elevation.Evaluate(t), Yaw.Evaluate(t), 0) * Vector3.forward;
        float align = Window(t, .305f, BladeHit, BladeHit, .317f);
        var heading = Vector3.Slerp(normal, (mark - wrist.position).normalized, align);
        if (diving)
        {
            float direct = Window(t, .291f, BladeHit, BladeHit, .339f);
            heading = Vector3.Slerp(blade.normalized, (mark - wrist.position).normalized, direct);
        }
        var rotation = Quaternion.FromToRotation(blade, heading);
        wrist.rotation = Quaternion.Slerp(Quaternion.identity, rotation, weight) * turn;
    }

    void Support(Vector3 shift, Vector3 lf, Vector3 rf, float pin, float weight)
    {
        if (turnRate > 0 && transition > 0)
        {
            // 먼저 들린 발은 계속 돌게 두고 반대편 발은 체중을 넘길 때까지 받친다.
            float front = Ease(-.009f, .009f, raised.y - raised.x);
            var back = Quaternion.Inverse(root.rotation) * startTurn;
            var offset = action == Slash ? left.stand : left.stand - right.stand;
            lf += (back * offset - offset) * (front * transition);
            if (action == Slash)
                rf += (back * right.stand - right.stand) * ((1 - front) * transition);
        }
        pin = Mathf.Lerp(pin, 1f, transition);
        var local = root.InverseTransformPoint(hips.position) + shift * weight;
        // 양쪽 다리가 모두 닿을 수 있는 높이를 먼저 정한다. 무릎이 펴졌다 꺾이는 현상을 막는다.
        if (pin > 0)
        {
            float ceiling = Mathf.Min(left.Height(root, lf, local.y - shift.y * weight, shift),
                right.Height(root, rf, local.y - shift.y * weight, shift));
            local.y = Mathf.Lerp(local.y, Mathf.Min(local.y, ceiling), pin);
        }
        hips.position = root.TransformPoint(local);
        if (pin <= 0) return;
        left.Plant(root, lf, pin, -.41f, transition);
        right.Plant(root, rf, pin, .65f, transition);
    }

    // 선택을 바꿀 때만 대기 자세에 보폭을 얹는다. 진행 중인 발을 다음 회전의 시작점으로 삼는다.
    internal sealed class Turn
    {
        readonly Transform root, hips;
        readonly Quaternion neutral;
        readonly StepFoot left, right;
        Transform target;
        Quaternion from, goal;
        float elapsed, span, angle;
        bool pending, rightFirst;

        internal Turn(Animator rig)
        {
            root = rig.transform;
            neutral = root.rotation;
            hips = rig.GetBoneTransform(HumanBodyBones.Hips);
            left = new StepFoot(rig, false);
            right = new StepFoot(rig, true);
        }

        internal bool Selected => target;
        internal bool Stepping => span > 0;
        internal Vector2 FootYaw => new(left.yaw, right.yaw);
        internal float Carry(Quaternion aim)
        {
            float remaining = Mathf.DeltaAngle(root.eulerAngles.y, aim.eulerAngles.y);
            if (Mathf.Abs(remaining) < 1 || angle * remaining <= 0) return 0;
            float u = Mathf.InverseLerp(.02f, .91f, elapsed / span);
            float speed = angle * (6 * u * (1 - u)) / (.89f * span);
            return Mathf.Clamp(speed / remaining, 0, 16);
        }
        internal Vector2 Lift => new Vector2(left.lift, right.lift) / root.lossyScale.y;

        internal void Focus(Transform enemy)
        {
            if (ReferenceEquals(target, enemy)) return;
            target = enemy;
            pending = true;
        }

        internal void Reset()
        {
            if (root) root.rotation = neutral;
        }

        internal void Update(int pose, bool busy)
        {
            if (pose != Idle || busy)
            {
                if (span > 0)
                {
                    pending = true;
                    span = 0;
                    left.Release();
                    right.Release();
                }
                return;
            }
            if (pending)
            {
                pending = false;
                var direction = target ? Vector3.ProjectOnPlane(target.position - root.position, Vector3.up) : Vector3.zero;
                goal = direction.sqrMagnitude > .0001f ? Quaternion.LookRotation(direction) : neutral;
                from = root.rotation;
                angle = Mathf.DeltaAngle(from.eulerAngles.y, goal.eulerAngles.y);
                elapsed = 0;
                rightFirst = Mathf.Abs(left.lift - right.lift) > .008f ? right.lift > left.lift : angle > 0;
                left.Begin();
                right.Begin();
                span = Mathf.Clamp(.112f + .0026f * Mathf.Abs(angle), .12f, .243f);
            }
            if (span <= 0) return;
            elapsed += Time.deltaTime;
            float t = Mathf.Min(1, elapsed / span);
            float body = Ease(.02f, .91f, t);
            root.rotation = Quaternion.Slerp(from, goal, body);
            if (t >= 1)
            {
                span = 0;
                left.Release();
                right.Release();
                return;
            }
            float lead = t / .56f, trail = (t - .44f) / .56f;
            left.Step(root, angle, body, rightFirst ? trail : lead);
            right.Step(root, angle, body, rightFirst ? lead : trail);
            float sway = .28f * (left.lift - right.lift);
            hips.position += root.right * sway - Vector3.up * (.18f * (left.lift + right.lift));
            left.Apply();
            right.Apply();
        }

        sealed class StepFoot
        {
            readonly Limb foot = new();
            internal float yaw;
            float previousYaw, previousLift;
            internal float lift;
            Vector3 position;
            Quaternion rotation;

            internal StepFoot(Animator rig, bool right)
            {
                if (right) foot.Bind(rig, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot);
                else foot.Bind(rig, HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot);
            }

            internal void Begin() { previousYaw = yaw; previousLift = lift; }
            internal void Release() => yaw = lift = 0;

            internal void Step(Transform root, float angle, float body, float phase)
            {
                float t = Ease(0, 1, phase);
                yaw = Mathf.Lerp(previousYaw, angle, t) - angle * body;
                float rise = .04f * Ease(3, 29, Mathf.Abs(angle - previousYaw));
                lift = Mathf.Lerp(previousLift * (1 - t), rise, 4 * t * (1 - t));
                var arc = Quaternion.AngleAxis(yaw, Vector3.up);
                position = root.position + arc * (foot.end.position - root.position) + Vector3.up * lift;
                rotation = arc * foot.end.rotation;
            }

            internal void Apply()
            {
                foot.Place(position, Vector3.zero, 0);
                foot.end.rotation = rotation;
            }
        }
    }

    internal sealed class Limb
    {
        Transform joint, middle;
        internal Transform end;
        internal Vector3 stand;
        Quaternion flat;
        float upper, lower;
        internal void Bind(Animator avatar, HumanBodyBones a, HumanBodyBones b, HumanBodyBones c)
        {
            priorTime = 0;
            joint = avatar.GetBoneTransform(a);
            middle = avatar.GetBoneTransform(b);
            end = avatar.GetBoneTransform(c);
            stand = avatar.transform.InverseTransformPoint(end.position);
            flat = Quaternion.Inverse(avatar.transform.rotation) * end.rotation;
            upper = (middle.position - joint.position).magnitude;
            lower = (end.position - middle.position).magnitude;
        }
        float priorTime;
        Quaternion priorKnee, priorAnkle;

        internal void LiftKnee(float t)
        {
            float dt = t - priorTime;
            if (dt > 0 && priorTime > 0)
            {
                float blend = Window(t, .078f, .108f, .17f, .238f) * Mathf.Exp(-dt / .021f);
                middle.localRotation = Quaternion.Slerp(middle.localRotation, priorKnee, blend);
                end.localRotation = Quaternion.Slerp(end.localRotation, priorAnkle, blend);
            }
            priorKnee = middle.localRotation;
            priorAnkle = end.localRotation;
            priorTime = t;
        }

        internal void Unwind(float yaw)
        {
            var undo = Quaternion.AngleAxis(-yaw, Vector3.up);
            stand = undo * stand;
            flat = undo * flat;
        }
        internal float Height(Transform root, Vector3 to, float pelvis, Vector3 offset)
        {
            var d = root.InverseTransformPoint(joint.position);
            var leg = (upper + lower) / root.lossyScale.y - .014f;
            var ground = new Vector2(d.x + offset.x - to.x, d.z + offset.z - to.z);
            return pelvis - d.y + to.y + Mathf.Sqrt(Mathf.Max(.1f, leg * leg - ground.sqrMagnitude));
        }
        internal void Plant(Transform root, Vector3 anchor, float pin, float angle, float carry = 0, Quaternion? facing = null)
        {
            var rotation = Quaternion.Slerp(end.rotation, (facing ?? root.rotation) * flat, pin);
            Place(Vector3.Lerp(end.position, root.TransformPoint(anchor), pin),
                root.forward + root.right * angle, pin * .87f * (1 - carry));
            end.rotation = rotation;
        }
        internal void Place(Vector3 to, Vector3 pole, float weight)
        {
            var delta = to - joint.position;
            float reach = Mathf.Clamp(delta.magnitude, Mathf.Abs(upper - lower) + .002f, upper + lower - .003f);
            var axis = delta.normalized;
            var old = Vector3.ProjectOnPlane(middle.position - joint.position, end.position - joint.position);
            var bend = Vector3.ProjectOnPlane(Vector3.Lerp(old.normalized, pole.normalized, weight), axis).normalized;
            float travel = (upper * upper - lower * lower + reach * reach) / (2 * reach);
            var elbow = axis * travel + bend * Mathf.Sqrt(Mathf.Max(0, upper * upper - travel * travel));
            joint.rotation = Quaternion.FromToRotation(middle.position - joint.position, elbow) * joint.rotation;
            middle.rotation = Quaternion.FromToRotation(end.position - middle.position, axis * reach - elbow) * middle.rotation;
        }
    }

    internal Vector3 ArrowRest => gear.Bow.TransformPoint(new Vector3(.00113f, 0, .00614f));
    internal Vector3 Top => HasString ? bowString.Top : gear.Bow.TransformPoint(new Vector3(-.00488f, 0, .00988f));
    internal Vector3 Bottom => HasString ? bowString.Bottom : gear.Bow.TransformPoint(new Vector3(.00487f, 0, .00006f));
    internal Vector3 Nock => HasString ? bowString.Nock : swordArm.end.position;

    void Shoot(float t, float fade)
    {
        bool bow = action == Shot;
        float stance = (bow ? Window(t,0,.134f,.52f,.873f) : Window(t,0,.279f,.659f,.947f)) * fade;
        float draw = bow ? Window(t,.038f,.18f,.197f,.255f) : 0;
        float impulse = (bow ? Window(t,.195f,.257f,.29f,.495f) : Window(t,.437f,.527f,.571f,.752f)) * fade;
        float lean = bow ? -.045f * draw - .072f * impulse : -.071f * Window(t,.16f,.373f,.41f,.505f) + .115f * impulse;
        var turn = Quaternion.Slerp(startTurn, aim, keepHeading ? CarryTurn(Ease(0, bow ? .134f : .279f, t)) : stance);
        var pivot = Vector3.Scale(right.stand, root.lossyScale);
        float settle = keepHeading ? 1 - (bow ? Ease(.52f, .873f, t) : Ease(.659f, .947f, t)) : 1;
        root.SetPositionAndRotation(home + (startTurn * pivot - turn * pivot) * settle, turn);
        var leftPlant = Vector3.Lerp(left.stand, new Vector3(-.145f,.08f,.31f), stance);
        leftPlant.y += .06f * Arc(0,bow ? .136f : .26f,t);

        // 앞발을 빼는 동안 뒷발에 무게를 남긴다. 주문의 마지막 자세를 풀 때 발끝이 바닥 아래로 가지 않게 한다.
        float lift = bow ? Arc(.533f, .84f, t) : Arc(.667f, .916f, t);
        leftPlant.y += (bow ? .032f : .042f) * lift * lift;
        float placement = bow ? Window(t, .52f, .59f, .815f, .962f)
                           : Window(t, .659f, .745f, .941f, .982f);
        float support = Mathf.Max(Mathf.Min(1, stance * 2), placement);
        Support(new Vector3(0, -.036f * stance + .043f * impulse, lean),
            leftPlant, right.stand, support, fade);
        chest.rotation = Quaternion.AngleAxis((bow ? -7 : 11) * impulse, root.right) * chest.rotation;
        if (bow)
        {
            var hand = swordArm.end;
            var rotation = hand.rotation;
            float hold = Window(t,.01f,.08f,.307f,.564f) * fade;
            // 시위를 놓은 손은 뺨을 지나 어깨 바깥으로 빠진다. 팔꿈치는 손보다 뒤에 남긴다.
            var pull = new Vector3(.065f + .072f * impulse, 1.165f, .242f - .34f * draw - .409f * impulse);
            float release = Window(t, .115f, .184f, .345f, .477f);
            var pole = Vector3.Lerp(root.right - root.forward * .38f,
                root.right * .54f - root.forward - root.up * .14f, release);
            swordArm.Place(Vector3.Lerp(hand.position, root.TransformPoint(pull), hold), pole, hold);
            hand.rotation = rotation;
        }
        else
        {
            // 주문을 밀어낼 때 두 손이 한 점에 겹쳐 보이지 않도록 손바닥을 연다.
            float open = Window(t,.433f,.558f,.638f,.806f);
            var hand = swordArm.end;
            var rotation = hand.rotation;
            var d = root.TransformVector(new Vector3(.11f, .106f, .052f) * open);
            swordArm.Place(hand.position + d, root.right - root.up, open);
            hand.rotation = rotation;
        }
        float stow = (bow ? Window(t, .001f,.081f,.48f,.871f) : Window(t,0,.175f,.66f,.945f)) * fade;
        Stow(stow);
        if (bow) AimBow(t, fade);
    }

    void AimBow(float t, float fade)
    {
        var bow = gear.Bow;
        var grip = shieldArm.end.position;
        var forward = (mark - grip).normalized;
        float pulled = Window(t,.023f,.122f,.357f,.69f);
        var up = Quaternion.AngleAxis(Mathf.Lerp(68,32,pulled), forward) * root.up;
        var local = Quaternion.LookRotation(new Vector3(1,0,1), new Vector3(-1,0,1));
        bow.rotation = Quaternion.LookRotation(forward, up) * Quaternion.Inverse(local);
        float appear = Window(t,.054f,.124f,.479f,.716f) * fade;
        bow.localScale = bowScale * (appear * 1.29f);
        bow.position += grip - ArrowRest;
    }

    void Stow(float amount)
    {
        // 등의 기존 장착점을 쓴다. 활과 방패가 왼손의 같은 장착점을 써서 방패만 따로 옮긴다.
        gear.Shield.SetLocalPositionAndRotation(shieldPos, shieldRot);
        if (amount <= 0) return;
        float arc = 4 * amount * (1 - amount);
        // 손에서 등을 오갈 때 어깨까지는 손이 같이 따라간다.
        if (amount < 1)
        {
            var shoulder = root.TransformPoint(new Vector3(.258f,1.20f,.032f));
            var wrist = swordArm.end;
            var rotation = wrist.rotation;
            swordArm.Place(Vector3.Lerp(wrist.position, shoulder, .93f * arc),
                root.right - root.up * .78f, arc);
            wrist.rotation = rotation;
            var tuck = root.TransformPoint(new Vector3(-.27f,1.04f,.07f));
            wrist = shieldArm.end;
            rotation = wrist.rotation;
            // 활을 꺼내며 방패를 넘길 때 손과 팔꿈치 방향이 겹치지 않게 한다.
            var pole = action == Shot ? -root.up - root.right * .27f : -root.right - root.up * .68f;
            shieldArm.Place(Vector3.Lerp(wrist.position, tuck, .79f * arc), pole, arc);
            wrist.rotation = rotation;
        }
        if (bladeMount)
        {
            var sword = gear.Sword;
            sword.SetPositionAndRotation(Vector3.Lerp(sword.position, bladeMount.position, amount)
                + root.TransformVector(.105f,.022f,0) * arc, Quaternion.Slerp(sword.rotation, bladeMount.rotation, amount));
        }
        if (shieldMount)
        {
            var shield = gear.Shield;
            var p = shieldMount.position + shieldMount.rotation * Vector3.Scale(shieldPos, root.lossyScale);
            shield.SetPositionAndRotation(Vector3.Lerp(shield.position, p, amount)
                + root.TransformVector(-.118f,-.063f,-.038f) * arc, Quaternion.Slerp(shield.rotation, shieldMount.rotation * shieldRot, amount));
        }
    }
}
