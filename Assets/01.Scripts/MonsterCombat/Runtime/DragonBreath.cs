using UnityEngine;

namespace OZGL4.Monsters
{
    internal sealed class DragonBreath : DragonCanvas
    {
        // Longest trail is 46 frames in transit plus 14 frames of embers.
        const int Capacity = 64;
        struct Sample
        {
            public Vector3 mouth, foot, heading;
        }

        readonly Sample[] samples = new Sample[Capacity];
        readonly DragonVfx library;
        DragonCast cast;
        internal const int WaveGap = 42;
        internal static int Extended(int waves) => 24 * (waves - 1);
        internal static int FireEnd(int waves) => waves == 3 ? 61 + Extended(waves) : 14 + (waves - 1) * WaveGap;
        int waves;
        bool stoked;
        float[] pressure;
        int last = -1;
        public DragonBreath(Transform parent, DragonVfx library) : base(parent, library, library.breathShader)
        {
            this.library = library;
        }

        public void Reset(DragonCast cast, float[] pressure, bool flameAltar, int hits = 1)
        {
            Hide();
            this.cast = cast;
            stoked = flameAltar && cast.boss && cast.kind == DragonTechnique.Inferno;
            waves = Mathf.Clamp(hits, 1, 3);
            this.pressure = pressure;
            last = -1;
        }

        void Record(int frame, Sample next)
        {
            // Seed the complete readable window on first draw or a backwards seek.
            int first = Mathf.Max(0, frame - Capacity + 1);
            if (last < 0 || frame < last)
            {
                for (int i = first; i < frame; ++i)
                    samples[i % Capacity] = next;
            }
            else if (frame > last + 1)
            {
                Sample prev = samples[last % Capacity];
                for (int i = Mathf.Max(first, last + 1); i < frame; ++i)
                {
                    float u = (i - last) / (float)(frame - last);
                    samples[i % Capacity] = new Sample
                    {
                        mouth = Vector3.Lerp(prev.mouth, next.mouth, u),
                        foot = Vector3.Lerp(prev.foot, next.foot, u),
                        heading = Vector3.Lerp(prev.heading, next.heading, u).normalized
                    };
                }
            }

            samples[frame % Capacity] = next;
            last = frame;
        }

        Vector3 From(float stamp)
        {
            float time = Mathf.Clamp(stamp, Mathf.Max(0, last - Capacity + 1), last);
            int a = (int)time;
            return Vector3.Lerp(samples[a % Capacity].mouth, samples[Mathf.Min(last, a + 1) % Capacity].mouth, time - a);
        }

        public void Draw(Camera camera, Transform[] rig, Vector3 aim, int frame, float ground, Vector3 focus, int discharge = -1)
        {
            BeginFrame(camera);
            if (cast == null || frame < 0 || !camera || rig == null || rig.Length <= 71 || !rig[15] || !rig[44] || !rig[70] || !rig[71])
                return;
            var head = rig[70];
            var jaw = rig[71];
            float scale = Vector3.Distance(head.position, jaw.position) / .155f;
            var tip = head.position + head.rotation * new Vector3(0, .08679f, .499944f) * scale / .9027f;
            var bottom = jaw.position + jaw.rotation * new Vector3(0, -.329856f, -.084666f) * scale / .9027f;
            var mouth = Vector3.Lerp(tip, bottom, .44f);
            var hip = rig[15].position;
            var chest = rig[44].position;
            var foot = Vector3.Lerp(hip, chest, .57f);
            foot.y = ground;
            int fireFrame = stoked && discharge >= 0 ? discharge : frame;
            Record(fireFrame, new Sample { mouth = mouth, foot = foot, heading = Vector3.ProjectOnPlane(chest - hip, up).normalized });
            int elapsed = fireFrame - cast.eventFrame;
            bool massive = scale > 1.5f && (cast.kind is DragonTechnique.Dive or DragonTechnique.Plunder or DragonTechnique.Heal);
            Wash(frame, scale, massive);
            switch (cast.kind)
            {
                case DragonTechnique.Power:
                case DragonTechnique.Reflect:
                    Crest(rig, frame, elapsed);
                    break;
                case DragonTechnique.Dive:
                    Dive(mouth, aim, elapsed, ground);
                    break;
                case DragonTechnique.Plunder:
                    Plunder(mouth, aim, elapsed);
                    break;
                case DragonTechnique.Heal:
                    Heal(mouth, focus, elapsed);
                    break;
                case DragonTechnique.Gale:
                case DragonTechnique.Frost:
                case DragonTechnique.Bolt:
                case DragonTechnique.ChargedBolt:
                case DragonTechnique.Inferno:
                    Strike(mouth, aim, elapsed, scale);
                    break;
            }

            Flush();
        }

