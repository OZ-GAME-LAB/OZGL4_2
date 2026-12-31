using UnityEngine;
using static UnityEngine.Mathf;

namespace OZGL4.Monsters
{
    public sealed partial class BernKnight
    {
        // 오른발을 딛는 시각과 실제로 날이 닿는 프레임은 클립마다 다르다.
        // reach는 리그 기준 거리, 나머지는 원본 클립과 연출의 초 단위다.
        static (float reach, float contact, float start, float landing) Stroke(BernBlow blow) => blow switch
        {
            BernBlow.Cut => (1.41f, .2133f, .26f, .48f),
            BernBlow.ReturnCut => (1.41f, .2083f, .024f, .379f),
            BernBlow.Charge => (.983f, .6915f, .142f, 1.56f),
            BernBlow.Thrust => (1.821f, .6333f, .108f, 1.096f),
            BernBlow.Cleave => (2.066f, .8417f, .035f, 2.595f),
            BernBlow.Rumble => (3.27f, .8611f, .035f, 2.735f),
            BernBlow.Bash => (.983f, .6915f, .012f, 1.315f),
            BernBlow.ThinBlade => (2.02f, .2133f, .025f, .48f),
            BernBlow.Flare => (.982f, .735f, .025f, 1.39f),
            _ => (0, .45f, 0, 1)
        };

        // 양 끝의 재생 속도를 지정한다. 접촉 전후에 프레임을 건너뛰는 장검과 대검에 사용한다.
        static float Pace(float t, float entry, float finish)
            => t + t * (1 - t) * ((entry - 1) * (1 - t) + (1 - finish) * t);

        // 낙인과 2페이즈 소환은 같은 동작이다. 손이 꺾이는 원본 0.55~0.64초를
        // 여러 프레임에 걸쳐 재생하고 두 연출 모두 원래 시각에 끝낸다.
        static float Edict(float t, float end, bool chain)
        {
            float raise = chain ? .436f : .301f;
            float lower = chain ? .875f : .432f;
            if (t < raise) return .546f * Pace(t / raise, 1.136f, chain ? .282f : .655f);
            if (t < lower)
                return Lerp(.546f, .639f, Pace(InverseLerp(raise, lower, t), 1.63f, 1.716f));
            return Lerp(.639f, end, Pace(InverseLerp(lower, 1, t), chain ? .477f : .689f, 1));
        }

        float ReadStroke(BernBlow blow, float start, float contact, float end, float strikeAt)
        {
            if (seconds <= strikeAt)
            {
                float t = InverseLerp(Min(start, strikeAt * .66f), strikeAt, seconds);
                if (blow == BernBlow.Flare) return Edict(t, contact, true);
                if (blow == BernBlow.Rumble)
                {
                    // 대검을 어깨 뒤로 넘기는 구간은 팔꿈치가 빠르게 꺾인다.
                    // 그 앞뒤의 예비 동작에서 시간을 나눠 쓴다.
                    if (t < .303f) return .309f * Pace(t / .303f, .94f, .717f);
                    if (t < .475f) return Lerp(.309f, .405f, Pace(InverseLerp(.303f, .475f, t), 1.31f, .674f));
                    if (t < .605f) return Lerp(.405f, .457f, Pace(InverseLerp(.475f, .605f, t), .94f, 1.57f));
                    return Lerp(.457f, contact, Pace(InverseLerp(.605f, 1, t), .615f, .305f));
                }
                if (blow == BernBlow.Thrust)
                {
                    if (t < .616f) return .401f * Pace(t / .616f, 1.03f, .80f);
                    if (t < .854f) return Lerp(.401f, .506f, Pace(InverseLerp(.616f, .854f, t), 1.18f, 1.29f));
                    return Lerp(.506f, contact, Pace(InverseLerp(.854f, 1, t), .65f, .891f));
                }
                return contact * (blow switch
                {
                    BernBlow.Cleave => Pace(t, .84f, .22f),
                    BernBlow.Cut => Pace(t, 1.2f, .76f),
                    BernBlow.ReturnCut => Pace(t, 1.02f, .46f),
                    BernBlow.ThinBlade => Pace(t, 1.13f, .58f),
                    _ => t
                });
            }
            float after = InverseLerp(strikeAt, duration, seconds);
            if (ticket.FullyBlocked && blow == BernBlow.Cut)
                return Lerp(contact, .124f, Fade(.02f, .36f, after));
            float follow = blow switch
            {
                BernBlow.Cut or BernBlow.ReturnCut or BernBlow.ThinBlade =>
                    Pace(after, Min(1.56f, .393f * (duration - strikeAt) / (end - contact)), .53f),
                BernBlow.Cleave or BernBlow.Rumble => Pace(after, .267f, 1.64f),
                BernBlow.Charge or BernBlow.Bash => Pace(after, .16f, 1.24f),
                BernBlow.Flare => Pace(after, .84f, .61f),
                _ => Pace(after, 1.44f, .53f)
            };
            return Lerp(contact, end, follow);
        }

