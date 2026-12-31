using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    // 가죽 띠, 테두리, 눈금은 같은 팔레트를 공유한다. 모드와 무관하게 원화의 배율은 한 축으로 정한다.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class HudTrim : MaskableGraphic
    {
        public enum Kind { Ribbon, Rule, Divider, Health, Experience, Settings=6, Portrait, Sun, Gear, Inlay, Tooltip }
        public Kind kind;
        public Texture2D source;
        public Rect region;

        internal void SetRegionX(float x)
        {
            if (region.x == x) return;
            region.x = x;
            SetVerticesDirty();
        }
        public override Texture mainTexture => source ? source : Texture2D.whiteTexture;

        int adventurer;
        internal int Adventurer => adventurer;
        internal static int NumberOf(PlayerStatus player) =>
            player && player.TryGetComponent(out PlayerAnimation visual) ? visual.Adventurer : 1;

        internal string ShowPortrait(int number)
        {
            var (asset, title) = number switch
            {
                2 => ("Clockwork02", "기계기사"),
                3 => ("Spellblade03", "마검사"),
                4 => ("Lucia04", "서큐버스"),
                5 => ("Berserker05", "광전사"),
                6 => ("Kunoichi06", "암살자"),
                _ => ("Adventurer01", "모험가")
            };
            if (number != adventurer)
            {
                var picture = Resources.Load<Texture2D>("GameLab/Adventurers/" + asset);
                if (picture)
                {
                    adventurer = number;
                    source = picture;
                    SetMaterialDirty();
                    SetVerticesDirty();
                }
            }
            return title;
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var box = rectTransform.rect;
            float w = box.width, h = box.height;
            if (w <= 0 || h <= 0) return;
            void Point(float x, float y, float u, float v, Color32 ink)
                => mesh.AddVert(new Vector3(box.xMin+x,box.yMax-y), color*(Color)ink, new Vector2(u,1-v));

            void Quad(float x, float y, float width, float height, Color32 a, Color32 b,
                float u = 0, float v = 0, float du = 1, float dv = 1, bool vertical = false)
            {
                int i = mesh.currentVertCount;
                Point(x,y,u,v,a);
                Point(x+width,y,u+du,v,vertical?a:b);
                Point(x+width,y+height,u+du,v+dv,b);
                Point(x,y+height,u,v+dv,vertical?b:a);
                mesh.AddTriangle(i,i+1,i+2);
                mesh.AddTriangle(i,i+2,i+3);
            }

            Color32 white = Color.white;
            Color32 gold = new(225,175,99,224), clear = new(186,129,66,0);
            switch (kind)
            {
                case Kind.Tooltip:
                    // 턴 표시의 네 모서리는 고정하고 중앙의 설정 구분 장식은 비운다.
                    void Row(float y,float size,float v,float span)
                    {
                        Quad(0,y,14,size,white,white,45f/576,v/320,14f/576,span/320);
                        Quad(14,y,w-28,size,white,white,62f/576,v/320,154f/576,span/320);
                        Quad(w-14,y,14,size,white,white,278f/576,v/320,14f/576,span/320);
                    }
                    Row(0,12,145,12);
                    Row(12,h-24,157,32);
                    Row(h-12,12,189,12);
                    break;
                case Kind.Inlay:
                    // 전투 명패 원본의 1배 좌표. 조각 사이의 투명 여백은 샘플링에서 제외한다.
                    Quad(0,0,w,h,white,white,region.x/576,region.y/320,region.width/576,region.height/320);
                    break;
                case Kind.Ribbon:
                    // CollectorsCase의 왼쪽 내피만 사용한다. 양 끝은 화면 위로 자연스럽게 사라진다.
                    float x0 = w*.08f, x1 = w*.945f;
                    float scale = w/.42f;
                    float height = scale*source.height/source.width;
                    void Piece(float x, float end, byte a, byte b)
                    {
                        var first = new Color32(168,153,195,a);
                        var last = new Color32(168,153,195,b);
                        Quad(x,0,end-x,h,first,last,.04f+x/scale,.32f,(end-x)/scale,h/height);
                    }
                    Piece(0,x0,0,233);
                    Piece(x0,x1,233,233);
                    Piece(x1,w,233,0);
                    break;
                case Kind.Rule:
                    Quad(0,0,w*.5f,h,clear,gold);
                    Quad(w*.5f,0,w*.5f,h,gold,clear);
                    break;
                case Kind.Divider:
                    Quad((w-1)*.5f,0,1,h*.5f,clear,gold,vertical:true);
                    Quad((w-1)*.5f,h*.5f,1,h*.5f,gold,clear,vertical:true);
                    int k = mesh.currentVertCount;
                    Point(w*.5f,h*.5f-5,0,0,white);
                    Point(w*.5f+5,h*.5f,0,0,gold);
                    Point(w*.5f,h*.5f+5,0,0,gold);
                    Point(w*.5f-5,h*.5f,0,0,gold);
                    mesh.AddTriangle(k,k+1,k+2);
                    mesh.AddTriangle(k,k+2,k+3);
                    break;
                case Kind.Health:
                case Kind.Experience:
                    bool hp = kind == Kind.Health;
                    Color32 light = hp ? new(255,193,142,255) : new(255,223,144,255);
                    Color32 core = hp ? new(248,122,72,255) : new(236,180,92,255);
                    Color32 low = hp ? new(166,55,35,255) : new(174,109,51,255);
                    Quad(0,0,w,h*.3f,light,core,vertical:true);
                    Quad(0,h*.3f,w,h*.7f,core,low,vertical:true);
                    break;
                case Kind.Gear:
                    // 단색 선으로 만든 설정 문양. 아이콘 크기가 달라져도 두 축을 같은 비율로 유지한다.
                    void Loop(bool teeth)
                    {
                        int first=mesh.currentVertCount;
                        for(int j=0;j<64;j++)
                        {
                            float a=j*Mathf.PI/32;
                            float x=Mathf.Cos(a),y=Mathf.Sin(a);
                            float r=teeth?(j%8 is 0 or 1 or 7 ? .49f:.404f):.189f;
                            Point(w*(.5f+r*x),h*(.5f+r*y),0,0,white);
                            Point(w*(.5f+(r-.058f)*x),h*(.5f+(r-.058f)*y),0,0,white);
                        }
                        for(int j=0;j<64;j++)
                        {
                            int p=first+j*2, next=first+((j+1)%64)*2;
                            mesh.AddTriangle(p,next,next+1);
                            mesh.AddTriangle(p,next+1,p+1);
                        }
                    }
                    Loop(true);
                    Loop(false);
                    break;
                case Kind.Portrait:
                case Kind.Sun:
                    bool sun = kind == Kind.Sun;
                    // 전신 원화(1024×1536) 왼쪽 위에서 잰 얼굴 중심과 원형 프레임 반경
                    var (px, py, radius) = adventurer switch
                    {
                        2 => (516f, 162f, 147f),
                        3 => (534f, 171f, 122f),
                        4 => (504f, 153f, 148f),
                        5 => (512f, 197f, 137f),
                        6 => (496f, 165f, 126f),
                        _ => (534f, 151f, 134f)
                    };
                    float cx = sun ? .127f : px/1024, cy = sun ? .5f : py/1536;
                    float rx = sun ? .119f : radius/1024, ry = rx*source.width/source.height;
                    Point(w*.5f,h*.5f,cx,cy,white);
                    for(int i=0;i<64;i++)
                    {
                        float a = i*Mathf.PI/32;
                        float dx = Mathf.Cos(a), dy = Mathf.Sin(a);
                        Point(w*(1+dx)*.5f,h*(1+dy)*.5f,cx+rx*dx,cy+ry*dy,white);
                        mesh.AddTriangle(0,i+1,(i+1)%64+1);
                    }
                    break;
                case Kind.Settings:
                    // 설정에서만 상자 경첩과 잠금쇠 자리에 같은 크기의 가죽 테두리를 잇는다.
                    const float cut=.047f;
                    const float edge=954f/1024f;
                    Quad(0,cut*h,w,h*(edge-cut),white,white,0,cut,1,edge-cut);
                    void Top(float start, float length, float uv) =>
                        Quad(w*start,0,w*length,h*cut,white,white,uv,0,length,cut);
                    Top(0,.15f,0);
                    Top(.15f,.10f,.41f);
                    Top(.25f,.50f,.25f);
                    Top(.75f,.10f,.49f);
                    Top(.85f,.15f,.85f);
                    void Bottom(int left, int right, int from)
                    {
                        float length=(right-left)/1536f;
                        Quad(w*(left/1536f),h*edge,w*length,h*(1-edge),white,white,from/1536f,edge,length,1-edge);
                    }
                    Bottom(0,337,0);
                    Bottom(337,482,521);
                    Bottom(482,1059,482);
                    Bottom(1059,1210,891);
                    Bottom(1210,1536,1210);
                    break;
            }
        }
    }
}
