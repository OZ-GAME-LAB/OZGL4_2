using System;
using OZGL4.Monsters;
using UnityEngine;

namespace GameLab.UI
{
    internal enum DebrisKind { Water, Metal, Bark, Scale, Blood }

    // 한 번의 명중에서 튄 조각들. 지면 높이는 생성할 때만 읽고 매 프레임 물리 질의를 하지 않는다.
    internal sealed partial class DebrisBurst
    {
        internal const int VertexLimit = 1536;
        const int MaxPieces = 11;
        const float Clearance = .019f;

        struct Piece
        {
            internal DebrisKind kind;
            internal Vector3 origin, velocity, foot, slope;
            internal float delay, flight, bounce, rise, size, spin, phase, drag;

            internal float Ground(float age) => foot.y +
                (age > 0 && bounce > .0001f ? rise * Clamp(age / bounce) : 0);

            internal Vector3 Position(float time)
            {
                float gravity = Gravity(kind);
                var horizontal = velocity - Vector3.up * velocity.y;
                if (time <= flight)
                    return origin + horizontal * (time / (1 + drag * time))
                        + Vector3.up * (time * (velocity.y - .5f * gravity * time));

                float age = Math.Min(time - flight, bounce);
                var point = foot + horizontal * (age * .34f / (1 + drag * flight));
                point.y = Ground(age) + .5f * gravity * age * (bounce - age);
                return point;
            }

            internal Vector3 Tilt(Vector3 offset, float weight = 1)
            {
                offset.y += weight * (slope.x * offset.x + slope.z * offset.z);
                return offset;
            }

            internal float Settle(bool accent) => kind switch
            {
                DebrisKind.Blood => .6f,
                DebrisKind.Water => .095f,
                _ => accent ? .4f : .165f
            };
        }

        readonly Vector3[] vertices;
        readonly Color[] colors;
        readonly Piece[] pieces = new Piece[MaxPieces];
        readonly float[] stainHeights = new float[12];
        readonly Vector3[] speckPositions = new Vector3[Spots.Length];
        static readonly Vector3 Up = Vector3.up;
        Vector3 right, forward, cameraUp, eye;
        Color tint;
        float pixel, startTime, lifetime, fadeAt;
        int count, cursor, extraSpark;
        bool accent, obsidian, hasGround;
        uint random;

        internal MonsterUnit Target { get; private set; }
        internal bool HasBlood => count > 0 && pieces[0].kind == DebrisKind.Blood;
        internal bool Alive(float now) => count > 0 && now - startTime < lifetime;

        internal DebrisBurst(Vector3[] vertices, Color[] colors)
        {
            this.vertices = vertices;
            this.colors = colors;
        }

        internal void Clear()
        {
            Target = null;
            count = 0;
        }

        // 막타로 새 흔적을 남기기 전에 이전 흔적만 짧게 걷는다.
        internal void Fade(float now)
        {
            fadeAt = now;
            lifetime = Math.Min(lifetime, now - startTime + .09f);
        }

        // 전투 보상이나 행동 선택에 쓰는 Unity 난수열은 소비하지 않는다.
        float Range(float low, float high)
        {
            random ^= random << 13;
            random ^= random >> 17;
            random ^= random << 5;
            return low + (high - low) * ((random & 0xffffffu) / 16777216f);
        }

        static float Gravity(DebrisKind kind) => kind switch
        {
            DebrisKind.Metal => 18.3f,
            DebrisKind.Bark => 13.9f,
            DebrisKind.Scale => 15.2f,
            DebrisKind.Water => 14.5f,
            _ => 19
        };

        static float Size(DebrisKind kind) => kind switch
        {
            DebrisKind.Blood => 1.39f,
            DebrisKind.Metal => 1.10f,
            DebrisKind.Bark => 1.37f,
            DebrisKind.Scale => 1.27f,
            _ => 1
        };

