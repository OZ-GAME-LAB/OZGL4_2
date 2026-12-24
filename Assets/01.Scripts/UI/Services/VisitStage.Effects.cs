using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using System.Collections.Generic;

namespace GameLab.UI
{
    public sealed partial class VisitStage
    {
        VolumeProfile grade;
        ColorAdjustments gradeColor;
        Bloom bloom;
        Vignette vignette;
        DepthOfField depthOfField;
        Light moon, guideLight;
        Mesh dust;
        const int quads = 1185;
        readonly Vector3[] vertices = new Vector3[quads * 4];
        readonly Color[] colors = new Color[quads * 4];
        readonly List<(Light lamp, float basePower, bool flicker)> lamps = new();
        float routeAge, fireRest, benchPulse, forgeBeat;

        void SetupEffects()
        {
            var stage = gameObject;
            grade = ScriptableObject.CreateInstance<VolumeProfile>();
            var zone = stage.AddComponent<Volume>(); zone.priority = 160; zone.isGlobal = true; zone.sharedProfile = grade;
            gradeColor = grade.Add<ColorAdjustments>(false);
            bloom = grade.Add<Bloom>(false);
            vignette = grade.Add<Vignette>(false);
            depthOfField = grade.Add<DepthOfField>(false);

            var spark = stage.AddComponent<MeshFilter>(); var draw = stage.AddComponent<MeshRenderer>();
            dust = new Mesh() { name = "Motes at dusk" }; dust.MarkDynamic(); spark.sharedMesh = dust;

            draw.sharedMaterial = embers; draw.shadowCastingMode = ShadowCastingMode.Off; draw.receiveShadows = false;

            var coords = new Vector2[quads * 4]; var index = new int[quads * 6];
            for (int idx = 0; idx < quads; ++idx)
            {
                int j = idx * 4; int k = idx * 6;
                coords[j] = Vector2.zero; coords[j + 1] = Vector2.right; coords[j + 2] = Vector2.one; coords[j + 3] = Vector2.up;
                index[k] = j; index[k + 1] = j + 1; index[k + 2] = j + 2; index[k + 3] = j + 2; index[k + 4] = j + 3; index[k + 5] = j;
            }
            dust.vertices = vertices; dust.uv = coords; dust.triangles = index; dust.bounds = new Bounds(focus, Vector3.one * 80);

            CreateLights();
        }
        Light AddLight(int k, string title, Vector3 p, Color c, float power, float fall, bool breathe)
        {
            var spot = new GameObject(title); spot.transform.SetParent(sites[k].transform, false); spot.transform.position = focus + origins[k] + p;
            var source = spot.AddComponent<Light>(); source.type = LightType.Point; source.color = c;
            source.intensity = power; source.range = fall; source.shadows = LightShadows.None; source.renderMode = LightRenderMode.ForcePixel;
            lamps.Add((source, power, breathe)); return source;
        }

        void Aim(Vector3 point, float tilt, float yaw, float range, float fov, float off = .5f, float height = .5f)
        {
            var q = Quaternion.Euler(tilt, yaw, 0);
            var half = range * Mathf.Tan(fov * Mathf.Deg2Rad * .5f);
            view.fieldOfView = fov;
            view.transform.SetPositionAndRotation(focus + point - q * new Vector3((off - .5f) * half * 2 * view.aspect, (height - .5f) * half * 2, range), q);
        }


