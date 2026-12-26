using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    // 모험가 성장과 정산의 빛은 1920×1080 기준으로 그린다. 같은 화면의 불꽃은 한 메시로 합친다.
    [RequireComponent(typeof(CanvasRenderer))]
    [AddComponentMenu("")]
    public sealed partial class MasteryLight : MaskableGraphic
    {
        public MasteryLight() { useLegacyMeshGeneration = false; }
        enum Layer { Sky, Sheet, Report }
        Layer layer;
        float time, entrance, change, menu, stamp, reward, shine, progress, alpha;
        bool filling, settled;
        Vector2 origin;
        float turn;
        readonly float[] taps = new float[4];
        readonly float[] pin = new float[4];
        readonly bool[] returned = new bool[4];
        int mask;
        bool running;
        VertexHelper mesh;
        Vector2 offset;
        const float Tau = PI * 2;
        static readonly Color Honey = new Color32(255,186,78,255);
        static readonly Color Gold = new Color32(255,217,137,255);
        static readonly Color White = new Color32(255,247,214,255);
        static readonly Color Jade = new Color32(101,239,213,255);
        static readonly Color Ice = new Color32(223,255,248,255);

        internal void Clear()
        {
            for (int i = 0; i < taps.Length; ++i) taps[i] = -100;
            mask = 0;
            Pause();
        }
        internal void Pause()
        {
            if (!running) return;
            running = false;
            SetVerticesDirty();
        }
        internal void Touch(int row, float x, float now, bool refund, float delay)
        {
            taps[row] = now + delay;
            pin[row] = x;
            returned[row] = refund;
        }
        internal void Confirm(int bits) => mask = bits;

        internal void Sky(float t, float opening, float changed, float confirm, float angle)
        {
            layer = Layer.Sky;
            time = t;
            entrance = opening;
            change = changed;
            stamp = confirm;
            turn = angle;
            Run();
        }
        internal void Panel(float t, float opening, float changed, float confirm, Vector2 marker, bool tracing)
        {
            layer = Layer.Sheet;
            time = t;
            menu = opening;
            change = changed;
            stamp = confirm;
            origin = marker;
            filling = tracing;
            Run();
        }
        internal void Results(float t, float duration, float shown, float charge, float levelTime, bool done, bool gaining)
        {
            layer = Layer.Report;
            time = t;
            menu = duration;
            alpha = shown;
            progress = charge;
            reward = levelTime;
            settled = done;
            filling = gaining;
            Run();
        }
        void Run()
        {
            running = true;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper helper)
        {
            helper.Clear();
            if (!running) return;
            mesh = helper;
            offset = new Vector2(rectTransform.rect.xMin, rectTransform.rect.yMax);
            switch (layer)
            {
                case Layer.Sky: DrawSky(); break;
                case Layer.Sheet: DrawRows(); break;
                case Layer.Report: DrawReport(); break;
            }
            mesh = null;
        }
        static float Unit(float t) => Clamp01(t);
        static float EaseOut(float t)
        {
            t = 1f - Clamp01(t);
            return 1 - t * t * t;
        }
        static float Pulse(float t)
        {
            if (t < 0 || t >= 1) return 0;
            return Min(t * 6, 1) * (1 - t) * (1 - t) * 1.42f;
        }
        static float Sine(float t) => Sin(Clamp01(t) * PI);
        static float Hash(int i) => (i * .61803399f) % 1;
        static Vector2 Rad(float angle) => new(Cos(angle), Sin(angle));
        static Color Tint(Color c, float a) { c.a = Clamp01(a); return c; }
        static Vector2 Bend(Vector2 start, Vector2 control, Vector2 end, float u)
        {
            float v = 1f - u;
            return v*v*start + 2*v*u*control + u*u*end;
        }
        void V(Vector2 p, Color c) => mesh.AddVert(new Vector2(offset.x+p.x, offset.y-p.y), c, Vector2.zero);
        static Vector2[] Circle(int count)
        {
            var samples = new Vector2[count + 1];
            for (int i = 0; i <= count; ++i) samples[i] = Rad(Tau * i / count);
            return samples;
        }
        static readonly Vector2[] disk = Circle(12);
        static readonly Vector2[] fine = Circle(48);
        static readonly Vector2[] halo = Circle(80);

        void Glow(Vector2 p, float w, float h, Color c, float a)
        {
            if (a < .009f || w <= 0 || h <= 0) return;
            int start = mesh.currentVertCount;
            V(p, Tint(c,a));
            var hi = Tint(c,a * .46f);
            // 어두운 배경에서는 알파만 줄이면 바깥에 띠가 남아 가장자리의 밝기도 함께 낮춘다.
            var mid = Tint(c*.85f,a * .126f);
            var edge = Tint(c*.13f,0);
            var rim = Tint(c*.47f,a * .031f);
            var ring = Max(w,h) > 82 ? fine : disk;
            for (int i = 0; i < ring.Length; ++i)
            {
                var d = new Vector2(ring[i].x * w, ring[i].y * h);
                int k = mesh.currentVertCount;
                V(p+d*.19f,hi); V(p+d*.47f,mid); V(p+d*.71f,rim); V(p+d,edge);
                if (i == 0) continue;
                mesh.AddTriangle(start,k-4,k);
                for (int j=k; j<k+3; ++j)
                {
                    mesh.AddTriangle(j-4,j-3,j+1);
                    mesh.AddTriangle(j-4,j+1,j);
                }
            }
        }
        void Speck(Vector2 p, Vector2 x, Vector2 y, Color c, float a)
        {
            if (a < .014f) return;
            int k = mesh.currentVertCount;
            V(p,Tint(c,a));
            c.a=0;
            V(p-x,c); V(p+y,c); V(p+x,c); V(p-y,c);
            mesh.AddTriangle(k,k+1,k+2); mesh.AddTriangle(k,k+2,k+3);
            mesh.AddTriangle(k,k+3,k+4); mesh.AddTriangle(k,k+4,k+1);
        }
        void Flare(Vector2 p, float r, float a, bool mint = false, float angle = 0)
        {
            if (a < .02f || r <= 0) return;
            Color pale = mint ? Ice : White, warm = mint ? Jade : Honey;
            Glow(p,r*2.4f,r*2.4f,warm,.51f*a);
            var x = Rad(angle);
            var y = Vector2.Perpendicular(x);
            Speck(p,x*r*1.2f,y*(r*.22f),pale,1.45f*a);
            Speck(p,x*(r*.16f),y*(r*1.3f),pale,1.55f*a);
            Speck(p,x*(r*.4f),y*(r*.4f),pale,a);
        }
        void Line(Vector2 a, Vector2 b, float size, Color c, float from, float to)
        {
            if (Max(from,to) < .01f) return;
            Vector2 normal = Vector2.Perpendicular(b-a).normalized * (size*.5f);
            int k=mesh.currentVertCount;
            V(a-normal,Tint(c,from)); V(a+normal,Tint(c,from));
            V(b+normal,Tint(c,to)); V(b-normal,Tint(c,to));
            mesh.AddTriangle(k,k+1,k+2); mesh.AddTriangle(k,k+2,k+3);
        }
        void Wisp(Vector2 p, float radius, float a, bool mint = false)
        {
            if (a < .012f) return;
            var glow = mint ? Jade : Honey;
            Glow(p,radius,13,glow,.5f*a);
            Glow(p,radius*.28f,22,glow,.55f*a);
            Speck(p,Vector2.right*radius,Vector2.up*1.9f,mint ? Ice : White,a);
            Flare(p,13f,a,mint,.08f);
        }
        void Echo(Vector2 p, float radius, float t, bool mint = false)
        {
            if (t < 0 || t >= 1) return;
            var col = mint ? Jade : Gold;
            var outer = Tint(col,0);
            float spread = EaseOut(t);
            float size = radius + 30*spread;
            var rim = Tint(col,.67f*(1-t)*(1-t));
            var core = Tint(col,.175f*(1-t)*(1-t));
            float inner = size-5-8*spread;
            var ring = radius>145 ? halo : fine;
            for (int i=0; i<ring.Length; i++)
            {
                int n=mesh.currentVertCount;
                V(p+ring[i]*inner,outer); V(p+ring[i]*(size-1.2f),core);
                V(p+ring[i]*size,rim); V(p+ring[i]*(size+1),outer);
                if (i==0) continue;
                for(int j=n; j<n+3; ++j)
                {
                    mesh.AddTriangle(j-4,j-3,j+1);mesh.AddTriangle(j-4,j+1,j);
                }
            }
        }
        void Shower(Vector2 p, float radius, float t, int count, bool mint = false, int seed = 0)
        {
            if (t<0 || t>=1.1f) return;
            for (int i=0; i<count; i++)
            {
                float h=Hash(i*17+seed+9);
                float u=t*(1.12f+Hash(i*5+1)*.76f)-.12f*h;
                if(u<=0 || u>=1) continue;
                float a=Min(1,u*10)*(1-u*u);
                var d=Rad((Hash(i+seed)+h*.12f+.01f)*Tau);
                Vector2 q=p+d*(radius+(12+58*h)*EaseOut(u));
                q.y-=u*(12+h*31);
                if(i%4==1) Flare(q,(2.7f+h*4f)*(1-.33f*u),a,mint,u*1.3f);
                else
                {
                    var tip=d*(1.8f+4.7f*h*(1-u));
                    Speck(q,tip,Vector2.Perpendicular(d)*1.8f,mint?Ice:White,a);
                    Glow(q,6,6,mint?Jade:Honey,.35f*a);
                }
            }
        }
        void Stitch(Vector2 a, Vector2 b, Vector2 c, float u, bool mint, float span = .32f)
        {
            if (u<0 || u>=1.22f) return;
            float head=Unit(u), strength=Min(1,u*10)*Unit((1.22f-u)*4.55f);
            Vector2 end=Bend(a,b,c,head);
            Flare(end,12,strength,mint);
            for (int i=0; i<20; i++)
            {
                float t=u-i*span/20;
                if (t<=0) break;
                if (t>1) continue;
                float w=strength*(1-i*.05f);
                var next=Bend(a,b,c,Max(0,t-span/20));
                Line(end,next,7.8f,mint?Jade:Honey,.22f*w,.1f*w);
                Line(end,next,1.65f,mint?Ice:White,.98f*w,.84f*w);
                if (i%3==0) Speck(next+new Vector2(0,5*Sin(i*8+time*34)),Vector2.right*2,Vector2.up*2,mint?Ice:Gold,w);
                end=next;
            }
        }
    }
}
