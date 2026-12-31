using GameLab.UI;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

[DefaultExecutionOrder(130)]
[RequireComponent(typeof(Animator))]
internal sealed partial class AssassinActor : MonoBehaviour
{
    internal static AssassinSet Model => Resources.Load<AssassinSet>("Assassin06");
    internal enum Move { Idle, Enter, Cut, Throw, Fire, Focus, Guard, Hurt, Parry, Victory, Fall }
    Move action;
    PlayerAnimation host;
    Animator body;
    AssassinSet set;
    AssassinEffects effects;
    PlayerModelVisibility visibility;
    UiRoot ui;
    PlayableGraph graph;
    AnimationMixerPlayable mixer;
    AnimationClipPlayable[] slots;
    Transform focus;
    Quaternion facing, start;
    Vector3 point, offset;
    float age, frames, blend, impact, extra, speed, freeze;
    float castLead;
    int active = -1, previous = -1;
    bool sent;
    internal float Progress => Attacking ? Mathf.Clamp01(age / impact) : 0;
    internal float FallProgress => action == Move.Fall && frames > 0 ? Mathf.Clamp01(age / frames) : 0;
    bool Attacking => action is Move.Cut or Move.Throw or Move.Fire;

    internal static void Select(PlayerStatus player, AssassinSet data)
    {
        var current = player.GetComponentInChildren<AssassinActor>(true);
        if (!data)
        {
            if (current && current.gameObject.activeSelf) current.Restore();
            return;
        }
        if (current && current.gameObject.activeSelf) return;
        var saved = new PlayerModelVisibility(player, current);
        if (!current)
        {
            var obj = Instantiate(data.model, player.transform, false);
            obj.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            obj.transform.localScale = data.model.transform.localScale / player.transform.lossyScale.x;
            current = obj.AddComponent<AssassinActor>();
            current.body = obj.GetComponent<Animator>();
            current.host = player.GetComponent<PlayerAnimation>();
            current.set = data;
        }
        current.visibility = saved;
        saved.Hide();
        player.GetComponent<Animator>().enabled = false;
        current.gameObject.SetActive(true);
        current.host.SetVisualAnimator(current.body);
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
        if (!ui) ui = FindFirstObjectByType<UiRoot>();
        if (effects == null)
        {
            Transform left = null, right = null;
            foreach (var joint in GetComponentsInChildren<Transform>(true))
                switch (joint.name)
                {
                    case "hand_L": left = joint; break;
                    case "hand_R": right = joint; break;
                    case "Hips": hips = joint; break;
                    case "Foot_L": leftStep = new TurnFoot(joint, -1); break;
                    case "Foot_R": rightStep = new TurnFoot(joint, 1); break;
                }
            effects = new AssassinEffects(set, transform, hips, left, right);
        }
        BindSound();
        body.applyRootMotion = false;
        body.fireEvents = false;
        body.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        var actions = new[] {set.idle, set.enter, set.cut, set.throwStars, set.fire, set.focus,
            set.guard, set.stagger, set.parry, set.victory, set.fall};
        graph = PlayableGraph.Create("Assassin 06");
        graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
        mixer = AnimationMixerPlayable.Create(graph, actions.Length);
        slots = new AnimationClipPlayable[actions.Length];
        for (int i = 0; i < actions.Length; i++)
        {
            slots[i] = AnimationClipPlayable.Create(graph, actions[i]);
            slots[i].SetSpeed(0);
            graph.Connect(slots[i], 0, mixer, i);
        }
        AnimationPlayableOutput.Create(graph, "Assassin", body).SetSourcePlayable(mixer);
        graph.Play();
        ResetPose();
    }

    void OnEnable()
    {
        if (host && host.Assassin == this && !graph.IsValid()) Bind();
    }

    void OnDisable()
    {
        ClearTurn();
        if (graph.IsValid()) graph.Destroy();
        effects?.Clear();
        transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        focus = null;
        active = previous = -1;
    }

    void OnDestroy()
    {
        if (graph.IsValid()) graph.Destroy();
        effects?.Dispose();
    }

