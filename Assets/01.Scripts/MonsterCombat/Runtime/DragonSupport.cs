using System;
using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;
using OZGL4.BattleCore;

namespace OZGL4.Monsters
{
    // A cast and a persistent ally marker have different lifetimes.
    internal sealed class DragonSupport : IDisposable
    {
        readonly Transform parent;
        readonly BattleDemo demo;
        readonly DragonVfx library;
        readonly List<Recipient> allies = new();
        readonly List<Recipient> marks = new();
        DragonCast cast;
        DragonBoon solo;
        int last;

        public DragonSupport(Transform parent, DragonVfx library)
        {
            this.parent = parent;
            this.library = library;
            demo = parent.GetComponent<BattleDemo>();
        }

        internal static Vector3 Sole(Transform[] nodes, Vector3 anchor)
        {
            if (nodes != null)
            {
                var center = (nodes[18].position + nodes[33].position + nodes[48].position + nodes[77].position) * .25f;
                anchor.x = center.x;
                anchor.z = center.z;
            }
            return anchor + Vector3.up * .022f;
        }

        public void Start(DragonCast config, MonsterUnit caster, MonsterUnit target,
            Func<Vector3, float> floor, Vector3 player)
        {
            cast = config;
            if (cast.kind == DragonTechnique.Heal)
            {
                if (target && target != caster) Add(target, -1, floor, player);
            }
            else if (demo && demo.Battle != null)
            {
                foreach (var enemy in demo.Battle.Enemies)
                {
                    var unit = demo.Stage.GetUnit(enemy.Slot);
                    if (unit && unit != caster && Powered(enemy.Slot))
                        Add(unit, enemy.Slot, floor, player);
                }
            }
            last = 0;
        }

        bool Powered(int slot) => demo && demo.EncounterPreview?.ItemTarget?.HasAllyPower(slot) == true;

        void Add(MonsterUnit unit, int slot, Func<Vector3, float> floor, Vector3 player)
        {
            if (unit.IsDead) return;
            var anchor = unit.transform.position;
            anchor.y = floor(anchor);
            var receiver = new Recipient(unit, slot, anchor, player, library, cast.receiverMotion);
            allies.Add(receiver);
            if (cast.receiverMotion) receiver.art = new DragonBoon(parent, library);
        }

        public Vector3 Focus => allies.Count == 0 ? parent.position : allies[0].Focus;

        public void Present(Camera camera, Transform[] rig, Vector3 origin, float frame)
        {
            last = Mathf.FloorToInt(frame);
            int age = last - cast.eventFrame;
            Vector3 source = Sole(rig, origin);
            if (allies.Count == 0 && cast.receiverMotion)
            {
                solo ??= new DragonBoon(parent, library);
                if (last == 0) solo.Reset(false, source, source + rig[0].forward, 1f);
                solo.Draw(camera, age, source, 0, true, false);
            }
            bool dust = true;
            foreach (var receiver in allies)
            {
                if (!receiver.Alive)
                {
                    receiver.art?.Hide();
                    continue;
                }
                receiver.Sample(frame);
                if (receiver.art == null) continue;
                if (last == 0)
                    receiver.art.Reset(cast.kind == DragonTechnique.Heal, source, receiver.Foot, receiver.Radius);
                if (receiver.slot >= 0 && age >= 12 && receiver.fade == 0)
                {
                    if (!Powered(receiver.slot)) receiver.fade = 1;
                    else RemovePrior(receiver.unit);
                }
                receiver.art.Draw(camera, age, receiver.Foot, (int)receiver.fade, dust);
                if (receiver.fade > 0) receiver.fade += Time.deltaTime * cast.sampleRate;
                dust = false;
            }
        }

        void RemovePrior(MonsterUnit target)
        {
            for (int i = marks.Count - 1; i >= 0; --i)
                if (marks[i].unit == target) RemoveAt(i);
        }

