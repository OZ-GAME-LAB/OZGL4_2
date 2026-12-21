using UnityEngine;

namespace OZGL4.Monsters
{
    internal sealed class DragonBoon : DragonCanvas
    {
        const int MarkDelay = 12;
        const int HealDuration = 72;
        internal const int ReleaseDuration = 18;

        readonly DragonVfx library;
        bool heal;
        Vector3 home, forward, across;
        float unit;
        Color tone;

        public DragonBoon(Transform parent, DragonVfx library)
            : base(parent, library, library.boonShader)
        {
            this.library = library;
            mat.SetTexture("_Sand", library.sand);
            mat.SetTexture("_Gust", library.gust);
        }

        public void Reset(bool healing, Vector3 casterFoot, Vector3 recipientFoot, float radius)
        {
            Hide();
            heal = healing;
            home = casterFoot;
            forward = Vector3.ProjectOnPlane(recipientFoot - home, up).normalized;
            if (forward.sqrMagnitude < .01f)
                forward = Vector3.forward;
            across = Vector3.Cross(up, forward);
            unit = radius;

            tone = heal ? new Color(.20f, .55f, .37f) : new Color(.63f, .35f, .17f);
            mat.SetTexture("_Seal", heal ? library.healMark : library.buffMark);
            mat.SetTexture("_Edge", heal ? library.healDetail : library.buffDetail);
            mat.SetVector("_Channel", heal
                ? new Vector4(0, 1, 2.4f, .5f)
                : new Vector4(1, 1, 1.52f, 1.66f));
        }

        // Both clocks are absolute 60 Hz frame counts. Never advance time per draw call.
        public void Draw(Camera camera, int age, Vector3 recipientFoot, int fadeFrames, bool dust = true, bool seal = true)
        {
            BeginFrame(camera);
            if (age < 0)
                return;

            if (dust && age <= 55)
                Sand(age, recipientFoot);
            if (seal && age >= MarkDelay)
                Mark(age - MarkDelay, recipientFoot, fadeFrames);
            Flush();
        }

        void Sand(float frame, Vector3 recipient)
        {
            // Only the healing downstroke sweeps from one wing to the other.
            for (int wing = 0; wing < 2; wing++)
            {
                float side = wing * 2 - 1;
                float delay = heal ? wing * 3 : 0;
                for (int n = 0; n < 54; n++)
                {
                    int k = 161 * wing + n * 13 + 29;
                    float a = R(k), b = R(k + 1), c = R(k + 2);
                    float t = (frame - a * 6 - delay) / (n < 17 ? 23 + 15 * c : 14 + 12 * b);
                    if (t <= 0 || t >= 1)
                        continue;

                    float drift = 1 - (1 - t) * (1 - t);
                    float buoy = 4 * t * (1 - t);
                    var radial = (across * (side * (.36f + b * .84f)) + forward * (c * 1.74f - .62f)).normalized;
                    var point = home + across * side * (.38f + .53f * c) + forward * (a * 1.35f - .61f)
                        + radial * (drift * (.74f + 1.01f * b));
                    float weight = S(.01f, .19f, t) * S(.98f, .26f, t) * library.dragonDust;
                    if (n < 17)
                    {
                        var clay = Color.Lerp(new Color(.105f, .073f, .046f), new Color(.38f, .284f, .176f), a);
                        var puff = point + up * (.052f + (.1f + .36f * b) * buoy);
                        Sprite(puff, Vector3.Lerp(lens.transform.right, radial, .21f), .185f + .31f * drift,
                            .13f + .24f * drift, clay, weight * .54f, 20, n % 4);
                        if (n % 4 == 0)
                            Sprite(puff, radial, .34f + .19f * b, .109f, clay * 1.36f, .29f * weight, 21, 0);
                        if (n % 3 == 1)
                            Sprite(puff + up * .032f, radial, .26f + b * .27f, .24f + .17f * b,
                                clay * .84f, .51f * weight, 7, .63f * a + .32f * t);
                    }
                    else
                    {
                        var pebble = point + up * (.014f + (.11f + .47f * a) * buoy);
                        var heading = Vector3.Lerp(radial, up * (1 - 2 * t), t);
                        Sprite(pebble, heading, .016f + b * .035f, .012f + R(k + 3) * .009f,
                            new Color(.39f, .271f, .163f), weight * .83f, 5, a);
                    }
                }
            }

            for (int n = 0; n < 31; n++)
            {
                float a = R(265 + n * 8), b = R(87 + n * 9), t = (frame - a * 5 - 1) / 15;
                if (t <= 0 || t >= 1)
                    continue;
                var p = Vector3.Lerp(home, recipient, Mathf.SmoothStep(.08f, .89f, t))
                    + up * (.035f + .21f * b) + across * (a - .5f) * (2.42f - .7f * t);
                p += forward * (R(n + 91) - .5f) * .48f;
                var tint = new Color(.37f, .26f, .158f);
                float wave = Mathf.Sin(t * Mathf.PI) * library.dragonDust;
                if (n % 4 == 0)
                    Sprite(p, forward, .23f + b * .26f, .08f + .085f * b, tint, .21f * wave, 21, 0);
                Sprite(p + up * .042f, lens.transform.right, .22f + .11f * b, .139f + .104f * b,
                    tint * .76f, .47f * wave, 20, n % 4);
                Sprite(p + up * (.06f + .145f * b), forward, .028f, .014f, tint * 1.4f, .82f * wave, 5, t);
            }
        }

