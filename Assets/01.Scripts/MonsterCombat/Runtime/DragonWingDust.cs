using UnityEngine;

namespace OZGL4.Monsters
{
    // Ground-space impulses stay at the wing beat that created them.
    internal sealed class DragonWingDust : DragonCanvas
    {
        const int History = 56;
        struct Gust
        {
            public Vector3 foot, forward;
            public float gain, size, lift, travel;
        }

        readonly Gust[] wind = new Gust[History];
        readonly DragonVfx library;
        readonly int seed;
        int last = -1;

        public DragonWingDust(Transform parent, DragonVfx library, int slot = 0)
            : base(parent, library, library.breathShader)
        {
            this.library = library;
            seed = slot * 199;
        }

        public void Reset()
        {
            last = -1;
            System.Array.Clear(wind, 0, wind.Length);
            Hide();
        }

        static float Burst(float frame, float start, float peak, float tail) =>
            S(start, peak, frame) * S(tail, peak, frame);

        public void Entrance(Camera cam, float frame, Vector3 origin, Vector3 forward, float size)
        {
            float gain = Burst(frame, 57, 64, 76) * 1.54f * library.landingDust * library.dragonDust;
            Draw(cam, (int)frame, new Gust
            {
                foot = origin, forward = forward, gain = gain, size = size, lift = .68f, travel = 1
            });
        }

        public void Present(Camera cam, Transform[] rig, DragonCast cast, float frame, float floor,
            float pressure, float clearance, int lastFrame)
        {
            var hip = rig[15].position;
            var chest = rig[44].position;
            var scale = Vector3.Distance(rig[70].position, rig[71].position) / .155f;
            float rate = 60f / (cast.sampleRate > 0 ? cast.sampleRate : 30f);
            float t = frame * rate;
            float age = t - cast.eventFrame * rate;
            var gust = new Gust
            {
                foot = Vector3.Lerp(hip, chest, .57f),
                forward = Vector3.ProjectOnPlane(chest - hip, up).normalized,
                size = Mathf.Pow(scale, .78f) * (cast.boss ? 1.08f : 1f),
                lift = 1, travel = 1
            };
            float wake = 1;
            if (cast.kind == DragonTechnique.Power)
                gust.gain = Burst(age, -21, -7, 6) * .96f + Burst(age, -3, 3, 14) * .72f;
            else if (cast.receiverMotion)
                gust.gain = Burst(age, -4, 4, 17) * 1.34f;
            else
            {
                // The last downstroke precedes contact. Use measured toe clearance to
                // taper the moving wake into a short, lower burst between the feet.
                float remaining = (cast.landFrame - frame) * rate;
                float settle = S(12, -1, remaining) * S(.55f, .035f, clearance / Mathf.Max(scale, .1f));
                // A moving plume survives touchdown. A contact flag would cut off
                // the entire 56-frame history within one or two frames.
                wake = Mathf.Lerp(.18f, 1, S(-15, 12, remaining));
                float returning = Burst(remaining, 2, 18, 37) * S(3, 13, age);
                float launch = S(-6, -26, age);
                float air = Mathf.Max(launch, returning);
                float gain = Mathf.Max(pressure, returning * .47f);
                float strength = Mathf.Lerp(1, library.flightDust, air);
                gust.gain = gain * Mathf.Lerp(strength, 1.26f * library.landingDust, settle);
                gust.travel = Mathf.Lerp(1 + .18f * air, 1f, settle);
                gust.lift = Mathf.Lerp(1 + .13f * air, .68f, settle);
                Vector3 feet = (rig[18].position + rig[33].position + rig[48].position + rig[77].position) * .25f;
                gust.foot = Vector3.Lerp(gust.foot, feet, settle);
            }
            gust.gain *= library.DustGain(cast.boss);
            gust.foot.y = floor;
            Draw(cam, (int)t, gust, wake, S(0, 18, (lastFrame - frame) * rate));
        }

        void Draw(Camera cam, int frame, Gust current, float wake = 1, float fade = 1)
        {
            BeginFrame(cam);
            if (!cam || frame < 0) return;
            if (last > frame) last = -1;
            current.foot.y += .02f;
            // Fill skipped emission samples at a fixed 60 Hz, including 30 Hz clips.
            if (last >= 0 && frame > last + 1)
            {
                var prior = wind[last % History];
                for (int i = Mathf.Max(last + 1, frame - History + 1); i < frame; i++)
                {
                    float u = (i - last) / (float)(frame - last);
                    var g = current;
                    g.foot = Vector3.Lerp(prior.foot, current.foot, u);
                    g.gain = Mathf.Lerp(prior.gain, current.gain, u);
                    wind[i % History] = g;
                }
            }
            wind[frame % History] = current;
            last = frame;
            for (int i = Mathf.Max(0, frame - History + 1); i <= frame; ++i)
            {
                var g = wind[i % History];
                g.gain *= fade;
                if (g.lift > 1) g.gain *= wake;
                if (g.gain < .026f) continue;
                var side = Vector3.Cross(up, g.forward);
                for (int j = 0; j < 8; ++j)
                    Puff(g, j % 2 == 0 ? -side : side, frame - i, seed + i * 277 + j * 53, j < 4);
            }
            Flush();
        }

        void Puff(Gust g, Vector3 wing, int ticks, int s, bool cloud)
        {
            float age = (ticks - 2.6f * R(s + 11)) / (33 + R(s + 8) * 21);
            if (age <= 0 || age >= (cloud ? 1 : .6f)) return;
            float arc = 1 - Mathf.Pow(1 - age, 2.45f);
            var dir = (wing + g.forward * (R(s + 2) * 1.89f - 1.12f)).normalized;
            var start = g.foot + (wing * (.39f + .91f * R(s)) + g.forward * (R(s + 1) * 1.85f - 1.14f)) * g.size;
            float speed = (1.55f + R(s + 3) * 1.45f) * g.travel;
            float opacity = g.gain * S(0, .13f, age) * S(.96f, .19f, age);
            if (cloud)
            {
                float height = .054f + (.14f + .31f * R(s + 6)) * g.lift * Mathf.Sin(2.75f * age);
                var drift = g.forward * .2f * Mathf.Sin(age * 5 + R(s + 4) * 5) * age;
                var point = start + (dir * arc * speed + up * height + drift) * g.size;
                var tint = Color.Lerp(new Color(.135f, .089f, .054f), new Color(.51f, .386f, .221f), .19f + .76f * R(s + 7));
                Sprite(point, Vector3.Lerp(lens.transform.right, dir, .29f), (.28f + arc * .55f) * g.size,
                    (.11f + arc * .26f) * g.size * g.lift, tint, opacity * .46f, 6, R(s + 13) * .68f + .4f * age);
            }
            else
            {
                float rise = age * (.6f - age) * (2.25f + R(s + 9) * 4.55f) * g.lift;
                var point = start + (dir * (arc * speed * 1.08f) + up * (.024f + rise)) * g.size;
                float radius = (.017f + .026f * R(s + 10)) * g.size;
                var tint = Color.Lerp(new Color(.18f, .111f, .061f), new Color(.76f, .54f, .293f), R(s + 4));
                Sprite(point, dir + up * ((.6f - age * 2) * 1.65f), radius * 1.27f, radius * .56f,
                    tint, .96f * opacity * S(.6f, .32f, age), 5, age);
            }
        }
    }
}

