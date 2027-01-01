using System;
using System.Collections;
using UnityEngine;
using static UnityEngine.Mathf;

namespace OZGL4.Monsters
{
    public sealed partial class BernKnight
    {
        internal bool Pending => stage && view && battle is { Finished: false } && battle.Encounter?.Boss?.Round != Turn;
        internal bool ShiftPending => !Awakened && battle.Encounter.IsSecondPhase(0);
        bool still, summoning, swapping, touched, continuous, continuation;
        float seconds, duration, hitAt;
        MonsterActionResolver.Step ticket;
        BossCompanion spirit;
        Action impact;

        static float Fade(float a, float b, float x) => SmoothStep(0, 1, InverseLerp(a, b, x));
        static float Span(float a, float b, float c, float d, float x) => Fade(a,b,x) * (1 - Fade(c,d,x));

        internal IEnumerator Change(bool reduce, Action<bool> shift)
        {
            still = reduce;
            bool first = ShiftPending;
            if (first)
            {
                Awakened = Changing = true;
                ShiftAge = 0;
                shift(true);
                while (view && !battle.Finished && ShiftAge < (still ? .12f : 4.28f))
                {
                    yield return null;
                    ShiftAge += Time.deltaTime;
                }
                Changing = false;
                shift(false);
                if (procession) procession.Finish();
                if (view && !battle.Finished && !still && procession && battle.Encounter.Boss.Move != BossMove.Rally)
                {
                    ShowOrder();
                    stage.RevealCompanions();
                    continuation = false;
                    carried = priorGuard = null;
                    carryOffset = Vector3.zero;
                    Sign = Order.Left.IsEcho() ? ("잔영", Order.Left.Name()) : default;
                    float linger = .472f;
                    while (view && !battle.Finished && linger > 0)
                    {
                        yield return null;
                        linger -= Time.deltaTime * stage.ActionSpeed;
                    }
                    Sign = default;
                    yield break;
                }
            }
            if (!view || battle.Finished) yield break;
            priorGuard = Guard;
            var next = battle.Encounter.Boss;
            summoning = next.Move == BossMove.Rally && next.Wave == 1;
            bool echo = next.Left.IsEcho() && !next.DelayedLance;
            duration = still ? .095f : summoning ? 2.53f : echo ? .86f : next.Wave == 2 ? .08f : .61f;
            seconds = 0;
            Sign = summoning ? ("소환", next.Move.Name()) : echo ? ("잔영", next.Left.Name()) : default;
            if (summoning)
            {
                foley?.Play(BernCue.Muster);
                if (!still)
                {
                    BeginOath();
                    LoadOathSounds();
                    foley?.Accent(toll);
                }
            }
            swapping = true;
            bool switched = false;
            while (view && !battle.Finished && seconds < duration)
            {
                if (!switched && seconds >= duration * .36f)
                {
                    CallArm(next, echo);
                    ShowOrder();
                    stage.RevealCompanions();
                    switched = true;
                }
                yield return null;
                float step = Time.deltaTime * stage.ActionSpeed;
                seconds += SwapStep(Time.deltaTime, step);
            }
            if (view && !battle.Finished && !switched)
            {
                ShowOrder();
                stage.RevealCompanions();
            }
            Sign = default;
            swapping = summoning = false;
            continuation = false;
            carried = priorGuard = null;
            carryOffset = Vector3.zero;
        }

