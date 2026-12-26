using System;
using UnityEngine;

namespace GameLab.UI
{
    internal sealed partial class DebrisBurst
    {
        // 모서리가 떨어져 나간 세 가지 단면. 뒤집힐 때만 밝은 면이 드러난다.
        static readonly Vector2[][] Facets =
        {
            new Vector2[] { new(-.16f, -.5f), new(.31f, -.21f), new(.5f, .29f), new(-.37f, .5f), new(-.5f, .34f) },
            new Vector2[] { new(.5f, -.34f), new(.06f, .5f), new(-.44f, -.12f), new(-.5f, -.29f), new(-.18f, -.45f), new(.44f, -.5f) },
            new Vector2[] { new(.41f, -.29f), new(.5f, .27f), new(-.23f, .5f), new(-.5f, .09f), new(.08f, -.5f) }
        };

        // 착지 방향에 따른 핏자국의 단면 (거리, 좌우 경계)과 주변의 작은 방울 (위치, 크기).
        static readonly Vector3[] Stain =
        {
            new(-.33f, -.01f, .06f), new(-.27f, -.06f, .12f), new(-.23f, -.19f, .25f),
            new(-.18f, -.26f, .28f), new(-.14f, -.19f, .31f), new(-.06f, -.24f, .24f),
            new(0f, -.30f, .19f), new(.06f, -.23f, .11f), new(.14f, -.24f, .08f),
            new(.24f, -.3f, -.02f), new(.29f, -.32f, -.02f), new(.33f, -.24f, -.07f),
            new(.43f, -.3f, -.09f), new(.52f, -.22f, -.12f), new(.64f, -.27f, -.20f),
            new(.72f, -.22f, -.20f), new(.81f, -.26f, -.26f)
        };

        static readonly Vector4[] Spots =
        {
            new(.114f, .083f, .103f, .014f), new(.078f, -.095f, .078f, .023f),
            new(-.018f, -.04f, .059f, .023f), new(.56f, .042f, .049f, .027f),
            new(.232f, .16f, .057f, .01f), new(.33f, .066f, .016f, .011f)
        };

        static float Clamp(float x) => Math.Max(0, Math.Min(1, x));
        static float Ease(float x)
        {
            x = Clamp(x);
            return x * x * (3 - 2 * x);
        }

        static float Sin(float x) => (float)Math.Sin(x);
        static float Cos(float x) => (float)Math.Cos(x);
        static Color Mix(Color a, Color b, float t)
        {
            t = Clamp(t);
            return new Color(a.r + (b.r - a.r) * t, a.g + (b.g - a.g) * t, a.b + (b.b - a.b) * t, 1);
        }

        static Color Alpha(Color c, float a)
        {
            c.a = Clamp(a);
            return c;
        }

        static Color Light(Color c, float k) => new(k * c.r, k * c.g, k * c.b, c.a);

        void Triangle(Vector3 a, Vector3 b, Vector3 c, Color x, Color y, Color z)
        {
            if (cursor + 3 > vertices.Length) return;
            vertices[cursor] = a;
            colors[cursor++] = x;
            vertices[cursor] = b;
            colors[cursor++] = y;
            vertices[cursor] = c;
            colors[cursor++] = z;
        }

        void FillStain(Vector3 p, Vector3 x, Vector3 y, float spread, Color ink)
        {
            var left = StainPoint(p, x, y, new Vector2(Stain[0].x, Stain[0].y), spread);
            var rightEdge = StainPoint(p, x, y, new Vector2(Stain[0].x, Stain[0].z), spread);
            for (int i = 1; i < Stain.Length; i++)
            {
                var slice = Stain[i];
                var nextLeft = StainPoint(p, x, y, new Vector2(slice.x, slice.y), spread);
                var nextRight = StainPoint(p, x, y, new Vector2(slice.x, slice.z), spread);
                Face(left, rightEdge, nextLeft, ink);
                Face(rightEdge, nextRight, nextLeft, ink);
                left = nextLeft;
                rightEdge = nextRight;
            }
        }


        void Face(Vector3 a, Vector3 b, Vector3 c, Color ink) => Triangle(a, b, c, ink, ink, ink);
        void Kite(Vector3 o, Vector3 a, Vector3 b, Color ink, float taper)
        {
            var rim = Alpha(ink, taper * ink.a);
            Triangle(o, o + a, o + b, ink, rim, rim);
            Triangle(o, o + b, o - a, ink, rim, rim);
            Triangle(o, o - a, o - b, ink, rim, rim);
            Triangle(o, o - b, o + a, ink, rim, rim);
        }