        float Drive(BernBlow blow, float strikeAt)
        {
            // 창을 겨눌 때에는 아직 거리를 남기고, 방패 돌진과 찌르기는 마지막 발에 실린다.
            if (blow == BernBlow.Thrust)
                return .57f * Fade(.063f, strikeAt - .178f, seconds) + .43f * Fade(strikeAt - .254f, strikeAt, seconds);
            if (blow == BernBlow.Charge)
                return .69f * Fade(.052f, strikeAt - .173f, seconds) + .31f * Fade(strikeAt - .256f, strikeAt - .009f, seconds);
            if (blow is BernBlow.Cleave or BernBlow.Rumble) return Fade(.163f, strikeAt - .058f, seconds);
            return Fade(.036f, strikeAt - .021f, seconds);
        }

        float FlightHeight(BernBlow blow, float at, float strikeAt)
        {
            if (blow is BernBlow.Cleave or BernBlow.Rumble)
            {
                bool high = blow == BernBlow.Cleave;
                float arc = InverseLerp(high ? .177f : .313f, strikeAt - .014f, seconds);
                return (high ? .91f : .341f) * 4 * arc * (1 - arc);
            }
            if (blow == BernBlow.Cut) return .11f * Span(.018f, .10f, .125f, .199f, at);
            // 역베기는 뒤에 남아 있던 오른발이 왼발을 지나며 앞으로 나온다.
            if (blow == BernBlow.ReturnCut) return .058f * Span(.114f, .212f, .237f, strikeAt - .008f, seconds);
            if (blow == BernBlow.ThinBlade) return .084f * Span(.022f, .076f, .114f, .196f, seconds);
            if (blow == BernBlow.Thrust)
                return .078f * Span(.022f, .094f, .164f, .242f, seconds) +
                       .091f * Span(.264f, .368f, .427f, strikeAt - .012f, seconds);
            if (blow == BernBlow.Charge)
                return .058f * Span(.021f, .093f, .15f, .212f, seconds) +
                       .071f * Span(.236f, .319f, .362f, .432f, seconds) +
                       .12f * Span(.433f, .516f, .581f, strikeAt - .033f, seconds);
            return 0;
        }

        void AttackPose()
        {
            var blow = ticket.Blow;
            if (blow is BernBlow.Ignition or BernBlow.Wait or BernBlow.Plunge)
            {
                CastSpell(blow == BernBlow.Wait, blow == BernBlow.Plunge);
                return;
            }
            var clip = strikes[(int)blow];
            if (!clip) { Rest(still); return; }
            var (reach, contact, start, landing) = Stroke(blow);
            var guard = Guard;
            if (still)
            {
                // 모션 줄이기에서는 타격 자세를 살짝 취한다. 전진과 후퇴, 무기의 큰 회전을 생략한다.
                float accent = .125f * Span(0, hitAt, hitAt + .024f, duration, seconds);
                Blend(guard, Loop(guard, true), clip, contact, accent, Vector3.zero);
                return;
            }
            bool heavy = blow is BernBlow.Cleave or BernBlow.Rumble;
            float size = view.Model.transform.lossyScale.y;
            Vector3 delta = Vector3.ProjectOnPlane(Recipient - transform.position, Vector3.up);
            float distance = Max(0, delta.magnitude - reach * size);
            float strikeAt = WeaponMoment;
            float settle = hitAt + (duration - hitAt) * (heavy ? .316f : .26f);
            float exit = continuous ? 0 : Fade(.083f, .858f, InverseLerp(settle, duration, seconds));
            float at = ReadStroke(blow, start, contact, landing, strikeAt);
            Vector3 strideEnd = delta.normalized * distance;
            var step = continuation ? Vector3.Lerp(carryOffset, strideEnd, Fade(0, strikeAt, seconds))
                                    : strideEnd * Drive(blow, strikeAt);
            step.y += FlightHeight(blow, at, strikeAt) * size;
            step *= 1 - exit;
            if (ticket.FullyBlocked && seconds > hitAt)
            {
                float recoil = blow == BernBlow.Cut ? .29f : .155f;
                step -= delta.normalized * (recoil * Span(hitAt, hitAt + .117f, settle, duration, seconds));
            }

            // 장검을 등 뒤로 넘기기 전에 달리기에서 베기로 넘어간다.
            // 두 동작의 오른팔이 반대로 향하는 프레임끼리 섞이면 팔꿈치가 튄다.
            if (blow is BernBlow.Cut or BernBlow.Charge or BernBlow.Thrust) start = .21f;
            float roll = Fade(start, Min(strikeAt * .72f, start + .21f), seconds);
            if (continuation && seconds < strikeAt && carried)
            {
                float handoff = blow switch
                {
                    BernBlow.Bash => .265f,
                    BernBlow.ThinBlade or BernBlow.Flare => .195f,
                    _ => .16f
                };
                Blend(carried, carryTime, clip, at, Fade(0, Min(strikeAt * .63f, handoff), seconds), step);
            }
            else if (seconds < strikeAt && !heavy && !continuation)
            {
                float lead = blow == BernBlow.Charge ? .168f : .104f;
                float stride = Repeat(lead + step.magnitude / (size * 3.26f) * view.Move.length, view.Move.length);
                float run = Pace(Clamp01(seconds / start), blow == BernBlow.Charge ? .66f : 1f, .59f);
                if (seconds < start) Blend(guard, Loop(guard), view.Move, stride, run, step);
                else Blend(view.Move, stride, clip, at, roll, step);
            }
            else if (!continuous && seconds > settle)
                Retreat(clip, at, guard, step, settle, size);
            else Blend(guard, Loop(guard), clip, at, roll, step);

            Press(blow, seconds - strikeAt);
            if (continuous && seconds >= duration)
            {
                carried = clip;
                carryTime = at;
                carryOffset = step;
            }
        }

