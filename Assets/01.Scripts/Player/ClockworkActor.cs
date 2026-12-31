using System;
using System.Collections.Generic;
using GameLab.UI;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

// 2번 기계기사. 이동이 들어 있는 클립을 평가하고 명중과 복귀 시점만 공용 전투에 전달한다.
[DefaultExecutionOrder(130)]
[RequireComponent(typeof(Animator))]
public sealed partial class ClockworkActor : MonoBehaviour
{
    public static ClockworkActor Model => Resources.Load<ClockworkActor>("Clockwork02");
    [SerializeField] Material filigree;

    PlayerAnimation host;
    Animator actor;
    PlayerModelVisibility visibility;
    UiRoot ui;
    ClockworkEffects fx;
    BattleGroundMarker marker;
    Transform focus, hand, palm, chest;
    Quaternion restForearm, restPalm;
    Vector3 initialPosition, point, advance;
    const float MeleeStartDistance = 2.65f, TimingReferenceDistance = 2.31f;
    float strideDistance;
    // Meridian 끝점의 RightHand 로컬 좌표. 클립과 무관하게 같은 지점이다.
    [SerializeField] Vector3 tipLocal;
    Quaternion facing;
    PlayableGraph graph;
    AnimationMixerPlayable mixer;
    readonly Dictionary<string, AudioClip> bank = new();
    readonly Dictionary<string, int> slots = new();
    AnimationClipPlayable[] clips;
    int current = -1, outgoing = -1, hurtCount, guardCount;
    float blend, age, frame, duration, stop, heldAt;
    int phase;
    bool impacted, raised, braceHit;
    float shieldOpen, salute;
    internal enum Move { Idle, Wake, Cut, Volley, Spire, Shield, Charge, Stagger, Upper, Victory, Fall, Fortify }
    Move move;
    internal bool Attacking => move is Move.Cut or Move.Volley or Move.Spire;
    internal float Progress { get; private set; }
    // 공격을 마치고 대기 자세로 돌아올 때까지 남은 시간(초). 아직 휘두르기 전이면 길게 잡는다.
    internal float Remaining => mechanism?.Active == true ? mechanism.Remaining : !Attacking ? 0 : phase == 3 ? duration - age :
        phase == 4 ? duration - age + SettleFeet :
        !impacted ? 2f :
        duration - age + (move == Move.Cut ? TravelDuration(true) : 0) + SettleFeet;
    const float SettleFeet = .156f;
    internal float FallProgress => move == Move.Fall && duration > 0 ? Mathf.Clamp01(age / duration) : 0;
    internal bool HasSound => bank.Count > 0;
    internal Vector3 ShieldPoint => palm ? palm.position + transform.forward * .065f : transform.position + Vector3.up;
    internal void BindView(Camera camera, UiRoot root) { ui = root; if (fx != null) fx.View = camera; }
    internal const float EdgeHeight = .59f;

    internal static void Select(PlayerStatus player, ClockworkActor model)
    {
        if (!player) return;
        var current = player.GetComponentInChildren<ClockworkActor>(true);
        if (!model)
        {
            if (current && current.gameObject.activeSelf) current.Restore();
            return;
        }
        if (current && current.gameObject.activeSelf) return;
        var previous = new PlayerModelVisibility(player, current);
        if (!current)
        {
            current = Instantiate(model, player.transform, false);
            current.transform.localScale = model.transform.localScale / player.transform.lossyScale.x;
        }
        current.host = player.GetComponent<PlayerAnimation>();
        current.actor = current.GetComponent<Animator>();
        current.visibility = previous;
        previous.Hide();
        player.GetComponent<Animator>().enabled = false;
        current.gameObject.SetActive(true);
        current.host.SetVisualAnimator(current.actor);
        if (!current.graph.IsValid()) current.Bind();
    }

    void Restore()
    {
        gameObject.SetActive(false);
        var original = host.GetComponent<Animator>();
        original.enabled = true;
        host.SetVisualAnimator(original);
        visibility.Restore();
    }