        void Crest(Transform[] rig, int frame, float age)
        {
            var chest = rig[44].position;
            var forward = Vector3.ProjectOnPlane(chest - rig[15].position, up).normalized;
            var side = Vector3.Cross(forward, up);
            var near = Vector3.Dot(side, -lens.transform.forward) > 0 ? side : -side;
            float scale = Vector3.Distance(rig[15].position, chest) / 1.48f;
            if (cast.kind == DragonTechnique.Power)
                Embers(chest, rig[66].position, forward, near, scale, frame, age);
            else
                Deflect(chest, forward, near, scale, age);
        }

        void Embers(Vector3 chest, Vector3 neck, Vector3 forward, Vector3 near, float scale, int frame, float age)
        {
            var rust = new Color(.45f, .082f, .023f);
            var core = chest + scale * (forward * .69f + near * .44f + up * .05f);
            float open = S(-25, 1, age) * S(52, 14, age);
            LightAt(core + forward * .22f + near * .29f, new Color(1, .34f, .11f), open * 4.1f, 2.57f);
            for (int i = 0; i < 54; i++)
            {
                int seed = 317 + i * 61;
                float release = -16 + i * .98f;
                float u = (age - release) / (19 + 23 * R(seed));
                if (u < 0 || u > 1) continue;
                float kind = R(seed + 2);
                float hot = S(0, .16f, u) * S(1, .39f, u) * S(-18, -4, release) * S(40, 19, release);
                var source = Vector3.Lerp(chest, neck, kind);
                var at = source + scale * (near * (.51f + R(seed + 4) * .48f)
                    + forward * (R(seed + 5) * 1.44f - .84f) + up * (R(seed + 3) * .5f - .29f));
                var drift = near * (.42f * R(seed + 8)) + forward * (R(seed + 9) * 1.45f - .99f);
                var lift = up * (.86f + 1.25f * R(seed + 1));
                at += scale * (u * lift + (1.6f - .6f * u) * u * drift);
                var ray = lift + drift * (1.6f - 1.2f * u);
                if (i % 5 == 0) Sprite(at, ray, .4f, .19f, rust, hot * .29f, 7, frame / 60f * .42f + i);
                Sprite(at, ray, .039f + .048f * kind, .017f + .008f * kind,
                    Color.Lerp(new Color(2.3f, .82f, .17f), rust, u), hot, 2, i);
            }
        }

        void Deflect(Vector3 chest, Vector3 forward, Vector3 near, float scale, float age)
        {
            float flash = S(-18, 0, age) * S(18, 6, age);
            var guard = chest + scale * (near * .74f + forward * .47f + up * .07f);
            var silver = new Color(1.18f, 1.56f, 1.87f);
            var steel = new Color(.28f, .49f, .69f);
            LightAt(guard + forward * .52f + near * .12f, steel, 1.95f * flash, 2.23f);
            for (int i = 0; i < 13; i++)
            {
                int seed = 731 + i * 131;
                float phase = age - (i < 5 ? i * .93f : 5 + R(seed) * 12);
                float duration = 16 + R(seed + 1) * 14;
                if (phase < -12 || phase > duration) continue;
                var normal = near * (.15f + .46f * R(seed + 4)) + forward * (.4f + .73f * R(seed + 2));
                var at = guard + up * (R(seed + 5) - .35f) * .92f + near * (R(seed + 6) - .5f) * .46f;
                float u = Mathf.Clamp01(phase / duration);
                var deflect = normal * 1.36f + up * (.26f + 1.08f * R(seed + 7));
                var ray = phase < 0 ? normal - up * .42f : deflect - up * .52f * u;
                at += (phase < 0 ? ray * S(0, -12, phase) * .64f
                    : deflect * (u * (2 - u)) - up * .26f * u * u) * scale;
                float shine = S(-4, 0, phase) * S(7, 0, phase);
                float gate = S(-12, -4, phase) * S(1, .25f, u);
                Sprite(at, ray, (.103f + R(seed + 8) * .186f) * (.96f - .47f * u), .022f + .018f * shine,
                    Color.Lerp(steel, silver, .48f + .52f * shine), gate * .88f, 2, i);
                if (i % 3 == 0) Sprite(at, ray, .205f, .079f, steel, shine * .81f, 3, i);
            }
        }

        void LightAt(Vector3 at, Color tone, float intensity, float radius)
        {
            lamp.transform.position = at;
            lamp.color = tone;
            lamp.range = radius;
            lamp.intensity = intensity;
            lamp.enabled = intensity > .005f;
        }

