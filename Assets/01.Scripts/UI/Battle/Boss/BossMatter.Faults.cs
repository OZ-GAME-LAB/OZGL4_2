using UnityEngine;
using static UnityEngine.Mathf;
using static UnityEngine.Vector3;

namespace GameLab.UI
{
    internal sealed partial class BossMatter
    {
        // A fissure has a broken shoulder on both sides and a thin, recessed core.
        // Reuse the same samples per strike so the crust never skates across the floor.
        void Fault(Vector3 start, Vector3 end, float seed, float gain, bool lava, float wave, bool branch = false)
        {
            if (gain < .025f) return;
            var direction = Unit(end - start, forward);
            var flank = Unit(Cross(up, direction), right);
            int cuts = branch ? 7 : lava ? 13 : 21;
            var prev = Ground(start);
            int lastRow = -1;
            for (int j = 0; j <= cuts; j++)
            {
                float f = j / (float)cuts;
                float k = seed + j * 6.7181f;
                float r = Noise(k);
                float waveHeight = Max(0, Sin(f * PI));
                float thin = Pow(waveHeight, .44f);
                float bend = lava ? .109f * waveHeight + .013f * (r - .5f) :
                    (.118f * Sin(12 * f + seed) + .071f * Sin(23 * f + seed * .4f) + (r - .5f) * .21f) * thin;
                if (branch) bend *= .46f;
                var floorPoint = Ground(Vector3.Lerp(start, end, f) + flank * bend);
                var here = floorPoint + up * (lava ? .063f : .048f);
                float flash = SmoothStep(0, 1, 1 - Abs(f - wave) * 3.08f);
                float heat = (.47f + .53f * flash) * (.72f + .28f * gain);
                float span = gain * thin * (lava ? .091f : .116f) * (.77f + .62f * r);
                if (branch && j == 0) span = .062f * gain;
                int row = points.Count;
                for (int h = -3; h <= 3; ++h)
                {
                    float x = h / 3f;
                    float lip = Abs(h) == 2 ? .041f : Abs(h) == 1 ? .008f : 0;
                    float ragged = .81f + .46f * Noise(k + (h < 0 ? -.84f : 2.94f));
                    var p = here + flank * (x * span * ragged);
                    p.y += gain * thin * (lip * (.61f + r) - (Abs(h) == 3 ? .069f : 0));
                    var n = Unit(up + flank * (h == 0 ? 0 : (Abs(h) == 2 ? -.41f : .47f) * Sign(h)), up);
                    Vertex(p, n, x, f, Surface.Scar, seed, new Color(lava ? 1 : 0, flash, thin, heat));
                }
                // A lateral spur can add extra triangles between the two rows.
                if (lastRow >= 0)
                {
                    for (int rift = 0; rift < 6; rift++)
                    {
                        int a = lastRow + rift, b = row + rift;
                        Tri(a, b, a + 1);
                        Tri(b, b + 1, a + 1);
                    }
                }
                lastRow = row;
                if (!branch && j > 1 && j < cuts - 1 && r > (lava ? .81f : .49f))
                {
                    float which = Noise(k - 3) > .51f ? 1 : -1;
                    var offset = flank * which;
                    var ledge = here + offset * (span * .89f);
                    var step = (floorPoint - prev) * (.64f + .23f * r);
                    float rise = span * (lava ? .23f : .47f + .54f * Noise(k + 1) + .29f * flash);
                    var foot = ledge - up * (span * .71f + .045f);
                    var lip = ledge + up * rise + offset * span * .29f;
                    if (!lava && j % 4 == 0)
                    {
                        var split = floorPoint + (offset * (.56f + Noise(k + 5) * .46f) + direction * .42f);
                        Fault(floorPoint, split, k + .19f, gain * .51f, false, wave - f, true);
                    }
                    Carve(foot - step, lip * 2 - foot, foot + step * .48f, flank, span * .88f, span * .63f,
                        Surface.Stone, k, new Color(.065f, .049f, .023f, lava ? .33f + .43f * flash : .046f + .19f * flash), 3);
                }
                prev = floorPoint;
            }
        }

