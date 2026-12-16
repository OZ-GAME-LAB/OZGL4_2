using UnityEngine;
using UnityEngine.Sprites;
using UnityEngine.UI;

namespace GameLab.UI
{
    // A nine-slice keeps corners intact. An extra fixed band protects a crest or studs on the rails.
    [RequireComponent(typeof(Image)), DisallowMultipleComponent]
    public sealed class OrnamentedFrame : BaseMeshEffect
    {
        [Tooltip("Fixed central bands in source pixels. Zero uses the standard slice on that axis.")]
        public Vector2 centerPixels;

        readonly Vector2[] columns=new Vector2[6], rows=new Vector2[6];

        // Each knot is shared by adjacent cells, including its UV. No overlapping edges or inset gaps.
        static int Knots(Vector2[] points,float start,float end,float first,float last,float band,
            float size,float uvStart,float uvEnd,float scale)
        {
            float uvScale=(uvEnd-uvStart)/size;
            points[0]=new Vector2(start,uvStart);
            points[1]=new Vector2(start+first*scale,uvStart+first*uvScale);
            int n=2;
            if(band>0){
                var mid=new Vector2((start+end)*.5f,(uvStart+uvEnd)*.5f);
                var half=new Vector2(scale,uvScale)*(band*.5f);
                points[n++]=mid-half;
                points[n++]=mid+half;
            }
            points[n++]=new Vector2(end-last*scale,uvEnd-last*uvScale);
            points[n++]=new Vector2(end,uvEnd);
            return n;
        }

        public override void ModifyMesh(VertexHelper mesh)
        {
            if(!IsActive() || !(graphic is Image image) || image.type!=Image.Type.Sliced)return;
            var sprite=image.overrideSprite;
            if(!sprite || sprite.border==Vector4.zero || centerPixels==Vector2.zero)return;
            var rect=image.GetPixelAdjustedRect();
            var size=sprite.rect.size;
            var b=sprite.border;
            var uv=DataUtility.GetOuterUV(sprite);
            float fixedWidth=2*Mathf.Max(b.x,b.z)+centerPixels.x;
            float fixedHeight=2*Mathf.Max(b.y,b.w)+centerPixels.y;
            if(rect.width<=0 || rect.height<=0 || fixedWidth>size.x || fixedHeight>size.y)return;
            float scale=1/(image.pixelsPerUnit*image.pixelsPerUnitMultiplier);
            if(fixedWidth>0)scale=Mathf.Min(scale,rect.width/fixedWidth);
            if(fixedHeight>0)scale=Mathf.Min(scale,rect.height/fixedHeight);
            int nx=Knots(columns,rect.xMin,rect.xMax,b.x,b.z,centerPixels.x,size.x,uv.x,uv.z,scale);
            int ny=Knots(rows,rect.yMin,rect.yMax,b.y,b.w,centerPixels.y,size.y,uv.y,uv.w,scale);
            mesh.Clear();
            for(int j=0;j<ny;j++)
            for(int i=0;i<nx;i++)
                mesh.AddVert(new Vector3(columns[i].x,rows[j].x),image.color,new Vector2(columns[i].y,rows[j].y));
            for(int j=0;j<ny-1;j++)
            for(int i=0;i<nx-1;i++){
                if(!image.fillCenter && i>0 && i<nx-2 && j>0 && j<ny-2)continue;
                int k=j*nx+i;
                mesh.AddTriangle(k,k+nx,k+nx+1);
                mesh.AddTriangle(k,k+nx+1,k+1);
            }
        }
    }
}
