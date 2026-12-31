using OZGL4.Monsters;
using UnityEngine;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    internal sealed partial class BossField
    {
        int liftedDust;
        void FrameCamera()
        {
            if (framed)
                return;
            framed = true;
            viewHome = lens.transform.position;
            cameraHome = lens.transform.rotation;
        }

        Vector3 WingOffset(BossBeat step, Vector3 axis)
        {
            var tr = lens.transform;
            float u = step.Phase;
            bool muted = step.Soft;
            float pressure = muted ? .49f : 1;
            float contact = step.ContactAt;
            float swing = Ease(.013f, .29f, u) * (1 - Ease(.48f, .94f, u));
            float bank = Ease(.09f, .342f, u) * (1 - Ease(.63f, .98f, u));
            var drift = (tr.up * 1.79f - tr.forward * 4.43f) * swing + tr.right * bank * .31f;
            drift -= tr.up * Ease(.464f, .691f, u) * (1 - Ease(.712f, .976f, u)) * .71f;
            float hit = Max(0, u - contact);
            float bump = step.Landed ? Exp(-hit * 19) * Sin(hit * 152) : 0;
            drift += pressure * (axis * .183f - tr.up * .164f) * bump;
            float early = Ease(.441f, .528f, u) * (1 - Ease(.554f, .691f, u));
            float snap = Ease(contact - .08f, contact, u) * (1 - Ease(contact + .018f, .89f, u));
            float shove = (step.Landed ? Cos(hit * 141f) * Exp(-hit * 24f) : 0) * pressure;
            drift += tr.right * (.23f * early - .39f * snap - .212f * shove) + tr.forward * (.962f * snap - .426f * shove) + tr.up * (-.202f * shove - .366f * early);
            var breathe = Ease(.103f, .266f, u) * (1 - Ease(.503f, .662f, u));
            drift += (tr.up * 1.339f - tr.forward * 1.175f - tr.right * .418f) * breathe;
            return drift * (muted ? .887f : 1);
        }

        void WingAttack()
        {
            var tr = lens.transform;
            var up = Vector3.up;
            var a = origin;
            var b = heroAnchor;
            var look = -tr.forward;
            var delta = Vector3.ProjectOnPlane(b - a, up);
            float span = delta.magnitude;
            var axis = delta.normalized;
            var across = Vector3.Cross(up, axis).normalized;
            float u = beat.Phase;
            bool muted = beat.Soft;
            float pressure = muted ? .49f : 1;
            bool stopped = beat.Blocked;
            const float release = .454f;
            float contact = beat.ContactAt;
            if (beat.Elapsed >= (muted ? 0 : .048f))
                PlayOnce(muted ? Foley.SquallSoft : Foley.Squall);
            if ((contact - u) * beat.Duration <= .076f)
                PlayOnce(muted ? Foley.GustSoft : Foley.Gust);
            float after = InverseLerp(contact, 1, u);
            FrameCamera();
            tr.position += WingOffset(beat, axis);
            float travel = InverseLerp(release, contact, u);
            float ran = .132f + .868f * travel + .52f * (1 - Pow(1 - after, 2.31f));
            float clean = 1 - Ease(.739f, .944f, u);
            float syn = Ease(.09f, .285f, u) * (1 - Ease(.42f, .614f, u));
            var cool = new Color(.31f, .66f, .916f);
            var ivory = new Color(1.33f, 1.61f, 1.69f);
            var fog = new Color(.47f, .64f, .71f);
            var fire = new Color(2.64f, .614f, .083f);
            var graphite = new Color(.086f, .069f, .060f);
            var edge = new Color(.57f, .96f, 1.16f);
            // The two pressure streams begin behind the real leading digits.
            AccentOnce(Accent.Glide, .43f);
            if (u > .194f)
                AccentOnce(Accent.ScaleLock, pressure * .215f);
            if (u > .348f)
                AccentOnce(Accent.Downrush, pressure * .495f);
            if (u > .466f)
                AccentOnce(Accent.Tail, pressure * .45f);
            if (beat.Landed && !sounded)
            {
                LoosenEarth(heroAnchor, .91f * pressure);
                sounded = true;
                LandSound(beat);
                Soften(beat.Soft ? .78f : .68f, .156f);
                AccentOnce(Accent.Felstone, pressure * .325f);
            }

            if (u > .903f && !rebound)
            {
                rebound = true;
                var claw = beat.LeadingClaw;
                LoosenEarth(claw, .51f * pressure);
                AccentOnce(Accent.Thud, pressure * .28f);
            }

            var from = b - axis * span;
            var cloud = new Color(.59f, .677f, .69f);
            var ember = new Color(3.03f, .662f, .105f);
            float wing = Ease(.235f, .418f, u) * (1 - Ease(.459f, .604f, u));
            float ground = Ease(.414f, .538f, u);
            float air = 1 - Ease(.773f, .993f, u);
            float blast = beat.Landed ? (1 - Ease(.18f, .764f, after)) : 0;
            var pulse = pressure * air;
            float Centering(float f1) => Ease(.35f, .967f, f1) * (1 - Ease(.985f, 1.22f, f1));
            var now = beat.Elapsed;
            if (!mistMaterial)
                InitWind();
            // Only the fallback flight clip needs an extra shoulder and wrist turn.
            for (int sign = -1; !beat.HasWingStrike && sign <= 1; sign += 2)
            {
                var knuckle = beat.WingPalm(sign > 0);
                if (knuckle && knuckle.parent && knuckle.parent.parent)
                {
                    var shoulder = knuckle.parent.parent;
                    var limb = knuckle.position - shoulder.position;
                    var brake = Ease(.06f, .286f, u) * (1 - Ease(.334f, .493f, u));
                    var urge = Ease(.341f, .544f, u) * (1 - Ease(.572f, .812f, u));
                    var extension = Ease(.435f, .524f, u) * (1 - Ease(.56f, .673f, u));
                    Tilt(shoulder, Vector3.Cross(limb, axis), pressure * (-9.3f * brake + 14.82f * urge));
                    var clearance = Ease(1.9f, 3.5f, knuckle.position.y);
                    Tilt(shoulder, Vector3.Cross(limb, up), pressure * (7.16f * brake - 7.45f * extension * clearance));
                    Tilt(knuckle, Vector3.Cross(limb, axis), pressure * (7.29f * brake - 12.4f * extension));
                }
            }

            DrawPressure(from, axis, across, span, pressure, ran, now, wing, ground, air, blast, after);
            BendHero(axis, u, contact, pressure, stopped);
            for (int sign = -1; sign <= 1; sign += 2)
            {
                var tip = beat.WingTip(sign == 1);
                var outward = Vector3.Dot(tip - breast, across) > 0 ? across : -across;
                float taking = Ease(.07f, .309f, u) * (1 - Ease(.376f, .569f, u));
                // Compression draws small amounts of ash back toward each tip.
                if (taking > .001f)
                {
                    for (int i = 0; i < 41; i++)
                    {
                        float j = i * 1.461f + sign * 13;
                        float h = Scatter(j), v = Scatter(j + .64f), s = Scatter(j + 2.718f);
                        float q = Repeat(now * (1.49f + .32f * h) + v, 1);
                        Vector3 Into(float k)
                        {
                            float rot = k * 3.48f + s * 6.28f + sign;
                            float r = (1.53f + .713f * h) * (1 - .81f * k);
                            return tip + axis * ((1 - k) * (2.67f - h) + .376f) + r * (outward * Cos(rot) + up * Sin(rot)) - .31f * look;
                        }

                        var pos = Into(q);
                        float f = taking * Sin(q * 3.14159f) * pressure;
                        if (h < .25f)
                        {
                            Trace(x => Into(Max(0, q - .49f * x)), .173f + .187f * s, 0, now + h * 9, cloud, f * .36f, 14);
                            Trace(x => Into(Max(0, q - .29f * x)), .045f, 7, now, ivory, f * .39f, 9);
                        }
                        else
                        {
                            Trace(x => Into(Max(0, q - .086f * x)), .023f, 7, now, s > .66f ? ember : ivory, f * .92f, 5);
                            Glint(pos, .099f, 0, 5, now, s > .66f ? ember : ivory, f * .71f);
                        }
                    }
                }

                // Each tip sheds its own series of filaments. They corkscrew and dissipate before touching the floor.
                if (wing > .001f)
                {
                    var land = from + axis * (2.58f + 1.61f * travel) + outward * 1.47f + up * .317f;
                    for (int i = 0; i < 12; i++)
                    {
                        float j = i * 2.771f + sign * 4;
                        float h = Scatter(j), v = Scatter(j + .638f), s = Scatter(j + 3.02f);
                        float rootV = Repeat(now * (1.73f + s * .75f) + v, 1);
                        Vector3 Jet(float x)
                        {
                            var k = Lerp(Max(0, rootV - (.39f + .21f * h)), rootV, x);
                            float angle = (now * 7.16f - sign * 4.36f * k + s * 6.28f);
                            var cross = (outward * Cos(angle) + (axis * .7f + up * .72f) * Sin(angle));
                            var p = Vector3.Lerp(tip, land, k);
                            return p + cross * (.34f + .66f * h) + axis * (.527f + .78f * Sin(k * 3.14159f));
                        }

                        float rise = wing * Sin(rootV * 3.14f) * pressure;
                        Trace(Jet, .192f + .26f * s, 0, now * 2.4f + s, cloud, rise * .59f, 14);
                        if (i % 3 != 0)
                            Trace(Jet, .026f + .019f * h, 7, now, ivory, rise * .636f, 14);
                    }
                }
            }

            if (ground > .001f && air > .002f)
            {
                float plot = ground * pulse;
                float front = span * ran;
                // Split rollers. Each ribbon has an independent leading particle, short trailing cap and an uneven core.
                for (int i = 0; i < 71; ++i)
                {
                    float j = i * 6.947f;
                    float h = Scatter(j + 3.141f), v = Scatter(j + .53f), r = Scatter(j + 1.95f);
                    float half = i % 2 == 0 ? 1 : -1;
                    float k = Repeat(now * (1.34f + .88f * r) + h, 1);
                    float lead = front + v * 1.52f - .651f - 1.5f * (1 - k);
                    float width = (.437f + .759f * r) * (.76f + .24f * pressure);
                    float life = Sin(k * 3.14159f) * plot;
                    float len = (1.81f + 2.938f * h) * (.68f + .32f * Sin(k * PI));
                    Vector3 Wake(float t)
                    {
                        float p = lead - len * (1 - t);
                        float x = Clamp01(p / span);
                        float side = (.998f + .94f * x - 1.11f * Centering(p / span) + .281f * after) * (.52f + .48f * pressure);
                        float ang = now * (7.852f - .762f * h) + (p - front) * (.38f + .47f * r) + j * 1.147f + half * (.177f + .267f * Sin(p * 1.76f + v * 3.41f));
                        float up1 = 1.04f + .31f * x + .31f * Sin(p * .971f + half * 1.53f);
                        return from + axis * p + across * (half * (side + Cos(ang) * width + .316f * (1 - r) + .23f * Sin(ang + t * 4.57f + r * 3))) + up * Max(.06f, up1 + width * Sin(ang));
                    }

                    if (i % 4 != 0)
                        Trace(Wake, .167f + .24f * v, 0, now * 3.13f + v * 9.4f, new Color(.352f, .68f, .876f), life * (.37f + .31f * v), 22);
                    if (r > .54f)
                        Trace(Wake, .011f + .024f * h, 7, now, ivory, life * (.31f + .27f * r), 24);
                    if (i % 3 == 1)
                        Trace(Wake, .344f + .13f * h, 6, now * 1.43f + v * 2.4f, new Color(.293f, .276f, .245f), life * .4f, 19);
                }

                // Long windward filaments lag the two leading rolls but never form a solid contour.
                for (int j = 0; j < 31; j++)
                {
                    float k = j * 3.8134f;
                    float sign = j % 2 == 0 ? 1 : -1;
                    float v = Scatter(k), h = Scatter(k + .565f), s = Scatter(k + 1.646f);
                    float life = Repeat(now * (1.65f + .81f * v) + s, 1);
                    float gain = .631f * plot * Sin(life * 3.14159f) * Ease(.436f, .647f, u);
                    float reach = Min(front - 1.052f, 3.714f + 2.185f * h);
                    Vector3 Fold(float t)
                    {
                        float uq = front - (1 - t) * reach - (1 - life) * 1.953f + .153f * h;
                        float kq = 6.15f * now + 2.71f * t + 9.51f * h;
                        float q = 1 - t;
                        float lateral = (.476f + h * 1.835f + Sin(kq) * .521f + .568f * q) * (1 - .496f * Centering(uq / span));
                        float height = .364f + v * .973f + Cos(kq) * .358f + q * q * 1.14f * (.3f + h);
                        return from + axis * uq + across * (sign * lateral) + up * height;
                    }

                    Trace(Fold, .26f + .274f * h, 0, now * 4.72f + v * 9.44f, new Color(.476f, .899f, 1.161f), gain * .86f, 24);
                    if (h > .27f)
                        Trace(Fold, .114f + .068f * v, 2, now, new Color(.81f, 1.13f, 1.27f), gain * .77f, 24);
                }

                // Floor contact: soot is swept up from the stone joints on the wake's arrival.
                for (int i = 0; i < 217; i++)
                {
                    float j = i * 8.4573f;
                    float pos = Scatter(j + .6f) * 1.04f + .107f, h = Scatter(j + 1.56f);
                    float k = (ran - pos) * (1.371f + .86f * h);
                    if (k <= 0 || k >= 1)
                        continue;
                    float s = (Scatter(j + 2.1f) * 2 - 1);
                    float kind = Scatter(j + 4);
                    float lift0 = Sin(3.1416f * k);
                    float push = (ran - pos) * span * (.379f + .496f * h);
                    var o = from + delta * pos + across * (s * (2.51f + 1.94f * k) * (1 - .34f * Centering(pos + push / span)) + .31f * Sin(7.9f * k + h * 6.28f)) + axis * push + up * (.057f + (h * 1.62f + .27f) * lift0);
                    var streak = axis * (.237f + .732f * h) + up * (.31f * Cos(3.1416f * k)) + across * (s * .213f);
                    float m = plot * Min(1, lift0 * 3.87f);
                    var color = kind > .31f ? ember : ivory;
                    Trace(q => o + (q - 1) * streak, .013f + .016f * kind, 7, 0, color, m * .924f, 4);
                    Glint(o, .061f + h * .083f, 0, 5, k, color, m * .77f);
                    if (i % 10 == 1)
                    {
                        var where = from + delta * pos + across * s * (2.42f + k * 1.67f) + axis * (k * 4.22f) + up * (.23f + h * lift0);
                        Glint(where, .681f + h * 1.1f, j * .93f + k * 1.52f, 4, .119f + .81f * k, new Color(.263f, .241f, .23f), m * .22f);
                    }
                }

                for (int i = 0; i < 3; i++)
                {
                    float coast = .21f + .252f * i;
                    if (ran < coast || (liftedDust & (1 << i)) != 0)
                        continue;
                    liftedDust |= 1 << i;
                    var here = from + delta * coast;
                    LoosenEarth(here - across * (1.36f + i * .39f), (.45f + i * .13f) * pressure);
                    LoosenEarth(here + across * (1.66f + i * .28f), (.53f + i * .083f) * pressure);
                }

                if (beat.Landed)
                {
                    var q = playerCenter + look * .436f;
                    var flare = 1 - Ease(.023f, .31f, after);
                    var spark = stopped ? frost : new Color(2.46f, 1.21f, .367f);
                    particles.Opening(q, Min(1, after * 2.175f), spark, pressure * 1.314f);
                    Glint(q, 1.71f, 0, 5, after, spark, flare * .958f * pressure);
                    for (int i = 0; i < 64; i++)
                    {
                        float j = i * 7.34f;
                        float k = Scatter(j + .83f), h = Scatter(j + 1.6f);
                        float lift = 1.09f + 1.63f * h;
                        float sideways = (2 * k - 1) * (1.141f + .53f * h);
                        float thick = .031f + .032f * k;
                        float progress = 1 - Pow(1 - after, 3.161f);
                        var d = axis * (.35f + 2.52f * Scatter(j + 4.77f)) + across * sideways * (1.14f + 1.71f * h) + up * (lift - .95f);
                        var rip = q + d * (.093f + progress) + up * (.27f + 1.05f * h) * Sin(progress * 3.14f);
                        Trace(x => rip + (x - 1) * d * (.113f + .313f * h) * (1 - progress), thick * .77f, 7, 0, i % 3 == 0 ? ivory : spark, pressure * blast * .884f, 5);
                        Glint(rip, .128f, 0, 5, after, spark, pressure * blast * .68f);
                    }

                    if (stopped)
                        particles.Shock(heroAnchor, after, 1.87f, frost, .63f);
                }
            }

            if (!muted)
                matter.Wings(1 - Ease(.53f, .79f, u), 0);
            if (ran > .2f && clean > .004f)
                matter.Windblown(from, b, ran, 1.27f * clean * pressure, muted ? .67f : 1.29f);
            if (beat.Landed)
                matter.Spall(b, after * .84f, true, pressure * .91f);
        }

        void WingTell(BossTurn state)
        {
            if (!showing || change != 0 || matter == null)
                return;
            float focus = Ease(.02f, .43f, elapsed);
            var tr = lens.transform;
            var up = tr.up;
            float t = clock;
            var glimmer = new Color(.31f, .66f, .96f);
            var shine = new Color(.77f, 1.15f, 1.25f);
            float wind = 1 - Ease(.22f, 1.17f, elapsed);
            for (int side = -1; side <= 1; side += 2)
            {
                var tip = matter.PlateCenter(true, side);
                var away = Vector3.ProjectOnPlane(origin - heroAnchor, Vector3.up).normalized;
                var from = Vector3.Lerp(breast, tip, .58f);
                var to = tip + away * 3.1f + Vector3.up * .27f + stageEye * .41f;
                for (int n = 0; n < 3; n++)
                {
                    float pulse = t * 3.4f + n * 2.3f + side * .9f;
                    float beat = n * .28f + .33f;
                    Vector3 Surf(float u)
                    {
                        var p = Vector3.Lerp(from, to, u);
                        p += up * (Sin(pulse - 3.8f * u) * (.11f + .17f * u) + beat * .45f) + stageEye * (.63f + .18f * Cos(u * 7 - pulse));
                        return p;
                    }

                    float glow = (.32f + .46f * wind) * (.68f + .32f * Cos(pulse)) * focus;
                    Trace(Surf, .213f + n * .068f, 0, t * 3 + n, glimmer, glow);
                    var h = Repeat(t * .69f + n * .38f, 1);
                    Trace(q => Surf(Lerp(Max(0, h - .39f), h, q)), .053f, 2, t, shine, .59f * focus * Sin(h * PI));
                }
            }

            int escort = state.Covered;
            if (escort > 0 && state.Alive(escort))
            {
                var unit = encounter.UnitAt(escort);
                if (unit)
                {
                    var start = matter.PlateCenter(true, -1);
                    var to = unit.transform.position + Vector3.up * .73f;
                    float span = Ease(.18f, .958f, elapsed);
                    Vector3 Orbit(float u)
                    {
                        var arc = Sin(PI * u);
                        return Vector3.Lerp(start, to, u) + up * arc * .96f + stageEye * arc * .88f;
                    }

                    if (span < 1)
                    {
                        Trace(q => Orbit(Lerp(Max(0, span - .53f), span, q)), .27f, 0, t, glimmer, Sin(span * PI));
                        Glint(Orbit(span), .38f, 0, 5, t, shine, Sin(span * PI));
                    }
                }
            }
        }
    }
}