    void Bind()
    {
        initialPosition = transform.localPosition;
        facing = transform.rotation;
        if (!ui) ui = FindFirstObjectByType<UiRoot>();
        if (!hand)
        {
            foreach (var bone in GetComponentsInChildren<Transform>(true))
            {
                if (bone.name.EndsWith("RightHand", StringComparison.Ordinal)) hand = bone;
                if (bone.name.EndsWith("LeftHand", StringComparison.Ordinal)) palm = bone;
                if (bone.name.EndsWith("Spine2", StringComparison.Ordinal)) chest = bone;
                if (bone.name.EndsWith(":Hips", StringComparison.Ordinal)) hips = bone;
                if (bone.name.EndsWith(":LeftFoot", StringComparison.Ordinal)) leftStep = new TurnFoot(bone, -1);
                if (bone.name.EndsWith(":RightFoot", StringComparison.Ordinal)) rightStep = new TurnFoot(bone, 1);
            }
            foreach (var c in Resources.LoadAll<AudioClip>("ClockworkSfx")) bank[c.name] = c;
            foreach (var c in Resources.LoadAll<AudioClip>("ClockworkPulse")) bank[c.name] = c;
            fx = new ClockworkEffects(transform, filigree);
        }
        actor.applyRootMotion = false;
        actor.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        var library = actor.runtimeAnimatorController.animationClips;
        graph = PlayableGraph.Create("Clockwork 02");
        graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
        mixer = AnimationMixerPlayable.Create(graph, library.Length);
        clips = new AnimationClipPlayable[library.Length];
        slots.Clear();
        for (int i = 0; i < library.Length; ++i)
        {
            slots[library[i].name] = i;
            clips[i] = AnimationClipPlayable.Create(graph, library[i]);
            clips[i].SetSpeed(0);
            graph.Connect(clips[i], 0, mixer, i);
        }
        AnimationPlayableOutput.Create(graph, "Clockwork", actor).SetSourcePlayable(mixer);
        graph.Play();
        mechanism ??= new Meridian(this);
        ResetPose();
    }

    void OnEnable()
    {
        if (host && host.Clockwork == this && actor && !graph.IsValid()) Bind();
    }

    void OnDisable()
    {
        mechanism?.Clear();
        ClearTurn();
        move = Move.Idle;
        if (!graph.IsValid()) return;
        graph.Destroy();
        fx.Clear();
        transform.localPosition = initialPosition;
        transform.localRotation = Quaternion.identity;
        current = outgoing = -1;
        focus = null;
        marker = null;
    }

    void OnDestroy()
    {
        if (graph.IsValid()) graph.Destroy();
        mechanism?.Dispose();
        fx?.Dispose();
    }

    internal void ResetPose()
    {
        if (!graph.IsValid()) return;
        mechanism?.Stop();
        fx.Clear();
        ClearTurn();
        transform.localPosition = initialPosition;
        Begin(Move.Idle, "Idle", 80f / 30f, 0f);
        Sample(0, 0);
    }

    internal void Focus(Transform enemy, BattleGroundMarker ground)
    {
        focus = enemy;
        marker = ground;
    }

    void Begin(Move action, string clip, float seconds, float fade = .055f)
    {
        if (mechanism?.Active == true && action is not (Move.Cut or Move.Volley or Move.Spire))
        {
            mechanism.Stop();
            transform.localPosition = initialPosition;
        }
        phase = 0;
        move = action;
        impacted = raised = braceHit = false;
        shieldOpen = 0;
        Progress = 0;
        fx.ResetBlade();
        To(clip, seconds, fade);
    }

    void TravelArm(float elapsed, bool back)
    {
        // 돌진과 회피 클립의 첫 박에 손바닥이 뒤집힌다. 디디던 발과 검은 그대로 둔다.
        if (!palm) return;
        if (elapsed <= 0)
        {
            restForearm = palm.parent.localRotation;
            restPalm = palm.localRotation;
            return;
        }
        float end = back ? .129f : .105f;
        // 접근 클립의 마지막 자세와 베기 첫 자세는 출발할 때 잡은 팔 각도로 이어진다.
        float reach = back ? 1 : 1 - Ramp(frame, 17.5f, 30.7f);
        if (elapsed >= end && reach >= 1) return;
        var forearm = palm.parent;
        forearm.localRotation = Quaternion.Slerp(restForearm, forearm.localRotation,
            reach * Ramp(elapsed, 0, end * .75f));
        palm.localRotation = Quaternion.Slerp(restPalm, palm.localRotation,
            reach * Ramp(elapsed, back ? .035f : .018f, end));
    }

    void To(string clip, float seconds, float fade = 0)
    {
        if (outgoing >= 0) mixer.SetInputWeight(outgoing, 0);
        int id = slots[clip];
        if (current >= 0) mixer.SetInputWeight(current, 0);
        outgoing = current != id && fade > 0 ? current : -1;
        current = id;
        duration = seconds;
        // 히트스톱은 명중한 클립의 시계에만 적용한다. 복귀 도중에 다시 멈추지 않게 한다.
        age = frame = stop = 0;
        blend = fade;
        mixer.SetInputWeight(current, outgoing < 0 ? 1 : 0);
        if (outgoing >= 0) mixer.SetInputWeight(outgoing, 1);
    }

