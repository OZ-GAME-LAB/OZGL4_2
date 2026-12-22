using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    // 실타래에 한 번 감기는 금실. 표시 시간 밖에는 메시 생략
    public sealed class ThreadFilament : MaskableGraphic
    {
        float progress;

        internal void Wind(float value)
        {
            if (Mathf.Approximately(progress, value)) return;
            progress = value;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (progress <= 0 || progress >= 1) return;
            var r = rectTransform.rect;
            float opacity = Mathf.Clamp01((1 - progress) * 6);
            float head = 1 - Mathf.Pow(1 - progress, 2);
            var hot = new Color(1,.9f,.55f,opacity);
            var gold = new Color(1,.57f,.11f,opacity);
            Vector2 Point(float u)
            {
                float a = u * Mathf.PI * 2.12f;
                float radius = .49f - .135f*u;
                return new Vector2(r.width*(Mathf.Sin(a)*radius-.054f),
                    r.height*(Mathf.Cos(a)*.16f + u*.32f - .15f));
            }

            const int count = 46;
            for (int i=0;i<=count;i++)
            {
                float f = i / (float)count;
                float u = Mathf.Lerp(Mathf.Max(0,head-.56f),head,f);
                var p = Point(u);
                Vector2 dir = (Point(u+.002f)-p).normalized;
                Vector2 width = new Vector2(-dir.y,dir.x) * (.24f + .86f*f);
                var c = Color.Lerp(gold,hot,f);
                c.a *= f;
                vh.AddVert(p-width,c,Vector2.zero);
                vh.AddVert(p+width,c,Vector2.zero);
                if (i==0) continue;
                int n = 2*i;
                vh.AddTriangle(n-2,n-1,n);
                vh.AddTriangle(n-1,n+1,n);
            }
            var center = Point(head);
            var clear = new Color(1,.62f,.23f,0);
            int start = vh.currentVertCount;
            vh.AddVert(center,hot,Vector2.zero);
            for (int i=0;i<16;i++)
            {
                float a=i*Mathf.PI/8;
                float len=i%4==0?10:3.6f;
                vh.AddVert(center+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*len,clear,Vector2.zero);
                vh.AddTriangle(start,start+1+i,start+1+(i+1)%16);
            }
        }
    }
}