        // Soil rolls out from the point of contact. Each root or vein stays planted
        // where it first broke through, including the trailing end of the wave.
        internal Vector3 Uproot(Vector3 source, Vector3 target, float travel, float recovery, bool resin, bool broken)
        {
            var forward = Unit(ProjectOnPlane(target - source, up), Vector3.forward);
            var side = Cross(up, forward);
            float front = travel + 1.41f * recovery;
            var crown = Ground(Vector3.Lerp(source, target, travel));
            var last = Ground(source);
            float previous = 0;
            const int steps = 18;
            for (int j = 0; j <= steps; ++j)
            {
                float f = (j + (j > 0 && j < steps ? (Noise(j * 1.71f) - .5f) * .752f : 0)) / steps;
                float k = (j + 3.69f) * 5.671f;
                float u = front - f;
                if (u < -.061f) break;
                float rise = SmoothStep(0, 1, InverseLerp(-.06f, .111f, u));
                float fade = 1 - SmoothStep(0, 1, InverseLerp(.246f, .983f, u));
                float size = rise * fade;
                float wave = Sin(f * 11 + (resin ? 1.31f : 0));
                var p = Ground(Vector3.Lerp(source, target, f) + side * (.23f * wave + (Noise(k) - .5f) * .19f));
                if (size > .004f)
                {
                    float sign = Noise(k + 5) > .64f ? -1 : 1;
                    var n = side * ((j % 2 == 0 ? 1 : -1) * sign);
                    float weight = .71f + .67f * Noise(k + 7);
                    float swell = Sin(PI * Clamp01((u + .038f) * 1.99f));
                    var stone = new Color(.069f, .046f, .022f, .27f * swell);
                    var glow = resin ? Resin(.92f + 1.83f * swell) : new Color(.32f, .98f, .043f, .79f + swell);
                    var a = last - forward * .21f + up * (previous * .26f - .13f);
                    var b = p + forward * .25f + up * (size * .264f - .13f);
                    var bend = (a + b) * .5f + (up * .17f + n * .115f) * size;
                    Carve(a, bend, b, side, size * .237f, size * .183f,
                        resin || broken ? Surface.Stone : Surface.Wood, k, resin || broken ? stone : Bark(k, 1.27f), 5);
                    if (!broken)
                        Strand(a, bend + up * .294f, b, .042f * size, glow, k);
                    var root = p - up * .19f;
                    var slab = root - n * (.19f + .49f * Noise(k + 1));
                    float outcrop = size * weight;
                    float skew = Noise(k + 11) - .5f;
                    Carve(slab - forward * .29f, slab - n * size * .49f + up * (size * .67f),
                        slab + forward * (.31f + skew * .34f) + n * (.4f * skew),
                        n + forward * skew, .23f * outcrop, .18f * outcrop, Surface.Stone, k, stone, 4);
                    if (broken)
                    {
                        Carve(root, root + (up + forward * skew) * outcrop * .53f,
                            root + (n * (.66f + skew * .27f) + up * .49f) * outcrop,
                            side + forward * skew, outcrop * .31f, .169f * outcrop, Surface.Stone, k, stone, 4);
                    }
                    else if (resin)
                    {
                        float s = size * (.69f + .73f * Noise(k + 3));
                        var seat = root + n * ((.31f + skew * .37f) * s);
                        var blade = forward * (.27f + .52f * Noise(k + 5)) + n * (.23f + .71f * skew)
                            + up * (.63f + Noise(k) * .54f);
                        var tip = seat + blade * s;
                        var flank = seat + (n * (.14f + .57f * skew) + up * .29f) * s;
                        var color = new Color(.43f, .089f, .017f, .44f + .62f * swell);
                        Carve(seat - forward * .27f, flank, tip, n + forward * skew, .189f * s, .137f * s,
                            Surface.Amber, k, color, 4);
                        Strand(seat, flank - n * (.23f * s), tip, .027f * s, glow, k);
                        if (j % 3 != 0)
                        {
                            var chip = seat + (blade * .52f + n * .36f - forward * .21f) * s;
                            Carve(seat, flank, chip, forward, .102f * s, .073f * s, Surface.Amber, k + 1.37f, color, 4);
                        }
                    }
                    else if (j % 3 != 1)
                    {
                        float s = size * (.72f + .41f * Noise(k + 3));
                        var seat = root - forward * .29f;
                        var bow = seat + (n * 1.19f + up * 1.51f) * s;
                        var tip = seat + (forward * 1.07f + n * .53f + up * .62f) * s;
                        Carve(seat, bow, tip, n, .169f * s, .138f * s, Surface.Wood, k, Bark(k, 1.41f), 9);
                        Strand(seat, bow + (up - n) * .199f * s, tip, .036f * s, glow, k);
                        var joint = (seat + 2 * bow + tip) * .25f;
                        var thorn = joint + (up * .596f + n * .419f + forward * .288f) * s;
                        Carve(joint - forward * .17f, joint + up * .32f * s, thorn, n, .097f * s,
                            .102f * s, Surface.Wood, k, Bark(k, 1.16f), 5);
                        Sprig(joint + n * .06f * size, n, k, s * .92f);
                    }
                }
                previous = size;
                last = p;
            }
            return crown;
        }

