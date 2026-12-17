using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace GameLab.UI
{
    // 보상 전용 투영과 그림자. 바닥 좌표는 InventoryDropStage 기준
    internal sealed class RunLootView : IDisposable
    {
        const int Shadow=0,Blur=1,Surface=2,Sparks=3;
        const float Lens=1f/1750f;
        static readonly int Center=Shader.PropertyToID("_LootCenter");
        static readonly int Mask=Shader.PropertyToID("_LootMask");
        static readonly int Temp=Shader.PropertyToID("_LootTemp");
        static readonly int Smooth=Shader.PropertyToID("_LootSmooth");
        static readonly int Frame=Shader.PropertyToID("_Frame");
        static readonly int Pose=Shader.PropertyToID("_Pose");
        static readonly int Style=Shader.PropertyToID("_Style");
        static readonly int Source=Shader.PropertyToID("_Source");
        static readonly int Base=Shader.PropertyToID("_MainTex");
        static readonly int Bump=Shader.PropertyToID("_NormalTex");
        static readonly int Metal=Shader.PropertyToID("_SurfaceTex");
        static readonly int Finish=Shader.PropertyToID("_Finish");
        static readonly int Burst=Shader.PropertyToID("_Burst");
        internal static readonly Quaternion Pitch=Quaternion.Euler(-54,0,0);
        internal static readonly Vector3 Up=Pitch*Vector3.up;
        readonly CommandBuffer shade=new(){name="전리품 그림자"};
        readonly CommandBuffer draw=new(){name="전리품 입체 조명"};
        readonly MaterialPropertyBlock props=new();
        readonly RawImage output;
        readonly RenderTexture target;
        readonly Material material;
        readonly Vector4 screen;
        readonly int w,h;
        readonly float softness;
        bool disposed;
        Vector2 center;

        internal RunLootView(RawImage image,Material shader,bool pile=false)
        {
            output=image;
            material=shader;
            Vector2 area=image.rectTransform.rect.size;
            screen=new Vector4(2/area.x,2/area.y,Lens,86);
            int scale=pile?2:1;
            target=RenderTexture.GetTemporary(Mathf.RoundToInt(area.x)*scale,Mathf.RoundToInt(area.y)*scale,
                24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Default,2);
            target.filterMode=FilterMode.Bilinear;
            target.wrapMode=TextureWrapMode.Clamp;
            image.texture=target;
            image.enabled=true;
            w=target.width/2;
            h=target.height/2;
            softness=pile?2.15f:1.57f;
        }

        internal void Begin(Vector2 origin=default)
        {
            center=origin;
            shade.Clear();
            draw.Clear();
            shade.GetTemporaryRT(Temp,w,h,0,FilterMode.Bilinear,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear);
            shade.GetTemporaryRT(Smooth,w,h,0,FilterMode.Bilinear,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear);
            shade.SetRenderTarget(Temp);
            shade.ClearRenderTarget(false,true,Color.clear);
            draw.SetRenderTarget(target);
        }

        void Filter(int input,Vector2 step,bool last)
        {
            shade.SetGlobalTexture(Mask,input);
            props.Clear();
            props.SetVector(Frame,new Vector4(step.x,step.y,last?1:0,0));
            shade.DrawProcedural(Matrix4x4.identity,material,Blur,MeshTopology.Triangles,6,1,props);
        }

        internal void Present()
        {
            shade.SetRenderTarget(Smooth);
            Filter(Temp,new Vector2(softness/w,0),false);
            shade.SetRenderTarget(target);
            shade.ClearRenderTarget(true,true,Color.clear);
            Filter(Smooth,new Vector2(0,softness/h),true);
            shade.ReleaseTemporaryRT(Temp);
            shade.ReleaseTemporaryRT(Smooth);
            Graphics.ExecuteCommandBuffer(shade);
            Graphics.ExecuteCommandBuffer(draw);
        }

        internal void Submit(Mesh mesh,int sub,Material skin,Matrix4x4 pose,Vector4 style,
            Vector4 source=default,Vector4 finish=default,bool cast=true)
        {
            props.Clear();
            props.SetMatrix(Pose,pose);
            props.SetVector(Frame,screen);
            props.SetVector(Center,center);
            props.SetVector(Style,style);
            props.SetVector(Source,source);
            props.SetVector(Finish,finish);
            if(skin){
                props.SetTexture(Base,skin.GetTexture(Base));
                props.SetTexture(Bump,skin.GetTexture(Bump));
                props.SetTexture(Metal,skin.GetTexture(Metal));
            }
            if(cast)shade.DrawMesh(mesh,Matrix4x4.identity,material,sub,Shadow,props);
            draw.DrawMesh(mesh,Matrix4x4.identity,material,sub,Surface,props);
        }

        internal void Dust(Vector4 source,float t,bool exit,int grade)
        {
            if(t<0 || t>=1.08f)return;
            props.Clear();
            props.SetVector(Frame,screen);
            props.SetVector(Center,center);
            props.SetVector(Source,source);
            props.SetVector(Burst,new Vector4(t,exit?1:0,grade+source.x,0));
            draw.DrawProcedural(Matrix4x4.identity,material,Sparks,MeshTopology.Triangles,(exit?40:16)*6+grade*24,1,props);
        }

        internal static Vector3 Ground(Vector2 xy,float height=0)
        {
            float z=(86-height+Up.y*xy.y)/(-Up.z-Up.y*xy.y*Lens);
            float q=1+z*Lens;
            return new Vector3(xy.x*q,xy.y*q,z);
        }
        internal static float Magnification(Vector3 p)=>1+p.z*Lens;
        internal static Vector3 Arc(Vector2 from,Vector3 end,float t,float height,float drift)
        {
            float arc=4*t*(1-t);
            float travel=t*t*(2-t);
            var p=Vector3.Lerp(new Vector3(from.x,from.y,-9),end,travel);
            return p+(Up*height+Vector3.right*drift*t)*arc;
        }

        // 원근을 반영한 화면 정점과 바닥 사이의 포물선
        static Vector3 Launch(Vector2 from,Vector3 end,float t,float radius,int index)
        {
            Vector2 target=(Vector2)end/Magnification(end);
            float peak=Mathf.Max(Mathf.Max(from.y,target.y)+8,287-radius*.91f-index%3*6);
            float rise=Mathf.Sqrt(peak-from.y);
            float fall=Mathf.Sqrt(peak-target.y);
            float delta=Mathf.Lerp(-rise,fall,t);
            float y=peak-delta*delta;
            float bend=(index%2==0?1:-1)*(28+index%3*17);
            float x=Mathf.Lerp(from.x,target.x,t*(.70f+.30f*t))+bend*4*t*(1-t);
            float z=Mathf.Lerp(-9,end.z,t)+Up.z/Up.y*(y-Mathf.Lerp(from.y,target.y,t));
            float q=1+z*Lens;
            return new Vector3(x*q,y*q,z);
        }

        internal void Item(InventoryPickButton pick,Vector2 xy,float height,int index,Vector2 origin,float age)
        {
            var art=pick.Appearance;
            var mesh=art.model;
            var size=mesh.bounds.size;
            var rot=pick.surface.Rotation;
            float scale=pick.surface.Length/Mathf.Max(size.x,size.y);
            float t=Mathf.Clamp01(age/Flight);
            if(t<=0)return;
            var end=Ground(xy,height);
            float side=index%2==0?1:-1;
            var p=Launch(origin,end,t,size.magnitude*scale*.5f,index);
            float bounce=Mathf.Clamp01((age-Flight)/.145f);
            p+=Up*(12*Mathf.Sin(Mathf.PI*bounce));
            float rem=(1-t)*(1-t);
            rot=Quaternion.Euler(255*rem,side*117*rem,side*171*rem)*rot;
            float raised=Mathf.SmoothStep(.12f,.83f,t/.46f);
            float land=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.54f,.90f,t));
            scale*=Mathf.Lerp(Magnification(p)*raised,Magnification(end),land);
            var pose=Matrix4x4.TRS(p,rot,Vector3.one*scale)*Matrix4x4.Translate(-mesh.bounds.center);
            pick.SetProjection(mesh,pose,xy,Lens);
            Submit(mesh,0,art.modelMaterial,pose,new Vector4(0,pick.surface.Focused?1:0,0,0));
        }
        internal const float Flight=1.04f;
        public void Dispose()
        {
            if(disposed)return;
            disposed=true;
            if(output){output.enabled=false;output.texture=null;}
            shade.Release();
            draw.Release();
            RenderTexture.ReleaseTemporary(target);
        }
    }
}
