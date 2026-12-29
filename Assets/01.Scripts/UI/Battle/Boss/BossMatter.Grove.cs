using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static UnityEngine.Vector3;

namespace GameLab.UI
{
    internal sealed partial class BossMatter
    {
        static Color Resin(float light) => new(.96f, .267f, .012f, light);
        static Color Moss(float k) => new(.14f + .28f * Noise(k), .31f + .37f * Noise(k + .9f), .038f, .49f);
        static Color Bark(float k, float heat = .53f) =>
            new(.177f + .087f * Noise(k + .1f), .066f + .052f * Noise(k), .019f, heat);

        static readonly int SapMask = Shader.PropertyToID("_CHAResin");
        SkinnedMeshRenderer trunk;
        MaterialPropertyBlock glaze;
        Vector4 resin, applied;
        BarkShard shard;
        bool readBark;

        void FindTimber(Transform model)
        {
            var skins = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            trunk = System.Array.Find(skins, r => r.enabled && r.sharedMesh && r.name == "Treant");
            if (!trunk) return;
            glaze = new MaterialPropertyBlock();
            var limb = trunk.sharedMaterial;
            if (!material || !limb) return;
            material.SetTexture("_Bast", limb.GetTexture("_BaseMap"));
            material.SetTexture("_BastNormal", limb.GetTexture("_BumpMap"));
        }

        // Commit once, after the HUD and cast cues have both had a chance to draw.
        // This renderer belongs to the encounter. Never change the source prefab material.
        void ApplySap(Vector4 value)
        {
            if (!trunk || value == applied) return;
            trunk.GetPropertyBlock(glaze);
            glaze.SetVector(SapMask, value);
            trunk.SetPropertyBlock(glaze);
            applied = value;
        }

        internal void Husk(int hits, float growth)
        {
            if (!trunk || hits >= 2 || growth <= .002f) return;
            resin = new Vector4(hits == 0 ? growth : 0, growth, now, hits);
        }

        // Use the shoulder's curved bark, including its original texture seam, ridges
        // and broken crest. Bake once so the loose piece cannot deform as the arm swings.
        sealed class BarkShard
        {
            // These vertices form one complete UV island on the Treant C upper limb.
            const int First = 2140, Last = 2511;
            const int Count = Last - First + 1;
            readonly Vector3[] slab = new Vector3[Count], outer = new Vector3[Count];
            readonly Vector2[] map = new Vector2[Count];
            readonly float[] split = new float[Count];
            readonly List<int> faces = new(1950);
            readonly List<int> outline = new(194);

            internal static BarkShard Cut(SkinnedMeshRenderer skin)
            {
                if (!skin || !skin.sharedMesh || skin.sharedMesh.vertexCount != 25617) return null;
                var sample = new Mesh { name = "Treant | Shoulder sample", hideFlags = HideFlags.HideAndDontSave };
                try
                {
                    skin.BakeMesh(sample);
                    var uv = sample.uv;
                    if (uv.Length <= Last ||
                        (uv[First] - new Vector2(.45259f,.26882f)).sqrMagnitude > .000004f ||
                        (uv[Last] - new Vector2(.45745f,.40795f)).sqrMagnitude > .000004f) return null;
                    var part = new BarkShard();
                    part.Read(sample.vertices, uv, sample.GetTriangles(0));
                    return part.faces.Count == 1950 ? part : null;
                }
                finally { Object.Destroy(sample); }
            }

