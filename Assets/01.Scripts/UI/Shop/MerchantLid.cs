using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace GameLab.UI
{
    // 지도와 관리 씬이 공유하는 상점 덮개 연출
    public sealed class MerchantLid : MonoBehaviour
    {
        public MerchantCounter counter;
        public Image frame;
        public RawImage stage;
        public CanvasGroup shelves, trade, back;
        public Material material;
        public AudioClip release;
        public bool Playing => surface != null;

        static readonly int TimeId = Shader.PropertyToID("_Seconds");
        static readonly int CarryId = Shader.PropertyToID("_Carry");
        // 지도 전환 뒤 3D 상점이 먼저 보이는 구간
        internal const float SeatTime = 2.4f;
        internal const float BagTime = SeatTime - .53f;
        const float FadeStart = -.55f;
        const float SlideStart = -.50f;
        const float SoundLead = .20f;
        Vector2 seat, shelfHome, tradeHome, stageSize;
        RectTransform tradeRect,backRect;
        Vector2 backHome;
        Vector3 backScale;
        Vector3 alpha;
        Vector3 shelfScale, tradeScale, stageScale;
        internal const float Duration = 1.465f;
        const int StageWidth = 1472, StageHeight = 1256;
        const int LidCenter = 360, ViewCenter = 222;
        RenderTexture surface;
        CommandBuffer commands;
        MaterialPropertyBlock parameters;
        Mesh hardware;
        UiRoot root;
        bool sounded;
        float last, hintAlpha;
        Color stageTint;

        internal void Begin(UiRoot owner, bool closing = false)
        {
            Finish();
            if (owner.reduceMotion || !stage || !material || !material.shader.isSupported ||
                !frame || !frame.gameObject.activeInHierarchy || !shelves || !trade || !back) return;
            if (TryGetComponent<UiEntrance>(out var entrance)) entrance.Finish();
            root = owner;
            sounded = closing;
            // 대체 글꼴을 포함한 안내문 전체 투명도
            hintAlpha = counter.note.alpha;
            counter.note.alpha = 0;
            alpha = new Vector3(shelves.alpha, trade.alpha, back.alpha);
            last = float.NegativeInfinity;
            if (!hardware) hardware = Build();
            parameters ??= new MaterialPropertyBlock();
            commands = new CommandBuffer { name = "Merchant case lid" };
            surface = RenderTexture.GetTemporary(StageWidth, StageHeight, 16, RenderTextureFormat.ARGB32,
                RenderTextureReadWrite.Default, 2);
            surface.filterMode = FilterMode.Bilinear;
            surface.wrapMode = TextureWrapMode.Clamp;
            stage.texture = surface;
            stageTint = stage.color;
            var rect = stage.rectTransform;
            rect.position = frame.rectTransform.TransformPoint(frame.rectTransform.rect.center);
            stageSize = rect.sizeDelta;
            shelfHome = counter.counter.anchoredPosition;
            shelfScale = counter.counter.localScale;
            stageScale = rect.localScale;
            tradeRect = (RectTransform)trade.transform;
            tradeHome = tradeRect.anchoredPosition;
            tradeScale = tradeRect.localScale;
            backRect = (RectTransform)back.transform;
            backHome = backRect.anchoredPosition;
            backScale = backRect.localScale;
            rect.sizeDelta = Vector2.Scale(frame.rectTransform.rect.size, new Vector2(StageWidth/1080f, StageHeight/720f));
            seat = rect.anchoredPosition;
            rect.SetAsLastSibling();
            stage.gameObject.SetActive(true);
            Sample(-1);
        }

        // 덮개가 제자리에 닿는 순간이 0초
        void Carry(float seconds)
        {
            float t = Mathf.InverseLerp(SlideStart, -.095f, seconds);
            float ease = t*t*t*(10+t*(6*t-15));
            float brake = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-.166f, .042f, seconds));
            float lifted = 1 - ease;
            float weight = ease - brake;
            float arc = 4 * ease * lifted;
            FrameCase(seconds, new Vector2(-seat.x*lifted + 7.5f*weight, 5*lifted + 9*arc - 3*weight));
            // 세로축 회전, 앞단 들림, 기울기, 금속 반사광 위치
            parameters.SetVector(CarryId, new Vector4(
                .244f*lifted + .054f*arc - .024f*weight,
                .198f*lifted + .087f*arc - .018f*weight,
                -.025f*lifted - .015f*arc + .006f*weight,
                Mathf.SmoothStep(0, 1, Mathf.InverseLerp(FadeStart, .035f, seconds))));

            float seated = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-.038f, .056f, seconds));
            shelves.alpha = alpha.x * seated;
            trade.alpha = alpha.y * seated;
            back.alpha = alpha.z * seated;
        }

        internal void Sample(float seconds)
        {
            if (!Playing) return;
            if (seconds >= Duration)
            {
                Finish();
                return;
            }
            if (!sounded && seconds >= SlideStart - SoundLead)
            {
                sounded = true;
                root.Play(release);
            }
            seconds = Mathf.Max(FadeStart, seconds);
            if (last == seconds) return;
            if (seconds < 0 || last < 0)
            {
                var tint = stageTint;
                tint.a *= Mathf.SmoothStep(0, 1, Mathf.InverseLerp(FadeStart, -.245f, seconds));
                stage.color = tint;
            }
            Carry(seconds);
            last = seconds;
            // 첫 잠금쇠에서 반대편으로, 덮개를 따라 올라갔다가 진열대로
            if (seconds >= .08f && seconds < 1.45f)
            {
                float latch = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.14f, .25f, seconds));
                float lift = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.37f, .953f, seconds));
                float stock = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(1.046f, 1.438f, seconds));
                counter.bag.face.Look(new Vector2(.59f + .27f*latch - .26f*lift - .10f*stock,
                    .64f - .92f*lift + .47f*stock), .10f);
            }
            float hint = Mathf.InverseLerp(1.212f, Duration, seconds);
            counter.note.alpha = hintAlpha * Mathf.SmoothStep(0, 1, hint);
            parameters.SetFloat(TimeId, seconds);
            commands.Clear();
            commands.SetRenderTarget(surface);
            commands.ClearRenderTarget(true, true, Color.clear);
            commands.DrawMesh(hardware, Matrix4x4.identity, material, 0, 0, parameters);
            Graphics.ExecuteCommandBuffer(commands);
        }

        // 앞판과 내용물, 거래 버튼은 보관함 중심을 기준으로 함께 이동
        void FrameCase(float seconds, Vector2 glide)
        {
            float reach = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(SlideStart, -.046f, seconds));
            float lift = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-.11f, .81f, seconds));
            float land = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.985f, 1.381f, seconds));
            float settle = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(1.381f, Duration, seconds));
            float travel = .38f*reach + .62f*lift - land;
            float shrink = .215f * travel;
            float scale = 1 - shrink;
            Vector2 offset = glide + new Vector2(-10*travel, -153*travel + 3.3f*land*settle);
            var carrier = counter.counter;
            var lid = stage.rectTransform;
            carrier.localScale = shelfScale * scale;
            tradeRect.localScale = tradeScale * scale;
            lid.localScale = stageScale * scale;
            carrier.anchoredPosition = shelfHome + offset + seat*shrink;
            backRect.localScale = backScale * scale;
            backRect.anchoredPosition = backHome + offset + (seat + shelfHome - backHome)*shrink;
            tradeRect.anchoredPosition = tradeHome + offset + (seat + shelfHome - tradeHome)*shrink;
            lid.anchoredPosition = seat + offset + Vector2.up*(LidCenter-ViewCenter)*scale;
        }

        internal void Finish()
        {
            if (!Playing) return;
            counter.note.alpha = hintAlpha;
            shelves.alpha = alpha.x;
            trade.alpha = alpha.y;
            back.alpha = alpha.z;
            counter.counter.localScale = shelfScale;
            backRect.localScale = backScale;
            backRect.anchoredPosition = backHome;
            tradeRect.localScale = tradeScale;
            stage.rectTransform.localScale = stageScale;
            counter.counter.anchoredPosition = shelfHome;
            tradeRect.anchoredPosition = tradeHome;
            stage.rectTransform.anchoredPosition = seat;
            stage.rectTransform.sizeDelta = stageSize;
            stage.texture = null;
            stage.color = stageTint;
            stage.gameObject.SetActive(false);
            commands.Release();
            commands = null;
            RenderTexture.ReleaseTemporary(surface);
            surface = null;
            root = null;
        }

        void OnDisable() => Finish();
        void OnDestroy() { if (hardware) Destroy(hardware); }

        // FHD 기준. 윗단 경첩을 축으로 회전하는 앞판과 단면, 별도 축의 잠금쇠
        static Mesh Build()
        {
            var vertices = new List<Vector3>();
            var attributes = new List<Vector3>();
            var triangles = new List<int>();
            void Face(int part, Vector3 a, Vector3 b, Vector3 c, Vector3 d, float top = 1, float foot = 0)
            {
                int first = vertices.Count;
                vertices.Add(a);
                vertices.Add(b);
                vertices.Add(c);
                vertices.Add(d);
                attributes.Add(new Vector3(0, top, part));
                attributes.Add(new Vector3(1, top, part));
                attributes.Add(new Vector3(0, foot, part));
                attributes.Add(new Vector3(1, foot, part));
                triangles.Add(first);   triangles.Add(first+1); triangles.Add(first+2);
                triangles.Add(first+2); triangles.Add(first+1); triangles.Add(first+3);
            }
            void Quad(int part, float x, float width, float y, float z, float end, float far, float top = 1, float foot = 0)
            {
                float l = x - width/2, r = x + width/2;
                Face(part, new Vector3(l,y,z), new Vector3(r,y,z),
                    new Vector3(l,end,far), new Vector3(r,end,far), top, foot);
            }
            // 바닥 그림자, 잠긴 보관함의 왼쪽 벽과 바닥 턱
            Quad(6, 0, 1280, -63, -460, 783, -460);
            Quad(0, 0, 1080, 0, -45, 720, -45);
            // 안감부터 앞판까지 한 단면으로 둘러싼 외피
            const int side = 8, count = 4*(side+1);
            int Loop(float inset,float depth,int kind,float band)
            {
                int start = vertices.Count;
                float radius = 24-inset;
                for(int corner=0;corner<4;corner++)
                {
                    float cx=corner==0 || corner==3 ? 508 : -508;
                    float cy=corner<2 ? 687 : 33;
                    for(int i=0;i<=side;i++)
                    {
                        float a=(corner+i/(float)side)*Mathf.PI*.5f;
                        var p=new Vector3(cx+radius*Mathf.Cos(a),cy+radius*Mathf.Sin(a),depth);
                        vertices.Add(p);
                        attributes.Add(kind==2 || kind==7
                            ? new Vector3(0,band,kind)
                            : new Vector3(.5f+p.x/1080,1-p.y/720,kind));
                    }
                }
                return start;
            }
            void Skin(int kind,float depth,float inset)
            {
                int start=Loop(inset,depth,kind,0);
                int center=vertices.Count;
                vertices.Add(new Vector3(0,360,depth));
                attributes.Add(new Vector3(.5f,.5f,kind));
                for(int j=0;j<count;j++)
                {
                    triangles.Add(center);
                    triangles.Add(start+j);
                    triangles.Add(start+(j+1)%count);
                }
            }
            int previous=-1;
            void Band(float inset,float z,float v,int kind=2)
            {
                int start=Loop(inset,z,kind,v);
                if(previous>=0)
                    for(int j=0;j<count;j++)
                    {
                        int next=(j+1)%count;
                        triangles.Add(previous+j); triangles.Add(start+j); triangles.Add(previous+next);
                        triangles.Add(start+j); triangles.Add(start+next); triangles.Add(previous+next);
                    }
                previous=start;
            }
            Skin(1,8,6);
            Band(6,8,1);
            Band(2,6,.97f);
            Band(0,2,.935f);
            Band(0,-3,.884f);
            Band(2,-6,.84f);
            Band(2,-10,.77f);
            Band(4,-13,.734f);
            Band(4,-39,.285f);
            Band(1,-42,.24f);
            Band(0,-48,.16f);
            Band(1,-54,.085f);
            Band(6,-58,.045f);
            Band(15,-58,.02f);
            Band(19,-53,0);
            Skin(9,-53,19);
            // 닫힌 상태에서 드러나는 본체의 둥근 밑단
            previous=-1;
            Band(7,-55,1,7);
            Band(1,-59,.86f,7);
            Band(1,-63,.73f,7);
            Band(3,-66,.62f,7);
            Band(3,-87,.23f,7);
            Band(1,-90,.16f,7);
            Band(1,-95,.07f,7);
            Band(6,-98,0,7);
            foreach (int x in new[]{ -254, 254 })
            {
                Quad(3, x, 54, 618, 10, 703, 10);
                Quad(4, x, 33, 640, 13, 695, 13);
                Quad(5, x, 75, 681, 17, 708, 17);
            }
            var mesh = new Mesh { name = "Merchant lid and buckles", hideFlags = HideFlags.HideAndDontSave };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, attributes);
            mesh.SetTriangles(triangles, 0);
            mesh.UploadMeshData(true);
            return mesh;
        }
    }
}