    void Sample(float at, float elapsed)
    {
        frame = at;
        float carry = 0;
        if (outgoing >= 0)
        {
            float t = Mathf.SmoothStep(0, 1, elapsed / blend);
            carry = 1 - t;
            mixer.SetInputWeight(outgoing, carry);
            mixer.SetInputWeight(current, t);
            if (t >= 1) outgoing = -1;
        }
        clips[current].SetTime(at / 30.0);
        graph.Evaluate(0);

        // 시전 중 바로 공격해도 이전 팔 자세는 클립과 같은 비율로 풀린다.
        if (move == Move.Fortify && phase == 1)
        {
            salute = Mathf.Clamp01(elapsed / duration);
            Salute(salute, 1);
        }
        else if (carry > 0 && salute > 0) Salute(salute, carry);
        else salute = 0;
    }

    internal void Wake()
    {
        ResetPose();
        Begin(Move.Wake, "BattleStart", 1.24f, 0);
        Sample(0, 0);
    }

    internal void Attack(AttackStyle style, Vector3 target)
    {
        point = target;
        if (style == AttackStyle.Magic) fx.TrackSpire(marker, focus);
        var flat = Vector3.ProjectOnPlane(target - transform.parent.position, Vector3.up);
        facing = flat.sqrMagnitude > .001f ? Quaternion.LookRotation(flat) : transform.parent.rotation;
        if (style == AttackStyle.Melee)
        {
            // 베기 시작 위치를 바꿔도 접근과 복귀에 걸리는 시간은 유지한다.
            strideDistance = Mathf.Max(0, flat.magnitude - TimingReferenceDistance);
            advance = facing * Vector3.forward * Mathf.Max(0, flat.magnitude - MeleeStartDistance);
            Begin(Move.Cut, "SetFeet", .064f, .06f);
        }
        else Begin(style == AttackStyle.Ranged ? Move.Volley : Move.Spire, "SetFeet", .122f, .089f);
        // 적을 바꾸며 누른 경우에만 남은 보폭을 준비 동작에 포갠다.
        if (turnDuration > 0 && Quaternion.Angle(turnTo, facing) < 3f)
        {
            // 돌아서다 공격을 눌러도 디디던 발부터 내려놓는다.
            // 남은 회전을 준비 동작에 맞추되 첫 순간에만 속도를 이어간다.
            stepAtPress = turnTime / turnDuration;
            float available = style == AttackStyle.Melee ? .139f : .190f;
            float span = Mathf.Min(turnDuration, available / Mathf.Max(.01f, 1 - stepAtPress));
            stepEase = .8f * (1 - span / turnDuration);
            turnDuration = span;
            turnTime = stepAtPress * span;
            turnTo = facing;
        }
        Sound("Set", .65f);
    }

    internal void CancelAttack()
    {
        if (Attacking) ResetPose();
    }

    internal void Charge()
    {
        if (!Attacking && move is not (Move.Fall or Move.Victory))
        {
            Begin(Move.Charge, "SetFeet", .115f);
            Sound("Charge", .82f);
        }
    }

    internal void Fortify()
    {
        if (Attacking || move is Move.Fall or Move.Victory or Move.Fortify) return;
        Begin(Move.Fortify, "SetFeet", .09f);
        Sound("Set", .43f);
    }

    // 검을 세우는 준비 자세 위에 코어를 감싸고 양팔을 펴는 동작을 더한다.
    static readonly AnimationCurve drawGuard = new(
        new Keyframe(0, 0, 18, 18), new Keyframe(.14f, 7, 38, 38),
        new Keyframe(.36f, 13.3f, 14, 14), new Keyframe(.50f, 14.6f, 0, 0),
        new Keyframe(.67f, 12, -24, -24), new Keyframe(.86f, 6, -39, -39),
        new Keyframe(1, 0, -12, -12));

    void Salute(float t, float weight)
    {
        float clasp = weight * Ramp(t, .06f, .36f) * (1 - Ramp(t, .44f, .64f));
        float spread = weight * Ramp(t, .42f, .68f) * (1 - Ramp(t, .72f, 1));
        if (clasp + spread <= 0) return;
        var axis = transform.up;
        var along = transform.forward;
        chest.rotation = Quaternion.AngleAxis(-8 * clasp + 13 * spread, axis) * chest.rotation;
        var left = palm.parent;
        left.parent.rotation = Quaternion.AngleAxis(32 * clasp - 42 * spread, axis) *
            Quaternion.AngleAxis(19 * clasp, along) * left.parent.rotation;
        left.rotation = Quaternion.AngleAxis(-57 * spread, axis) *
            Quaternion.AngleAxis(15 * clasp + 12 * spread, along) * left.rotation;
        var right = hand.parent;
        right.rotation = Quaternion.AngleAxis(-5 * clasp + 7 * spread, transform.right) * right.rotation;
        hand.rotation = Quaternion.AngleAxis(20 * clasp - 46 * spread, along) * hand.rotation;
    }