        void Disc(Vector3 o, Vector3 a, Vector3 b, Color ink, float edge)
        {
            var rim = Alpha(ink, ink.a * edge);
            var u = o + a;
            var v = u;
            for (int j = 1; j <= 8; j++)
            {
                float r = j * .78539816f;
                v = o + a * Cos(r) + b * Sin(r);
                Triangle(o, u, v, ink, rim, rim);
                u = v;
            }
        }

        void Glint(Vector3 o, float r, Color c, float a, Vector3 line)
        {
            if (a < .012f)
                return;
            o += eye * (pixel * .48f);
            Disc(o, right * (r * 3.6f), cameraUp * (r * 2.95f), Alpha(c, .24f * a), 0);
            Kite(o, line * (r * 3.9f), Vector3.Cross(line, eye) * (.89f * r), Alpha(Light(c, 1.74f), .93f * a), 0);
            Kite(o, right * (r * 1.05f), cameraUp * (r * 1.05f), Alpha(Mix(c, Color.white, .57f), a), .28f);
        }

        // 비늘의 모서리와 쇠의 불티에 짧은 반사를 더한다.
        void Skim(int i, Vector3 at, Vector3 track, float rad, float age, float spark, bool steel)
        {
            if (spark < .022f)
                return;
            float k = Clamp(age / (steel ? .119f : .154f));
            float side = (Vector3.Dot(track, right) > 0) ? 1 : -1;
            var line = (right * side + cameraUp * (.103f + .098f * Sin(pieces[i].phase))).normalized;
            var cross = Vector3.Cross(line, eye);
            var p = at + Up * (1.17f * pixel) + eye * (1.15f * pixel) + track * (rad * (.94f + 2.1f * k));
            var sheen = steel ? new Color(2.6f, .65f, .08f) : obsidian ? new Color(.407f, 1.025f, 2.13f) : new Color(1.692f, .792f, .235f);
            var tip = Light(Mix(sheen, new Color(1, .988f, .934f), steel ? .43f : .58f), 1.99f);
            float q = rad * (.93f + .37f * Ease(k * 2.4f));
            Disc(p, line * (q * 6.18f), cross * (q * 3.34f), Alpha(sheen, .31f * spark), 0);
            Kite(p, line * (q * (steel ? 5.1f : 8.85f)), cross * (q * .94f), Alpha(Light(sheen, 1.16f), .92f * spark), 0);
            Kite(p, line * (q * 2.16f), cross * (q * 1.17f), Alpha(tip, .98f * spark), .065f);
            if (steel)
            {
                var ember = p + track * (age * 1.24f) + Up * (age * (1.48f - 10.3f * age));
                var vel = track * 1.24f + Up * (1.48f - 20.6f * age);
                var axis = (vel - eye * Vector3.Dot(vel, eye)).normalized;
                Kite(ember, axis * (rad * 1.95f), Vector3.Cross(axis, eye) * (rad * .77f), Alpha(sheen, spark), .14f);
            }
            else
            {
                var slant = (cross + line * (i == 0 ? -.49f : .36f)).normalized;
                Kite(p, slant * (q * 3.96f), Vector3.Cross(slant, eye) * (q * .48f), Alpha(tip, .71f * spark), 0);
            }
        }

