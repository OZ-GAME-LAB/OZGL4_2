using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;
using static UnityEngine.Mathf;

namespace OZGL4.Monsters
{
    // 외형과 강공격만 전투 인스턴스에서 교체한다. 페이즈 판정과 피해 처리는 기존 전투 경로가 맡는다.
    internal sealed class BossPhasePlayback : IDisposable
    {
        readonly ChaTierView stage;
        readonly MonsterSpeedProfile profile;
        readonly BossPhaseAsset art;
        readonly BlackDragonForm.Instance dragonForm;
        readonly MonsterAppearance view;
        readonly MonsterUnit unit;
        readonly int slot;
        readonly List<Material> materials = new();
        Transform[] rig, horns;
        Vector3 baseScale, origin;
        SkinnedMeshRenderer[] skins;
        Mesh[] original;
        Material[][] previous;
        Bounds[] bounds;
        Material hornMaterial;
        Light torch;
        TreantVfx groundArt;
        DragonCast cast, gust;
        TextAsset breath;
        int launch, landing;
        Camera camera;
        DragonWingDust wind;
        TreantGround earth;
        float clock;
        bool failed;
        internal bool Active { get; private set; }
        internal bool Changing { get; private set; }
        internal float Seconds => clock / art.rate;
        internal bool Striking { get; set; }
        internal bool Owns(MonsterAppearance active) => active == view;
        internal bool Matches(MonsterUnit actor) => actor == unit;

        internal BossPhasePlayback(ChaTierView stage, int slot, MonsterUnit unit,
            MonsterAppearance view, MonsterSpeedProfile profile)
        {
            this.stage = stage;
            this.slot = slot;
            this.unit = unit;
            this.view = view;
            this.profile = profile;
            art = profile.phaseAsset;
            if (art.Flying)
            {
                rig = DragonPlayback.ResolveRig(view.Facing, art.joints);
                dragonForm = BlackDragonForm.Instance.Bind(profile, view, rig);
            }
        }

        internal bool Pending(MonsterEncounter encounter) =>
            !Active && !failed && unit && !unit.IsDead && view && view.isActiveAndEnabled &&
            !view.IsGroggy && !view.Reacting && encounter?.IsSecondPhase(slot) == true;

        internal void Begin()
        {
            camera = Camera.main;
            rig ??= DragonPlayback.ResolveRig(view.Facing, art.joints);
            if (!camera || rig == null || !profile.phaseShader || !BindSkins())
            {
                Debug.LogError($"Invalid boss phase rig or skin: {art.name}", unit);
                failed = true;
                return;
            }

            origin = view.Facing.position;
            origin.y = stage.GroundAt(unit.transform.position);
            baseScale = rig[art.scaleRoot].localScale;
            if (art.Flying)
            {
                // DragonCast는 각 프리팹 인스턴스의 직렬화된 값이다. 적중 프레임은 기존 값을 쓴다.
                cast = profile.CastFor(MonsterActionKey.HeavyAttack);
                breath = cast.motion;
                launch = cast.eventFrame;
                landing = cast.landFrame;
                cast.motion = profile.spiral;
                cast.eventFrame = art.eventFrame;
                cast.landFrame = art.landing;
                gust = new DragonCast { kind = DragonTechnique.Power, boss = true,
                    eventFrame = art.peak + 8, sampleRate = art.rate };
                wind = new DragonWingDust(stage.transform, profile.dragonVfx);
            }
            else
            {
                groundArt = profile.treantVfx;
                profile.treantVfx = art.WithLeap(groundArt);
                earth = new TreantGround(stage.transform, groundArt);
            }
            torch = new GameObject("Boss reflected heat").AddComponent<Light>();
            torch.type = LightType.Point;
            torch.shadows = LightShadows.None;
            torch.range = art.Flying ? 3.4f : 3.02f;
            if (art.Flying)
            {
                leftWing = Array.Find(rig, bone => bone && bone.name == "YoungDragonLWing1");
                rightWing = Array.Find(rig, bone => bone && bone.name == "YoungDragonRWing1");
            }
            Active = Changing = true;
        }

