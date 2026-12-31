using System;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace GameLab.UI
{
    // Local-space solids, joint hierarchy and two actions with held poses. Only changing channels
    // are stored. The rest come from each hinge's bind transform.
    internal sealed partial class BagRelief : IDisposable
    {
        const int Fields=11, Signals=20;
        const MeshUpdateFlags Fast=MeshUpdateFlags.DontRecalculateBounds|MeshUpdateFlags.DontValidateIndices;
        struct Hinge
        {
            public int parent,kind,index,bits;
        }
        readonly Hinge[] joints;
        readonly float[] values,signal,curves;
        readonly float[] f=new float[Signals];
        readonly Matrix4x4[] world;
        readonly Vector4[] palette;
        readonly int opening,closing,channels,rate,idleFrames,idleRate;
        readonly float[] limits;
        readonly ushort[] samples;
        readonly Texture2D hinges;
        readonly Mesh solids;
        readonly string id;
        readonly Panel panel;
        readonly Material finish,display;
        readonly RenderTexture depth,paint;
        readonly CommandBuffer draw;
        readonly ImageState[] covered;
        readonly BagReliefSheet sheet;
        readonly TalkingBag bag;
        readonly struct ImageState
        {
            internal readonly UnityEngine.UI.Image source;
            internal readonly bool visible;
            internal ImageState(UnityEngine.UI.Image image){source=image;visible=image.enabled;}
        }
        internal readonly struct Panel
        {
            internal readonly Rect window;
            internal readonly float density,top,left;
            internal Panel(BagLook look,Texture2D paper)
            {
                density=(look.button-look.strip)/401.4f;
                top=228.6f-look.strip/density;
                left=240-paper.width*.5f/density;
                bool sun=look.id=="light";
                int pad=sun?353:125;
                int crown=sun?249:175;
                window=new Rect(-pad,-crown,paper.width+2*pad,paper.height+crown+103);
            }
        }
        internal const string Folder=BagLook.Path+"Relief/";
        internal static bool Available => SystemInfo.graphicsShaderLevel>=45 &&
            SystemInfo.SupportsTextureFormat(TextureFormat.RGBAFloat) &&
            SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.RHalf);

        static RenderTexture Layer(string label,int w,int h,RenderTextureFormat layout,int samples=1)
        {
            var tex=new RenderTexture(w,h,24,layout,RenderTextureReadWrite.Linear){
                name=label,hideFlags=HideFlags.HideAndDontSave,wrapMode=TextureWrapMode.Clamp,
                filterMode=FilterMode.Bilinear,useMipMap=false,autoGenerateMips=false,antiAliasing=samples
            };
            tex.Create();
            return tex;
        }
        static Mesh ReadMesh(BinaryReader reader,string key,int vertices,int elements,int width)
        {
            var raw=reader.BaseStream as MemoryStream;
            int start=(int)raw.Position,bytes=vertices*28;
            if(start+bytes+elements*width!=raw.Length)throw new InvalidDataException(key);
            var source=raw.GetBuffer();
            var mesh=new Mesh{name=key+" • inlay",hideFlags=HideFlags.HideAndDontSave};
            mesh.SetVertexBufferParams(vertices,
                new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32,3),
                new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.SNorm8,4),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float16,4),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.Float32,1));
            mesh.SetVertexBufferData(source,start,0,bytes,0,Fast);
            mesh.SetIndexBufferParams(elements,width==2?IndexFormat.UInt16:IndexFormat.UInt32);
            mesh.SetIndexBufferData(source,start+bytes,0,elements*width,Fast);
            var bounds=new Bounds(new Vector3(525,-720,0),Vector3.one*3650);
            mesh.subMeshCount=1;
            mesh.SetSubMesh(0,new SubMeshDescriptor(0,elements){bounds=bounds,vertexCount=vertices},Fast);
            mesh.bounds=bounds;
            mesh.UploadMeshData(true);
            return mesh;
        }
        static float[] ReadFloatBlock(BinaryReader r,int count)
        {
            var m=(MemoryStream)r.BaseStream;
            var result=new float[count];
            Buffer.BlockCopy(m.GetBuffer(),(int)m.Position,result,0,count*4);
            m.Position+=count*4;
            return result;
        }
        internal static BagRelief Create(TalkingBag owner,BagLook look,Texture2D art)
        {
            if(!Available||!art)return null;
            var shader=Resources.Load<Shader>(Folder+(look.id=="bern"?"BernRelief":"CarvedRelief"));
            var overlay=Resources.Load<Shader>(Folder+"IlluminatedLeather");
            if(!shader||!shader.isSupported||!overlay||!overlay.isSupported)return null;
            var file=Resources.Load<TextAsset>(Folder+"rig_"+look.id);
            if(!file)return null;
            try{
                byte[] src=file.bytes;
                using var buffer=new MemoryStream(src,0,src.Length,false,true);
                using var reader=new BinaryReader(buffer);
                return new BagRelief(owner,look,reader,art,shader,overlay);
            }finally{
                // Imported data is not needed after the mesh and sparse motion have been copied.
                Resources.UnloadAsset(file);
            }
        }

        BagRelief(TalkingBag owner,BagLook look,BinaryReader r,Texture2D art,Shader shader,Shader overlay)
        {
            bag=owner;id=look.id;
            panel=new Panel(look,art);
            uint version=r.ReadUInt32();
            bool looped=version==0x34504742;
            if(!looped&&version!=0x33504742)throw new InvalidDataException(id);
            int vertices=r.ReadInt32(),elements=r.ReadInt32(),stride=r.ReadInt32(),count=r.ReadInt32();
            channels=r.ReadInt32();opening=r.ReadInt32();closing=r.ReadInt32();rate=r.ReadInt32();
            int fields=r.ReadInt32();
            idleFrames=looped?r.ReadInt32():0;
            idleRate=looped?r.ReadInt32():0;
            if(fields!=Signals||count<=0||count>512||stride is not (2 or 4)||
                opening<2||closing<2||rate<1||channels<1||channels>Fields*count||
                (looped&&(idleFrames<2||idleFrames>1800||idleRate<1||idleRate>120)))throw new InvalidDataException(id);
            displayPose=new Pivot[count];
            blendSource=new Pivot[count];
            joints=new Hinge[count];
            values=new float[count*Fields];
            world=new Matrix4x4[count];
            palette=new Vector4[3*count];
            for(int i=0;i<count;i++){
                var joint=new Hinge{parent=r.ReadInt32(),kind=r.ReadInt32(),index=r.ReadInt32(),bits=r.ReadInt32()};
                if(joint.parent>=i)throw new InvalidDataException(id);
                joints[i]=joint;
                for(int j=0;j<Fields;j++)values[i*Fields+j]=r.ReadSingle();
            }
            int frames=opening+closing+(looped?2*(idleFrames+1):0);
            signal=ReadFloatBlock(r,Signals*frames);
            if(looped){
                // Each channel has its own range. Keep the keys packed and decode
                // only the two neighbours of the current pose, even during a reversal.
                limits=ReadFloatBlock(r,channels*2);
                samples=new ushort[frames*channels];
                var m=(MemoryStream)r.BaseStream;
                Buffer.BlockCopy(m.GetBuffer(),(int)m.Position,samples,0,samples.Length*2);
                m.Position+=samples.Length*2;
            }else curves=ReadFloatBlock(r,channels*frames);
            solids=ReadMesh(r,id,vertices,elements,stride);
            try{
                hinges=new Texture2D(3,count,TextureFormat.RGBAFloat,false,true){
                    name=id+" pivots",hideFlags=HideFlags.HideAndDontSave,
                    wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Point};
                finish=new Material(shader){name=id+" gold",hideFlags=HideFlags.HideAndDontSave};
                if(id=="bern"){
                    void Mask(string property,string plate){
                        var mask=Resources.Load<Texture2D>(Folder+"bern_"+plate);
                        if(!mask)throw new InvalidDataException(plate);
                        finish.SetTexture(property,mask);
                    }
                    Mask("_Steel","steel");
                    Mask("_Cap","cap");
                    Mask("_Glass","windows");
                }else finish.EnableKeyword("RELIC_"+id.ToUpperInvariant());
                display=new Material(overlay){name=id+" leather",hideFlags=HideFlags.HideAndDontSave};
                Rect view=panel.window;
                float density=Mathf.Clamp(.69f*Screen.height/1080f,.57f,.91f);
                int w=2*Mathf.CeilToInt(view.width*density*.5f),h=2*Mathf.CeilToInt(view.height*density*.5f);
                if(id!="bern")depth=Layer("Relief • depth",w,h,RenderTextureFormat.RHalf);
                var test=new RenderTextureDescriptor(w,h,RenderTextureFormat.ARGB32,24){msaaSamples=2};
                int msaa=SystemInfo.GetRenderTextureSupportedMSAASampleCount(test);
                paint=Layer("Relief • pigment",w,h,RenderTextureFormat.ARGB32,Mathf.Max(1,msaa));
                finish.SetTexture("_Joints",hinges);
                finish.SetTexture("_RelicArt",art);
                if(id=="theatre"){
                    var parts=Resources.Load<Texture2D>(Folder+"theatre_parts");
                    if(!parts)throw new InvalidDataException("Missing puppet theatre");
                    finish.SetTexture("_TheatreParts",parts);
                }
                if(id=="hour"){
                    var mask=Resources.Load<Texture2D>(BagRelief.Folder+"hour_shape");
                    if(!mask||mask.width!=art.width||mask.height!=art.height)throw new System.InvalidOperationException("Silhouette and painting must align");
                    finish.SetTexture("_HourSilhouette",mask);
                }
                if(depth)finish.SetTexture("_DepthRelief",depth);
                finish.SetVector("_Window",new Vector4(view.x,view.y,1/view.width,1/view.height));
                finish.SetVector("_Frame",new Vector4(1f/w,1f/h,h/view.height,0));
                draw=new CommandBuffer{name="Fitting room • "+id};
                mist=new ReliefMist(id);
                covered=Array.ConvertAll(bag.rig.GetComponentsInChildren<UnityEngine.UI.Image>(true),x=>new ImageState(x));
                foreach(var saved in covered)saved.source.enabled=false;
                sheet=BagReliefSheet.Spawn(owner,display,paint,panel,id);
                outward=!bag.Folded;
                if(!outward)local=(closing-1f)/rate;
            }catch{Dispose();throw;}
        }

        void Draw()
        {
            if(depth&&!depth.IsCreated())depth.Create();
            if(!paint.IsCreated())paint.Create();
            draw.Clear();
            if(depth){
                draw.SetRenderTarget(depth);
                draw.ClearRenderTarget(true,true,Color.clear);
                draw.DrawMesh(solids,Matrix4x4.identity,finish,0,0);
            }
            draw.SetRenderTarget(paint);
            draw.ClearRenderTarget(true,true,Color.clear);
            draw.DrawMesh(solids,Matrix4x4.identity,finish,0,depth?1:0);
            if(mist.Ready)draw.DrawMesh(mist.buffer,Matrix4x4.identity,finish,0,depth?2:1);
            Graphics.ExecuteCommandBuffer(draw);
            sheet.spread=p;
            sheet.SetVerticesDirty();
        }
        static void Drop(Object o){if(o)Object.Destroy(o);}
        public void Dispose()
        {
            if(covered!=null)foreach(var state in covered)if(state.source)state.source.enabled=state.visible;
            if(sheet){sheet.gameObject.SetActive(false);Drop(sheet.gameObject);}
            draw?.Release();mist?.Dispose();
            Drop(finish);Drop(display);Drop(hinges);Drop(solids);
            Drop(paint);Drop(depth);
        }
    }
}
