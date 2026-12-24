using System;
using System.Collections.Generic;
using UnityEngine;
using U = UnityEngine.Object;

namespace OZGL4.Monsters
{
    // 소켓은 Blender에서 맞춘 자세 기준이다. 전투 판정용 루트에는 손대지 않는다.
    internal sealed class KnightWardrobe : IDisposable
    {
        readonly KnightRegalia data;
        readonly MonsterAppearance view;
        readonly MonsterSpeedProfile profile;
        readonly KnightCinder fire;
        readonly KnightMantle mantle;
        readonly List<(Transform part, Transform anchor, KnightRegalia.Piece bind)> pieces = new();
        readonly Dictionary<Material, Material> surfaces = new();
        readonly Transform hips, weapon;
        readonly Transform[] feet = new Transform[2];
        readonly Pose[] stance = new Pose[2];
        readonly Vector3[] kneePole = new Vector3[2];
        readonly Vector3[] centers = new Vector3[3];
        readonly Mesh cape;
        readonly Material blade;
        readonly Shader original;
        // 기준 리그에서 베이크한 미터 단위 변위.
        const float ReferenceScale = 1.089565f;
        readonly float scale;
        internal float Scale => scale;

        Vector3 pelvis, drift, startHips, startDrift;
        bool planted;
        DrawSlash slash;
        FlameTrail flame;
        WraithSeal seal;
        public KnightWardrobe(KnightRegalia set, MonsterAppearance model, float inheritedScale = 0)
        {
            data = set;
            view = model;
            scale = inheritedScale > 0 ? inheritedScale : Mathf.Abs(model.transform.lossyScale.x) * set.scale;
            var bones = model.Model.GetComponentsInChildren<Transform>(true);
            Transform Joint(string key) => Array.Find(bones, b => b.name == key);
            hips = Joint("pelvis");
            feet[0] = Joint("L_ankle");
            feet[1] = Joint("R_ankle");
            fire = new KnightCinder(view.Facing.parent, Joint("spine"), set);
            if (set.pieces == null || set.pieces.Length == 0)
                return;
            profile = model.GetComponent<MonsterSpeedProfile>();
            if (profile)
                profile.Bind(model);
            blade = profile ? profile.BladeMaterial : null;
            original = blade ? blade.shader : null;
            foreach (var skin in model.Model.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (!skin.enabled || !skin.sharedMaterial || skin.name == "Head")
                    continue;
                if (Array.IndexOf(set.hidden, skin.name) >= 0)
                {
                    skin.forceRenderingOff = true;
                    continue;
                }

                var material = Instance(skin.sharedMaterial);
                material.SetColor("_BaseColor", set.tint);
                if (material.HasProperty("_Metallic"))
                    material.SetFloat("_Metallic", .55f);
                if (material.HasProperty("_Smoothness"))
                    material.SetFloat("_Smoothness", Mathf.Min(.35f, material.GetFloat("_Smoothness")));
                skin.sharedMaterial = material;
            }

            foreach (var piece in set.pieces)
            {
                var socket = Joint(piece.socket);
                var node = new GameObject(piece.socket + " armor", typeof(MeshFilter), typeof(MeshRenderer)).transform;
                node.SetParent(view.Facing.parent, false);
                node.localScale = inheritedScale > 0 ? piece.scale * (scale / (set.scale * node.parent.lossyScale.x)) : piece.scale;
                var geometry = piece.mesh;
                if (piece.socket == "spine" && set.stride > 0)
                {
                    cape = geometry = U.Instantiate(piece.mesh);
                    cape.MarkDynamic();
                    mantle = new KnightMantle(cape, set);
                }

                node.GetComponent<MeshFilter>().sharedMesh = geometry;
                var layers = Array.ConvertAll(piece.materials, Instance);
                if (piece.socket == "R_weapon")
                {
                    weapon = socket;
                    if (blade)
                    {
                        Array.Resize(ref layers, layers.Length + 1);
                        layers[^1] = blade;
                    }
                }

                node.GetComponent<MeshRenderer>().sharedMaterials = layers;
                pieces.Add((node, socket, piece));
                node.SetPositionAndRotation(socket.TransformPoint(piece.point), socket.rotation * piece.rotation);
                if (socket == weapon && profile)
                    profile.SetTip(node.TransformPoint(set.bladeTip));
            }

            if (set.wake && blade)
                slash = new DrawSlash(set, profile);
            if (set.embers is { Length: > 0 } && blade)
                flame = new FlameTrail(set.embers);
        }

        Material Instance(Material source)
        {
            if (!surfaces.TryGetValue(source, out var copy))
                surfaces.Add(source, copy = new Material(source));
            return copy;
        }

        public void CaptureStance(bool repeating)
        {
            // 12/25 전찬우 · 연타 때 발과 골반 기준점은 유지하고 현재 반동에서 이어 간다.
            startHips = hips.position;
            startDrift = drift;
            if (repeating && planted) return;
            pelvis = startHips;
            // 12/25 전찬우 · 맞기 전 무릎 방향을 발과 함께 기억한다. AI 검토 시 역관절 수정 내용 공유
            for (int i = 0; i < feet.Length; i++)
            {
                var foot = feet[i];
                var knee = foot.parent;
                var hip = knee.parent;
                stance[i] = new Pose(foot.position, foot.rotation);
                var axis = foot.position - hip.position;
                var pole = Vector3.ProjectOnPlane(knee.position - hip.position, axis);
                var forward = view.Facing.forward;
                kneePole[i] = pole.sqrMagnitude > .0001f * axis.sqrMagnitude && Vector3.Dot(pole, forward) > 0
                    ? pole.normalized : forward;
            }
            planted = true;
        }

