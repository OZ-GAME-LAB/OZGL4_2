using System.Collections.Generic;
using UnityEngine;

namespace OZGL4.Monsters
{
    // 전투 배치가 끝난 뒤에만 생성한다. 스폰 위치, 판정, 턴 상태는 변경하지 않는다.
    internal sealed class MonsterEntrancePlayer
    {
        readonly MonsterAppearance view;
        readonly MonsterEntrance data;
        readonly MonsterEntranceEffects effects;
        readonly DragonWingDust wingDust;
        readonly Transform[] joints;
        readonly Vector3 origin;
        readonly float scale;
        readonly KnightVeil knight;
        readonly FishmanMotion fish;
        readonly List<(Renderer skin, Material original, Material veil, bool hidden)> parts = new();
        static readonly int Phase = Shader.PropertyToID("_Phase");
        static readonly int Root = Shader.PropertyToID("_Root");
        static readonly int Space = Shader.PropertyToID("_VeilSpace");
        readonly int arrivalFrame;
        float next;
        internal float Frame { get; private set; }
        internal MonsterAppearance View => view;

        internal static MonsterEntrancePlayer Begin(MonsterAppearance view, float height, int slot)
        {
            if (!view.isActiveAndEnabled || !view.Model || !view.Facing ||
                !view.TryGetComponent<MonsterSpeedProfile>(out var profile) || !profile.entrance) return null;
            var data = profile.entrance;
            var joints = data.Bind(view.Model.transform);
            if (joints == null)
            {
                Debug.LogError($"등장 리그와 연출 데이터를 확인하세요. {data.name}", view);
                return null;
            }
            return new MonsterEntrancePlayer(view, data, joints, height, slot, profile.dragonVfx);
        }

        MonsterEntrancePlayer(MonsterAppearance view, MonsterEntrance data, Transform[] joints, float height, int slot, DragonVfx art)
        {
            this.view = view;
            this.data = data;
            this.joints = joints;
            origin = view.Facing.position;
            origin.y = height;
            scale = Mathf.Abs(view.Model.transform.lossyScale.y) / data.modelScale;
            next = -slot * data.stagger;
            arrivalFrame = ArrivalFrame(data.samples);
            view.EnteringField = true;
            effects = new MonsterEntranceEffects(data.particles, origin, view.Facing.forward, scale,
                art ? art.dragonDust : 1f);
            if (data.style == MonsterEntrance.Style.Gale && art && art.breathShader)
                wingDust = new DragonWingDust(view.transform, art, slot);
            knight = view.GetComponent<KnightVeil>();
            if (knight) knight.BeginEntry(view);
            view.TryGetComponent(out fish);
            bool includeGear = art || fish || view.TryGetComponent<FishmanRelic>(out _);
            foreach (var skin in view.Model.GetComponentsInChildren<Renderer>())
            {
                // 등장 대기 중에는 뼈에 붙인 장식도 몸체와 함께 숨긴다.
                if (skin is not SkinnedMeshRenderer && (!includeGear || skin is not MeshRenderer)) continue;
                if (!skin.enabled || !skin.sharedMaterial) continue;
                Material veil = null;
                if (data.dissolve)
                {
                    veil = new Material(data.dissolve);
                    veil.CopyPropertiesFromMaterial(skin.sharedMaterial);
                    veil.SetColor("_Vein", new Color(.31f, .63f, 1.55f));
                    var fw = view.Facing.forward;
                    veil.SetVector(Space, new Vector4(fw.x, fw.z, 1 / scale, 0));
                }
                parts.Add((skin, skin.sharedMaterial, veil, skin.forceRenderingOff));
                skin.forceRenderingOff = true;
            }
        }

        // 잔물결과 먼지를 끝까지 재생하면서 몸이 제자리에 도달한 시점만 HUD에 알린다.
        // 공중에서 같은 위치를 스치거나 봉인이 덜 풀린 순간은 착지로 보지 않는다.
        static int ArrivalFrame(MonsterEntrance.Sample[] samples)
        {
            const float tolerance = .01f; // 원본 리그의 발 위치 보정 오차
            int frame = samples.Length - 1;
            var rest = samples[frame].offset;
            while (frame > 0)
            {
                var pose = samples[frame - 1];
                if (pose.reveal < .999f || (pose.offset - rest).sqrMagnitude > tolerance * tolerance) break;
                frame--;
            }
            return frame;
        }

        internal bool Tick()
        {
            if (!view || !view.isActiveAndEnabled || view.Reacting || view.IsGroggy || view.Charging) return false;
            Frame = next;
            float step = Time.deltaTime * data.fps;
            next += Mathf.Approximately(step, Mathf.Round(step)) ? Mathf.Round(step) : step;
            if (Frame < 0) return true;

            int last = data.samples.Length - 1;
            if (Frame >= last + data.blendFrames) return false;
            float weight = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(last, last + data.blendFrames, Frame));
            float at = Mathf.Min(last, Frame);
            if (fish) weight *= 1 - fish.OpeningPose(at / last);
            data.SamplePose(joints, view.Facing, origin, scale, at, weight, out var power, out var reveal);
            if (fish) fish.SettleGrip();
            var hip = joints[0].position;
            foreach (var part in parts)
            {
                part.skin.forceRenderingOff = part.hidden;
                if (!part.veil) continue;
                float build = part.skin.name switch
                {
                    "Shield" => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.05f, .98f, reveal)),
                    "Sword" => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.105f, .94f, reveal)),
                    _ => reveal
                };
                part.veil.SetFloat(Phase, 1 - build);
                part.veil.SetVector(Root, new Vector4(hip.x, origin.y, hip.z, -1));
                var material = build > .999f ? part.original : part.veil;
                if (part.skin.sharedMaterial != material) part.skin.sharedMaterial = material;
            }
            if (knight) knight.Reveal(hip, origin.y, scale, reveal);
            if (view.EnteringField && at >= arrivalFrame) view.EnteringField = false;
            effects.Draw(data.style, at, power);
            wingDust?.Entrance(Camera.main, at, origin, view.Facing.forward, scale * 1.14f);
            return true;
        }

        internal void Finish()
        {
            if (view) view.EnteringField = false;
            if (knight) knight.EndEntry();
            foreach (var part in parts)
            {
                if (part.skin)
                {
                    part.skin.forceRenderingOff = part.hidden;
                    if (part.veil && part.skin.sharedMaterial == part.veil) part.skin.sharedMaterial = part.original;
                }
                if (part.veil) Object.Destroy(part.veil);
            }
            wingDust?.Dispose();
            effects.Dispose();
        }
    }
}
