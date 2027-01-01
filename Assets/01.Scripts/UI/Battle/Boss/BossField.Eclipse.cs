using OZGL4.Monsters;
using UnityEngine;
using static UnityEngine.Mathf;
using static GameLab.UI.BossParticles;

namespace GameLab.UI
{
    internal sealed partial class BossField
    {
        EclipseSky eclipseSky;
        AudioSource eclipseVoice;
        AudioClip eclipseStorm, eclipseRay, eclipseFinish;

        // 차지와 광선은 한 채널을 쓴다. 빔이 짧아지면 마지막 타격에 맞추어 소리도 잦아든다.
        void MixEclipse(float master)
        {
            var beat = actors ? actors.PatternBeat : null;
            if (closing || still || beat == null || beat.EclipseHits <= 0 || beat.EclipseTime < -.786f ||
                beat.EclipseTime > beat.LastRay + .32f)
            {
                if (eclipseVoice.clip)
                {
                    eclipseVoice.Stop();
                    eclipseVoice.clip = null;
                }
                return;
            }

            bool firing = beat.EclipseTime >= BossBeat.RayLaunch;
            var clip = firing ? eclipseRay : eclipseStorm;
            float speed = firing ? 1 : actors.ActionSpeed;
            eclipseVoice.pitch = Clamp(Time.timeScale * speed, .01f, 3);
            float remaining = beat.LastRay - beat.EclipseTime;
            float level = firing ? .67f * (1 - Ease(-.16f, .16f, -remaining) * .89f)
                : .88f * (1 - Ease(2.16f, 2.35f, beat.EclipseTime));
            eclipseVoice.volume = master * level;
            if (clip && eclipseVoice.clip != clip)
            {
                eclipseVoice.clip = clip;
                eclipseVoice.Play();
            }
        }

        internal int EclipsePulse => actors && actors.PatternBeat is { EclipseHits: > 0 } ray ? ray.DropsLanded : 0;

        Vector3 EclipseOffset(BossBeat step)
        {
            float t = step.EclipseTime, end = step.LastRay;
            float breath = Ease(-.8f, -.12f, t) * (1 - Ease(.42f, 1.36f, t));
            float tighten = Ease(1.66f, 2.36f, t) * (1 - Ease(2.44f, 2.81f, t));
            float last = Ease(end - .35f, end - .04f, t) * (1 - Ease(end, end + .26f, t));
            float lift = Ease(.79f, 1.72f, t) * (1 - Ease(end + .69f, end + 1.52f, t));
            float crest = Ease(.97f, 1.94f, t) * (1 - Ease(2.12f, 2.65f, t));
            float punch = Ease(2.45f, 2.69f, t) * (1 - Ease(2.69f, 3.05f, t));
            float recovery = Ease(end, end + .38f, t) * (1 - Ease(end + .41f, end + 1.11f, t));
            return CameraOffset(.8f * lift + 2.08f * crest + 1.48f * recovery + 1.74f * breath,
                2.87f * lift + 1.83f * crest - 7.49f * breath + .91f * punch + .98f * recovery
                - 2.65f * tighten - 1.32f * last,
                3.03f * breath + .87f * lift + 1.25f * crest + 1.38f * tighten);
        }

