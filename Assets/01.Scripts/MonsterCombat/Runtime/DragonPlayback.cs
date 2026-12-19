using System;
using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;
using U = UnityEngine.Object;

namespace OZGL4.Monsters
{
    // Samples are ground-relative transforms, followed by jaw, landing and contact channels.
    // The damage result belongs to the battle controller, not to this visual clock.
    internal sealed class DragonPlayback : IDisposable
    {
        const int Channels = 16, TransformWidth = 7;
        const int Hips = 15, Chest = 44, Left = 59, Right = 88, Head = 70, Jaw = 71;
        const float Fps = 30;
        readonly Transform parent;
        GameObject effects;
        DragonVfx library;
        DragonCast cast;
        DragonParticles particles;
        DragonLight surface;
        DragonGlints accents, flame;
        DragonMist dust;
        MonsterUnit actor, ally;
        MonsterAppearance view;
        Collider target;
        Transform camera;
        Transform[] rig;
        Pose[] rest;
        Vector3 origin, forward;
        Vector3? healCenter;
        Quaternion turn;
        float frame, clock, travelCorrection;
        int stride, last;
        NativeArray<float> data;
        Action onImpact;
        public bool Playing => actor != null && cast != null;

        public DragonPlayback(Transform parent) => this.parent = parent;

        public bool Begin(MonsterUnit unit, MonsterAppearance model, MonsterUnit recipient, Collider player,
            float ground, DragonVfx library, DragonCast cast, Action contact)
        {
            if (!player || !model.Facing || !Camera.main || (cast.kind == DragonTechnique.Heal && !recipient))
                return false;
            var transforms = model.Facing.GetComponentsInChildren<Transform>(true);
            // Validate names and ordering before touching the rig. The two skins share a skeleton.
            var names = library.rig;
            var nodes = new List<Transform>(names.Length);
            foreach (var bone in transforms)
            {
                int index = nodes.Count;
                if (index == names.Length)
                    break;
                if (index == 0 || bone.name == names[index] ||
                    (index == 3 && bone.name.StartsWith("BlackDragon", StringComparison.Ordinal)))
                    nodes.Add(bone);
            }
            stride = names.Length * TransformWidth + Channels;
            data = cast.motion.GetData<float>();
            if (nodes.Count != names.Length || data.Length % stride != 0 || nodes.Count <= Right)
            {
                Debug.LogError($"Invalid dragon rig or motion on {unit.name} ({nodes.Count}/{names.Length})", unit);
                return false;
            }
            last = data.Length / stride - 1;
            if (last <= cast.eventFrame || last <= cast.hitFrame)
                return false;
            if (this.library != library)
            {
                Dispose();
                this.library = library;
                effects = new GameObject("Dragon effects");
                effects.transform.SetParent(parent, true);
                particles = new DragonParticles(effects.transform, library);
                dust = new DragonMist(effects.transform, library);
                flame = new DragonGlints(effects.transform, library);
                accents = new DragonGlints(effects.transform, library);
            }
            effects.SetActive(true);
            actor = unit;
            ally = recipient;
            view = model;
            target = player;
            this.cast = cast;
            camera = Camera.main.transform;
            model.ActionFeet = null;
            rig = nodes.ToArray();
            rest = new Pose[rig.Length];
            for (int i = 0; i < rig.Length; i++)
                rest[i] = new Pose(rig[i].localPosition, rig[i].localRotation);
            origin = unit.transform.position;
            origin.y = ground;
            var path = Vector3.ProjectOnPlane(player.bounds.center - origin, Vector3.up);
            forward = path.sqrMagnitude > .0001f ? path.normalized : model.Facing.forward;
            turn = Quaternion.LookRotation(forward) * Quaternion.Inverse(Quaternion.LookRotation(cast.heading));
            travelCorrection = Mathf.Clamp(path.magnitude / cast.reach - 1, -.62f, .5f);
            frame = clock = 0;
            onImpact = cast.Strike ? contact : null;
            if (cast.kind is not (DragonTechnique.Curse or DragonTechnique.Drain or DragonTechnique.ChargedBolt))
                surface = new DragonLight(library.scales, cast.kind == DragonTechnique.Heal ? recipient.transform : model.Facing);
            return true;
        }

