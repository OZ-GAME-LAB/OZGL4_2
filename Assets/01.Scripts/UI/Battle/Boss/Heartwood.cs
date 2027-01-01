using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;
using static UnityEngine.Vector3;

namespace GameLab.UI
{
    // The gauntlet lives on the palms. The scars, stones and second strike stay on the terrain.
    internal sealed partial class Heartwood : System.IDisposable
    {
        readonly Camera camera;
        readonly Vector3 hero, home, across, away, toward, pit;
        readonly float[,] ground;
        const int Cells = 96;
        const float Extent = 12;
        readonly Batch wood, air;
        static readonly int Season = Shader.PropertyToID("_Season");
        static readonly int SapLight = Shader.PropertyToID("_SapLight");
        static readonly Color Honey = new(1.65f, .365f, .017f);
        static readonly Color Gold = new(2.69f, .938f, .116f);
        static readonly Color Mist = new(.114f, .971f, .756f);
        static readonly Color Spring = new(.18f, 2.17f, .918f);
        static readonly Color Heart = new(2.78f, 1.68f, .362f);
        static readonly Color Bark = new(.385f, .194f, .082f);
        static readonly Color Loam = new(.191f, .149f, .104f);
        float now;
        internal bool Ready => wood.material && air.material;

        internal Heartwood(Camera lens, Terrain floor, Vector3 player, Vector3 boss)
        {
            camera = lens;
            hero = player;
            home = boss;
            across = ProjectOnPlane(lens.transform.right, up).normalized;
            away = Cross(across, up);
            toward = ProjectOnPlane(boss - player, up).normalized;
            var data = floor.terrainData;
            var scale = data.size;
            var centre = player - floor.transform.position;
            ground = data.GetInterpolatedHeights((centre.x - Extent) / scale.x, (centre.z - Extent) / scale.z,
                Cells + 1, Cells + 1, 2 * Extent / (Cells * scale.x), 2 * Extent / (Cells * scale.z));
            for (int z = 0; z <= Cells; z++)
                for (int x = 0; x <= Cells; x++)
                    ground[z, x] += floor.transform.position.y;
            pit = Ground(hero + toward * .86f);

            wood = new Batch("Heartwood", 51200, true);
            air = new Batch("Sapstorm", 10752, false);
            if (!Ready) return;
            var surface = Resources.Load<Material>("GameLab/Boss/Carved");
            if (surface)
            {
                foreach (string slot in new[] { "_Bark", "_Cliff", "_BarkNormal", "_CliffNormal" })
                    if (surface.GetTexture(slot)) wood.material.SetTexture(slot, surface.GetTexture(slot));
            }
            var sheets = Resources.Load<Material>("GameLab/Boss/BernImpactSheets");
            if (sheets && sheets.GetTexture("_Dust") && sheets.GetTexture("_Fissure"))
            {
                air.material.SetTexture("_Dust", sheets.GetTexture("_Dust"));
                air.material.SetTexture("_Fissure", sheets.GetTexture("_Fissure"));
                air.material.SetFloat("_Atlas", 1);
                if (sheets.GetTexture("_Pyre") && sheets.GetTexture("_Cinder"))
                {
                    air.material.SetTexture("_Pyre", sheets.GetTexture("_Pyre"));
                    air.material.SetTexture("_Cinder", sheets.GetTexture("_Cinder"));
                    air.material.SetFloat("_Flow", 1);
                }
            }
            var trails = Resources.Load<Material>("GameLab/Boss/Tendrils");
            if (trails && trails.GetTexture("_Lace") && trails.GetTexture("_Thread"))
            {
                air.material.SetTexture("_Lace", trails.GetTexture("_Lace"));
                air.material.SetTexture("_Thread", trails.GetTexture("_Thread"));
                air.material.SetFloat("_Fibres", 1);
            }
        }

        public void Dispose()
        {
            wood.Dispose();
            air.Dispose();
        }

        Vector3 Ground(Vector3 p, float lift = 0)
        {
            float u = Clamp((p.x - hero.x + Extent) * (Cells / (2 * Extent)), 0, Cells - .001f);
            float v = Clamp((p.z - hero.z + Extent) * (Cells / (2 * Extent)), 0, Cells - .001f);
            int x = (int)u, z = (int)v;
            p.y = lift + Lerp(Lerp(ground[z,x], ground[z,x+1], u-x),
                Lerp(ground[z+1,x], ground[z+1,x+1], u-x),v-z);
            return p;
        }

        // Reuse both batches for the entire encounter. The material never touches the asset.
        sealed class Batch : System.IDisposable
        {
            internal readonly Material material;
            readonly Mesh mesh;
            readonly List<Vector3> points, normals;
            readonly List<Vector4> grain;
            readonly List<Color> tint;
            readonly List<int> indices;
            internal int Count => points.Count;

            internal Batch(string name, int count, bool solid)
            {
                var shader = Resources.Load<Shader>("GameLab/Boss/" + name);
                if (shader && shader.isSupported)
                    material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                mesh = new Mesh { name = "Treant • " + name, hideFlags = HideFlags.HideAndDontSave };
                mesh.MarkDynamic();
                points = new List<Vector3>(count);
                if (solid) normals = new List<Vector3>(count);
                grain = new List<Vector4>(count);
                tint = new List<Color>(count);
                indices = new List<int>(count * 5);
            }