            void Read(Vector3[] v, Vector2[] uv, int[] triangles)
            {
                // Landmarks on the two broken ends and across the broad side.
                var y = (v[2449] - v[2142]).normalized;
                var x = ProjectOnPlane(v[2356] - v[2264], y).normalized;
                var z = Cross(x, y);
                var pivot = zero;
                for (int i = First; i <= Last; i++) pivot += v[i];
                pivot /= Count;
                float length = 1.44f / Max(.001f, Distance(v[2142], v[2449]));
                for (int j = 0; j < Count; j++)
                {
                    var p = (v[First + j] - pivot) * length;
                    float height = Dot(p, y);
                    float flank = Dot(p, x);
                    float taper = SmoothStep(0, 1, InverseLerp(.07f, .73f, height));
                    float grain = Sin(flank * 23.7f + height * 1.67f);
                    // Keep the textured shoulder ridges, drawing out the broken tip.
                    slab[j] = new Vector3(flank * (1.07f - .37f * taper) + .093f * taper,
                        height * 1.086f + taper * (.119f + .113f * grain),
                        Dot(p, z) * .77f + .074f * taper);
                    map[j] = uv[First + j];
                }

                var edge = new HashSet<int>();
                void Edge(int a, int b)
                {
                    if (!edge.Remove(b * Count + a)) edge.Add(a * Count + b);
                }
                for (int i = 0; i < triangles.Length; i += 3)
                {
                    int a = triangles[i] - First, b = triangles[i+1] - First, c = triangles[i+2] - First;
                    if ((uint)a >= Count || (uint)b >= Count || (uint)c >= Count) continue;
                    faces.Add(a); faces.Add(b); faces.Add(c);
                    Edge(a,b); Edge(b,c); Edge(c,a);
                    var n = Cross(slab[b] - slab[a], slab[c] - slab[a]).normalized;
                    outer[a] += n;
                    outer[b] += n;
                    outer[c] += n;
                }
                foreach (int key in edge)
                {
                    int a = key / Count, b = key % Count;
                    split[a] = split[b] = 1;
                    outline.Add(a); outline.Add(b);
                }
                for (int j = 0; j < Count; j++) outer[j] = Unit(outer[j], forward);
            }

            internal void Draw(BossMatter owner, Vector3 center, Quaternion rotation, float size, float charge)
            {
                int start = owner.points.Count;
                // Close the silhouette with recessed heartwood, not a second painted face.
                for (int face = 0; face < 2; face++)
                for (int j = 0; j < Count; j++)
                {
                    var p = slab[j];
                    var n = outer[j];
                    float chip = split[j] * Noise(j * .814f);
                    if (face != 0)
                    {
                        p *= .89f;
                        p.z -= .136f + .051f * chip;
                        n = -n;
                    }
                    float pitch = .19f + .41f * chip + .43f * p.y;
                    float seep = SmoothStep(0, 1, InverseLerp(.22f, .86f, pitch));
                    var tint = new Color(.58f * face, seep, chip * (.36f + .64f * face), charge);
                    owner.Vertex(center + rotation * (p * size), rotation * n,
                        map[j].x, map[j].y, Surface.Bast, 0, tint);
                }
                for (int i = 0; i < faces.Count; i += 3)
                {
                    int a = start + faces[i], b = start + faces[i + 1], c = start + faces[i + 2];
                    owner.Tri(a,b,c);
                    owner.Tri(c + Count,b + Count,a + Count);
                }
                for (int i = 0; i < outline.Count; i += 2)
                {
                    int a = start + outline[i], b = start + outline[i + 1];
                    owner.Tri(a,b,b + Count);
                    owner.Tri(b + Count,a + Count,a);
                }
            }
        }

        internal void LooseBark(Vector3 center, Quaternion rotation, float size, float charge)
        {
            if (size < .004f) return;
            if (!readBark)
            {
                readBark = true;
                shard = BarkShard.Cut(trunk);
            }
            if (shard != null)
            {
                shard.Draw(this, center, rotation, size * 1.13f, charge);
                return;
            }
            // A replacement rig without the original UV layout can still throw a splinter.
            var axis = rotation * up * size;
            var span = rotation * right * size;
            Carve(center - axis * .63f, center + span * .35f, center + axis * .76f, span,
                .39f * size, .21f * size, Surface.Wood, 3, Bark(3, charge * .41f));
        }

