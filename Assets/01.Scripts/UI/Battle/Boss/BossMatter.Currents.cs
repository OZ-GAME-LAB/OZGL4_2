using UnityEngine;
using static UnityEngine.Mathf;
using static UnityEngine.Vector3;

namespace GameLab.UI
{
    internal sealed partial class BossMatter
    {
        // Keep a narrow, irregular solid core inside the translucent flow. The jet
        // starts behind the lip line and closes as soon as the jaw releases pressure.
        internal void Jet(Vector3 from, Vector3 end, float power)
        {
            if (power < .005f || (end - from).sqrMagnitude < .01f) return;
            var dir = (end - from).normalized;
            var across = Unit(Cross(dir, up), right);
            var high = Cross(across, dir);
            var axis = high;
            const int steps = 34;
            var dye = new Color(.434f, .124f, .926f, power);
            for (int i = 0; i <= steps; i++)
            {
                float f = i / (float)steps;
                float wave = f * 23.31f - now * 29.7f;
                float surge = .57f + .237f * Sin(wave) + .157f * Sin(f * 57 - now * 48.7f);
                float envelope = Max(0, Sin(PI * f));
                float cone = SmoothStep(0, 1, f * 6.3f);
                var drift = across * Sin(wave * .76f) + high * Cos(f * 29 - now * 24);
                var p = Vector3.Lerp(from, end, f) + drift * (.036f * envelope * power);
                float width = (.07f + cone * .049f + surge * .062f + .057f * f * f) * power;
                if (i == 0 || i == steps) width = 0;
                Section(p, dir, ref axis, width, width * (.86f + .23f * surge), f,
                    Surface.Plasma, 0, dye);
            }
        }

        internal void Sap(Vector3 start, Vector3 destination, float gain, bool casting)
        {
            if (gain <= .01f) return;
            var travel = destination - start;
            if (travel.sqrMagnitude < .01f) return;
            var cross = Unit(Cross(up, travel), right);
            var n = Unit(Cross(travel, cross), up);
            int count = casting ? 17 : 9;
            for (int j = 0; j < count; j++)
            {
                float seed = j * 2.39996f;
                float pace = casting ? 1.68f : .52f + .086f * Noise(seed + 4);
                float f = Repeat(now * pace + j * .211f + Noise(seed) * .138f, 1);
                float envelope = Sin(f * PI);
                float a = seed + f * 5.43f + .29f * Sin(now * 2.19f + seed);
                var drift = (cross * Cos(a) + n * Sin(a)) * (.119f + .39f * Noise(seed + 3));
                var p = Vector3.Lerp(start, destination, f) + (up * (casting ? .87f : .56f) + drift) * envelope;
                float r = (.048f + .048f * Noise(seed + 5)) * gain * envelope;
                var size = travel.normalized * (r * (casting ? 2.91f : 1.69f));
                if (j % 3 == 1)
                    Carve(p - size, p + n * r, p + size, n + cross * Sin(3 * now + j),
                        r * 1.44f, r * .38f, Surface.Leaf, seed, Moss(seed), 4);
                else
                    Carve(p + size, p, p - size, n, r, r, Surface.Vein, seed,
                        new Color(.71f, 1.19f, .27f, 1.04f * gain), 4);
            }
        }

