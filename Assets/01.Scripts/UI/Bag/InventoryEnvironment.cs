using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace GameLab.UI
{
    // The camera sees only the isolated loot display. It renders on changes, including pickup and hover.
    public sealed class InventoryEnvironment : MonoBehaviour
    {
        public Camera view;
        public MeshRenderer stone;
        public MeshFilter[] filters;
        public MeshRenderer[] models;
        public Material shadow;
        public int Draws {get;private set;}
        RenderTexture color,mask;
        RawImage output;
        MaterialPropertyBlock props;
        CommandBuffer commands;
        int previous;
        float width,height;
        static readonly int Pose=Shader.PropertyToID("_Pose");
        public void Bind(RawImage target,float units)
        {
            if(color && output==target)return;
            output=target;
            var pixels=target.rectTransform.rect.size;
            width=pixels.x/units;
            height=pixels.y/(units*Mathf.Sin(view.transform.localEulerAngles.x*Mathf.Deg2Rad));
            var w=Mathf.RoundToInt(pixels.x);
            var h=Mathf.RoundToInt(pixels.y);
            color=new RenderTexture(w*2,h*2,24,RenderTextureFormat.ARGB32){name="Loot camera",wrapMode=TextureWrapMode.Clamp};
            mask=new RenderTexture(w,h,0,RenderTextureFormat.R8,RenderTextureReadWrite.Linear){name="Loot shadow",wrapMode=TextureWrapMode.Clamp};
            view.orthographicSize=pixels.y/(2*units);
            view.targetTexture=color;
            output.texture=color;
            props=new MaterialPropertyBlock();
            commands=new CommandBuffer{name="Loot shadow silhouettes"};
            props.SetTexture("_Occlusion",mask);
            props.SetVector("_GroundUV",new Vector4(1/width,1/height,1f/w,1f/h));
            stone.SetPropertyBlock(props);
        }

        public void Draw(InventoryPickButton[] picks,int count,float units,bool moved)
        {
            int state=1;
            for(int i=0;i<count;i++){
                var p=picks[i];
                state=state*31+(p.isActiveAndEnabled && p.icon.enabled?(p.surface.Focused?2:1):0);
            }
            if(!moved && state==previous && color.IsCreated())return;
            previous=state;
            commands.Clear();
            commands.SetRenderTarget(mask);
            commands.ClearRenderTarget(false,true,Color.clear);
            for(int i=0;i<models.Length;i++){
                var pick=picks[i];
                var model=models[i];
                var art=pick.Appearance;
                model.enabled=i<count && pick.isActiveAndEnabled && pick.icon.enabled && art?.model && art.modelMaterial;
                if(!model.enabled)continue;
                var mesh=art.model;
                filters[i].sharedMesh=mesh;
                model.sharedMaterial=art.modelMaterial;
                float scale=pick.surface.Length/(units*Mathf.Max(mesh.bounds.size.x,mesh.bounds.size.y));
                var rot=view.transform.rotation*pick.surface.Rotation;
                var center=pick.WorldCenter;
                model.transform.SetPositionAndRotation(center-rot*(mesh.bounds.center*scale),rot);
                model.transform.localScale=Vector3.one*scale;
                props.Clear();
                props.SetMatrix(Pose,Matrix4x4.Rotate(pick.surface.Rotation));
                props.SetFloat("_InWorld",1);
                props.SetFloat("_Dim",pick.icon.color.r<.9f?1:0);
                props.SetFloat("_Focus",pick.surface.Focused?1:0);
                model.SetPropertyBlock(props);

                // Cast along the key light onto the stone, fading the shadow as the item rises.
                var m=transform.worldToLocalMatrix*model.localToWorldMatrix;
                var projection=Matrix4x4.identity;
                projection.SetRow(0,(m.GetRow(0)+m.GetRow(1)*.67f)*(2/width));
                projection.SetRow(1,(m.GetRow(2)-m.GetRow(1)*.48f)*(2/height));
                props.Clear();
                props.SetMatrix("_ShadowPose",projection);
                props.SetFloat("_Opacity",1/(1+Mathf.Max(0,center.y-.09f)*2));
                commands.DrawMesh(mesh,Matrix4x4.identity,shadow,0,0,props);
            }
            Graphics.ExecuteCommandBuffer(commands);
            view.Render();
            Draws++;
        }

        public void Hide()
        {
            if(!color)return;
            if(output){output.enabled=false;output.texture=null;}
            view.targetTexture=null;
            stone.SetPropertyBlock(null);
            foreach(var r in models)r.enabled=false;
            commands.Release();
            color.Release();mask.Release();
            Destroy(color);Destroy(mask);
            color=mask=null;
        }
        void OnDisable()=>Hide();
    }
}
