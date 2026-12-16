using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace OZGL4.Monsters
{
    // 모든 빛 입자를 한 메시로 묶어 한 시전이 끝난 뒤에도 버퍼를 재사용한다.
    internal sealed class ChaSpellGlow
    {
        readonly Transform parent;
        readonly List<Vector3> vertices = new();
        readonly List<Vector2> uv = new();
        readonly List<Color32> colors = new();
        readonly List<int> triangles = new();
        GameObject root;
        Mesh mesh;
        Material material;
        Texture2D texture;
        Camera camera;
        Vector3 right, up;

        public ChaSpellGlow(Transform owner) => parent = owner;

        void Create()
        {
            const int width = 96;
            texture = new Texture2D(width, width, TextureFormat.RGBA32, false);
            for (int y = 0; y < width; y++)
                for (int x = 0; x < width; x++)
                {
                    var p = new Vector2(x - 47.5f, y - 47.5f) / 48;
                    texture.SetPixel(x, y, new Color(1, 1, 1, Mathf.Pow(Mathf.Max(0, 1-p.sqrMagnitude), 3)));
                }
            texture.Apply(false, true);
            root = new GameObject("CHA Spell Glow");
            root.transform.SetParent(parent, false);
            mesh = new Mesh { name = "CHA Spell Particles" };
            mesh.MarkDynamic();
            root.AddComponent<MeshFilter>().sharedMesh = mesh;
            material = new Material(Shader.Find("Sprites/Default")) { mainTexture = texture };
            root.AddComponent<MeshRenderer>().sharedMaterial = material;
        }

        public void Begin()
        {
            if (!root) Create();
            if (!camera) camera = Camera.main;
            right = camera ? camera.transform.right : Vector3.right;
            up = camera ? camera.transform.up : Vector3.up;
            vertices.Clear();
            uv.Clear();
            colors.Clear();
            triangles.Clear();
        }

        public void Dot(Vector3 pos, float size, Color color, float alpha)
        {
            if (size < .001f) return;
            var origin = root.transform.InverseTransformPoint(pos);
            var x = root.transform.InverseTransformVector(right * (size*.5f));
            var y = root.transform.InverseTransformVector(up * (size*.5f));
            int i = vertices.Count;
            vertices.Add(origin-x-y);
            vertices.Add(origin-x+y);
            vertices.Add(origin+x+y);
            vertices.Add(origin+x-y);
            uv.Add(Vector2.zero);
            uv.Add(Vector2.up);
            uv.Add(Vector2.one);
            uv.Add(Vector2.right);
            color.a = alpha;
            for (int j = 0; j < 4; j++) colors.Add(color);
            triangles.Add(i); triangles.Add(i+1); triangles.Add(i+2);
            triangles.Add(i); triangles.Add(i+2); triangles.Add(i+3);
        }

        public void Ball(Vector3 pos, float size, Color color)
        {
            Dot(pos, size*6, color, .39f);
            Dot(pos, size*3, color, .9f);
            Dot(pos, size*1.9f, Color.Lerp(color, Color.white, .4f), 1);
            Dot(pos, size, Color.white, 1);
        }

        public void Gather(Vector3 orb, Vector3 dir, float time, float power, Color color, FishmanHands hands)
        {
            var side = Vector3.Cross(Vector3.up, dir);
            if (hands != null)
                for (int h = 0; h < 2; h++)
                {
                    var palm = hands.Palm(h) + dir*.055f;
                    for (int j = 1; j < 12; j++)
                    {
                        float v = j/12f;
                        float pulse = .6f + .4f*Mathf.Cos(v*7-time*14);
                        Dot(Vector3.Lerp(palm,orb,v) + Vector3.up*Mathf.Sin(v*Mathf.PI)*.03f, .074f*power*pulse, color, .76f);
                    }
                }
            for (int j = 0; j < 14; j++)
            {
                float p = Mathf.Repeat(time*1.25f+j*.371f,1);
                float a = j*2.4f+time*3;
                var offset = side*Mathf.Cos(a) + Vector3.up*Mathf.Sin(a) + dir*.25f*Mathf.Sin(a*3);
                Dot(orb + offset*.49f*(1-p), .085f*power*Mathf.Sin(p*Mathf.PI), color, .84f);
            }
        }

        public void Burst(Vector3 pos, Vector3 dir, Color color, float hit, float rise, bool support)
        {
            var side = Vector3.Cross(Vector3.up, dir);
            Dot(pos, .95f*hit, color, .52f);
            for (int j = 0; j < 24; j++)
            {
                float a = j*2.4f;
                var offset = (side*Mathf.Sin(a)+dir*Mathf.Cos(a))*(.25f+.32f*Mathf.Sin(j*34f))
                    + Vector3.up*(.45f*Mathf.Cos(a*7)+(support ? .64f : 0));
                Dot(pos + offset*rise, .09f*hit, Color.Lerp(color, Color.white, .5f), .91f);
            }
        }

        public void Heal(Vector3 pos, Color color, float hit, float rise)
        {
            var center = pos + Vector3.up*(.52f+.56f*rise);
            var light = Color.Lerp(color, Color.white, .45f);
            for (int n = -5; n <= 5; n++)
            {
                Dot(center + up*n*.05f, .135f*hit, light, .98f);
                Dot(center + right*n*.05f, .135f*hit, light, .98f);
            }
        }

        public void Ring(Vector3 pos, Color color, float hit, float rise, bool healing)
        {
            var center = pos + Vector3.up*(rise*(healing ? .37f : .97f)-.77f);
            for (int j = 0; j < 70; j++)
            {
                float a = 2*Mathf.PI*j/70;
                Dot(center + new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a))*.56f, .15f*hit, color, .88f);
            }
        }

        public void EndFrame()
        {
            mesh.Clear();
            if (vertices.Count == 0) return;
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
        }

        public void Clear()
        {
            if (mesh) mesh.Clear();
        }

        public void Dispose()
        {
            if (root) Object.Destroy(root);
            if (material) Object.Destroy(material);
            if (texture) Object.Destroy(texture);
            if (mesh) Object.Destroy(mesh);
        }
    }
}