        internal IEnumerator Perform(MonsterUnit unit, MonsterActionResolver.Step step, bool chain, bool reduce, Action contact)
        {
            still = reduce;
            continuous = chain;
            if (!continuation || still) carried = null;
            spirit = step.Ally.IsArm() ? unit.GetComponent<BossCompanion>() : null;
            if (spirit) TakeSpirit();
            if (Gathering && !still) BeginOath();
            ticket = step;
            impact = contact;
            PrepareMagic();
            seconds = 0;
            touched = false;
            resistance = 0;
            (duration, hitAt) = step.Blow switch
            {
                BernBlow.Cut => (chain ? .972f : 1.428f, .687f),
                BernBlow.ReturnCut => (chain ? .609f : 1.048f, .333f),
                BernBlow.Charge => (1.659f, .79f),
                BernBlow.Thrust => (1.306f, .602f),
                BernBlow.Cleave => (2.031f, 1.057f),
                BernBlow.Rumble => (2.069f, 1.059f + GroundTravel),
                BernBlow.Ignition => (1.74f, 1.175f),
                BernBlow.Bash => (1.284f, .481f),
                BernBlow.ThinBlade or BernBlow.Flare => (1.179f, .423f),
                BernBlow.Plunge when !spirit => (1.49f, .943f),
                BernBlow.Plunge or BernBlow.Spear => (1.22f, .67f),
                BernBlow.Restore => (1.36f, .851f),
                BernBlow.Aim => (.64f, .35f),
                _ => (.71f, .38f)
            };
            if (spirit)
            {
                (duration, hitAt) = step.Blow switch
                {
                    BernBlow.Cut when chain => (.613f, .391f),
                    BernBlow.Cut => (.847f, .391f),
                    BernBlow.ReturnCut => (.735f, .264f),
                    BernBlow.Thrust => (.904f, .469f),
                    BernBlow.Plunge when FinalStroke => (4.89f, 3.03f),
                    BernBlow.Plunge => (1.417f, .751f),
                    _ => (duration, hitAt)
                };
            }
            if (still) (duration, hitAt) = (.29f, .123f);
            PrepareSound();
            Sign = Caption(step);
            try
            {
                while (view && ticket == step && seconds < duration) yield return null;
            }
            finally
            {
                if (spirit)
                {
                    if (!chain || seconds < duration) spirit.Wield(false);
                    spirit.Queued = chain;
                }
                Sign = default;
                spirit = null;
                impact = null;
                Extinguish();
                ticket = null;
                continuation = chain;
            }
        }

        // 모험가의 피격 정지와 같은 순간에 베른만 짧게 힘을 받는다.
        // 판정과 불꽃, 카메라, UI는 멈추지 않는다. 반격 중이거나 일시 정지한 시간도 소모하지 않는다.
        float resistance;
        float ImpactTime()
        {
            if (still || !ticket.Strike) return 0;
            float weight = ticket.Blow switch
            {
                BernBlow.Cleave => .084f,
                BernBlow.Plunge => FinalStroke ? .124f : spirit ? .077f : 0,
                BernBlow.Charge => .058f,
                BernBlow.Bash => .067f,
                BernBlow.Thrust => .042f,
                BernBlow.Spear => .054f,
                BernBlow.Cut => .031f,
                BernBlow.ReturnCut => .048f,
                _ => 0
            };
            if (weight == 0) return 0;
            if (ticket.FullyBlocked) return Min(.072f, weight + .018f);
            return weight;
        }

        // 낮은 프레임에서 추가 배속으로 칼이 반대편까지 건너뛰는 구간만 나눈다.
        // 평속과 투사체 비행, 명중 전후의 공통 보호 시간은 그대로 둔다.
        float SwapStep(float dt, float step)
        {
            if (still || summoning || duration < .2f || step <= .042f) return step;
            float raised = seconds / duration;
            if (raised < .27f)
            {
                float limit = Equipped switch
                {
                    BernArm.Greatsword => .042f,
                    BernArm.Sword => .062f,
                    BernArm.Staff => .071f,
                    _ => .083f
                };
                return Min(step, Max(dt, limit));
            }
            if (Equipped == BernArm.Greatsword && raised < .82f && seconds + step > .55f * duration)
                return Min(step, Max(dt, .072f));
            return step;
        }

        float WeaponStep(float dt, float step)
        {
            if (FinalStroke && seconds < hitAt && seconds+step > hitAt-.231f)
                return Min(step,Max(dt,.036f));
            if (still || spirit || step <= .044f) return step;
            float end = seconds + step;
            float limit = ticket.Blow switch
            {
                BernBlow.Cut when seconds < .174f || (seconds < .639f && end > .46f) ||
                    (seconds < 1.125f && end > .891f) => .06f,
                BernBlow.ReturnCut when seconds < .265f => .044f,
                BernBlow.ReturnCut when seconds < .755f => .069f,
                BernBlow.Cleave or BernBlow.Rumble when seconds < .227f && end > .12f => .062f,
                BernBlow.Cleave or BernBlow.Rumble when seconds < 1.046f && end > .899f => .05f,
                BernBlow.Ignition when seconds < .84f && end > .719f => .051f,
                BernBlow.Thrust when seconds < .356f && end > .265f => .093f,
                _ => step
            };
            return Min(step, Max(dt, limit));
        }