        void RemoveAt(int i)
        {
            marks[i].Dispose();
            marks.RemoveAt(i);
        }

        public void Tick(Camera camera)
        {
            for (int i = marks.Count - 1; i >= 0; --i)
            {
                var m = marks[i];
                if (!m.Alive || !camera || m.fade >= DragonBoon.ReleaseDuration)
                {
                    RemoveAt(i);
                    continue;
                }
                m.age += Time.deltaTime * m.rate;
                if (!Powered(m.slot) || m.fade > 0) m.fade += Time.deltaTime * m.rate;
                m.art.Draw(camera, (int)m.age, m.Foot, (int)m.fade, false);
            }
        }

        public void Finish(bool completed)
        {
            solo?.Hide();
            foreach (var r in allies)
            {
                r.Restore();
                if (completed && r.slot >= 0 && r.art != null && r.Alive && Powered(r.slot))
                {
                    r.age = last - cast.eventFrame;
                    r.rate = cast.sampleRate;
                    marks.Add(r);
                }
                else r.Dispose();
            }
            allies.Clear();
            cast = null;
        }

        public void Dispose()
        {
            Finish(false);
            foreach (var r in marks) r.Dispose();
            marks.Clear();
            solo?.Dispose();
        }

        sealed class Recipient : IDisposable
        {
            public readonly MonsterUnit unit;
            public readonly int slot;
            public DragonBoon art;
            public float age, rate, fade;
            readonly Vector3 origin;
            readonly MonsterAppearance model;
            readonly Transform[] nodes;
            Pose[] rest;
            readonly NativeArray<float> data;
            readonly Quaternion turn;
            bool animated;
            public bool Alive => unit && unit.isActiveAndEnabled && !unit.IsDead;
            public Vector3 Foot => Sole(nodes, origin);
            public Vector3 Focus => nodes != null ? Vector3.Lerp(nodes[15].position, nodes[44].position, .87f)
                : unit.HitPoint(origin + Vector3.up);
            public float Radius => nodes == null ? 1.2f :
                Mathf.Clamp(Vector3.Distance(nodes[18].position, nodes[48].position) * .65f, 1.2f, 1.57f);

            public Recipient(MonsterUnit target, int slot, Vector3 anchor, Vector3 player, DragonVfx library, TextAsset motion)
            {
                unit = target;
                this.slot = slot;
                origin = anchor;
                model = target.GetComponent<MonsterAppearance>();
                if (!model || !model.Facing || !target.TryGetComponent<MonsterSpeedProfile>(out var profile)
                    || profile.dragonVfx != library) return;
                nodes = DragonPlayback.Resolve(model.Facing, library.rig);
                if (nodes == null || !motion || model.IsGroggy) return;
                data = motion.GetData<float>();
                if (data.Length < nodes.Length * 7 || data.Length % (nodes.Length * 7) != 0) return;
                Vector3 heading = Vector3.ProjectOnPlane(player - origin, Vector3.up);
                turn = heading.sqrMagnitude > .0001f ? Quaternion.LookRotation(heading) : model.Facing.rotation;
                animated = true;
            }

            public void Sample(float frame)
            {
                if (!animated) return;
                if (!model || !model.isActiveAndEnabled || model.IsGroggy || (model.Reacting && rest != null))
                {
                    Restore();
                    return;
                }
                // A preceding hit can still be finishing when the healer starts winding up.
                if (model.Reacting) return;
                rest ??= DragonPlayback.Capture(nodes);
                int width = nodes.Length * 7;
                frame = Mathf.Min(frame, data.Length / width - 1);
                DragonPlayback.PoseAt(nodes, data, frame, width, origin, turn);
            }

            public void Restore()
            {
                if (!animated) return;
                animated = false;
                if (rest != null) DragonPlayback.Restore(nodes, rest);
            }

            public void Dispose()
            {
                Restore();
                art?.Dispose();
            }
        }
    }
}