    void Begin(Move move, float fade = 5, float rate = 1)
    {
        if (previous >= 0) mixer.SetInputWeight(previous, 0);
        previous = active;
        active = (int)move;
        if (previous == active || fade == 0)
        {
            if (previous >= 0) mixer.SetInputWeight(previous, 0);
            previous = -1;
        }
        age = freeze = 0;
        sent = false;
        start = transform.rotation;
        offset = transform.position - transform.parent.position;
        frames = slots[active].GetAnimationClip().length * 60;
        speed = rate;
        blend = fade;
        action = move;
        effects.Begin();
    }

    // 투척·명중과 종료 시간은 그대로 두고, 착지 후 뒷발을 거두는 구간을 더 길게 보여 준다.
    float SampleFrame => action switch
    {
        // 12/26 전찬우 · 막은 뒤 칼을 뒤로 빼는 구간만 압축해 25프레임에 날이 지나간다. AI 검토 시 사용자에게 공유.
        Move.Parry => age + 9f * Ramp(age, 5, 24) * (1 - Ramp(age, 28, 54)),
        // 주문을 뻗은 뒤 오른발 착지와 왼발 회수를 나눠서 받는다.
        Move.Fire => age - 5.1f * Ramp(age, 54.5f, 70.5f) * (1 - Ramp(age, 70.5f, 78)),
        Move.Cut => age + .84f * Ramp(age, 89, 92) * (1 - Ramp(age, 92, 97)),
        // 피격 첫발과 착지는 원본 키를 쓴다. 오른발이 미끄러지던 중간 키에만 시간을 나눠 준다.
        Move.Hurt => age + .67f * Ramp(age, 16, 23) - 1.39f * Ramp(age, 23, 31.5f) + .72f * Ramp(age, 31.5f, 39),
        _ => age
    };

    void Pose()
    {
        float t = previous < 0 ? 1 : Ramp(age, 0, blend);
        if (previous >= 0)
        {
            mixer.SetInputWeight(previous, 1 - t);
            if (t >= 1) previous = -1;
        }
        mixer.SetInputWeight(active, t);
        float sample = SampleFrame;
        slots[active].SetTime(sample / 60.0);
        graph.Evaluate(0);
        if (action == Move.Hurt && sample > 19 && sample < 37 && turnDuration <= 0)
        {
            float clear = .034f * Ramp(sample, 19, 26) * (1 - Ramp(sample, 28, 37));
            rightStep.Prepare(transform, Vector3.zero, clear * transform.lossyScale.x);
            rightStep.Pose();
        }
    }

    internal void ResetPose()
    {
        if (!graph.IsValid()) return;
        ClearTurn();
        transform.localPosition = Vector3.zero;
        Begin(Move.Idle, 0);
        effects.Clear();
        Pose();
    }

    internal void Focus(Transform target) => focus = target;
    internal void Wake() { ResetPose(); Begin(Move.Enter, 4); }
    internal void Guard(Transform source)
    {
        if (source) focus = source;
        if (!Attacking && action is not (Move.Guard or Move.Parry or Move.Fall or Move.Victory))
            Begin(Move.Guard, 5, 1.12f);
    }
    internal void Charge()
    {
        if (!Attacking && action is not (Move.Focus or Move.Fall or Move.Victory)) Begin(Move.Focus);
    }
    // 12/26 전찬우 · 단검의 후속음과 같은 프레임에 반격을 표시한다. AI 검토 시 사용자에게 공유.
    internal const int RiposteFrame = 25;
    internal event System.Action RiposteImpact;
    internal void AimRiposte(Vector3 source)
    {
        if (action!=Move.Parry) return;
        var toSource=Vector3.ProjectOnPlane(source-transform.position,Vector3.up);
        facing=toSource.sqrMagnitude>.0001f ? Quaternion.LookRotation(toSource) : start;
        // 12/26 전찬우 · 허리 높이를 고정하면 멀리 있는 시전자와 비행하는 용을 빗나간다. AI 검토 시 사용자에게 공유.
        // point = source + Vector3.up * .94f - facing * Vector3.forward * .38f;
        point = source;
    }