        void AdvanceStrike()
        {
            float dt = Time.deltaTime;
            if (resistance > 0)
            {
                float lag = Min(dt, resistance);
                resistance -= lag;
                dt -= lag * .88f;
            }
            // 발사 자세를 한 프레임 보여 준 뒤, 투사체가 날아가는 동안에는 추가 배속을 풀어 둔다.
            float mark = WeaponMoment;
            float until = seconds < mark ? mark : hitAt;
            float advance = seconds >= mark && seconds < hitAt ? dt : stage.MotionStep(until - seconds, dt);
            float next = Min(seconds + WeaponStep(dt, advance), duration);
            seconds = seconds < until && next >= until ? until : next;
            SwingSound();
        }

        // 네 자루의 순서는 화면의 좌우 위치와 다르다. 실제 행동 순서대로 확인한다.
        internal BossAlly LeadingWeapon()
        {
            if (!stage || !view || view.Dying || battle == null || Changing) return BossAlly.None;
            if (ticket != null) return ticket.Ally;
            var queued = stage.QueuedWeapon;
            if (queued.IsArm()) return queued;

            var room = battle.Encounter;
            if (battle.Finished || room?.Boss == null || room.Boss != Order || !Order.Bern) return BossAlly.None;
            var main = room.Condition(0);
            if (main.SkipAction || Order.AfterBurn(0, room.UnitAt(0).CurrentHp, main) <= 0) return BossAlly.None;
            // 잔영은 주인의 공격을 따라온다. 집결 때는 네 기사가 각자 행동한다.
            int end = Order.Move == BossMove.Rally ? 4 : 1;
            for (int slot = 1; slot <= end; slot++)
            {
                if (!Order.Alive(slot)) continue;
                var actor = room.UnitAt(slot);
                if (!actor || actor.IsDead) continue;
                var state = room.Condition(slot);
                if (state.SkipAction || Order.AfterBurn(slot, actor.CurrentHp, state) <= 0) continue;
                // 조준과 치유도 행동이다. 아직 베기를 기억하지 못한 장검은 기다린다.
                if (Order.Contact(slot, 0, main, 0).Blow != BernBlow.Wait) return Order.Role(slot);
            }
            return BossAlly.None;
        }

        int hailed;

        // 경고가 끝나고 무기를 실제로 휘두르는 동안에만 처음 한 번 이름을 부른다.
        (string tag, string name) Caption(MonsterActionResolver.Step hit)
        {
            if (FinalStroke) return ("최후의 서약", "브람, 성문을 열어라.");
            if (hit.Ally.IsArm())
                return (hit.Blow switch
                {
                    BernBlow.Aim => "조준", BernBlow.Restore => "회복", _ => "공격"
                }, hit.Ally.Name());
            if (!still && hit.Move == BossMove.Muster && hit.Blow == BernBlow.Wait)
                return ("저지", "베른… 응답이 없다.");
            int mask = 1 << (int)Equipped;
            if (!still && !Awakened && (hailed & mask) == 0)
            {
                var call = hit.Blow switch
                {
                    BernBlow.Cut => "에단, 선두에 서라.",
                    BernBlow.Charge => "로트, 방패를 올려.",
                    BernBlow.Cleave => "브람, 성문을 열어라.",
                    BernBlow.Ignition => "이네, 불을 밝혀라.",
                    _ => null
                };
                if (call != null)
                {
                    hailed |= mask;
                    return (hit.Move.Name(), call);
                }
            }
            return hit.Blow switch
            {
                BernBlow.Wait => ("저지", hit.Move.Name()),
                BernBlow.Thrust => ("약화", "짧은 찌르기"),
                BernBlow.Rumble => ("약화", "충격파"),
                BernBlow.Bash => ("연계", "방패 밀치기"),
                BernBlow.ThinBlade => ("연계", "두 번째 칼날"),
                BernBlow.Flare => ("연계", "낙인 폭발"),
                BernBlow.ReturnCut => ("연계", "되돌려 베기"),
                _ => ("발동", hit.Move.Name())
            };
        }

