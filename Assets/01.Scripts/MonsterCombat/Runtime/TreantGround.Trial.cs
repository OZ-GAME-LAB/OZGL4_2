using UnityEngine;
using static UnityEngine.Mathf;

namespace OZGL4.Monsters
{
    // 보스가 쓰는 흙, 암편, 낙엽과 같은 재질이다. 위치는 출발 때 전장에 남기고 캐릭터를 따라가지 않는다.
    internal sealed partial class TreantGround
    {
        // 실제로 디딘 한 발에서만 흙이 퍼진다. 뿌리가 올라오는 동안은 같은 흙먼지 표면에 덧그린다.
        internal void Footprint(Camera camera, Vector3 at, float since, float size, int seed, bool roots)
        {
            if (!roots) dust.Reset();
            if (since >= .384f)
            {
                if (!roots) dust.Clear();
                return;
            }
            right = camera.transform.right;
            above = camera.transform.up;
            forward = Vector3.ProjectOnPlane(camera.transform.forward, up).normalized;
            sideways = Vector3.Cross(up, forward);
            float t = (since + .014f) / .398f;
            DustBurst(at, t, seed, size);
            for (int j = 0; j < 10; ++j)
            {
                int n = seed + 133 * j;
                var drift = Orient(6.2831853f * (.1f * j + .08f * Random01(n + 1)));
                float w = 1 - Pow(1 - t, 4);
                float rad = (.57f + .44f * Random01(n + 3)) * size;
                var point = at + drift * ((.42f + w * 1.13f) * rad) + up * (.05f + .176f * size * Sin(t * PI));
                var tint = Color.Lerp(new Color(.464f, .364f, .269f), new Color(.813f, .746f, .617f), Random01(n + 6));
                float opacity = .51f * Ease(0, .136f, t) * Ease(.96f, .19f, t);
                dust.Card(point, right * rad * (1.14f + w), above * rad * (.37f + .57f * w), tint, opacity, 3, j % 4);
            }
            dust.Commit();
        }

        internal void Passage(Camera camera, TreantTravel kind, Vector3 from, Vector3 to, Vector3 spot,
            float time, float duration, bool returning, float size, float fracture, float clearance)
        {
            cam = camera;
            floor = from.y;
            right = cam.transform.right;
            above = cam.transform.up;
            back = returning;
            forward = Vector3.ProjectOnPlane(to - from, up).normalized;
            sideways = Vector3.Cross(up, forward);
            power = size * (back ? .69f : .82f);
            crust.Reset();
            dust.Reset();
            from.y = to.y = spot.y = floor + .012f;
            int key = back ? 16877 : 1951;
            switch (kind)
            {
                case TreantTravel.Tunnel:
                    Fracture(from, to, fracture, key);
                    break;
                case TreantTravel.Leap:
                    if (time < 0) break;
                    float height = Clamp01(clearance * .68f);
                    Shadow(spot, 1.22f + height * .41f, 1.19f + height * .35f, .65f * (1 - height * .65f), .16f);
                    DustBurst(from, (time - duration * .268f) / .397f, key, power * .854f);
                    LandOn(to, time - duration, key + 134, true);
                    break;
            }
            crust.Commit();
            dust.Commit();
        }

        // 손에서 모험가까지 땅이 먼저 일어난다. 불빛 대신 갈라진 흙 양쪽이 그늘을 만든다.
        internal void RootPath(Camera camera, Vector3 origin, Vector3 target, float t, bool hard)
        {
            cam = camera;
            floor = origin.y;
            right = cam.transform.right;
            above = cam.transform.up;
            forward = Vector3.ProjectOnPlane(target - origin, up).normalized;
            sideways = Vector3.Cross(up, forward);
            power = hard ? .638f : .446f;
            back = false;
            crust.Reset();
            dust.Reset();
            origin.y = target.y = floor + .007f;
            for (int i = 0; i < 18; i++)
            {
                int n = 413 + 113 * i;
                float v = (i + .67f) / 18;
                float age = (t - v * .784f) / .524f;
                if (age <= 0 || age >= 1) continue;
                var p = Vector3.Lerp(origin, target, v) + sideways * (Sin(v * 14) * .097f);
                float lift = Sin(age * PI);
                float r = (.32f + Random01(n) * .21f) * power;
                Shadow(p, r * 2.86f, r * 1.92f, lift * .766f, 0);
                float sign = i % 2 == 0 ? -1 : 1;
                var outwards = sideways * sign;
                var top = p + outwards * (r * (.34f + age)) + up * (r * (1.16f * lift - .49f));
                DrawRock(n, top, forward, sign * (22 + 75 * lift), new Vector3(.97f, .813f, .74f) * r, earth);
                dust.Card(top + up * .147f, right * (r * 2.72f), above * r * 1.83f,
                    new Color(.668f, .573f, .438f), .64f * lift, 3, n % 4);
                Spray(n, p, age, .33f, .52f, i % 6 == 0);
            }
            DustBurst(target, (t - .80f) * 1.28f, 3226, power * 1.27f);
            crust.Commit();
            dust.Commit();
        }

