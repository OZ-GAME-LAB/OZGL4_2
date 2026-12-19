using UnityEngine;
using System;
using System.Collections.Generic;
using System.Linq;
using U = UnityEngine.Object;
using Art = OZGL4.Monsters.DragonTechnique;

namespace OZGL4.Monsters
{
    internal sealed class DragonParticles
    {
        // Reuse the trimmed systems. Sample from a fixed seed at the animation clock,
        // including when a frame is skipped or playback is interrupted.
        sealed class Layer
        {
            public readonly GameObject go;
            readonly ParticleSystem[] ps;
            readonly bool fire;
            public Layer(Transform parent, GameObject src, int seed, bool fire)
            {
                this.fire = fire;
                go = U.Instantiate(src, parent);
                ps = go.GetComponentsInChildren<ParticleSystem>();
                foreach (var p in ps)
                {
                    p.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                    uint order = p.randomSeed - 1;
                    p.randomSeed = seed == 0 ? 159 + order * 67 : (uint)seed + order * 53;
                }
                go.SetActive(false);
            }
            ParticleSystem.Particle[] buf = new ParticleSystem.Particle[256];
            public void Accent(Vector3 at, float radius, float time, float opacity, Color tint, float floor)
            {
                if (opacity < .001f || radius < .002f || time < 0)
                    return;
                go.SetActive(true);
                go.transform.SetPositionAndRotation(at, Quaternion.identity);
                go.transform.localScale = Vector3.one * radius;
                foreach (var p in ps)
                {
                    p.Simulate(time + .016f, false, true, true);
                    if (p.particleCount > buf.Length)
                        Array.Resize(ref buf, p.particleCount);
                    int n = p.GetParticles(buf);
                    for (int j = 0; j < n; j++)
                    {
                        Color c = buf[j].startColor;
                        var v = Mathf.Max(c.maxColorComponent, .32f);
                        var w = p.main.simulationSpace == ParticleSystemSimulationSpace.World;
                        var cur = w ? buf[j].position : p.transform.TransformPoint(buf[j].position);
                        var delta = cur - at;
                        var bounded = Vector3.ClampMagnitude(delta, Mathf.Max(radius * 1.9f, .48f));
                        var position = at + bounded;
                        position.y = Mathf.Max(floor + .33f, position.y);
                        buf[j].position = w ? position : p.transform.InverseTransformPoint(position);
                        buf[j].startSize = Mathf.Min(buf[j].startSize, .34f / Mathf.Max(.075f, radius));

                        var col = Color.Lerp(c, tint * v, .6f);
                        col.a = c.a * opacity;
                        buf[j].startColor = col;
                    }
                    p.SetParticles(buf, n);
                }
            }
            public void Draw(Vector3 start, Vector3 dir, float size, float at, float fade, float limit = 0, float reach = 1, float width = 1, float decay = 0, float twist = 0, Vector3 tangent = default, float styleWidth = 1)
            {
                if (at <= 0 || fade <= .0005f || size < .0005f)
                    return;
                go.SetActive(true);
                var rot = Quaternion.LookRotation(dir) * Quaternion.Euler(0, 0, twist);
                go.transform.SetPositionAndRotation(start, rot);
                go.transform.localScale = Vector3.one * size;
                foreach (var p in ps)
                {
                    p.Simulate(at, false, true, true);
                    if (p.particleCount > buf.Length)
                        buf = new ParticleSystem.Particle[p.particleCount];
                    int n = p.GetParticles(buf);
                    var world = p.main.simulationSpace == ParticleSystemSimulationSpace.World;
                    bool stretch = limit > 0 && (p.name.StartsWith("Fire_Flames") || p.name.StartsWith("Flecks_"));
                    bool trail = limit > 0 && p.name.StartsWith("Trail_Flame_blue");
                    for (int i = 0; i < n; i++)
                    {
                        var c = (Color)buf[i].startColor;
                        float a = fade;
                        if (styleWidth != 1)
                        {
                            var pos = world ? buf[i].position : p.transform.TransformPoint(buf[i].position);
                            var rayPoint = Vector3.Dot(pos - start, dir);
                            var offset = pos - start - dir * rayPoint;
                            var deltaPos = offset * (styleWidth - 1);
                            pos += deltaPos;
                            buf[i].position = world ? pos : p.transform.InverseTransformPoint(pos);
                            buf[i].startSize *= Mathf.Lerp(1f, styleWidth, .57f);
                        }
                        if (limit > 0)
                        {
                            var point = world ? buf[i].position : p.transform.TransformPoint(buf[i].position);
                            var delta = point - start;
                            float z = Vector3.Dot(delta, dir) / limit;
                            if (z > 0)
                                a *= 1 - S(.85f, 1.095f, z);
                            a *= 1 - S(.005f, .92f, decay - Mathf.Clamp01(z) * .68f);
                            if (z < -.03f)
                                a *= S(-.13f, -.03f, z);
                            if (stretch)
                            {
                                var axial = dir * (limit * z);
                                float run = Mathf.Clamp01(z * reach);
                                float throat = S(.01f, .32f, run);
                                if (fire)
                                {
                                    float ramp = S(.065f, .44f, run);
                                    c.r *= Mathf.Lerp(.55f, 1, ramp);
                                    c.g *= Mathf.Lerp(.43f, 1, ramp);
                                    c.b *= Mathf.Lerp(.045f, .84f, ramp);
                                    a *= Mathf.Lerp(.58f, 1, ramp);
                                }
                                point = start + axial * reach + (delta - axial) * reach * (.54f + .54f * throat);
                                point += (tangent - dir) * limit * run * (1 - run) * (1 - run);
                                point += Vector3.up * (limit * .012f * Mathf.Sin(run * Mathf.PI) * Mathf.Sin(at * 9f - run * 7f));
                                buf[i].position = world ? point : p.transform.InverseTransformPoint(point);
                                buf[i].startSize *= Mathf.Lerp(.27f, 1, reach) * width * (.43f + .61f * throat);
                            }
                            else
                            {
                                if (trail)
                                {
                                    c.b *= .22f;
                                    c.g *= .78f;
                                    a *= .067f;
                                }
                                a *= S(.55f, .985f, reach) * .38f;
                            }
                        }
                        c.a *= a;
                        buf[i].startColor = c;
                    }
                    p.SetParticles(buf, n);
                }
            }
        }
        readonly Dictionary<(GameObject, int), Layer> pool = new();
        readonly Transform parent;
        readonly DragonVfx library;
        readonly Light hot, land;