        internal void Start(MonsterUnit target, float now, DebrisKind material, bool primary, int rank,
            bool black, int seed, Vector3 contact, float ground, Func<Vector3, float> height,
            Vector3 across, Vector3 vertical, Vector3 toEye, float pitch, Color color, bool landed = false)
        {
            Target = target;
            startTime = now;
            lifetime = 0;
            fadeAt = float.PositiveInfinity;
            accent = primary;
            obsidian = black;
            hasGround = height != null;
            random = unchecked((uint)seed * 2654435761u + 1423u);
            if (random == 0) random = 3;
            right = across.normalized;
            forward = Vector3.Cross(right, Up).normalized;
            cameraUp = vertical;
            eye = toEye;
            pixel = Math.Max(.0095f, Math.Min(.0165f, pitch));
            tint = color;
            Vector3 center = contact + eye * .072f;
            center.y = Math.Max(ground + Clearance + .46f, center.y);

            // 주 대상은 갑옷 10, 나무와 비늘 7, 어인 6(물 한 방울 포함). 강타·그로기·막타에는 하나 더.
            int bonus = rank > 0 ? 1 : 0;
            int basic = material switch { DebrisKind.Metal => 7, DebrisKind.Bark => 6, _ => 5 };
            int added = material switch { DebrisKind.Metal => 3, DebrisKind.Scale => 2, _ => 1 };
            count = basic + bonus + (primary ? added : 0);
            if (landed)
            {
                count = material == DebrisKind.Scale ? 7 : 5;
                center.y = ground + Clearance + .04f;
            }

            extraSpark = 7 + bonus;
            for (int i = 0; i < count; i++)
            {
                ref var piece = ref pieces[i];
                piece = default;
                piece.kind = primary && material == DebrisKind.Water && i != 3 ? DebrisKind.Blood : material;
                Launch(ref piece, i, center, rank, i >= basic + bonus);
                if (landed)
                {
                    // 흩어진 조각은 몸 아래에서 바깥으로 한 번만 튄다. 섬광과 혈흔은 만들지 않는다.
                    float side = (i & 1) == 0 ? 1 : -1;
                    float radius = material == DebrisKind.Scale ? .59f : .34f;
                    piece.origin = center + right * (side * radius * Range(.67f, 1.02f)) + forward * Range(-.22f, .22f);
                    piece.velocity = right * (side * Range(1.6f, 3.1f)) + forward * Range(-1.6f, 1.6f)
                        + Up * Range(.95f, 1.9f);
                    // 넓게 접히는 날개 앞쪽으로 비늘 일부만 흘려 보낸다.
                    if (material == DebrisKind.Scale && i < 5)
                    {
                        float reach = target.Grade == MonsterGrade.Elite ? .56f : .40f;
                        piece.origin -= forward * (reach * (i < 2 ? 1.20f : .82f));
                        piece.velocity -= forward * (i < 2 ? 1.65f : .92f);
                    }
                    piece.size = Range(.54f, .87f);
                    piece.delay *= .36f;
                }

                Land(ref piece, ground + Clearance, height);
                if (i == 0 && piece.kind == DebrisKind.Blood) SampleStain(piece, height);
                lifetime = Math.Max(lifetime, piece.delay + piece.flight + piece.bounce + Stay(i) + .025f);
            }
        }

        float Stay(int index) => index == 0 && HasBlood ? 1.1f : pieces[index].Settle(accent);

        void Launch(ref Piece p, int i, Vector3 center, int rank, bool additional)
        {
            var kind = p.kind;
            bool liquid = kind is DebrisKind.Water or DebrisKind.Blood;
            float weight = i < 2 ? 1 : i < 4 ? .76f : .55f;
            float sign = i % 4 is 0 or 3 ? 1 : -1;
            if (kind is DebrisKind.Metal or DebrisKind.Bark) sign = -sign;
            if (liquid && i == 1) sign = 1;
            if (liquid && i == 4) sign = -1;

            float lift = Range(.24f, 2.29f);
            if (i == 0) lift = kind == DebrisKind.Blood ? 1.02f : 1.74f;
            if (i == 2) lift = -Range(.3f, 1.2f);
            if (i == 3) lift = 2.58f;
            if (liquid && i == 1) lift = 1.59f;
            if (liquid && i == 4) lift = -.27f;
            if (kind == DebrisKind.Metal && i == 1) lift = 2.43f;
            float speed = Range(1.28f, 3.12f);
            speed = i switch { 0 => 2.78f, 1 => 3.16f, 2 => 3.09f, 3 => 1.53f, 4 => 2.24f, _ => speed };
            float depth = Range(-1.8f, .65f);
            depth = i switch { 0 => -2.06f, 1 => -1.12f, 3 => -1.65f, 4 => -2.18f, _ => depth };
            if (i == 1 && kind == DebrisKind.Metal) depth = -.62f;
            if (i == 1 && kind == DebrisKind.Scale) depth = -.76f;
            if (additional)
            {
                // 추가분은 기존 궤적 사이로 빠져나간다. 착지 때 켜지는 광점 수는 그대로 둔다.
                (speed, depth, lift, sign, weight) = i switch
                {
                    5 => (2.38f, -2.37f, 1.77f, -1f, .83f),
                    6 => (3.26f, -.36f, 1.21f, 1f, .74f),
                    7 => (2.91f, -2.16f, .21f, -1f, .92f),
                    8 => (2.91f, -1.97f, 1.73f, 1f, .86f),
                    9 => (3.04f, -.69f, 1.31f, -1f, .63f),
                    _ => (2.56f, -2.08f, .91f, 1f, .69f)
                };
            }
            float boost = (rank == 0 ? 1 : 1.105f) * (kind == DebrisKind.Bark ? 1.12f : 1);
            if (rank == 1) lift -= .57f;
            p.velocity = (sign * right * speed + forward * depth + Up * lift) * boost;
            p.spin = Range(8, 17) * sign * (kind == DebrisKind.Bark ? .73f : 1);
            p.phase = Range(0, 6.2831853f);
            p.drag = Range(.28f, .69f) * (kind == DebrisKind.Bark ? 1.32f : 1);
            p.origin = center + eye * (.032f + Range(.01f, .12f)) + Up * Range(-.055f, .052f)
                + right * sign * Range(.02f, .085f);
            p.delay = .011f + (i % 3) * .01f + Range(0, .022f);
            p.size = weight * (rank == 0 ? 1 : 1.075f) * Range(.88f, 1.14f);
            if (accent) p.size *= Size(kind);
        }

