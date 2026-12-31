using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    // 입장 화면의 검 문장과 체력 표식. 화면 크기가 바뀔 때만 다시 그린다.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class BernInsignia : MaskableGraphic
    {
        public enum Mark { Vow, Line, Heart }
        public Mark mark;
        public Texture2D relics;

        public override Texture mainTexture => mark == Mark.Heart && relics ? relics : base.mainTexture;

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var box = rectTransform.rect;
            // 모험가 상세 창과 같은 체력 아이콘을 쓴다. 아틀라스의 왼쪽 위 한 칸이다.
            if (mark == Mark.Heart && relics)
            {
                vh.AddVert(new Vector2(box.xMin,box.yMax), color, new Vector2(0,1));
                vh.AddVert(new Vector2(box.xMax,box.yMax), color, new Vector2(.25f,1));
                vh.AddVert(new Vector2(box.xMax,box.yMin), color, new Vector2(.25f,2f/3));
                vh.AddVert(new Vector2(box.xMin,box.yMin), color, new Vector2(0,2f/3));
                vh.AddTriangle(0,1,2);
                vh.AddTriangle(0,2,3);
                return;
            }
            float unit = Mathf.Min(box.width, box.height) / 80;
            var origin = box.center;
            var light = (Color32)color;
            Color32 gold = new(192, 142, 81, 255), shade = new(108, 79, 55, 255), ice = new(176, 230, 255, 255);
            void Tri(Vector2 a, Vector2 b, Vector2 c, Color32 u, Color32 v, Color32 w)
            {
                int start = vh.currentVertCount;
                vh.AddVert(origin + a*unit, u, Vector2.zero);
                vh.AddVert(origin + b*unit, v, Vector2.zero);
                vh.AddVert(origin + c*unit, w, Vector2.zero);
                vh.AddTriangle(start, start+1, start+2);
            }
            void Edge(Vector2 a, Vector2 b, float width, Color32 u, Color32 v)
            {
                var n = Vector2.Perpendicular((b-a).normalized) * (.5f*width);
                Tri(a+n, a-n, b+n, u, u, v);
                Tri(b+n, b-n, a-n, v, v, u);
            }
            void Jewel(float x, float y, float w, float h, Color32 c)
            {
                var a = new Vector2(x-w,y);
                var b = new Vector2(x+w,y);
                Tri(a, b, new Vector2(x,y+h), c, c, light);
                Tri(a, b, new Vector2(x,y-h), c, c, gold);
            }

            if (mark == Mark.Line)
            {
                float x = box.width / (2*unit);
                var clear = new Color32(light.r, light.g, light.b, 0);
                Jewel(50-x, 0, 19, 22, gold);
                Jewel(104-x, 0, 8, 9, ice);
                Edge(new Vector2(127-x,0), new Vector2(x,0), 7.4f, light, clear);
                return;
            }
            for (int s=-1; s<=1; s+=2)
            {
                Vector2 P(float x, float y) => new Vector2(x*s, y);
                if (mark == Mark.Heart)
                {
                    Color32 garnet = new(153, 46, 53, 255), rose = new(239, 105, 87, 255);
                    var m = P(0,3);
                    var last = P(0,15);
                    foreach (var at in new[] { P(13,29), P(26,27), P(35,16), P(35,4), P(30,-6), P(0,-34) })
                    {
                        Tri(m, last, at, rose, garnet, garnet);
                        Edge(last, at, 3.6f, light, gold);
                        last = at;
                    }
                    Tri(P(0,-26), P(0,13), P(24,7), s == 1 ? garnet : rose, rose, light);
                    Tri(P(0,13), P(15,24), P(24,7), rose, light, rose);
                    continue;
                }
                Vector2 At(float angle)
                {
                    float t = angle*Mathf.Deg2Rad;
                    return P(25*Mathf.Sin(t), 25*Mathf.Cos(t));
                }
                for (int i=0; i<32; i++)
                    Edge(At(16+4.5f*i), At(20.5f+4.5f*i), 1.5f, i<12 ? light : gold, gold);
                Tri(P(4,16), P(21,9), P(20,15), light, shade, gold);
                Tri(P(6,-11), P(35,8), P(23,-7), shade, light, gold);
                Tri(P(9,-17), P(34,-2), P(20,-16), shade, gold, light);
                Tri(P(0,10), P(4,6), P(0,-38), s == 1 ? ice : light, s == 1 ? shade : gold, light);
            }
            if (mark != Mark.Vow) return;
            Edge(new Vector2(0,16), new Vector2(0,28), 3, light, gold);
            Jewel(0,32,4,6,light);
            Jewel(0,13,6,7,ice);
        }
    }
}
