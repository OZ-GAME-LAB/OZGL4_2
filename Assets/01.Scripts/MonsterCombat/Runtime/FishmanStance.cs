using System.Collections.Generic;
using UnityEngine;

namespace OZGL4.Monsters
{
    // 부위 크기를 바꿔도 실제 발과 꼬리의 위치를 사용한다. 바닥 높이로 콜라이더를 옮기지 않는다.
    internal sealed class FishmanStance
    {
        readonly ChaTierView stage;
        readonly Transform pivot, hips, spine, left, right, tail;
        readonly MonsterEntrance entrance;
        readonly Transform[] joints;
        readonly float ratio, scale, start;
        readonly List<Vector3> vertices = new();
        FootMesh[] soles;
        readonly List<(SkinnedMeshRenderer part, int key, float rest, float guard)> inflation = new();
        float spread;
        Transform crest;
        Vector3 crestBase, crestScale;
        float crestRoot;
        static readonly int Tint = Shader.PropertyToID("_BaseColor");
        readonly List<(MeshRenderer part, int index, MaterialPropertyBlock original)> gear = new();

        // 작은 쿼터뷰에서 나뭇결과 무기 면이 지형에 묻힐 때 기존 재질의 노출만 조절한다.
        public void ExposeGear(Transform model, float stops)
        {
            if (stops == 0) return;
            var values = new MaterialPropertyBlock();
            float gain = Mathf.Pow(2, stops);
            foreach (var part in model.GetComponentsInChildren<MeshRenderer>())
            {
                if (!part.enabled || (part.name != "Handguard" && part.name != "Tool")) continue;
                var materials = part.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    var mat = materials[i];
                    if (!mat || !mat.HasProperty(Tint)) continue;
                    MaterialPropertyBlock original = null;
                    if (part.HasPropertyBlock())
                    {
                        original = new MaterialPropertyBlock();
                        part.GetPropertyBlock(original, i);
                    }
                    gear.Add((part, i, original));
                    part.GetPropertyBlock(values, i);
                    Color tint = mat.GetColor(Tint).linear;
                    values.SetColor(Tint, new Color(tint.r * gain, tint.g * gain, tint.b * gain, tint.a).gamma);
                    part.SetPropertyBlock(values, i);
                }
            }
        }

        public void ResetDisplay()
        {
            Spread(0);
            foreach (var (part, index, original) in gear)
                if (part) part.SetPropertyBlock(original, index);
            gear.Clear();
        }

        // 기본 체형은 그대로 두고, 방어 중에만 원본의 배와 연결된 옷, 목주머니와 가시를 펼친다.
        public void BindGuard(Transform model)
        {
            // 기존 산호 장식도 밑동을 축으로 천천히 세우고 눕힌다.
            foreach (var part in model.GetComponentsInChildren<MeshFilter>())
                if (part.name == "Reef coral" && part.sharedMesh)
                {
                    crest = part.transform;
                    crestBase = crest.localPosition;
                    crestScale = crest.localScale;
                    crestRoot = part.sharedMesh.bounds.min.y;
                    break;
                }
            foreach (var part in model.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (!part.enabled || !part.sharedMesh) continue;
                var mesh = part.sharedMesh;
                for (int i = 0; i < mesh.blendShapeCount; i++)
                {
                    var key = mesh.GetBlendShapeName(i);
                    float peak = key[(key.LastIndexOf('_') + 1)..] switch
                    {
                        "BellySizePlus" or "HeadSpikesPlus" or "ShoulderSpikesPlus" => 100,
                        "ArmSpikesPlus" or "ThroatSize" => 96,
                        "BellySizeMinus" or "HeadSpikesMinus" or "ShoulderSpikesMinus" or "ArmSpikesMinus" => 0,
                        _ => -1
                    };
                    float original = part.GetBlendShapeWeight(i);
                    if (peak >= 0 && original != peak) inflation.Add((part, i, original, peak));
                }
            }
        }

        public void Spread(float progress)
        {
            if (spread == progress) return;
            spread = progress;
            float weight = Mathf.SmoothStep(0, 1, progress);
            if (crest)
            {
                var s = crestScale;
                s.y *= 1 + .25f * weight;
                crest.localScale = s;
                crest.localPosition = crestBase + crest.localRotation * Vector3.up * ((crestScale.y - s.y) * crestRoot);
            }
            foreach (var (part, key, rest, guard) in inflation)
                if (part) part.SetBlendShapeWeight(key, Mathf.Lerp(rest, guard, weight));
        }

        sealed class FootMesh
        {
            public readonly SkinnedMeshRenderer skin;
            public readonly List<int> left = new(), right = new(), tail = new();

            public FootMesh(SkinnedMeshRenderer skin, Transform l, Transform r, Transform t)
            {
                this.skin = skin;
                var bones = skin.bones;
                var regions = new List<int>[bones.Length];
                for (int i = 0; i < bones.Length; i++)
                {
                    var bone = bones[i];
                    if (!bone) continue;
                    if (bone.IsChildOf(l)) regions[i] = left;
                    else if (bone.IsChildOf(r)) regions[i] = right;
                    else if (t && bone.IsChildOf(t)) regions[i] = tail;
                }
                var weights = skin.sharedMesh.boneWeights;
                for (int i = 0; i < weights.Length; i++)
                    regions[weights[i].boneIndex0]?.Add(i);
            }
        }

