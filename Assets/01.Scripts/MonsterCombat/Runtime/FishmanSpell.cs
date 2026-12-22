using System.Collections.Generic;
using UnityEngine;
using U = UnityEngine.Object;

namespace OZGL4.Monsters
{
    // 게임 판정은 기존 시전 경로에 두고, 선택한 프리팹의 자세와 무기 연출만 교체한다.
    internal sealed class FishmanSpell : BladeParticles
    {
        readonly FishmanRelic relic;
        readonly bool magic;
        readonly Material edge;
        readonly Color deep, light;
        readonly List<Vector3> path = new(10);
        readonly List<MonsterUnit> targets = new();
        readonly List<(FishmanRelic owner, Material[] saved, Material flare)> weapons = new();
        readonly MaterialPropertyBlock emission = new();
        readonly MaterialPropertyBlock previousEmission;
        int lastTick;
        bool launched;
        Vector3 origin;

        internal FishmanSpell(FishmanRelic caster, ChaTierView stage, MonsterUnit source) : base(caster.rite.trails)
        {
            relic = caster;
            magic = caster.rite.source.action == MonsterActionKey.Attack;
            deep = caster.rite.tint;
            light = Color.Lerp(deep, new Color(.8f, .81f, .74f), .41f);
            edge = Equip(caster);
            if (magic) return;
            if (relic.crest && relic.crest.HasPropertyBlock())
            {
                previousEmission = new MaterialPropertyBlock();
                relic.crest.GetPropertyBlock(previousEmission);
                relic.crest.GetPropertyBlock(emission);
            }

            var demo = stage ? stage.GetComponent<BattleDemo>() : null;
            if (!demo || demo.Battle == null) return;
            foreach (var enemy in demo.Battle.Enemies)
            {
                var other = demo.Stage.GetUnit(enemy.Slot);
                if (!other || other == source || other.IsDead ||
                    demo.EncounterPreview?.ItemTarget?.HasAllyPower(enemy.Slot) != true) continue;
                targets.Add(other);
                if (other.TryGetComponent<FishmanRelic>(out var gear) && gear.weapon && gear.mount)
                    Equip(gear);
            }
        }

        internal void Pose(float frame) => relic.rite.Apply(relic.joints, frame);

        internal Vector3 Source => relic.mount.TransformPoint(relic.head) +
            (magic ? Vector3.zero : relic.mount.TransformDirection(relic.normal).normalized * .15f);

        Material Equip(FishmanRelic gear)
        {
            var original = gear.weapon.sharedMaterials;
            var flare = new Material(relic.rite.glow);
            var layers = new List<Material>(original) { flare };
            gear.weapon.sharedMaterials = layers.ToArray();
            weapons.Add((gear, original, flare));
            return flare;
        }

        internal void Close()
        {
            foreach (var (owner, saved, flare) in weapons)
            {
                if (owner && owner.weapon) owner.weapon.sharedMaterials = saved;
                U.Destroy(flare);
            }
            if (relic && relic.crest) relic.crest.SetPropertyBlock(previousEmission);
            Dispose();
        }