        void Wash(int index, float scale, bool massive)
        {
            if (pressure == null)
                return;
            float density = library.DustGain(cast.boss);
            float unit = Mathf.Pow(scale, .78f) * (massive ? 1.15f : 1f);
            for (int j = Mathf.Max(0, index - 49); j <= index && j < pressure.Length; j++)
            {
                float gain = pressure[j];
                if (gain < .03f)
                    continue;
                Sample sample = samples[(last - index + j) % Capacity];
                var side = Vector3.Cross(up, sample.heading);
                for (int e = 0; e < (massive ? 6 : 4); e++)
                {
                    int seed = j * 89 + e * 13;
                    float age = (index - j - R(seed + 6) * 3) / (32 + 15 * R(seed + 4));
                    if (age < 0 || age >= 1)
                        continue;
                    float k = e % 2 == 0 ? -1 : 1;
                    var drift = (side * k + sample.heading * (R(seed + 5) * 1.7f - .93f)).normalized;
                    var a = sample.foot + (side * k * (.31f + R(seed) * 1.07f) + sample.heading * (R(seed + 1) * 1.64f - .9f)) * unit;
                    float arc = 1 - (1 - age) * (1 - age);
                    var x = a + (drift * arc * (.92f + R(seed + 2) * 1.15f) + up * (.035f + (.1f + .27f * R(seed + 10)) * Mathf.Sin(age * 2.73f))) * unit;
                    float fade = S(0, .19f, age) * S(.98f, .27f, age) * gain * density;
                    if (e < 2 || e == 4)
                    {
                        var sand = Color.Lerp(new Color(.18f, .13f, .083f), new Color(.38f, .304f, .202f), R(seed + 8));
                        Sprite(x, Vector3.Lerp(lens.transform.right, drift, .26f), (.31f + .49f * arc) * unit, (.137f + .25f * arc) * unit, sand, fade * (massive ? .348f : .298f), 6, age * .31f + R(seed + 9) * .76f);
                    }
                    else if (age < .61f)
                    {
                        var grit = a + (drift * arc * 2.12f + up * (age * (.6f - age) * (1.9f + R(seed + 7) * 2.4f))) * unit;
                        Sprite(grit, drift + up * (.45f - age * 2), .043f * unit, .019f * unit, new Color(.49f, .365f, .219f), fade * .72f * S(.60f, .33f, age), 5, age);
                    }
                }
            }
        }

        void Plunder(Vector3 mouth, Vector3 target, int f)
        {
            var front = -lens.transform.forward;
            var right = lens.transform.right;
            float t = last / 60f;
            var pale = new Color(1.94f, 1.27f, .62f);
            if (f < -12 || f > 25)
                return;
            float gather = S(-12, -8, f) * S(2, -3, f);
            var aurum = new Color(1.62f, .79f, .17f);
            var bronze = new Color(.48f, .22f, .037f);
            var hook = mouth + (target - mouth).normalized * .028f;
            for (int z = 0; z < 9; z++)
            {
                float depart = -11 + .44f * z, arrival = -3 + .43f * z;
                float age = (f - depart) / (arrival - depart);
                if (age < 0 || age > 1)
                    continue;
                float u = age * (.25f + .75f * age);
                Vector3 n = up * (.29f + .44f * R(z + 40)) + right * (R(z) - .5f) * .72f;
                var at = Vector3.Lerp(target, hook, u) + n * Mathf.Sin(u * 3.14159f);
                var dir = (hook - target).normalized;
                float g = S(0, .16f, age) * S(1, .935f, age);
                float yaw = Mathf.Cos(z * 1.8f + age * 5.5f);
                Sprite(at - dir * .14f, dir, .3f, .065f, bronze, .6f * g, 10, t + z);
                Sprite(at, dir + up * (R(z) * 1.2f), .075f, .028f + .045f * Mathf.Abs(yaw), aurum, g, 9, z);
                Sprite(at + up * .028f, dir, .061f, .015f, pale, g * (.44f + .45f * Mathf.Abs(yaw)), 2, z);
            }

            float close = S(-6, -1, f) * S(5, -1, f);
            LightAt(hook + front * .19f, aurum, close * 1.61f, .71f);
            for (int z = 0; z < 13; z++)
            {
                float a = (f + 3 - z * .29f) / 15;
                if (a < 0 || a > 1)
                    continue;
                var v = right * (R(z + 6) - .6f) + up * (.35f + .67f * R(z));
                Sprite(From(cast.eventFrame - 1) + v * (.56f * a) - up * .68f * a * a, v - up * 1.6f * a, .043f, .013f, aurum, S(1, .08f, a), 2, z);
            }

            Sprite(target + up * .06f, right, .22f, .24f, bronze, gather * .43f, 7, t);
        }