        internal FishmanStance(ChaTierView stage, MonsterAppearance view, int slot)
        {
            this.stage = stage;
            pivot = view.Facing;
            var model = view.Model.transform;
            if (!view.TryGetComponent<MonsterSpeedProfile>(out var profile)) return;
            entrance = profile.entrance;
            if (!entrance) return;
            joints = entrance.Bind(model);
            if (joints == null) return;
            hips = joints[0];
            foreach (var bone in joints)
            {
                switch (bone.name)
                {
                    case "LeftFoot": left = bone; break;
                    case "RightFoot": right = bone; break;
                    case "Tail_base": tail = bone; break;
                    case "Spine1": spine = bone; break;
                }
            }
            scale = Mathf.Abs(model.lossyScale.y);
            ratio = scale / entrance.modelScale;
            start = Time.time - slot * .47f;
        }

        // 등장 끝에서 쓰던 손, 발, 골반을 다음 행동의 기준으로 유지한다.
        void Stand(float weight)
        {
            if (weight <= 0) return;
            int last = entrance.samples.Length - 1;
            Vector3 origin = pivot.position - pivot.rotation * (entrance.samples[last].offset * ratio);
            entrance.SamplePose(joints, pivot, origin, ratio, last, weight, out _, out _);
            float phase = (Time.time - start) * 2.35f;
            if (spine) spine.localRotation *= Quaternion.Euler(1.6f * Mathf.Sin(phase) * weight, 0, 0);
            if (tail) tail.localRotation *= Quaternion.Euler(0, 4f * Mathf.Sin(phase * .73f) * weight, 0);
        }

        float Lowest(List<int> indices, Matrix4x4 matrix, ref Vector3 point)
        {
            int index = -1;
            float min = float.PositiveInfinity;
            var row = matrix.GetRow(1);
            foreach (int i in indices)
            {
                var v = vertices[i];
                float y = row.x * v.x + row.y * v.y + row.z * v.z + row.w;
                if (y < min) { index = i; min = y; }
            }
            if (index >= 0) point = matrix.MultiplyPoint3x4(vertices[index]);
            return min;
        }

        internal bool Place(SkinnedMeshRenderer[] skins, Mesh sample, Vector3 offset,
            float idle, MonsterFooting.ActionIK feet, Vector3 load, float lean, Transform released)
        {
            if (!left || !right || skins == null || skins.Length == 0) return false;
            if (soles == null)
            {
                foreach (var skin in skins)
                    if (!skin || !skin.sharedMesh || !skin.sharedMesh.isReadable) return false;
                soles = new FootMesh[skins.Length];
                for (int i = 0; i < skins.Length; i++) soles[i] = new FootMesh(skins[i], left, right, tail);
            }

            Stand(idle);
            if (load.sqrMagnitude > 0f || lean != 0)
            {
                // 상체에만 출발과 제동의 무게를 싣고, 디딘 발 및 적중 시각은 그대로 둔다.
                // 이미 떠난 투사체가 던진 팔의 반동을 따라가지 않게 한다.
                var position = released ? released.position : Vector3.zero;
                var rotation = released ? released.rotation : Quaternion.identity;
                var l = left.position;
                var r = right.position;
                hips.position += pivot.rotation * (load * scale);
                MonsterFooting.Bend(left, l, left.rotation);
                MonsterFooting.Bend(right, r, right.rotation);
                if (spine) spine.rotation = Quaternion.AngleAxis(lean, pivot.right) * spine.rotation;
                if (released) released.SetPositionAndRotation(position, rotation);
            }
            feet?.Apply(Time.deltaTime, offset);

            float a = float.PositiveInfinity, b = float.PositiveInfinity, tip = float.PositiveInfinity;
            Vector3 low = default, pt = default;
            foreach (var sole in soles)
            {
                var skin = sole.skin;
                if (!skin || !skin.enabled || !skin.gameObject.activeInHierarchy) continue;
                // 발과 발톱의 원본 배율을 풀어 메시 공간에서 읽고, 월드 변환은 한 번만 적용한다.
                skin.BakeMesh(sample, true);
                sample.GetVertices(vertices);
                var matrix = skin.transform.localToWorldMatrix;
                a = Mathf.Min(a, Lowest(sole.left, matrix, ref pt));
                b = Mathf.Min(b, Lowest(sole.right, matrix, ref pt));
                float y = Lowest(sole.tail, matrix, ref pt);
                if (y < tip) { tip = y; low = pt; }
            }
            if (!float.IsFinite(a) || !float.IsFinite(b)) return false;
            a += offset.y - stage.GroundAt(left.position + offset);
            b += offset.y - stage.GroundAt(right.position + offset);
            float lift = -Mathf.Min(a, b);
            pivot.position += Vector3.up * lift;

            // 작은 지형차는 두 발로 맞추고, 보폭을 내는 발은 공중에서 끌어내리지 않는다.
            float gap = Mathf.Abs(a - b);
            float pin = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.043f, .11f, gap / scale));
            if (gap > .0001f && pin > 0)
            {
                Transform foot = a > b ? left : right;
                MonsterFooting.Bend(foot, foot.position - Vector3.up * (gap * pin), foot.rotation);
            }

            if (tail && float.IsFinite(tip))
            {
                low.y += lift;
                float clear = low.y + offset.y - stage.GroundAt(low + offset);
                // When the tip rises, a neighboring tail segment can become the lowest point.
                float needed = scale * .018f - clear + Mathf.Clamp(-clear * .2f, 0, scale * .042f);
                if (needed > 0)
                {
                    var arm = low - tail.position;
                    float length = Mathf.Max(.0001f, arm.magnitude);
                    float angle = Mathf.Asin(Mathf.Clamp((arm.y + needed) / length, -1, 1))
                                - Mathf.Asin(Mathf.Clamp(arm.y / length, -1, 1));
                    tail.rotation = Quaternion.AngleAxis(angle * Mathf.Rad2Deg,
                        Vector3.Cross(arm, Vector3.up).normalized) * tail.rotation;
                }
            }
            return true;
        }
    }
}

