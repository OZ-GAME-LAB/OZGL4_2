using UnityEngine;
using UnityEngine.UI;
namespace GameLab.UI
{
    public sealed class BagFootprint : BaseMeshEffect, ICanvasRaycastFilter
    {
        public BagItemView item;
        public bool HasShape=>item&&item.entry!=null&&item.entry.cells!=null&&item.entry.cells.Length>0;
        public bool Occupied(Vector2Int cell){
            if(!HasShape)return true;
            foreach(var xy in item.entry.cells)if(xy==cell)return true;
            return false;
        }
        public bool IsRaycastLocationValid(Vector2 screenPoint,Camera camera){
            if(!HasShape)return true;
            var t=(RectTransform)transform;
            if(!RectTransformUtility.ScreenPointToLocalPointInRectangle(t,screenPoint,camera,out var q))return false;
            float pitch=item.owner.Pitch;
            return Occupied(new Vector2Int(Mathf.FloorToInt((q.x-t.rect.xMin+2)/pitch),Mathf.FloorToInt((t.rect.yMax-q.y+2)/pitch)));
        }
        public override void ModifyMesh(VertexHelper mesh){
            if(!IsActive()||!HasShape)return;
            var rect=((RectTransform)transform).rect;
            float pitch=item.owner.Pitch;
            var box=UnityEngine.Sprites.DataUtility.GetOuterUV(item.frame.sprite);
            mesh.Clear();
            foreach(var xy in item.entry.cells){
                int i=mesh.currentVertCount;
                var x=rect.xMin+xy.x*pitch;var y=rect.yMax-xy.y*pitch;float d=pitch-4;
                var c=item.frame.color;
                mesh.AddVert(new Vector3(x,y-d),c,new Vector2(box.x,box.y));
                mesh.AddVert(new Vector3(x,y),c,new Vector2(box.x,box.w));
                mesh.AddVert(new Vector3(x+d,y),c,new Vector2(box.z,box.w));
                mesh.AddVert(new Vector3(x+d,y-d),c,new Vector2(box.z,box.y));
                mesh.AddTriangle(i,i+1,i+2);mesh.AddTriangle(i,i+2,i+3);
            }
        }
    }
}
