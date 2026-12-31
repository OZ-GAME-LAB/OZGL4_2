using System;
using UnityEngine;
using V = System.Numerics.Vector3;
using U = UnityEngine.Object;

namespace GameLab.P09Drape
{
    // Bind to the root of the P09 draped variant, after the actor and its Animator.
    [DisallowMultipleComponent, DefaultExecutionOrder(290)]
    public sealed class P09MantleDynamics : MonoBehaviour
    {
        [SerializeField] TextAsset solverData;
        [SerializeField] SkinnedMeshRenderer mantle;
        AmberMantleRenderer instance;
        bool priorRendering;

        void OnEnable()
        {
            if (!solverData) return;
            if (!mantle) foreach (var skin in GetComponentsInChildren<SkinnedMeshRenderer>(true)) {
                if (skin.name=="Amber_Mantle") { mantle=skin; break; }
            }
            if (!mantle || !mantle.sharedMesh || !mantle.sharedMaterial || mantle.name!="Amber_Mantle") return;
            priorRendering=mantle.forceRenderingOff;
            instance=new AmberMantleRenderer(transform,mantle,0,solverData.bytes);
            instance.Advance(0);
            mantle.forceRenderingOff=true;
            instance.Show(true);
        }
        void Update() => instance?.Unbend();
        void LateUpdate()
        {
            if(instance==null)return;
            if(!mantle){ enabled=false;return; }
            instance.Show(mantle.enabled && mantle.gameObject.activeInHierarchy);
            instance.Advance(Time.deltaTime);
        }
        public void ResetMotion() => instance?.Reset();
        void OnDisable()
        {
            if(instance==null)return;
            if(mantle)mantle.forceRenderingOff=priorRendering;
            instance.Dispose();instance=null;
        }
    }

    internal sealed class AmberMantleRenderer : IDisposable
    {
        readonly Transform root;
        readonly Transform[] joints;
        readonly Matrix4x4[] inverse;
        readonly SkinnedMeshRenderer source;
        readonly int drop,ripple,lift,turn;
        readonly Mesh mesh;
        readonly MeshRenderer cloth;
        readonly GameObject go;
        readonly Vector3[] local;
        readonly AmberMantleSolver simulation;
        Quaternion previous,correction;
        bool bent;
        internal readonly Vector3[] world;
        internal int VertexCount=>local.Length;
        internal float Trail=>simulation.Trail;
        internal float Sway=>simulation.Flutter;
        internal float MaxSpeed=>simulation.Fastest;
        internal float Rise=>simulation.GuideRise;
        internal Vector3 Socket=>joints[4].position;