        AnimationClip priorGuard, carried;
        float carryTime;
        Vector3 carryOffset;

        internal void Pose(bool pause, bool quiet)
        {
            PoseActor(pause, quiet);
            if (oath != null) DisplayOath(pause, quiet);
        }

        void PoseActor(bool pause, bool quiet)
        {
            if (!view || !stage || view.Dying)
            {
                SettleLight();
                ClearBonds();
                return;
            }
            Listen();
            if (impactFlame && !pause) impactFlame.Advance(Time.deltaTime * Min(stage.ActionSpeed, 1.83f));
            if (closeUp is GameLab.UI.BossShot.Intro or GameLab.UI.BossShot.Triumph && vow && !view.IsGroggy && !view.Reacting)
            {
                StageVow();
                return;
            }
            if (view.IsGroggy || view.Reacting)
            {
                if (view.Reacting && !view.IsGroggy) Brace();
                Dress(quiet);
                return;
            }
            if (ticket != null)
            {
                if (!pause) AdvanceStrike();
                if (spirit)
                {
                    if (FinalStroke) StrikeTogether();
                    else
                    {
                        if (!still)
                        {
                            AttackArm();
                            LeadGuard();
                        }
                        Rest(quiet);
                    }
                }
                else AttackPose();
                Dress(quiet);
                ShapeMagic(quiet);
                if (!pause && !quiet) TraceEdge();
                if (seconds >= hitAt && !touched && !pause)
                {
                    touched = true;
                    resistance = ImpactTime();
                    ContactSound();
                    ContactLight(quiet);
                    impact?.Invoke();
                }
                return;
            }
            if (Changing && !still && procession)
            {
                ShiftPose();
                DressShift();
                return;
            }
            if (Changing && !still) ShiftPose();
            else if (swapping && !still) ChangePose();
            else if (continuation && carried)
                view.SamplePresentation(null, 0, 0, carried, carryTime, 1, carryOffset);
            else Rest(quiet);
            Dress(quiet);
        }

        void ChangePose()
        {
            float t = seconds / duration;
            if (duration < .2f || !priorGuard)
            {
                Rest(still);
                return;
            }
            if (summoning)
            {
                Blend(priorGuard, Loop(priorGuard), invocation, Min(1, t * 1.39f) * invocation.length,
                    Fade(0, .28f, t), Vector3.zero);
                if (t > .72f)
                    Blend(invocation, invocation.length - .001f, sustain, Loop(sustain), Fade(.72f, 1, t), Vector3.zero);
                return;
            }
            if (t < .36f)
                Blend(priorGuard, Loop(priorGuard), salute, Lerp(.31f, .84f, t / .36f), Fade(0, .36f, t), Vector3.zero);
            else
                Blend(salute, Lerp(.84f, 1.26f, (t - .36f) / .64f), Guard, Loop(Guard), Fade(.365f, .944f, t), Vector3.zero);
        }

        void ShiftPose()
        {
            if (ShiftAge < 1.3f)
                Blend(Guard, Loop(Guard), invocation, Min(invocation.length - .001f, ShiftAge * .91f),
                    Fade(0, .442f, ShiftAge), Vector3.zero);
            else if (ShiftAge < 2.325f)
                Blend(invocation, invocation.length - .001f, sustain, Repeat(ShiftAge - 1.3f, sustain.length),
                    Fade(1.3f, 1.58f, ShiftAge), Vector3.zero);
            else
                Blend(ShiftAge < 3.4f ? sustain : guards[(int)Successor], ShiftAge < 3.4f ?
                    Repeat(ShiftAge - 1.3f, sustain.length) : Loop(guards[(int)Successor]),
                    command, Edict(CommandAt(ShiftAge), Min(1.656f, command.length - .001f), false),
                    Span(2.325f, 2.682f, 3.676f, 4.259f, ShiftAge), Vector3.zero);
        }