        void Mark(int t, Vector3 at, int fadeFrames)
        {
            if (heal ? t >= HealDuration : fadeFrames >= ReleaseDuration)
                return;

            float grow = S(0, heal ? 16 : 22, t);
            float pulse = S(3, 13, t) * S(37, 14, t);
            float weight = S(0, 9, t) * (heal ? S(71, 43, t) : S(ReleaseDuration, 0, fadeFrames));
            if (!heal)
            {
                // Keep the original phase even when the mark outlives the cast.
                float breath = .5f - .5f * Mathf.Cos(((t - 31) % 90) * Mathf.PI / 45);
                weight *= Mathf.Lerp(1, .77f + .11f * breath, S(26, 61, t));
            }

            float size = unit * 1.14f * (.92f + .08f * grow);
            float angle = heal ? 0 : 14 * grow + 6 * S(17, 61, t);
            var x = Quaternion.AngleAxis(angle, up) * Vector3.right * size;
            var y = Vector3.Cross(x, up);
            var color = tone * (.61f + .42f * pulse);
            color.a = weight;
            int offset = pos.Count;
            pos.Add(at - x - y);
            pos.Add(at + x - y);
            pos.Add(at + x + y);
            pos.Add(at - x + y);
            for (int k = 0; k < 4; k++)
            {
                col.Add(color);
                uv.Add(new Vector4(k == 1 || k == 2 ? 1 : -1, k >= 2 ? 1 : -1, 22, grow));
            }
            tri.Add(offset);
            tri.Add(offset + 1);
            tri.Add(offset + 2);
            tri.Add(offset);
            tri.Add(offset + 2);
            tri.Add(offset + 3);

            lamp.transform.position = at + up * .34f;
            lamp.enabled = true;
            lamp.range = 2.1f;
            lamp.intensity = (.57f + .88f * pulse) * weight;
            lamp.color = tone;
            if (t < 68)
                Sparks(at, t, size, weight);
        }

        void Sparks(Vector3 at, float t, float size, float weight)
        {
            var pale = Color.Lerp(tone, new Color(1.25f, .97f, .68f), .47f);
            int count = heal ? 21 : 15;
            for (int n = 0; n < count; n++)
            {
                int seed = 256 * n + 31;
                float a = R(seed), b = R(seed + 17), c = R(seed + 6);
                float u = (t - n % 3 * 3 - a * 22 - 4) / (19 + 17 * c);
                if (u < 0 || u >= 1)
                    continue;
                float angle = n * 2.39996f + (heal ? 0 : u * .71f);
                var dir = new Vector3(Mathf.Sin(angle), 0, Mathf.Sin(angle + Mathf.PI * .5f));
                var point = at + dir * size * (.68f + .21f * b + (heal ? -.18f * u : 0));
                float alpha = S(0, .19f, u) * S(.99f, .38f, u) * weight;
                var rise = point + up * (.028f + u * (.44f + .58f * b));
                Sprite(rise, up, .039f + .037f * c, .018f, pale, alpha * .91f, 5, u);
                if (heal)
                    Sprite(rise, up, .118f, .066f, tone, .38f * alpha, 3, angle);
                else
                    Sprite(point + up * .23f, up, .35f, .058f, tone, .29f * alpha, 4, angle);
            }
        }
    }
}