        void Fragment(int i, Vector3 p, Vector3 axis, Vector3 cross, float size, float t, float roll, float a, float age)
        {
            bool steel = pieces[i].kind == DebrisKind.Metal, bark = pieces[i].kind == DebrisKind.Bark;
            float facing = Math.Abs(Cos(roll));
            float shine = (float)Math.Pow(facing, 13) * (.35f + .65f * Clamp(1 - t));
            float face = .31f + .69f * facing;
            float alive = 1 - Ease((t - .015f) / .35f);
            Color baseInk, light, hot;
            if (steel)
            {
                baseInk = Mix(new Color(.10f, .11f, .126f), new Color(.44f, .22f, .081f), alive);
                light = Mix(new Color(.51f, .54f, .55f), new Color(1.58f, .71f, .16f), alive);
                hot = new Color(2.6f, 1.21f, .36f);
            }
            else if (bark)
            {
                baseInk = new Color(.115f, .042f, .013f);
                light = i % 3 == 0 ? new Color(.82f, .484f, .174f) : new Color(.49f, .25f, .082f);
                hot = new Color(1.1f, .65f, .29f);
                if (accent)
                    light = Mix(light, new Color(1.11f, .708f, .296f), .33f + .14f * shine);
            }
            else
            {
                baseInk = obsidian ? new Color(.048f, .062f, .112f) : new Color(.109f, .043f, .055f);
                light = obsidian ? new Color(.35f, .45f, .75f) : new Color(.49f, .22f, .142f);
                hot = obsidian ? new Color(.83f, 1.28f, 2.19f) : new Color(1.5f, .73f, .42f);
            }

            float heat = steel ? alive * .65f + .22f * shine
                : bark ? .07f + .12f * shine
                : accent ? .36f + .50f * shine : .19f + .39f * shine;
            var edge = Alpha(Mix(Mix(light, hot, heat), tint, .105f * alive), a);
            var mid = Alpha(Mix(baseInk, light, (steel ? .44f : .26f) + .38f * facing), a);
            var shade = Alpha(Light(baseInk, .76f), a);
            if (steel && i >= 2)
            {
                Vector3 v = pieces[i].velocity - Up * (Gravity(DebrisKind.Metal) * t);
                var d = (v - eye * Vector3.Dot(v, eye)).normalized;
                if (age >= 0)
                    d = axis;
                float track = (age < 0 ? (1.35f + 6.65f * alive) : 1.2f) * size;
                var normal = Vector3.Cross(d, eye);
                if (age < 0 && i < 5)
                {
                    var ox = pieces[i].Position(Math.Max(0, t - .044f));
                    var after = Alpha(new Color(1, .221f, .041f), a * (.64f - .4f * Ease(t / .48f)));
                    Triangle(ox, p + normal * size, p - normal * size, Alpha(after, 0), after, after);
                }

                Kite(p, d * track, normal * (1.36f * size), Alpha(Light(hot, .58f + 1.15f * alive), a), .14f);
                if (alive > 0)
                    Kite(p - d * track * .39f, d * (track * 1.95f), normal * (1.9f * size), Alpha(hot, .19f * alive * a), 0);
                if (age < 0 && (i == 2 || i == extraSpark))
                    Glint(p, size * 1.09f, Mix(light, tint, .18f), .69f * alive * a, d);
                return;
            }

            if (bark)
            {
                float n = (i == 0 ? 6.3f : i == 1 ? 4.2f : 3.56f);
                var x = axis * (size * n);
                var y = cross * (size * (i == 1 ? 2.15f : 1.47f) * face);
                Vector3 tail = p - x, tip = p + x, root = p - x * .57f + y * .67f, split = p + x * .58f + y * .84f;
                var spine = p + y * .075f;
                Face(tail, root, spine, mid);
                Face(root, split, spine, edge);
                Face(split, tip, spine, mid);
                Face(tail, spine, p - y, shade);
                Face(p - y, spine, tip, Alpha(Light(mid, .58f), a));
                Face(tip, p + x * .52f + y * .25f, p + x * 1.24f + y * 1.07f, Alpha(Light(edge, .84f), a));
                if (i < 2)
                    Face(root, p - x * 1.27f + y * .56f, spine, Alpha(Light(light, .79f), a));
            }
            else
            {
                var outline = Facets[(i + (steel ? 1 : 0)) % Facets.Length];
                float wide = steel ? 3.2f : 4.44f;
                var x = axis * (size * (steel ? 6.45f : 6.72f));
                var y = cross * (size * wide * face);
                var peak = p - x * .044f + y * .034f;
                var prev = outline[outline.Length - 1];
                for (int j = 0; j < outline.Length; j++)
                {
                    var q = outline[j];
                    var c = (q.y + prev.y) > .31f ? edge : (q.x + prev.x) < -.34f ? shade : mid;
                    if (j == i % outline.Length)
                        c = edge;
                    Face(peak, p + x * prev.x + y * prev.y, p + x * q.x + y * q.y, c);
                    prev = q;
                }

                if (!steel && i < 3)
                {
                    Triangle(p - x * .32f, p + x * .42f, p + y * .103f, Alpha(hot, .18f * a), Alpha(edge, .84f * a), Alpha(hot, a));
                }
            }

            if ((i < 3 || (!steel && accent && (i == 5 || i == 6))) && !bark && age < 0)
            {
                float strength = steel ? .11f + alive * .59f + shine * .72f : shine * 1.31f + .49f * alive + .085f;
                Glint(p + axis * size, size * (steel ? 1.34f : 1.23f), Mix(hot, tint, .19f), Clamp(strength) * a, axis);
            }
        }