        AnimationClip Withdraw
        {
            get
            {
                int slot = (int)Equipped;
                return retreats != null && slot >= 0 && slot < retreats.Length ? retreats[slot] : null;
            }
        }

        void Retreat(AnimationClip clip, float at, AnimationClip guard, Vector3 step, float settle, float size)
        {
            float t = InverseLerp(settle, duration, seconds);
            var back = Withdraw;
            if (!back)
            {
                Blend(clip, at, guard, Loop(guard), Fade(0, 1, t), step);
                return;
            }

            // 무릎을 접고 뒷발을 뗀 뒤에만 떠오른다. 발이 닿으면 앞으로 쏠렸다가 제 자세로 돌아온다.
            float air = InverseLerp(.083f, .855f, t);
            float lift = Equipped == BernArm.Greatsword ? .332f : Equipped == BernArm.Sword ? .424f : .385f;
            step.y += 4 * air * (1 - air) * lift * size;
            float clock = t < .146f ? Lerp(.083f, .215f, t / .146f) :
                t < .719f ? Lerp(.215f, .547f, InverseLerp(.146f, .719f, t)) :
                Lerp(.547f, .79f, InverseLerp(.719f, 1, t));
            if (t < .55f)
            {
                bool sword = Equipped == BernArm.Sword;
                float fold = Fade(0, sword ? .518f : .354f, t);
                Blend(clip, at, back, clock, fold, step);
                if (sword) RecoverSword(t / .518f);
            }
            else Blend(back, clock, guard, Loop(guard), Fade(.585f, .941f, t), step);
        }

        // 방패 돌진과 베기를 마칠 때 손목 두 자세가 반 바퀴 가까이 벌어진다.
        // 칼자루를 세우는 중간 자세를 거치면 손등이 뒤집히지 않고 검이 어깨 쪽으로 빠진다.
        void RecoverSword(float t)
        {
            if (t <= 0 || t >= 1) return;
            var hand = weapons[(int)BernArm.Sword].transform.parent.parent;
            var upright = new Quaternion(-1, -.19f, -.25f, .19f).normalized;
            var grip = Quaternion.AngleAxis((.5f - t) * 185, Vector3.right) * upright;
            hand.localRotation = Quaternion.Slerp(hand.localRotation, grip, Span(0, .316f, .726f, 1, t));

            float blend = SmoothStep(0, 1, t);
            Vector3 ray = Tip.position - hand.position;
            Vector3 raised = Vector3.Slerp(ray.normalized, Vector3.up, 1.76f * blend * (1 - blend));
            hand.rotation = Quaternion.FromToRotation(ray, raised) * hand.rotation;
        }

