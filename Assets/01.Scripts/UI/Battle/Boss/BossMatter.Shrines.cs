using OZGL4.Monsters;
using UnityEngine;
using static UnityEngine.Mathf;
using static UnityEngine.Vector3;

namespace GameLab.UI
{
    internal sealed partial class BossMatter
    {
        // These details are part of the props. Keep them visible through both turns and
        // follow the same scale, flutter and rocking motion as the target's own body.
        internal void Ornament(BossCompanion unit)
        {
            var root = unit.Ornament;
            if (!root) return;
            float size = Abs(root.lossyScale.y);
            if (size < .03f) return;
            switch (unit.Role)
            {
                case BossAlly.Shell:
                    SaplingGuard(unit.LeftGuard, unit.transform, -1);
                    SaplingGuard(unit.RightGuard, unit.transform, 1);
                    break;
                case BossAlly.Flower:
                case BossAlly.Spines:
                    Botany(unit.Origin, root.rotation, size, unit.Bloom, unit.Role == BossAlly.Flower);
                    break;
                case BossAlly.FireEgg:
                case BossAlly.AshEgg:
                    Incubate(unit.Origin, root.rotation, size, unit.Role == BossAlly.FireEgg, unit.ShellPulse);
                    break;
                case BossAlly.Flame:
                case BossAlly.Scale:
                    Pillars(root.position, unit.Origin, size, unit.Role == BossAlly.Flame);
                    break;
            }
        }

        internal Vector3 LastCaptive { get; private set; }
        internal BossCompanion Holder { get; private set; }
        readonly MaterialPropertyBlock prize = new();