        void Liquid(int i, Vector3 p, float t, float r, float a, bool red, float age)
        {
            float life = Clamp(t / pieces[i].flight);
            var v = pieces[i].velocity - Up * (t * Gravity(pieces[i].kind));
            var vel = (v - eye * Vector3.Dot(eye, v)).normalized;
            var side = Vector3.Cross(vel, eye);
            var flesh = new Color(.515f, .007f, .018f);
            var wet = new Color(.23f, .53f, .48f);
            var hot = red ? new Color(1.11f, .066f, .046f) : Mix(new Color(.79f, 1.21f, 1.13f), tint, .20f);
            var core = red ? flesh : wet;
            if (age >= 0)
            {
                if (red)
                {
                    var line = (pieces[i].velocity - Up * pieces[i].velocity.y).normalized;
                    var normal = pieces[i].Tilt(Vector3.Cross(line, Up));
                    line = pieces[i].Tilt(line);
                    float stretch = i == 0 ? 1.10f : i == 1 ? .79f : i >= 5 ? .62f : .39f;
                    // 퍼진 직후에만 물기가 반사되고 바닥에 스미며 짙어진다.
                    float soaked = Ease((age - .105f) / .565f);
                    var deep = Alpha(Mix(new Color(.389f, .006f, .015f), new Color(.214f, .003f, .007f), soaked), .905f * a);
                    float b = Ease(age / .058f);
                    float width = r * stretch * (.19f + .81f * b);
                    if (i == 0)
                    {
                        Vector3 x = line * width * 13.3f, y = normal * width * 9.2f;
                        FillStain(p, x, y, .19f + .81f * b, deep);
                        for (int j = 0; j < Spots.Length; j++)
                        {
                            var q = Spots[j];
                            var tip = speckPositions[j];
                            var dropInk = Alpha(deep, deep.a * Ease((age - .006f * j) / .031f));
                            Disc(tip, line * (width * (.73f + q.z * 16)), normal * (width * (.61f + q.w * 13)), dropInk, .73f);
                        }

                        Face(p + y * .065f, p + x * .65f + y * .12f, p - y * .15f, Alpha(flesh, (.64f - .49f * soaked) * a));
                        if (age < .22f)
                        {
                            float dew = a * (1 - Ease(age / .22f)) * b;
                            Kite(p - x * .10f, normal * (r * 2.3f), line * .64f * r, Alpha(hot, .56f * dew), 0);
                            Kite(p - x * .047f + y * .095f, normal * (r * .78f), line * .83f * r,
                                Alpha(new Color(1.22f, .615f, .33f), .69f * dew), .035f);
                        }
                    }
                    else
                    {
                        Disc(p, line * width * 6.2f, normal * width * 3.1f, deep, .82f);
                        Disc(p + line * width * 7.4f + normal * width * 2, line * width * 1.95f, normal * width * 1.4f, deep, .73f);
                    }
                }
                else
                {
                    float u = Clamp(age / .093f);
                    Kite(p, right * (r * (2.1f + u * 1.95f)), forward * r * 1.46f, Alpha(wet, .65f * a), 0);
                }

                return;
            }

            float shine = (float)Math.Pow(.5f + .5f * Sin(t * 29 + pieces[i].phase), 5);
            var stem = vel * r * (red ? 1.38f : 1.17f);
            var across = side * r * (red ? 1.025f : .91f);
            float length = (1 - Ease((t - .025f) / .135f)) * (red ? 7.9f : 3.24f);
            if (i < 3)
            {
                float pull = (red ? .103f : .074f) * (.86f + .14f * Cos(pieces[i].phase));
                float tail = pull * (1 - .67f * Ease((t - .033f) / .32f));
                float start = Math.Max(0, t - tail);
                Vector3 b0 = p;
                float atten = a * (red ? .97f : .79f);
                float len = red ? .90f : .72f;
                for (int j = 1; j <= 5; j++)
                {
                    float f = j / 5f;
                    float h = f - .2f;
                    Vector3 b1 = pieces[i].Position(t + (start - t) * f);
                    var wing = Vector3.Cross(b0 - b1, eye).normalized * r;
                    Vector3 from = wing * (len * (1 - h * h)), to = wing * (len * (1 - f * f));
                    Color nearInk = Alpha(core, atten * (1 - h)), farInk = Alpha(core, atten * (1 - f));
                    Triangle(b0 - from, b0 + from, b1 + to, nearInk, nearInk, farInk);
                    Triangle(b0 - from, b1 + to, b1 - to, nearInk, farInk, farInk);
                    b0 = b1;
                }

                if (t > .078f && t < .31f && i < 2)
                {
                    var s = pieces[i].Position(t - pull * .75f) + side * r * (1.15f + t * 5f) + Up * r * (.5f - i);
                    Disc(s, vel * (r * .8f), side * (r * .56f), Alpha(core, a * (1 - Ease((t - .16f) / .15f))), .49f);
                }
            }

            if (length > .01f)
            {
                var tip = p - stem * (1 + length) - Up * r * .56f;
                Triangle(p - across * .85f, p + across * .85f, tip, Alpha(core, a), Alpha(core, a), Alpha(core, 0));
            }

            Disc(p, stem * (1.1f + .29f * life), across * 1.2f, Alpha(core, a), red ? .79f : .38f);
            Kite(p + across * .33f, stem, across * .63f, Alpha(hot, a * (red ? .64f : .95f)), .23f);
            if (red && i < 2)
                Kite(p + across * .29f + stem * .42f, stem * .49f, across * .29f, Alpha(new Color(.94f, .48f, .35f), a * .91f), .19f);
            if (i < 3 && !red)
                Glint(p, r * .94f, hot, a * (.31f + .69f * shine), right);
        }

