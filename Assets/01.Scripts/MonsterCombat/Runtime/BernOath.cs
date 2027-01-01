using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;
using static UnityEngine.Object;

namespace OZGL4.Monsters
{
    // The armour borrows Bern's pose, including the secondary hand on the greatsword.
    // Only the combat resolver owns the hit. Nothing in this rig is a target or an actor.
    internal sealed partial class BernOath
    {
        const int Blade = (int)BernArm.Greatsword;
        readonly BernKnight knight;
        readonly Transform root, spectator, edge, tip;
        readonly Vector3 foot, axis, side;
        readonly MaterialPropertyBlock ink = new();
        readonly List<Material> dyes = new();
        readonly List<Renderer> plates = new();
        readonly Renderer greatsword, soul, wake;
        readonly bool helmet;
        readonly Light dawn, flash;
        static readonly int Source = Shader.PropertyToID("_OathSource");
        static readonly int Anchor = Shader.PropertyToID("_OathAnchor");
        static readonly int Refrain = Shader.PropertyToID("_Refrain");
        static readonly int Stage = Shader.PropertyToID("_OathStage");
        static readonly int Flame = Shader.PropertyToID("_Fade");
        static readonly int Sample = Shader.PropertyToID("_SampleTime");
        static readonly int Blaze = Shader.PropertyToID("_Heat");
        readonly Vector3 origin;
        readonly float giant;
        Vector3 splinter, contact;
        float time, apparition;
        bool spent, struck;
        internal float BrokenAt { get; private set; } = -1;
        internal float Night { get; private set; }
        internal float Recoil { get; private set; }
        float shockClock;

        static float Rise(float a, float b, float t) => SmoothStep(0, 1, InverseLerp(a, b, t));
        static float Gate(float a, float b, float c, float d, float t) => Rise(a,b,t) * (1 - Rise(c,d,t));

        GameObject Part(string label)
        {
            var part = new GameObject(label) { layer = knight.gameObject.layer };
            part.transform.SetParent(root, false);
            return part;
        }

        static void Configure(Renderer r, Material mat)
        {
            r.enabled = false;
            r.sharedMaterial = mat;
            r.receiveShadows = false;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        }

        Renderer Model(string label, Mesh mesh, Material material)
        {
            var part = Part(label);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = part.AddComponent<MeshRenderer>();
            Configure(renderer, material);
            return renderer;
        }

        Light Lamp(string label, Color tint, float range)
        {
            var lamp = Part(label).AddComponent<Light>();
            lamp.type = LightType.Point;
            lamp.shadows = LightShadows.None;
            lamp.color = tint;
            lamp.range = range;
            lamp.intensity = 0;
            lamp.enabled = false;
            return lamp;
        }

        Material Dye(Shader shader, string label)
        {
            var mat = new Material(shader) { name = label };
            if (mat.HasProperty("_Wisps")) mat.SetTexture("_Wisps",knight.heart.sharedMaterial.GetTexture("_Clouds"));
            dyes.Add(mat);
            return mat;
        }

        internal BernOath(BernKnight actor, Transform eye, Vector3 hero)
        {
            knight = actor;
            spectator = eye;
            root = new GameObject("Bern • Last oath").transform;
            root.SetParent(actor.transform, false);
            root.localScale = Vector3.one / actor.transform.lossyScale.y;
            foot = actor.transform.position;
            foot.y = hero.y;
            axis = Vector3.ProjectOnPlane(hero - foot, Vector3.up).normalized;
            side = Vector3.Cross(Vector3.up, axis);
            // Plant the echo behind the knight. Account for the off-centre blade
            // and the distance covered by Bern's leading foot in the contact pose.
            float size = actor.weapons[Blade].transform.lossyScale.y;
            giant = 2.813f;
            origin = hero - (axis * (2.291f * size + .47f) + side * (.166f * size)) * giant;
            edge = actor.weapons[Blade].transform;
            tip = actor.tips[Blade];
            var metal = Resources.Load<Shader>("GameLab/Boss/BernParagon");
            var materials = new Dictionary<(Material, bool),Material>();
            Material Echo(Material src, bool blade)
            {
                if (materials.TryGetValue((src,blade), out var copy)) return copy;
                copy = Dye(metal, "Oath • " + src.name);
                copy.SetTexture("_BaseMap", src.GetTexture("_BaseMap"));
                copy.SetTexture("_BumpMap", src.GetTexture("_BumpMap"));
                if (src.HasProperty("_MetallicGlossMap")) copy.SetTexture("_Steel",src.GetTexture("_MetallicGlossMap"));
                if (src.HasProperty("_OcclusionMap")) copy.SetTexture("_Wear",src.GetTexture("_OcclusionMap"));
                copy.SetFloat("_Blade", blade ? 1 : 0);
                if (blade) copy.renderQueue = 2013;
                materials.Add((src,blade),copy);
                return copy;
            }
            foreach (var skin in actor.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                bool visor = skin.sharedMesh && skin.sharedMesh.name.EndsWith("_Helm");
                if (!skin.sharedMesh || !skin.sharedMaterial ||
                    !visor && (!skin.enabled || !skin.gameObject.activeInHierarchy)) continue;
                helmet |= visor;
                var echo = Part("Memory • " + skin.name).AddComponent<SkinnedMeshRenderer>();
                echo.sharedMesh = skin.sharedMesh;
                echo.rootBone = skin.rootBone;
                echo.bones = skin.bones;
                echo.localBounds = new Bounds(Vector3.zero, Vector3.one * 26);
                Configure(echo, Echo(skin.sharedMaterial, false));
                if (skin.sharedMesh.subMeshCount > 1)
                {
                    var slots = skin.sharedMaterials;
                    for (int k=0;k<slots.Length;k++) slots[k] = Echo(slots[k],false);
                    echo.sharedMaterials = slots;
                }
                plates.Add(echo);
            }
            var blade = edge.GetComponent<MeshRenderer>();
            greatsword = Model("Bram • echo", blade.GetComponent<MeshFilter>().sharedMesh, Echo(blade.sharedMaterial, true));
            greatsword.localBounds = new Bounds(Vector3.zero, Vector3.one * 36);
            soul = Model("Eternal flame", actor.heart.GetComponent<MeshFilter>().sharedMesh, actor.heart.sharedMaterial);
            wake = Model("Eternal mantle", actor.shroud.GetComponent<MeshFilter>().sharedMesh, actor.shroud.sharedMaterial);
            dawn = Lamp("Brazier", new Color(.123f,.641f,1), 10.1f);
            flash = Lamp("Breach", new Color(.327f,.834f,1), 11.6f);
            PrepareField();
            BuildGate();
            LightChapel();
            Sew();
            Forge();
            LightVigil();
        }

