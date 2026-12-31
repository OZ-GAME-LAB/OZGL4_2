using System.Collections.Generic;
using UnityEngine;

namespace GameLab.UI
{
    internal sealed partial class CombatShards
    {
        // 모험가만 쓰는 금빛 궤적. 기존 타격 메시의 정점 목록을 빌려 쓴다.
        readonly struct AmberBrush
        {
            readonly Matrix4x4 matrix;
            readonly List<Vector3> verts;
            readonly List<Vector4> tex;
            readonly List<Color32> dyes;
            readonly List<int> faces;
            readonly Vector3 axisX, axisY, eyeDir;
            readonly float pixel;
            readonly Color facet;
            static readonly Color sun = new(1, .512f, .072f);
            static readonly Color honey = new(1, .318f, .026f);
            static readonly Color amber = new(1, .191f, .009f);
            internal AmberBrush(CombatShards mesh, Matrix4x4 matrix, float unit, Color item)
            {
                this.matrix = matrix;
                verts = mesh.points;
                tex = mesh.uv;
                dyes = mesh.colors;
                faces = mesh.indices;
                axisX = mesh.right;
                axisY = mesh.up;
                eyeDir = mesh.eye;
                pixel = unit;
                facet = item;
            }

            internal void Tonal(ImpactPath shape, bool contact)
            {
                bool magic = shape == ImpactPath.Magic;
                bool shot = shape == ImpactPath.Shot;
                float gain = magic ? .39f : shot ? .57f : .71f;
                for (int i = 0; i < dyes.Count; i++)
                {
                    float band = tex[i].z;
                    Color original = dyes[i];
                    var pigment = band > 2.5f ? Color.Lerp(honey, sun, .33f) : band > 1.5f ? Color.Lerp(honey, sun, .15f + .31f * original.g) : Color.Lerp(amber, sun, original.g * original.g);
                    if (contact && magic && i % 64 < 4 && band < 1.5f)
                        pigment = facet;
                    pigment.a = original.a * (band > 1.5f ? 1 : gain);
                    dyes[i] = pigment;
                }
            }

            void AmberShape(Vector3 center, Vector3 ahead, Vector3 normal, float w, float h, Color ink, float alpha, int shape, float light)
            {
                if (alpha < .004f || w <= .08f || h <= .08f)
                    return;
                var dx = ahead * (pixel * w);
                var dy = normal * (pixel * h);
                ink.a = Mathf.Clamp01(alpha);
                int p0 = verts.Count;
                for (int j = 0; j < 4; j++)
                {
                    float sx = (j < 2 ? -1f : 1f), sy = (j % 2 == 0 ? -1f : 1f);
                    verts.Add(matrix.MultiplyPoint3x4(center + sx * dx + sy * dy));
                    tex.Add(new Vector4(j < 2 ? 0 : 1, sy, shape, light));
                    dyes.Add(ink);
                }

                Face(p0);
            }

            void Face(int p0)
            {
                faces.Add(p0);
                faces.Add(p0 + 2);
                faces.Add(p0 + 1);
                faces.Add(p0 + 1);
                faces.Add(p0 + 2);
                faces.Add(p0 + 3);
            }

            void AmberBeam(Vector3 a0, Vector3 b0, float w, Color tone, float strength, float core)
            {
                var dir = (b0 - a0).normalized;
                AmberShape((a0 + b0) * .5f, dir, Vector3.Cross(dir, eyeDir), Vector3.Distance(a0, b0) / pixel * .5f, w, tone, strength, 5, core);
            }

            void AmberGlow(Vector3 c0, float radius, Color tint, float strength, float core = 0)
            {
                AmberShape(c0, axisX, axisY, radius, radius, tint, strength, 4, core);
            }

            Vector3 Direction(float angle) => axisX * Mathf.Cos(angle) + axisY * Mathf.Sin(angle);
            void Facet(Vector3 c0, Vector3 dir, float length, float width, Color ink, float strength, float core = .95f)
            {
                AmberShape(c0, dir, Vector3.Cross(dir, eyeDir), length, width, ink, strength, 6, core);
            }

            void Pair(int i, Vector3 pt, Vector3 normal, float width, float u, Color ink, float opacity, float shine)
            {
                var span = normal * (pixel * width);
                int p0 = verts.Count;
                ink.a = Mathf.Clamp01(opacity);
                verts.Add(matrix.MultiplyPoint3x4(pt - span));
                verts.Add(matrix.MultiplyPoint3x4(pt + span));
                tex.Add(new Vector4(u, -1, 5, shine));
                tex.Add(new Vector4(u, 1, 5, shine));
                dyes.Add(ink);
                dyes.Add(ink);
                if (i > 0)
                    Face(p0 - 2);
            }

            void Crescent(Vector3 c0, float angle, float span, float rad, float slant, float width, Color ink, float strength, float shine)
            {
                const int steps = 16;
                for (int i = 0; i <= steps; i++)
                {
                    float u = i / (float)steps;
                    var dir = Direction(angle + u * span);
                    var pt = c0 + dir * (pixel * (rad + slant * u));
                    Pair(i, pt, dir, width * (.39f + .61f * Mathf.Sin(u * 2.54f)), u, ink, strength, shine);
                }
            }

            // 손의 실제 자세를 따라 수렴한다. 시위는 기존 변형 메시를 사용한다.
            internal void Gather(Vector3 pt, float rise, float outT, bool ranged)
            {
                float power = rise * (1 - outT);
                if (power < .01f)
                    return;
                pt += eyeDir * (pixel * 4.5f);
                if (ranged)
                {
                    AmberGlow(pt, 19, honey, power * .36f, 1.13f);
                    Facet(pt, axisX, 5f, 2.3f, sun, power * .68f);
                    return;
                }

                float openness = 1 - rise;
                float r = 11 + openness * 18 + outT * 20;
                float roll = rise * 1.37f + outT * .34f;
                AmberGlow(pt, 35 + rise * 6, honey, power * .48f, .78f);
                for (int j = 0; j < 3; j++)
                {
                    float a0 = roll + j * 2.094395f;
                    Crescent(pt, a0 - .63f, 2.24f, r * 1.29f, -r * .45f, 2.28f, sun, power * .94f, .64f);
                    var dir = Direction(a0 + 1.46f);
                    Facet(pt + dir * (pixel * r * .98f), dir, 3.1f, 1.84f, sun, power * .9f);
                }

                for (int j = 0; j < 9; j++)
                {
                    float u = Mathf.Clamp01(rise * 1.27f - .076f * (j % 4));
                    var dir = Direction(j * 2.4f + rise * 1.94f);
                    var tail = dir * (pixel * ((1 - u) * (23 + 6 * (j % 3)) + 3));
                    var v = pt + tail;
                    float a1 = Mathf.Sin(u * Mathf.PI) * (1 - outT);
                    AmberBeam(v + tail * .5f, v, 1.7f, j % 5 == 2 ? facet : sun, a1 * .76f, .58f);
                    Facet(v, dir, 2.64f, 1.32f, j % 5 == 2 ? facet : sun, .83f * a1);
                }

                float scale = 3 + rise * 4.5f;
                Facet(pt, axisY, scale, scale * .64f, facet, power, 1.68f);
                AmberBeam(pt - axisX * pixel * 21, pt + axisX * pixel * 12, 1.85f, sun, power * .69f, .98f);
                AmberBeam(pt - axisY * pixel * 26, pt + axisY * pixel * 13, 2.5f, sun, power * .81f, 1.16f);
            }

            internal void Comet(Vector3 start, Vector3 end, float progress, bool ranged)
            {
                var dir = Vector3.ProjectOnPlane(end - start, eyeDir).normalized;
                var side = Vector3.Cross(dir, eyeDir);
                var tangent = dir;
                var path = end - start;
                float units = Vector3.ProjectOnPlane(path, eyeDir).magnitude;
                if (units < .0001f)
                    return;
                float arc = ranged ? 0 : 21;
                float sag = arc * pixel;
                Vector3 PathAt(float t) => start + path * t + side * (4 * sag * t * (1 - t));
                var head = PathAt(progress);
                if (!ranged)
                    tangent = (dir + side * (sag * 4 * (1 - 2 * progress) / units)).normalized;
                var normal = Vector3.Cross(tangent, eyeDir);
                float length = Mathf.Min(progress, (ranged ? 106 : 140) * pixel / units);
                float range = length * units / pixel;
                float power = Mathf.Clamp01(range / 28);
                var step = normal * pixel;
                var forward = tangent * pixel;
                for (int strip = 0; strip < (ranged ? 3 : 5); strip++)
                {
                    bool gold = strip < 2;
                    int detail = gold ? 9 : 19;
                    for (int j = 0; j <= detail; j++)
                    {
                        float u = j / (float)detail;
                        float age = 1 - u;
                        float v = progress - length * age;
                        var center = PathAt(v);
                        if (!ranged && strip < 2)
                            center -= tangent * (pixel * 11.4f * u * power);
                        var cross = Vector3.Cross((dir + side * (sag * 4 * (1 - 2 * v) / units)).normalized, eyeDir);
                        float wave = 5.76f * age + progress * 4.35f + (strip - 2) * 2.094395f;
                        float phase = Mathf.Sin(wave);
                        float lift = gold ? 0 : (ranged ? 3.8f * age : phase * (6.7f + age * 7.5f)) * (1 - u * u * u * u);
                        center += cross * (pixel * lift * power);
                        float wide = strip == 0 ? (ranged ? 7.4f : 18.8f) : strip == 1 ? (ranged ? 3.87f : 7.1f) : ranged ? 1.48f : 2.3f;
                        float strength = strip == 0 ? (ranged ? .32f : .47f) : strip == 1 ? .93f : strip == 2 ? .8f : .57f;
                        var pigment = strip == 0 ? amber : strip == 1 ? honey : strip == 4 ? facet : sun;
                        float shine = strip == 0 ? 0 : strip == 1 ? (ranged ? .89f : 1.14f) : strip == 4 ? .05f : .62f;
                        Pair(j, center, cross, wide * (.31f + .69f * u), u, pigment, strength * (.45f + .55f * power), shine);
                    }
                }

                float fade = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.55f, .04f, progress));
                if (fade > .002f)
                {
                    AmberGlow(start, 31, honey, (ranged ? .18f : .33f) * fade, .71f);
                    if (!ranged)
                        for (int i = 0; i < 3; i++)
                            Crescent(start, i * 2.094395f + 1.5f + progress, 1.86f, 18 + 32 * progress, 2.9f, 2.15f, honey, .66f * fade, .73f);
                }

