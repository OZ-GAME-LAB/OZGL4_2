using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace OZGL4.Monsters
{
    // 물보라, 기사 등장 입자, 착지 먼지. 한 개체당 면과 빛을 각각 하나의 메시로 모은다.
    internal sealed class MonsterEntranceEffects : System.IDisposable
    {
        static readonly Vector3 up = Vector3.up;
        readonly GameObject root;
        readonly ChaSpellGlow glow;
        readonly Material material;
        readonly Mesh mesh = new() { name = "Entrance particles" };
        readonly List<Vector3> points = new();
        readonly List<Vector2> uv = new();
        readonly List<int> tri = new();
        readonly List<Color32> paint = new();
        readonly Vector3 origin, fw, side;
        readonly float scale, galeDust;
        readonly Camera camera;
        Vector3 lens;

        internal MonsterEntranceEffects(Shader shader, Vector3 home, Vector3 forward, float size, float galeDust)
        {
            origin = home;
            scale = size;
            this.galeDust = galeDust;
            fw = forward;
            side = Vector3.Cross(up, fw);
            camera = Camera.main;
            root = new GameObject("Monster entrance");
            root.transform.position = origin;
            root.transform.localScale = Vector3.one * scale;
            glow = new ChaSpellGlow(root.transform);
            mesh.MarkDynamic();
            root.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = root.AddComponent<MeshRenderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            material = new Material(shader) { mainTexture = Texture2D.whiteTexture, renderQueue = 2998 };
            r.sharedMaterial = material;
        }

        internal void Draw(MonsterEntrance.Style style, float frame, float power)
        {
            lens = camera ? camera.transform.forward : Vector3.forward;
            points.Clear();
            uv.Clear();
            tri.Clear();
            paint.Clear();
            glow.Begin();
            switch (style)
            {
                case MonsterEntrance.Style.Tide:
                    Water(frame);
                    break;
                case MonsterEntrance.Style.Seal:
                    KnightSparks(frame, power);
                    break;
                case MonsterEntrance.Style.Gale:
                    Gale(frame);
                    break;
            }
            mesh.Clear();
            if (points.Count > 0)
            {
                mesh.SetVertices(points);
                mesh.SetUVs(0, uv);
                mesh.SetColors(paint);
                mesh.SetTriangles(tri, 0);
            }
            glow.EndFrame();
        }

        public void Dispose()
        {
            if (root)
                root.SetActive(false);
            glow.Dispose();
            Object.Destroy(root);
            Object.Destroy(mesh);
            Object.Destroy(material);
        }

        void Dot(Vector3 at, float width, Color color, float alpha) =>
            glow.Dot(origin + at * scale, width * scale, color, alpha);

        static float Scatter(int i) => Mathf.Repeat(Mathf.Sin(2.9162f * i + 5.025f) * 5647f, 1);
        static float Ease(float a, float b, float f) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, f));
        static float Pulse(float a, float b, float c, float d, float t) => Ease(a, b, t) * (1 - Ease(c, d, t));
        static Vector3 Radial(float a) => new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
        static readonly Color ice = new Color(.33f, .83f, 1), foam = new Color(.74f, 1, 1), violet = new Color(.68f, .56f, 1), dust = new Color(.74f, .53f, .32f);
        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color col, float opacity, float fade = 1)
        {
            if (opacity <= .002f)
                return;
            int i = points.Count;
            points.Add(a);
            points.Add(b);
            points.Add(c);
            points.Add(d);
            for (int j = 0; j < 4; j++)
            {
                uv.Add(Vector2.one * .5f);
                col.a = opacity * (j < 2 ? 1 : fade);
                paint.Add(col);
            }
            tri.Add(i);
            tri.Add(i + 1);
            tri.Add(i + 2);
            tri.Add(i);
            tri.Add(i + 2);
            tri.Add(i + 3);
        }
        void Line(Vector3 a, Vector3 b, float w, Color c, float opacity)
        {
            var axis = Vector3.Cross(b - a, lens).normalized * w;
            Quad(a + axis, a - axis, b - axis * .25f, b + axis * .25f, c, opacity, .25f);
        }
        void Arc(Vector3 at, float a, float span, float radius, float width, Color col, float alpha, float wave = 0, int count = 64)
        {
            for (int i = 0; i < count; i++)
            {
                float w = a + i * span / count, e = w + span / count;
                float r = radius + wave * Mathf.Sin(w * 8.0f + a), r2 = radius + wave * Mathf.Sin(e * 8.0f + a);
                Quad(at + Radial(w) * r, at + Radial(e) * r2, at + Radial(e) * (r2 + width), at + Radial(w) * (r + width), col, alpha, .42f);
            }
        }
        static float RandomUnit(int n) => Mathf.Repeat(Mathf.Sin(n * 1.73f + 7.44f) * 8687.61f, 1);

        void Water(float frame)
        {
            // Split the spray between the two feet. Uniform angular spacing looks
            // like a ring of lights at the exact point the second foot lands.
            for(int i=0;i<90;i++){
                bool first=i<54;
                float a=RandomUnit(i),b=RandomUnit(41+i),c=RandomUnit(115+i);
                bool leading=(i%5)<3;
                float lateral=leading?1:-1;
                float progress=(frame-(first?12:40)-(leading?0:2)-5.6f*a)/(12+18*b);
                if(progress<=0||progress>=1)continue;
                var offset=fw*((first?-1.14f:0)+(leading?.17f:0)+.11f*(a-.5f))+side*(lateral*(.09f+.12f*c));
                var drift=side*(lateral*(.18f+.83f*c))+fw*((first?-.32f:.18f)+.76f*(RandomUnit(287+i)-.5f));
                float height=(first?.89f:.48f)*(.2f+.8f*b*b)*(leading?1:.73f);
                Vector3 Sample(float t)=>offset+drift*t+Vector3.up*(.025f+4*t*(1-t)*height);
                float alpha=Mathf.Clamp01(progress*8)*Mathf.Clamp01((1-progress)*3);
                Color tint=Color.Lerp(new Color(.29f,.72f,.8f),new Color(.88f,1,1),a);
                var head=Sample(progress);
                var tail=Sample(Mathf.Max(0,progress-.036f-.054f*a));
                Line(head,tail,.004f+c*.009f,tint,.84f*alpha);
                float radius=.025f+a*.046f;
                Dot(head,radius,tint,.96f*alpha);
                if(i%3==0)Dot(tail,radius*2.8f,new Color(.3f,.81f,.82f),.23f*alpha);
            }
        }

        void KnightSparks(float f, float power)
        {
            if (power <= .001f) return;
            var at = up * .022f;
            for (int j = 0; j < 44; j++)
            {
                float t = Mathf.Repeat(f * .011f * (.64f + Scatter(j)) + Scatter(72 + j), 1);
                var axis = Radial(j * 2.4f - f * .016f);
                var spot = at + axis * (.73f - .43f * t + .17f * Scatter(j * 2 + 7)) + up * (t * (.84f + Scatter(j + 60)));
                float o = power * Pulse(0, .18f, .58f, 1, t);
                Line(spot, spot - up * (.035f + Scatter(j + 20) * .16f), .006f, ice, .7f * o);
                Dot(spot, .059f, foam, o * .72f);
                if (j % 3 == 0)
                    Dot(spot, .52f, violet, .16f * o);
            }
            for (int j = 0; j < 13; j++)
            {
                float a = j * 2.4f + f * .02f;
                Dot(at + Radial(a) * (.34f + .4f * Scatter(j)) + up * (.12f + Scatter(j + 20) * .33f), .92f, new Color(.24f, .16f, .46f), power * .27f);
            }
        }
        void Gale(float f)
        {
            if (f < 29 || f > 116)
                return;
            float spread = Mathf.SmoothStep(1, 1.33f, Mathf.InverseLerp(57, 85, f));
            root.transform.localScale = new Vector3(spread, 1.04f, spread) * scale;
            var at = up * .019f;
            for (int j = 0; j < 112; j++)
            {
                bool big = j < 42;
                float a = j * 2.4f;
                var dir = Radial(a);
                float h = Scatter(j + 23), stretch = Scatter(2 * j + 41);
                float t = (f - (big ? 61 : 58) - Scatter(92 + j) * (big ? 9 : 14)) / (21 + h * 19);
                if (t < 0 || t > 1)
                    continue;
                float curve = 1 - (1 - t) * (1 - t);
                var pos = at + dir * (.17f + curve * (.62f + stretch * 1.02f)) + up * (.068f + Mathf.Sin(t * Mathf.PI) * (.09f + .35f * h));
                float w = Pulse(0, .16f, .45f, 1, t) * galeDust;
                if (big)
                {
                    Dot(pos, .52f + .76f * t, dust, .275f * w);
                    Dot(pos + up * .16f, .31f + .67f * t, new Color(.89f, .74f, .49f), w * .15f);
                }
                else
                {
                    float b = t * 17 + j;
                    var r = (up * Mathf.Cos(b) + side * Mathf.Sin(b)) * (.008f + .023f * h);
                    var x = dir * (.018f + .053f * stretch);
                    Quad(pos - x, pos + r, pos + x, pos - r, Color.Lerp(new Color(.16f, .09f, .04f), dust, h), w, .92f);
                }
            }
            for (int j = 0; j < 9; j++)
            {
                float t = (f - 61 - j * .94f) / 23;
                if (t <= 0 || t > 1)
                    continue;
                Arc(at, j * 2.4f + t * .4f, .53f, .46f + t * 1.34f, .031f, dust, .38f * galeDust * Pulse(0, .24f, .4f, 1, t), .01f, 12);
            }
        }
    }
}