        void Dive(Vector3 mouth, Vector3 target, int f, float floor)
        {
            var front = -lens.transform.forward;
            var right = lens.transform.right;
            float t = last / 60f;
            var coal = new Color(.043f, .032f, .03f);
            var rust = new Color(.45f, .082f, .023f);
            var ember = new Color(1.54f, .37f, .069f);
            var pale = new Color(1.94f, 1.27f, .62f);
            if (f < -17 || f > 76)
                return;
            float inhale = S(-17, -1, f) * S(24, 17, f);
            var jet = (target - mouth).normalized;
            var side = Vector3.Cross(jet, up).normalized;
            var transverse = Vector3.Cross(jet, side).normalized;
            float flare = S(14, 18, f) * S(46, 29, f);
            LightAt(flare > inhale ? target - jet * .5f : mouth + jet * .04f, ember, (flare > inhale ? flare * 4.2f : inhale * 2.8f), flare > inhale ? 2.5f : 1.46f);
            Sprite(mouth + jet * .12f, jet, .27f, .13f, ember, inhale * .76f, 4, t * 1.6f);
            for (int z = 0; z < 70; z++)
            {
                float emit = z * .34f, age = f - emit;
                if (age < 0 || age > 24)
                    continue;
                float q = Mathf.Clamp01(age / 16), osc = z * 2.39f;
                var n = side * Mathf.Sin(osc) + transverse * Mathf.Cos(osc);
                var src = Vector3.Lerp(mouth, From(last - age), S(0, .58f, q));
                float radius = .088f + (.41f + .31f * R(z)) * q + .15f * Mathf.Sin(q * 3.14f);
                var at = Vector3.Lerp(src, target, q) + n * radius * (.12f + .67f * q) * R(z + 43) + up * (Mathf.Max(0, age - 16) * .041f);
                float g = S(-1, 1.2f, age) * S(23, 14, age) * S(23, 13, emit);
                if (z % 3 == 0)
                    Sprite(at + n * radius, jet, 1.36f * radius, radius * 1.19f, coal, .74f * g, 7, t + z);
                Sprite(at, jet + n * .19f, radius * 1.7f, radius * 1.33f, rust, g * .96f, 7, t * 1.1f + z * .34f);
                Sprite(at, jet + n * .23f, radius * 1.46f, radius * .81f, ember, g * .79f, 10, t + z * .39f);
                if (z % 3 == 0)
                    Sprite(at - n * radius * .23f, jet, radius * 1.43f, radius * .51f, pale, g * .68f, 4, t + z);
                if (z % 2 == 0)
                    Sprite(at + n * 1.68f * radius, jet + n * .6f, .123f, .012f, ember, g, 2, z);
            }

            for (int z = 0; z < 70; z++)
            {
                float age = (f - 16 - z * .21f) / (20 + R(z) * 21);
                if (age < 0 || age > 1)
                    continue;
                var dx = right * (R(z + 18) - .51f) * 2.15f + front * (R(z + 54) - .5f) * 1.46f;
                var v = dx + up * (.48f + .95f * R(z));
                var at = target + v * age * 2.13f - up * 2.56f * age * age;
                at.y = Mathf.Max(floor + .06f, at.y);
                float g = S(1, .11f, age);
                if (z % 4 == 0)
                    Sprite(at, v, .77f, .54f, coal, g * .84f, 7, t + z);
                if (z % 3 == 0)
                    Sprite(at, up + dx * .4f, .52f, .29f, rust, g * .89f, 7, t * 1.5f + z);
                Sprite(at, v - up * age * 2, .094f, .016f, z % 2 == 0 ? pale : ember, g, 2, t);
            }
        }

