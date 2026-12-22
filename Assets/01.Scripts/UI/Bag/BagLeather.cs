using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    [DisallowMultipleComponent, RequireComponent(typeof(Image))]
    public sealed class BagLeather : BaseMeshEffect
    {
        public enum Section { Flap, LeftFlap, Wall, PocketSeam, Pocket, Medal }
        [SerializeField] Section section;
        BagDeformation pose;

        internal void Bind(BagDeformation deformation)
        {
            pose = deformation;
            graphic.SetVerticesDirty();
        }

        internal void Refresh(bool all)
        {
            if (all || section is Section.Flap or Section.LeftFlap or Section.Medal)
                graphic.SetVerticesDirty();
        }

        public override void ModifyMesh(VertexHelper mesh)
        {
            if (!IsActive() || pose==null || mesh.currentVertCount!=4) return;
            var rect = graphic.rectTransform;
            var local = rect.rect;
            if (local.width<=0 || local.height<=0) return;
            bool flap = section is Section.Flap or Section.LeftFlap;
            bool wall = section==Section.Wall;
            bool medal = section==Section.Medal;
            int columns = Mathf.Max(3, Mathf.CeilToInt(local.width/(medal || section==Section.LeftFlap ? 6 : 13)));
            int rows = Mathf.Max(3, Mathf.CeilToInt(local.height/(flap || medal ? 6 : 8)));

            // 각 패널의 좌상단을 공통 가죽 좌표로 변환
            float left = rect.anchoredPosition.x+local.xMin;
            float top = -rect.anchoredPosition.y-local.yMax;
            if (wall) top += pose.BodyTop;
            if (section is Section.PocketSeam or Section.Pocket) top += pose.PocketTop;
            float height = wall ? local.height-pose.Fold : local.height;
            if (height<=0){mesh.Clear();return;}

            // Let the sliding lining disappear under the shoulder. Trim only
            // the exposed corners, keeping the source texel at each cut vertex.
            bool under = pose.SeparateMedal && pose.Fold>0 &&
                (wall || section is Section.Pocket or Section.PocketSeam);
            float contact = under ? Mathf.SmoothStep(0,1,pose.Fold/52) : 0;
            bool hook = pose.SeparateMedal && flap && top+height > pose.BodyTop+54;
            if (under && top<pose.BodyTop+40){
                rows=Mathf.Max(rows,Mathf.CeilToInt(Mathf.Min(height,42)/2.8f)+Mathf.CeilToInt(height/8));
            }
            UIVertex v = default;
            mesh.PopulateUIVertex(ref v, 0);
            var min = v.uv0;
            mesh.PopulateUIVertex(ref v, 2);
            var max = v.uv0;
            Color32 dye = v.color;
            mesh.Clear();
            for (int row=0; row<=rows; row++){
                float fy = row/(float)rows;
                float y = height*fy;
                float sample = fy;
                if (wall){
                    // 접을 때 옆면을 덮개 안쪽으로 수납
                    float u = Mathf.Clamp01(fy/.95f);
                    float slide = Mathf.Lerp(pose.Slide, 1, u*u*(3-2*u));
                    sample = Mathf.Clamp01((y+pose.Fold*slide)/local.height);
                    y += .42f*(2*fy-1)*Mathf.Min(1, height/4);
                } else if (flap){
                    float u = Mathf.Clamp01((fy-.92f)/.08f);
                    y += .45f*u*u*(3-2*u);
                } else if (section==Section.PocketSeam){
                    // 펼칠 때 가죽 아래선과 밑단 사이의 반투명 틈
                    y += Mathf.Lerp(-.6f,1.25f,fy);
                }
                v.uv0.y = Mathf.Lerp(max.y, min.y, sample);
                float depth = top+y-pose.BodyTop;
                if (under && depth < 4)
                    y-=contact*1.2f*(1-Mathf.SmoothStep(0,1,depth/4));
                float cut = Mathf.Lerp(320f,pose.ShoulderSpan-2f+Mathf.Max(0,depth)*.94f,contact);
                float lip = hook ? Mathf.Max(0,depth)*Mathf.SmoothStep(0,1,pose.Fold/52) : 0;
                for (int col=0; col<=columns; col++){
                    float fx = col/(float)columns;
                    float px = left+local.width*fx;
                    if (under && depth<44) {
                        float reach = Mathf.Abs(px-240);
                        float trim = Mathf.Min(reach,cut);
                        px = 240+Mathf.Sign(px-240)*trim;
                        fx = Mathf.Clamp01((px-left)/local.width);
                        float shade = 1-.29f*contact*Mathf.SmoothStep(0,1,(trim-160)/31)*
                            (1-Mathf.SmoothStep(0,1,(depth+1)/17));
                        v.color=new Color32((byte)(dye.r*shade),(byte)(dye.g*shade),(byte)(dye.b*shade),dye.a);
                    } else v.color=dye;
                    var p = pose.Warp(new Vector2(px, top+y-lip), medal);
                    p.y += lip;
                    v.position = new Vector3(local.xMin+p.x-left, local.yMax-(p.y-top));
                    v.uv0.x = Mathf.Lerp(min.x, max.x, fx);
                    mesh.AddVert(v);
                    if (col==0 || row==0) continue;
                    int i = row*(columns+1)+col;
                    int corner = i-columns-2;
                    mesh.AddTriangle(corner, corner+1, i);
                    mesh.AddTriangle(i, i-1, corner);
                }
            }
        }
    }
}