        bool BindSkins()
        {
            var body = view.Facing.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            skins = new SkinnedMeshRenderer[art.skins.Length];
            for (int i = 0; i < skins.Length; i++)
            {
                var part = art.skins[i];
                var skin = Array.Find(body, r => r.name == part.name && r.enabled);
                if (!skin || !skin.sharedMesh || !part.mesh || skin.sharedMesh.vertexCount != part.mesh.vertexCount)
                    return false;
                skins[i] = skin;
            }
            if (art.Flying ? (!profile.spiral || profile.CastFor(MonsterActionKey.HeavyAttack) == null)
                           : (!profile.treantVfx || profile.treantVfx.Find(MonsterActionKey.HeavyAttack) == null))
                return false;
            original = new Mesh[skins.Length];
            previous = new Material[skins.Length][];
            bounds = new Bounds[skins.Length];
            for (int i = 0; i < skins.Length; i++)
            {
                var r = skins[i];
                original[i] = r.sharedMesh;
                previous[i] = r.sharedMaterials;
                bounds[i] = r.localBounds;
                if (dragonForm?.Owns(r) != true) r.sharedMesh = art.skins[i].mesh;
                r.localBounds = new Bounds(bounds[i].center, bounds[i].size * 1.7f);
                var lit = new Material[previous[i].Length];
                for (int s = 0; s < lit.Length; s++)
                {
                    var mat = new Material(profile.phaseShader);
                    mat.CopyPropertiesFromMaterial(previous[i][s]);
                    materials.Add(lit[s] = mat);
                }
                r.sharedMaterials = lit;
            }
            horns = new Transform[art.horns.Length];
            if (horns.Length == 0) return true;
            hornMaterial = new Material(skins[1].sharedMaterial);
            hornMaterial.SetTexture("_BaseMap", Texture2D.whiteTexture);
            hornMaterial.SetFloat("_BumpScale", 0);
            hornMaterial.EnableKeyword("CHA_GROWTH_PLATE");
            for (int i = 0; i < horns.Length; i++)
            {
                var part = art.horns[i];
                var go = new GameObject(part.mesh.name, typeof(MeshFilter), typeof(MeshRenderer));
                go.layer = skins[0].gameObject.layer;
                go.GetComponent<MeshFilter>().sharedMesh = part.mesh;
                go.GetComponent<MeshRenderer>().sharedMaterial = hornMaterial;
                var t = horns[i] = go.transform;
                t.SetParent(rig[part.parent], false);
                t.localPosition = part.pivot;
                t.localScale = Vector3.zero;
            }
            return true;
        }

        internal float GroundedLift => Active && art.Flying && !Striking
            ? art.groundedLift * view.Facing.lossyScale.y : 0;

        internal void PrepareTreantStrike()
        {
            if (!Active || Changing || !Striking || art.Flying || !view || view.Reacting || view.IsGroggy) return;
            // 강화 후 강공격은 커진 자세로 구워져 있다. 앞뒤에 섞일 대기 자세의 골반만 먼저 맞춘다.
            var root = rig[art.scaleRoot];
            var pivot = view.Facing.position;
            root.position = pivot + (root.position - pivot) * art.scale[art.Last];
        }

        // Unfold only the two wing roots. The wrists, fingers and membrane keep their
        // authored animation and the four legs keep the original idle contacts.
        Transform leftWing, rightWing;
        Quaternion leftHome, rightHome;
        float spread;
        bool lifted;

        void SpreadWings(bool fan)
        {
            spread = MoveTowards(spread, fan && !view.IsGroggy ? 1 : 0, Time.deltaTime * (fan ? 2.25f : 5.4f));
            if (spread <= 0 || !leftWing || !rightWing) return;
            leftHome = leftWing.localRotation;
            rightHome = rightWing.localRotation;
            lifted = true;
            float strength = SmoothStep(0, 1, spread);
            var side = Vector3.ProjectOnPlane(rightWing.position - leftWing.position, Vector3.up).normalized;
            var advance = Vector3.Cross(side, Vector3.up);
            void Fan(Transform wing, Vector3 outward)
            {
                if (wing.childCount == 0) return;
                var axis = (wing.GetChild(0).position - wing.position).normalized;
                var opened = (axis + outward * .33f + Vector3.up * .38f + advance * .09f).normalized;
                var tilt = Quaternion.FromToRotation(axis, opened);
                wing.rotation = Quaternion.Slerp(Quaternion.identity, tilt, strength) * wing.rotation;
            }
            Fan(leftWing, -side);
            Fan(rightWing, side);
        }