                if (ranged)
                {
                    AmberGlow(head - 6 * forward, 15, honey, .46f, .62f);
                    Facet(head - 6 * forward, tangent, 8.7f, 3.35f, sun, .92f, 1.06f);
                    AmberBeam(head - 39 * forward, head + forward * 2, 2.33f, sun, .88f, .84f);
                    for (int j = -1; j <= 1; j += 2)
                        AmberBeam(head - 16 * forward + step * j * 5, head, 1.66f, honey, .94f, .71f);
                }
                else
                {
                    AmberGlow(head - forward * 7, 34, amber, .46f, .12f);
                    AmberGlow(head - forward * 9, 22, honey, .38f, .36f);
                    Facet(head - forward * 9, tangent, 17.25f, 9.37f, honey, .96f, .61f);
                    Facet(head - forward * 7, tangent, 8.25f, 4.12f, facet, .79f, .31f);
                    for (int j = -1; j <= 1; j += 2)
                    {
                        AmberBeam(head - 39 * forward + j * step * 12, head + 2 * forward - j * step * 2, 2.27f, sun, .94f, .68f);
                        Facet(head - forward * 20 + j * step * 11, (tangent - normal * (j * .23f)).normalized, 7.2f, 2.85f, sun, .94f);
                    }

                    AmberBeam(head - 38 * forward, head + 5 * forward, 2.43f, sun, .53f, .48f);
                    AmberBeam(head - 8 * forward - 27 * step, head - 8 * forward + 16 * step, 1.69f, sun, .65f, .83f);
                }

