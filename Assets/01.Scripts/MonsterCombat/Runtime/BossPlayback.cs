using System;
using System.IO;
using UnityEngine;
using static UnityEngine.Mathf;

namespace OZGL4.Monsters
{
    // Model Pivot과 피격점, 발사점은 씬에 맡긴다. Blender의 로컬 관절 트랙만 합성한다.
    internal sealed class TreantGuardPose
    {
        readonly Transform[] rig;
        readonly Pose[] samples;
        readonly int rows;
        internal int Last => rows - 1;
        internal readonly Transform chest, left, right, palmL, palmR;

        internal TreantGuardPose(TextAsset clip, Transform model)
        {
            using var reader = new BinaryReader(new MemoryStream(clip.bytes));
            if (reader.ReadString() != "CHA-Pose-1")
                throw new InvalidDataException(clip.name);
            rows = reader.ReadInt32();
            int jointCount = reader.ReadInt32();
            if (jointCount <= 0 || rows <= 1 || (long)rows * jointCount * 28 > reader.BaseStream.Length)
                throw new InvalidDataException(clip.name);
            rig = new Transform[jointCount];
            for (int i = 0; i < rig.Length; i++)
            {
                string path = reader.ReadString();
                rig[i] = model.Find(path);
                if (!rig[i])
                    throw new InvalidDataException(path);
            }
            Transform Bone(string name) => Array.Find(rig, t => t.name == name)
                ?? throw new InvalidDataException(name);
            left = Bone("TreantLForearm");
            right = Bone("TreantRForearm");
            chest = Bone("TreantRibcage");
            palmL = Bone("TreantLPalm");
            palmR = Bone("TreantRPalm");
            float Read() => reader.ReadSingle();
            samples = new Pose[rows * rig.Length];
            for (int i = 0; i < samples.Length; i++)
                samples[i] = new Pose(new Vector3(Read(), Read(), Read()), new Quaternion(Read(), Read(), Read(), Read()));
        }

        internal void Apply(float frame)
        {
            int row = FloorToInt(frame);
            int first = row * rig.Length, next = Min(row + 1, Last) * rig.Length;
            float t = frame - row;
            float mix = SmoothStep(0, 1, frame / 10) * SmoothStep(0, 1, (Last - frame) / 12);
            for (int i = 0; i < rig.Length; i++)
            {
                var a = samples[first + i];
                var b = samples[next + i];
                var joint = rig[i];
                joint.SetLocalPositionAndRotation(
                    Vector3.Lerp(joint.localPosition, Vector3.Lerp(a.position, b.position, t), mix),
                    Quaternion.Slerp(joint.localRotation, Quaternion.Slerp(a.rotation, b.rotation, t), mix));
            }
        }
    }

    // 낙엽 방어는 기존 연출 대기열을 거친다. 턴 진행과 피해를 호출하지 않는다.
    internal sealed class TreantGuardPlayback : IDisposable
    {
        readonly ChaTierView stage;
        MonsterUnit actor;
        MonsterAppearance view;
        TreantGround ground;
        AutumnHands hands;
        TreantGuardPose guard;
        float frame;
        internal bool Playing { get; private set; }

        internal TreantGuardPlayback(ChaTierView stage) => this.stage = stage;

        internal bool Begin(MonsterUnit unit, MonsterAppearance appearance, MonsterSpeedProfile profile)
        {
            var clip = profile.leafGuard;
            if (!clip || !profile.treantVfx || !profile.treantVfx.Ready || !appearance.Model)
                return false;
            if (actor != unit || view != appearance)
            {
                Dispose();
                view = appearance;
                actor = unit;
                ground = new TreantGround(stage.transform, profile.treantVfx);
            }
            try
            {
                guard ??= new TreantGuardPose(clip, view.Model.transform);
                if (profile.guardShader)
                    hands ??= new AutumnHands(view.Model, profile.guardShader);
            }
            catch (Exception error) when (error is InvalidDataException or IOException)
            {
                Debug.LogError($"Guard clip {clip.name}: {error.Message}", unit);
                return false;
            }
            frame = 0;
            Playing = true;
            return true;
        }

        internal void Tick()
        {
            if (!Playing)
                return;
            if (!actor || actor.IsDead || !view || !view.isActiveAndEnabled || view.IsGroggy || frame > guard.Last)
            {
                Clear();
                return;
            }
            // 양팔이 모여 나무껍질이 겹치는 순간이다.
            stage.Cue(MonsterCue.Branch, frame, 36, 3);

            guard.Apply(frame);
            var camera = Camera.main;
            if (camera)
            {
                var home = view.Facing.position;
                home.y = stage.GroundAt(home);
                var front = stage.player ? stage.player.position - home : view.Facing.forward;
                ground.DrawGuard(camera, guard, home, front, frame);
                hands?.Show(guard, frame, camera);
            }
            frame += stage.MotionStep((36 - frame) / 60, Time.deltaTime) * 60;
        }

        void Clear()
        {
            Playing = false;
            hands?.Hide();
            ground?.Clear();
        }

        public void Dispose()
        {
            Playing = false;
            hands?.Dispose();
            hands = null;
            ground?.Dispose();
            ground = null;
            actor = null;
            view = null;
            guard = null;
        }
    }
}