        // The same mesh, finish and pivot as the bag. Do not rotate the player's item
        // or write to its shared material when the sapling lifts it.
        internal void Captive(BossCompanion unit, ItemAppearance art)
        {
            var eye = camera.transform;
            var hand = unit.VinePalm ? unit.VinePalm.position : unit.Origin;
            float close = unit.Grip, beat = Sin(2.64f * now);
            var nest = unit.transform.position + eye.right * 1.13f + up * (1.16f + .037f * beat) - eye.forward * .34f;
            var sway = ClampMagnitude(hand - unit.transform.position - up * .8f, 1.05f);
            var at = Vector3.Lerp(hand, nest + sway * .19f, close);
            LastCaptive = at;
            Holder = unit;
            var tilt = Quaternion.Euler(16 + 3 * beat, 15 + 5 * Cos(now * 1.88f), -9 - 19 * (1 - close) + beat * 3);
            var q = eye.rotation * tilt;
            var bounds = art.model.bounds;
            float scale = 1.04f * close / Max(.001f, Max(bounds.size.x, bounds.size.y));
            var model = Matrix4x4.TRS(at - q * (bounds.center * scale), q, one * scale);
            prize.SetMatrix("_Pose", Matrix4x4.Rotate(tilt));
            prize.SetFloat("_InWorld", 1);
            prize.SetFloat("_Focus", 2.45f);
            var draw = new RenderParams(art.modelMaterial)
            {
                camera = camera, matProps = prize, shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off,
                receiveShadows = false, lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off
            };
            Graphics.RenderMesh(draw, art.model, 0, model);

            // Hook the rim first. The thinner tendrils follow the item's aspect ratio.
            var x = q * right;
            var y = q * up;
            var front = q * back;
            var extent = bounds.extents * scale;
            float w = Max(.21f * close, extent.x), h = Max(.22f * close, extent.y);
            float depth = Min(.32f * close, extent.z);
            for (int i = -1; i <= 1; i += 2)
            {
                var axis = y * i;
                var bend = hand + (at - hand) * .34f + (axis * (.13f + .045f * beat) + front * .2f - y * .2f) * close;
                var hook = at + axis * h * .78f - x * w * .76f;
                var end = at + (axis * (.38f * h) + x * (.54f * w)) + front * depth;
                float width = .061f * close;
                var green = new Color(.16f,.34f,.029f,.71f);
                Carve(hand, bend, hook + x * width * 2, axis, width * 1.4f, width, Surface.Wood, i, green, 10);
                var fork = hand * .25f + bend * .5f + hook * .25f;
                Carve(fork, hook - axis * width, hook + (x + axis) * width * 2, axis,
                    width * .92f, width * .81f, Surface.Vein, i, green, 7);
                Strand(hand, bend + axis * width, hook + x * width, width * .31f, new Color(.58f,.84f,.14f,1), i);
                var rim = at + axis * h * 1.17f + x * w * .37f + front * (depth + width * 2);
                Carve(hook - x * width * 2, rim, end, axis, width, width, Surface.Vein, i, green, 9);
                Strand(hook, rim + front * width * 1.64f, end, width * .29f, new Color(.62f,.91f,.19f,1), i);
                for (int j = 0; j < 3; ++j)
                {
                    float f = .2f + j * .235f, m = 1 - f;
                    var basePoint = hook * (m*m) + rim * (2*m*f) + end * (f*f);
                    var thorn = basePoint + axis * width * (j == 1 ? 2.91f : 1.99f);
                    Carve(basePoint, thorn - x * width, thorn + x * width * .7f, x,
                        width * .61f, width * .42f, Surface.Vein, j, new Color(.88f,.53f,.115f,.89f));
                }
                // A pair of finer shoots interlocks just above the boss of the shield.
                var hitch = at + front * (depth + width * 1.62f);
                var tip = at + x * w * .82f - axis * h * .62f + front * depth * .63f;
                var leaf = fork;
                float lace = SmoothStep(0, 1, InverseLerp(.48f, 1, close));
                var seam = new Color(.38f,.66f,.064f,.87f);
                var middle = Vector3.Lerp(hook, hitch, lace);
                Carve(hook, Vector3.Lerp(hook, hitch - x * w * .71f + axis * h * .41f, lace),
                    middle + x * width, axis, width * .57f, width * .43f, Surface.Vein, i, seam, 8);
                var knot = hitch - axis * h * .22f + x * w * .47f;
                Carve(middle - x * width, Vector3.Lerp(middle,knot,lace), Vector3.Lerp(middle,tip,lace),
                    axis, width * .53f * lace, width * .44f, Surface.Vein, i, seam, 8);
                if (i == 1)
                    Orb(middle, width * 1.16f * lace, q, Surface.Vein, new Color(1.33f,.79f,.14f,1.34f), .1f, 6);
                Carve(leaf, leaf + axis * width * 4 + front * width, leaf + (axis * 4.8f - x * 4) * width,
                    x, width * 1.47f, width * .44f, Surface.Leaf, i, Moss(i), 6);
            }
        }

        // The socket follows the wrist. Cant the bark out of the closed palm,
        // with the two ridges meeting when the sapling crosses its arms.
        void SaplingGuard(Transform grip, Transform actor, int sign)
        {
            if (!grip) return;
            float span = Abs(grip.lossyScale.y);
            var normal = Unit(actor.forward + up * .34f + grip.up * .17f, actor.forward);
            var edge = Unit(ProjectOnPlane(grip.forward * sign, normal), up);
            var ridge = Unit(up + edge * .24f + actor.right * (.31f * sign), up);
            var at = grip.position + span * (normal * .69f + actor.right * (.14f * sign));
            var tilt = Quaternion.LookRotation(normal, ridge) * Quaternion.Euler(-18, -112 + sign * 12, 5 * sign);
            LooseBark(at, tilt, span * .94f, .13f);
        }