    internal void Receive(int blocked, int damage)
    {
        if (Attacking || (blocked <= 0 && damage <= 0)) return;
        // 반격과 그 후속음은 완전히 막았을 때만 재생한다.
        bool broken = blocked > 0 && damage > 0;
        Begin(damage > 0 ? Move.Hurt : Move.Parry, broken ? 3 : 4, 1.08f);
        // if (!broken && action==Move.Parry) facing=start;
        if (action == Move.Parry)
        {
            facing = start;
            point = default;
        }
    }
    internal void Finish(bool win) => Begin(win ? Move.Victory : Move.Fall, 7);
    internal void CancelAttack() { if (Attacking && age < frames - 6.1f) ResetPose(); }
    internal void Hold(float seconds)
    {
        if (action is Move.Cut or Move.Hurt or Move.Parry) freeze = Mathf.Clamp(seconds, 0, .048f);
    }
    internal void Attack(AttackStyle style, Vector3 target)
    {
        point = target;
        var aim = Vector3.ProjectOnPlane(point - transform.parent.position, Vector3.up);
        facing = aim.sqrMagnitude > .0001f ? Quaternion.LookRotation(aim) : transform.rotation;
        float reach = style == AttackStyle.Melee ? .46f : .56f;
        extra = Mathf.Max(.24f, aim.magnitude / transform.lossyScale.x - reach) - 5.83783f;
        var mode = style == AttackStyle.Melee ? Move.Cut : style == AttackStyle.Ranged ? Move.Throw : Move.Fire;
        // 투척 프레임(29, 37)에 비행 시간을 더한다. 피해 판정은 명중할 때 한 번만 보낸다.
        impact = mode == Move.Cut ? 43 : mode == Move.Throw ? 43 : 51;
        // 투척과 화염 준비 첫 프레임에도 방금 돌던 속도를 일부 이어 받는다.
        castLead = 0;
        if (turnDuration > 0 && mode != Move.Cut)
        {
            float remaining = Vector3.SignedAngle(transform.forward, aim, Vector3.up);
            float u = Mathf.InverseLerp(.025f, .93f, turnTime / turnDuration);
            if (Mathf.Abs(remaining) > 1 && turnAngle * remaining > 0)
                castLead = Mathf.Min(1.5f, 6 * u * (1 - u) * turnAngle * (11f / 60) / (.905f * turnDuration * remaining));
        }
        Begin(mode, mode == Move.Cut ? 3 : 5);
        if (turnDuration > 0)
        {
            turnAngle = Vector3.SignedAngle(transform.forward, aim, Vector3.up);
            leftStep.Start();
            rightStep.Start();
        }
    }

    static float At(float[] track, float f)
    {
        int i = Mathf.Clamp((int)f, 0, track.Length - 1);
        return Mathf.Lerp(track[i], track[Mathf.Min(i + 1, track.Length - 1)], f - i);
    }

    void Position(float dt)
    {
        float z = action switch
        {
            Move.Cut => At(set.travel, SampleFrame) + extra * At(set.fit, SampleFrame),
            Move.Hurt => At(set.hurt, SampleFrame),
            Move.Fall => At(set.collapse, age),
            // 발이 떠 있는 동안 전진분을 거둔다. 착지 직전 포즈의 감속을 이동에 두 번 적용하지 않는다.
            Move.Fire => At(set.cast, SampleFrame) * .45f * (1 - Ramp(age, 52, 69.25f)),
            _ => 0
        };
        // 12/26 전찬우 · 옆에서 들어온 공격도 반격 대상에게 몸을 돌린다. AI 검토 시 사용자에게 공유.
        if (action==Move.Parry) transform.rotation=Quaternion.Slerp(start,facing,Ramp(age,0,13));
        if (Attacking) transform.rotation = Quaternion.Slerp(start, facing, action == Move.Cut ? Ramp(age, 0, 7) : CastTurn);
        var aim = Attacking ? facing * Vector3.forward : transform.forward;
        transform.position = transform.parent.position + aim * (z * transform.lossyScale.x)
            + offset * (1 - Ramp(age, 0, Mathf.Max(7, blend)));
        if (action == Move.Idle) FaceTarget(dt);
        else ReleaseTurn(dt);
    }

    internal void BeginCombo(PlayerCombo combo)
    {
        Attack(combo.Style,combo.Point);
        if (combo.Index>0 && combo.Style == AttackStyle.Melee) age = 17;
        if (combo.Index>0 && combo.Style == AttackStyle.Magic && ui && HasSound)
            ui.PlayAccent(sounds["Kindle"],.335f);
    }