        float Arc(float q) => Mathf.Sin(Mathf.Clamp01(q) * Mathf.PI);
        Color Fuel(float q)
        {
            return Color.Lerp(new Color(1, .433f, .067f), new Color(.083f, .54f, 1), Smooth(.22f, .66f, q));
        }
        Vector3 SparkPosition(float elapsed, int strand = 0)
        {
            float q = Mathf.Clamp01(elapsed / 2.44f);
            float move = Smooth(-.17f, 2.55f, elapsed);
            var focusA = focus + new Vector3(.53f, .91f, -.92f);
            var focusB = focus + origins[1] + new Vector3(-2.58f, 1.02f, -1.445f);
            float w = Arc(q);
            float pan = Mathf.Lerp(-65f, 17f, move) + Mathf.Sin(Mathf.PI * move) * 12;
            var axis = Quaternion.Euler(0, pan, 0);
            float height = w * (.49f + .36f * Mathf.Sin(q * 11.8f - .65f)) + .39f * Arc(Mathf.InverseLerp(.55f, 1f, q));
            float angle = 5.1f * Mathf.PI * q;
            float scatter = w * (.086f + .061f * Mathf.Sin(8 * q));
            return Vector3.Lerp(focusA, focusB, move) + axis * new Vector3(w * (.58f + .44f * Mathf.Sin(7 * q)), height, -.71f * w)
             + strand * scatter * new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), -Mathf.Cos(angle));
        }

        void LightScene()
        {
            RenderSettings.sun = moon; moon.color = new Color(.585f, .727f, 1); moon.intensity = 1.06f;
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared; RenderSettings.fogColor = new Color(.142f, .181f, .281f); RenderSettings.fogDensity = .0275f;
            RenderSettings.ambientLight = new Color(.283f, .286f, .394f);
            gradeColor.postExposure.Override(.33f); gradeColor.saturation.Override(-3); gradeColor.contrast.Override(3);
            bloom.threshold.Override(.9f); bloom.intensity.Override(.395f); bloom.highQualityFiltering.Override(true); bloom.scatter.Override(.6f);
            vignette.intensity.Override(.268f); vignette.smoothness.Override(.4f); vignette.rounded.Override(true);
            depthOfField.mode.Override(DepthOfFieldMode.Gaussian);
            depthOfField.highQualitySampling.Override(true); depthOfField.gaussianMaxRadius.Override(1.3f);
        }
        void CreateLights()
        {
            AddLight(0, "Warm wall", new Vector3(-2.8f, 1.9f, -4.62f), new Color(1, .59f, .2f), 6.6f, 5.5f, true);
            AddLight(0, "Amber counter", new Vector3(1.76f, 2.05f, -5.56f), new Color(1, .64f, .3f), 5.4f, 6.4f, false);
            AddLight(0, "Wood", new Vector3(2.81f, 1.8f, -2.8f), new Color(1, .497f, .239f), 3.3f, 4.9f, true);
            AddLight(1, "Water", new Vector3(-2.58f, 1.42f, -1.59f), new Color(.126f, .628f, 1), 5.2f, 4.75f, true);
            AddLight(1, "Spirit table", new Vector3(.15f, 1.8f, -1.9f), new Color(.55f, .43f, 1), 5.2f, 5f, false);
            AddLight(1, "Lantern", new Vector3(-1.9f, 3.07f, -.9f), new Color(.58f, .429f, .96f), 1.9f, 3.5f, true);
            AddLight(2, "Hearth", new Vector3(.4f, .64f, -1.08f), new Color(1, .534f, .17f), 3.35f, 5.1f, true);
            AddLight(2, "Coals", new Vector3(.34f, .37f, -1.16f), new Color(1, .38f, .105f), 2.35f, 4f, true);
            AddLight(2, "Wagon light", new Vector3(-7.5f, 2f, 1.8f), new Color(.56f, .67f, 1), 3.77f, 8.3f, false);

            AddLight(0, "Pavilion", new Vector3(.29f, 2.68f, -3.48f), new Color(1, .57f, .22f), 4.3f, 3.3f, true);
            AddLight(0, "Moon on armour", new Vector3(-.27f, 2.81f, -6.12f), new Color(.41f, .58f, 1), 2.1f, 3.84f, false);
            AddLight(1, "Violet awning", new Vector3(-.67f, 2.85f, -.04f), new Color(.61f, .24f, 1), 3.52f, 3.1f, true);
            AddLight(2, "Ember bounce", new Vector3(.52f, 1.03f, -.87f), new Color(1, .42f, .098f), 1.06f, 2.62f, true);
            guideLight = AddLight(1, "Guiding spark", Vector3.zero, Color.white, 0, 2.18f, false);
        }
        float Smooth(float a, float b, float v) { float t = Mathf.InverseLerp(a, b, v); return t * t * t * (t * (t * 6 - 15) + 10); }
        float Seed(int idx) => Mathf.Repeat(Mathf.Sin(idx * 12.312f) * 9354.32f, 1f);
        void Motes(float age, float spell)
        {
            int j = 0;
            var u = view.transform.right; var v = view.transform.up;
            void Add(Vector3 p, Color c, float w, float h)
            {
                vertices[j] = p - u * w - v * h; vertices[j + 1] = p + u * w - v * h; vertices[j + 2] = p + u * w + v * h; vertices[j + 3] = p - u * w + v * h;
                colors[j] = colors[j + 1] = colors[j + 2] = colors[j + 3] = c; j += 4;
            }
            for (int idx = 0; idx < 110; idx++)
            {
                float a = Seed(idx + 1); float b = Seed(idx + 470); float e = Seed(idx + 280);
                bool fire = idx < 31, magic = idx >= 46;
                float life = Mathf.Repeat(a + age * (.235f + .17f * b) * (magic ? .65f : 1.13f), 1);
                float fade = Mathf.Sin(Mathf.PI * life);
                float ang = b * 6.283f + age * (.74f + e * .44f) + life * 2.65f;
                float rad = (.045f + e * .29f) * (magic ? 1.29f - .67f * fade + .41f * life : .37f + life * .84f);
                float y = life * (magic ? 1.72f : 1.81f) * (1 + b * .43f);
                var p = focus + (magic ? origins[1] + new Vector3(-2.58f, 1.003f, -1.49f) : fire ? new Vector3(.54f, .29f, -.91f) : origins[0] + new Vector3(-2.995f, 1.08f, -4.2f));
                p += new Vector3(rad * Mathf.Cos(ang), y, rad * Mathf.Sin(ang));
                if (magic) { float spin = life * 8f - age * .97f; p.x += .099f * Mathf.Cos(spin); p.z += .099f * Mathf.Sin(spin); } else p.x += life * (.21f + .055f * Mathf.Cos(5 * ang));
                float intensity = fade * (.78f + .22f * Mathf.Sin(age * 5 + b * 9)) * (magic ? .43f + spell * .39f : .88f);
                var c = magic ? new Color(.28f + .3f * e, .78f, 1, intensity) : new Color(1, .26f + .43f * (1 - life), .045f, intensity);
                float size = (.0023f + .0065f * e) * (magic ? 1.32f : fire ? .86f : 1.1f);
                Add(p, c, size, size * (magic ? 1.23f : 2.65f)); c.a *= .072f; Add(p, c, size * 4.8f, size * 4.8f);
            }
            for (int i = 0; i < 78; i++)
            {
                float a = Seed(i + 890), b = Seed(i + 560);
                float p = Mathf.Repeat(Seed(i + 320) + age * .076f, 1);
                var world = focus + new Vector3(-16 + a * 33 + .34f * Mathf.Sin(2 * a + age), .29f + 2.86f * p, -4 + b * 5.92f);
                Color c = a < .64f ? new Color(1, .7f, .3f) : new Color(.43f, .71f, 1); c.a = Mathf.Pow(Mathf.Sin(p * Mathf.PI), 2) * .3f;
                Add(world, c, .015f, .015f);
            }
            for (int i = 0; i < 32; i++)
            {
                float p = i / 32f, a = age * 1.15f + Mathf.PI * 2 * p;
                float r = .38f + .05f * Mathf.Sin(age * 1.18f);
                var ring = focus + origins[1] + new Vector3(-2.58f + Mathf.Sin(a) * r, .977f + .06f * Mathf.Cos(age * 1.35f) + p * .33f, -1.46f + Mathf.Cos(a) * r);
                float glow = (.018f + .072f * spell) * Mathf.Sin(p * Mathf.PI);
                Add(ring, new Color(.12f, .46f, 1f, glow), .078f, .037f);
            }
            for (int strandIndex = 0; strandIndex < 2; strandIndex++)
            {
                for (int k = 0; k < 34; k++)
                {
                    float tail = k / 33f; float l = Mathf.Repeat(.4f * age + strandIndex * .5f - tail * .24f, 1f);
                    float ang = age * 1.91f + l * 5.13f + strandIndex * Mathf.PI;
                    float envelope = Mathf.Pow(1 - tail, 2) * Mathf.Sin(l * Mathf.PI) * (.22f + .75f * spell);
                    float radius = .42f - .21f * l + .013f * Mathf.Sin(ang * 5);
                    Vector3 center = focus + origins[1] + new Vector3(-2.58f + radius * Mathf.Cos(ang), .974f + l * 1.51f, -1.47f + Mathf.Sin(ang) * radius);
                    float sz = .011f - .008f * tail; var col = strandIndex == 0 ? new Color(.23f, .79f, 1, envelope) : new Color(.48f, .37f, 1, envelope);
                    Add(center, col, sz, sz); col.a *= .061f; Add(center, col, sz * 6.6f, sz * 6.6f);
                }
            }

            if (routeAge >= 0 && routeAge < 3.1f)
            {
                for (int ch = -1; ch <= 1; ch++)
                {
                    float angleRad = routeAge, lifetime = Smooth(.09f, .46f, angleRad) * (1 - Smooth(2.37f, 2.67f, angleRad));
                    for (int trailIndex = 0; trailIndex < 105; trailIndex++)
                    {
                        float progress = trailIndex / 104f;
                        float ageOffset = angleRad - (ch == 0 ? .348f : .403f) * progress;
                        float phase = Mathf.Clamp01(ageOffset / 2.44f);
                        var pt = SparkPosition(ageOffset, ch);
                        Color tailColor = Fuel(phase); if (ch != 0) tailColor = Color.Lerp(tailColor, ch == 1 ? new Color(.73f, .4f, 1) : new Color(.9f, .91f, .78f), .52f);
                        float heat = lifetime * Mathf.Pow(1 - progress, 1.95f) * Smooth(.01f, .21f, ageOffset);
                        float width = (ch == 0 ? .019f : .01f) * (1 - .61f * progress);
                        tailColor.a = heat * (ch == 0 ? .46f : .285f);
                        Add(pt, tailColor, width, width);
                        if (ch == 0) { tailColor.a *= .093f; Add(pt, tailColor, width * 3.55f, width * 3.55f); }
                    }
                }
                float bright = Smooth(.1f, .45f, routeAge) * (1 - Smooth(2.37f, 2.68f, routeAge));
                var star = SparkPosition(routeAge);
                var glow = Fuel(routeAge / 2.44f);
                glow.a = .055f * bright;
                Add(star, glow, .39f, .39f);
                glow.a = .375f * bright;
                Add(star, glow, .102f, .102f);
                glow.a = .29f * bright;
                Add(star, glow, .28f, .0065f);
                Add(star, glow, .006f, .16f);
                Add(star, new Color(1, .97f, .84f, bright), .034f, .034f);
                for (int trailIndex = 0; trailIndex < 82; trailIndex++)
                {
                    float lifetime = Mathf.Repeat(age * 1.34f + Seed(trailIndex + 961), 1f);
                    float offset = routeAge - lifetime * .59f;
                    float spin = Seed(trailIndex + 881) * 6.28f;
                    float scale = lifetime * (.16f + Seed(trailIndex + 123) * .28f);
                    var pt = SparkPosition(offset) + new Vector3(scale * Mathf.Sin(spin), scale * Mathf.Cos(spin) - .17f * lifetime * lifetime, .16f * scale);
                    var shade = Fuel(offset / 2.44f); shade.a = Arc(lifetime) * .58f * Smooth(.13f, .41f, offset) * (1 - Smooth(2.4f, 2.93f, routeAge));
                    Add(pt, shade, .006f, .009f);
                }
                if (guideLight)
                {
                    guideLight.transform.position = star + Vector3.up * .22f;
                    guideLight.color = glow; guideLight.intensity = bright * 4.66f;
                }

            }
            else guideLight.intensity = 0;
            for (int pass = 0; pass < 2; ++pass)
            {
                float strength = pass == 1 ? forgeBeat : fireRest;
                var center = focus + (pass == 1 ? origins[1] + new Vector3(-2.58f, 1.00f, -1.445f) : new Vector3(.55f, .46f, -.94f));
                for (int d = 0; d < 53; ++d)
                {
                    float ageOffset = Mathf.Repeat(Seed(d + 151) + age * (.64f + .25f * Seed(d + 771)), 1);
                    float angleRad = Seed(d + 1) * 6.28f + 1.94f * ageOffset + age * (pass == 0 ? -.83f : 1.43f);
                    float radius = .12f + .225f * Arc(ageOffset) + .063f * Mathf.Cos(5 * angleRad);
                    var ember = center + new Vector3(Mathf.Sin(angleRad) * radius, ageOffset * (1.16f + .95f * Seed(d + 433)), Mathf.Cos(angleRad) * radius);
                    var shade = pass == 0 ? new Color(1, .51f, .115f) : new Color(.36f, .82f, 1f); shade.a = strength * .74f * Arc(ageOffset);
                    Add(ember, shade, .009f, .023f); shade.a *= .19f; Add(ember, shade, .044f, .046f);
                }
            }
            System.Array.Clear(colors, j, colors.Length - j);
            dust.vertices = vertices; dust.colors = colors;
        }
        void Animate(float t)
        {
            foreach (var entry in lamps) if (entry.lamp && entry.lamp.isActiveAndEnabled && entry.flicker)
                {
                    float seed = entry.lamp.transform.position.x;
                    entry.lamp.intensity = entry.basePower * (.86f + .22f * Mathf.PerlinNoise(seed, t * 5.8f) + .071f * Mathf.Sin(t * 9.6f + seed) + .044f * Mathf.Sin(t * 16.7f));
                }
        }

        static float Wave(float f) => Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Clamp01(f)), 2);
        void Compose(float u, float t)
        {
            float arrive = area == 1 ? 0 : 1 - Smooth(-.28f, area == 0 ? 2.54f : 2.24f, u);
            float walk = area == 0 ? 0 : 1, move = area == 1 ? Smooth(.03f, 2.56f, u) : 0;
            float pull = area == 2 ? Smooth(.57f, 2.29f, departure) : Smooth(.13f, 1.92f, departure);
            float arc = Arc(move);
            var a = origins[0] + new Vector3(-.02f, 1.34f, -4.52f);
            var c = origins[2] + new Vector3(.58f, .7f, -.92f);
            var b = origins[1] + new Vector3(-2.58f, 1.52f, -1.44f);
            float K(float s, float h, float m) => Mathf.Lerp(Mathf.Lerp(s, h, walk), m, move);
            float shift = arrive + pull;
            var onto = Vector3.Lerp(Vector3.Lerp(a, c, walk), b, move) + new Vector3(K(-.84f * shift, -.16f * arrive, 0), .1f * arc + .14f * pull, .16f * arc);
            float pitch = K(8.8f, 14.2f, 7.8f) + arc * 2.85f + K(7.8f, 10f, 0) * arrive + pull * 5f;
            float pan = K(-39, -66, 17) + K(24, 18, 0) * arrive + arc * 12f + K(16, 17, 14) * pull + Mathf.Cos(t * .91f) * .38f;
            float distance = K(7.11f, 4.35f, 6.1f) + K(2.22f, 2.63f, 0) * arrive + arc * 1.58f + pull * 2.65f + .037f * Mathf.Sin(.85f * t);
            float lens = K(38, 38, 42) + arc * 5.45f + arrive * 2.3f;
            float x = K(.354f, .299f, .346f) + K(.155f, .19f, 0) * arrive + .10f * arc + .136f * pull;
            float y = K(.458f, .452f, .479f) + .069f * arc;
            Aim(onto, pitch, pan, distance, lens, x, y);
            depthOfField.gaussianStart.Override(distance + K(1.25f, .85f, 1.26f) - .78f * arc);
            depthOfField.gaussianEnd.Override(distance + K(9.51f, 7.32f, 8.83f) - arc * 3.18f);
            routeAge = area == 1 ? u : -1;
            fireRest = area == 2 ? Wave((u - .28f) / 1.54f) + Wave(departure / 1.74f) : area == 1 ? Wave(u / .89f) : 0;
            benchPulse = area == 0 ? Wave((u - .11f) / 1.82f) + Wave((departure - .18f) / 1.37f) : 0;
            forgeBeat = area == 1 ? Wave((u - 1.97f) / 1.24f) + Wave(departure / 1.43f) + Wave((pulseTime - .36f) / 1.59f) + .29f * Wave((pulseTime - 1.52f) / 1.47f) : 0;
            float charge = forgeBeat;
            float glint = area != 1 ? 0 : Wave((u - 1.91f) / 1.31f) + Wave((departure - .12f) / .88f);
            RenderSettings.fogDensity = area == 0 ? .028f : .037f - .011f * move;
            gradeColor.postExposure.Override(.33f + .072f * arc + .048f * arrive + .067f * forgeBeat);
            vignette.intensity.Override(.282f + .07f * arc + .038f * charge);
            bloom.intensity.Override(.39f + .23f * charge + .082f * benchPulse + .096f * fireRest);
            Animate(t);
            lamps[0].lamp.intensity *= 1 + .42f * benchPulse;
            lamps[1].lamp.intensity = 6.9f * (1 + .27f * benchPulse);
            lamps[3].lamp.intensity *= 1 + .81f * charge;
            lamps[4].lamp.intensity = 4.46f + .75f * Mathf.Sin(t * 2.2f) + charge * 3.64f;
            lamps[6].lamp.intensity *= 1 + .32f * fireRest;
            lamps[7].lamp.intensity *= 1 + .56f * fireRest;
            lamps[10].lamp.intensity = 1.7f + 2.41f * glint;
            if (area != 0) { for (int k = 0; k <= 10; ++k) if (k < 3 || k >= 9) lamps[k].lamp.intensity *= .072f; }
            Motes(t, charge);
        }

        void OnDestroy()
        {
            if (!grade) return;
            foreach (var effect in grade.components) Destroy(effect);
            Destroy(grade);
            Destroy(dust);
        }
    }
}
