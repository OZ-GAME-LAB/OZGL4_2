using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    // 원본 스프라이트의 UV, 색, 마스크 유지
    [DisallowMultipleComponent]
    public sealed class BagExpressionMesh : BaseMeshEffect
    {
        [SerializeField] BagFace face;
        public BagFace Face => face;

        public override void ModifyMesh(VertexHelper mesh)
        {
            if (!IsActive() || !face || mesh.currentVertCount != 4) return;
            var pose = face.Pose;
            if (pose.Resting) return;

            bool iris = graphic == face.iris;
            bool eyelid = graphic == face.lid;
            int cols = iris ? 24 : 16;
            int rows = iris ? 16 : 10;
            UIVertex v = default, other = default;
            mesh.PopulateUIVertex(ref v, 0);
            mesh.PopulateUIVertex(ref other, 2);
            Vector2 start = v.position, size = other.position - v.position;
            Vector4 uv = v.uv0, span = other.uv0 - uv;
            mesh.Clear();
            for (int j = 0; j <= rows; j++)
            for (int i = 0; i <= cols; i++)
            {
                float u = (float)i / cols, t = (float)j / rows;
                float x = u*2-1, y = t*2-1;
                float dx = 0, dy = 0;
                if (iris)
                {
                    float r = Mathf.Sqrt(x*x+y*y);
                    float lens = 1-Ease(.32f,.94f,r);
                    dx = (pose.magnify+(pose.pupil-.22f*pose.squint)*lens)*x*size.x*.5f;
                    dy = (pose.magnify+(pose.pupil+.08f*pose.squint)*lens)*y*size.y*.5f;
                }
                else if (eyelid)
                {
                    float upper = (1-x*x)*(1-y*y)*Ease(-.54f,.18f,y);
                    dy = upper*(pose.wide*(1-pose.blink)*9.2f+pose.mouth*.97f+
                        pose.brow*(3.6f+8*x)-pose.squint*(4+7*x));
                }
                else
                {
                    float hook = 1-Ease(-.78f,.19f,x);
                    float lift = Mathf.SmoothStep(0,1,Mathf.Abs(x));
                    dy = (1-y*y)*(pose.smile*(4.1f*lift+2.8f*hook-2.2f)-pose.mouth*1.5f*(1-x*x));
                    dx = 1.3f*(1-x*x)*(1-y*y)*x*Mathf.Abs(pose.smile);
                }
                v.position = new Vector3(start.x+size.x*u+dx,start.y+size.y*t+dy,0);
                v.uv0 = new Vector4(uv.x+u*span.x, uv.y+t*span.y, uv.z, uv.w);
                mesh.AddVert(v);
                if (i == 0 || j == 0) continue;
                int k = j*(cols+1)+i;
                mesh.AddTriangle(k-cols-2,k-1,k);
                mesh.AddTriangle(k-cols-2,k,k-cols-1);
            }
        }

        static float Ease(float a,float b,float t) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
    }
}