        void EclipseStorm(BossBeat step, Vector3 target, Vector3 mouth)
        {
            float t = step.EclipseTime;
            float start = t - BossBeat.RayLaunch, hit = t - BossBeat.FirstRay, finish = t - step.LastRay;
            float silence = EclipseSky.Silence(t);
            float night = (.32f * Ease(-.71f, .077f, t) + .68f * Ease(.22f, 1.11f, t)) * (1 - Ease(.43f, 1.67f, finish));
            float charge = Ease(1.35f, 2.18f, t) * (1 - Ease(.01f, .29f, start)) * (1 - .88f * silence);
            float beam = Ease(0, .07f, start) * (1 - Ease(.057f, .29f, finish));
            float shock = Ease(0, .035f, hit) * (1 - Ease(.08f, .57f, finish));
            float pulse = .5f + .5f * Cos(hit * (2 * PI / BossBeat.RayInterval));
            float fury = Ease(.04f, 1.45f, hit);
            float take = Ease(-.687f, .062f, t);
            float gulp = Ease(.11f, .27f, t) * (1 - Ease(.46f, .89f, t));
            var exit = head ? Vector3.Lerp(head.position, mouth, .92f) : mouth;
            float ready = Ease(1.2f, 2.29f, t) * (1 - Ease(.04f, .47f, finish));
            exit += (target - exit).normalized * (.33f * ready);
            // 입술 바깥에서 멈추지 않도록 마지막 구간은 턱 안쪽까지 밀어 넣는다.
            float lead = 1.61f * (1 - Ease(-.24f, .078f, t)) - .49f * Ease(.029f, .148f, t);
            var lip = mouth + (head ? head.forward : -stageRight) * lead;
            var sun = Vector3.Lerp(Sun(), lip, take) + (.74f * Vector3.up - stageRight * 1.41f) * Sin(PI * take);
            float size = (1 + .11f * Sin(PI * take)) * (1 - Ease(-.356f, .16f, t));
            if (size > .006f)
            {
                // 같은 깊이 버퍼에서 손톱, 이빨, 위성, 광구가 서로 가려진다.
                matter.Singularity(sun, Min(3, step.SavedMana), size, stageRight, take);
                if (t < 0) particles.Occult(sun, t, size * (1 - take));
            }
            Reframe(EclipseOffset(step));
            float flash = EclipseSky.Thunder(t, step.LastRay);
            if (rim)
            {
                var rest = origin + facing * new Vector3(-2, 2.17f, -2.84f);
                rim.transform.position = Vector3.Lerp(rest, exit - lens.transform.forward * 2.86f
                    + Vector3.up * 2.33f + stageRight * 1.26f, night);
                rim.color = Color.Lerp(new Color(1,.325f,.094f), new Color(.45f,.63f,1), night);
                rim.intensity += night * (91 + flash * 232);
            }
            if (hearth) hearth.intensity *= 1 - .91f * night;
            if (ruin) ruin.intensity *= 1 - .91f * night;
            eclipseSky ??= new EclipseSky(lens, step.FlightArt);
            var throat = heart ? heart.position : origin + Vector3.up * 2.1f;
            var skull = head ? head.position : mouth;
            var spark = Vector3.Lerp(skull, throat, Ease(.18f, .655f, t));
            float pull = .43f * Sin(PI * take) + (start >= 0 ? charge : 0);
            if (pull > .01f)
            {
                particles.DrawIn(exit, Iris, t, pull, 1.89f + charge);
                particles.DrawIn(exit, new Color(2.73f, 1.57f, 3.1f), t, pull, .83f);
            }
            var lightAt = Vector3.Lerp(t < .15f ? sun : exit, spark, gulp);
            var color = Color.Lerp(Iris, new Color(3,.42f,.11f), gulp);
            float sunlight = (t < .15f ? 19 * Sqrt(size) + 7 * take : 0) + 53 * charge + 43 * beam + 59 * gulp;
            if (t > .68f && start < 0)
            {
                // 삼킨 열이 가슴에서 목 비늘 아래를 지나 입 안에 모인다.
                float rise = Ease(.68f, 1.37f, t) * (1 - Ease(2.06f, 2.43f, t));
                float flare = rise * (.78f + .22f * Sin(10 * t) + .28f * flash);
                var plate = matter.ReverseScale(1.72f * flare);
                var neck = Vector3.Lerp(throat, plate, Ease(1.03f, 1.78f, t));
                var palate = Vector3.Lerp(skull, mouth, .84f);
                float open = Ease(1.76f, 2.31f, t);
                spark = Vector3.Lerp(neck, palate, open);
                var forward = (target - spark).normalized;
                lightAt = Vector3.Lerp(lightAt, spark + forward * (.81f * (1 - open)), Ease(.68f, .91f, t));
                color = Color.Lerp(new Color(3,.33f,.074f), new Color(.82f,.39f,2.3f), Ease(1.48f, 2.13f, t));
                sunlight = 59 * gulp + 48 * flare + 31 * charge;
            }
            Illuminate(lightAt, color, sunlight);
            if (t >= .53f) PlayOnce(Foley.Ignition);
            if (t >= .91f) PlayOnce(Foley.Takeoff);
            if (t >= 1.88f) PlayOnce(Foley.Windup);
            if (start >= 0) PlayOnce(Foley.Blast);
            if (t >= .88f && t < 1.98f) ImpactPlume(origin, t - .88f, 1.11f, true, .69f);
            if (start >= 0 && !launched)
            {
                launched = true;
                Sound(Cue(Accent.Spit), .63f);
                Sound(Cue(Accent.Stream), .32f);
            }
            var tip = Vector3.Lerp(exit, target, InverseLerp(BossBeat.RayLaunch, BossBeat.FirstRay, t));
            // 광선의 굵기를 점차 키우고 마지막 섬광 직전에 한 번 조인다.
            float windDown = Ease(-.23f, -.06f, finish) * (1 - Ease(-.06f, .027f, finish));
            float final = Ease(-.07f, .032f, finish) * (1 - Ease(.13f, .29f, finish));
            float force = beam * (.84f + .27f * fury + .11f * pulse - .57f * windDown + .83f * final);
            if (force > .001f)
            {
                if (!eclipseSky.Ready)
                {
                    matter.Jet(exit, tip, force);
                    particles.ArcLight(exit, tip, t, force);
                }
                particles.DrawIn(exit, Iris, t, beam, .85f);
            }
            if (hit >= 0)
            {
                if (!sounded)
                {
                    sounded = true;
                    LandSound(step);
                    Shake(heroAnchor, .93f, 1.32f, true, true);
                    LoosenEarth(heroAnchor, 1.23f);
                    particles.Impact(heroAnchor, clock, 1.14f, true);
                    matter.Break(target, BossMove.Eclipse, 1.13f);
                }
                if (step.DropsLanded >= 10) PlayOnce(Foley.Pierce);
                if (step.DropsLanded >= 20) PlayOnce(Foley.BurstTwo);
                if (finish >= 0 && !rebound)
                {
                    rebound = true;
                    if (eclipseFinish) Sound(eclipseFinish, .95f);
                    else PlayOnce(Foley.Fracture);
                    Sound(Cue(Accent.Aftershock), .49f);
                    Shake(heroAnchor, 1.12f, 1.04f, true, true);
                    LoosenEarth(heroAnchor, 1.48f);
                }
                if (finish >= 1.21f) PlayOnce(Foley.Slam);
                if (finish >= 1.21f && !clawImpact)
                {
                    clawImpact = true;
                    Shake(origin, .51f, 1.27f, false, false);
                    LoosenEarth(origin, .84f);
                }
                if (finish < .62f)
                {
                    Color hue = step.Blocked ? Glacier : new Color(3.6f, 1.17f, .28f);
                    Illuminate(target, hue, shock * (59 + 24 * pulse));
                    if (!eclipseSky.Ready) particles.Shock(heroAnchor, Clamp01(hit * 1.7f), 3.42f, hue, 1.06f);
                    matter.Spall(heroAnchor, hit, true, 1.47f);
                    ImpactPlume(heroAnchor, hit, 1.24f, true);
                    if (finish >= 0)
                    {
                        ImpactPlume(heroAnchor, finish, 1.46f, true);
                        if (!eclipseSky.Ready) particles.Opening(target, Clamp01(finish * 1.9f), hue, 1.58f);
                    }
                }
                if (finish > 1.2f) ImpactPlume(origin, finish - 1.2f, .95f, true, .78f);
                LiftStone(hit, finish);
                ShatterFloor(hit, finish);
            }
            eclipseSky.Draw(step, exit, tip, target, heroAnchor, origin, night, charge, force, shock, flash,
                sun, Sqrt(size), mouth, spark, gulp);
        }