        public DragonParticles(Transform root, DragonVfx fx)
        {
            parent = root;
            library = fx;
            hot = Lamp("Muzzle");
            land = Lamp("Impact");
        }
        Light Lamp(string name)
        {
            var l = new GameObject(name).AddComponent<Light>();
            l.transform.SetParent(parent, false);
            l.type = LightType.Point;
            l.shadows = LightShadows.None;
            l.enabled = false;
            return l;
        }
        Layer Get(GameObject source, int seed = 13)
        {
            if (!pool.TryGetValue((source, seed), out var layer))
            {
                layer = new Layer(parent, source, seed, source == library.sprays[1]);
                pool.Add((source, seed), layer);
            }
            return layer;
        }
        public void Clear()
        {
            foreach (var layer in pool.Values)
            if (layer.go.activeSelf)
                layer.go.SetActive(false);
            hot.enabled = land.enabled = false;
        }
        public void Present(DragonCast cast, float i, Vector3 caster, Vector3 chest, Vector3 goal, Vector3 ally, Vector3 nose, float floor, Vector3 left, Vector3 right, Vector3 x)
        {
            var ev = cast.eventFrame;
            var hit = cast.hitFrame;
            float size = cast.size;
            var up = Vector3.up;
            void Fire(int part, Vector3 pos, float start, float duration, float scale, float alpha)
            {
                float t = i - start;
                if (t < 0 || t >= duration)
                    return;
                float w = S(0, 4, t + 1) * S(0, 8, duration - t);
                var layer = Get(part == 0 ? cast.first : cast.second, 0);
                float clock = t / 30f * .91f + .065f;
                var radius = scale * (part == 0 ? cast.firstScale : cast.secondScale);
                pos.y = Mathf.Max(pos.y, floor + .62f);
                layer.Accent(pos, radius, clock, w * alpha, cast.tint, floor);
            }
            if (hit >= 0)
            {
                Fire(0, goal + up * .28f, hit, 16, .74f * size, .88f);
                Fire(1, goal - x * .12f, hit + 1, 21, .85f * size, .91f);
            }
            else if (cast.kind == Art.Heal)
            {
                Fire(0, ally - x * .59f + up * .61f, ev - 4, 28, .48f, .53f);
                Fire(1, ally + x * .69f + up * .72f, ev + 1, 27, .45f, .47f);
            }
            else if (cast.kind is Art.Drain or Art.Siphon or Art.Plunder or Art.Curse)
            {
                Fire(0, goal + up * .49f, ev, 21, .82f, .92f);
                Fire(1, goal + up * .27f + x * .22f, ev + 3, 23, .68f, .89f);
            }
            else
            {
                Fire(0, Vector3.Lerp(chest, left, .81f) + x * .27f * size, ev - 4, 24, .59f * size, .69f);
                Fire(1, Vector3.Lerp(right, caster, .36f) - nose * .32f * size - x * .26f * size, ev - 2, 27, .52f * size, .62f);
            }
        }
        static float S(float lo, float hi, float x) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(lo, hi, x));

