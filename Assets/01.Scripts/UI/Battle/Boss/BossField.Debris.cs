using UnityEngine;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    internal sealed partial class BossField
    {
        void ImpactPlume(Vector3 center, float t, float force, bool lava, float weight = 1)
        {
            if (t < -.015f || t > 1.101f || weight <= .01f)
                return;
            var cool = new Color(.177f, .225f, .174f);
            var dirt = lava ? new Color(.487f, .238f, .103f) : new Color(.543f, .394f, .232f);
            var quartz = lava ? new Color(2.13f, .468f, .087f) : new Color(.871f, .686f, .213f);
            var grit = lava ? new Color(.111f, .081f, .070f) : new Color(.112f, .091f, .067f);
            var up = Vector3.up;
            var front = Vector3.ProjectOnPlane(heroAnchor - origin, up).normalized;
            var across = Vector3.Cross(up, front);
            float age = Max(0, t);
            float r = Ease(.002f, .061f, age);
            var look = -lens.transform.forward;
            // Broken, uneven ground. No expanding HUD rings.
            for (int i = 0; i < 47; i++)
            {
                var seed = 6.87f * i + 1;
                float n = Scatter(seed + 3.77f), q = Scatter(seed + .11f), h = Scatter(seed + 9.61f);
                float a = i * 2.39996f + .37f * n;
                var radial = across * Sin(a) + front * Cos(a);
                float u = Clamp01((age - .108f * n * n) / (.58f + .53f * q));
                if (u <= 0 || u >= 1)
                    continue;
                float fade = Ease(0, .161f, u) * (1 - Ease(.33f, .971f, u));
                float outwards = 1 - Pow(1 - u, 4);
                float dist = .33f + force * (.56f + q * 1.28f + 1.16f * h) * outwards;
                float height = .13f + force * (u * (.217f + .63f * h) + Sin(PI * u) * (.21f + .81f * n * n));
                var p = center + radial * dist + up * height;
                var col = Color.Lerp(grit, dirt, .204f + .79f * q * q);
                float size = (.48f + .39f * n + .19f * q) * (.68f + .83f * u) * force;
                Glint(p, size, a + u * .47f, 4, .063f + u * .8f, col, weight * fade * (.62f + .24f * n));
                if (n > .76f)
                {
                    var tail = p - radial * .32f + up * .405f;
                    Glint(tail, size * .707f, a * .9f - u * .57f, 4, .129f + u * .64f, Color.Lerp(col, cool, .33f), weight * fade * .57f);
                }
            }

            for (int i = 0; i < 102; i++)
            {
                float seed = i * 3.3879f;
                float s = Scatter(seed + .27f), a = i * 2.3999f;
                float high = Scatter(seed + 1.4f), span = Scatter(seed + 3f);
                float g = Clamp01((age - .041f * s) / (.313f + .601f * high));
                if (g <= 0 || g >= 1)
                    continue;
                var radial = across * Sin(a) + front * Cos(a);
                var side = Vector3.Cross(radial, up);
                float arc = 4 * g * (1 - g);
                float dist = force * (.337f + (2.41f * span + 1.2f) * g);
                var p = center + radial * dist + up * (.11f + arc * (.293f + 1.58f * high * high)) + side * (s - .5f) * g * .51f;
                var line = radial * (.132f + .26f * span) + up * ((1.08f - 2 * g) * (.15f + .48f * high));
                float opacity = Ease(0, .118f, g) * (1 - Ease(.69f, 1, g)) * weight;
                float sz = .011f + s * s * .022f;
                var col = (i % 4 == 0 || i % 9 == 0) ? quartz : Color.Lerp(dirt, cool, s);
                Trace(t0 => p - line * (1 - t0), sz, 7, 0, col, opacity * .88f, 5);
                if (i % 4 == 0)
                    Glint(p, .065f + sz, 0, 5, age, quartz, .79f * opacity);
            }

            float spark = 1 - Ease(0, .39f, age);
            if (spark > .01f)
            {
                var hit = center + up * .25f + look * .48f;
                Glint(hit, 1.19f * force, 0, 5, age, quartz, weight * spark * .53f);
                for (int i = 0; i < 8; i++)
                {
                    float n = Scatter(i + .721f);
                    var out0 = Quaternion.AngleAxis(i * 45 + n * 18, up) * front;
                    float r0 = 1.24f * Sqrt(age * 3.09f) * force;
                    var v = center + up * .12f + out0 * r0;
                    Trace(k => v + out0 * (k - .25f) * (1 + n) + up * Sin(k * 3.14f) * n * .24f, .064f + .068f * n, 0, age * 3, dirt, spark * .78f * weight, 8);
                }
            }
        }
    }
}
