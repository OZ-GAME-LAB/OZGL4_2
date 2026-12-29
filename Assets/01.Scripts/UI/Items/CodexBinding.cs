using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace GameLab.UI
{
    // A depth-tested book is drawn only during the transition. At rest the actual UI owns input.
    public sealed class CodexBinding : MonoBehaviour
    {
        public RawImage stage;
        public Image spread;
        public CanvasGroup[] contents;
        public Material material;
        public AnimationCurve hinge;
        public const float Opening=.92f, Closing=.62f;
        public bool Busy {get;private set;}
        public bool ClosingNow {get;private set;}
        UiRoot root;
        Mesh book;
        RenderTexture buffer;
        CommandBuffer commands;
        MaterialPropertyBlock parameters;
        AudioClip openSound,closeSound;
        Action returnTo;
        float time;
        TransitionClock timeline;
        bool sounded;

        public void Open(UiRoot ui)
        {
            root=ui;
            if(root.SkipTransition || !material || !material.shader.isSupported)return;
            if(!openSound)openSound=Resources.Load<AudioClip>("GameLab/BookOpen03");
            if(!closeSound)closeSound=Resources.Load<AudioClip>("GameLab/BookClose03");
            Begin(false,null);
        }
        public void Close(Action next)
        {
            if(Busy)return;
            if(TryGetComponent<CodexUnlocks>(out var unlocks) && unlocks.CancelPending())return;
            if(!root || root.SkipTransition || !material || !material.shader.isSupported){next();return;}
            Begin(true,next);
        }
        void Begin(bool close,Action next)
        {
            if(!book)book=Build();
            buffer=RenderTexture.GetTemporary(1920,1080,16,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Default,2);
            buffer.filterMode=FilterMode.Bilinear;
            buffer.wrapMode=TextureWrapMode.Clamp;
            commands=new CommandBuffer{name="Codex cover and leaves"};
            parameters??=new MaterialPropertyBlock();
            var rect=spread.rectTransform;
            // 펼친 책과 같은 좌표계로 표지 투영
            var space=stage.rectTransform;
            var size=space.rect.size;
            parameters.SetVector("_CanvasToClip",new Vector4(2/size.x,2/size.y,0,0));
            Vector2 min=space.InverseTransformPoint(rect.TransformPoint(rect.rect.min));
            Vector2 max=space.InverseTransformPoint(rect.TransformPoint(rect.rect.max));
            var center=(min+max)*.5f;
            parameters.SetVector("_Page",new Vector4((max.x-min.x)*.5f,max.y-min.y,center.x,center.y));
            stage.texture=buffer;
            stage.gameObject.SetActive(true);
            stage.transform.SetAsLastSibling();
            stage.transform.SetSiblingIndex(spread.transform.parent.GetSiblingIndex()+1);
            spread.enabled=false;
            time=0;
            timeline=close
                ? new TransitionClock(root.TransitionRate,Closing,(.09f*Closing,.94f*Closing,.45f))
                : new TransitionClock(root.TransitionRate,Opening,(.08f*Opening,.89f*Opening,.45f));
            sounded=false;
            returnTo=next;
            Busy=true;
            ClosingNow=close;
            root.inputBlocker.gameObject.SetActive(true);
            root.transition.alpha=0;
            Sample(0);
        }
        void Update()
        {
            if(!Busy)return;
            time+=timeline.Step(Mathf.Min(.065f,Time.unscaledDeltaTime));
            if(!root.IsBlocked || root.SkipTransition || time>=(ClosingNow?Closing:Opening)){Finish();return;}
            Sample(time);
        }
        public void Sample(float seconds)
        {
            if(!Busy)return;
            float duration=ClosingNow?Closing:Opening;
            float t=Mathf.Clamp01(seconds/duration);
            float p=ClosingNow?1-Mathf.InverseLerp(.09f,.94f,t):Mathf.InverseLerp(.08f,.89f,t);
            float angle=hinge.Evaluate(p);
            float visible=ClosingNow?1-Mathf.SmoothStep(0,1,t/.12f):Mathf.SmoothStep(0,1,(t-.74f)/.26f);
            foreach(var group in contents)group.alpha=visible;
            stage.color=new Color(1,1,1,ClosingNow?1-Mathf.SmoothStep(0,1,(t-.91f)/.09f):Mathf.SmoothStep(0,1,t/.10f));
            parameters.SetFloat("_Open",angle);
            commands.Clear();
            commands.SetRenderTarget(buffer);
            commands.ClearRenderTarget(true,true,Color.clear);
            commands.DrawMesh(book,Matrix4x4.identity,material,0,0,parameters);
            Graphics.ExecuteCommandBuffer(commands);
            if(!sounded && t>=(ClosingNow?.66f:.19f)){
                sounded=true;
                var clip = ClosingNow ? closeSound : openSound;
                var shared = root.style?.sounds?.items;
                root.Play(clip ? clip : ClosingNow ? shared?.latch : shared?.page);
            }
        }
        public void Finish()
        {
            if(!Busy)return;
            var next=returnTo;
            Release();
            next?.Invoke();
        }
        void Release()
        {
            if(!Busy)return;
            Busy=ClosingNow=false;
            returnTo=null;
            foreach(var group in contents)group.alpha=1;
            spread.enabled=true;
            stage.gameObject.SetActive(false);
            stage.texture=null;
            commands.Release();
            commands=null;
            RenderTexture.ReleaseTemporary(buffer);
            buffer=null;
            if(root)root.inputBlocker.gameObject.SetActive(false);
        }
        void OnDisable()=>Release();
        void OnDestroy(){if(book)Destroy(book);}

        static Mesh Build()
        {
            const int slices=64;
            var points=new List<Vector3>();
            var faces=new List<int>();
            var attributes=new List<Vector4>();
            void Vertex(float x,float y,float kind,float thickness){
                points.Add(new Vector3(x,y,0));
                attributes.Add(new Vector4(kind,0,thickness,0));
            }
            void Connect(int n){
                faces.Add(n-2);faces.Add(n-1);faces.Add(n);
                faces.Add(n);faces.Add(n-1);faces.Add(n+1);
            }
            void Surface(int kind,float thickness){
                int rows=kind==1?14:1;
                int columns=kind==1?slices:1;
                for(int row=0;row<rows;row++){
                    for(int i=0;i<=columns;i++){
                        float u=i/(float)columns;
                        Vertex(u,row/(float)rows,kind,thickness);
                        Vertex(u,(row+1f)/rows,kind,thickness);
                        if(i>0)Connect(points.Count-2);
                    }
                }
            }
            Surface(0,0);
            Surface(1,0);
            Surface(2,16);
            Surface(3,0);
            Vertex(.993f,.045f,4,0);Vertex(.993f,.045f,4,16);
            Vertex(.993f,.985f,4,0);Vertex(.993f,.985f,4,16);
            Connect(points.Count-2);
            var mesh=new Mesh{name="Journal boards and flyleaf",hideFlags=HideFlags.HideAndDontSave};
            mesh.SetVertices(points);
            mesh.SetUVs(0,attributes);
            mesh.SetTriangles(faces,0);
            mesh.UploadMeshData(true);
            return mesh;
        }
    }
}