        void Sprig(Vector3 at, Vector3 along, float k, float size)
        {
            for (int j = -1; j <= 1; j++)
            {
                var aim = Unit(along + up * .66f + Radial(k + j * 2.2f) * .97f, up);
                var tip = at + aim * ((.31f + .17f * Noise(k + j)) * size);
                Carve(at, Vector3.Lerp(at, tip, .49f) + up * .156f * size, tip, Radial(k + j),
                    .113f * size, .033f * size, Surface.Leaf, k + j, Moss(k + j), 4);
            }
        }

        Vector3 Tendril(Vector3 baseAt, float u, int side, out Vector3 radial, float tight)
        {
            float twist = u * (4.92f + .54f * side + tight * 2.42f);
            float angle = twist + .286f * Sin(7.7f * u + side) - .19f * side;
            angle += u * .068f * Sin(now * 2.19f + 3.2f * u + side);
            radial = Radial(angle) * side;
            float radius = 1.04f - .51f * u - .18f * Sin(PI * u)
                + .096f * Sin(u * 13 + side) + .054f * Sin(u * 23 - side);
            radius -= tight * (.11f + .097f * Sin(u * PI));
            float rise = Pow(Clamp01(u), 1.27f) * (1.37f + .217f * side + .53f * tight);
            float height = rise - .16f + .072f * Sin(angle * 1.81f) + .084f * Sin(u * 17 + side);
            return baseAt + radial * radius + up * height;
        }

        internal void Roots(Vector3 at, float growth, float tight = 0)
        {
            if (growth < .01f) return;
            var baseAt = Ground(at);
            for (int side = -1; side <= 1; side += 2)
            {
                float seed = 8.81f + side;
                var dye = Bark(seed, .54f);
                var last = Tendril(baseAt, -.01f, side, out _, tight);
                var axis = right;
                for (int j = 0; j <= 35; j++)
                {
                    float f = j / 35f;
                    float u = f * growth;
                    var p = Tendril(baseAt, u, side, out _, tight);
                    float taper = 1 - SmoothStep(0, 1, InverseLerp(.78f, 1, f));
                    float swell = .83f + .23f * Sin(u * 24 + seed) + .16f * Sin(u * 9 - seed);
                    float width = (.161f - .111f * f) * Sqrt(growth) * taper * swell;
                    Section(p, p - last, ref axis, width, width * .79f, f, Surface.Wood, seed, dye);
                    last = p;
                }

                var foot = Tendril(baseAt, .18f * growth, side, out _, tight);
                for (int j = 0; j < 6; ++j)
                {
                    float k = seed + j * 2.219f;
                    var dir = Radial(k);
                    var dirt = Ground(foot + dir * (.29f + .57f * Noise(k)));
                    float span = growth * (.11f + .082f * Noise(k + 2));
                    Carve(dirt - up * .14f, dirt + up * (1.56f * span), dirt + dir * (1.85f * span),
                        right, span, .81f * span, Surface.Stone, k, new Color(.074f,.057f,.022f,0), 4);
                    if (j % 2 == 0)
                        Carve(foot, Vector3.Lerp(foot, dirt, .61f) + up * (.37f * growth),
                            dirt - up * .096f, forward, .07f * growth, .055f * growth, Surface.Wood, k, dye);

                    // Each thorn opens where the vine has already grown past it.
                    float u = .21f + .133f * j + .043f * Noise(k);
                    float lifted = SmoothStep(0, 1, InverseLerp(u, u + .107f, growth));
                    if (lifted < .02f) continue;
                    var node = Tendril(baseAt, u, side, out var n, tight);
                    var prev = Tendril(baseAt, u - .09f, side, out _, tight);
                    var branch = Cross(n, up);
                    float len = lifted * (.59f + .52f * Noise(k + 3));
                    var bend = node + (n * .32f + branch * (.26f * side)) * len;
                    var tip = node + (n * .32f + up * (.164f + .41f * Noise(k))) * len;
                    Carve(prev, bend, tip, branch, .079f * len, .054f * len, Surface.Wood, k, dye);
                    float beat = .36f + .19f * Sin(now * 3.61f - j) + .57f * tight;
                    Strand(prev, bend + n * (.116f * len), tip, .019f * len, new Color(.82f,.77f,.192f,beat), k);
                    if (j == 2 || j == 5)
                        Sprig(tip, n, k, len * (.49f + tight * .17f));
                }
            }
        }