                for (int i = 0; i < (ranged ? 8 : 17); i++)
                {
                    float u = Mathf.Repeat(i * .618034f + progress * 1.75f, 1);
                    var q = PathAt(progress - length * u) + step * (Mathf.Sin(i * 23.54f) * u * (ranged ? 12 : 29) * power);
                    if (i % 3 == 0 && !ranged)
                        Facet(q, tangent, 3.83f, 1.76f, i % 2 == 0 ? facet : honey, power * .97f * (1 - u));
                    else
                        AmberBeam(q - forward * (ranged ? 8 : 6), q, 1.84f, sun, power * .91f * (1 - u), 1);
                }
            }

            internal void Strike(Vector3 point, Vector3 dir, float seconds, int mode)
            {
                bool magic = mode == 2;
                bool shot = mode == 1;
                float progress = Mathf.Clamp01(seconds / (magic ? .265f : shot ? .149f : .122f));
                if (progress >= 1)
                    return;
                float kick = 1 - Mathf.Pow(1 - Mathf.Min(progress * 1.55f, 1), 3);
                float leave = 1 - Mathf.SmoothStep(0, 1, progress);
                float flash = Mathf.Pow(1 - progress, 4);
                var side = Vector3.Cross(dir, eyeDir);
                point += eyeDir * pixel * 2.15f;
                float width = magic ? 54 : shot ? 33 : 36;
                AmberGlow(point, width * (.95f + .21f * kick), amber, .54f * leave, 1.1f * flash);
                AmberGlow(point, width * .47f, honey, .51f * leave, 1.19f * flash);
                if (!magic)
                {
                    AmberBeam(point - dir * (pixel * (shot ? 65 : 32)), point + dir * (pixel * (shot ? 39 : 24)), shot ? 7 : 5, honey, .88f * flash, .86f);
                    for (int j = 0; j < 3; j++)
                    {
                        var ray = Direction(j * 2.094f + .91f);
                        Facet(point + pixel * ray * (kick * (11 + 8 * j)), ray, 6 - 3 * progress, 2.23f, honey, leave * .89f);
                    }

                    return;
                }

                // 명중한 곳에서만 세 갈래가 열리고, 빠르게 사라지는 작은 조각이 남는다.
                float ro = 8 + kick * 32 + progress * 14;
                for (int j = 0; j < 3; j++)
                {
                    float a0 = j * 2.094395f + .3f + progress * 1.35f;
                    Crescent(point, a0, 1.98f, ro * .63f, ro * .39f, 6.9f, amber, leave * .59f, .39f);
                    Crescent(point, a0, 2.03f, ro * .69f, ro * .34f, 2.72f, sun, leave, .84f);
                    Crescent(point, a0 + .23f, 1.37f, ro * .84f, ro * .31f, 1.71f, facet, leave * .63f, .24f);
                }

                for (int j = 0; j < 8; j++)
                {
                    float angle = j * .785398f + .19f + progress * (j % 2 == 0 ? .24f : -.16f);
                    var ray = Direction(angle);
                    float endR = 26 + ((j * 37) % 29);
                    float far = 11 + endR * kick + progress * 18;
                    var p = point + ray * pixel * far;
                    float scale = (j % 2 == 0 ? 1 : .66f) * (.47f + .53f * leave);
                    Facet(p, ray, scale * 9.47f, scale * 4.12f, j % 3 == 0 ? facet : sun, leave, .86f);
                    AmberBeam(point + ray * pixel * (far * .35f), p + ray * pixel * 7, 3.63f * scale, honey, leave * leave * .8f, .79f);
                }

                AmberBeam(point - dir * (pixel * 63), point + dir * (pixel * 53), 6, honey, flash, .73f);
                AmberBeam(point - side * (pixel * 53), point + side * (pixel * 36), 4.5f, sun, flash, .64f);
            }
        }

        static Color Facet(Color type) => type.b > type.g ? new Color(.555f, .207f, 1) : type.r > type.g ? new Color(.987f, .128f, .019f) : new Color(.043f, .65f, .672f);
        void GoldFlight(Matrix4x4 local, float phase, bool bow)
        {
            float release = bow ? AdventurerMotion.BowRelease : AdventurerMotion.SpellRelease;
            float reach = bow ? AdventurerMotion.BowHit : AdventurerMotion.SpellHit;
            float t = Mathf.InverseLerp(release, reach, phase);
            if (form && form.enabled && phase <= release + .04f)
            {
                float amount = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(bow ? .056f : .206f, release, phase));
                float fade = Mathf.InverseLerp(release, release + (bow ? .016f : .017f), phase);
                var point = bow ? form.ArrowRest : hand.position;
                float unit = PixelAt(point);
                if (bow && amount > 0)
                {
                    pixelSize = unit;
                    var nock = form.HasString ? form.Nock : Vector3.Lerp(form.Nock, (form.Top + form.Bottom) * .5f, Mathf.InverseLerp(release, release + .024f, phase));
                    var stringTint = new Color(1, .51f, .085f);
                    float strength = .48f * amount * (1 - Mathf.InverseLerp(release, release + .04f, phase));
                    float edge = form.HasString ? .5f : 1.25f;
                    Line(local, form.Top, nock, edge, stringTint, strength);
                    Line(local, form.Bottom, nock, edge, stringTint, strength);
                    if (phase <= release)
                        Line(local, nock, point + (attack.AttackTarget - point).normalized * .23f, 1.72f, stringTint, .67f * amount);
                }

                new AmberBrush(this, local, unit, crystal).Gather(point, amount, fade, bow);
            }

            if (t <= 0)
                return;
            if (!launched)
            {
                departure = bow && form && form.enabled ? form.ArrowRest : hand.position;
                flightAxis = (attack.AttackTarget - departure).normalized;
                launched = hasFlightAxis = true;
            }

            var at = Vector3.Lerp(departure, attack.AttackTarget, t);
            pixelSize = PixelAt(at);
            new AmberBrush(this, local, pixelSize, crystal).Comet(departure, attack.AttackTarget, t, bow);
        }

        void GoldContact(Matrix4x4 local, float age)
        {
            var brush = new AmberBrush(this, local, pixelSize, crystal);
            brush.Tonal(weapon, true);
            if (age < .265f)
                brush.Strike(origin, stroke, age, weapon == ImpactPath.Magic ? 2 : weapon == ImpactPath.Shot ? 1 : 0);
        }
    }
}