        // 짧게 찌를 때는 왼팔을 뒤로 연다. 방패를 손에서 떼지 않고 팔 길이를 보존한다.
        void OpenShield(Transform tr, float t)
        {
            float open = Span(-.222f, -.098f, .139f, .332f, t);
            if (open <= 0) return;
            var elbow = shieldHand.parent;
            var shoulder = elbow.parent;
            Vector3 a = shoulder.position, b = elbow.position, c = shieldHand.position;
            var rot = shieldHand.rotation;
            float u = (b - a).magnitude, v = (c - b).magnitude;
            if (Min(u, v) < .001f) return;
            Vector3 away = tr.rotation * new Vector3(-.179f, -.213f, -.21f) * tr.lossyScale.y;
            Vector3 path = Vector3.Lerp(c - a, away, open);
            float d = Clamp(path.magnitude, Abs(u - v) + .001f, u + v - .001f);
            if (path.sqrMagnitude < .00001f) return;
            var axis = path.normalized;
            float near = (u*u - v*v + d*d) / (2*d);
            float bend = Sqrt(Max(.000001f, u*u - near*near));
            var aim = Vector3.Lerp((b - a).normalized, -tr.forward * .844f - tr.right * .62f, open);
            var pole = Vector3.ProjectOnPlane(aim, axis).normalized;
            if (pole.sqrMagnitude < .001f) pole = Vector3.Cross(axis, tr.up).normalized;
            var arm = axis * near + pole * bend;
            shoulder.rotation = Quaternion.FromToRotation(b - a, arm) * shoulder.rotation;
            elbow.rotation = Quaternion.FromToRotation(shieldHand.position - elbow.position, axis * d - arm) * elbow.rotation;
            shieldHand.rotation = rot;
        }

        // 휘두르는 방향은 원본에서 가져온다. 손을 목표에 고정하면 베기가 중간에 멈추므로
        // 시연에서 측정한 각도만 손목에 더하고, 빠져나올 때는 원래 관절 회전으로 돌린다.
        void Press(BernBlow blow, float t)
        {
            var tr = view.Model.transform;
            float weight = Span(-.178f, -.024f, .039f, .184f, t);
            if (blow is BernBlow.Charge or BernBlow.Bash)
            {
                chest.rotation = Quaternion.AngleAxis(9 * weight, tr.right) * chest.rotation;
                var upper = shieldHand.parent.parent;
                upper.rotation = Quaternion.AngleAxis(17 * weight, tr.right) * upper.rotation;
                return;
            }
            float bend = blow switch
            {
                BernBlow.Cut or BernBlow.ReturnCut or BernBlow.ThinBlade => 9.5f,
                BernBlow.Thrust => 8,
                _ => 0
            };
            if (bend > 0) chest.rotation = Quaternion.AngleAxis(bend * weight, tr.right) * chest.rotation;

            if (blow == BernBlow.Thrust) OpenShield(tr, t);

            // 양손 무기는 손잡이가 비틀리지 않도록 장갑 한 마디 이내에서만 보정한다.
            Vector3 correction = blow switch
            {
                BernBlow.Cut => new Vector3(21.73f, -5.27f, 7.43f),
                BernBlow.ReturnCut => new Vector3(7.99f, 8.73f, 3.84f),
                BernBlow.Thrust => new Vector3(13.59f, 1.27f, .32f),
                BernBlow.Cleave => new Vector3(.62f, -4.12f, -.75f),
                BernBlow.ThinBlade => new Vector3(14.01f, 4.66f, 5.58f),
                _ => Vector3.zero
            };
            var wrist = weapons[(int)Equipped].transform.parent.parent;
            if (correction.sqrMagnitude > 0 && weight > 0)
                wrist.rotation = Quaternion.AngleAxis(weight * correction.magnitude, tr.rotation * correction.normalized) * wrist.rotation;
            if (blow is BernBlow.ReturnCut or BernBlow.Rumble or BernBlow.Cleave)
            {
                // 역베기 직전과 충격파를 낸 직후에는 지면에 칼끝이 잠기기 쉽다.
                float limit = stage.AdventurerHome.y + .041f;
                Vector3 ray = Tip.position - wrist.position;
                if (Tip.position.y < limit && ray.sqrMagnitude > .01f)
                {
                    float pitch = Asin(Clamp((limit - wrist.position.y) / ray.magnitude, -1, 1)) - Asin(Clamp(ray.normalized.y, -1, 1));
                    wrist.rotation = Quaternion.AngleAxis(Min(16, Rad2Deg * pitch), Vector3.Cross(ray, Vector3.up)) * wrist.rotation;
                }
            }
        }
    }
}
