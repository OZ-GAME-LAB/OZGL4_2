using UnityEngine;
using UnityEngine.UI;
namespace GameLab.UI
{
    public sealed class BagFootprint : BaseMeshEffect, ICanvasRaycastFilter
    {
        public BagItemView item;
#if UNITY_EDITOR
        // A scene sample has no live inventory or grid after a domain reload.
        [SerializeField, HideInInspector] Vector2Int[] sampleCells;
        Vector2Int[] Cells=>Application.isPlaying?item.entry?.cells:sampleCells;
        float Pitch {
            get {
                if(Application.isPlaying)return item.owner.Pitch;
                // Gallery frames span the occupied columns minus the two outer insets.
                int columns=1;
                foreach(var cell in sampleCells)columns=Mathf.Max(columns,cell.x+1);
                return (graphic.rectTransform.rect.width+BagGrid.ItemGap)/columns;
            }
        }
#else
        Vector2Int[] Cells=>item.entry?.cells;
        float Pitch=>item.owner.Pitch;
#endif
        public bool HasShape=>item && Cells is { Length: > 0 };
        public bool Occupied(Vector2Int cell){
            if(!HasShape)return true;
            foreach(var xy in Cells)if(xy==cell)return true;
            return false;
        }
        public bool IsRaycastLocationValid(Vector2 screenPoint,Camera camera){
            if(!HasShape)return true;
            var t=(RectTransform)transform;
            if(!RectTransformUtility.ScreenPointToLocalPointInRectangle(t,screenPoint,camera,out var q))return false;
            float pitch=Pitch;
            return Occupied(new Vector2Int(Mathf.FloorToInt((q.x-t.rect.xMin+BagGrid.ItemInset)/pitch),Mathf.FloorToInt((t.rect.yMax-q.y+BagGrid.ItemInset)/pitch)));
        }
        public override void ModifyMesh(VertexHelper mesh){
            if(!IsActive()||!HasShape)return;
            var rect=((RectTransform)transform).rect;
            float pitch=Pitch;
            var box=UnityEngine.Sprites.DataUtility.GetOuterUV(item.frame.sprite);
            mesh.Clear();
            if((!Application.isPlaying || item.entry.appearance!=null) && item.frame.sprite.border!=Vector4.zero){
                DrawPocket(mesh,rect,pitch,box);
                return;
            }
            foreach(var xy in Cells){
                int i=mesh.currentVertCount;
                var x=rect.xMin+xy.x*pitch;var y=rect.yMax-xy.y*pitch;float d=pitch-BagGrid.ItemGap;
                var c=item.frame.color;
                mesh.AddVert(new Vector3(x,y-d),c,new Vector2(box.x,box.y));
                mesh.AddVert(new Vector3(x,y),c,new Vector2(box.x,box.w));
                mesh.AddVert(new Vector3(x+d,y),c,new Vector2(box.z,box.w));
                mesh.AddVert(new Vector3(x+d,y-d),c,new Vector2(box.z,box.y));
                mesh.AddTriangle(i,i+1,i+2);mesh.AddTriangle(i,i+2,i+3);
            }
        }