        // 프레임 간격이 길어지면 직전 구간의 밝기를 섞어 착지 불꽃이 건너뛰지 않게 한다.
        static float Integrated(float x)
        {
            x = Clamp(x);
            return x - x * x * x * (1 - .5f * x);
        }

        static float Spark(float age, float duration, float elapsed)
        {
            float x = age / duration;
            float value = 1 - Ease(x);
            if (elapsed <= .0334f || age < 0)
                return value;
            float width = Math.Min(elapsed, .125f);
            float weight = .74f * Clamp((width - .0334f) / .0666f);
            float average = (Integrated(x) - Integrated(x - width / duration)) * duration / width;
            return value + (Clamp(average) - value) * weight;
        }

        static float Radius(DebrisKind kind) => kind switch
        {
            DebrisKind.Metal => 1.22f,
            DebrisKind.Scale => 1.20f,
            DebrisKind.Blood => 1.015f,
            _ => 1.19f
        };

        internal int Append(int first, float now, float elapsedSlice)
        {
            float clock = now - startTime;
            if (clock >= lifetime || clock < 0)
                return first;
            float visibility = 1 - Ease((now - fadeAt) / .09f);
            cursor = first;
            for (int i = 0; i < count; i++)
            {
                ref var piece = ref pieces[i];
                var kind = piece.kind;
                bool liquid = kind == DebrisKind.Blood || kind == DebrisKind.Water;
                float t = clock - piece.delay;
                if (t < 0)
                    continue;
                float hop = piece.bounce, age = t - piece.flight, rest = age - hop;
                float stay = Stay(i);
                if (rest >= stay)
                    continue;
                float fade = 1 - Ease((rest / stay - (liquid ? .37f : .10f)) / (liquid ? .63f : .90f));
                float a = Ease(t / .027f) * fade * visibility;
                if (a <= .0001f)
                    continue;
                float radius = pixel * piece.size * Radius(kind);
                var p = piece.Position(t);
                float pad = piece.Ground(age);
                float height = p.y - pad;
                if (age < 0 || !liquid)
                {
                    float close = 1 - Clamp(height / .75f);
                    if (close > 0)
                    {
                        Vector3 floorPoint = p - Up * (height - .001f) + right * (height * .33f);
                        float shadow = (liquid ? .31f : .55f) * close * a;
                        floorPoint.y += Vector3.Dot(piece.slope, floorPoint - piece.foot)
                            * Clamp(1 - Math.Max(0, age) / Math.Max(.007f, hop));
                        Disc(floorPoint, piece.Tilt(right) * (radius * (liquid ? 2.03f : 3.5f)),
                            piece.Tilt(forward) * (radius * 2.25f), new Color(.004f, .0025f, .001f, shadow), .04f);
                    }
                }

                if (liquid)
                {
                    Liquid(i, p, t, radius * (kind == DebrisKind.Blood ? 1.44f : 1.18f), a, kind == DebrisKind.Blood, age);
                    continue;
                }

                float origin = piece.phase;
                float angle = origin + piece.spin * (Math.Min(t, piece.flight) + .55f * Math.Min(Math.Max(0, age), hop));
                float roll = origin * .61f + piece.spin * 1.29f * Math.Min(t, piece.flight + hop);
                float follow = Ease((age + .026f) / .099f);
                Vector3 plane = cameraUp * (1 - follow) + forward * follow;
                var along = (right * Cos(angle) + plane * Sin(angle));
                var across = (right * (-Sin(angle)) + plane * Cos(angle));
                float lift = radius * (1 + 1.45f * Math.Abs(Sin(angle)));
                p.y = Math.Max(p.y, pad + .004f + (1 - follow) * lift);
                along = piece.Tilt(along, follow);
                across = piece.Tilt(across, follow);
                Fragment(i, p, along, across, radius, t, roll, a, age);
                if (accent && age >= 0 && (i < 3 || kind == DebrisKind.Metal && i == extraSpark))
                    GroundDetail(i, kind, age, radius, elapsedSlice);
            }

            return cursor;
        }

