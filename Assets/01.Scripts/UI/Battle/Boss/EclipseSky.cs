using System.Collections.Generic;
using OZGL4.Monsters;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    // The storm, forks, plasma and scorch share one dynamic draw. Only the shadow covers the viewport.
    internal sealed partial class EclipseSky : System.IDisposable
    {
        internal bool Ready => material;
        readonly Camera camera;
        readonly Material material;
        readonly Mesh mesh;
        readonly List<Vector3> points = new(24576);
        readonly List<Vector4> data = new(24576);
        readonly List<Color> tint = new(24576);
        readonly List<int> indices = new(98304);
        Vector3 right, up, eye;
        float strongest;
        Vector3 leader, foot;
        static readonly Color Cold = new(.214f,.58f,1.53f);
        static readonly Color Hot = new(2.9f,.74f,.16f);

        internal EclipseSky(Camera camera, DragonVfx art)
        {
            this.camera = camera;
            var shader = Resources.Load<Shader>("GameLab/Boss/EclipseSky");
            if (!shader || !shader.isSupported || !art) return;
            material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            material.SetTexture("_Vapour", art.cloud);
            material.SetTexture("_Plasma", art.fiber);
            material.SetTexture("_Noise", art.warp);
            mesh = new Mesh { name = "Eclipse", hideFlags = HideFlags.HideAndDontSave };
            mesh.MarkDynamic();
        }

        public void Dispose()
        {
            if (material) Object.Destroy(material);
            if (mesh) Object.Destroy(mesh);
        }

        static float Rand(float n) => Repeat(Sin(n * 67.71f + 3.71f) * 8731.87f, 1);
        static float S(float from, float to, float x) => SmoothStep(0, 1, InverseLerp(from, to, x));

        void Quad(Vector3 c, Vector3 x, Vector3 y, int type, float seed, Color color, float alpha)
        {
            if (alpha <= .001f) return;
            color.a = alpha;
            int i = points.Count;
            points.Add(c - x - y); points.Add(c + x - y); points.Add(c + x + y); points.Add(c - x + y);
            data.Add(new Vector4(0,0,type,seed)); data.Add(new Vector4(1,0,type,seed));
            data.Add(new Vector4(1,1,type,seed)); data.Add(new Vector4(0,1,type,seed));
            for (int j = 0; j < 4; ++j) tint.Add(color);
            indices.Add(i); indices.Add(i+1); indices.Add(i+2);
            indices.Add(i+2); indices.Add(i+3); indices.Add(i);
        }

        void Stroke(Vector3 a, Vector3 b, float width, Color color, float strength, int type = 2)
        {
            var half = (b - a) * .5f;
            var side = Vector3.Cross(eye, half).normalized;
            Quad(a + half, half * 1.047f, side * width, type, 0, color, strength);
        }

        static float Flash(float t)
        {
            if (t < 0 || t > .44f) return 0;
            return Exp(-12 * t) + (t >= .103f ? .51f * Exp(-23 * (t - .103f)) : 0);
        }

        internal static float Silence(float t) =>
            S(2.18f, 2.368f, t) * (1 - S(2.452f, BossBeat.RayLaunch + .064f, t));

        internal static float Thunder(float t, float end) =>
            Flash(t - 1.22f) + .86f * Flash(t - 1.91f) + Flash(t - 2.08f) + .28f * Flash(t - BossBeat.RayLaunch) + .98f * Flash(t - end)
            + (end > 3.65f ? .39f * Flash(t - 3.19f) : 0) + (end > 4.29f ? .35f * Flash(t - 3.91f) : 0);

        // 같은 방향으로 갈라진 가지도 독립적으로 굽는다. 잔가지는 끝으로 갈수록 가늘고 어두워진다.
        void Fork(Vector3 a, Vector3 b, float seed, float power, float width, int depth, bool branch)
        {
            if (depth == 0)
            {
                // 양 끝의 광륜을 이웃 조각과 부드럽게 합친다.
                var half = (b - a) * .5f;
                var edge = Vector3.Cross(eye, half);
                float length = edge.magnitude;
                if (length < .0001f) return;
                float radius = width * (.93f + .16f * Rand(seed));
                Quad(a + half, half * (1 + .6f * radius / length), edge * (radius / length),
                    10, length / radius, Cold, power);
                return;
            }
            var span = b - a;
            var transverse = Vector3.Cross(span, eye);
            var side = transverse + Vector3.Cross(transverse, span.normalized) * ((Rand(seed + 8.314f) - .5f) * .79f);
            float rough = depth > 5 ? .31f : depth > 2 ? .51f : .76f;
            var mid = a + span * (.413f + .174f * Rand(seed + .72f)) + side * ((Rand(seed) - .5f) * rough);
            float next = Rand(seed + 5.716f) * 247.17f;
            Fork(a, mid, next, power, width, depth - 1, branch);
            Fork(mid, b, next + 73.56f, power * (branch ? .83f : 1),
                width * (branch ? .88f : .983f), depth - 1, branch);
            if (depth < 3 || Rand(seed + .1135f) < (branch ? .91f : .48f)) return;
            float angle = Rand(seed + .43f) < .5f ? -1 : 1;
            var tip = mid + span * (.16f + .23f * Rand(seed + 1.21f))
                + side * (angle * (.14f + .33f * Rand(seed + .87f)));
            Fork(mid, tip, next + 15.41f, power * .73f, width * .66f, depth - 1, true);
        }

        void Bolt(Vector3 a, Vector3 b, float t, float k)
        {
            float power = Flash(t);
            if (power < .01f) return;
            if (power > strongest)
            {
                strongest = power;
                leader = a;
                foot = b;
            }
            Fork(a, b, k + (t > .103f ? .38f : 0), power * 2.38f, .264f, 8, false);
        }

        void Sparks(Vector3 from, Vector3 axis, float t, float gain, bool blocked)
        {
            if (gain <= .001f) return;
            for (int i = 0; i < 112; i++)
            {
                float k = i * 2.39996f, seed = Rand(k);
                float f = Repeat(t * (1.54f + 1.33f * seed) + Rand(k + 2), 1);
                var dir = (right * Cos(k) + up * Sin(k) + axis * (i%3 == 0 ? 1.78f : .37f)
                    + eye * (.86f - Rand(k+71) * 1.72f)).normalized;
                var v = dir * (.76f + 4.46f * Rand(k + 11));
                var p = from + v * (f * (2 - f)) - Vector3.up * (.77f * f * f);
                var tail = p - v * (.052f + .104f * seed) * (1 - f);
                Stroke(tail, p, .017f + .04f * seed, blocked ? Cold : Color.Lerp(Hot, Color.white, seed),
                    gain * 3.8f * (1 - f), 7);
            }
        }

        // 입 밖의 압력파는 입을 열어 광선을 쏘는 순간부터 생긴다.
        void Discharge(Vector3 mouth, Vector3 axis, float t, float strength)
        {
            Basis(axis, out var side, out var normal);
            float fire = t - BossBeat.RayLaunch;
            for (int i = 0; i < 3; i++)
            {
                float u = Repeat(fire * 1.68f + i / 3f, 1);
                float r = Lerp(1.21f, 3.73f, u);
                float power = Sin(PI * u) * (.67f * strength);
                var center = mouth + axis * (.14f + u * 3.39f);
                Vortex(center, axis, r, i * 2.667f, power, t);
            }
            if (fire > 0 && fire < .78f)
            {
                float u = fire / .78f;
                float size = 1.51f + 4.97f * (1 - (1-u)*(1-u));
                Vortex(mouth + axis * .47f, axis, size, 19, 1.38f * (1 - u), t);
            }
            for (int i = 0; i < 28; i++)
            {
                float k = i * 2.39996f;
                float u = Repeat(fire * (1.28f + .8f * Rand(k)) + Rand(k + 3), 1);
                float a = k + 1.59f * u + t * .69f;
                var swirl = side * Cos(a) + normal * Sin(a);
                float r = .62f + 1.87f * Sin(PI * u);
                var center = mouth + swirl * r + axis * (5.38f * u - .73f);
                float size = (.34f + .81f * Rand(k + 1.86f)) * (1 + u);
                float gain = Sin(PI * u) * strength;
                Quad(center, axis * size, side * size * .87f, 9, k, Cold, gain * .56f);
            }
        }

        void Debris(Vector3 center, Vector3 axis, Color hue, float t, float weight)
        {
            var side = Vector3.Cross(axis, Vector3.up).normalized;
            for (int i = 0; i < 28; i++)
            {
                float k = i * 2.39996f;
                float u = Repeat(t * (.96f + .73f * Rand(k + 1.4f)) + Rand(k + 1), 1);
                var dir = (axis * 1.34f + side * Cos(k) * 1.43f + eye * Sin(k)).normalized;
                var p = center + dir * (u * (4.53f - u)) + Vector3.up * u * (1.13f + Rand(k));
                float s = .61f + Rand(k) * 1.29f;
                float alpha = Sin(PI * u) * weight;
                Quad(p, dir * s, side * (s * .67f), 9, k, hue, .38f * alpha);
            }
        }

        // The edges of the corona are pulled free first. The sun itself reaches the jaw last.
        void Devour(Vector3 sun, float radius, Vector3 lips, Vector3 throat, float t, float gulp)
        {
            float pull = S(-.68f, -.33f, t) * (1 - S(-.075f, .097f, t));
            if (pull > .001f)
            {
                var axis = (lips - sun).normalized;
                var side = Vector3.Cross(axis, eye).normalized;
                var normal = Vector3.Cross(side, axis);
                radius *= 1.17f;
                for (int i=0; i<7; i++)
                {
                    float seed = 2.39996f * i;
                    Vector3 last = sun;
                    for (int j=0; j<=17; j++)
                    {
                        float u=j/17f;
                        float spin=seed+7.8f*t-4.3f*u;
                        var spiral=side*Cos(spin)+normal*Sin(spin);
                        var p=Vector3.Lerp(sun,lips,u)+spiral*((1-u)*radius*(1+.19f*Sin(seed+6*u)));
                        p+=up*(.44f*Sin(PI*u)*radius);
                        float spark=Repeat(u-2.71f*t+Rand(seed),1);
                        float weight=(.11f+.8f*Exp(-49*(spark-.5f)*(spark-.5f)))*pull;
                        if(j>0)Stroke(last,p,.052f+.067f*(1-u),i%3==0?Hot:Cold,weight);
                        last=p;
                    }
                }
            }
            if (gulp > .001f)
            {
                // This glow passes over the scales and onto the sternum as the head lifts.
                var facing = throat + eye * 1.07f;
                float r=.63f + .97f * gulp;
                Quad(facing, right*r, up*r, 12, 0, new Color(1.91f,.26f,.45f), .36f*gulp);
            }
        }

        void Surge(Vector3 from, Vector3 to, float delta, float strength)
        {
            if(delta<=-.32f || delta>=.035f) return;
            float u=S(-.32f, .031f,delta);
            float power=Sin(PI*u)*strength;
            var axis=(to-from).normalized;
            var at=Vector3.Lerp(from,to,u);
            float r=1.21f+2.45f*power;
            Vortex(at, axis, r, 41, power * 2.83f, delta);
            Quad(at, right*(1.28f*r), up*(.84f*r), 12, 0, new Color(.71f,.39f,1.86f), power*.6f);
        }

        void Rupture(Vector3 target, Vector3 floor, float dt, bool blocked)
        {
            if (dt < 0 || dt > 1.18f) return;
            var colour = blocked ? Cold : Hot;
            var front=Vector3.Cross(Vector3.up, right).normalized;
            float power=1-S(.07f,.61f,dt);
            Uplift(floor, dt, colour, power);
            float flare=1-S(.015f, .32f, dt);
            Quad(target+eye*.72f, right*(3.94f+5.12f*(1-Exp(-4.86f*dt))), up*2.42f, 12, 1, colour, flare*1.24f);
            if (dt < .24f)
            {
                float gain=Exp(-dt*12.44f);
                Fork(target+up*13.86f+right*1.26f, target, 86.1f+Floor(dt*12), gain*2.98f, .59f, 7, false);
            }
            for (int i=0; i<54; i++)
            {
                float k=i*2.39996f, t=dt-Rand(k)*.13f;
                if (t<0) continue;
                float h=Rand(k+3.8f);
                var v=right*(Cos(k)*(3.41f+7.52f*h))+front*(Sin(k)*5.84f)+Vector3.up*(5.1f+11.56f*Rand(k+7.7f));
                var pos=target+t*v-Vector3.up*(t*t*12.42f);
                if (pos.y < floor.y+.06f) continue;
                var tail=pos-(v-Vector3.up*(t*24.84f))*Min(.08f,t);
                float life=1-S(.182f,.63f+.39f*h,t);
                Stroke(tail, pos, .009f+.034f*h, colour, life*2.57f, 7);
                if(i%3==0)
                {
                    var c=pos-v*t*.38f;
                    float size=.52f+1.71f*t;
                    Quad(c,right*size,up*size,9,k,colour,.5f*life);
                }
            }
        }

        internal void Draw(BossBeat beat, Vector3 mouth, Vector3 tip, Vector3 target, Vector3 floor,
            Vector3 dragon, float night, float charge, float force, float contact, float flash,
            Vector3 sun, float radius, Vector3 lips, Vector3 throat, float gulp)
        {
            if (!material || night <= .001f) return;
            var tr = camera.transform;
            right = tr.right;
            up = tr.up;
            eye = -tr.forward;
            float t = beat.EclipseTime, end = beat.LastRay;
            float hit = t - BossBeat.FirstRay, finish = t - end;
            points.Clear(); data.Clear(); tint.Clear(); indices.Clear();
            material.SetVector("_Clock", new Vector4(t, hit, finish, flash));
            material.SetVector("_Throat", mouth);
            material.SetVector("_Target", target);
            material.SetFloat("_Blocked", beat.Blocked ? 1 : 0);
            Quad(dragon, right, up, 0, Silence(t), Color.white, night);
            CloudBank(t, night, (dragon + floor) * .5f);
            if(t < .9f) Devour(sun,radius,lips,throat,t,gulp);
            strongest = 0;
            Bolt(dragon + right * 5.3f + up * 11.8f, dragon + right * 1.96f, t - 1.22f, 32);
            Bolt(dragon - right * 6.7f + up * 12.6f, dragon - right * 3.82f, t - 1.91f, 144);
            var skull = beat.EclipseAim ?? lips;
            Bolt(mouth + up * 8.7f + right * 4.5f, skull, t - 2.08f, 81);
            Bolt(mouth + up * 7.6f - right * 4.1f, skull, t - 2.07f, 70);
            if (end > 3.65f) Bolt(dragon - right * 8.74f + up * 12.7f, target + right * .27f, t - 3.19f, 524);
            if (end > 4.29f) Bolt(dragon + right * 6.62f + up * 12.6f, mouth, t - 3.91f, 122);
            Bolt(target - right * 2.6f + up * 14, target, finish, 95);
            material.SetVector("_Strike", new Vector4(leader.x, leader.y, leader.z, strongest));
            material.SetVector("_Ground", foot);
            Vector3 aim = (target - mouth).normalized;
            var flat = Vector3.ProjectOnPlane(dragon - floor, Vector3.up).normalized;
            if (hit >= 0)
            {
                float scar = S(0,.083f,hit) * (1 - S(.82f,1.69f,finish));
                Quad(floor + Vector3.up * .088f + flat * .71f, Vector3.Cross(Vector3.up,flat) * 3.82f,
                    flat * 4.58f, 6, 0, Hot, scar);
            }
            if (t < BossBeat.RayLaunch)
            {
                SolarWind(sun, radius, t);
                if (t > 1.87f) JawLight(skull, lips, t);
            }
            else if (charge + force > .01f)
            {
                float r = Max(2.53f * charge, 2.14f * force) + .28f * Min(charge, force);
                var light = mouth + eye * .39f;
                Quad(light, right * r, up * r, 4, charge, Cold, Max(.87f * charge,force));
                Discharge(mouth, aim, t, force);
            }
            if (force > .01f)
            {
                if (beat.EclipseHits > 10) Surge(mouth, target, hit - 9 * BossBeat.RayInterval, .48f);
                if (beat.EclipseHits > 20) Surge(mouth, target, hit - 19 * BossBeat.RayInterval, .63f);
                if (beat.EclipseHits > 6) Surge(mouth, target, finish, 1);
                Beam(mouth, tip, t, force);
            }
            if (contact > .001f)
            {
                float bloom = 1 + .61f * S(-.08f,.12f,finish) + .32f * Exp(-9 * hit);
                var mix = beat.Blocked ? Cold : Hot;
                Quad(target + eye * .13f, right * 2.41f*bloom, up * 2.41f*bloom, 5, 0, mix, contact);
                Spindrift(floor, aim, mix, hit, contact);
                Debris(target, aim, mix, hit, contact);
                Sparks(target, aim, hit, contact, beat.Blocked);
            }
            Rupture(target,floor,finish,beat.Blocked);
            Ash(floor, hit, finish);
            mesh.Clear();
            mesh.SetVertices(points);
            mesh.SetUVs(0,data);
            mesh.SetColors(tint);
            mesh.SetTriangles(indices,0);
            Graphics.RenderMesh(new RenderParams(material)
            {
                camera = camera, shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false, lightProbeUsage = LightProbeUsage.Off
            }, mesh, 0, Matrix4x4.identity);
        }
    }
}