        public void Emit(DragonCast cast, Vector3 mouth, Vector3 target, float u, Vector3 tangent, float vent)
        {
            int k = cast.breath;
            bool boss = cast.boss, heavy = cast.kind == Art.Inferno;
            bool wind = k == 0, blue = k == 2;
            float f = cast.contact - cast.release;
            const float thickness = 1.05f;
            float phase = f;
            float post = (u - 1) * phase / 60, launch = u * phase / 60;
            float hold = heavy ? .25f : boss ? .19f : .135f;
            if (launch < -.28f || post > 1.0f)
                return;
            float hitAge = post >= 0 ? post + .035f : 0;
            var dir = (target - mouth).normalized;
            float len = Vector3.Distance(target, mouth);
            Color tint = wind ? new Color(.48f, .85f, 1) : blue ? new Color(.10f, .41f, 1f) : new Color(1, .245f, .035f);
            float power = S(-.26f, .04f, launch) * S(hold + .14f, hold - .02f, post);
            hot.transform.position = mouth + tangent * vent * 1.85f;
            hot.range = boss ? 1.73f : 1.09f;
            hot.color = tint;
            hot.intensity = (boss ? 2.4f : 1.16f) * power * (wind ? .52f : 1) * (.93f + .07f * Mathf.Sin(f * launch * 1.9f));
            hot.enabled = power > 0;
            float reach = Mathf.Clamp01(u);
            if (launch > -.24f && launch < .16f)
            {
                var charge = S(-.24f, 0, launch) * S(.16f, .03f, launch);
                var lip = blue || wind ? Get(library.bursts[2], 128) : Get(library.bursts[1], 457);
                float sz = (boss ? .148f : .082f) * (.6f + .4f * charge);
                lip.Draw(mouth + dir * .042f - Quaternion.LookRotation(dir) * Vector3.up * (.59f * sz), dir, sz, .12f - .052f * charge, (wind ? .46f : .81f) * charge);
            }
            float phaseLife = S(-.016f, .07f, launch) * (1 - S(hold, hold + .215f, post));
            if (launch > 0 && phaseLife > 0)
            {
                if (wind)
                {
                    float size = len / 10.75f * Mathf.Max(.05f, reach);
                    Get(library.sprays[k]).Draw(mouth + tangent * vent, dir, size, 2.52f + .21f * reach + Mathf.Max(0, post) * .76f, phaseLife, styleWidth: thickness);
                    Get(library.sprays[0], 341).Draw(mouth + tangent * vent, dir, size * .99f, 2.53f + .12f * reach + Mathf.Max(0, post) * .90f, phaseLife * .66f, twist: 197 + launch * 155, styleWidth: thickness);
                }
                else
                {
                    float size = len / 30.3f;
                    float clock = .34f + launch * 1.16f;
                    Get(library.sprays[k]).Draw(mouth + tangent * vent * .2f, dir, size, clock, phaseLife, len, reach, (blue ? .92f : 1.23f) * (boss ? 1.12f : 1.26f) * thickness, S(hold - .035f, hold + .205f, post) * 1.45f, tangent: tangent, styleWidth: thickness);
                    if (blue)
                        Get(library.sprays[0], 341).Draw(mouth, dir, len / 10.6f * reach, 2.54f + .145f * reach + Mathf.Max(0, post) * .71f, phaseLife * .59f, twist: 106 - launch * 90, styleWidth: thickness);
                }
            }
            if (hitAge <= 0)
                return;
            var point = target - dir * .086f + Vector3.up * .015f;
            float spark = 1 - S(.3f, .65f, hitAge);
            float radius = (boss ? 1.2f : 1) * (heavy ? 1.2f : 1);
            var scale = radius * (wind ? .35f : .58f);
            Get(library.bursts[k]).Draw(point - Vector3.up * (wind ? 0 : .45f * scale), Vector3.forward, scale, hitAge * .79f, spark);
            land.transform.position = target - dir * .21f + Vector3.up * .15f;
            land.color = tint;
            land.range = radius * 3.15f;
            land.intensity = (wind ? 1.7f : 4.5f) * radius * (.75f + .25f * S(.18f, 0, hitAge)) * S(.62f, .125f, hitAge);
            land.enabled = land.intensity > .004f;
        }
    }

}