        internal AmberMantleRenderer(Transform actor,SkinnedMeshRenderer garment,int slot,byte[] data)
        {
            root=actor;source=garment;
            simulation=new AmberMantleSolver(data);
            var nodes=root.GetComponentsInChildren<Transform>(true);
            joints=new Transform[simulation.names.Length];
            inverse=new Matrix4x4[joints.Length];
            for(int i=0;i<joints.Length;i++) {
                foreach(Transform t in nodes) if(t.name==simulation.names[i]) {
                    if(joints[i])throw new InvalidOperationException("Duplicate P09 joint "+t.name);
                    joints[i]=t;
                }
                if(!joints[i])throw new InvalidOperationException("P09 joint "+simulation.names[i]);
                var bind=new Matrix4x4();
                for(int row=0;row<4;row++) for(int col=0;col<4;col++)
                    bind[row,col]=simulation.inverse[i][row*4+col];
                inverse[i]=bind;
            }
            int Channel(string suffix){
                var m=source.sharedMesh;
                for(int i=0;i<m.blendShapeCount;i++)
                    if(m.GetBlendShapeName(i).EndsWith(suffix,StringComparison.Ordinal))return i;
                return -1;
            }
            drop=Channel("Cape_Drop");ripple=Channel("Cape_Ripple");
            lift=Channel("Mantle_Reach");turn=Channel("Mantle_Turn");
            if(drop<0||ripple<0)throw new InvalidOperationException("P09 cape morphs missing");
            Material material=source.sharedMaterials[slot];
            local=new Vector3[simulation.original.Length];world=new Vector3[simulation.cloth.Length];
            var uv=new Vector2[local.Length];
            for(int i=0;i<uv.Length;i++)uv[i]=new Vector2(simulation.uv[i*2],simulation.uv[i*2+1]);
            mesh=new Mesh {name="P09 A10 lining",hideFlags=HideFlags.HideAndDontSave};
            mesh.MarkDynamic();mesh.vertices=local;mesh.uv=uv;mesh.triangles=simulation.indices;
            go=new GameObject("P09 A10 drape"){hideFlags=HideFlags.HideAndDontSave,layer=source.gameObject.layer};
            Transform frame=go.transform;frame.SetParent(source.transform.parent,false);
            frame.SetLocalPositionAndRotation(source.transform.localPosition,source.transform.localRotation);
            frame.localScale=source.transform.localScale;
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            cloth=go.AddComponent<MeshRenderer>();cloth.forceRenderingOff=true;
            cloth.sharedMaterial=material;cloth.shadowCastingMode=source.shadowCastingMode;
            cloth.receiveShadows=source.receiveShadows;cloth.lightProbeUsage=source.lightProbeUsage;
            cloth.renderingLayerMask=source.renderingLayerMask;cloth.probeAnchor=source.probeAnchor;
            cloth.reflectionProbeUsage=source.reflectionProbeUsage;
            cloth.sortingLayerID=source.sortingLayerID;cloth.sortingOrder=source.sortingOrder;
        }
        float Shape(int i)=>i<0?0f:Mathf.Clamp01(source.GetBlendShapeWeight(i)*.01f);
        internal void Reset(){Unbend();simulation.Reset();}
        internal void Unbend()
        {
            if(bent&&joints[12]&&Mathf.Abs(Quaternion.Dot(joints[12].localRotation,correction))>.999999f)
                joints[12].localRotation=previous;
            bent=false;
        }
        void HairClearance()
        {
            var space=inverse[0].inverse*joints[0].worldToLocalMatrix;
            var hair=joints[12];
            var p=(space*hair.localToWorldMatrix*inverse[12]).MultiplyPoint3x4(new Vector3(.010f,.147f,1.176f));
            Vector3 e=space.MultiplyPoint3x4(joints[7].position);
            float glide=.173f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.095f,.177f,e.y))
                *Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.251f,1.157f,e.z));
            float angle=Mathf.Clamp((.082f-p.x)*2.79f+glide,0f,.79f);
            if(angle<.0001f)return;
            previous=hair.localRotation;
            hair.rotation=Quaternion.AngleAxis(-angle*Mathf.Rad2Deg,space.inverse.MultiplyVector(Vector3.up))*hair.rotation;
            correction=hair.localRotation;bent=true;
        }
        internal void Advance(float dt)
        {
            Unbend();HairClearance();
            float size=Mathf.Max(.0001f,Mathf.Abs(root.lossyScale.y)),factor=1f/size;
            V Map(Vector3 p)=>new V(-p.x*factor,-p.z*factor,p.y*factor);
            for(int i=0;i<joints.Length;i++){
                Matrix4x4 m=joints[i].localToWorldMatrix*inverse[i];
                simulation.frames[i]=new AmberMantleSolver.Frame {
                    X=Map(m.MultiplyVector(Vector3.left)),Y=Map(m.MultiplyVector(Vector3.up)),
                    Z=Map(m.MultiplyVector(Vector3.forward)),T=Map(m.MultiplyPoint3x4(Vector3.zero))
                };
            }
            simulation.Step(dt,Shape(drop),Shape(ripple),Shape(lift),Shape(turn),root.position.y*factor);
            var toLocal=go.transform.worldToLocalMatrix;
            for(int i=0;i<world.Length;i++){
                V p=simulation.cloth[i];world[i]=new Vector3(-p.X,p.Z,-p.Y)*size;
            }
            for(int i=0;i<local.Length;i++)local[i]=toLocal.MultiplyPoint3x4(world[simulation.original[i]]);
            mesh.SetVertices(local);mesh.RecalculateBounds();mesh.RecalculateNormals();mesh.RecalculateTangents();
        }
        internal void Show(bool visible){if(cloth)cloth.forceRenderingOff=!visible;}
        public void Dispose()
        {
            Unbend();
            if(go){cloth.forceRenderingOff=true;U.Destroy(go);}
            if(mesh)U.Destroy(mesh);
        }
    }
}
