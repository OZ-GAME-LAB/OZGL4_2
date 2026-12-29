using UnityEngine;
using System;
using System.Collections.Generic;
using System.Linq;
using U = UnityEngine.Object;
using Art = OZGL4.Monsters.DragonTechnique;

namespace OZGL4.Monsters
{
    internal sealed class DragonLight : IDisposable
    {
        readonly List<Renderer> layers = new();
        readonly List<Material> mats = new();
        readonly Shader shader;
        public DragonLight(Shader shader, Transform actor, Texture grain = null)
        {
            this.shader = shader;
            foreach (var skin in actor.GetComponentsInChildren<SkinnedMeshRenderer>())
                // A sustained sheen may coexist with a cast. Never copy another light layer.
                if (skin.enabled && skin.sharedMesh && !skin.forceRenderingOff && skin.name != "Scale light")
                    Attach(skin, grain);
        }
        void Attach(SkinnedMeshRenderer model, Texture grain)
        {
            var o = new GameObject("Scale light");
            o.layer = model.gameObject.layer;
            o.transform.SetParent(model.transform, false);
            var copy = o.AddComponent<SkinnedMeshRenderer>();
            copy.sharedMesh = model.sharedMesh;
            copy.bones = model.bones;
            copy.rootBone = model.rootBone;
            copy.localBounds = model.localBounds;
            copy.updateWhenOffscreen = true;
            copy.enabled = false;
            copy.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            copy.receiveShadows = false;
            copy.sharedMaterials = model.sharedMaterials.Select(source =>
            {
                var m = new Material(shader);
                mats.Add(m);
                if (grain) m.SetTexture("_Grain", grain);
                else if (source)
                {
                    Texture skin = source.HasProperty("_BaseMap") ? source.GetTexture("_BaseMap") : source.mainTexture;
                    Texture n = source.HasProperty("_BumpMap") ? source.GetTexture("_BumpMap") : null;
                    if (skin)
                        m.SetTexture("_Skin", skin);
                    if (n)
                        m.SetTexture("_DetailN", n);
                }
                return m;
            }).ToArray();
            layers.Add(copy);
        }
        public static float Fade(float x, float a, float b) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, x));
        public void ApplyCrest(bool warm, float age, Vector3 chest, Vector3 axis)
        {
            float gain = Fade(age, warm ? -26 : -19, 1);
            float strength = Mathf.Lerp(warm ? 2.6f : 1.1f, warm ? .75f : .37f, Fade(age, 16, 55));
            float intensity = gain * strength * (1 - Fade(age, 63, 102));
            foreach (var layer in layers)
                if (layer) layer.enabled = intensity > .001f;
            if (intensity <= .001f) return;
            foreach (var m in mats)
            {
                m.SetFloat("_Warm", warm ? 1 : 0);
                m.SetFloat("_Frame", age);
                m.SetFloat("_Pulse", intensity * (warm ? .31f : .69f));
                m.SetVector("_Focus", chest);
                m.SetVector("_Axis", axis);
            }
        }

        public void Apply(DragonCast cast, float age, Vector3 body, Vector3 axis, Vector3 viewer)
        {
            var key = cast.kind;
            float kind = 0, gain = 1, rise = 13, hold = 7, tail = 28;
            if (cast.Strike)
            {
                gain = .47f;
                rise = 7;
                hold = 1;
                tail = 11;
            }
            else if (key == Art.Power)
                kind = 1;
            else if (key == Art.Reflect)
            {
                kind = 2;
                gain = 1.08f;
            }
            else if (key == Art.Heal)
            {
                kind = 4;
                rise = 6;
                hold = 8;
                tail = 27;
                gain = 1.04f;
            }
            else if (key is Art.Siphon or Art.Plunder)
            {
                gain = .43f;
                rise = 6;
                hold = 2;
                tail = 15;
            }
            float a = gain * Fade(age, -rise, 1) * Fade(age, tail, hold);
            Paint(cast, body, axis, viewer, a, Mathf.InverseLerp(-rise, tail, age), kind);
        }

        // Continue the original refraction on the animated scales without replaying the burst.
        internal void Sustain(DragonCast cast, Vector3 body, Vector3 axis, Vector3 viewer, float age, float hit)
        {
            float sweep = .5f + .45f * Mathf.Sin(age * 1.86f);
            float gain = Fade(age, 0, .34f) * (.84f + .084f * Mathf.Sin(4.1f * age)) + .62f * hit;
            Paint(cast, body, axis, viewer, gain, sweep, 5);
        }

        void Paint(DragonCast cast, Vector3 body, Vector3 axis, Vector3 viewer, float a, float phase, float kind)
        {
            bool lit = a > .004f;
            foreach (var r in layers)
                if (r) r.enabled = lit;
            if (!lit) return;
            var v = cast.surface;
            var size = cast.size;
            var tint = cast.tint;
            var warm = Color.Lerp(tint, Color.white, v == 2 ? .24f : .43f);
            foreach (var m in mats)
            {
                m.SetVector("_Pulse", new Vector4(a, v, phase, kind));
                m.SetVector("_OriginFX", new Vector4(body.x, body.y, body.z, size));
                m.SetVector("_AxisFX", axis);
                m.SetVector("_LookFX", viewer);
                m.SetVector("_LightColorFX", tint);
                m.SetVector("_CoreFX", warm);
            }
        }
        public void Dispose()
        {
            foreach (var r in layers)
            if (r)
            {
                r.enabled = false;
                U.Destroy(r.gameObject);
            }
            foreach (var m in mats)
                U.Destroy(m);
        }
    }
    internal sealed class DragonMist : IDisposable
    {
        readonly Mesh mesh; readonly GameObject go;
        readonly List<Vector3> xyz = new(); readonly List<Color> colors = new();
        readonly List<Vector4> uv = new(), extra = new(); readonly List<int> tris = new();
        public DragonMist(Transform parent, DragonVfx library)
        {
            go = new GameObject("Wing wash");
            go.transform.SetParent(parent, true);
            mesh = new Mesh();
            mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            var m = new Material(library.mist);
            m.SetTexture("_MainTex", library.smoke);
            mr.sharedMaterial = m;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }
        public void Dispose()
        {
            U.Destroy(mesh);
            U.Destroy(go.GetComponent<MeshRenderer>().sharedMaterial);
            U.Destroy(go);
        }
        public void ResetCloud()
        {
            go.SetActive(false);
            xyz.Clear();
            colors.Clear();
            uv.Clear();
            extra.Clear();
            tris.Clear();
        }
        public void Puff(Vector3 at, Vector3 horizontal, Vector3 vertical, float age, float seed, Color tint, float alpha)
        {
            if (age < 0 || age >= 1 || alpha < .005f)
                return;
            float time = age * 35 + seed * 9 + 3;
            int a = (int)time, b = a + 1, st = xyz.Count;
            for (int j = 0; j < 4; j++)
            {
                int u = j == 1 || j == 2 ? 1 : 0, v = j >= 2 ? 1 : 0;
                xyz.Add(at + horizontal * (u - .5f) + vertical * (v - .5f));
                uv.Add(new Vector4((a % 8 + u) * .125f, (7 - a / 8 + v) * .125f, (b % 8 + u) * .125f, (7 - b / 8 + v) * .125f));
                colors.Add(new Color(tint.r, tint.g, tint.b, alpha));
                extra.Add(new Vector4(3, time - a, u, v));
            }
            Quad(st);
        }
        void Quad(int st)
        {
            tris.Add(st);
            tris.Add(st + 1);
            tris.Add(st + 2);
            tris.Add(st);
            tris.Add(st + 2);
            tris.Add(st + 3);
        }
        public void CommitCloud()
        {
            if (xyz.Count == 0)
                return;
            mesh.Clear();
            mesh.SetVertices(xyz);
            mesh.SetColors(colors);
            mesh.SetUVs(0, uv);
            mesh.SetUVs(1, extra);
            mesh.SetTriangles(tris, 0);
            go.SetActive(true);
        }
        public void Draw(Vector3 at, float floor, float amp, float age, float size)
        {
            go.SetActive(amp > .004f);
            if (!go.activeSelf)
                return;
            xyz.Clear();
            colors.Clear();
            tris.Clear();
            uv.Clear();
            extra.Clear();
            at.y = floor + .051f;
            for (int i = 0; i < 9; i++)
            {
                float a = i * 2.4f + .09f * age;
                var outwards = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                var p = at + outwards * size * (.43f + (1.28f + .42f * Mathf.Sin(i)) * Mathf.Sqrt(age));
                var side = Vector3.Cross(outwards, Vector3.up) * size * (.95f + age * .82f);
                var up = (Vector3.up * (.25f + .4f * age) + outwards * .89f) * size;
                int st = xyz.Count;
                int tile = Mathf.Clamp((int)(age * 37) + 4 + i % 4, 0, 63);
                for (int j = 0; j < 4; j++)
                {
                    int u = j == 1 || j == 2 ? 1 : 0, v = j >= 2 ? 1 : 0;
                    xyz.Add(p + side * (u - .5f) + up * (v - .25f));
                    uv.Add(new Vector4((tile % 8 + u) * .125f, (7 - tile / 8 + v) * .125f, 0, 0));
                    colors.Add(new Color(.61f, .46f, .32f, .39f * amp));
                    extra.Add(new Vector4(3, 0, u, v));
                }
                Quad(st);
            }
            mesh.Clear();
            mesh.SetVertices(xyz);
            mesh.SetColors(colors);
            mesh.SetUVs(0, uv);
            mesh.SetUVs(1, extra);
            mesh.SetTriangles(tris, 0);
        }
    }
}