        // 쇳조각과 비늘은 접지 순간만 빛나고 나무는 결을 따라 가루가 흩어진다.
        void GroundDetail(int i, DebrisKind kind, float age, float radius, float elapsedSlice)
        {
            var foot = pieces[i].foot + Up * .006f;
            float spark = Spark(age, kind == DebrisKind.Metal ? .119f : .154f, elapsedSlice);
            var track = pieces[i].velocity;
            track.y = 0;
            track = pieces[i].Tilt(track.normalized);
            var ink = kind == DebrisKind.Metal ? new Color(2.05f, .581f, .111f) : new Color(1.03f, .6f, .217f);
            if (spark > 0)
            {
                if (kind == DebrisKind.Metal && (i < 2 || i == extraSpark))
                {
                    var soil = pieces[i].Tilt(Vector3.Cross(track, Up));
                    Kite(foot, track * (10.3f * radius), soil * (2.42f * radius), Alpha(ink, spark * .63f), 0);
                    Skim(i, foot, track, radius, age, spark, true);
                }

                if (kind == DebrisKind.Scale && i < 2)
                    Skim(i, foot, track, radius, age, spark, false);
                if (kind == DebrisKind.Bark)
                    WoodDust(i, track, foot, radius, age, spark, ink);
            }

            if (kind == DebrisKind.Metal || kind == DebrisKind.Bark)
            {
                float skid = 1 - Ease(age / .38f);
                Kite(foot + track * radius * 2.3f, track * radius * 5.74f,
                    pieces[i].Tilt(Vector3.Cross(track, Up)) * radius * 1.42f, new Color(.015f, .010f, .006f, .71f * skid), .11f);
            }
        }

        void WoodDust(int i, Vector3 track, Vector3 foot, float radius, float age, float spark, Color ink)
        {
            float opacity = .56f * spark;
            var grain = (track - eye * Vector3.Dot(track, eye)).normalized;
            var tip = Vector3.Cross(grain, eye);
            var drift = foot + Up * age * .63f + track * age * .58f;
            Disc(drift, grain * (radius * (7 + age * 39)), tip * (radius * (3.2f + age * 20)), Alpha(ink, opacity), 0);
            if (i < 2)
            {
                var shaving = drift + track * (radius * 2.18f + age * .16f) + Up * Math.Max(0, .52f * age - 4.65f * age * age);
                Triangle(shaving - grain * (radius * 3.33f), shaving + tip * radius, shaving + grain * radius * 2.72f,
                    Alpha(ink, 0), Alpha(new Color(1.44f, .907f, .424f), spark * .93f), Alpha(ink, .19f * spark));
            }

            var speck = foot + track * age * .94f + Up * Math.Max(0, 1.09f * age - 7f * age * age);
            Kite(speck, grain * (radius * 2.34f), tip * radius * 1.17f, Alpha(Light(ink, 1.32f), .93f * spark), .39f);
            if (i == 0)
            {
                var small = foot + Up * pixel * 1.8f + track * age * .47f + Up * Math.Max(0, 1.82f * age - 9.76f * age * age);
                Kite(small, right * radius, cameraUp * radius * .77f, Alpha(Light(ink, 1.48f), .89f * spark), .16f);
            }
        }
    }
}