    internal void Guard(Transform source)
    {
        if (Attacking || move is Move.Fall or Move.Victory) return;
        if (source)
        {
            var dir = Vector3.ProjectOnPlane(source.position - transform.position, Vector3.up);
            if (dir.sqrMagnitude > .001f) facing = Quaternion.LookRotation(dir);
        }
        else facing = transform.rotation;
        if (move == Move.Shield && !braceHit && phase < 2)
        {
            if (source) raised = true;
            return;
        }
        Begin(Move.Shield, "SetFeet", source ? .076f : .09f);
        raised = source;
        if (!raised) Sound("Set", .43f);
    }

    internal void Receive(int blocked, int damage)
    {
        if (blocked + damage <= 0 || move is Move.Fall or Move.Victory) return;
        if (blocked > 0)
        {
            // 방패가 깨지면 손을 고정하는 대신 피격 자세로 짧게 이어 준다.
            if (damage > 0)
            {
                var fracture = ShieldPoint;
                Begin(Move.Upper, "HitUpper", .44f, .074f);
                Sound("Break", .92f);
                fx.Hit(fracture, transform.forward, true);
                return;
            }
            bool ready = move == Move.Shield && phase == 1;
            if (!ready) facing = transform.rotation;
            palmRaised = ready;
            Begin(Move.Shield, "Guard", .39f, ready ? 0 : .055f);
            phase = 1;
            braceHit = true;
            shieldOpen = 1;
            Sample(22, 0);
            Sound((++guardCount & 1) == 0 ? "Parry1" : "Parry2", .92f);
            fx.Hit(ShieldPoint, transform.forward, true);
        }
        else
        {
            bool upper = (++hurtCount & 1) == 0;
            Begin(upper ? Move.Upper : Move.Stagger, upper ? "HitUpper" : "Hit", .39f, .065f);
            Sound(upper ? "Hurt2" : "Hurt1", .82f);
        }
    }

    internal void Finish(bool win)
    {
        transform.localPosition = initialPosition;
        Begin(win ? Move.Victory : Move.Fall, win ? "Victory" : "Die", win ? 1.6f : 1.32f, .12f);
        Sound(win ? "Rest" : "Halt", .78f);
    }

    internal void Hold(float seconds)
    {
        if (move is not (Move.Cut or Move.Shield or Move.Stagger or Move.Upper)) return;
        heldAt = age;
        stop = seconds;
    }

    void Sound(string key, float volume)
    {
        if (!ui) ui = FindFirstObjectByType<UiRoot>();
        if (ui && bank.TryGetValue(key, out var clip)) ui.PlayAccent(clip, volume);
    }

    int edge, pierce, spire;
    internal AudioClip Contact(bool ranged, bool magic)
    {
        int i = magic ? spire++ : ranged ? pierce++ : edge++;
        string key = magic ? "Spire" : ranged ? "Pierce" : "Edge";
        return bank.TryGetValue(key + (i % 3 + 1), out var c) ? c : null;
    }

    // 표적을 바꿀 때만 원래 대기 자세 위에서 양발을 순서대로 옮긴다.
    sealed class TurnFoot
    {
        readonly Transform ankle, knee, thigh;
        readonly float side;
        float oldYaw, oldLift;
        internal float yaw, lift;
        Quaternion rotation;
        Vector3 target, pole, sourceAxis;
        float upper, lower;

        internal TurnFoot(Transform foot, float sign)
        {
            ankle = foot;
            knee = ankle.parent;
            thigh = knee.parent;
            side = sign;
        }

        internal void Start() { oldYaw = yaw; oldLift = lift; }
        internal void Reset() { yaw = lift = 0; }

        internal void Step(float angle, float body, float phase)
        {
            float u = Ramp(phase, 0, 1);
            yaw = Mathf.Lerp(oldYaw, angle, u) - angle * body;
            float height = .058f * Ramp(Mathf.Abs(angle - oldYaw), 1, 25);
            lift = Mathf.Lerp(oldLift * (1 - u), height, 4 * u * (1 - u));
        }