        public void Tick()
        {
            if (cast == null)
                return;
            if (!actor || actor.IsDead || !view || !view.isActiveAndEnabled || view.Reacting || view.IsGroggy ||
                !target || !camera || (cast.kind == DragonTechnique.Heal && (!ally || ally.IsDead)) || frame >= last)
            {
                End();
                return;
            }
            frame = Mathf.Min(last, clock);
            clock += Time.deltaTime * Fps;
            if (onImpact != null && frame >= cast.hitFrame)
                frame = cast.hitFrame;
            int a = (int)frame, b = Mathf.Min(last, a + 1);
            float t = frame - a;
            float Value(int k) => Mathf.LerpUnclamped(data[a * stride + k], data[b * stride + k], t);
            Vector3 V(int k) => new Vector3(Value(k), Value(k + 1), Value(k + 2));
            Quaternion Q(int k) => new Quaternion(data[k], data[k + 1], data[k + 2], data[k + 3]);

            // Move the entire skeleton by the same offset for other formation slots.
            // Never stretch the bones or move the unit collider.
            var shift = Vector3.zero;
            if (cast.landFrame > 0 && cast.kind != DragonTechnique.Heal)
            {
                float advance = Vector3.Dot(V(Hips * TransformWidth), cast.heading);
                shift = forward * (Mathf.Max(0, advance) * travelCorrection);
            }
            Vector3 World(int k) => origin + shift + turn * V(k);
            for (int j = 0; j < rig.Length; j++)
            {
                int k = j * TransformWidth;
                var q = Quaternion.SlerpUnclamped(Q(a * stride + k + 3), Q(b * stride + k + 3), t);
                rig[j].SetPositionAndRotation(World(k), turn * q);
            }
            int fx = stride - Channels;
            float Channel(int k) => Value(fx + k);
            Vector3 mouth = World(fx);
            if (cast.breath < 0)
            {
                var upper = rig[Head].TransformPoint(new Vector3(0, .0867904f, .499944f) / .9027f);
                var lower = rig[Jaw].TransformPoint(new Vector3(0, -.329856f, -.084666f) / .9027f);
                mouth = Vector3.Lerp(upper, lower, .44f);
            }
            var goal = target.bounds.center;
            float progress = 0;
            if (cast.Strike)
            {
                goal = target.ClosestPoint(goal + turn * V(fx + 13));
                float phase = Channel(12);
                progress = (phase - cast.release) / (cast.contact - cast.release);
            }
            var hips = rig[Hips].position;
            var chest = rig[Chest].position;
            var right = rig[Right].position;
            var recipient = origin;
            if (cast.kind == DragonTechnique.Heal && frame >= cast.eventFrame - 6)
            {
                healCenter ??= FindHealCenter(ally);
                recipient = ally.transform.position + healCenter.Value - Vector3.up * 1.01f;
            }
            particles.Clear();
            dust.ResetCloud();
            if ((cast.landFrame > 0 && frame >= cast.landFrame - 6) || frame < cast.eventFrame - 20)
                dust.Draw(hips, origin.y, Channel(10) * .68f, Channel(11), cast.size);
            var focus = cast.kind == DragonTechnique.Heal ? recipient + Vector3.up * 1.05f : chest;
            surface?.Apply(cast, frame - cast.eventFrame, focus, forward, -camera.forward);
            if (cast.breath >= 0)
            {
                var jet = (turn * V(fx + 3)).normalized;
                if (Mathf.Abs(travelCorrection) > .01f)
                    jet = Vector3.Slerp(jet, (goal - mouth).normalized, Mathf.Clamp01(Mathf.Abs(travelCorrection) * 2));
                particles.Emit(cast, mouth, goal, progress, jet, Channel(6));
                flame.Show(cast.breath, mouth, jet, goal, Channel(6), Channel(9), Channel(7), Channel(8),
                    (Channel(12) - cast.contact) / 60, (Channel(12) - cast.release) / 60, cast.boss, target.bounds.min.y);
            }
            accents.Compose(cast, frame, mouth, chest, goal, recipient, forward, right, hips, progress, camera);
            particles.Present(cast, frame, hips, chest, goal, recipient, forward, origin.y, rig[Left].position, right, camera.right);
            if (onImpact != null && frame >= cast.hitFrame)
            {
                var signal = onImpact;
                onImpact = null;
                signal();
            }
        }

        // Sample once, when the first motes start. Pivots are at different heights on each skin.
        static Vector3 FindHealCenter(MonsterUnit unit)
        {
            var points = new List<Vector3>();
            var mesh = new Mesh();
            Vector3 sum = default;
            int count = 0;
            foreach (var skin in unit.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (!skin.enabled || !skin.sharedMesh || skin.forceRenderingOff || skin.name == "Scale light")
                    continue;
                skin.BakeMesh(mesh, false);
                mesh.GetVertices(points);
                var matrix = skin.transform.localToWorldMatrix;
                foreach (var vertex in points)
                    sum += matrix.MultiplyPoint3x4(vertex);
                count += points.Count;
            }
            U.Destroy(mesh);
            return count == 0 ? Vector3.up : sum / count - unit.transform.position;
        }

        void End()
        {
            if (cast == null)
                return;
            if (rig != null)
                for (int i = 0; i < rig.Length; i++)
                    if (rig[i])
                        rig[i].SetLocalPositionAndRotation(rest[i].position, rest[i].rotation);
            surface?.Dispose();
            surface = null;
            if (effects)
            {
                particles.Clear();
                accents.Clear();
                flame.Clear();
                dust.ResetCloud();
                effects.SetActive(false);
            }
            onImpact = null;
            cast = null;
            data = default;
            rig = null;
            rest = null;
            view = null;
            actor = ally = null;
            healCenter = null;
            target = null;
        }

        public void Dispose()
        {
            End();
            if (!effects)
                return;
            dust.Dispose();
            flame.Dispose();
            accents.Dispose();
            U.Destroy(effects);
            library = null;
        }
    }
}