        // A low ridge of loose soil travels from the stamping foot to the fault.
        // Individual rocks only lift and settle where they are embedded.
        internal void ShockFront(Vector3 foot, Vector3 at, float front)
        {
            if (front <= 0 || front >= 2.05f) return;
            var along = Unit(ProjectOnPlane(at - foot, up), forward);
            var side = Cross(up, along);
            const int count = 12;
            for (int i = 0; i < count; i++)
            {
                float k = i * 4.19f + .67f;
                float f = (i + .46f + .3f * Noise(k)) / count;
                float u = front - f;
                if (u <= 0 || u >= 1) continue;
                float rise = SmoothStep(0, 1, u * 4.8f) * (1 - SmoothStep(0, 1, InverseLerp(.22f, 1, u)));
                float skew = Noise(k + 3) - .5f;
                float radius = (.19f + .21f * Noise(k + 1)) * rise;
                var seat = Ground(Vector3.Lerp(foot, at, f) + side * (skew * .63f)) - up * .11f;
                var bow = seat + (up * 1.86f + side * skew) * radius;
                Carve(seat - along * .38f, bow, seat + along * .43f, side, radius, radius * .59f,
                    Surface.Stone, k, new Color(.064f, .041f, .018f, .18f * rise), 4);
            }
        }

        internal void Tremor(Vector3 target, Quaternion yaw, int remaining, float gain, bool quake)
        {
            if (gain < .02f || remaining <= 0) return;
            var ahead = yaw * forward;
            var x = yaw * right;
            float pulse = Repeat(now * (quake ? 1.16f : .83f), 1) * 1.72f - .32f;
            for (int i = 0; i < remaining; i++)
            {
                float angle = i == 0 ? .08f : i == 1 ? -1.48f : 2.12f;
                var dir = Unit(ahead + x * angle, ahead);
                var from = target - dir * (i == 0 ? 3.42f : i == 1 ? 2.74f : 2.36f);
                var tip = target + dir * (i == 0 ? 1.68f : i == 1 ? 2.05f : 2.42f);
                Fault(from, tip, 2.91f + i * 51.32f, gain, false, pulse - .097f * i);
                if (quake)
                {
                    var branch = Vector3.Lerp(from, tip, .32f);
                    Fault(branch, branch + Cross(dir, up) * 1.76f, 4.68f - i, gain * .67f, false, pulse - .26f);
                }
            }
        }

