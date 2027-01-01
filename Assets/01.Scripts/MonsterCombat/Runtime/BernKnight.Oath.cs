using UnityEngine;
using static UnityEngine.Mathf;

namespace OZGL4.Monsters
{
    public sealed partial class BernKnight
    {
        BernOath oath;
        Vector3 socketOffset, socketScale;
        internal float OathNight => oath?.Night ?? 0;
        internal bool FinalStroke => !still && spirit && Gathering && Order?.Wave == 2 &&
            ticket is { Ally: BossAlly.Bram, Blow: BernBlow.Plunge };
        internal float OathTime => FinalStroke ? seconds - hitAt : -10f;
        internal float Calling => !still && summoning && swapping ? Max(.0001f, seconds / duration) : 0;
        internal float OathShock => FinalStroke && OathTime >= 0 && oath != null
            ? oath.Recoil : 0;
        internal float OathBreak => oath?.BrokenAt ?? -1;

        void LeadGuard()
        {
            var blow = ticket.Blow;
            if (oath == null || !Gathering || Order.Wave!=2 || still ||
                blow is not (BernBlow.Cut or BernBlow.ReturnCut or BernBlow.Thrust)) return;
            var clip = strikes[(int)blow];
            if (!clip) return;
            var (_,contact,_,landing) = Stroke(blow);
            float t = seconds-hitAt;
            float end = blow==BernBlow.Cut ? .238f : .377f;
            float sample = t<0 ? contact*Pace(InverseLerp(-hitAt,0,t),.471f,1.49f) :
                Lerp(contact,landing,Pace(InverseLerp(0,end,t),1.27f,.782f));
            if (blow==BernBlow.ReturnCut && continuation && seconds<.139f)
            {
                var cut = strikes[(int)BernBlow.Cut];
                view.SamplePresentation(cut,cut.length*.974f,1,clip,sample,Fade(0,.139f,seconds),Vector3.zero);
            }
            else view.SamplePresentation(null,0,0,clip,sample,1,Vector3.zero);
            oath.Remember(spirit,blow,t,stage.AdventurerHome);
        }

        void BeginOath()
        {
            if (oath == null && spectator)
                oath = new BernOath(this, spectator, stage.AdventurerHome);
        }

        // Sample the same guard clips the knight already uses. The live pose is
        // restored before the frame is drawn, without creating any extra actors.
        internal void RecallGuard(int arm)
        {
            if (!summoning || view.IsGroggy || view.Reacting) return;
            var pose = arm < 0 ? priorGuard : guards[arm];
            if (pose) view.SamplePresentation(null,0,0,pose,arm<0 ? Loop(pose) : pose.length*.324f,1,Vector3.zero);
        }

        // A trial can destroy the stage before ChaTierView sees another battle.
        // Unity owns the hierarchy, but the generated meshes, profile and materials
        // have their own lifetimes.
        void OnDestroy()
        {
            oath?.Dispose(false);
            oath = null;
        }

        void EndOath()
        {
            oath?.Dispose();
            oath = null;
        }

        internal void BreakOath(Vector3 point)
        {
            if (!Gathering || !stage || !view || still || !spectator || stage.MotionUi && stage.MotionUi.reduceMotion) return;
            BeginOath();
            oath?.Shatter(point);
        }

        void DisplayOath(bool pause, bool quiet)
        {
            if (!stage || !view || view.Dying || !spectator || !Gathering && !summoning &&
                oath.BrokenAt < 0 && (!oath.Settling || quiet || Changing || closeUp.HasValue || battle == null))
            {
                EndOath();
                return;
            }
            if (quiet || Changing || closeUp.HasValue || battle == null)
            {
                oath.Hide();
                return;
            }
            var allies = Vector4.zero;
            if (Gathering)
                for (int i = 0; i < 4; i++)
                {
                    allies[i] = Order.Alive(i + 1) ? 1 : 0;
                    if (Calling > 0 && i + 1 < battle.Encounter.UnitCount && battle.Encounter.UnitAt(i+1) is { } companion)
                        oath.Place(i, companion.transform.position);
                }
            bool posed = !view.IsGroggy && !view.Reacting;
            oath.Frame(pause ? 0 : Time.deltaTime, Calling, allies, Gathering && Order.Wave == 2,
                posed && spirit ? ticket.Blow : BernBlow.Wait, spirit, seconds - hitAt,
                posed && FinalStroke, ticket is { FullyBlocked: true }, stage.AdventurerHome, stage.ActionSpeed);
        }

        // 소환검의 원점은 날 가운데다. 손잡이가 손에 닿은 뒤에는 실제 대검의 두 끝을 기준으로 붙인다.
        void StrikeTogether()
        {
            var clip = strikes[(int)BernBlow.Cleave];
            var guard = guards[(int)BernArm.Greatsword];
            float t = seconds - hitAt;
            float catchAt = Fade(.06f, .669f, seconds);
            float release = Fade(.86f, 1.72f, t);
            // Portcullis raises the entire weapon over the shoulders. Its last .043 s
            // cover most of the cut, so give that section its own follow-through.
            float raise = Fade(.667f, 1.73f, seconds);
            float time;
            if (seconds < 1.73f)
                time = Lerp(.055f, .616f, Pace(InverseLerp(.693f, 1.73f, seconds), .67f, .59f));
            else if (t < -.491f)
                time = Lerp(.616f, .735f, Pace(InverseLerp(1.73f, hitAt - .491f, seconds), .853f, .117f));
            else if (t < -.21f)
                time = Lerp(.735f, .801f, Pace(InverseLerp(-.491f, -.21f, t), .074f, .881f));
            else if (t < 0)
                time = Lerp(.801f, .8333f, Pace(InverseLerp(-.21f, 0, t), .865f, 1.142f));
            else if (t < .08f) time = Lerp(.8333f, .842f, Fade(0, .08f, t));
            else time = Lerp(.842f, 2.595f, Pace(InverseLerp(.08f, 1.74f, t), .104f, 1.13f));
            var forward = Vector3.ProjectOnPlane(Recipient - transform.position, Vector3.up).normalized;
            float weight = Span(-.36f, .036f, .51f, 1.413f, t);
            var stride = forward * (.36f * weight + .11f * raise * (1 - release));
            if (ticket.FullyBlocked) stride -= forward * (.24f * Span(0, .173f, .231f, .661f, t));
            if (seconds < .56f)
                Blend(sustain, Loop(sustain), guard, Loop(guard), Fade(.01f, .56f, seconds), stride);
            else if (t < .86f) Blend(guard, Loop(guard), clip, time, Fade(.56f, .916f, seconds), stride);
            else Blend(clip, time, sustain, Loop(sustain), release, stride);
            var grip = weapons[(int)BernArm.Greatsword].transform;
            float scale = grip.lossyScale.y;
            Vector3 center = grip.position - grip.rotation * socketOffset * scale;
            CastArm(center, grip.rotation, catchAt, release);
            float travel = Sin(PI * catchAt) + Sin(PI * release);
            spirit.Relic.position += Vector3.up * (1.05f * travel) + spectator.right * (.38f * travel);
            spirit.Relic.localScale = Vector3.Lerp(Vector3.one, socketScale * scale, catchAt * (1 - release));
        }
    }
}