        void Botany(Vector3 stock, Quaternion pose, float size, float bloom, bool heal)
        {
            var axis = pose * up;
            var bud = stock + axis * (.18f * size);
            for (int i = 0; i < 9; i++)
            {
                float k = i * 2 * PI / 9;
                float phase = Sin(k + now * 2.24f);
                var n = pose * Radial(k);
                var side = pose * Radial(k + PI * .5f);
                var baseAt = stock + (n * (.23f + .14f * Noise(k)) - axis * .39f) * size;
                var bow = stock + (n * (.31f + .12f * Noise(k + 1)) + side * .19f) * size;
                var tip = bud + (n * (.076f + Noise(k) * .082f) + side * .091f) * size;
                float stem = heal ? .073f : .091f;
                var shade = Bark(k, .79f + .42f * phase);
                Carve(baseAt, bow, tip, side, size * stem, size * stem * .86f, Surface.Wood, k, shade, 6);
                var leaf = stock + n * (.176f * size);
                if (i % 3 != 1) Sprig(leaf, n, k, size * (heal ? .71f : .85f));
                if (heal)
                {
                    var edge = leaf + n * ((.32f + .107f * Noise(k)) * size) + side * (.176f * size);
                    float fall = .04f + .19f * Noise(k + 1);
                    var end = edge - axis * ((fall - .038f * phase) * size);
                    var mid = tip + (n * .35f + axis * .18f + side * .145f) * size;
                    var foliage = new Color(.043f, .192f + .11f * Noise(k), .043f, .32f);
                    Carve(leaf, mid, end, side, .127f * size, .042f * size, Surface.Leaf, k, foliage, 6);
                    Strand(leaf, mid + axis * (.076f * size), end, .012f * size, new Color(.34f,.48f,.076f,.46f), k);
                }
                if (!heal)
                {
                    var thorn = stock + (n * (.422f + .196f * Noise(k)) + side * .124f +
                        axis * (.33f + .502f * Noise(k + 5) + .019f * phase)) * size;
                    var bend = leaf + (n * (.11f + .34f * Noise(k + 4)) + axis * .302f) * size;
                    Carve(baseAt, bend, thorn, side, size * .114f, size * .098f,
                        Surface.Wood, k, Bark(k, 1.4f), 7);
                    Strand(baseAt, bend + n * (.24f * size), thorn, size * .017f,
                        new Color(1.08f,.24f,.017f, .67f + .26f * phase), k);
                    var spur = Vector3.Lerp((baseAt + thorn) * .5f, bend, .5f);
                    Carve(spur, spur + (n * .2f + axis * .074f) * size, spur + (n * .231f + axis * .27f) * size,
                        side, size * .081f, size * .062f, Surface.Wood, k, shade);
                }
            }
            if (!heal) return;
            Corolla(bud, pose, size, bloom);
        }

        // A second whorl grows from the same stalk as the rigged outer petals.
        // Each petal bends along its rib and cups across the width as it unfolds.
        void Corolla(Vector3 bud, Quaternion pose, float size, float bloom)
        {
            var axis = pose * up;
            for (int i = 0; i < 12; ++i)
            {
                float k = i * 2.39996f;
                float phase = Noise(k + .42f);
                float kOuter = 1 - i / 12f;
                float spread = SmoothStep(0, 1, InverseLerp(.27f * (1 - kOuter), 1, bloom));
                float breath = .017f * Sin(now * 2.1f + k);
                var outwards = pose * Radial(k);
                var side = Cross(axis, outwards);
                float length = (.356f + .137f * kOuter + .064f * phase) * size;
                float open = .19f + .51f * kOuter + spread * (.74f + .31f * kOuter);
                var middle = outwards * Sin(open) + axis * Cos(open);
                var outside = Cross(middle, side);
                int offset = points.Count;
                const int rows = 9, segments = 6;
                for (int j = 0; j <= rows; j++)
                {
                    float v = j / (float)rows;
                    float blade = Pow(Max(.002f, Sin(PI * v)), .63f);
                    float sway = v * v * (.24f - spread * .43f + breath);
                    var stock = bud + outwards * (size * .034f) + middle * (length * v);
                    for (int h = 0; h <= segments; h++)
                    {
                        float u = h / (float)segments * 2 - 1;
                        float rib = Sin(k + 9.41f * u + v * .53f);
                        float rim = .3f * u * u + .038f * rib;
                        float width = (.261f + .162f * v) * blade;
                        var p = stock + side * (length * (u * width + .054f * v * v));
                        p += outside * (length * (blade * rim + sway));
                        var normal = Unit(outside - side * (.71f * u + .13f * rib) - middle * (2 * sway), outside);
                        Vertex(p, normal, u, v, Surface.Petal, k, new Color(kOuter, phase, bloom, 1));
                        if (j == 0 || h == 0) continue;
                        int a = offset + (j - 1) * (segments + 1) + h - 1;
                        Tri(a, a + 1, a + segments + 1);
                        Tri(a + segments + 1, a + 1, a + segments + 2);
                    }
                }
            }

            // Seed heads sit on individual stamens. Their light travels up the stem as it blooms.
            for (int i = 0; i < 22; i++)
            {
                float k = 2.39996f * i;
                float ring = Sqrt((i + .5f) / 22);
                float s = .47f + .53f * bloom;
                float height = .195f + .13f * Noise(k) + .046f * Sin(now * 2.41f + k);
                var edge = pose * Radial(k);
                var point = bud + (axis * height + edge * (.18f * s * ring)) * size;
                var gold = new Color(.99f,.413f,.057f,.39f + .68f * bloom);
                Strand(bud, bud + axis * (.136f * size), point, size * .0062f, gold, k);
                Carve(point - axis * (.034f * size), point, point + axis * (.049f * size), edge,
                    .023f * size, .015f * size, Surface.Vein, k + 1, gold, 3);
            }
        }