        // Share the lining between occupied neighbours. Only the outside of the shape has metal trim.
        void DrawPocket(VertexHelper mesh,Rect rect,float pitch,Vector4 outer)
        {
            var frame=item.frame;
            var inner=UnityEngine.Sprites.DataUtility.GetInnerUV(frame.sprite);
            var border=frame.sprite.border/(frame.pixelsPerUnit*frame.pixelsPerUnitMultiplier);
            foreach(var cell in Cells){
                bool l=Occupied(cell+Vector2Int.left), r=Occupied(cell+Vector2Int.right);
                bool b=Occupied(cell+Vector2Int.up), t=Occupied(cell+Vector2Int.down);
                bool bl=l && b && !Occupied(cell+new Vector2Int(-1,1));
                bool br=r && b && !Occupied(cell+new Vector2Int(1,1));
                bool tl=l && t && !Occupied(cell+new Vector2Int(-1,-1));
                bool tr=r && t && !Occupied(cell+new Vector2Int(1,-1));
                float x=rect.xMin+cell.x*pitch, y=rect.yMax-cell.y*pitch;
                float x0=x-(l?BagGrid.ItemInset:0), x1=x+pitch-BagGrid.ItemGap+(r?BagGrid.ItemInset:0);
                float y0=y-pitch+BagGrid.ItemGap-(b?BagGrid.ItemInset:0), y1=y+(t?BagGrid.ItemInset:0);
                var xs=new Vector4(x0,l?x0:x0+border.x,r?x1:x1-border.z,x1);
                var ys=new Vector4(y0,b?y0:y0+border.y,t?y1:y1-border.w,y1);
                var us=new Vector4(outer.x,inner.x,inner.z,outer.z);
                var vs=new Vector4(outer.y,inner.y,inner.w,outer.w);
                // Reserve only the concave corners. Keep the lining UV continuous on each side.
                void Split(ref Vector4 axis,ref Vector4 uv,float start,float end){
                    float lo=axis.y,hi=axis.z;
                    float a=uv.y,b=uv.z;
                    if(start>0){
                        axis.y=lo+start;
                        uv.x=a;uv.y=Mathf.Lerp(a,b,Mathf.InverseLerp(lo,hi,axis.y));
                    }
                    if(end>0){
                        axis.z=hi-end;
                        uv.w=b;uv.z=Mathf.Lerp(a,b,Mathf.InverseLerp(lo,hi,axis.z));
                    }
                }
                Split(ref xs,ref us,bl||tl?border.x+BagGrid.ItemInset:0,br||tr?border.z+BagGrid.ItemInset:0);
                Split(ref ys,ref vs,bl||br?border.y+BagGrid.ItemInset:0,tl||tr?border.w+BagGrid.ItemInset:0);
                // Pass the same neighbour flags used by the trim to the lining.
                int neighbours=(l?1:0)|(r?2:0)|(b?4:0)|(t?8:0);
                void Vertex(float px,float py,float u,float v){
                    float sx=(px-x+BagGrid.ItemInset)/pitch,sy=(py-y+pitch-BagGrid.ItemInset)/pitch;
                    mesh.AddVert(new Vector3(px,py),frame.color,new Vector4(u,v,2*(neighbours+1)+sy,sx));
                }
                int first=mesh.currentVertCount;
                for(int j=0;j<4;j++)
                for(int i=0;i<4;i++)Vertex(xs[i],ys[j],us[i],vs[j]);
                for(int j=0;j<3;j++)
                for(int i=0;i<3;i++){
                    if(xs[i+1]<=xs[i] || ys[j+1]<=ys[j])continue;
                    if((j==0 && (i==0 && bl || i==2 && br)) ||
                       (j==2 && (i==0 && tl || i==2 && tr)))continue;
                    int v=first+4*j+i;
                    mesh.AddTriangle(v,v+4,v+5);
                    mesh.AddTriangle(v,v+5,v+1);
                }
                // Mitre the two adjacent strips on one shared diagonal, leaving the gutter open.
                void Join(bool left,bool bottom){
                    float cx=left?x0:x1,cy=bottom?y0:y1;
                    float ex=cx+(left?BagGrid.ItemInset:-BagGrid.ItemInset),ey=cy+(bottom?BagGrid.ItemInset:-BagGrid.ItemInset);
                    float ix=left?xs.y:xs.z,iy=bottom?ys.y:ys.z;
                    float u=left?outer.x:outer.z,v=bottom?outer.y:outer.w;
                    float ui=left?inner.x:inner.z,vi=bottom?inner.y:inner.w;
                    float across=left?inner.z:inner.x,along=bottom?inner.w:inner.y;
                    int k=mesh.currentVertCount;
                    Vertex(ex,cy,u,along);Vertex(ix,cy,ui,along);
                    Vertex(ix,iy,ui,along);Vertex(ex,ey,u,along);
                    Vertex(cx,ey,across,v);Vertex(ex,ey,across,v);
                    Vertex(ix,iy,across,vi);Vertex(cx,iy,across,vi);
                    for(int n=k;n<k+8;n+=4){
                        mesh.AddTriangle(n,n+1,n+2);
                        mesh.AddTriangle(n,n+2,n+3);
                    }
                }
                if(bl)Join(true,true);
                if(br)Join(false,true);
                if(tl)Join(true,false);
                if(tr)Join(false,false);
            }
        }
    }
}
