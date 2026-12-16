using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    // 공용 HUD 아래의 정보 열. FHD 상단 기준
    internal static class RunMapLayout
    {
        public const float Axis = 1608;
        public const float InfoWidth = 492;
        public const float ArtCenter = 414;
        public const float ArtWidth = 618;
        public const float InfoTop = 589;
        public const float Divider = InfoTop + 120;
        public const float ButtonY = 891;
    }

    // 장소 삽화와 실제 방으로 열리는 원의 중심
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class RunMapVista : MaskableGraphic
    {
        public Texture2D[] scenes;
        Texture2D painting;
        float reveal;
        Vector2 focus;
        Dungeon.NodeType kind;
        public void CenterOn(Vector2 center) => focus = center;
        public float Aperture { get; private set; }
        public Vector2 Focus => focus;
        public float Phase { get; private set; }
        public Dungeon.NodeType Kind => kind;
        public override Texture mainTexture => painting ? painting : Texture2D.whiteTexture;

        public void Show(Dungeon.NodeType type)
        {
            kind = type;
            painting = scenes[(int)type];
            raycastTarget = false;
            SetMaterialDirty();
            SetVerticesDirty();
        }

        public void SetPhase(float open, float enter)
        {
            if (open == reveal && enter == Phase) return;
            bool combat = kind is Dungeon.NodeType.Fight or Dungeon.NodeType.MidBoss or Dungeon.NodeType.FinalBoss;
            // 처음에는 문양 크기로 열고, 가속한 뒤 화면 가장자리에서 감속
            float t = Mathf.InverseLerp(.215f, combat ? .93f : .97f, enter);
            float curve = t * t * (3 - 2 * t);
            Aperture = Mathf.Lerp(curve, 1 - (1 - curve) * (1 - curve), combat ? .41f : .15f);
            Phase = enter;
            if (open != reveal)
            {
                reveal = open;
                SetVerticesDirty();
            }
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (!painting) return;
            const int cols = 34, rows = 22;
            var area = rectTransform.rect;
            var center = area.min + new Vector2(RunMapLayout.Axis, area.height - RunMapLayout.ArtCenter);
            const float width = RunMapLayout.ArtWidth;
            float height = width * area.height / area.width;
            float crop = Mathf.Min(1, (width / height) * painting.height / painting.width);
            float cropY = Mathf.Min(1, (height / width) * painting.width / painting.height);
            float zoom = 1 - .065f * (1 - reveal);
            for (int y = 0; y <= rows; y++)
            for (int x = 0; x <= cols; x++)
            {
                float u = x / (float)cols - .5f, v = y / (float)rows - .5f;
                float falloff = Mathf.Pow(Mathf.Abs(u * 2), 3) + Mathf.Pow(Mathf.Abs(v * 2), 3);
                float edge = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.95f, .11f, falloff));
                var pos = center + new Vector2(u * width, v * height);
                var uv = new Vector2(.5f + u * crop * zoom, .5f + v * cropY * zoom);
                mesh.AddVert(pos, new Color(1, 1, 1, edge * reveal), uv);
                RunMapPaper.JoinGrid(mesh, x, y, cols);
            }
        }

        public float WindowRadius => Radius * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.18f, .245f, Phase));

        public float Radius
        {
            get
            {
                var size = rectTransform.rect.size * .5f;
                var extent = new Vector2(size.x + Mathf.Abs(focus.x), size.y + Mathf.Abs(focus.y));
                return Mathf.Lerp(55, extent.magnitude + 42, Aperture);
            }
        }

    }
}