    internal void PoseCombo(PlayerCombo combo)
    {
        if (!Attacking) return;
        float previousFrame = age;
        float delta = combo.SinceHit;
        float frame = impact + (delta<0 ? delta : Mathf.Max(0,delta-(action == Move.Cut ? 2 : 0)));
        if (action == Move.Fire && combo.Index==0 && combo.SinceRelease<0)
            frame = 37*Mathf.InverseLerp(-33,0,combo.SinceRelease);
        if (combo.Index>0 && action == Move.Cut) frame = Mathf.Max(17.01f,frame);
        effects.Tick(Time.deltaTime);
        freeze = Mathf.Max(0,freeze-Time.deltaTime);
        age = frame;
        effects.Draw(action,previousFrame,age,point,combo);
        SoundFrame(previousFrame);
        sent = delta >= 0;
    }

    // 수동 그래프는 콤보 중에 정지한다. 마지막 공격 자세를 매 프레임 다시 섞지 않도록
    // 복귀 구간에서만 대기의 첫 자세를 평가한다. 효과와 판정은 PoseCombo가 계속 담당한다.
    internal void PrepareComboRest()
    {
        if (!graph.IsValid() || !Attacking) return;
        int idle = (int)Move.Idle;
        if (active != idle)
        {
            for (int i = 0; i < slots.Length; i++) mixer.SetInputWeight(i, i == idle ? 1 : 0);
            slots[idle].SetTime(0);
            previous = -1;
            active = idle;
        }
        graph.Evaluate(0);
    }

    internal void EndCombo()
    {
        if (graph.IsValid() && Attacking) Begin(Move.Idle,5);
    }

    void LateUpdate()
    {
        if (host && host.Combo) return;
        if (!graph.IsValid()) return;
        float dt = Time.deltaTime;
        if (dt <= 0 || (action == Move.Idle && ui && (ui.HasModal || ui.IsBlocked))) return;
        effects.Tick(dt);
        // 수동 그래프는 멈춘 프레임도 다시 적용해야 기본 Animator 자세가 끼어들지 않는다.
        if (freeze > 0 || age >= frames && action is Move.Victory or Move.Fall)
        {
            freeze = Mathf.Max(0, freeze - dt);
            Pose();
            return;
        }
        float last = age;
        // 투척은 원래 박자로, 화염은 준비를 짧게 하고 착지 앞에서만 발을 받친다.
        // 손발과 소리, 투사체는 모두 같은 클립 프레임을 따른다.
        float rate = action switch
        {
            Move.Hurt => 1 + .59f * Ramp(age, 24, 45) * (1 - Ramp(age, 75, 94)),
            Move.Fire => 1 + .20f * Ramp(age, 3, 14) * (1 - Ramp(age, 29, 38))
                         - .12f * Ramp(age, 54, 59) * (1 - Ramp(age, 66, 73)),
            _ => 1
        };
        if (Attacking && host)
        {
            float release = action == Move.Throw ? 29 : action == Move.Fire ? 37 : impact;
            rate *= host.AttackRate((release - age) / (60 * speed * rate));
        }
        age += dt * speed * 60 * rate;
        if (action == Move.Idle) age %= frames;
        else age = Mathf.Min(age, frames);
        Pose();
        Position(dt);
        // 12/26 전찬우 · 반격 전용 궤적도 흔들림 줄이기 설정을 따른다. AI 검토 시 사용자에게 공유.
        // effects.Draw(action, last, age, point);
        if (action != Move.Parry || !ui || !ui.reduceMotion)
            effects.Draw(action, last, age, point);
        SoundFrame(last);
        if (action == Move.Parry && last < RiposteFrame && age >= RiposteFrame)
            RiposteImpact?.Invoke();
        if (Attacking && !sent && age >= impact)
        {
            sent = true;
            host.OnAttackImpacted();
        }
        if (action is Move.Idle or Move.Victory or Move.Fall) return;
        bool wasAttack = Attacking, opening = action == Move.Enter;
        if (age < (wasAttack ? frames - 6 : frames)) return;
        Begin(Move.Idle, 6);
        if (opening) host.OnBattleStartFinished();
        if (wasAttack) host.OnAttackFinished();
    }
}
