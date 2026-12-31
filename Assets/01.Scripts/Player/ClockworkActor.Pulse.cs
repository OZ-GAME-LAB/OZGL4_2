using GameLab.UI;
using System.Collections.Generic;
using UnityEngine;

public sealed partial class ClockworkActor
{
    Meridian mechanism;

    // 맥동 코어는 PlayerCombo를 거치지 않는다. 보정이 끝난 관절과 검격·사격·시전 시점을 전달한다.
    internal (Transform chest, Transform hips, Transform left, Transform right) TrailBones => (chest, hips, palm, hand);
    internal (bool active, AttackStyle style, int cut, float age) Trail => mechanism?.Trail ?? default;

    // 판정과 장비 소모는 기존 타격 콜백 한 곳에서만 진행한다.
    internal bool WindCore(BattleItemCue cue, BagItem item, int legs)
    {
        if (!Attacking || mechanism == null || !mechanism.Ready)
            return false;
        mechanism.Open(cue);
        mechanism.PlanStroke(item, focus, point, legs, true);
        return true;
    }

    internal bool WindLink(BattleItemCue cue, BagItem item, Transform target, Vector3 contact, int legs, int slot)
    {
        if (mechanism == null || !mechanism.Ready)
            return false;
        if (!mechanism.Active)
        {
            if (move != Move.Idle)
                return false;
            mechanism.Open(cue);
        }
        else if (mechanism.Cue != cue || mechanism.Returning)
            return false;
        mechanism.PlanStroke(item, target, contact, legs, false, slot);
        return true;
    }

    internal bool Driving(BattleItemCue cue) => mechanism != null && mechanism.Active && mechanism.Cue == cue;
    internal bool ChargingLink(BattleItemCue cue) => Driving(cue) && mechanism.Waiting;
    internal void ConfirmLink(BattleItemCue cue, bool started)
    {
        if (!ChargingLink(cue))
            return;
        if (started)
            mechanism.Ignite();
        else
            ResetPose();
    }

    internal bool CurrentTime(BattleItemCue cue, float start, float head, float travel, ref float elapsed)
    {
        if (!Driving(cue) || mechanism.Returning)
            return false;
        if (mechanism.Supporting)
        {
            // 방어구를 지나는 전류도 앞뒤 무기와 같은 전투 시간을 쓴다.
            elapsed += Time.deltaTime;
            return true;
        }

        if (!mechanism.ReadCurrent(start, head, travel, out var at))
            return false;
        elapsed = at;
        return true;
    }

    internal void DropCurrent(BattleItemCue cue)
    {
        if (!Driving(cue))
            return;
        // 공격이 이미 발동했다면 원래 콜백까지 마친다. 대기 중인 다음 동작은 시작하지 않는다.
        if (mechanism.Waiting || mechanism.Supporting)
        {
            bool releasing = Attacking;
            ResetPose();
            if (releasing && host)
                host.OnAttackFinished();
        }
        else
            mechanism.Cue = null;
    }

    internal void GrimoireContact()
    {
        if (!ui)
            return;
        var clip = Contact(false, true);
        if (clip)
            ui.PlayAccent(clip, .73f);
        if (ui.style && ui.style.sounds && ui.style.sounds.items?.fire is { } fire && fire)
            ui.PlayAccent(fire, .37f);
    }

    sealed partial class Meridian
    {
        readonly ClockworkActor owner;
        readonly Transform kt, bladeHand, brace, upperBody, hipsJoint, neckJoint, midBody, lShoulder, rShoulder, lElbow, rElbow;
        readonly Transform[] soles = new Transform[2];
        readonly Vector3 edgeLocal;
        readonly ClockworkEffects effects;
        internal bool Ready { get; }
        internal bool Active { get; private set; }
        internal bool Waiting { get; private set; }
        internal bool Supporting { get; private set; }
        internal bool Returning => doneTick > 0;
        // 근접 여부와 관계없이 이번 동작을 따른다. 사격과 시전은 명중보다 앞선 발동 시각을 쓴다.
        internal (bool active, AttackStyle style, int cut, float age) Trail
        {
            get
            {
                if (!Active || stroke < 0 || Supporting || (Returning && ReturnAge(stroke) >= 0))
                    return default;
                var current = banks[stroke];
                if (current.kind == Blade) return (true, AttackStyle.Melee, stroke, Local(stroke));
                return (true, current.kind == Shot ? AttackStyle.Ranged : AttackStyle.Magic, stroke, nowTick - current.launch);
            }
        }
        internal BattleItemCue Cue { get; set; }
        internal float Remaining => Returning ? Mathf.Max(0, (doneTick - nowTick) / 60f) : Waiting ? Mathf.Max(0, (Reload(stroke) + 6 - nowTick) / 60f) : 2;