        // Sap travels in short clusters. A guard turns the returning seed amber at contact.
        internal Vector3 Siphon(Vector3 host, Vector3 heart, float size, float pulse, bool reversed, bool outbound = false)
        {
            var delta = heart - host;
            if (size < .008f || delta.sqrMagnitude < .01f) return heart;
            var along = delta.normalized;
            var side = Unit(Cross(up, along), right);
            var high = Cross(along, side);
            bool warning = pulse < 0;
            float cursor = warning ? Repeat(now * .49f, 1) : Clamp01(pulse);
            float direction = outbound ? -1 : 1;
            float bow = warning ? .96f : .72f + .25f * Sin(cursor * PI);
            var light = reversed ? new Color(1.24f, .48f, .089f, 1.47f) :
                new Color(.74f, 1.11f, .212f, 1.34f);
            var vein = reversed ? new Color(.86f, .32f, .073f, .87f) : new Color(.41f, .76f, .113f, .81f);
            Vector3 Spine(float f)
            {
                float sway = .24f * Sin(now * 2.31f - f * 5.8f);
                return host + delta * f + (up * bow + side * sway) * Sin(PI * f);
            }

            // The longest drop follows the action's contact time exactly.
            int count = warning ? 4 : 3;
            for (int i = 0; i < count; ++i)
            {
                float k = i * 3.617f + 2.19f;
                float head = warning ? Repeat(cursor + i * .251f + Noise(k) * .071f, 1)
                    : cursor - i * direction * .061f;
                if (head < 0 || head > 1) continue;
                float rise = Sin(head * PI);
                float life = size * (warning ? Pow(Max(0, rise), .46f) : 1);
                float arc = (i == 0 ? 0 : .18f + .29f * Noise(k)) * rise;
                var drift = (side * Cos(k + head * 4.57f) + high * Sin(k + head * 3.61f)) * arc;
                var nose = Spine(head) + drift;
                float radius = life * (i == 0 ? (warning ? .142f : .19f) : .083f + .024f * Noise(k));
                var axis = Unit(Spine(head + .01f) - Spine(head - .01f), along) * direction;
                var tail = Spine(Clamp01(head - direction * (.056f + .031f * Noise(k)))) + drift * 1.27f;
                var bend = nose - axis * radius + high * (.066f * life);
                var tint = i == 0 ? light : Color.Lerp(vein, light, .5f * rise);
                if (i == 0)
                    Orb(nose, radius * .73f, Quaternion.identity, Surface.Vein, light, k, 7);
                Carve(nose + axis * radius, bend, tail, high, radius * .83f, radius * .71f,
                    Surface.Vein, k, tint, 7);
                if (life < .01f) continue;
                // Bracts tumble around the seed as the current changes direction.
                for (int j = 0; j < (i == 0 ? 2 : 1); ++j)
                {
                    float a = k + 2.41f * j - now * 3.26f;
                    var radial = side * Cos(a) + high * Sin(a);
                    var wing = Cross(axis, radial);
                    var hook = nose + radial * (.82f * radius);
                    var tip = tail + radial * ((.92f + .52f * Noise(j + k)) * radius);
                    var ridge = bend + radial * ((2.18f + .31f * j) * radius);
                    Carve(hook, ridge, tip, wing, radius * .59f, radius * .17f,
                        Surface.Leaf, k + j, reversed ? Resin(.62f) : Moss(k + j), 6);
                    if (i == 0) Strand(hook, ridge + radial * .29f * radius, tip, radius * .103f, vein, k + j);
                }
            }
            for (int j = 0; j < 17; ++j)
            {
                float k = j * 2.39996f;
                float progress = Repeat(now * (warning ? .39f : .89f) + Noise(k) + .13f * j, 1);
                float f = outbound ? 1 - progress : progress;
                float phase = k + now * .79f + f * 5.72f;
                var fall = side * Cos(phase) + high * Sin(phase);
                float spread = (.17f + .47f * Noise(k + 4)) * Sin(PI * f);
                float width = size * Sin(f * PI) * (.014f + .034f * Noise(k + 3));
                var p = Spine(f) + fall * spread;
                var delay = along * (-width * direction);
                Carve(p, p + fall * width + delay * 1.49f, p + delay * 5.68f, fall,
                    width, width, Surface.Vein, k, light, 4);
            }
            return Spine(cursor);
        }

        internal void Arrival(Vector3 at, float u, bool dragon, int slot)
        {
            if (u <= .001f || u >= 1) return;
            float w = SmoothStep(0, 1, Clamp01(u * 4)) * (1 - SmoothStep(0, 1, InverseLerp(.49f, 1, u)));
            var p = Ground(at);
            bool ice = dragon && slot == 2;
            for (int i = 0; i < 7; ++i)
            {
                float k = 2 * PI * i / 7 + slot;
                var n = Radial(k);
                var tangent = Radial(k + PI * .5f);
                float height = .57f + Noise(k) * .64f;
                var root = p + n * .52f - up * .14f;
                var bend = root + ((.56f + .15f * w) * n + tangent * .31f + up * (height * .69f)) * w;
                var tip = root + (tangent * .41f + n * (.38f + Noise(k + 1) * .26f) + up * height) * w;
                if (dragon)
                {
                    var shade = ice ? new Color(.059f,.25f,.41f,1.32f) : new Color(.086f,.019f,.012f,1.39f);
                    Carve(root, bend, tip, tangent, w * .231f, w * .132f, ice ? Surface.Scale : Surface.Stone, k, shade, 4);
                }
                else
                {
                    Carve(root, bend, tip, tangent, w * .186f, w * .122f, Surface.Wood, k, Bark(k, 1), 7);
                    Sprig(tip,n,k,.83f*w);
                }
            }
        }

        internal void Nest(Vector3 at, bool fire, float growth)
        {
            if (growth < .014f) return;
            for (int j = 0; j < 11; ++j)
            {
                float k = j * (PI * 2 / 11) + (fire ? .7f : .12f);
                var n = Radial(k);
                var cross = Radial(k + PI * .5f);
                var start = at + n * .4f - up * .07f;
                var tip = at + (n * (.72f + .13f * Noise(k)) + cross * .17f + up * (.16f + .23f * Noise(k + 1))) * growth;
                var bend = at + n * (.74f * growth);
                var dye = fire ? new Color(.12f,.031f,.018f,.82f) : new Color(.024f,.087f,.117f,.54f);
                Carve(start, bend, tip, cross, .191f * growth, .119f * growth,
                    fire ? Surface.Stone : Surface.Scale, k, dye, 4);
            }
        }

        internal void SplitEarth(Vector3 at, float power)
        {
            for (int i = 0; i < 14; i++)
            {
                float k = i * 2.39996f;
                float r = .116f + .13f * Noise(k + 7);
                var axis = Radial(k);
                var cross = Radial(k + PI * .5f);
                var p = Ground(at + axis * (.91f + .87f * Noise(k)));
                float motion = .5f + .5f * Sin(now * (3.4f + Noise(k)) + k);
                var q = p + up * ((.083f + .21f * motion) * power);
                var tip = q + cross * r + axis * (r * .51f);
                Carve(q - cross * r - up * .093f, q + up * r, tip, axis, r * power, r * power * .8f,
                    Surface.Stone, k, new Color(.124f, .077f, .041f, .54f + .36f * motion), 4);
            }
        }
    }
}