        internal void Upheaval(Vector3 center, Quaternion heading, float life)
        {
            if (life <= 0 || life >= 1) return;
            var eye = Unit(ProjectOnPlane(camera.transform.position - center, up), forward);
            for (int i = 0; i < 17; ++i)
            {
                float k = i * 2.39996f + 1.47f;
                float d = .86f + 1.37f * Noise(k);
                float age = (life - .093f * (d - .52f) - .034f * Noise(k - 4)) / .79f;
                if (age < 0 || age >= 1) continue;
                var dir = heading * Radial(k);
                var tangent = Cross(up, dir);
                float rise = SmoothStep(0, 1, age * 5);
                float fall = SmoothStep(0, 1, InverseLerp(.29f, .94f, age));
                float clear = 1 - .84f * SmoothStep(0, 1, InverseLerp(.26f, .89f, Dot(dir, eye)));
                float mass = (.51f + .75f * Noise(k + 13)) * clear;
                var baseAt = Ground(center + dir * d) - up * .17f;
                var crest = baseAt + (up + dir * .37f) * (mass * 1.22f * (rise - fall));
                float radius = (.221f + .19f * Noise(k - 7)) * (rise - fall) * clear;
                var outcrop = crest - (dir * .32f + up * .25f) * mass;
                var hot = new Color(.086f,.061f,.046f, .17f + .23f * (1 - age));
                Carve(baseAt - dir * .19f, outcrop, crest, tangent, radius, radius * .82f, Surface.Stone, k, hot, 4);
                if (i % 3 != 0) continue;
                var tip = crest + (up * .731f - dir * .41f) * mass * rise;
                var mid = outcrop + (up * .56f + dir * .463f) * mass;
                Carve(baseAt, mid, tip, tangent, radius * .59f, radius * .42f, Surface.Wood, k, Bark(k, 1.07f));
                Strand(baseAt, mid + dir * radius * .79f, tip, .092f * radius, Resin(1.41f), k);
            }
        }

        internal void Thicket(Vector3 at, Quaternion yaw, float age, float life)
        {
            for (int i = 0; i < 8; i++)
            {
                float k = i * 13.54f;
                float u = (age - i * .064f) / life;
                if (u <= 0 || u >= 1) continue;
                var d = yaw * new Vector3((i % 2 == 0 ? 1 : -1) * (.25f + .62f * Noise(k)), 0, -i * .23f);
                var p = Ground(at + d) - up * .11f;
                float s = SmoothStep(0, 1, Clamp01(u * 4)) * (1 - SmoothStep(0, 1, InverseLerp(.6f, 1, u)));
                var tip = p + (up * (1.23f + Noise(k + 3) * .86f) - d.normalized * .5f) * s;
                var bow = p + (up + d.normalized * .39f) * s;
                Carve(p, bow, tip, d, .232f * s, .195f * s, Surface.Wood, k, Bark(k, 1.2f), 7);
                Strand(p, bow + d.normalized * (.31f * s), tip, .037f * s, Resin(1.47f), k);
            }
        }

        internal void Leaves(Vector3 at, float gain)
        {
            if (gain < .02f) return;
            for (int i = 0; i < 27; i++)
            {
                float k = 2.38f * i;
                float u = Repeat(.39f * now + Noise(k), 1);
                float a = k + now * .86f + u;
                var n = Radial(a);
                var tangent = Radial(a + PI * .5f);
                float life = Sin(PI * u) * gain;
                var p = at + n * (2.55f + .64f * Sin(k + u * 4)) + up * (3.47f * u - 2.22f);
                Carve(p, p + up * .19f, p + tangent * (.44f * life), n + up * Sin(k + now * 6),
                    .096f * life, .027f * life, Surface.Leaf, k, Moss(k), 4);
            }
        }
    }
}