            internal void Clear()
            {
                points.Clear();
                normals?.Clear();
                tint.Clear();
                grain.Clear();
                indices.Clear();
            }

            internal void Vertex(Vector3 p, Vector3 n, float x, float y, int kind, float key, Color c)
            {
                points.Add(p);
                normals?.Add(n);
                grain.Add(new Vector4(x, y, kind, key));
                tint.Add(c);
            }

            internal void Tri(int a, int b, int c)
            {
                indices.Add(a);
                indices.Add(b);
                indices.Add(c);
            }

            internal void Quad(int a, int b, int c, int d)
            {
                Tri(a, b, c);
                Tri(c, b, d);
            }

            internal void Draw(Camera eye, float time)
            {
                if (!material || indices.Count == 0) return;
                material.SetFloat(Season, time);
                mesh.Clear();
                mesh.SetVertices(points);
                if (normals != null) mesh.SetNormals(normals);
                mesh.SetUVs(0, grain);
                mesh.SetColors(tint);
                mesh.SetTriangles(indices, 0);
                var rp = new RenderParams(material) { camera = eye, shadowCastingMode = ShadowCastingMode.Off,
                    receiveShadows = false, lightProbeUsage = LightProbeUsage.Off };
                Graphics.RenderMesh(rp, mesh, 0, Matrix4x4.identity);
            }

            public void Dispose()
            {
                if (mesh) Object.Destroy(mesh);
                if (material) CoreUtils.Destroy(material);
            }
        }

        static Color Tint(Color c, float w) => new(c.r, c.g, c.b, w);
        static float S(float l, float r, float u) => SmoothStep(0, 1, InverseLerp(l, r, u));
        static float R(int seed)
        {
            // Independent of the battle's random stream.
            uint h = unchecked((uint)seed * 747796405u + 2891336453u);
            h = unchecked(((h >> (int)((h >> 28) + 4)) ^ h) * 277803737u);
            return ((h >> 22) ^ h) * (1f / 4294967296f);
        }
        static Vector3 Unit(Vector3 v, Vector3 fallback) => v.sqrMagnitude < .000001f ? fallback : v.normalized;
        Vector3 Radial(float a) => across * Cos(a) + away * Sin(a);

        void Sheet(Vector3 p, Vector3 u, Vector3 v, Color colour, float power, int kind, float t = 0)
        {
            if (power < .001f) return;
            int j = air.Count;
            var c = Tint(colour, power);
            air.Vertex(p-u-v, default, -1,-1,kind,t,c);
            air.Vertex(p+u-v, default,  1,-1,kind,t,c);
            air.Vertex(p-u+v, default, -1, 1,kind,t,c);
            air.Vertex(p+u+v, default,  1, 1,kind,t,c);
            air.Quad(j,j+1,j+2,j+3);
        }

        void Gleam(Vector3 at, float span, Color c, float alpha)
        {
            var tr = camera.transform;
            Sheet(at, tr.right * span, tr.up * span, c, alpha, 4, span);
        }

        // The ground glow follows the slopes. A vertical sprite at the base
        // of the caster would be cut horizontally by the terrain.
        void GroundGlow(Vector3 at, float span, Color colour, float alpha)
        {
            if (alpha<.004f || span<.024f) return;
            const int cells=6;
            for(int z=0;z<=cells;z++)
            {
                float v=2f*z/cells-1;
                for (int x=0;x<=cells;x++)
                {
                    float u=2f*x/cells-1;
                    var p=Ground(at+(across*u+away*v)*span,.041f);
                    int i=air.Count;
                    air.Vertex(p,default,u,v,10,0,Tint(colour,alpha));
                    if(z>0 && x>0)air.Quad(i-cells-2,i-cells-1,i-1,i);
                }
            }
        }

        void Streak(Vector3 a, Vector3 b, float width, Color c, float power)
        {
            var axis = (b - a) * .5f;
            Sheet((a+b)*.5f, axis, Unit(Cross(axis, camera.transform.forward), up) * width, c, power, 5);
        }

        void Smoke(Vector3 at, float size, float spin, float phase, Color c, float amount)
        {
            if (phase <= 0 || phase >= 1) return;
            var tr = camera.transform;
            var x = tr.right * Cos(spin) + tr.up * Sin(spin);
            var y = Cross(tr.forward, x);
            Sheet(at, x * size, y * (.87f * size), c, amount * S(0,.09f,phase) * S(1,.62f,phase), 3, phase);
        }

        void Shade(Vector3 at, float size, float power)
        {
            Sheet(Ground(at, .035f), across * size, away * (.78f * size), new Color(.002f,.005f,.003f), power, 0);
        }

        void Begin(float seconds)
        {
            now = seconds;
            wood.Clear();
            air.Clear();
        }

        void Submit(Vector3 at, float strength)
        {
            wood.material.SetVector(SapLight, new Vector4(at.x, at.y, at.z, strength));
            wood.Draw(camera, now);
            air.Draw(camera, now);
        }
    }
}