        internal float Prepare(Transform root, Vector3 shift)
        {
            var twist = Quaternion.AngleAxis(yaw, Vector3.up);
            var arc = root.right * (side * .52f * lift) + Vector3.up * lift;
            target = root.position + twist * (ankle.position - root.position) + arc;
            rotation = twist * ankle.rotation;
            var leg = knee.position - thigh.position;
            sourceAxis = (ankle.position - thigh.position).normalized;
            pole = Quaternion.AngleAxis(.65f * yaw, Vector3.up) * Vector3.ProjectOnPlane(leg, sourceAxis);
            upper = leg.magnitude;
            lower = Vector3.Distance(knee.position, ankle.position);
            var d = thigh.position + shift - target;
            float reach = upper + lower - .001f;
            float vertical = Mathf.Sqrt(Mathf.Max(0, reach * reach - d.x * d.x - d.z * d.z));
            return Mathf.Max(0, d.y - vertical);
        }

        internal void Pose()
        {
            var delta = target - thigh.position;
            var axis = delta.normalized;
            var bend = Vector3.ProjectOnPlane(Quaternion.FromToRotation(sourceAxis, axis) * pole, axis);
            if (bend.sqrMagnitude < .000001f || upper < .001f || lower < .001f) return;
            float span = Mathf.Clamp(delta.magnitude, Mathf.Abs(upper - lower) + .0001f, upper + lower - .0001f);
            float along = (upper * upper - lower * lower + span * span) / (2 * span);
            var joint = axis * along + bend.normalized * Mathf.Sqrt(Mathf.Max(0, upper * upper - along * along));
            thigh.rotation = Quaternion.FromToRotation(knee.position - thigh.position, joint) * thigh.rotation;
            knee.rotation = Quaternion.FromToRotation(ankle.position - knee.position, axis * span - joint) * knee.rotation;
            ankle.rotation = rotation;
        }
    }

    Transform hips;
    TurnFoot leftStep, rightStep;
    Quaternion turnFrom, turnTo;
    float turnTime, turnDuration, turnAngle;
    float stepAtPress, stepEase;

    void ClearTurn()
    {
        turnDuration = stepEase = 0;
        leftStep?.Reset();
        rightStep?.Reset();
    }

    void FaceTarget(float dt)
    {
        Vector3 aim = focus ? focus.position - transform.position : transform.parent.forward;
        aim.y = 0;
        if (aim.sqrMagnitude < .001f) return;
        var goal = Quaternion.LookRotation(aim);
        if (!hips || leftStep == null || rightStep == null) { Face(goal, dt); return; }
        if (turnDuration == 0 || Quaternion.Angle(turnTo, goal) > 1.5f)
        {
            turnFrom = transform.rotation;
            turnTo = goal;
            turnAngle = Vector3.SignedAngle(transform.forward, aim, Vector3.up);
            if (turnDuration == 0 && Mathf.Abs(turnAngle) < .35f) return;
            turnTime = stepEase = 0;
            turnDuration = Mathf.Clamp(.15f + Mathf.Abs(turnAngle) * .0054f, .18f, .46f);
            leftStep.Start();
            rightStep.Start();
        }
        ContinueTurn(dt);
    }

    void ContinueTurn(float dt)
    {
        turnTime += dt;
        float t = Mathf.Min(1, turnTime / turnDuration);
        if (stepEase > 0 && Attacking)
        {
            float remain = Mathf.InverseLerp(1, stepAtPress, t);
            t -= (t - stepAtPress) * stepEase * remain * remain * remain;
        }
        float body = Ramp(t, .025f, .93f);
        transform.rotation = Quaternion.Slerp(turnFrom, turnTo, body);
        if (t >= 1) { ClearTurn(); return; }
        float lead = t / .54f, trail = (t - .46f) / .54f;
        leftStep.Step(turnAngle, body, turnAngle > 0 ? trail : lead);
        rightStep.Step(turnAngle, body, turnAngle > 0 ? lead : trail);
        PoseTurn();
    }

    void PoseTurn()
    {
        float lateral = leftStep.lift - rightStep.lift;
        var shift = transform.right * (.38f * lateral) - Vector3.up * (.19f * (leftStep.lift + rightStep.lift));
        float lower = Mathf.Max(leftStep.Prepare(transform, shift), rightStep.Prepare(transform, shift));
        hips.position += shift - Vector3.up * Mathf.Min(.06f, lower);
        leftStep.Pose();
        rightStep.Pose();
    }

