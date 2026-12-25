using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    // 종이와 같은 부모 좌표계에서 탁자만 고정한다. 지도 이동과 경로 입력은 RunMap이 맡는다.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class RoadDesk : MaskableGraphic
    {
        public Texture illustration;
        public override Texture mainTexture => illustration ? illustration : Texture2D.whiteTexture;

        RunMapPaper paper;
        bool rolled;

        // 공용 지도 프리팹의 배경과 문양을 각각 종이와 선택 연출에 연결한다.
        internal void Attach(RunMapPaper sheet, RunMapAccent highlights)
        {
            var seal = GetComponentInChildren<Image>(true);
            if (!seal) return;
            rectTransform.SetParent(sheet.transform, false);
            seal.rectTransform.SetParent(highlights.transform, false);
            highlights.destination = seal;
            gameObject.SetActive(true);
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            paper = transform.parent ? transform.parent.GetComponent<RunMapPaper>() : null;
            if (paper)
            {
                paper.HasDesk = true;
                paper.SetVerticesDirty();
                paper.RegisterDirtyVerticesCallback(FollowRoll);
            }
        }

        protected override void OnDisable()
        {
            if (paper)
            {
                paper.UnregisterDirtyVerticesCallback(FollowRoll);
                paper.HasDesk = false;
                paper.SetVerticesDirty();
            }
            base.OnDisable();
        }

        void FollowRoll()
        {
            bool opening = paper.Exposed(new Vector2(310, 540), 0) < 1 || paper.Exposed(new Vector2(310, -540), 0) < 1;
            if (rolled || opening) SetVerticesDirty();
            rolled = opening;
        }

        // Cartographer 원화의 종이 끝을 아래에서 위로 읽은 위치. 지도는 그대로 스크롤하고 좁은 가장자리만 겹친다.
        static readonly float[] Edge = {
            1237, 1270, 1270, 1271, 1292, 1282, 1302, 1305, 1311, 1300, 1291, 1295, 1299,
            1293, 1310, 1311, 1315, 1311, 1315, 1330, 1338, 1316, 1325, 1335, 1331
        };

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (!illustration) return;
            var area = rectTransform.rect;
            const int columns = 52, rows = 72;
            for (int j = 0; j <= rows; j++)
            {
                float y = (float)j / rows;
                float index = y * (Edge.Length - 1);
                int k = Mathf.Min((int)index, Edge.Length - 2);
                float rim = Mathf.Lerp(Edge[k], Edge[k + 1], index - k);
                float grain = 5 * Mathf.Sin(y * 59) + 3 * Mathf.Sin(y * 133);
                float sky = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.72f, .99f, y));
                float foot = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.16f, 0, y));
                float shadow = Mathf.Max(.92f * sky, .85f * foot);
                for (int i = 0; i <= columns; i++)
                {
                    // 원화 경계 쪽에 정점을 더 배치해 찢어진 모서리와 종이 섬유는 살린다.
                    float x = i < 30 ? 1100 + i * 9 : Mathf.Lerp(1370, 1920, (i - 30) / 22f);
                    float inside = rim - x;
                    float alpha = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(126 + grain, 19 + grain, inside));
                    float paperWeight = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-52, 20, inside));
                    var tint = Color.Lerp(Color.white, new Color(.83f, .95f, 1), paperWeight);
                    tint *= Color.Lerp(Color.white, new Color(.27f, .16f, .19f), shadow * Mathf.Lerp(.25f, 1, paperWeight));
                    // 상단과 하단은 왼쪽 종이의 비네트와 같은 명암으로 이어진다.
                    tint *= Color.Lerp(Color.white, new Color(.42f, .39f, .42f), shadow * paperWeight);
                    float detail = Mathf.InverseLerp(1900, 1730, x) * Mathf.InverseLerp(1360, 1510, x) *
                        Mathf.InverseLerp(.53f, .35f, y) * Mathf.InverseLerp(.12f, .23f, y);
                    tint *= Color.Lerp(Color.white, new Color(.19f, .17f, .19f), detail);
                    if (paper && x < 1390)
                    {
                        float visible = paper.Exposed(area.min + new Vector2(x, area.height * y), 0);
                        alpha *= Mathf.Lerp(visible, 1, Mathf.InverseLerp(1325, 1390, x));
                    }
                    tint.a = alpha;
                    float u = 1 - (1920 - x) / 1560;
                    float v = y + .22f * y * (1 - y) * Mathf.InverseLerp(1330, 1480, x);
                    mesh.AddVert(area.min + new Vector2(x, area.height * y), tint, new Vector2(u, v));
                    RunMapPaper.JoinGrid(mesh, i, j, columns);
                }
            }
        }
    }
}