        // 손과 타점 사이에는 땅속 뿌리가 지나는 순간에만 낮은 모래먼지가 일어난다.
        internal void RootStrike(Camera camera, Vector3 left, Vector3 rightHand, Vector3 target,
            float t, bool heavy, float returning)
        {
            cam = camera;
            right = cam.transform.right;
            above = cam.transform.up;
            var origin = (left + rightHand) * .5f;
            floor = origin.y;
            forward = Vector3.ProjectOnPlane(target - origin, up).normalized;
            sideways = Vector3.Cross(up, forward);
            power = heavy ? .79f : .63f;
            back = false;
            crust.Reset();
            dust.Reset();
            target.y = origin.y = floor + .014f;
            // 처음 땅에 닿을 때만 흙덩이가 튀고, 뽑을 때는 잔흙만 따라온다.
            Rake(left, 437, t, returning);
            if ((left - rightHand).sqrMagnitude > .114f) Rake(rightHand, 832, t, returning);
            bool inward = returning >= 0;
            for (int i = 0; i < 16; ++i)
            {
                int n = 413 + 113 * i;
                float u = (i + .19f + .62f * Random01(n + 8)) / 16;
                float age = inward ? (returning - (1 - u)) / .52f : (t - .78f * u) / .48f;
                if (age <= 0 || age >= 1) continue;
                var p = Vector3.Lerp(origin, target, u);
                float side = Random01(n + 3) * 2 - 1;
                float r = (.52f + .34f * Random01(n)) * power * (inward ? .81f : 1);
                p += sideways * (side * r * (.33f + age * .64f)) + up * (r * (.12f + age * .36f));
                float fade = Ease(0, .22f, age) * Ease(1, .23f, age);
                var tint = Color.Lerp(earth, new Color(.658f, .597f, .489f), .38f + .62f * Random01(n + 5));
                float spread = r * (.78f + .74f * age);
                dust.Card(p, right * spread, above * (spread * .61f), tint, fade * (inward ? .38f : .51f), 3, n % 4);
            }
            float emergence = (t - .706f) / 1.738f;
            if (emergence > 0 && emergence < 1)
            {
                Shadow(target, 1.064f, .634f, Ease(0, .14f, emergence) * Ease(1, .66f, emergence), .33f);
                DustBurst(target, emergence * 1.71f, 3226, power * .87f);
                for (int j = 0; j < 19; j++)
                {
                    int seed = 2587 + j * 83;
                    // 가시를 따라 수직으로 올라간 흙이 한 박자 늦게 떨어진다.
                    float a = (emergence - .141f * Random01(seed)) * 1.173f;
                    Spray(seed, target, a, power * (.869f + .99f * Random01(seed + 5)), .473f, j % 8 == 3);
                }
            }
            crust.Commit();
            dust.Commit();
        }

        void Rake(Vector3 at, int seed, float time, float returning)
        {
            if (returning > .806f) DustBurst(at, (returning - .806f) * 1.345f, seed + 11, .44f);
            float age = (time + .061f) * .629f;
            if (age >= 1) return;
            Shadow(at, power * 1.22f, power * .977f, Ease(1, .2f, age), .35f);
            DustBurst(at, age, seed, power * .966f);
            for (int i = 0; i < 14; ++i)
            {
                int n = seed + 253 * i;
                float t = age - .066f * Random01(n + 1);
                Spray(n, at, t, (.51f + .673f * Random01(n + 7)) * power, power, false);
            }
        }