    void ReleaseTurn(float dt)
    {
        if (turnDuration <= 0) return;
        float release = dt / .074f;
        SettleFoot(leftStep);
        SettleFoot(rightStep);
        if (leftStep.yaw == 0 && rightStep.yaw == 0 && leftStep.lift == 0 && rightStep.lift == 0)
            ClearTurn();
        else PoseTurn();

        void SettleFoot(TurnFoot foot)
        {
            foot.yaw = Mathf.MoveTowards(foot.yaw, 0, 42 * release);
            foot.lift = Mathf.MoveTowards(foot.lift, 0, .058f * release);
        }
    }

    void LateUpdate()
    {
        if (!graph.IsValid()) return;
        float dt = Time.deltaTime;
        if (dt <= 0 || ui && (ui.HasModal || ui.IsBlocked) && move == Move.Idle) return;
        if (mechanism?.Active == true)
        {
            mechanism.Tick();
            mechanism.TrackFeet();
            return;
        }
        if (move == Move.Idle)
        {
            age = (age + dt) % duration;
            Sample(80 * age / duration, age);
            FaceTarget(dt);
        }
        else
        {
            bool followStep = Attacking && turnDuration > 0 && Quaternion.Angle(turnTo, facing) < .01f;
            bool braceStep = move == Move.Shield && raised && focus;
            if (!followStep && !braceStep && (move == Move.Shield || Attacking)) Face(facing, dt);
            Tick(dt * MotionRate());
            if (braceStep) FaceTarget(dt);
            else if (followStep && turnDuration > 0) ContinueTurn(dt);
            else ReleaseTurn(dt);
        }
        fx.Draw(dt, ui && ui.reduceMotion, hand.position, hand.TransformPoint(tipLocal),
            ShieldPoint, chest.position, point, move == Move.Fortify ? salute : frame, EffectMove, shieldOpen);
        mechanism?.Idle(dt);
    }

    Move EffectMove => move switch
    {
        Move.Wake or Move.Victory when phase == 0 => move,
        Move.Cut when phase == 2 => move,
        Move.Volley or Move.Spire or Move.Charge or Move.Shield or Move.Fortify when phase == 1 => move,
        _ => Move.Idle
    };

    void Face(Quaternion target, float dt) =>
        transform.rotation = Quaternion.RotateTowards(transform.rotation, target, dt * 500);