        // Soil lifts in place. Stagger the tips down the buried trunk instead of
        // sliding a single crest from the impact to the boss's feet.
        internal void Burrow(Vector3 from, Vector3 home, float phase)
        {
            if (phase < .075f || phase >= 1) return;
            var path = ProjectOnPlane(home - from, up);
            if (path.sqrMagnitude < .25f) return;
            var along = path.normalized;
            var side = Cross(up, along);
            for (int i = 0; i < 16; i++)
            {
                float k = 7.13f * i + .37f;
                float sign = (i & 1) == 0 ? -1 : 1;
                float u = Clamp01((i + .98f * Noise(k + 4) - .48f) / 15f);
                float wild = Noise(k);
                float delay = .081f + u * .414f + wild * .032f;
                float age = (phase - delay) / (.408f + .045f * Noise(k + .31f));
                if (age <= 0 || age >= 1) continue;
                float lift = SmoothStep(0, 1, InverseLerp(0, .36f, age)) *
                    (1 - SmoothStep(0, 1, InverseLerp(.39f, 1, age)));
                var flank = side * sign;
                float bank = .38f * Sin(7.8f * u - .47f);
                var local = side * bank + flank * (.18f + wild * .57f + .32f * u * u);
                var start = Ground(from + path * u + local) - up * .135f;
                bool bridge = i % 3 == 1;
                var arch = along * (.46f + .82f * wild) + flank * (bridge
                    ? -1.38f - .52f * wild : -.53f + 1.26f * Noise(k + .7f));
                float height = (.86f + .65f * Noise(k + 1.7f) + (bridge ? .64f : 0)) * lift;
                var tip = Ground(start + arch) - up * .162f;
                var crest = start + (.28f + .27f * wild) * arch + up * height
                    + flank * ((bridge ? .53f : -.34f) * lift);
                float thick = ((bridge ? .17f : .081f) + .083f * wild) * lift;
                Carve(start - along * .33f, crest, tip, flank, thick, thick * .84f,
                    Surface.Wood, k, Bark(k, .72f + .94f * lift), 7);
                var outer = crest + (up + .38f * flank) * (1.94f * thick);
                Strand(start - along * .23f, outer, tip, thick * .173f, Resin(1.45f * lift), k);
                if (bridge)
                {
                    var split = (start - along * .33f + 2 * crest + tip) * .25f;
                    var aim = along * .64f + flank * .43f;
                    var crown = split + (aim + up * .56f) * lift;
                    Carve(split, split + aim * .56f, crown, flank, thick * .44f, thick * .37f,
                        Surface.Wood, k + .81f, Bark(k, .95f), 5);
                    Sprig(crown, aim, k - 1, lift * .67f);
                }
                // The torn face catches the light before the clod falls back.
                var bed = start + flank * .29f;
                var chip = Unit(flank + along * Sin(k) * 1.48f, flank);
                var lean = Cross(chip, up);
                Carve(bed - chip * .44f, bed + lean * .26f + up * (height * .79f),
                    bed + chip * .43f, lean, thick * 1.51f, thick, Surface.Stone, k,
                    new Color(.087f, .058f, .024f, .32f * lift), 3);
                float flight = 4 * age * (1 - age);
                var bit = bed + (flank * (.29f + wild) + along * .43f) * age
                    + up * ((.79f + wild * .64f) * flight);
                var roll = flank * Cos(k + age * 9) + up * Sin(k + age * 9);
                if (i % 3 == 0) Sprig(bit, roll, k, .88f * flight);
                else
                {
                    var arm = roll * ((.12f + wild * .14f) * flight);
                    Carve(bit - arm, bit + along * .16f, bit + arm, along,
                        .153f * flight, .128f * flight, Surface.Stone, k + 2,
                        new Color(.10f,.065f,.032f,.28f), 4);
                }
            }
        }