        // 고개를 돌리고 새 무기를 받는 두 순간에 원본 자세를 더 오래 남긴다.
        static float CommandAt(float t)
        {
            if (t < 2.653f) return .119f * Pace(InverseLerp(2.325f, 2.653f, t), 1.4f, .803f);
            if (t < 2.872f) return Lerp(.119f, .192f, Pace(InverseLerp(2.653f, 2.872f, t), .88f, 1.33f));
            if (t < 3.27f) return Lerp(.192f, .399f, Pace(InverseLerp(2.872f, 3.27f, t), .85f, .792f));
            if (t < 3.491f) return Lerp(.399f, .464f, Pace(InverseLerp(3.27f, 3.491f, t), 1.39f, 1.389f));
            return Lerp(.464f, 1, Pace(InverseLerp(3.491f, 4.28f, t), .608f, 1.16f));
        }

        void Blend(AnimationClip from, float time, AnimationClip to, float at, float weight, Vector3 offset)
        {
            if (from == to)
            {
                at = Lerp(time, at, weight);
                from = null;
                weight = 1;
            }
            view.SamplePresentation(from, time, from ? 1 : 0, to, at, weight, offset);
        }

        // 불씨를 끌어모을 때 지팡이가 목깃과 혼불을 통과하지 않게 어깨를 연다.
        // 발사 자세에서는 원래의 지팡이 끝과 손 위치가 그대로 맞아야 한다.
        void RaiseStaff(float t)
        {
            float lift = Span(.23f, .63f, .976f, 1.42f, t);
            if (lift <= 0) return;
            var hand = weapons[(int)BernArm.Staff].transform.parent.parent;
            var shoulder = hand.parent.parent;
            Vector3 axis = view.Model.transform.TransformDirection(.46f, .48f, -.75f);
            shoulder.rotation = Quaternion.AngleAxis(35 * lift, axis) * shoulder.rotation;
            hand.rotation = Quaternion.AngleAxis(16 * lift, axis) * hand.rotation;
        }

        void CastSpell(bool doused, bool rain)
        {
            float p = seconds / duration;
            var guard = Guard;
            if (still)
            {
                Blend(guard, Loop(guard, true), gatherFire, .58f, .119f * Span(0, .41f, .53f, 1, p), Vector3.zero);
                return;
            }
            if (doused)
            {
                Blend(guard, Loop(guard), invocation, .32f + .51f * p, Span(0, .36f, .49f, 1, p), Vector3.zero);
                return;
            }
            // 손을 거둬 혼불을 모은 뒤 지팡이가 정면을 가리킬 때까지 발사를 늦춘다.
            // 시전 클립의 0.251초가 실제 발사 프레임이다.
            float hold = rain ? .39f : .465f;
            // 회전이 빠른 지팡이 끝이 손보다 먼저 튀지 않도록 들어 올리는 구간에서 두 동작을 잇는다.
            float release = rain ? .565f : LaunchTime - .248f;
            if (seconds < hold)
                Blend(guard, Loop(guard), gatherFire, Lerp(.04f, 1.077f, seconds / hold), Fade(0, .261f, seconds), Vector3.zero);
            else if (seconds < release)
                Blend(gatherFire, 1.077f, kindle, (seconds - hold) * 1.36f, Fade(hold, hold + .173f, seconds), Vector3.zero);
            else
            {
                float point = rain ? .792f : LaunchTime;
                float at = seconds <= point
                    ? Lerp(.007f, .251f, Pace(InverseLerp(release, point, seconds), 1.26f, 1.18f))
                    : Lerp(.251f, 1.54f, InverseLerp(point, duration, seconds));
                Blend(at < .48f ? kindle : guard, at < .48f ? (seconds - hold) * 1.36f : Loop(guard),
                    strikes[(int)BernBlow.Ignition], at, Span(release, release + .177f, duration - .31f, duration, seconds), Vector3.zero);
            }
            RaiseStaff(seconds / hold);
        }
    }
}