        void Heal(Vector3 mouth, Vector3 ally, int f)
        {
            var front = -lens.transform.forward;
            var right = lens.transform.right;
            float t = last / 60f;
            if (f < -31 || f > 65)
                return;
            var hue = new Color(.188f, .535f, .433f);
            var glimmer = new Color(.72f, 1.06f, .76f);
            var fog = new Color(.075f, .222f, .183f);
            float casting = S(-28, -14, f) * S(2, -8, f), impact = S(-4, 5, f) * S(49, 18, f);
            var landing = ally + front * .52f + up * .17f;
            landing += -right * .19f + front * .12f - up * .235f;
            LightAt(impact > casting ? landing + up * .11f : mouth + front * .12f, hue, (impact > casting ? impact * 3.25f : casting * 1.37f), impact > casting ? 1.78f : .91f);
            for (int z = 0; z < 47; z++)
            {
                float depart = -25 + z * .42f;
                float flight = 25;
                float u = (f - depart) / flight;
                if (u < 0 || u > 1)
                    continue;
                float r = u * (.64f + .36f * u);
                var src = Vector3.Lerp(mouth, From(cast.eventFrame + depart), S(.03f, .38f, u));
                var n = front * (R(z + 11) - .5f) + up * (R(z + 4) - .5f) + right * (R(z + 16) - .5f);
                var dir = (landing - src).normalized;
                var at = Vector3.Lerp(src, landing, r) + (n * (.58f) + up * (.21f)) * Mathf.Sin(3.14159f * u);
                float g = S(-.04f, .11f, u) * S(1, .79f, u) * S(48, 32, z);
                float radius = .082f + .19f * u;
                if (z % 2 == 0)
                    Sprite(at, dir, radius * 1.86f, radius * 1.31f, fog, g * .77f, 7, t * .94f + z * .53f);
                Sprite(at, dir, .25f, .086f, hue, g * .65f, 10, t * .9f + z * .28f);
                if (z % 3 == 0)
                    Sprite(at, dir + n * .24f, .049f, .013f, glimmer, g * .93f, 2, t);
            }

            for (int z = 0; z < 41; z++)
            {
                float age = (f + 3 - z * .48f) / (21 + R(65 + z) * 18);
                if (age < 0 || age >= 1)
                    continue;
                float side = z % 2 == 0 ? -1 : 1;
                float a = R(z + 17) * .69f + .24f;
                float fall = age * 1.06f;
                var at = landing + right * (side * a * (.27f + Mathf.Sin(age * 2.36f))) + up * (fall - .38f + R(z) * .34f) + front * .28f;
                var v = up + right * (side * .26f);
                float g = S(0, .17f, age) * S(1, .47f, age);
                if (z % 2 == 0)
                    Sprite(at, v, .31f, .21f, fog, g * .51f, 7, t + z);
                Sprite(at, v, .084f, .022f, Color.Lerp(hue, glimmer, R(z + 4)), .88f * g, 10, t + z);
            }
        }