        // Cracked paving lifts from below the scorch. A second wave of slabs rolls outward
        // from the final impact and falls back, without changing terrain or the hero's collider.
        void LiftStone(float hit, float finish)
        {
            for (int i = 0; i < 58; i++)
            {
                bool final = i >= 32;
                float k = 2.39996f * i, size = Scatter(k + 5.32f), h = Scatter(k + 1);
                float t = (final ? finish : hit) - .04f - h * (final ? .21f : .49f);
                if (t <= 0) continue;
                float fade = 1 - Ease(.63f + .36f*h, 1.37f + .19f * h, finish);
                float appear = Ease(0, .16f, t);
                if (fade < .01f) continue;
                var dir = new Vector3(Cos(k), 0, Sin(k));
                var side = Vector3.Cross(Vector3.up, dir);
                float track = final ? 1.51f + 2.19f * h : 1.13f + h * 1.47f;
                float throwTime = .47f + .52f * size;
                float lift = final ? Sin(PI * Clamp01(t / throwTime)) : 0;
                float orbit = track + (final ? (.86f + size) * (1 - Exp(-2.76f * t)) : 0);
                var p = heroAnchor + dir * orbit;
                float radius = (.148f + .376f * size * size) * (final ? 1.22f : .86f);
                p.y = floor.transform.position.y + floor.SampleHeight(p);
                p.y += radius * (-1 + 1.18f * appear * fade) + lift * (1.11f + 1.31f * h);
                float pitch = -7 + (33 + size * 34) * appear + (final ? 287 * Clamp01(t / throwTime) : 0);
                var axis = Quaternion.AngleAxis(pitch, side) * dir;
                var normal = Vector3.Cross(axis, side);
                float span = radius * fade;
                var rimPoint = p + axis * span;
                float edge = (.26f + .79f * lift) * (1 - Ease(.12f, .84f, finish));
                var hue = new Color(.065f, .041f, .086f, .13f + .34f * edge);
                matter.Carve(p - axis * span, p + normal * (.21f * span), rimPoint,
                    side, span * .84f, span * .51f, BossMatter.Surface.Stone, k, hue, 4);
                if (h > .59f && edge > .11f)
                {
                    var glow = new Color(1.83f,.29f,.054f,1.46f * edge);
                    var c = p - normal * (span * .48f);
                    matter.Carve(c - side * (span * .66f), c + axis * (span * .11f), c + side * (span * .61f),
                        axis, span * .039f, span * .103f, BossMatter.Surface.Vein, k, glow, 4);
                }
            }
        }