        // 발 가까이서 넓게 터진 모래가 상대 발밑까지 밀려간다.
        // 돌은 그 자리에 들렸다가 눕고, 가벼운 흙과 잎만 옆으로 튄다.
        internal void Stamp(Camera camera, Vector3 foot, Vector3 target, float t)
        {
            cam = camera;
            floor = foot.y;
            right = cam.transform.right;
            above = cam.transform.up;
            forward = Vector3.ProjectOnPlane(target - foot, up).normalized;
            sideways = Vector3.Cross(up, forward);
            power = .884f;
            back = false;
            crust.Reset();
            dust.Reset();
            foot.y = target.y = floor + .011f;
            LandOn(foot, t * .347f, 6119, true);
            DustBurst(foot + forward * .41f, t * 1.527f, 7105, .911f);
            // 발이 닿은 곳에서 넓은 부채꼴로 밀린 흙이 모험가의 발밑까지 번진다.
            for (int i = 0; i < 13; i++)
            {
                float side = (i - 6) / 6f;
                float d = (t - .129f * side * side) / .958f;
                if (d <= 0 || d >= 1) continue;
                int n = 8731 + i * 127;
                float crest = Ease(0, .146f, d) * Ease(1, .707f, d);
                float width = .782f + 1.137f * Ease(0, .731f, d);
                var edge = Vector3.Lerp(foot, target, d) + sideways * (width * side);
                float r = (.32f + .251f * Random01(n)) * crest;
                Shadow(edge, .78f, .59f, crest, -.118f * side);
                var curl = edge + up * (.098f + .26f * crest);
                dust.Card(curl, right * (2.06f * r), above * (1.157f * r),
                    new Color(.924f, .815f, .642f), .505f * crest, 3, n % 4);
            }
            // 한 줄로 이어지는 돌 대신 지면에 낮게 번지는 흙으로 파동의 방향을 보여 준다.
            for (int i = 0; i < 18; i++)
            {
                int n = 5213 + i * 127;
                float d = (i + .25f + .53f * Random01(n)) / 18;
                var p = Vector3.Lerp(foot, target, d);
                float width = .532f + .703f * Sin(d * PI);
                float grain = Random01(n + 4);
                var clay = Color.Lerp(new Color(.538f, .433f, .322f), new Color(.809f, .713f, .594f), grain);
                for (int j = -1; j <= 1; j++)
                {
                    int k = n + j + 21;
                    float age = (t - d * .93f - Abs(j) * .064f - .044f * Random01(k)) / .527f;
                    if (age <= 0 || age >= 1) continue;
                    float lift = Ease(0, .19f, age) * Ease(1, .268f, age);
                    float spread = width * (j * (.57f + age * .71f) + .31f * (Random01(k + 4) - .5f));
                    var m = p + sideways * spread + forward * (.438f * age);
                    var plume = m + up * (.092f + .272f * lift + age * .177f);
                    float r = (.621f + .268f * Random01(k + 7)) * (.795f + age * .59f);
                    dust.Card(plume, right * r, above * (.636f * r), clay, lift * (j == 0 ? .571f : .399f), 3, k % 4);
                    if (j == 0)
                        Shadow(m, r, width * 1.18f, .584f * lift, .143f);
                }
            }
            // 한쪽 가장자리의 흙은 중앙보다 늦게 솟는다. 마디마다 폭과 묻힌 깊이가 다르다.
            for (int i = 0; i < 26; i++)
            {
                int n = 1733 + 109 * i;
                float d = (i + .14f + Random01(n + 3) * .72f) / 26;
                float side = (i % 3 - 1) * .735f + Random01(n) * .53f - .265f;
                float age = (t - d * .906f - side * side * .098f) / .546f;
                if (age <= 0 || age >= 1) continue;
                float crest = Ease(0, .273f, age) * Ease(1, .32f, age);
                float span = .642f + .796f * Sin(d * PI);
                var seat = Vector3.Lerp(foot, target, d) + sideways * (side * span);
                float r = (.231f + .252f * Random01(n + 6)) * (1 - .23f * Abs(side));
                Shadow(seat, r * 2.48f, r * 1.98f, crest * .81f, side * .44f);
                var top = seat + up * (r * (1.54f * crest - .896f));
                DrawRock(n, top, sideways, 12 + 43 * crest, new Vector3(.91f, .837f, 1.215f) * r, earth);
                var wisp = seat + sideways * (side * age * .484f) + forward * (.244f * age) + up * (.083f + .20f * crest);
                dust.Card(wisp, right * r * (2.06f + age), above * r * 1.526f,
                    new Color(.661f, .56f, .432f), .624f * crest, 3, n % 4);
                Spray(n, seat, age, .237f + .235f * Random01(n + 9), .552f, i % 9 == 2);
            }
            if (t > .866f)
            {
                float contact = (t - .866f) * 1.034f;
                BreakSurface(target, contact, 7478, false);
                DustBurst(target, contact * 1.273f, 9477, .927f);
                for (int i = 0; i < 23; i++)
                {
                    int seed = 9463 + i * 141;
                    Spray(seed, target, contact - .119f * Random01(seed), .34f + .45f * Random01(seed + 4), .724f, i % 9 == 0);
                }
            }
            crust.Commit();
            dust.Commit();
        }