        void Strike(Vector3 mouth, Vector3 aim, int f, float sc)
        {
            bool fire = cast.kind == DragonTechnique.Inferno, wind = cast.kind == DragonTechnique.Gale, magic = cast.kind == DragonTechnique.Frost, thorn = cast.kind == DragonTechnique.ChargedBolt;
            bool acid = thorn || cast.kind == DragonTechnique.Bolt;
            bool elite = cast.elite;
            float transit = cast.hitFrame - cast.eventFrame;
            float end = stoked ? FireEnd(waves) : fire ? 61 : wind || thorn ? 9 : magic ? 5 : 6;
            if (transit <= 0 || f < -(fire ? 26 : 12) || f > end + transit + 42)
                return;
            Vector3 axis = (aim - mouth).normalized;
            var side = Vector3.Cross(axis, up).normalized;
            var ortho = Vector3.Cross(side, axis);
            Color shade = fire ? new Color(.39f, .051f, .011f) : magic ? new Color(.065f, .21f, .32f) : acid ? new Color(.095f, .19f, .054f) : new Color(.16f, .092f, .052f);
            Color rim = fire ? new Color(1.53f, .29f, .033f) : magic ? new Color(.27f, .62f, .87f) : acid ? new Color(.42f, .68f, .19f) : new Color(.84f, .55f, .31f);
            var hot = Color.Lerp(rim, fire ? new Color(2.5f, 1.22f, .29f) : new Color(1.1f, 1.05f, .88f), .72f);
            var soot = Color.Lerp(new Color(.024f, .019f, .018f), shade, .11f);
            float gain = S(fire ? -24 : -11, 0, f) * (1 - S(end - 3, end + 6, f));
            float power = fire ? 1.68f : thorn ? 1.27f : elite ? 1.12f : 1;
            // Each pressure peak travels with the embers that left the mouth on
            // its beat. Keep the hot center narrow and flare only the outer fire.
            float Pulse(float launched)
            {
                int i = Mathf.Clamp(Mathf.RoundToInt(launched / WaveGap), 0, waves - 1);
                float d = launched - i * WaveGap - 1;
                return (i == 2 ? 1.24f : 1) * S(-5, 0, d) * S(14, 2, d);
            }
            if (stoked)
            {
                power *= 1.24f;
                rim = Color.Lerp(rim, new Color(1.94f, .195f, .013f), .58f);
                hot = new Color(2.42f, 1.32f, .53f);
            }
            var near = mouth + axis * sc * (fire ? -.016f : .016f);
            if (wind)
                hot = Color.Lerp(rim, hot, .66f);
            Vector3 PathAt(float u, float age)
            {
                if (age <= 0)
                    return near;
                var from = Vector3.Lerp(near, From(last - age), S(.035f, fire ? .42f : .37f, u));
                // 퍼진 불꽃의 앞부분이 실제 피격보다 먼저 몸을 덮지 않게 끝에서 모은다.
                if (fire)
                    u -= .078f * S(.44f, .86f, u) * (1 - S(.86f, 1, u));
                return Vector3.Lerp(from, aim, u);
            }

            float push = f - transit;
            float punch = S(-1, 1, push) * (1 - S(fire ? end - 6 : 2, fire ? end + 2 : 10, push));
            bool impact = punch > gain * .85f;
            LightAt(impact ? aim - axis * .51f : near + axis * .06f, rim, (impact ? 2.5f * punch : 2 * gain) * power, (impact ? 1.62f : .86f) * power);
            float t = last * .042f;
            if (!fire)
                gain *= .82f;
            Sprite(near, axis, .28f * sc, .17f * sc, rim, gain * (fire ? .58f : .38f), 3, t);
            Sprite(near + axis * .077f * sc, axis, .19f * sc, .085f * sc, hot, gain * .89f, 4, t);
            if (fire)
                Sprite(near, axis, .21f * sc, .113f * sc, rim, gain * .86f, 1, t * .8f);
            Vector3 Normal(int a) => side * Mathf.Cos(a * 2.4f) + ortho * Mathf.Sin(a * 2.4f);
            if (fire)
            {
                float core = S(-2, 3, f) * S(end + 1, end - 5, f);
                Sprite(near + axis * .139f * sc, axis, .264f * sc, .065f * sc, hot, .93f * core, 4, t * .59f);
                Sprite(near + axis * .205f * sc, axis, .29f * sc, .11f * sc, rim, .62f * core, 4, t * 1.21f);
                // 순간적인 불빛은 남기고 방패 앞에 머무는 연기와 열기만 줄인다.
                float taper = .34f * (1 - .62f * S(-5, 0, push) * (1 - S(1, 10, push)));

                if (stoked)
                {
                    // Sparks converge just inside the jaws. Leave the teeth readable as the jet opens.
                    float draw = S(-24, -10, f) * S(3, -3, f);
                    for (int j = 0; j < 34 && draw > 0; j++)
                    {
                        int seed = 757 + j * 7;
                        float u = (f + 24 - R(seed) * 14) / (7 + R(seed + 1) * 7);
                        if (u <= 0 || u >= 1) continue;
                        var v = Normal(j) + axis * (.12f + R(seed + 3) * .54f);
                        var ember = near + sc * (v * ((1 - u) * (.21f + .48f * R(seed + 2))) + axis * .045f);
                        Sprite(ember, -v, .062f * sc, .009f * sc, Color.Lerp(rim, hot, u),
                            draw * S(0, .27f, u) * S(1, .75f, u), 2, t + j);
                    }
                    float peak = Pulse(f) * core;
                    Sprite(near + axis * (.075f * sc), axis, .34f * sc, .166f * sc, hot, .65f * draw + .48f * peak, 1, t);
                    Sprite(near + axis * (.195f * sc), axis, .44f * sc, .089f * sc, hot, .77f * peak, 4, t * .72f);
                    Sprite(near, axis, .39f * sc, .26f * sc, rim, .56f * draw, 3, t * .95f);
                }

                for (int z = 0; z * .84f <= end; z++)
                {
                    float age = (f + .35f - z * .84f);
                    if (age < 0 || age > transit + 14)
                        continue;
                    float s = Mathf.Min(1, age / transit);
                    var n = Normal(z);
                    float w = (Mathf.Lerp(.59f, 1, S(0, .26f, s))) * (fire ? .65f : .46f) * (.24f + 1.04f * s) * (.77f + R(z) * .61f);
                    if (stoked) w *= 1 + (.48f + .46f * Pulse(z * .84f)) * S(.018f, .46f, s);
                    w *= 1 - taper * S(.63f, .99f, s);

                    float life = S(-1, 2, age) * (1 - S(transit - 2, transit + 14, age)) * S(end + 1, end - 6, z * .84f);
                    Vector3 p = PathAt(s, age) + n * w * .31f + up * (.105f * Mathf.Sin(s * 3.14f) + Mathf.Max(0, age - transit) * .034f);
                    Sprite(p + n * w * .7f + up * .14f, axis, w * 1.88f, w * 1.48f, soot, life * .51f, 0, t + z * .89f);
                    Sprite(p + n * w * .19f, axis + n * .32f, w * 1.53f, w * 1.24f, shade, life * .96f, 1, t + z * .58f);
                }

                for (int z = 0; z * .61f <= end; z++)
                {
                    float age = f + .4f - z * .61f;
                    if (age < 0 || age > transit + 4)
                        continue;
                    float s = Mathf.Min(1, age / transit);
                    float w = (Mathf.Lerp(.62f, 1, S(0, .29f, s))) * (fire ? .65f : .44f) * (.27f + .88f * s) * (.68f + R(z + 55) * .7f);
                    float crest = stoked ? Pulse(z * .61f) : 0;
                    if (stoked) w *= 1 + (.48f + .43f * crest) * S(.026f, .5f, s);
                    w *= 1 - taper * .9f * S(.65f, 1, s);

                    var n = Normal(z + 30);
                    var p = PathAt(s, age) + n * w * .28f + up * .105f * Mathf.Sin(s * 3.14f);
                    float life = S(-.45f, 1.6f, age) * S(transit + 4, transit - 2, age) * S(end + 2, end - 4, z * .61f);
                    Sprite(p, axis + n * .43f, w * 1.65f, w * 1.02f, rim, life * .66f, 4, t + z * .65f);
                    if (z % 2 == 0)
                        Sprite(p - n * w * .3f, axis, w * 1.3f, w * .66f, hot, life * .59f, 4, t + z * .37f);
                    if (stoked)
                    {
                        // Larger tongues move with the parcel of fire, never ahead of the combat hit.
                        float roll = (.84f + .16f * Mathf.Sin(z * .36f + s * 2.3f)) * S(.04f, .33f, s);
                        float heat = life * roll * S(1.02f, .76f, s);
                        var shear = side * Mathf.Cos(.32f * z + s * 3) + ortho * Mathf.Sin(.32f * z + s * 3);
                        var spine = PathAt(s, age) + up * (.105f * Mathf.Sin(s * 3.14f));
                        var fringe = spine + shear * (w * (.69f + .45f * R(z + 119)));
                        Sprite(fringe, axis + shear * .48f, .97f * w, .54f * w, rim, .74f * heat, 7, t * 1.3f + z);
                        if (crest > .01f)
                        {
                            var eddy = Vector3.Cross(axis, shear);
                            var tongue = spine + (shear + eddy * .37f) * (w * .84f);
                            Sprite(tongue, axis + eddy * .65f, w * .98f, w * .48f,
                                new Color(1.48f, .118f, .009f), .76f * heat * crest, 7, z * .91f + t);
                            Sprite(spine - eddy * (.09f * w), axis, 1.16f * w, .36f * w,
                                hot, .66f * life * crest, 4, .81f * z + t);
                        }
                        if ((z & 1) == 0)
                            Sprite(spine + shear * (.18f * w), axis, 1.32f * w, .59f * w,
                                new Color(2.57f, 1.28f, .36f), .54f * life, 4, t * 1.17f + z);
                    }
                    if (z % 3 == 1)
                        Sprite(p + n * w * 1.45f, axis + n * .25f, .085f, .016f, rim, life * .9f, 2, t);
                }
            }
            else
            {
                float lead = Mathf.Clamp01(f / transit);
                var center = PathAt(lead, f);
                float opening = S(-.3f, wind ? 3.4f : 3, f);
                float fade = S(-1, 1, f) * S(transit + 3, transit - 1, f) * opening;
                for (int z = 0; z < 39; z++)
                {
                    float age = f - z * end / 39f;
                    if (age < 0 || age > transit + 8)
                        continue;
                    float u = Mathf.Clamp01(age / transit);
                    float size = (.06f + .24f * u) * power;
                    var n = Normal(z);
                    var p = PathAt(u, age) + n * size * (R(z) * .77f + .19f);
                    float a = S(-.3f, 1.1f, age) * S(transit + 4, transit - .8f, age) * S(end + .3f, end * .51f, z * end / 39f);
                    Sprite(p + n * size * .2f, axis + n * .38f, size * 1.8f + .13f, size * 1.37f, wind ? new Color(.22f, .15f, .093f) : shade, a * .58f, 0, t + z * .69f);
                    if (z % 2 == 0)
                        Sprite(p, axis + n * .23f, size * (magic ? 2.6f : 1.55f), size * (acid ? .8f : .57f), rim, a * .38f, 4, t + z);
                    if (z % 3 == 0)
                        Sprite(p + n * size * .6f, axis + n * .24f, (wind ? .13f : .083f) * power, (acid ? .042f : .018f) * power, Color.Lerp(shade, hot, R(z + 12)), a * .92f, acid ? 1 : 5, t);
                }

                if (f < 4)
                {
                    float dist = Vector3.Distance(center, near);
                    Sprite((near + center) * .5f, axis, dist * .53f, .075f * sc, rim, S(0, 1, f) * S(4, 2, f) * .75f, 4, t);
                }

                if (wind)
                {
                    var right = Vector3.Cross(lens.transform.forward, axis).normalized;
                    float width = (elite ? .52f : .39f) * S(-1, transit * .63f, f);
                    float cut = S(-1, 1, f) * S(transit + 5, transit, f) * (.68f * opening);
                    for (int z = -7; z <= 7; z++)
                    {
                        float x = z / 7f;
                        var front = center + right * width * x - axis * (.07f + .28f * x * x) * opening;
                        Sprite(front, axis - right * x * .5f, .34f * power, .134f, rim, cut * .53f, 4, t + x);
                        Sprite(front, right - axis * x * 1.25f, .11f, .039f, hot, cut * (1 - .53f * x * x) * .79f, 2, t);
                        if (z % 2 == 0)
                            Sprite(front - axis * .21f, axis - right * x * .3f, .41f, .022f, rim, cut * .88f, 2, t);
                    }

                    Sprite(center - axis * .23f, axis, .55f * power * opening, .24f * opening, hot, cut * .73f, 4, t);
                }
                else if (magic)
                {
                    Sprite(center - axis * .19f, axis, .56f * power, .065f, hot, fade, 5, t);
                    Sprite(center - axis * .4f, axis, .91f * power, .12f, rim, fade * .85f, 4, t);
                    for (int z = 0; z < 5; z++)
                        Sprite(center - axis * (.12f + R(z) * .63f) + Normal(z) * .138f, axis + Normal(z) * .1f, .14f * power, .028f, rim, fade * .84f, 5, t);
                }
                else if (thorn)
                {
                    Sprite(center - axis * (.25f * opening), axis, .69f * opening, .146f, hot, fade, 5, t);
                    Sprite(center - axis * (.42f * opening), axis, .87f * opening, .26f, rim, .70f * fade, 4, t);
                    for (int z = 0; z < 7; z++)
                    {
                        var n = Normal(z);
                        var off = n * (.15f + .19f * Mathf.Sin(lead * 3.14f)) - axis * (.41f + .3f * R(z));
                        Sprite(center + off * opening, axis + n * (.5f - lead), .32f * opening, .056f, rim, fade * .95f, 5, t);
                    }
                }
                else
                {
                    for (int z = 0; z < 6; z++)
                        Sprite(center - Normal(z) * .12f - axis * (.09f + .32f * R(z)), axis + Normal(z) * .17f, .26f * power, .087f * power, z == 0 ? hot : rim, fade * .81f, z % 2 == 0 ? 4 : 5, t + z);
                }
            }

            if (push >= 0)
            {
                Sprite(aim, side, .63f * power, .49f * power, rim, .47f * punch, 3, t);
                int count = stoked ? Mathf.CeilToInt(end * .94f) : fire ? 48 : thorn ? 27 : 16;
                if (stoked)
                {
                    float spark = Pulse(push) * punch;
                    Sprite(aim - axis * .34f, side, .91f * power, .36f * power, hot, .51f * spark, 3, t * .73f);
                    Sprite(aim, up, .54f * power, .39f * power, rim, .61f * spark, 7, t);
                }
                for (int z = 0; z < count; z++)
                {
                    float a = push - (fire ? z * end / count : z * .23f);
                    if (a < 0 || a > 30)
                        continue;
                    float age = a / 30f;
                    var n = Normal(z + 8);
                    var vel = n * (.42f + .85f * R(z)) + up * (.19f + .4f * R(z + 3)) - axis * (.24f + .53f * R(z + 74));
                    var p = aim + vel * (age * 1.72f) - up * 1.5f * age * age;
                    float fade = S(1, .14f, age);
                    if (z % 3 == 0)
                        Sprite(p, vel, .43f * power, .34f * power, soot, fade * .65f, 0, t + z);
                    Sprite(p, vel - up * age * 1.4f, (.082f + R(z + 65) * .059f) * power, .024f * power, z % 3 == 0 ? hot : rim, fade * .89f, magic ? 5 : 2, t);
                    if (thorn && z % 2 == 0)
                        Sprite(p + vel * age, vel, .185f, .029f, rim, fade, 5, t);
                    if (z % 3 == 2)
                        Sprite(p, vel, .26f * power, .18f * power, shade, fade * .7f, 1, t + z);
                }
            }
        }
    }
}