        void Incubate(Vector3 center, Quaternion rotation, float size, bool fire, float pulse)
        {
            float flash = .23f + .83f * pulse + .091f * Sin(now * 6.2f);
            for (int i = 0; i < 8; i++)
            {
                float a = i * PI * .25f + PI * .125f;
                var across = rotation * Radial(a + .5f * PI);
                var ridge = rotation * Radial(a);
                var axis = rotation * up;
                var dye = fire ? new Color(2.43f,.223f,.014f,flash) : new Color(.118f,.87f,1.44f,flash);
                var last = center - axis * (.515f * size);
                for (int j = 1; j <= 11; j++)
                {
                    float k = i * 25.1f + j * 1.74f;
                    float h = (j - 6) * .184f;
                    float r = Sqrt(Max(0, 1 - h * h)) * (.423f - .047f * h);
                    float gap = .109f * (Noise(k + 4) - .5f) + .057f * Sin(k * .71f + i);
                    float vein = SmoothStep(0, 1, InverseLerp(.051f, .47f, Noise(k + .4f) + pulse * .43f));
                    dye.a = flash * (.35f + .83f * Noise(k) + .36f * Sin(h * 5 + now * 3.2f)) * vein;
                    var p = center + (ridge * r + across * gap + axis * (h * .565f)) * size;
                    var line = (last + p) * .5f;
                    var d = p - last;
                    float w = (.007f + .009f * Noise(k) + .005f * pulse) * size * (.29f + .84f * vein);
                    Carve(last - d * .16f, line + ridge * (.013f * size), p + d * .16f,
                        across, w, w, Surface.Vein, k, dye, 3);
                    if ((j + i) % 4 == 2)
                    {
                        var bend = p + (across * .108f + axis * (.16f * Noise(k + .6f)) - ridge * .014f) * size;
                        var tip = bend + (across * .124f - axis * .082f - ridge * .068f) * size;
                        Carve(line, p + ridge * (.024f * size), bend, axis, w, w * .74f, Surface.Vein, k, dye, 3);
                        Carve(bend, bend + across * (.097f * size), tip, axis, w * .63f, w * .58f, Surface.Vein, k, dye, 3);
                    }
                    last = p;
                }
            }
        }

        void Pillars(Vector3 baseAt, Vector3 core, float size, bool fire)
        {
            for (int i = 0; i < 7; ++i)
            {
                float k = i * (2 * PI / 7);
                var n = Radial(k);
                var side = Radial(k + .5f * PI);
                var foot = baseAt + n * (.39f * size);
                float lift = (.19f + .27f * Noise(k + 1)) * size;
                var tip = core + n * (.46f * size) - up * lift;
                var bow = Vector3.Lerp(foot,tip,.46f) + (side * .22f + n * .24f) * size;
                float pulse = .86f + .14f * Sin(k + now * 5.46f);
                var rock = new Color(.064f,.031f,.043f,fire ? pulse * 1.41f : .041f);
                Carve(foot, bow, tip, side, size * .136f, size * .123f, Surface.Stone, k, rock);
                var glint = fire ? new Color(2.5f,.33f,.034f,pulse) : new Color(.056f,.53f,1.57f,pulse);
                Strand(foot, bow + n * (.22f * size), tip, .021f * size, glint, k);
                var point = core + n * (.245f * size);
                var tongue = point + (n * (.18f + .024f * pulse) + up * (.24f + .14f * Noise(k))) * size;
                Carve(tip, point, tongue, side, size * .107f, size * .046f,
                    fire ? Surface.Stone : Surface.Scale, k, fire ? rock : new Color(.052f,.14f,.37f,pulse));
            }
        }