        internal Meridian(ClockworkActor actor)
        {
            owner = actor;
            kt = actor.transform;
            bladeHand = actor.hand;
            brace = actor.palm;
            upperBody = actor.chest;
            hipsJoint = actor.hips;
            edgeLocal = actor.tipLocal;
            effects = actor.fx;
            foreach (var t in kt.GetComponentsInChildren<Transform>(true))
            {
                string bone = t.name;
                switch (bone.Substring(bone.LastIndexOf(':') + 1))
                {
                    case "LeftToeBase":
                        soles[0] = t;
                        break;
                    case "RightToeBase":
                        soles[1] = t;
                        break;
                    case "Neck":
                        neckJoint = t;
                        break;
                    case "Spine":
                        midBody = t;
                        break;
                    case "LeftArm":
                        lShoulder = t;
                        break;
                    case "RightArm":
                        rShoulder = t;
                        break;
                    case "LeftForeArm":
                        lElbow = t;
                        break;
                    case "RightForeArm":
                        rElbow = t;
                        break;
                }
            }

            if (!soles[0] || !soles[1] || !neckJoint || !midBody || !lShoulder || !rShoulder || !lElbow || !rElbow || !bladeHand || !brace || !upperBody || !hipsJoint || !actor.filigree)
                return;
            foreach (var clip in new[]
            {
                "Idle",
                "SetFeet",
                "EaseFeet",
                "Approach",
                "Return",
                "Heavy",
                "Gyro",
                "Attack",
                "Trio",
                "Sighting",
                "AttackMagic",
                "Buff"
            }

            )
                if (!actor.slots.ContainsKey(clip))
                    return;
            Ready = Mount();
        }

        struct Stroke
        {
            internal string clip;
            internal int kind, reload, launch, hit, id;
            internal Transform target;
            internal Vector3 goal, origin;
            internal Quaternion face;
            internal bool near;
            internal float delay;
        }

        readonly List<Stroke> banks = new(12);
        const int Blade = 0, Shot = 1, Spell = 2;
        static readonly Vector3 groundUp = Vector3.up;
        int stroke, hammer, volleys, spirals, doneTick, fxIndex, lastFrame;
        float nowTick, lastTick, carry, beamPhase, initialIdle, spinAt, previousPhase;
        bool priorFinished;
        Vector3 home;
        Quaternion startAim;
        internal void Open(BattleItemCue cue)
        {
            Cue = cue;
            Active = true;
            home = kt.parent.TransformPoint(owner.initialPosition);
            startAim = kt.rotation;
            initialIdle = owner.move == Move.Idle ? owner.frame : 0;
            palmFrom = brace.localRotation;
            lastFrame = Time.frameCount;
            nowTick = carry = beamPhase = previousPhase = 0;
            lastTick = -1;
            doneTick = hammer = spirals = volleys = 0;
            driveIndex = fxIndex = stroke = -1;
            spoolBase = spinAt - restStep;
            banks.Clear();
            owner.ClearTurn();
        }

        // 60분의 1초는 동작 키의 기준 단위다. 화면 갱신 횟수와 무관하게 같은 시각을 한 번만 통과한다.
        void AdvanceClock()
        {
            if (lastFrame == Time.frameCount)
                return;
            lastFrame = Time.frameCount;
            lastTick = nowTick;
            float dt = Time.deltaTime;
            if (dt <= 0)
                return;
            var current = banks[stroke];
            if (Supporting)
            {
                // 방패 효과가 나가는 동안 디딘 발을 유지하고, 앞선 타격의 반동만 서서히 푼다.
                float settle = 1 - Ramp(nowTick - current.hit, 6, 22);
                nowTick = Mathf.Min(nowTick + 60 * dt * settle, current.hit + 22);
                carry = 0;
                return;
            }

            float rate = owner.host.TravelRate;
            float speed = Returning ? BattlePace.After(rate, (nowTick - current.hit) / 60f) : BattlePace.Before(rate, (current.launch - nowTick) / 60f, dt);
            if (stroke > 0)
                speed = Mathf.Min(speed, BattlePace.After(rate, (nowTick - Reload(stroke)) / 60f));
            float end = nowTick + dt * 60 * speed + carry;
            // 낮은 프레임에서도 발동 자세와 접촉 자세를 최소 한 번씩 표시한다.
            float limit = Returning ? doneTick : nowTick < current.launch || Waiting ? current.launch : current.hit;
            nowTick = Mathf.Min(limit, end);
            if (limit - nowTick < .0005f)
                nowTick = limit;
            carry = Mathf.Clamp(end - nowTick, 0, 6);
            UpdatePhase();
        }