        internal void Dispose(bool removeRoot = true)
        {
            if (removeRoot && root)
            {
                root.gameObject.SetActive(false);
                Destroy(root.gameObject);
            }
            foreach (var mat in dyes) Destroy(mat);
            ClearField();
            ReleaseChapel();
            Destroy(vanes);
            Destroy(ether);
            Destroy(cloth);
            Destroy(tracery);
            Destroy(shafts);
        }

        internal void Hide()
        {
            Night = Recoil = 0;
            if (root.gameObject.activeSelf) root.gameObject.SetActive(false);
        }

        internal void Shatter(Vector3 point)
        {
            if (spent || BrokenAt >= 0) return;
            splinter = point;
            BrokenAt = 0;
            spent = true;
            knight.Chapel?.Ring(.71f);
        }

        static void LightAt(Light l, Vector3 pos, float power)
        {
            if (l.enabled != (power > .01f)) l.enabled = power > .01f;
            l.transform.position = pos;
            l.intensity = power;
        }

        void Armour(float level, float heat, float split, float lift, float warning, float strike, float t)
        {
            bool lit = level > .002f;
            foreach (var m in plates) if (m.enabled != lit) m.enabled = lit;
            greatsword.enabled = lit && warning < .1f;
            soul.enabled = lit;
            if (!lit)
            {
                wake.enabled = false;
                return;
            }
            float scale = Lerp(giant, 1.462f, warning);
            Vector3 centre = Vector3.Lerp(origin, foot - axis*2.097f, warning);
            centre += Vector3.up * lift + contact * strike;
            Vector3 Enlarge(Vector3 p) => centre + (p - foot) * scale;
            ink.Clear();
            ink.SetVector(Source, new Vector4(foot.x, foot.y, foot.z, scale));
            ink.SetVector(Anchor, new Vector4(centre.x, centre.y, centre.z, level));
            ink.SetVector(Stage, new Vector4(time, heat, split, warning));
            ink.SetFloat(Refrain, warning > 0 ? -4 : t);
            foreach (var m in plates) m.SetPropertyBlock(ink);
            greatsword.transform.SetPositionAndRotation(edge.position, edge.rotation);
            greatsword.transform.localScale = edge.lossyScale;
            greatsword.SetPropertyBlock(ink);
            var flame = knight.fire;
            Vector3 crest = flame.position + (helmet ? Vector3.up*.173f - axis*.077f : Vector3.zero);
            soul.transform.SetPositionAndRotation(Enlarge(crest), flame.rotation);
            soul.transform.localScale = flame.lossyScale * (scale * ((helmet ? .669f : .939f) + .164f * heat));
            knight.heart.GetPropertyBlock(ink);
            ink.SetFloat(Sample, time);
            ink.SetFloat(Blaze, heat);
            ink.SetFloat(Flame, level * (1 - split) * (.652f-.415f*warning));
            soul.SetPropertyBlock(ink);
            var shroud = knight.shroud.transform;
            wake.transform.SetPositionAndRotation(Enlarge(shroud.position), shroud.rotation);
            wake.transform.localScale = shroud.lossyScale * scale;
            BernInk.Write(wake, ink, time, level * (.284f + .154f * heat) * (1 - split), heat, 0, 1, 0, .77f);
            BladeLight(Enlarge(edge.position), Enlarge(tip.position), level * (1 - split) * (1-warning), heat);
        }