        void LandOn(Vector3 center, float since, int seed, bool heavy)
        {
            if (since < -.018f || since > .422f) return;
            float r = heavy ? power : power * .67f;
            if (heavy) BreakSurface(center, (since + .013f) / .366f, seed, false);
            DustBurst(center, (since + .017f) / .323f, seed + 211, r);
            int count = heavy ? 39 : 17;
            for (int i = 0; i < count; i++)
            {
                int n = seed + 31 * i;
                float t = (since - Random01(n + 7) * .032f) / (.207f + Random01(n) * .156f);
                Spray(n, center, t, (.46f + Random01(n + 1) * .82f) * r, r, i % 7 == 0);
            }
        }

        // 왕복 두 번의 흔적은 각각의 출발 시간으로 계산한다. 되돌아가는 순간에도 앞서 튄 자갈이 떨어진다.
        internal void Roll(Camera camera, Vector3 home, Vector3 away, float time, float arrive, float hit,
            float leave, float duration, float turns, float size, bool ram)
        {
            cam = camera;
            right = cam.transform.right;
            above = cam.transform.up;
            floor = home.y;
            crust.Reset();
            dust.Reset();
            home.y = away.y = floor + .012f;
            float r = Clamp(size, .74f, 1.18f);
            if (time < hit + .52f)
                TrackDust(home, away, time, arrive, hit, turns, r, false, ram);
            if (time > leave)
                TrackDust(away, home, time - leave, duration, duration, turns, r, true, ram);
            crust.Commit();
            dust.Commit();
        }

        void TrackDust(Vector3 start, Vector3 end, float time, float span, float impact,
            float turns, float size, bool returning, bool ram)
        {
            forward = Vector3.ProjectOnPlane(end - start, up).normalized;
            sideways = Vector3.Cross(up, forward);
            back = returning;
            power = size * (back ? .87f : 1) * (ram ? 1.1f : 1);
            int key = back ? 16877 : 1951;
            float Phase(float t) => returning ? TreantGrowth.WheelPhase(t) : TreantGrowth.Track(t, impact / span);
            float at = time / span;
            var spot = Vector3.Lerp(start, end, Phase(at));
            float spin = TreantGrowth.WheelPhase(at) * 2 * PI * turns;
            float energy = Ease(.059f, .262f, at) * Ease(1.08f, .82f, at);
            if (energy > 0)
            {
                Shadow(spot, 2.21f * size, 1.78f * size, .92f * energy, .18f);
                var hub = spot + up * 1.31f * size + forward * ((back ? -.41f : .41f) * size);
                Wake(hub, spin, energy, size, key);
            }

            DustBurst(start, time / .31f, key + 87, power * 1.188f);
            DustBurst(end, (time - span * .853f) / .296f, key + 207, power * 1.24f);
            LandOn(end, time - impact, key + 89, true);

            // 접지점에서 양옆으로 흙이 밀린다. 도착한 뒤에는 흙먼지보다 자갈이 늦게 떨어진다.
            for (int i = 0; i < 86; i++)
            {
                int n = key + 163 * i;
                float step = .054f + .893f * (i + .5f) / 86;
                float u = (time - step * span) / (.246f + Random01(n) * .226f);
                if (u <= 0 || u >= 1) continue;
                float sign = i % 2 == 0 ? 1 : -1;
                var side = sideways * sign;
                var p = Vector3.Lerp(start, end, Phase(step)) + side * ((.147f + Random01(n + 7) * .45f) * size);
                var dir = side * (.479f + .795f * Random01(n + 1)) - forward * (.524f + Random01(n + 5));
                float fade = Ease(0, .093f, u) * Ease(1, .281f, u) * power;
                float radius = (.723f + Random01(n + 6) * .598f) * (.559f + u);
                var trail = p + dir * ((1.8f - u) * u) + up * (.245f + .621f * u);
                if (i % 3 != 1)
                {
                    var clay = Color.Lerp(new Color(.469f, .413f, .332f), new Color(.86f, .753f, .586f), Random01(n + 5));
                    dust.Card(trail, right * radius, above * radius * .821f, clay, .94f * fade, 3, n % 4);
                    dust.Card(trail, forward * (.755f + radius), up * (.253f + radius * .614f), clay, .366f * fade, 4);
                    dust.Card(p, forward * (.24f + Random01(n + 4) * .63f), side * (.17f + .28f * u), dark, .61f * fade, 0);
                }
                if (i % 5 == 1)
                {
                    Spray(n + 271, p, u, .41f + Random01(n + 9) * 1.18f, 1.03f, true);
                    continue;
                }
                float h = (.21f + Random01(n + 2) * .921f) * 4 * u * (1 - u);
                var shard = p + dir * (u * 1.65f) + up * h;
                float s = (.045f + .126f * Random01(n + 3)) * Ease(1, .624f, u);
                DrawRock(n, shard, sideways, 367 * u, new Vector3(s * 1.52f, s, s * .728f), Color.Lerp(loam, top, Random01(n + 4)));
                Shadow(shard, s * 2.4f, s * 2, fade * .49f, 1.3f);
                if (i % 3 == 0)
                    DrawRock(n + 61, p + side * .1f + up * (.077f - u * .197f), forward, sign * (25 - 50 * u),
                        new Vector3(.18f, .16f, .282f) * size, earth);
            }
        }