        void UpdatePhase()
        {
            var current = banks[stroke];
            beamPhase = Mathf.InverseLerp(Reload(stroke) + (stroke == 0 ? 5 : 6), current.launch, nowTick);
        }

        bool Crossed(float tick) => lastTick < tick && tick <= nowTick;
        internal bool ReadCurrent(float start, float head, float travel, out float elapsed)
        {
            AdvanceClock();
            elapsed = 0;
            var current = banks[stroke];
            if (!Waiting && (stroke > 0 || nowTick > current.launch))
                return false;
            float begin = Reload(stroke), warm = begin + (stroke == 0 ? 5 : 6);
            elapsed = nowTick < warm ? Map(nowTick, begin, warm, start, head) : head + travel * beamPhase;
            if (Waiting && nowTick >= current.launch)
                elapsed = head + travel + .0462f;
            return true;
        }

        internal void Ignite()
        {
            Waiting = false;
            var s = banks[stroke];
            s.goal = owner.point;
            banks[stroke] = s;
        }

        internal void Stop()
        {
            if (!Active)
                return;
            ClearMix();
            spinAt = angleClock;
            Active = Waiting = Supporting = false;
            Cue = null;
            banks.Clear();
            owner.current = owner.outgoing = -1;
        }

        internal void Clear()
        {
            Stop();
            haze.Clear();
            if (dustOutput)
                dustOutput.enabled = false;
            if (metalDraw)
                metalDraw.enabled = false;
            if (dialDraw)
                dialDraw.enabled = false;
        }

        // 현재 무기가 맞은 뒤에만 확정된 다음 장비와 표적을 읽는다.
        void Strike(int i)
        {
            var s = banks[i];
            owner.impacted = true;
            owner.Progress = 1;
            effects.Hit(SparkAt(i), kt.forward, false);
            owner.host.OnAttackImpacted();
            if (!Active)
                return;
            s.delay = 60 * owner.stop;
            banks[i] = s;
            Supporting = Cue && Cue.PassingEquipment;
            if (Supporting)
                priorFinished = false;
            if (Supporting || Cue && Cue.WindNext(owner))
            {
                owner.phase = 3;
                owner.duration = .1f;
                owner.age = 0;
            }
            else
                doneTick = s.hit + (s.near ? (s.clip == "Heavy" ? 55 : 48) : 32);
        }

        internal void Tick()
        {
            if (Supporting && (!Cue || !Cue.HasPendingStrike))
            {
                bool release = owner.Attacking;
                owner.ResetPose();
                if (release && owner.host)
                    owner.host.OnAttackFinished();
                return;
            }

            AdvanceClock();
            int i = stroke;
            var st = banks[i];
            int visual = i;
            if (i > 0 && nowTick - Reload(i) <= (banks[i - 1].kind == Shot ? 6 : 10))
                visual = i - 1;
            if (!Waiting && !Supporting && !Returning)
            {
                float f = ActionFrame(i);
                owner.phase = st.kind == Blade ? 2 : 1;
                owner.age = (nowTick - Reload(i)) / 60f;
                owner.duration = (st.hit - Reload(i) + 12) / 60f;
                owner.frame = f;
                owner.Progress = C(f / (st.kind == Blade ? 35 : st.kind == Shot ? 39 : 28));
            }

            SizeStride(i);
            Body(i);
            LoadShoulders(i);
            KeepArm(i);
            if (!priorFinished && nowTick >= (Supporting ? st.hit : Reload(i)) + 6)
            {
                priorFinished = true;
                owner.move = Move.Idle;
                owner.host.OnAttackFinished();
            }

            if (!Waiting && !Supporting && !Returning && nowTick >= st.hit)
                Strike(i);
            if (!Active)
                return;
            EscapementSound(i);
            NativeFx(visual);
            Design(i);
            RenderMist();
            if (Returning && nowTick >= doneTick)
            {
                Stop();
                owner.ResetPose();
                owner.host.OnAttackFinished();
            }
        }
    }
}
