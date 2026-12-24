using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    // 공용 HUD 아래의 정보 열. FHD 상단 기준
    internal static class RunMapLayout
    {
        public const float Axis = 1616;
        public const float ButtonGap = 17.6f;
        public const float InfoWidth = 492;
        public const float ArtCenter = 379;
        public const float ArtWidth = 565;
        public const float InfoTop = 567;
        public const float Divider = InfoTop + 120;
    }

    // 장소 삽화와 실제 방으로 열리는 원의 중심
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class RunMapVista : MaskableGraphic
    {
        public Texture2D[] scenes;
        Texture2D painting;
        Rect tile;
        float aspect;
        float reveal;
        Vector2 focus;
        Dungeon.NodeType kind;
        public void CenterOn(Vector2 center) => focus = center;
        public float Aperture { get; private set; }
        public Vector2 Focus => focus;
        public float Phase { get; private set; }
        public Dungeon.NodeType Kind => kind;
        public override Texture mainTexture => painting ? painting : Texture2D.whiteTexture;

        public void Show(Dungeon.NodeType type, Texture2D illustrations = null, Sprite extra = null)
        {
            kind = type;
            int index = (int)type;
            // 삽화 경계의 여백을 남겨 축소 시 이웃 그림 번짐 방지
            int cell = type switch
            {
                Dungeon.NodeType.Fight => 0,
                Dungeon.NodeType.Random => 1,
                Dungeon.NodeType.Rest => 2,
                Dungeon.NodeType.Shop => 3,
                Dungeon.NodeType.MidBoss => 4,
                Dungeon.NodeType.FinalBoss => 5,
                _ => -1
            };
            if (extra)
            {
                painting = extra.texture;
                var rect = extra.rect;
                aspect = rect.width / rect.height;
                tile = new Rect((rect.x+1)/painting.width, (rect.y+1)/painting.height,
                    (rect.width-2)/painting.width, (rect.height-2)/painting.height);
            }
            else if (illustrations && cell >= 0)
            {
                painting = illustrations;
                aspect = painting.width * 3f / (painting.height * 2);
                tile = new Rect((cell % 2 + .006f) / 2, (2 - cell / 2 + .012f) / 3, .988f / 2, .976f / 3);
            }
            else
            {
                painting = scenes != null && (uint)index < scenes.Length ? scenes[index] : null;
                aspect = 16f / 9f;
                tile = new Rect(0, 0, 1, 1);
            }
            raycastTarget = false;
            SetMaterialDirty();
            SetVerticesDirty();
        }

        public void SetPhase(float open, float enter)
        {
            if (open == reveal && enter == Phase) return;
            bool combat = kind is Dungeon.NodeType.Fight or Dungeon.NodeType.Elite or Dungeon.NodeType.Arena or Dungeon.NodeType.MidBoss or Dungeon.NodeType.FinalBoss;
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
            const int cols = 42, rows = 25;
            var area = rectTransform.rect;
            var center = area.min + new Vector2(RunMapLayout.Axis, area.height - RunMapLayout.ArtCenter);
            const float width = RunMapLayout.ArtWidth;
            float height = width / aspect;
            float zoom = 1 - .065f * (1 - reveal);
            for (int y = 0; y <= rows; y++)
            for (int x = 0; x <= cols; x++)
            {
                float u = x / (float)cols - .5f, v = y / (float)rows - .5f;
                float edge = Mathf.SmoothStep(0, 1, (.5f - Mathf.Abs(u)) / .12f)
                    * Mathf.SmoothStep(0, 1, (.5f - Mathf.Abs(v)) / .13f);
                var pos = center + new Vector2(u * width, v * height);
                var uv = tile.center + Vector2.Scale(tile.size, new Vector2(u, v)) * zoom;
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
