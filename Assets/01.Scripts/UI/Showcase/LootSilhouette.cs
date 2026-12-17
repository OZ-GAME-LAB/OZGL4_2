using System.Collections.Generic;
using UnityEngine;

namespace GameLab.UI
{
    // 바닥에 그린 모델의 화면 윤곽과 픽셀별 깊이
    internal sealed class LootSilhouette
    {
        readonly List<Vector3> source=new();
        readonly List<int> triangles=new();
        Vector3[] projected;
        Mesh mesh;
        Matrix4x4 pose;
        Vector2 origin, lastPoint;
        float lens, gap, depth;
        bool dirty;

        public void Set(Mesh model,Matrix4x4 matrix,Vector2 center,float perspective)
        {
            if(mesh!=model){
                mesh=model;
                mesh.GetVertices(source);
                mesh.GetTriangles(triangles,0);
                if(projected==null || projected.Length<source.Count)projected=new Vector3[source.Count];
            }
            else if(pose.Equals(matrix) && origin.Equals(center) && lens==perspective)return;
            pose=matrix;
            origin=center;
            lens=perspective;
            dirty=true;
        }

        public void Measure(Vector2 point,out float distanceSquared,out float front)
        {
            if(dirty){
                for(int i=0;i<source.Count;i++){
                    var p=pose.MultiplyPoint3x4(source[i]);
                    projected[i]=p/(1+p.z*lens)-(Vector3)origin;
                }
            }
            if(dirty || !point.Equals(lastPoint)){
                dirty=false;
                lastPoint=point;
                gap=depth=float.PositiveInfinity;
                for(int i=0;i<triangles.Count;i+=3){
                    var a=projected[triangles[i]];
                    var b=projected[triangles[i+1]];
                    var c=projected[triangles[i+2]];
                    Test(point,a,b,c);
                }
            }
            distanceSquared=gap;
            front=depth;
        }

        void Test(Vector2 p,Vector3 a,Vector3 b,Vector3 c)
        {
            float pad=gap==0?0:InventoryPickButton.Padding;
            if(p.x+pad<Mathf.Min(a.x,Mathf.Min(b.x,c.x)) || p.x-pad>Mathf.Max(a.x,Mathf.Max(b.x,c.x)) ||
               p.y+pad<Mathf.Min(a.y,Mathf.Min(b.y,c.y)) || p.y-pad>Mathf.Max(a.y,Mathf.Max(b.y,c.y)))return;

            Vector2 ab=b-a, ac=c-a, ap=p-(Vector2)a;
            float det=Cross(ab,ac);
            if(Mathf.Abs(det)>1e-6f){
                float u=Cross(ap,ac)/det, v=Cross(ab,ap)/det;
                if(u>=0 && v>=0 && u+v<=1){
                    float z=a.z+u*(b.z-a.z)+v*(c.z-a.z);
                    depth=gap==0?Mathf.Min(depth,z):z;
                    gap=0;
                    return;
                }
            }
            if(gap==0)return;
            Edge(p,a,b);
            Edge(p,b,c);
            Edge(p,c,a);
        }

        static float Cross(Vector2 a,Vector2 b)=>a.x*b.y-a.y*b.x;

        void Edge(Vector2 p,Vector3 a,Vector3 b)
        {
            Vector2 edge=b-a, offset=p-(Vector2)a;
            float t=edge.sqrMagnitude>0?Mathf.Clamp01(Vector2.Dot(offset,edge)/edge.sqrMagnitude):0;
            float d=(offset-edge*t).sqrMagnitude;
            if(d>=gap)return;
            gap=d;
            depth=a.z+t*(b.z-a.z);
        }
    }
}