        void Land(ref Piece p, float floor, Func<Vector3, float> height)
        {
            float gravity = Gravity(p.kind);
            float speed = 0;
            // 접지점을 두 번 보정한다. 발밑과 멀리 튀는 조각의 높이가 다를 수 있다.
            for (int step = 0; step <= (hasGround ? 2 : 0); step++)
            {
                if (step > 0) floor = height(p.Position(p.flight)) + Clearance;
                float vy = p.velocity.y;
                speed = (float)Math.Sqrt(Math.Max(0, vy * vy + 2 * gravity * (p.origin.y - floor)));
                p.flight = Math.Max(.001f, (vy + speed) / gravity);
            }
            p.foot = p.Position(p.flight);
            p.foot.y = floor;
            float restitution = p.kind switch
            {
                DebrisKind.Metal => .265f,
                DebrisKind.Bark => .106f,
                DebrisKind.Scale => .18f,
                _ => 0
            };
            p.bounce = 2 * speed * restitution * Range(.77f, 1.09f) / gravity;
            if (!hasGround) return;
            if (p.bounce > .0001f)
            {
                var rest = p.Position(p.flight + p.bounce + .02f);
                p.rise = height(rest) + Clearance - floor;
            }
            if (p.kind == DebrisKind.Water) return;
            const float e = .107f;
            float x = (height(p.foot + Vector3.right * e) - height(p.foot - Vector3.right * e)) / (2 * e);
            float z = (height(p.foot + Vector3.forward * e) - height(p.foot - Vector3.forward * e)) / (2 * e);
            p.slope = new Vector3(x, 0, z);
        }

        void SampleStain(in Piece p, Func<Vector3, float> height)
        {
            var axis = new Vector3(p.velocity.x, 0, p.velocity.z).normalized;
            var side = Vector3.Cross(axis, Up);
            float radius = pixel * p.size * 1.015f * 1.44f * 1.10f;
            if (hasGround)
            {
                for (int y = -1; y <= 1; y++)
                    for (int x = -1; x <= 2; x++)
                    {
                        var point = p.foot + axis * (x * radius * 13.3f * .42f) + side * (y * radius * 9.2f * .36f);
                        stainHeights[5 + x + 4 * y] = x == 0 && y == 0 ? p.foot.y : height(point) + Clearance;
                    }
            }

            for (int i = 0; i < Spots.Length; i++)
            {
                var spot = Spots[i];
                var point = p.foot + axis * (radius * 13.3f * (spot.x * 3.13f + .4f))
                    + side * (radius * 9.2f * spot.y * 2.63f);
                if (hasGround) point.y = height(point) + Clearance;
                speckPositions[i] = point;
            }
        }

        Vector3 StainPoint(Vector3 origin, Vector3 x, Vector3 y, Vector2 uv, float spread)
        {
            var result = origin + x * uv.x + y * uv.y;
            if (!hasGround) return result;
            float u = 1 + uv.x * spread / .42f, v = 1 + uv.y * spread / .36f;
            int a = (int)u, b = (int)v, j = a + 4 * b;
            float f = u - a, h = v - b;
            result.y = ((1 - f) * stainHeights[j] + f * stainHeights[j + 1]) * (1 - h)
                + ((1 - f) * stainHeights[j + 4] + f * stainHeights[j + 5]) * h;
            return result;
        }
    }
}