        void Response(float frame, float hit)
        {
            float gain = Ease(hit - 1, hit + 5, frame) * (1 - Ease(hit + 10, hit + 39, frame));
            if (frame < hit - 1) return;
            foreach (var (owner, _, flare) in weapons)
            {
                if (!owner || owner == relic || !owner.mount) continue;
                bool spear = owner.normal == Vector3.zero;
                var grip = owner.mount.TransformPoint(owner.receivingPoint);
                flare.SetVector("_Grip", grip);
                flare.SetFloat("_Charge", gain * (spear ? .285f : .21f));
                flare.SetFloat("_Phase", Ease(hit - 3, hit + 13, frame) * (spear ? 1.25f : .47f));
                var center = owner.mount.TransformPoint(spear ? owner.head : owner.head + owner.normal.normalized * .1f);
                Mist(center, .362f, deep, .6f * gain);
                Flakes(center, Vector3.up, .26f, frame / 30f, gain * .9f, 7);
            }
        }
        static float Ease(float a, float b, float x) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, x));
        static float Square(float x) => x * x;
        static float Pulse(float x, float c, float d) => Mathf.Exp(-Square((x - c) / d));
        static Vector3 Unit(Vector3 dir)
        {
            var v = Vector3.Cross(dir, Vector3.up);
            return v.sqrMagnitude < .01f ? Vector3.forward : v.normalized;
        }
        void Line(Vector3 a, Vector3 b, float size, Color color, float amp, int tex = 0, int style = 2)
        {
            if ((b - a).sqrMagnitude < .000005f) return;
            Strip(tex, a, b, size, color, amp, style);
        }
        void Thread(int tex, Vector3 a, Vector3 b, float width, Color dye, float energy, float phase)
        {
            if ((b - a).sqrMagnitude < .000005f) return;
            float u = .315f * Mathf.PingPong(phase, .92f);
            Strip(tex, a, b, width, dye, energy, tex == 3 ? 0 : 4, u, u + .69f);
        }
        void Flakes(Vector3 center, Vector3 along, float radius, float t, float p, int n)
        {
            var r = Unit(along); var up = Vector3.Cross(along, r);
            for (int j = 0; j < n; j++)
            {
                float u = Mathf.Repeat(t * (.86f + .41f * R(3 + j)) + R(j + 14), 1);
                float a = R(j + 43) * 6.283f + u * 1.4f;
                var side = (r * Mathf.Cos(a) + up * Mathf.Sin(a)) * (.28f + .72f * R(j + 9));
                var pos = center + radius * (side * u + Vector3.up * (u * u * .67f) + along * (u - .4f) * .31f);
                float dim = Mathf.Sin(u * Mathf.PI) * p;
                Line(pos, pos + .023f * (side + Vector3.up) + along * (.028f * R(j + 5)), .015f + .019f * R(j + 23), light, .79f * dim);
                Mist(pos, .103f, deep, dim * .66f);
            }
        }
        void Wake(Vector3 tip, float frame, float e)
        {
            // 잔상은 렌더 횟수 대신 원본 애니메이션의 프레임 간격을 사용한다.
            int tick = Mathf.FloorToInt(frame);
            if (path.Count == 0) path.Add(tip);
            if (tick > lastTick)
            {
                var previous = path[0];
                int step = tick - lastTick;
                for (int i = Mathf.Max(1, step - 8); i <= step; i++)
                {
                    path.Insert(0, Vector3.Lerp(previous, tip, (float)i / step));
                    if (path.Count > 9) path.RemoveAt(9);
                }
                lastTick = tick;
            }
            for (int j = 1; j < path.Count; j++)
            {
                float w = 1 - j / 10f;
                var a = path[j]; var b = path[j - 1]; float v = Mathf.Clamp01(Vector3.Distance(a, b) * 17);
                Line(a - (b - a) * .48f, b + (b - a) * .48f, .17f * w, deep, .65f * e * v * w);
                Line(a - (b - a) * .46f, b + (b - a) * .46f, .026f * w, light, .36f * e * v * w);
            }
        }
        void Spear(Vector3 tip, Vector3 tail, float f, float p, float u)
        {
            var axis = (tip - tail).normalized;
            var root = Vector3.Lerp(tail, tip, .493f);
            var start = Vector3.Lerp(root, tip, .18f); var end = tip + axis * .044f;
            float t = f / 60;
            var r = Unit(axis); var up = Vector3.Cross(axis, r);
            Line(start, end, .349f, deep, p * .57f);
            Line(Vector3.Lerp(start, end, .42f), end, .126f, light, p * .39f);
            Thread(0, start, end, .325f, light, p * 1.16f, t);
            var point = Vector3.Lerp(root, tip, u);
            Mist(point, .25f, light, p * .37f); Mist(tip, .304f, deep, p * .75f);
            for (int k = 0; k < 9; k++)
            {
                float a = R(k + 1) * 6.283f + t; float h = Mathf.Repeat(t * 1.8f + R(k + 17), 1);
                var at = Vector3.Lerp(start, tip, h) + (r * Mathf.Cos(a) + up * Mathf.Sin(a)) * .073f;
                Thread(3, at - axis * .086f, at + axis * .079f + Vector3.up * (.136f + h * .17f), .142f, deep, 1.28f * p * Mathf.Sin(h * 3.1416f), t);
            }
            Wake(tip, f, p);
            Flakes(tip, axis, .22f, t * 1.37f, p, 10);
        }
        void Shield(Vector3 hub, Vector3 axis, float f, float p, float u)
        {
            float t = f / 60;
            var x = Unit(axis); var y = Vector3.Cross(axis, x);
            var face = hub + axis * .152f;
            if (relic.crest)
            {
                emission.SetColor("_EmissionColor", deep * (.72f * p));
                relic.crest.SetPropertyBlock(emission);
            }
            Mist(face, .534f, deep, .76f * p); Mist(face, .194f, light, .73f * p);
            int count = 6;
            for (int j = 0; j < count; j++)
            {
                float a = j * 6.2831853f / count + t * .13f; var n = x * Mathf.Cos(a) + y * Mathf.Sin(a);
                Line(face + n * .03f, face + n * (.16f + .131f * u) - axis * .04f, .103f, deep, .65f * p);
                Thread(1, face + n * .04f, face + n * .35f - axis * .055f, .102f, light, .84f * p, t);
            }
            for (int j = 0; j < 14; j++)
            {
                float a = R(j + 4) * 6.283f + t * .6f;
                var n = x * Mathf.Cos(a) + y * Mathf.Sin(a);
                float h = Mathf.Repeat(t * 1.16f + R(j + 17), 1);
                var pos = hub + axis * .14f + n * (.34f - .22f * h);
                Line(pos, pos - n * .067f, .016f, light, p * Mathf.Sin(h * 3.1416f) * .79f);
            }
            for (int j = 0; j < 6; j++)
            {
                var at = face + x * (R(j + 9) - .5f) * .54f;
                Thread(0, at - Vector3.up * .18f, at + Vector3.up * (.19f + R(j + 46) * .32f), .14f, deep, p * 1.12f, t + j * .08f);
            }
            Flakes(face, axis, .37f, t, p, 12);
        }
        internal void Draw(float f, float release, float impact, Vector3 target)
        {
            Clear();
            float t = f / 60f;
            var tip = relic.mount.TransformPoint(relic.head);
            var back = relic.mount.TransformPoint(relic.tail);
            var face = relic.mount.TransformDirection(relic.normal).normalized;
            var source = Source;
            float rise = Ease(magic ? 9 : 25, release - 4, f);
            float energy = rise * (1 - Ease(release + 1, release + (magic ? 24 : 30), f)) * (.79f + .21f * Pulse(f, release, 5));
            float phase = Ease(magic ? 12 : 32, release, f);
            var anchor = magic ? Vector3.Lerp(back, tip, .49f) : tip;
            edge.SetVector("_Grip", anchor); edge.SetFloat("_Charge", (magic ? .41f : .235f) * energy);
            edge.SetFloat("_Phase", Mathf.Lerp(.05f, magic ? 1.24f : .42f, phase));
            if (magic) Spear(tip, back, f, energy, phase); else Shield(tip, face, f, energy, phase);
            if (!launched)
            {
                origin = source;
                launched = f >= release;
            }
            if (magic && f >= release)
            {
                var dir = (target - origin).normalized;
                Vector3 Trail(float h)
                {
                    h = Mathf.Clamp01(h); var at = Vector3.Lerp(origin, target, h);
                    return at + Vector3.up * (Mathf.Sin(h * Mathf.PI) * .19f);
                }
                float t1 = Mathf.InverseLerp(release, impact, f); t1 = t1 * (.62f + .38f * t1);
                if (f <= impact + 4)
                {
                    var top = Trail(t1); var tail = Trail(t1 - .135f);
                    float fade = 1 - Ease(impact - 1, impact + 4, f);
                    Line(tail, top + dir * .109f, .268f, deep, .9f * fade);
                    Line(Vector3.Lerp(tail, top, .21f), top + dir * .107f, .068f, light, .95f * fade);
                    Thread(0, tail, top + dir * .122f, .203f, light, .93f * fade, t);
                    Mist(top, .338f, deep, 1.03f * fade); Mist(top, .153f, light, 1.04f * fade);
                    Flakes(top, dir, .135f, t * 2, .71f * fade, 6);
                }
                if (f >= impact)
                {
                    float dt = f - impact; var core = target - dir * .055f;
                    Mist(core, .69f, deep, 1.16f * (1 - Ease(1, 14, dt)));
                    for (int j = 0; j < 13; j++)
                    {
                        var along = new Vector3(2 * R(5 + j) - 1, R(37 + j) * 1.6f - .57f, R(49 + j) - .4f).normalized;
                        var at = core + along * (.10f + R(j + 1) * .54f) * Ease(-6, 17, dt);
                        Line(at, at + along * .104f, .041f, light, .94f * (1 - Ease(1, 16, dt))); Mist(at, .142f, deep, .57f * (1 - Ease(0, 22, dt)));
                    }
                }
            }
            if (!magic) Response(f, impact);
            if (!magic && f > release - 19 && f < release + 42)
            {
                float h = (f - release + 19) / 19;
                foreach (var unit in targets)
                {
                    if (!unit || unit.IsDead) continue;
                    var a = unit.TryGetComponent<FishmanRelic>(out var receiver) && receiver.chest ? receiver.chest.position : unit.HitPoint(source);
                    Vector3 Arc(float q)
                    {
                        q = Mathf.Clamp01(q);
                        float arch = Vector3.Distance(source, a) > 5f ? 1.96f : .58f;
                        return Vector3.Lerp(source, a, q) + Vector3.up * ((arch + .23f) * Mathf.Sin(Mathf.PI * q));
                    }
                    for (int k = 0; k < 14; k++)
                    {
                        float q = h - .0205f * k;
                        if (q <= 0 || q > 1.04f) continue;
                        Line(Arc(q - .025f), Arc(q + .009f), .115f, deep, .48f * (1 - k / 14f));
                        Line(Arc(q - .025f), Arc(q + .009f), .031f, light, .46f * (1 - k / 14f));
                    }
                    if (h < 1) Mist(Arc(h), .183f, light, .64f);
                    float gain = Ease(impact - 1, impact + 3, f) * (1 - Ease(impact + 8, impact + 37, f));
                    if (gain > .001f)
                    {
                        Mist(a, .72f, deep, .44f * gain);
                        for (int k = 0; k < 12; k++)
                        {
                            float ang = k * .5236f;
                            float u = Mathf.Clamp01((f - impact + 1) / 32);
                            var n = new Vector3(Mathf.Sin(ang), 0, Mathf.Cos(ang));
                            var b = a + n * (.42f + .14f * R(k) + .045f * u) + Vector3.up * (-.66f + .9f * u + .36f * R(k + 17));
                            Thread(2, b, b + Vector3.up * (.4f + .26f * R(k + 32)), .2f, deep, gain * 1.72f, t);
                            Line(b, b + Vector3.up * .13f, .029f, light, .75f * gain);
                        }
                    }
                }
            }
            Flush();
        }
    }
}