        // 회전면을 따라 흩어지는 잎과 나무 가루. 지나온 부분은 반경이 퍼지면서 더 가늘어진다.
        void Wake(Vector3 hub, float turn, float energy, float size, int key)
        {
            float near = Vector3.Dot(sideways, cam.transform.position - hub) < 0 ? -1 : 1;
            for (int i = 0; i < 38; i++)
            {
                int n = key + 61 * i;
                float a = turn + 2 * PI * Random01(n + 12);
                var radial = up * Cos(a) + forward * Sin(a);
                var tangent = forward * Cos(a) - up * Sin(a);
                float lane = Random01(n + 3) * 2 - 1;
                float radius = size * (1.24f + Random01(n + 2) * .403f);
                var pt = hub + radial * radius + sideways * (lane * 1.134f * size);
                float s = (.065f + .09f * Random01(n + 5)) * size;
                var tint = Color.Lerp(new Color(.42f, .394f, .123f), new Color(.879f, .66f, .257f), Random01(n));
                if (pt.y > floor) dust.Card(pt, tangent * s * 1.75f, (radial + sideways * lane) * s, tint, energy, 2);
                if (i >= 12) continue;
                float band = i % 3 == 0 ? near * .882f : lane * .81f;
                float reach = 1.03f + Random01(n + 9) * 1.84f;
                for (int j = 0; j < 15; j++)
                {
                    float f = j / 15f;
                    float angle = a - f * reach;
                    var normal = up * Cos(angle) + forward * Sin(angle);
                    var along = forward * Cos(angle) - up * Sin(angle);
                    float width = (.10f + .087f * Random01(n + 11)) * (1 - .768f * f);
                    var p = hub + normal * (radius + f * .198f) + sideways * (size * band) - forward * (f * f * .36f);
                    float fade = energy * Sin((f + .056f) * PI) * Ease(.02f, .38f, p.y - floor);
                    var strip = normal * .91f + sideways * band;
                    var line = i % 3 == 1 ? new Color(.935f, .745f, .488f) : new Color(.982f, .918f, .747f);
                    dust.Card(p, along * (reach * radius * .092f), strip * width, line, .449f * fade, 4);
                    if (j < 9 && i % 2 == 0)
                        dust.Card(p, along * (reach * radius * .138f), strip * (.041f * size), line, .609f * fade, 4);
                }
            }
            for (int i = 0; i < 12; i++)
            {
                int n = key + 227 * i;
                float u = Random01(n);
                float offset = (Random01(n + 3) - .5f) * size * 1.998f;
                var p = hub - forward * ((1.004f + u * 1.638f) * size) + sideways * offset + up * (size * (Random01(n + 1) * 1.88f - .96f));
                var line = new Color(.834f, .724f, .554f);
                dust.Card(p, forward * ((1 + u) * size), above * (.046f + .102f * Random01(n + 4)), line, energy * .64f, 4);
            }
        }

    }
}
