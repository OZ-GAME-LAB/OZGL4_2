using System;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    // Small light patches and wind trails. Written directly into one dynamic mesh.
    // The same Z buffer as the hinge solids keeps the backlight behind the cutwork.
    internal sealed class ReliefMist : IDisposable
    {
        const int MaxPatches=1408;
        const MeshUpdateFlags flags=MeshUpdateFlags.DontRecalculateBounds|MeshUpdateFlags.DontValidateIndices;
        [StructLayout(LayoutKind.Sequential)]
        struct Vertex {public Vector3 point;public Color32 dye;public Vector3 tag;}
        readonly Vertex[] vertices=new Vertex[MaxPatches*4];
        internal readonly Mesh buffer;
        int count;
        internal bool Ready=>count!=0;
        readonly Bounds bounds=new Bounds(new Vector3(525,720,0),Vector3.one*4150);
        public ReliefMist(string id)
        {
            buffer=new Mesh{name=id+" • highlights",hideFlags=HideFlags.HideAndDontSave};
            buffer.MarkDynamic();
            buffer.SetVertexBufferParams(vertices.Length,
                new VertexAttributeDescriptor(VertexAttribute.Position,VertexAttributeFormat.Float32,3),
                new VertexAttributeDescriptor(VertexAttribute.Color,VertexAttributeFormat.UNorm8,4),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord0,VertexAttributeFormat.Float32,3));
            ushort[] ix=new ushort[MaxPatches*6];
            for(int i=0;i<MaxPatches;i++){
                int o=i*6,n=i*4;
                ix[o]=(ushort)n;ix[o+1]=(ushort)(n+1);ix[o+2]=(ushort)(n+2);
                ix[o+3]=(ushort)n;ix[o+4]=(ushort)(n+2);ix[o+5]=(ushort)(n+3);
            }
            buffer.SetIndexBufferParams(ix.Length,IndexFormat.UInt16);
            buffer.SetIndexBufferData(ix,0,0,ix.Length,flags);
            buffer.subMeshCount=1;
            buffer.bounds=bounds;
        }
        public void Dispose(){if(buffer)UnityEngine.Object.Destroy(buffer);}
        internal void Begin(){count=0;}
        void V(float x,float y,float z,float u,float v,int type,Color32 c)
        {
            vertices[count++]=new Vertex{point=new Vector3(x,y,z),dye=c,tag=new Vector3(u,v,type)};
        }
        internal void Patch(float x,float y,float z,float w,float h,float angle,int type,Color dye,float a)
        {
            if(a<.003f||count>=vertices.Length)return;
            float c=Cos(angle),s=Sin(angle),dx=w*c,dy=w*s,ix=-h*s,iy=h*c;
            dye.a=a;Color32 rgb=dye;
            V(x-dx-ix,y-dy-iy,z,-1,-1,type,rgb);
            V(x+dx-ix,y+dy-iy,z,1,-1,type,rgb);
            V(x+dx+ix,y+dy+iy,z,1,1,type,rgb);
            V(x-dx+ix,y-dy+iy,z,-1,1,type,rgb);
        }
        internal void Dot(float x,float y,float z,float w,float h,Color dye,float a,float angle=0)
            =>Patch(x,y,z,w,h,angle,0,dye,a);
        internal void Star(float x,float y,float z,float r,float angle,Color dye,float a,float stretch=1)
        {
            if(a<.003f)return;
            Patch(x,y,z,r*1.12f,r*1.12f,0,4,dye,.58f*a);
            Patch(x,y,z,r*.19f,r,angle,1,dye,.91f*a);
            Patch(x,y,z,r*stretch*.89f,r*.167f,angle,1,dye,.91f*a);
            Patch(x,y,z,r*.23f,r*.23f,0,4,new Color(1,.965f,.89f),a);
        }
        internal void Trail(Vector3 from,Vector3 to,float start,float end,float z,float width,Color c,float strength)
        {
            if(strength<.003f||count>=vertices.Length)return;
            c.a=strength;Color32 dye=c;
            float r=width*(.28f+.72f*Sin(PI*start)),s=width*(.28f+.72f*Sin(PI*end));
            float ax=Sin(from.z)*r,ay=Cos(from.z)*r,bx=Sin(to.z)*s,by=Cos(to.z)*s;
            V(from.x+ax,from.y-ay,z,start,-1,2,dye);
            V(from.x-ax,from.y+ay,z,start,1,2,dye);
            V(to.x-bx,to.y+by,z,end,1,2,dye);
            V(to.x+bx,to.y-by,z,end,-1,2,dye);
        }
        internal void End()
        {
            if(!Ready)return;
            buffer.SetVertexBufferData(vertices,0,0,count,0,flags);
            buffer.SetSubMesh(0,new SubMeshDescriptor(0,count/4*6){bounds=bounds,vertexCount=count},flags);
        }
    }
}