        internal void Landing(Vector3 target, Quaternion yaw, float gain)
        {
            if (gain < .04f) return;
            var x = yaw * right;
            var ahead = yaw * forward;
            for (int k = -1; k <= 1; k += 2)
            {
                var wing = x * k;
                for (int j = -1; j <= 1; j++)
                {
                    // Stagger the two prints to match the lead claw at touchdown.
                    float setback = k < 0 ? .055f : .44f;
                    var p = target + x * OZGL4.Monsters.BossBeat.DiveSide + wing * (.55f + j * .249f) - ahead * setback;
                    float length = j == 0 ? 1.17f : .94f;
                    float life = Repeat(now * .79f - .064f * (1 + j), 1);
                    var root = p - ahead * length + wing * .163f;
                    var tip = p + ahead * (length * .84f) - wing * .15f;
                    Fault(root, tip, 8.76f * k + 3.12f * j, gain, true, life * 1.44f - .24f);
                    float ember = Sin(life * PI) * gain;
                    var ash = Ground(Vector3.Lerp(root, tip, life)) + up * (.103f + life * .49f);
                    Carve(ash, ash + wing * .043f, ash + ahead * (.21f * ember) + up * .13f, x,
                        .032f * ember, .019f * ember, Surface.Vein, j, new Color(2,.63f,.06f,1.65f));
                }
            }
        }

        // Three splinters leave the underside of the fist and converge on the same beat.
        internal Vector3 Barbs(Vector3 palm, Vector3 target, float flight, float size)
        {
            var forward = Unit(target - palm, Vector3.forward);
            var side = Unit(Cross(up, forward), right);
            var center = Vector3.Lerp(palm, target, flight);
            float arch = Sin(PI * flight);
            for (int j = -1; j <= 1; ++j)
            {
                float k = j * 53.71f;
                var sweep = side * j + up * (.27f - j * .34f);
                var p = center + sweep * (.21f + .83f * arch) * size;
                var dir = Unit(forward + sweep * (.49f * Cos(PI * flight)), forward);
                float span = size * (j == 0 ? 1 : .77f);
                var back = p - dir * (span * .83f);
                var tip = p + dir * (.49f * span);
                Carve(back, p + up * .14f, tip, side, .18f * span, .145f * span, Surface.Wood, k, Bark(k, 1.46f), 6);
                for (int i = 0; i < 4; ++i)
                {
                    float turn = i * PI * .5f + k + flight * 4.78f;
                    var n = Cos(turn) * side + Sin(turn) * up;
                    var tine = back + (n * .36f + dir * (.09f + Noise(k) * .45f)) * span;
                    Carve(tine, p + n * (.25f * span), tip, n, .083f * span, .061f * span, Surface.Wood, i, Bark(k, 1.31f));
                    Strand(tine, p + n * (.366f * span), tip, .028f * span, Resin(2), k);
                }
                if (flight > .01f)
                    Carve(back, back - dir * .83f, back - dir * (2.4f * arch), side,
                        .041f * arch * span, .035f * arch * span, Surface.Vein, k, Resin(.97f));
            }
            return center;
        }

        internal void Windblown(Vector3 at, Vector3 end, float travel, float gain, float span)
        {
            if (gain < .01f) return;
            var delta = ProjectOnPlane(end - at, up);
            var axis = Unit(delta, forward);
            var side = Unit(Cross(up, axis), right);
            for (int i = 0; i < 29; i++)
            {
                float k = 5.23f*i;
                float f = .26f + Noise(k)*.74f;
                float age = (travel-f)*1.96f;
                if (age <= 0 || age >= 1) continue;
                float x = Noise(k+4)*2-1;
                float rise = Sin(PI*age);
                var pos = Ground(at + delta*f + side*(x*span*(1.63f+1.43f*age)) + axis*(age*(1.81f+Noise(k+3))));
                pos += up*(.04f + rise*span*(.32f + Noise(k-3)*.69f));
                var radial = side*Cos(k+13*age) + up*Sin(k+13*age);
                float r = (.047f+.103f*Noise(k+7))*gain*Min(1,rise*4);
                var edge = (axis*Cos(8*age+k) + radial*Sin(8*age+k))*r;
                Carve(pos-edge, pos+up*r*.42f, pos+edge, side, .53f*r, .39f*r, Surface.Stone,
                    k, new Color(.29f,.22f,.17f,.85f), 4);
            }
        }
    }
}