        public void Recoil(float f, float weight)
        {
            if (!planted)
                return;
            if (f < 0)
            {
                drift = Vector3.zero;
                planted = false;
                return;
            }

            float row = Mathf.Clamp01(f) * (data.recoil.Length - 1);
            int k = Mathf.Min((int)row, data.recoil.Length - 2);
            Vector3 Sample(Vector3[] keys) => Vector3.Lerp(keys[k], keys[k + 1], row - k) * (scale / ReferenceScale);
            var mix = Mathf.SmoothStep(0, 1, f / .014f) * (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.986f, 1, f)));
            var recoil = Vector3.Lerp(hips.position, pelvis + view.Facing.rotation * Sample(data.recoil), mix);
            hips.position = Vector3.Lerp(startHips, recoil, weight);
            for (int i = 0; i < 2; i++)
                MonsterFooting.Bend(feet[i], stance[i].position, stance[i].rotation, kneePole[i]);
            drift = Vector3.Lerp(startDrift, Sample(data.clothForce), weight);
        }

        public void Refresh(float fade, Vector4 root, Vector4 space, int frame, float time, float energy, ChaSpellGlow glow)
        {
            foreach (var item in pieces)
            {
                bool visible = fade < .996f;
                if (item.part.gameObject.activeSelf != visible)
                    item.part.gameObject.SetActive(visible);
                if (visible)
                    item.part.SetPositionAndRotation(item.anchor.TransformPoint(item.bind.point), item.anchor.rotation * item.bind.rotation);
            }

            foreach (var m in surfaces.Values)
            {
                if (!m.HasProperty("_Phase"))
                    continue;
                m.SetFloat("_Phase", fade);
                m.SetVector("_Root", root);
                m.SetVector("_VeilSpace", space);
            }

            mantle?.Move(frame, drift);
            fire.Show(view.Facing, glow, time, energy, scale);
        }

        public void Strike(int frame, bool landed, float fade)
        {
            if (!blade)
                return;
            if (flame != null)
            {
                blade.SetVector("_Hue", new Vector4(.84f, .158f, .024f, 1));
                flame.Draw(profile.Emitter, profile.SwordTip, fade > .085f ? 0 : blade.GetFloat("_Charge"), landed, frame);
            }

            if (slash != null)
            {
                if (blade.shader != data.coating)
                    blade.shader = data.coating;
                slash.Show(frame, weapon.TransformPoint(new Vector3(0, .482f, 0)), profile.SwordTip);
            }
        }

        public bool DrawSeal(ChaTierView stage, float frame)
        {
            if (!blade || data.seal is not { Length: > 0 })
                return false;
            var demo = stage.GetComponent<BattleDemo>();
            var units = demo.EncounterPreview?.ItemTarget;
            if (units == null || demo.Battle == null)
                return false;
            int mask = 0;
            foreach (var enemy in demo.Battle.Enemies)
            {
                int slot = enemy.Slot;
                if ((uint)slot >= centers.Length || !units.HasAllyPower(slot))
                    continue;
                var ally = demo.Stage.GetUnit(slot);
                if (!ally || ally.IsDead)
                    continue;
                var point = ally.transform.position;
                if (ally.TryGetComponent<KnightVeil>(out var knight))
                    point = knight.FootCenter();
                point.y = stage.GroundAt(point);
                centers[slot] = point;
                mask |= 1 << slot;
            }

            if (blade.shader != data.coating)
                blade.shader = data.coating;
            seal ??= new WraithSeal(data);
            var face = stage.player ? Vector3.ProjectOnPlane(stage.player.position - view.transform.position, Vector3.up).normalized : view.Facing.forward;
            seal.Draw(frame, mask, centers, Vector3.Cross(Vector3.up, face), face, profile);
            return true;
        }

        public Vector3 FootCenter()
        {
            var at = (feet[0].position + feet[1].position) * .5f;
            return at + view.Facing.forward * (.045f * scale);
        }

        public void Reset()
        {
            slash?.Hide();
            flame?.Hide();
            seal?.Hide();
            if (blade && original)
            {
                blade.shader = original;
                profile.SetBlade(0);
            }
        }

        public void Hide()
        {
            Reset();
            planted = false;
            drift = Vector3.zero;
            fire.Hide();
            foreach (var item in pieces)
                if (item.part)
                    item.part.gameObject.SetActive(false);
        }

        public void Dispose()
        {
            fire.Dispose();
            slash?.Dispose();
            flame?.Dispose();
            seal?.Dispose();
            foreach (var item in pieces)
                if (item.part)
                    U.Destroy(item.part.gameObject);
            foreach (var mat in surfaces.Values)
                U.Destroy(mat);
            if (cape)
                U.Destroy(cape);
        }
    }
}