    static float Ramp(float p, float a, float b) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, p));
    const float PushOff = .058f, StepDown = .08f, JumpBack = .08f, Settle = .13f;

    // 디디고 차는 시간은 그대로 두고 두 발이 뜨는 구간만 거리에 맞춘다.
    float TravelDuration(bool back)
    {
        float meters = strideDistance;
        return back
            ? JumpBack + Mathf.Clamp(.052f + meters * .0365f, .108f, .35f) + Settle
            : PushOff + Mathf.Clamp(.052f + meters * .038f, .102f, .36f) + StepDown;
    }

    // 오른발을 짚은 뒤 왼발이 내려오는 28~35프레임에 시간을 더 배분한다.
    static readonly AnimationCurve landing = new(
        new Keyframe(0, 21, 4, 4), new Keyframe(.22f, 27, 20, 20),
        new Keyframe(.54f, 31.25f, 11, 11), new Keyframe(.8f, 35.4f, 27, 27),
        new Keyframe(1, 45, 45, 0));

    // 3배속에서는 착지에 두 프레임도 남지 않을 때가 있다. 뒷무릎을 펴는 중간 키를 먼저 보여 준다.
    static readonly AnimationCurve quickLanding = new(
        new Keyframe(0, 21, 96, 96), new Keyframe(.117f, 29.93f, 12, 12),
        new Keyframe(.39f, 31.48f, 5, 5), new Keyframe(.75f, 33.25f, 7.2f, 7.2f),
        new Keyframe(.91f, 36.2f, 34, 34), new Keyframe(1, 45, 55, 0));

    float TravelFrame(float time, bool back, out float offset)
    {
        float start = back ? JumpBack : PushOff;
        float tail = back ? Settle : StepDown;
        float lift = back ? 9 : 11;
        float plant = back ? 23 : 21;
        float glide = duration - start - tail;
        float speed = (plant - lift) / glide;
        float t = Mathf.Clamp01((time - start) / glide);
        // 양 끝에서 정지하고 중간 속도가 고르게 이어지도록 속도 곡선 1 - x⁴를 적분한다.
        float x = 2 * t - 1;
        offset = .5f + x * (.625f - .125f * x * x * x * x);
        if (time < start)
        {
            float u = time / start;
            return lift * u + (lift - speed * start) * u * u * (1 - u);
        }
        if (time < start + glide) return Mathf.Lerp(lift, plant, t);
        float v = Mathf.Clamp01((time - start - glide) / tail);
        if (!back)
        {
            float fast = Ramp(Time.timeScale * (host ? host.TravelRate : 1f), 1.5f, 3f);
            return Mathf.Lerp(landing.Evaluate(v), quickLanding.Evaluate(v), fast);
        }
        // 착지 직전의 재생 속도를 그대로 받고, 발이 닿은 뒤에만 속도를 바꾼다.
        float after = v * tail;
        return recoil.Evaluate(after) + (speed - 72) * after * (1 - Ramp(after, 0, .043f));
    }

    // 29~35프레임에서 무릎이 펴지며 검끝도 내려온다. 마지막 손목 반동은 발 정리와 겹친다.
    static readonly AnimationCurve recoil = new(
        new Keyframe(0, 23, 72, 72), new Keyframe(.027f, 25.74f, 115, 115),
        new Keyframe(.055f, 28.66f, 85, 85), new Keyframe(.081f, 30.77f, 64, 64),
        new Keyframe(.115f, 32.65f, 54, 54), new Keyframe(.143f, 34.16f, 44, 44),
        // 왼손이 반대 방향으로 꺾이기 전 지점에서 대기 동작을 이어 받는다.
        new Keyframe(.18f, 35.2f, 0, 0));

    // 발을 바꿔 디딜 때와 명중 직후는 길게, 검을 당기는 구간은 짧게 쓴다.
    static readonly AnimationCurve sweep = new(
        new Keyframe(0, 0, 176, 176), new Keyframe(.033f, 5, 108, 108),
        new Keyframe(.113f, 14, 130, 130), new Keyframe(.176f, 28, 156, 156),
        new Keyframe(.2f, 32, 103, 103), new Keyframe(.233f, 35, 85, 22),
        new Keyframe(.353f, 42, 64, 64), new Keyframe(.386f, 45, 111, 111),
        new Keyframe(.486f, 60, 101, 101), new Keyframe(.583f, 68, 91, 91),
        new Keyframe(.66f, 76, 68, 68));

    // 코어가 빛나는 동안 손을 잠시 유지하고 앞뒤 준비 자세를 줄인다.
    static readonly AnimationCurve charge = new(
        new Keyframe(0, 0, 90, 90), new Keyframe(.224f, 20, 69, 69),
        new Keyframe(.51f, 39, 69, 69), new Keyframe(.768f, 63, 78, 78));

    float MotionRate()
    {
        if (!host || !Attacking) return 1f;
        if (move == Move.Cut && phase == 2) return host.AttackRate(.233f - age);
        if (phase == 1 && move != Move.Cut)
        {
            float release = move == Move.Volley ? 24f / 68 : 28f / 71;
            return host.AttackRate(duration * release - age);
        }
        return host.AttackRate(float.PositiveInfinity);
    }

    void Tick(float dt)
    {
        age += dt;
        float clock = stop > 0 ? PlayerHitStop.PoseTime(age, stop, heldAt) : age;
        float t = Mathf.Min(1, clock / duration);
        bool complete = t >= 1;
        if (phase == 3)
        {
            if (move == Move.Cut && outgoing >= 0)
                clips[outgoing].SetTime(recoil.Evaluate(Settle + age) / 30.0);
            Sample(16 * t, age);
            if (complete)
            {
                bool done = Attacking, intro = move == Move.Wake;
                Begin(Move.Idle, "Idle", 80f / 30, .045f);
                if (intro) host.OnBattleStartFinished();
                if (done) host.OnAttackFinished();
            }
            return;
        }
        if (phase == 0 && move is Move.Cut or Move.Volley or Move.Spire or Move.Charge or Move.Shield or Move.Fortify)
        {
            Sample(16 * t, age);
            if (!complete) return;
            phase = 1;
            switch (move)
            {
                case Move.Cut:
                    TravelArm(0, false);
                    To("Approach", TravelDuration(false));
                    break;
                case Move.Volley: To("Trio", .986f); Sound("Wind", .72f); break;
                case Move.Spire: To("AttackMagic", 1.06f); break;
                case Move.Charge: To("Buff", .768f); break;
                case Move.Fortify: To("Trio", .628f); break;
                case Move.Shield:
                    if (palm) openPalm = palm.localRotation;
                    palmRaised = true;
                    To("Guard", raised ? 1.24f : .628f);
                    break;
            }
            return;
        }
        if (move == Move.Cut && phase == 1)
        {
            float at = TravelFrame(clock, false, out float offset);
            if (frame < 8 && at >= 8) Sound("Slide", .66f);
            transform.position = transform.parent.TransformPoint(initialPosition) + advance * offset;
            Sample(at, age);
            TravelArm(age, false);
            if (complete) { phase = 2; To("Heavy", .66f); }
            return;
        }
        if (move == Move.Cut && phase == 4)
        {
            float at = TravelFrame(clock, true, out float offset);
            if (frame < 23 && at >= 23) Sound("Land", .68f);
            transform.position = transform.parent.TransformPoint(initialPosition) + advance * (1 - offset);
            Sample(at, age);
            TravelArm(age, true);
            if (complete) Recover();
            return;
        }
        if (Attacking)
        {
            float last = frame;
            bool slash = move == Move.Cut, shot = move == Move.Volley;
            float hit = slash ? 35 : shot ? 39 : 28;
            float at = slash ? sweep.Evaluate(clock) : t * (shot ? 68 : 71);
            if (slash && last < 25 && at >= 25) Sound("Sweep", .85f);
            if (shot)
            {
                if (last < 10 && at >= 10) Sound("Notch1", .65f);
                if (last < 15 && at >= 15) Sound("Notch2", .68f);
                if (last < 20 && at >= 20) Sound("Notch3", .72f);
                if (last < 24 && at >= 24) Sound("Volley", .88f);
            }
            if (move == Move.Spire && last < 8 && at >= 8) Sound("Dial", .79f);
            bool strike = !impacted && at >= hit;
            if (strike) at = hit;
            Sample(at, age);
            Progress = Mathf.Clamp01(at / hit);
            if (strike)
            {
                impacted = true;
                fx.Hit(point, transform.forward, false);
                host.OnAttackImpacted();
                return;
            }
            if (complete)
            {
                if (slash)
                {
                    phase = 4;
                    TravelArm(0, true);
                    To("Return", TravelDuration(true));
                    Sound("Recoil", .77f);
                }
                else Recover();
            }
            return;
        }
        switch (move)
        {
            case Move.Wake:
                if (frame < 20 && 65 * t >= 20) Sound("Awaken", .82f);
                Sample(65 * t, age);
                break;
            case Move.Charge: Sample(charge.Evaluate(clock), age); break;
            case Move.Fortify:
                if (salute < .40f && t >= .40f) Sound("Brace", .85f);
                Sample(drawGuard.Evaluate(t), age);
                break;
            case Move.Shield:
                GuardPose(clock, t, dt);
                break;
            case Move.Stagger:
            case Move.Upper: Sample(7 + 36*t,age);break;
            case Move.Fall: Sample(68*t,age);return;
            case Move.Victory: Sample(70*t,age);return;
        }
        if (complete) Recover();
    }

    Quaternion openPalm, bracedPalm;
    bool palmRaised;

    void FoldPalm()
    {
        if (!palm) return;
        if (frame <= 40)
        {
            bracedPalm = palm.localRotation;
            return;
        }
        if (palmRaised)
            palm.localRotation = Quaternion.Slerp(bracedPalm, openPalm, Ramp(frame, 40, 58));
    }

    void GuardPose(float time, float normalized, float dt)
    {
        if (braceHit)
        {
            Sample(22 + 37 * normalized, age);
            FoldPalm();
            shieldOpen = 1 - Ramp(frame, 40, 53);
            return;
        }

        // J2의 16, 38프레임은 손을 다 올린 같은 자세다. 중간 반동은 실제 방어에만 쓴다.
        float lift = raised ? .16f : .18f;
        float open = lift + .064f;
        float lower = raised ? duration - .26f : .40f;
        // 방어 시전의 긴 종소리는 한 번만 쓴다. 적을 받을 때는 팔을 드는 소리와 짧은 잠금음만 낸다.
        if (raised && time >= lift - .081f && time - dt < lift - .081f) Sound("Recoil", .48f);
        if (time >= open && time - dt < open)
        {
            if (raised) Sound((guardCount & 1) == 0 ? "Notch2" : "Notch1", .68f);
            else Sound("Brace", .85f);
        }
        shieldOpen = Ramp(time, open, open + .117f) * (1 - Ramp(time, lower - .035f, lower + .115f));
        Sample(time < lower ? 16 * Ramp(time, 0, lift) : 38 + 21 * Ramp(time, lower, duration), age);
        // 손등이 팔 안쪽으로 한 바퀴 도는 중간 키를 건너뛴다. 방패가 켜질 때는 원래 손 모양이다.
        if (palm && time < lift)
            palm.localRotation = Quaternion.Slerp(openPalm, palm.localRotation, Ramp(frame, 7.3f, 15.2f));
        FoldPalm();
    }

    void Recover()
    {
        phase = 3;
        To("EaseFeet", SettleFeet, move == Move.Cut ? .15f : .078f);
    }
}
