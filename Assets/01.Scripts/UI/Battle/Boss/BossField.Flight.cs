using OZGL4.Monsters;
using UnityEngine;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    internal sealed partial class BossField
    {
        // Airborne and ground clips use the performance player's own time.
        bool hitFloor, rootShift, dirtLift, clawImpact;
        BossTurn offered;
        Vector3 CameraOffset(float rise, float back, float bank)
        {
            var tr = lens.transform;
            return tr.up * rise - tr.forward * back + tr.right * bank;
        }

        void Reframe(Vector3 offset)
        {
            FrameCamera();
            lens.transform.position = viewHome + offset;
        }

        // 렌더 직전에 쓸 구도만 미리 읽는다. 타격 순간의 짧은 화면 흔들림은 글자에 더하지 않는다.
        internal Vector3 PlateViewOffset()
        {
            if (framed || closing || ShortCast() || actors.BossShiftTime >= 0 || root.HasModal)
                return Vector3.zero;
            if (!dragon)
            {
                if (heartwood is { Ready: true }) return TreeOffset();
                if (actors.PlayingKey != MonsterActionKey.HeavyAttack || actors.PlayingMove != BossMove.Slam ||
                    actors.SpellImpact <= 0) return Vector3.zero;
                return SlamOffset(actors.SpellFrame / actors.SpellImpact, -1);
            }
            var step = actors.PatternBeat;
            if (step == null)
            {
                var flight = FlightOffset(actors.Airborne);
                if (flight != Vector3.zero) return flight;
            }
            else if (step.Ally == BossAlly.None && !step.Entrance)
            {
                if (step.EclipseHits > 0) return EclipseOffset(step);
                if (step.Move == BossMove.Dive && step.Part == 0) return DiveOffset(step);
                if (step.Move == BossMove.Wing)
                    return WingOffset(step, Vector3.ProjectOnPlane(heroAnchor - origin, Vector3.up).normalized);
            }
            return LiftOffset(Max(step?.DiveFraming ?? 0, actors.BreathLift));
        }

        Vector3 LiftOffset(float lift) => CameraOffset(2.58f, 2.79f, 0) * lift;

        bool Feeding => actors.PlayingMove == BossMove.Altar && observed is { Move: BossMove.Altar } && actors.Airborne is { Playing: true, Empowered: true, OfferingTime: < 1.032f } && alive[1] && observed.Alive(1);

        void Fly(DragonPlayback flight)
        {
            var offset = FlightOffset(flight);
            if (offset != Vector3.zero) Reframe(offset);
        }

        Vector3 FlightOffset(DragonPlayback flight)
        {
            if (flight == null || !flight.LongFlight || actors.PlayingKey is not (MonsterActionKey.Attack or MonsterActionKey.HeavyAttack))
                return Vector3.zero;
            float f = flight.Frame;
            float touching = flight.Touchdown;
            bool h = actors.PlayingKey == MonsterActionKey.HeavyAttack;
            if (touching < 130 || f < 2 || f >= touching + 14)
                return Vector3.zero;
            // The jet crest is highest BEFORE release. Give the far wing air at the top and recover into the impact.
            float gather = Ease(h ? 18 : 12, h ? 65 : 64, f);
            float fall = 1 - Ease(h ? 75 : 74, h ? 117 : 121, f);
            float atTop = gather * fall;
            float ride = Ease(14, 73, f) * (1 - Ease(touching - 32, touching + 16, f));
            float landing = root.ScreenShake ? Ease(touching - 13, touching - 1, f) * (1 - Ease(touching, touching + 10, f)) : 0;
            if (ride < .00001f && atTop < .00001f)
                return Vector3.zero;
            float high = ride * 1.34f + atTop * (h ? 1.527f : 1.642f) + .635f * Ease(touching - 51, touching - 34, f) * (1 - Ease(touching - 9, touching + 12, f));
            float back = ride * 2.56f + atTop * (h ? 5.39f : 5.77f);
            return CameraOffset(high - .125f * landing, back, -.265f * ride);
        }

        void Offering()
        {
            if (!Feeding || !head)
                return;
            float t = actors.Airborne.OfferingTime;
            if (offered != observed)
            {
                offered = observed;
                actionAccents.Clear();
                Resonate(Foley.Ignition);
            }

            var points = positions;
            AccentOnce(Accent.Kindle, .51f);
            var eye = lens.transform;
            var light = points[1] + Vector3.up * .24f;
            var mouth = BossParticles.Muzzle(head, jaw);
            mouth += stageEye * .43f - Vector3.up * .04f;
            var fire = new Color(2.87f, .169f, .017f);
            var tint = new Color(2.51f, 1.04f, .113f);
            float attention = Ease(.005f, .214f, t) * (1 - Ease(.712f, .981f, t));
            var now = Ease(.207f, .78f, t);
            Vector3 Arc(float u)
            {
                var bell = Sin(u * PI);
                return Vector3.Lerp(light, mouth, u) + eye.up * bell * .163f + stageEye * .89f * bell + eye.right * .38f * bell;
            }

            var tip = Arc(now);
            particles.DrawIn(light, fire, clock, attention * (1 - now), 1.17f);
            if (t > .083f && t < .838f)
            {
                float gem = Ease(.083f, .264f, t) * (1 - Ease(.718f, .838f, t));
                matter.Meteor(tip, 7f, gem, .257f);
                particles.Kindling(tip, clock, gem * .94f);
            }

            if (t > .188f)
            {
                AccentOnce(Accent.Cinder1, .32f);
                Trace(q => Arc(Lerp(Max(0, now - .73f), now, q)), .41f, 0, t * 4, fire, attention * 1.46f);
                Trace(q => Arc(Lerp(Max(0, now - .52f), now, q)), .163f, 2, t, tint, attention * 1.29f);
                particles.Comet(tip, mouth - light, clock, tint, attention * 1.09f, 7);
            }

            Glint(tip, .63f + t * .23f, 0, 5, t, fire, attention * 1.16f);
            Glint(tip, .28f, 0, 5, t, tint, attention);
            if (t > .72f)
            {
                AccentOnce(Accent.Fireheart, .358f);
                particles.Opening(mouth, InverseLerp(.72f, 1.035f, t), tint, 1.023f);
            }
        }

        Vector3 SlamOffset(float u, float a)
        {
            float w = Ease(.06f, .703f, u) * (1 - Ease(.81f, 1.23f, u));
            float brace = Ease(.669f, .942f, u) * (1 - Ease(1.08f, 1.56f, u));
            float shake = root.ScreenShake && a >= 0 ? .27f * Exp(-a * 13.69f) * Sin(a * 54.27f) : 0;
            return CameraOffset(.879f * w - .183f * shake, .93f * w - .882f * brace + .24f * shake, -.34f * brace);
        }

        void SlamArc()
        {
            if (actors.PlayingKey != MonsterActionKey.HeavyAttack)
            {
                hitFloor = false;
                return;
            }

            float f = actors.SpellFrame;
            float meet = actors.SpellImpact;
            if (f <= 0 || meet <= 0)
                return;
            float u = f / meet;
            float a = contactTime;
            if (f < meet)
            {
                a = -1;
                hitFloor = false;
            }
            bool slam = actors.PlayingMove == BossMove.Slam;
            if (!hitFloor && actors.TreantReturn(out var foot, out _))
            {
                hitFloor = true;
                rootShift = dirtLift = false;
                var at = Footprint(footL, footR, foot);
                if (!slam || heartwood == null) Shake(at, slam ? 1.156f : .93f, slam ? 1.091f : 1.18f, true, true);
                LoosenEarth(at, slam ? 1.28f : 1.04f);
                Sound(Cue(Accent.Splinter), slam ? .33f : .25f);
            }
            if (!slam) return;
            if (heartwood is not { Ready: true }) Reframe(SlamOffset(u, a));
            if (a < 0 || a > 1.24f)
                return;
            ImpactPlume(heroAnchor, a - .009f, 1.141f, false, 1.225f);
            Burrow();
        }

        void Burrow()
        {
            if (!actors.TreantReturn(out var foot, out var phase))
                return;
            if (phase <= .074f || phase >= 1f)
                return;
            var start = plantedAt == default ? foot : plantedAt;
            var end = origin;
            start.y = end.y = heroAnchor.y + .051f;
            var up = Vector3.up;
            var along = Vector3.ProjectOnPlane(end - start, up);
            if (along.magnitude < .55f)
                return;
            var forward = along.normalized;
            var side = Vector3.Cross(up, forward);
            float density = Ease(.076f, .19f, phase) * (1 - Ease(.716f, .994f, phase));
            var dry = new Color(.471f, .318f, .153f);
            var motes = new Color(1.477f, .83f, .115f);
            var moss = new Color(.344f, .74f, .118f);
            float h = Ease(.16f, .625f, phase);
            if (phase >= .4f && !rootShift)
            {
                rootShift = true;
                Resonate(Foley.Burrow);
                LoosenEarth(Vector3.Lerp(start, end, .565f), .714f);
            }

            if (phase >= .609f && !dirtLift)
            {
                dirtLift = true;
                LoosenEarth(end, .97f);
                Sound(Cue(Accent.CastBark), .218f);
            }

            for (int k = 0; k < 56; k++)
            {
                float seed = k * 2.628f;
                float span = Scatter(seed + 5.13f);
                float p = (k + .37f * Scatter(seed)) / 56;
                float local = InverseLerp(.147f + p * .384f, .529f + p * .411f, phase);
                if (local <= 0 || local >= 1)
                    continue;
                float rise = Sin(local * 3.14f);
                float offset = Scatter(seed + 7.2f) * 2 - 1;
                var from = start + along * p + side * (.313f * Sin(p * 8.42f) + offset * .69f);
                var dust = from + up * (.12f + rise * .61f) + side * (local * .837f * offset);
                var col = Color.Lerp(new Color(.097f, .091f, .051f), dry, .26f + .666f * span);
                var taper = rise * density;
                Glint(dust, .336f + .347f * span + .26f * local, seed + local, 4, .028f + local * .782f, col, taper * .279f);
                var slash = from + up * (.066f + rise * (.87f + 1.46f * span)) + (forward * 1.13f + side * offset * 1.4f) * local;
                var dir = forward * .291f + side * offset * .153f + up * (.43f - 1.1f * local);
                Trace(q => slash + (q - 1) * dir, .026f + .037f * span, 2, phase * 6, k % 3 == 0 ? moss : motes, taper * .96f, 7);
                if (k % 2 == 0)
                    Glint(slash, .12f + .054f * span, 0, 5, local, motes, taper * .66f);
            }

            var head = start + along * h;
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 P(float q)
                {
                    var u = Max(0, h - (1 - q) * .43f);
                    var arc = Sin(u * 9.53f + .15f);
                    return start + along * u + side * (arc * .343f + .52f * s) + up * (.23f + .79f * Sin(q * 3.14f) + .16f * arc);
                }

                float life = density * Ease(.156f, .439f, phase) * (1 - Ease(.605f, .841f, phase));
                Trace(P, .111f, 0, phase * 8, dry, .71f * life);
                Trace(P, .038f, 2, phase * 8, motes, .67f * life);
            }

            Glint(head + up * .4f, 1.12f, 0, 5, phase, motes, density * .19f);
        }

        Vector3 DiveOffset(BossBeat step)
        {
            float u = step.Elapsed - step.Duration * step.ContactAt;
            float arc = step.DiveFraming;
            float bump = root.ScreenShake && step.Landed ? .29f * Exp(-Max(0, u) * 15.3f) * Sin(47 * u) : 0;
            return CameraOffset(2.312f * arc - .171f * bump, 4.315f * arc + .233f * bump, -.146f * arc);
        }

        void Plunge()
        {
            if (beat == null || beat.Move != BossMove.Dive || beat.Ally != BossAlly.None || beat.Part != 0)
                return;
            float con = beat.ContactAt;
            float v = beat.Phase / con;
            float u = beat.Elapsed - beat.Duration * con;
            Reframe(DiveOffset(beat));
            if (beat.Landed)
            {
                bool guard = beat.Blocked;
                if (!clawImpact)
                {
                    clawImpact = true;
                    LoosenEarth(heroAnchor, .93f);
                }

                ImpactPlume(heroAnchor, Max(0, u), guard ? .76f : 1f, true, .926f * (1 - Ease(.276f, .51f, Max(0, u))));
                return;
            }

            if (v < .552f)
                return;
            float speed = Ease(.562f, .856f, v) * (1 - Ease(.918f, 1, v));
            var axis = Vector3.ProjectOnPlane(heroAnchor - origin, Vector3.up).normalized;
            var look = -lens.transform.forward;
            var stream = -axis * .818f + Vector3.up * .756f;
            for (int side = -1; side <= 1; side += 2)
            {
                var hand = beat.Talon(side > 0);
                if (!hand)
                    continue;
                for (int j = 0; j < 3; j++)
                {
                    var start = hand.position + look * .34f + cameraRight * (j - 1) * .16f;
                    Vector3 Trail(float a) => start + stream * a * (2.19f + .73f * j) + cameraRight * ((j - .86f) * .18f + side * .04f) * Sin(4 * a) + look * .53f * a;
                    Trace(Trail, .214f + j * .057f, 0, beat.Elapsed * 5, new Color(.85f, .689f, .53f), speed * .437f);
                    if (j == 1)
                        Trace(Trail, .068f, 2, beat.Elapsed * 5, new Color(1.2f, .78f, .4f), speed * .63f);
                }
            }
        }
    }
}
