using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace GameLab.UI
{
    // 전투 카메라에만 지난 자세를 그린다. 실제 캐릭터와 무기의 재질, 콜라이더는 건드리지 않는다.
    internal sealed class BattleAfterimage : ScriptableRenderPass
    {
        const int Capacity = 3;
        // 60fps 기준으로 한 장, 두 장 간격이었던 구간을 각각 15% 넓힌다.
        const double Spacing = 1.15;
        const float Opacity = .93f * .9f;
        const float LifetimeScale = .9f;
        const float MaxStep = 1.12f;
        // 제자리 공격은 60fps로 환산한 손 이동 거리(m)와 상체 회전각(도)을 기준으로 한다.
        const float CastHandStep = .052f;
        const float CastTurn = 6f;

        static readonly int Ink = Shader.PropertyToID("_Ink");
        static readonly int Spine = Shader.PropertyToID("_Spine");
        static readonly int Reach = Shader.PropertyToID("_Reach");
        static readonly int Drift = Shader.PropertyToID("_Drift");
        static readonly int Veil = Shader.PropertyToID("_Phase");
        static readonly int Vein = Shader.PropertyToID("_Vein");

        readonly struct Part
        {
            internal readonly SkinnedMeshRenderer skin;
            internal readonly bool upper, weapon;
            internal Part(SkinnedMeshRenderer value, bool isWeapon)
            {
                skin = value;
                string label = value.name;
                weapon = isWeapon;
                upper = !label.Contains("Face") && !label.Contains("Hair") && !label.Contains("Leg");
            }
        }

        readonly struct Piece
        {
            internal readonly Mesh mesh;
            internal readonly Matrix4x4 matrix;
            internal Piece(Mesh shape, Matrix4x4 world) { mesh = shape; matrix = world; }
        }

        sealed class Snapshot
        {
            internal readonly MaterialPropertyBlock character = new();
            internal readonly MaterialPropertyBlock weapon = new();
            internal readonly List<Piece> body = new(16);
            internal readonly List<Piece> blades = new(2);
            internal readonly Mesh[] baked;
            Mesh bow;
            internal Vector3 center;
            internal double at;
            internal float power;
            internal bool arms;

            internal Snapshot(int count)
            {
                baked = new Mesh[count];
                weapon.SetVector(Spine, new Vector4(0, 0, 0, 2));
            }

            internal void Release()
            {
                foreach (Mesh mesh in baked) if (mesh) CoreUtils.Destroy(mesh);
                if (bow) CoreUtils.Destroy(bow);
            }

            // 모험가는 시위와 몸체가 한 메시다. 뒤에 남은 활의 시위가 현재 손을 따라가지 않게 한다.
            internal void SampleBow(MeshFilter filter, List<Vector3> vertices)
            {
                var source = filter.sharedMesh;
                if (!source || !source.isReadable) return;
                if (!bow)
                {
                    bow = Object.Instantiate(source);
                    bow.hideFlags = HideFlags.HideAndDontSave;
                    bow.MarkDynamic();
                }
                source.GetVertices(vertices);
                bow.SetVertices(vertices);
                blades.Add(new Piece(bow, filter.transform.localToWorldMatrix));
            }

            internal void Sample(int index, Part part, bool knight)
            {
                var skin = part.skin;
                var mesh = baked[index];
                if (!mesh)
                {
                    mesh = baked[index] = new Mesh { name = "Battle pose", hideFlags = HideFlags.HideAndDontSave };
                    mesh.MarkDynamic();
                }
                skin.BakeMesh(mesh, false);
                var tr = skin.transform;
                // 기계기사 본체는 구운 정점에 리그의 0.01 배율이 이미 반영된다.
                var world = Matrix4x4.TRS(tr.position, tr.rotation, knight ? Vector3.one : tr.lossyScale);
                (part.weapon ? blades : body).Add(new Piece(mesh, world));
            }
        }

        readonly List<Part> parts = new(18);
        readonly Snapshot[] poses = new Snapshot[Capacity];
        readonly Material material;
        Mesh edge;
        readonly List<(MeshFilter mesh, MeshRenderer renderer)> weapons = new(2);
        Part spellbladeBow;
        MeshFilter adventurerBow;
        MeshRenderer bowRenderer;
        List<Vector3> bowVertices;
        Animator rig;
        Transform chest, hips, left, right;
        LuciaMagic rose;
        MonoBehaviour running;
        int hero, next, pending = -1, captured = -1;
        float bladeGain;
        bool drawn;
        Vector3 tint, previousRoot, previousLeft, previousRight;
        Quaternion previousChest;
        double now, last, remainder;

        internal BattleAfterimage()
        {
            var shader = Resources.Load<Shader>("BattleAfterimage");
            if (shader && shader.isSupported) material = CoreUtils.CreateEngineMaterial(shader);
            renderPassEvent = RenderPassEvent.BeforeRenderingTransparents;
        }

        internal void Release()
        {
            Unbind();
            CoreUtils.Destroy(material);
        }

        void Unbind()
        {
            Reset();
            for (int i = 0; i < poses.Length; i++)
            {
                poses[i]?.Release();
                poses[i] = null;
            }
            parts.Clear();
            if (edge) CoreUtils.Destroy(edge);
            edge = null;
            rose = null;
            weapons.Clear();
            spellbladeBow = default;
            adventurerBow = null;
            bowRenderer = null;
            bowVertices = null;
            rig = null;
            hero = 0;
        }

        void Reset()
        {
            pending = captured = -1;
            next = 0;
            last = -100;
            remainder = now = 0;
            running = null;
            drawn = false;
            foreach (var pose in poses) if (pose != null) pose.power = 0;
        }

        void Bind(PlayerAnimation actor, Animator model)
        {
            Unbind();
            rig = model;
            hero = actor.Adventurer;
            tint = hero switch
            {
                1 => new Vector3(1.08f, .458f, .091f),
                2 => new Vector3(.074f, .689f, .93f),
                3 => new Vector3(.133f, .46f, 1.10f),
                4 => new Vector3(1.015f, .235f, .736f),
                5 => new Vector3(1.115f, .087f, .032f),
                6 => new Vector3(.069f, .907f, .543f),
                _ => Vector3.zero
            };
            bladeGain = hero switch { 2 => 1.22f, 5 => 1.34f, 6 => 1.78f, 4 => 1.53f, _ => 1.70f };
            if (tint == Vector3.zero) return;
            chest = hips = left = right = null;
            if (actor.Clockwork) (chest, hips, left, right) = actor.Clockwork.TrailBones;
            else FindBones(model);
            if (!left || !right || !chest || !hips) return;
            foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (!skin.sharedMesh || skin.sharedMesh.vertexCount < 50 || !skin.rootBone ||
                    skin.name is "Fang_L" or "Fang_R" or "SK_LUCIA_BOW" or "RustOath038" or "FlatSilver" or "Weapon_SS_Sword") continue;
                // 등 뒤 혼천의는 별도 축으로 돌기 때문에 몸이나 검과 함께 복제하지 않는다.
                if (actor.Clockwork && skin.rootBone != hips) continue;
                parts.Add(new Part(skin, actor.Clockwork && skin.name == "Meridian"));
            }
            if (parts.Count == 0) return;
            if (actor.Lucia) rose = actor.Lucia.GetComponent<LuciaMagic>();
            if (hero is 4 or 6) edge = MakeEdge();
            else FindWeapons(actor);
            int count = parts.Count + (spellbladeBow.skin ? 1 : 0);
            for (int i = 0; i < poses.Length; i++) poses[i] = new Snapshot(count);
        }

        void FindBones(Animator model)
        {
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
            {
                switch (t.name)
                {
                    case "UpperChest": chest = t; break;
                    case "Hips": hips = t; break;
                    case "hand_L": left = t; break;
                    case "hand_R": right = t; break;
                }
                if (left && right && hips && chest) break;
            }
        }

        void FindWeapons(PlayerAnimation actor)
        {
            Transform sword = actor.Berserker ? actor.Berserker.blade : actor.Spellblade ? actor.Spellblade.sword : null;
            if (actor.Spellblade && actor.Spellblade.limbs) spellbladeBow = new Part(actor.Spellblade.limbs, true);
            if (hero == 1 && actor.TryGetComponent<PlayerWeaponVisual>(out var gear) && gear.HasLoadout)
            {
                sword = gear.Sword;
                adventurerBow = gear.Bow.GetComponentInChildren<MeshFilter>(true);
                if (adventurerBow && adventurerBow.TryGetComponent(out bowRenderer))
                    bowVertices = new List<Vector3>();
            }
            if (!sword) return;
            foreach (var mesh in sword.GetComponentsInChildren<MeshFilter>(true))
                if (mesh.TryGetComponent<MeshRenderer>(out var renderer)) weapons.Add((mesh, renderer));
        }

        // 마법검과 단검은 이펙트 자체를 복제하지 않고 실제 칼날 양 끝만 따른다.
        static Mesh MakeEdge()
        {
            var mesh = new Mesh { name = "Battle edge", hideFlags = HideFlags.HideAndDontSave };
            mesh.vertices = new Vector3[] {
                new(-.47f,0,0), new(0,.18f,0), new(.47f,0,0), new(0,-.18f,0),
                new(-.43f,0,.69f), new(0,.16f,.69f), new(.43f,0,.69f), new(0,-.16f,.69f), new(0,0,1)
            };
            mesh.triangles = new[] {
                0,1,2, 2,3,0, 0,4,5, 5,1,0, 1,5,6, 6,2,1, 2,6,7, 7,3,2, 3,7,4, 4,0,3,
                4,8,5, 5,8,6, 6,8,7, 7,8,4
            };
            mesh.RecalculateNormals();
            return mesh;
        }

        static bool Visible(Renderer r) => r && r.enabled && r.gameObject.activeInHierarchy && !r.forceRenderingOff;

        void Edge(Snapshot pose, Vector3 a, Vector3 b, Vector3 up, float width)
        {
            var axis = b - a;
            if (axis.sqrMagnitude < .0025f) return;
            if (Vector3.Cross(axis.normalized, up).sqrMagnitude < .0025f)
                up = Mathf.Abs(axis.normalized.y) > .9f ? Vector3.right : Vector3.up;
            pose.blades.Add(new Piece(edge, Matrix4x4.TRS(a, Quaternion.LookRotation(axis, up),
                new Vector3(width, width, axis.magnitude))));
        }

        void Weapon(Snapshot pose, AttackStyle style)
        {
            pose.blades.Clear();
            // 검기와 강타는 실제 대검을 쓴다. 투사체나 등에 멘 무기는 복제하지 않는다.
            if (style != AttackStyle.Melee && hero != 5)
            {
                if (style == AttackStyle.Ranged)
                {
                    if (Visible(spellbladeBow.skin) && spellbladeBow.skin.sharedMesh)
                        pose.Sample(parts.Count, spellbladeBow, false);
                    else if (adventurerBow && Visible(bowRenderer))
                        pose.SampleBow(adventurerBow, bowVertices);
                }
                return;
            }
            if (hero == 6)
            {
                AssassinEffects.BladeSegment(left, 0, out var l, out var lt);
                AssassinEffects.BladeSegment(right, 1, out var r, out var rt);
                Edge(pose, l, lt, left.up, .057f);
                Edge(pose, r, rt, right.up, .057f);
            }
            else if (rose)
            {
                if (rose.TryBladeSegment(out var a, out var b, out var up))
                    Edge(pose, a, b, up, .075f);
            }
            else
            {
                // 같은 장착점에 검과 도끼가 함께 있다. 잔상을 남기는 순간에 보이는 무기만 고른다.
                MeshFilter blade = null;
                int largest = 0;
                foreach (var (mesh, renderer) in weapons)
                {
                    if (!mesh || !Visible(renderer) || !mesh.sharedMesh || mesh.sharedMesh.vertexCount <= largest) continue;
                    largest = mesh.sharedMesh.vertexCount;
                    blade = mesh;
                }
                if (blade) pose.blades.Add(new Piece(blade.sharedMesh, blade.transform.localToWorldMatrix));
            }
        }

        internal void Draw(Camera view, PlayerAnimation actor, bool allowed)
        {
            var combo = actor ? actor.Combo : null;
            var model = actor ? actor.VisualAnimator : null;
            var knight = actor ? actor.Clockwork : null;
            // 복귀 첫 프레임에 남은 잔상까지 초기화한다.
            bool attacking = knight ? knight.Trail.active : combo && !combo.Returning;
            if (!allowed || !material || !model || !model.isActiveAndEnabled || !attacking)
            {
                if (pending >= 0 || captured >= 0) Reset();
                return;
            }
            if (model != rig || hero != actor.Adventurer) Bind(actor, model);
            if (parts.Count == 0 || !left || !right || !chest || !hips) return;
            MonoBehaviour source = knight ? knight : combo;
            if (running != source || captured < Time.frameCount - 1)
            {
                Reset();
                running = source;
            }
            pending = Time.frameCount;
            if (drawn) view.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(this);
        }

        float Disappearance(out bool visible)
        {
            visible = false;
            float veil = 0;
            foreach (var part in parts)
            {
                var skin = part.skin;
                if (!Visible(skin)) continue;
                visible |= skin.isVisible;
                if (hero is not (4 or 6)) continue;
                var mat = skin.sharedMaterial;
                if (mat && mat.HasProperty(Veil) && mat.HasProperty(Vein))
                    veil = Mathf.Max(veil, mat.GetFloat(Veil));
            }
            return veil;
        }

        // 직전 자세를 그린 뒤 버퍼를 재사용한다. 정지 자세나 히트스탑은 쌓지 않는다.
        internal void Capture()
        {
            if (pending != Time.frameCount || captured == pending || !running || !rig) return;
            float dt = Time.deltaTime * 60f;
            if (dt <= 0) return;
            now += dt;
            // 기계기사의 무기 전환에서는 루트가 이동해도 두 발은 제자리에 서 있다.
            var knight = running as ClockworkActor;
            Vector3 at = knight ? hips.position : rig.transform.position;
            Vector3 movement = at - previousRoot;
            if (knight) movement.y = 0;
            float distance = movement.magnitude;
            float veil = Disappearance(out bool visible);
            // 30fps·3배속 복귀는 한 프레임에 최대 3m를 이동한다. 불연속 이동은 남기지 않는다.
            float stepLimit = knight ? Mathf.Clamp(1.6f * dt, MaxStep, 3.2f) : MaxStep;
            if (captured >= 0 && distance < stepLimit && visible && dt <= 4)
            {
                float ls = (left.position - previousLeft - movement).magnitude;
                float rs = (right.position - previousRight - movement).magnitude;
                float swing = Mathf.Max(rs, ls) / dt;
                float spin = Quaternion.Angle(chest.rotation, previousChest) / dt;
                float speed = distance / dt;
                var combo = running as PlayerCombo;
                var trail = knight ? knight.Trail : default;
                int index = knight ? trail.cut : combo.Index;
                float age = knight ? trail.age : combo.SinceHit;
                float fadeAt = hero == 4 && index == 0 ? (combo.Travel - 1) / 27 : 0;
                var style = knight ? trail.style : combo.Style;
                if (style != AttackStyle.Melee)
                {
                    // 활을 당기거나 팔을 뻗는 구간과 발사 직후의 반동만 남긴다.
                    float release = knight ? trail.age : combo.SinceRelease;
                    float push = Mathf.Max(Mathf.InverseLerp(CastHandStep, .21f, swing), Mathf.InverseLerp(CastTurn, 19, spin));
                    if (release >= -18 && release <= 5 && veil < .12f && push > 0)
                        Stamp(at, movement, true, Mathf.Lerp(.151f, .215f, push), rs >= ls, 2, style);
                }
                else if (hero == 4 && fadeAt >= .182f && fadeAt < .288f && veil < .72f && now - last > 5)
                    Stamp(at, movement, false, .23f, false, 0);
                else if (hero != 4 && speed > .114f && veil < .42f)
                {
                    float push = Mathf.InverseLerp(.114f, .37f, speed);
                    float amount = Mathf.Lerp(.082f, .239f, Mathf.SmoothStep(0, 1, push));
                    if (knight && distance > MaxStep) amount *= MaxStep / distance;
                    Stamp(at, movement, false, amount, rs >= ls, speed > .60f ? 1 : 2);
                }
                else if (index >= 1 && age >= -9.5f && age < .25f && veil < .12f && (swing > .107f || spin > 11))
                {
                    float push = Mathf.Max(Mathf.InverseLerp(.107f, .30f, swing), Mathf.InverseLerp(11, 29, spin));
                    Stamp(at, movement, true, Mathf.Lerp(.165f, .235f, push), rs >= ls, swing > .37f ? 1 : 2);
                }
                Fade(at, veil);
            }
            else
            {
                // 순간이동 전후의 위치가 이어져 보이지 않게 한다.
                foreach (var pose in poses) pose.power = 0;
                drawn = false;
                last = -100;
                remainder = 0;
            }
            previousRoot = at;
            previousLeft = left.position;
            previousRight = right.position;
            previousChest = chest.rotation;
            captured = pending;
        }

        void Stamp(Vector3 at, Vector3 movement, bool arms, float amount, bool useRight, int interval, AttackStyle style = AttackStyle.Melee)
        {
            // 정수 프레임으로 반올림하면서 생긴 차이만 다음 장으로 넘긴다. 끊긴 구간은 새로 센다.
            double gap = now - last;
            double due = interval * Spacing;
            double halfStep = Time.deltaTime * 30.0;
            if (gap + remainder + halfStep < due) return;
            remainder = gap > due + 2 * halfStep || interval == 0
                ? 0 : System.Math.Max(-halfStep, System.Math.Min(halfStep, gap + remainder - due));
            last = now;
            var pose = poses[next];
            next = (next + 1) % Capacity;
            pose.at = now;
            pose.center = at;
            pose.power = amount;
            pose.arms = arms;
            Vector3 origin = (chest.position + hips.position) * .5f;
            pose.character.SetVector(Spine, new Vector4(origin.x, origin.y, origin.z, arms ? 1 : 0));
            pose.character.SetVector(Reach, useRight ? right.position : left.position);
            pose.character.SetVector(Drift, movement.normalized);
            pose.body.Clear();
            Weapon(pose, style);
            for (int i = 0; i < parts.Count; i++)
            {
                var part = parts[i];
                if ((arms && !part.upper) || !Visible(part.skin) || !part.skin.sharedMesh) continue;
                pose.Sample(i, part, hero == 2);
            }
        }

        void Fade(Vector3 at, float veil)
        {
            drawn = false;
            float reveal = hero == 6 ? 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.15f, .76f, veil)) : 1;
            foreach (var pose in poses)
            {
                if (pose.power <= 0) continue;
                float drift = Vector3.Distance(at, pose.center);
                float soft = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.49f, 1.82f, drift));
                float u = Mathf.Clamp01(1 - (float)(now - pose.at) / ((pose.arms ? 7.1f : 7.9f) * LifetimeScale));
                float weight = pose.power * soft * Mathf.Pow(u, 1.34f) * reveal;
                if (weight < .004f)
                {
                    pose.power = 0;
                    continue;
                }
                float steel = Mathf.Min(.392f, weight * bladeGain * (pose.arms ? 1 : .86f));
                pose.character.SetVector(Ink, new Vector4(tint.x, tint.y, tint.z, weight * Opacity));
                pose.weapon.SetVector(Ink, new Vector4(tint.x, tint.y, tint.z, steel * Opacity));
                drawn = true;
            }
        }

        sealed class DrawData { internal BattleAfterimage owner; }

        void DrawPieces(RasterGraphContext ctx, List<Piece> pieces, MaterialPropertyBlock properties)
        {
            foreach (var piece in pieces)
            {
                if (!piece.mesh) continue;
                for (int i = 0; i < piece.mesh.subMeshCount; i++)
                    ctx.cmd.DrawMesh(piece.mesh, piece.matrix, material, i, 0, properties);
            }
        }

        public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
        {
            if (!drawn || !material) return;
            var target = frame.Get<UniversalResourceData>();
            using var pass = graph.AddRasterRenderPass<DrawData>("Battle afterimages", out var data);
            data.owner = this;
            pass.SetRenderAttachment(target.activeColorTexture, 0, AccessFlags.ReadWrite);
            pass.SetRenderAttachmentDepth(target.activeDepthTexture, AccessFlags.Read);
            pass.SetRenderFunc(static (DrawData draw, RasterGraphContext ctx) =>
            {
                var owner = draw.owner;
                for (int i = 0; i < Capacity; i++)
                {
                    var pose = owner.poses[(owner.next + i) % Capacity];
                    if (pose.power <= 0) continue;
                    owner.DrawPieces(ctx, pose.body, pose.character);
                    owner.DrawPieces(ctx, pose.blades, pose.weapon);
                }
            });
        }
    }
}