        void RestoreWings()
        {
            if (!lifted) return;
            if (leftWing) leftWing.localRotation = leftHome;
            if (rightWing) rightWing.localRotation = rightHome;
            lifted = false;
        }

        // 트렌트 골반 배율은 추가 연출이다. 다음 프레임의 접지 계산에 두 번 반영하지 않는다.
        internal void BeforeAnimation()
        {
            RestoreWings();
            dragonForm?.Restore();
            if (Active && !art.Flying && rig[art.scaleRoot])
                rig[art.scaleRoot].localScale = baseScale;
        }

        // 기존 연출의 LateUpdate 뒤에 실행해 쿼터뷰 자세를 유지한다.
        internal void Tick(float dragonFrame, float treantFrame, bool fan = false)
        {
            if (!Active)
            {
                dragonForm?.Animate(stage, unit, view, dragonFrame);
                return;
            }
            if (!unit || !view || unit.IsDead || !view.isActiveAndEnabled)
            {
                if (torch) torch.enabled = false;
                Finish();
                return;
            }
            int row = Min((int)clock, art.Last);
            var light = art.lights[row];
            if (Changing)
            {
                int next = Min(row + 1, art.Last);
                float weight = Clamp01(clock - row);
                int count = rig.Length - art.first;
                float blend = SmoothStep(0, 1, InverseLerp(0, 10, clock));
                float remaining = art.Last - clock;
                float fade = art.Flying ? 26 : 19;
                if (remaining < fade)
                {
                    // 강화가 끝난 뒤 유지할 배율을 대기 자세에도 먼저 적용한다. 커진 발이 마지막 한 프레임에 벌어지지 않는다.
                    if (!art.Flying)
                    {
                        var root = rig[art.scaleRoot];
                        var pivot = view.Facing.position;
                        root.position = pivot + (root.position - pivot) * art.scale[art.Last];
                    }
                    blend *= SmoothStep(0, 1, remaining / fade);
                }
                for (int i = 0; i < count; i++)
                {
                    var a = art.transition[row * count + i];
                    var b = art.transition[next * count + i];
                    var t = rig[i + art.first];
                    t.SetLocalPositionAndRotation(
                        Vector3.Lerp(t.localPosition, Vector3.Lerp(a.position, b.position, weight), blend),
                        Quaternion.Slerp(t.localRotation, Quaternion.Slerp(a.rotation, b.rotation, weight), blend));
                }
                rig[art.scaleRoot].localScale = baseScale * Lerp(art.scale[row], art.scale[next], weight);
                var facing = view.Facing;
                var height = Lerp(art.clearance[row], art.clearance[next], weight) * facing.lossyScale.y;
                var pos = facing.position;
                pos.y = Lerp(pos.y, origin.y + height, blend);
                facing.position = pos;
                float f = clock - art.lead;
                if (!art.Flying)
                {
                    stage.Cue(MonsterCue.Branch, f, art.peak - 45, 2);
                    stage.Cue(MonsterCue.Growth, f, art.peak - 19, 6);
                    stage.Cue(MonsterCue.Fault, f, art.peak, 6);
                    stage.Cue(MonsterCue.Roots, f, art.peak + 38, 2);
                }

                if (camera && f >= 0)
                {
                    wind?.Present(camera, rig, gust, f, origin.y, 1, 0, art.Last - art.lead - 10);
                    if (earth != null && stage.player)
                        earth.Upheaval(camera, origin, stage.player.position - origin, f - art.peak);
                }
                if (art.Flying)
                {
                    stage.Cue(MonsterCue.Inhale, f, art.peak - 14, 22);
                    stage.Cue(MonsterCue.Gale, f, art.peak + 7, 8);
                    stage.Cue(MonsterCue.Ascend, f, art.peak + 8, 10);
                    stage.Cue(MonsterCue.RiseWing, f, art.peak + 65, 3);
                }

                dragonForm?.TransformPhase(clock);
                if (row == art.Last) Finish();
                clock += Time.deltaTime * art.rate;
            }
            else
            {
                // 다른 애니메이션이 골격을 다시 평가하더라도 배율은 항상 원본을 기준으로 한다.
                Transform root = rig[art.scaleRoot];
                float size = art.scale[art.Last];
                if (!art.Flying && !Striking && !view.Reacting && !view.IsGroggy)
                {
                    var pivot = view.Facing.position;
                    root.position = pivot + (root.position - pivot) * size;
                }
                dragonForm?.Animate(stage, unit, view, dragonFrame);
                if (art.Flying)
                {
                    var flight = stage.PatternBeat;
                    bool soaring = flight?.FlightMotion && flight.Actor == unit &&
                        flight.EclipseTime > 1.04f && flight.EclipseTime < flight.LastRay + .48f;
                    SpreadWings(fan || soaring);
                }
                root.localScale = baseScale * size;
                if (Striking)
                {
                    int frame = RoundToInt(art.Flying ? dragonFrame : treantFrame);
                    light = art.strikeLights[Clamp(frame, 0, art.strikeLights.Length - 1)];
                }
            }
            if (stage.PatternBeat is { FlightMotion: { } } eclipse && eclipse.Actor == unit)
                eclipse.LightEclipse(ref light);
            ApplySkin(row, light);
        }