        // The small plates fold in toward a hot centre before the seed reaches its bed.
        internal void Seed(Vector3 at, Vector3 heading, float size, Color hue, int slot, bool mineral)
        {
            if (size < .01f) return;
            var axis = Unit(heading, forward);
            var x = Unit(Cross(axis, up), right);
            var y = Cross(x, axis);
            float clock = now * (mineral ? 2.4f : 4.27f) + slot * 1.812f;
            float radius = (mineral ? .321f : .262f) * size;
            var flame = hue.r > hue.b && hue.r > hue.g;
            var radiance = new Color(hue.r * .51f, hue.g * .51f, hue.b * .51f, 1.24f);
            var shell = mineral ? flame ? new Color(.15f, .039f, .012f, 1.21f) : new Color(.13f,.37f,.57f,.76f)
                : flame ? Bark(slot + 8, 1.19f) : Moss(slot);
            var surface = mineral ? flame ? Surface.Magma : Surface.Scale : flame ? Surface.Wood : Surface.Leaf;
            Orb(at, radius * .75f, Quaternion.AngleAxis(clock * 87, axis), Surface.Vein, radiance, slot, 7);
            for (int j = 0; j < 7; ++j)
            {
                float a = j * PI * 2 / 7 + clock;
                var normal = x * Cos(a) + y * Sin(a);
                var tangent = Cross(axis, normal);
                var tip = at + (axis * .94f + normal * .26f) * radius;
                var elbow = at + normal * (radius * 1.67f);
                var baseAt = at - (axis * (1.31f + Noise(j)) - tangent * .69f - normal * .57f) * radius;
                Carve(tip, elbow, baseAt, tangent, .41f * radius, .18f * radius, surface, j, shell, 5);
                if (j % 2 == 0) Strand(tip, elbow + normal * .087f, baseAt, .052f * radius, radiance, j);
            }
        }

        internal void Blossom(Vector3 center, float life, Color color, int slot, bool icy)
        {
            if (life <= 0 || life >= 1) return;
            var baseAt = Ground(center);
            float height = SmoothStep(0, 1, life * 3.3f);
            for (int i = 0; i < 21; i++)
            {
                float k = i * 5.53f + slot * 3.61f;
                float phase = InverseLerp(.03f * (i % 5), .71f + .29f * Noise(k), life);
                float span = (.064f + .13f * Noise(k - 1)) * Sin(phase * PI);
                if (span < .008f) continue;
                float a = k + phase * (icy ? .26f : 1.87f);
                var radial = Radial(a);
                var side = Cross(up, radial);
                var p = baseAt + radial * (.31f + (.47f + Noise(k)) * height)
                    + up * (.12f + phase * (2.19f + Noise(k + 1) - 1.77f * phase));
                var n = Quaternion.AngleAxis(k + 311 * phase, radial) * side;
                Color dye = icy ? new Color(.123f, .47f, .95f, 1.56f) : Moss(k);
                if (i % 4 == 0)
                {
                    dye = new Color(color.r * .46f, color.g * .51f, color.b * .51f, 1.18f);
                    Carve(p - n * span, p + radial * .11f, p + n * span, side,
                        span * .28f, span * .23f, Surface.Vein, k, dye, 4);
                }
                else
                    Carve(p - n * span, p + radial * span, p + n * span, radial,
                        .49f * span, .142f * span, icy ? Surface.Scale : Surface.Leaf, k, dye, 4);
            }
        }
    }
}