        internal void Frame(float dt, float call, Vector4 allies, bool second, BernBlow move, BossCompanion arm,
            float t, bool final, bool blocked, Vector3 hero, float speed)
        {
            if (!root.gameObject.activeSelf) root.gameObject.SetActive(true);
            frameStep = dt;
            time += dt;
            float crack = BrokenAt;
            if (crack >= 0)
            {
                BrokenAt += dt;
                if (BrokenAt > 1.4f) BrokenAt = -1;
            }
            float muster = Gate(.012f,.246f,.64f,.993f,call);
            bool armed = allies[Blade] > .5f;
            bool aim = move == BernBlow.Aim && arm && arm.Role == BossAlly.Bram;
            if (final) spent = true;
            GateLight(final,t,Gate(-2,-.582f,.051f,.633f,t));
            float silence = final ? Gate(-3.02f,-2.03f,-.089f,.314f,t) : 0;
            bool hit = final && t >= 0;
            shockClock = hit ? shockClock + dt : 0;
            float kick = Max(0, shockClock-dt);
            float rattle = Max(0, kick - .209f);
            float echo = Sin(38.7f*rattle)*Exp(-9.39f*rattle);
            float jolt = Cos(kick*52.33f)*Exp(-11.37f*kick) + .521f*echo;
            Recoil = hit && kick < .68f ? (blocked ? .183f : 1)*jolt : 0;

            // The plate stays momentarily frozen. The pressure wave still propagates.
            aftershock = hit ? t + Min(.083f, Max(0, shockClock - t))*.714f : 0;
            // Keep ground motion independent of the next character's animation clock.
            // Use the battle pace for the tail. Blocking leaves the floor intact.
            if (hit && !blocked) groundAge = aftershock;
            else if (Settling)
            {
                groundAge += dt * speed;
                if (groundAge >= GroundEnd) groundAge = -1;
            }
            float upheaval = hit ? Exp(-aftershock * 3.62f) : 0;
            float snap = crack >= 0 ? Exp(-crack * 5f) : 0;
            Night = Max(muster, Max(silence, snap * .62f));
            apparition = MoveTowards(apparition, (aim || second) && armed && !spent ? 1 : 0, 2.6f * dt);
            float spectre = final ? Gate(-2.147f,-1.16f,.448f,1.211f,t) : 0;
            float split = crack < 0 ? 0 : Rise(.123f,1.037f,crack);
            float warning = !final || t < -2.43f ? 1 : 0;
            float reveal = warning > 0 ? .866f*apparition : spectre;
            if (crack >= 0) reveal = (.885f + .107f * snap) * (1 - .64f*split) * (1-Rise(.721f,1.08f,crack));
            var charge = final ? Gate(-1.8f,-.236f,.036f,.654f,t) : 0;
            float blaze = Max(snap, Max(upheaval, charge));
            if (final && t >= 0 && !struck)
            {
                struck = true;
                contact = hero + Vector3.up * .492f - (origin + (tip.position - foot) * giant);
                knight.Chapel?.Ring(blocked ? .62f : 1.52f);
            }
            if (!final || t < 0) contact = Vector3.zero;
            float settle = final ? 1 - Rise(.053f,.479f,t) : 0;
            float lift = warning > 0 ? -.287f : -1.96f * (1 - spectre) - .071f * silence;
            Armour(reveal, blaze, split, lift, warning, settle, t);
            if (final || flying)
            {
                var back = origin + Vector3.up * lift + contact * settle;
                shrine = back + (knight.chest.position-foot)*giant;
                Drape(shrine,spectre,t);
            }
            if (final || winged) Spread(shrine,final ? t : -10);
            float horizon = Max(muster, silence);
            LightAt(dawn, foot - axis * 1.47f + Vector3.up * 3.17f, 10 * horizon + 5 * reveal + 11 * charge);
            float force = blocked ? .3f : 1;
            var welcome = final ? Gate(-2.463f,-2.328f,-2.277f,-1.969f,t) : 0;
            if (welcome > 0)
            {
                dawn.color = Color.Lerp(new Color(.123f,.641f,1),new Color(.541f,.326f,1),welcome);
                LightAt(dawn,edge.position+Vector3.up*.45f,5+12*welcome);
            }
            else dawn.color = new Color(.143f,.376f,1);
            float flame = final && !blocked ? Gate(.023f,.137f,.468f,1.29f,aftershock) : 0;
            flash.color = Color.Lerp(new Color(.327f,.834f,1),new Color(.598f,.161f,1),flame);
            LightAt(flash, (crack >= 0 ? splinter : hero) + Vector3.up * 1.16f,
                75 * snap + force * 107 * upheaval + 133*flame);
            Expose(muster,final,t,force*upheaval,snap);
            Field(hero, call, allies, move, arm, t, final, blocked, reveal, crack, charge);
        }
    }
}
