using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    // Draw just the four faces of the inlay. Leave the original atlas and its import settings intact.
    [RequireComponent(typeof(Image)),DisallowMultipleComponent]
    public sealed class WorkshopStud : BaseMeshEffect
    {
        public override void ModifyMesh(VertexHelper mesh)
        {
            if(!IsActive() || mesh.currentVertCount!=4)return;
            UIVertex low=default,high=default;
            mesh.PopulateUIVertex(ref low,0);
            mesh.PopulateUIVertex(ref high,2);
            mesh.Clear();
            Corner(.5f,.96f,.5f,.935f);
            Corner(.94f,.5f,.84f,.5f);
            Corner(.5f,.04f,.5f,.10f);
            Corner(.06f,.5f,.16f,.5f);
            mesh.AddTriangle(0,1,2);
            mesh.AddTriangle(0,2,3);

            void Corner(float x,float y,float u,float v)
            {
                var corner=low;
                corner.position=new Vector3(Mathf.Lerp(low.position.x,high.position.x,x),
                    Mathf.Lerp(low.position.y,high.position.y,y),low.position.z);
                corner.uv0=new Vector2(Mathf.Lerp(low.uv0.x,high.uv0.x,u),Mathf.Lerp(low.uv0.y,high.uv0.y,v));
                mesh.AddVert(corner);
            }
        }
    }
}