        void ShatterFloor(float hit, float finish)
        {
            var along = Vector3.ProjectOnPlane(origin - heroAnchor, Vector3.up).normalized;
            var across = Vector3.Cross(along, Vector3.up);
            for (int i = 0; i < 86; i++)
            {
                float k = i * 2.39996f, h = Scatter(k + 4), w = Scatter(k + 17);
                float t = (i < 58 ? hit : finish) - .05f - h * (i < 58 ? .65f : .13f);
                float speed = 2.28f + 5.76f * w;
                if (t <= 0 || t > 2 * speed / 12f) continue;
                float x = Scatter(k + 3.2f);
                var dir = across * Cos(k) + along * Sin(k);
                var p = heroAnchor + along * (i < 58 ? h * 3.2f : .27f);
                p += dir * (.57f + t * (1.2f + 2.13f * x)) + Vector3.up * (speed * t - 6 * t * t);
                float size = (.071f + .24f * x * x) * Ease(0, .057f, t) * (1 - Ease(1.18f, 1.57f, finish));
                var edge = (Vector3.up * Cos(k + 10 * t) + dir * Sin(k + 10 * t)) * size;
                var up = Vector3.Cross(dir, Vector3.up);
                matter.Carve(p - edge, p + dir * (.41f * size), p + edge, up,
                    size * .77f, size * .51f, BossMatter.Surface.Stone, k, new Color(.058f,.037f,.073f,.68f), 4);
            }
        }
    }
}
