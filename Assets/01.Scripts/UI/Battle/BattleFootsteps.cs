using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace GameLab.UI
{
    // 발끝을 최종 포즈에서 읽는다. 같은 프레임에 여러 번 그려도 착지와 소리는 한 번만 낸다.
    internal sealed class BattleFootsteps : IDisposable
    {
        readonly UiRoot ui;
        readonly Camera camera;
        readonly Mesh mesh;
        readonly MeshRenderer output;
        readonly AudioClip[] sounds = new AudioClip[4];
        readonly Foot[] feet = { new(), new() };
        readonly List<Puff> puffs = new(12);
        readonly List<Vector3> points = new(600);
        readonly List<Color32> colors = new(600);
        readonly List<Vector4> uv = new(600);
        readonly List<int> indices = new(900);

        sealed class Foot
        {
            internal Transform toe;
            internal Vector3 previous, origin, planted;
            internal float lastDust, lastSound, lastFloor, height, distance, raised, travel;
            internal void Set(Transform joint, float floor, float scale)
            {
                toe = joint;
                origin = previous = planted = joint.position;
                lastDust = lastSound = -100;
                lastFloor = (previous.y-floor)/scale <= .079f ? 0 : -100;
                height = distance = raised = travel = 0;
            }
        }

        struct Puff
        {
            public Vector3 point, direction;
            public float force, time;
            public int seed;
            public bool push;
        }

        int hero, frame = -1, serial, alternation, pushes;
        float floor, scale, now, elapsed, interval;
        float lastDust, lastSound, lastPlant, lastRush, after;
        float covered, high, span, grounded;
        bool armed, rushing, airborne, moving, melee;
        Vector3 previousRoot, heading;
        Transform body;

        internal BattleFootsteps(Transform owner, Camera view, UiRoot root)
        {
            ui = root;
            camera = view;
            var material = Resources.Load<Material>("FootDust");
            if (material && material.shader && material.shader.isSupported)
            {
                int layer = (view.cullingMask & 1) != 0 ? 0 : owner.gameObject.layer;
                var holder = new GameObject("Foot dust") { layer = layer };
                holder.transform.SetParent(owner, true);
                mesh = new Mesh { name = "Shoe contacts" };
                mesh.MarkDynamic();
                holder.AddComponent<MeshFilter>().sharedMesh = mesh;
                output = holder.AddComponent<MeshRenderer>();
                output.enabled = false;
                output.sharedMaterial = material;
                output.shadowCastingMode = ShadowCastingMode.Off;
                output.receiveShadows = false;
                output.lightProbeUsage = LightProbeUsage.Off;
                output.reflectionProbeUsage = ReflectionProbeUsage.Off;
                output.allowOcclusionWhenDynamic = false;
            }
            for (int i = 0; i < sounds.Length; i++)
            {
                var clip = Resources.Load<AudioClip>("ComboFoot" + i);
                if (clip && clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData();
                sounds[i] = clip;
            }
        }

        public void Dispose()
        {
            if (output) Object.Destroy(output.gameObject);
            if (mesh) Object.Destroy(mesh);
        }

        bool Start(PlayerAnimation actor, Transform left, Transform right, float height, bool close, Transform stride = null)
        {
            var rig = actor.VisualAnimator;
            if (!rig || !left || !right) return false;
            hero = actor.Adventurer;
            body = stride ? stride : rig.transform;
            floor = height;
            scale = Mathf.Clamp(rig.transform.lossyScale.y, .8f, 1.32f);
            melee = close;
            feet[0].Set(left, floor, scale);
            feet[1].Set(right, floor, scale);
            previousRoot = body.position;
            heading = Vector3.ProjectOnPlane(rig.transform.forward, Vector3.up).normalized;
            lastDust = lastSound = lastPlant = lastRush = after = -100;
            elapsed = covered = high = span = grounded = 0;
            rushing = moving = airborne = false;
            pushes = 0;
            return true;
        }

        // 기계기사는 전용 관절 보정이 끝난 직후 양쪽 발끝을 넘긴다.
        internal void Draw(PlayerAnimation actor, Transform left = null, Transform right = null, float height = 0, bool close = false, Transform stride = null, bool pairedLanding = false)
        {
            if (frame == Time.frameCount) return;
            frame = Time.frameCount;
            if (!ui || !camera || ui.reduceMotion || ui.IsBlocked || ui.HasModal)
            {
                armed = false;
                puffs.Clear();
                if (output) output.enabled = false;
                return;
            }
            var sequence = actor && !actor.Clockwork ? actor.Combo : null;
            bool active = sequence || left && right;
            if (stride) melee = close;
            if (!active && !armed && puffs.Count == 0) return;
            interval = Mathf.Clamp(Time.deltaTime * 60, .001f, 6);
            now += Time.deltaTime;
            if (!active) armed = false;
            else if (!armed || !body || !feet[0].toe || !feet[1].toe)
                armed = sequence
                    ? Start(actor, sequence.Toe(true), sequence.Toe(false), sequence.Origin.y, sequence.Style == AttackStyle.Melee)
                    : Start(actor, left, right, height, close, stride);
            else if (Time.deltaTime > 0)
            {
                elapsed += interval;
                Track(pairedLanding);
            }
            if (output && (puffs.Count != 0 || output.enabled)) Render();
        }

        void Track(bool pairedLanding)
        {
            var delta = Vector3.ProjectOnPlane(body.position - previousRoot, Vector3.up) / scale;
            previousRoot = body.position;
            float distance = delta.magnitude;
            float speed = distance / interval;
            if (speed > .018f) heading = delta.normalized;
            int low = feet[0].toe.position.y < feet[1].toe.position.y ? 0 : 1;
            float gap = (feet[low].toe.position.y - floor) / scale;
            bool blink = distance > 1.45f && speed > .65f;
            bool lift = gap > .088f && !airborne;
            airborne = gap > .074f;
            grounded = gap <= .06f ? grounded + interval : 0;

            if (!rushing && (speed > .061f || lift) && elapsed-lastRush > 7)
            {
                rushing = true;
                high = covered = 0;
                int j = feet[0].lastFloor == feet[1].lastFloor ?
                    (feet[0].planted.y < feet[1].planted.y ? 0 : 1) :
                    feet[0].lastFloor > feet[1].lastFloor ? 0 : 1;
                if (elapsed-feet[j].lastFloor <= 6 && elapsed-lastDust > 4)
                    Scatter(j, feet[j].planted, -heading, blink ? .78f : speed > .061f ? .71f : .39f, push: true);
            }
            if (rushing)
            {
                high = Mathf.Max(high, gap);
                covered += distance;
                if (gap < .052f && (speed < .138f || blink || pairedLanding && gap <= .025f))
                {
                    if (covered > .51f || high > .105f)
                    {
                        float force = covered > .51f ? .79f + .19f * Mathf.Clamp01(high*2.9f + covered*.095f) :
                            Mathf.Lerp(.44f, .88f, Mathf.InverseLerp(.09f, .52f, high));
                        Scatter(low, feet[low].toe.position, heading, force, plant: true);
                        lastRush = elapsed;
                    }
                    rushing = false;
                }
            }

            if (speed > .052f && !moving)
            {
                moving = true;
                span = 0;
                int heel = feet[0].previous.y < feet[1].previous.y ? 0 : 1;
                if (!pairedLanding && pushes < 2 && melee && elapsed-lastSound > 11 && (!blink || hero != 4 || pushes == 0))
                    Sound(heel, feet[heel].previous, hero == 4 ? .355f : .53f);
                pushes++;
            }
            if (moving)
            {
                span += distance;
                if (span > .42f && speed < .122f && gap <= .047f)
                {
                    if (!pairedLanding && elapsed-lastPlant > 10) Sound(low, feet[low].toe.position, hero == 4 ? .58f : .87f);
                    moving = false;
                }
                else if (speed < .002f && grounded > 9) moving = false;
            }
            TrackFoot(0, pairedLanding);
            TrackFoot(1, pairedLanding);
        }

        void TrackFoot(int index, bool pairedLanding)
        {
            var foot = feet[index];
            var point = foot.toe.position;
            var stride = point - foot.previous;
            float height = (point.y - floor)/scale;
            var planar = Vector3.ProjectOnPlane(stride, Vector3.up)/scale;
            float speed = planar.magnitude / interval;
            float sweep = Vector3.ProjectOnPlane(point-foot.origin, Vector3.up).magnitude / scale;
            foot.distance = Mathf.Min(2, foot.distance + planar.magnitude);
            foot.height = Mathf.Max(foot.height, height);
            // 기계기사 복귀 시 뒤쪽 발은 몸에 가린다. 나중에 닿은 앞발에서도 작게 흙을 턴다.
            // 금속 착지음은 기계기사 쪽에서 한 번만 재생한다.
            if (pairedLanding && elapsed-lastRush <= 4 && foot.lastDust < lastRush &&
                height <= .036f && stride.y <= .002f * scale * interval)
                Scatter(index, point, heading, .68f, plant: true);
            if (height <= .079f)
            {
                foot.planted = point;
                foot.lastFloor = elapsed;
            }
            if (height <= .048f && speed < .098f && stride.y <= .002f * scale * interval)
            {
                if (!rushing && elapsed-lastRush > 6 && sweep > .085f &&
                    (foot.height > .056f && foot.distance > .129f || sweep > .30f && speed < .038f))
                {
                    float force = .34f + .39f*Mathf.InverseLerp(.05f, .32f, foot.height) +
                        .12f*Mathf.InverseLerp(.19f, .84f, sweep);
                    Scatter(index, point, planar.sqrMagnitude > .0001f ? -planar : foot.origin-point, force);
                }
                if (rushing || height < .04f && (speed < .009f || sweep > .30f) || foot.height > .056f)
                {
                    foot.origin = point;
                    foot.distance = foot.height = 0;
                }
            }
            foot.raised = Mathf.Max(foot.raised, height);
            foot.travel = Mathf.Min(.95f, foot.travel + planar.magnitude);
            if (height <= .038f && stride.y <= .003f * interval)
            {
                if (!pairedLanding && !moving && elapsed-lastSound > (melee ? 11 : 16) && foot.raised > (melee ? .067f : .059f) &&
                    foot.travel > (melee ? .132f : .081f) && speed < .135f)
                {
                    if (!rushing && elapsed-lastDust >= 15)
                        Scatter(index, point, -planar, Mathf.Lerp(.265f,.395f,Mathf.InverseLerp(.08f,.7f,foot.travel)));
                    Sound(index, point, .16f + Mathf.Lerp(.06f, .28f, Mathf.InverseLerp(.055f,.19f,foot.raised)));
                }
                foot.raised = foot.travel = 0;
            }
            foot.previous = point;
        }

        void Sound(int index, Vector3 point, float strength)
        {
            if (elapsed-lastSound < 7 || elapsed-feet[index].lastSound < 12) return;
            if (!melee) strength = Mathf.Min(.40f, strength * .75f);
            float height = (point.y-floor)/scale;
            if (height > .088f || height < -.16f) return;
            bool land = strength >= .74f;
            int voice = (land ? 2 : 0) + (alternation++ & 1);
            float force = Mathf.Clamp01(strength * (hero == 5 ? 1.14f : hero == 4 ? .78f : hero == 6 ? .84f : 1));
            float gain = force * (hero == 2 ? land ? .106f : .120f : land ? .168f : .13f) * (hero == 5 ? 1.06f : hero == 4 ? .87f : hero == 6 ? .88f : 1);
            if (sounds[voice] && !ui.muted) ui.PlayAccent(sounds[voice], gain);
            lastSound = feet[index].lastSound = elapsed;
            if (land) lastPlant = elapsed;
        }

        void Scatter(int index, Vector3 point, Vector3 direction, float strength, bool push = false, bool plant = false)
        {
            if (!output) return;
            float height = (point.y - floor)/scale;
            if (height > .081f || height < -.148f) return;
            if (!push && !plant && (elapsed-lastDust < 8 || elapsed-feet[index].lastDust < 12 || elapsed <= after)) return;
            direction.y = 0;
            if (direction.sqrMagnitude < .00001f) direction = heading;
            point.y = floor + .016f;
            float force = strength * (hero == 5 ? 1.07f : hero == 4 ? .88f : hero == 6 ? .93f : 1);
            puffs.Add(new Puff
            {
                point = point, direction = direction.normalized, time = now, force = Mathf.Clamp(force,.26f,1.12f),
                seed = 917 * hero + serial++ * 337 + index * 29, push = push
            });
            lastDust = feet[index].lastDust = elapsed;
            if (plant || push) after = elapsed + (plant ? 8 : 5);
        }

        // 전투 난수 상태를 건드리지 않고 한 번 생긴 먼지는 같은 모양으로 사라지게 한다.
        static float Noise(int seed)
        {
            unchecked
            {
                uint h = (uint)(seed*16241137 + 571133);
                h = (h ^ (h >> 15))*2246822519u;
                h ^= h >> 16;
                return (h & 65535) / 65535f;
            }
        }

        void Quad(Matrix4x4 inverse, Vector3 p, Vector3 dx, Vector3 dy, Color color, float kind, float age)
        {
            if (color.a < .003f) return;
            int i = points.Count;
            points.Add(inverse.MultiplyPoint3x4(p-dx-dy));
            points.Add(inverse.MultiplyPoint3x4(p+dx-dy));
            points.Add(inverse.MultiplyPoint3x4(p+dx+dy));
            points.Add(inverse.MultiplyPoint3x4(p-dx+dy));
            for (int j = 0; j < 4; j++) colors.Add(color);
            uv.Add(new Vector4(-1,-1,kind,age));
            uv.Add(new Vector4( 1,-1,kind,age));
            uv.Add(new Vector4( 1, 1,kind,age));
            uv.Add(new Vector4(-1, 1,kind,age));
            indices.Add(i); indices.Add(i+1); indices.Add(i+2);
            indices.Add(i+2); indices.Add(i+3); indices.Add(i);
        }

        void Render()
        {
            points.Clear();
            colors.Clear();
            indices.Clear();
            uv.Clear();
            var inverse = output.transform.worldToLocalMatrix;
            var right = camera.transform.right;
            var up = camera.transform.up;
            for (int i = puffs.Count-1; i >= 0; i--)
            {
                var dust = puffs[i];
                float age = now - dust.time;
                if (age > .61f || age < 0)
                {
                    puffs.RemoveAt(i);
                    continue;
                }
                var side = Vector3.Cross(Vector3.up, dust.direction);
                float power = dust.force;
                float radius = scale * (.69f + .60f * power);
                int pieces = power < .45f ? 8 : power < .72f ? 12 : 16;
                for (int j = 0; j < pieces; j++)
                {
                    int q = dust.seed + 19*j;
                    float r0 = Noise(q), r1 = Noise(q+1), r2 = Noise(q+2), r3 = Noise(q+3), r4 = Noise(q+4);
                    float t = age - r4*.047f + .011f;
                    float u = t/(.284f + .094f*power + .164f*r1);
                    if (u >= 1 || u < 0) continue;
                    float drift = 1 - (1-u)*(1-u)*(1-u);
                    float arc = dust.push ? (r0-.5f)*2.87f : Mathf.PI*2*(j+.63f*r0)/pieces;
                    var dir = side * Mathf.Sin(arc) + dust.direction * Mathf.Cos(arc);
                    float scatter = dust.push ? .66f : .47f;
                    float travel = (.114f + scatter*r3)*drift;
                    var point = dust.point + radius * (dir*(.024f+travel) +
                        dust.direction*(dust.push ? .163f : .052f)*drift +
                        Vector3.up*(.036f + .044f*r2 + (.091f+.175f*r4)*u + .050f*drift));
                    float w = radius*(.135f+.107f*r2)*(.55f+1.15f*drift);
                    var col = Color.Lerp(new Color(.19f,.128f,.076f), new Color(.73f,.576f,.383f), r1*.76f+.18f*u+.04f);
                    col.a = (.71f+.18f*r2)*Mathf.Clamp01(t*32)*(1-u)*(1-u)*(.72f+.40f*power);
                    Quad(inverse, point, right*w, up*(w*(.4f+.28f*r0)), col, 7, r3+t*.55f);
                }
                int grit = power < .50f ? 5 : power < .73f ? 9 : 14;
                for (int j = 0; j < grit; j++)
                {
                    int q = dust.seed+313+13*j;
                    float r0 = Noise(q), r1 = Noise(q+2), r2 = Noise(q+5);
                    float t = age + .002f - .032f*r0;
                    float height = t*(.83f+1.32f*r2-5.96f*t);
                    if (t <= 0 || height < 0) continue;
                    var dir = Quaternion.AngleAxis((r1-.5f)*(dust.push ? 144 : 336),Vector3.up) * dust.direction;
                    var point = dust.point + radius * (Vector3.up*(.014f+height) + dir*(.055f + t*(1.07f+1.65f*r1)));
                    float w = radius*(.007f+.013f*r0);
                    var color = Color.Lerp(new Color(.073f,.051f,.027f), new Color(.63f,.47f,.286f),r1);
                    color.a = .86f*Mathf.Min(1,height*28)*(.61f+.36f*power);
                    Quad(inverse, point, right*w, up*(w*.72f), color, 5, r0);
                }
            }
            output.enabled = points.Count != 0;
            if (!output.enabled) return;
            mesh.Clear();
            mesh.SetVertices(points);
            mesh.SetColors(colors);
            mesh.SetUVs(0,uv);
            mesh.SetTriangles(indices,0,true);
        }
    }
}