        void ApplySkin(int row, BossPhaseAsset.LightSample sample)
        {
            int cursor = row * (art.weights.Length / art.scale.Length);
            for (int i = 0; i < skins.Length; i++)
            {
                var part = art.skins[i];
                for (int k = part.mesh.blendShapeCount - part.shapes; k < part.mesh.blendShapeCount; k++)
                    skins[i].SetBlendShapeWeight(k, art.weights[cursor++]);
            }
            foreach (var t in horns)
            {
                float size = art.weights[cursor++];
                if (t.gameObject.activeSelf != (size > .008f)) t.gameObject.SetActive(size > .008f);
                t.localScale = Vector3.one * size;
            }
            if (hornMaterial) hornMaterial.SetVector("_RidgeColor", sample.ridge);
            var skull = rig[art.head];
            var matrix = skull.worldToLocalMatrix;
            foreach (var mat in materials)
            {
                mat.SetVector("_CHACore", sample.core);
                mat.SetVector("_CHALight", sample.glow);
                mat.SetMatrix("_CHAHead", matrix);
                mat.SetVector("_CHAPhase", sample.phase);
                mat.SetVector("_CHAGain", sample.gain);
            }
            var n = rig[art.chest].position;
            var v = Vector3.ProjectOnPlane(skull.position - n, Vector3.up).normalized;
            torch.color = Color.Lerp(sample.core, sample.glow, .24f).gamma;
            torch.transform.position = art.Flying
                ? Vector3.Lerp(skull.position, n, .59f) + v * .46f - Vector3.up * .26f
                : n + v * .82f - Vector3.up * .1f;
            torch.intensity = sample.phase.x * (.25f + .82f * sample.gain.y + .56f * sample.phase.w);
        }

        void Finish()
        {
            Changing = false;
            wind?.Dispose();
            wind = null;
            earth?.Dispose();
            earth = null;
        }

        public void Dispose()
        {
            Finish();
            if (!Active)
            {
                dragonForm?.Release();
                return;
            }
            if (cast != null)
            {
                cast.motion = breath;
                cast.eventFrame = launch;
                cast.landFrame = landing;
            }
            if (groundArt && profile)
            {
                var local = profile.treantVfx;
                profile.treantVfx = groundArt;
                Object.Destroy(local.Find(MonsterActionKey.HeavyAttack).motion);
                Object.Destroy(local);
            }
            RestoreWings();
            if (rig[art.scaleRoot]) rig[art.scaleRoot].localScale = baseScale;
            for (int i = 0; i < skins.Length; i++)
            {
                if (!skins[i]) continue;
                skins[i].sharedMesh = original[i];
                skins[i].localBounds = bounds[i];
                skins[i].sharedMaterials = previous[i];
            }
            dragonForm?.Release();
            foreach (var t in horns) if (t) Object.Destroy(t.gameObject);
            foreach (var mat in materials) Object.Destroy(mat);
            if (hornMaterial) Object.Destroy(hornMaterial);
            if (torch) Object.Destroy(torch.gameObject);
            Active = false;
        }
    }
}
