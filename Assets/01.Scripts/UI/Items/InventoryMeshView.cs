using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace GameLab.UI
{
    // One depth-tested mesh per visible loot model. A sleeping item reuses the last render.
    [RequireComponent(typeof(RawImage))]
    public sealed class InventoryMeshView : MonoBehaviour
    {
        RawImage image;
        RenderTexture texture;
        CommandBuffer commands;
        MaterialPropertyBlock properties;
        Mesh previous;
        Quaternion facing;
        bool highlighted;
        public int Draws { get; private set; }
        [SerializeField,Range(256,1024)] int resolution=512;
        internal void UseSmallTarget() { if(!texture)resolution=192; }
        public bool Visible => image && image.enabled && texture;

        public void SetEffect(Material material)
        {
            if(!image)image=GetComponent<RawImage>();
            image.material=material;
        }

        public void Show(ItemAppearance appearance, Quaternion pose, float length, bool focus, Color tint)
        {
            if(!image)image=GetComponent<RawImage>();
            if(appearance==null || !appearance.model || !appearance.modelMaterial){
                image.enabled=false;
                return;
            }
            Mesh mesh=appearance.model;
            float diameter=mesh.bounds.size.magnitude*1.02f;
            image.rectTransform.sizeDelta=Vector2.one*(length*diameter/Mathf.Max(mesh.bounds.size.x,mesh.bounds.size.y));
            image.enabled=true;
            image.color=tint;
            if(!texture){
                texture=new RenderTexture(resolution,resolution,16,RenderTextureFormat.ARGB32){
                    name="Inventory model",antiAliasing=2,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp
                };
                if(!Application.isPlaying)texture.hideFlags=HideFlags.HideAndDontSave;
                image.texture=texture;
                commands=new CommandBuffer{name="Inventory mesh"};
                properties=new MaterialPropertyBlock();
            }
            if(previous==mesh && highlighted==focus && facing==pose && texture.IsCreated())return;
            facing=pose;
            previous=mesh;
            highlighted=focus;
            var m=Matrix4x4.TRS(Vector3.zero,pose,Vector3.one/diameter)*Matrix4x4.Translate(-mesh.bounds.center);
            properties.SetMatrix("_Pose",m);
            properties.SetFloat("_Focus",focus?1:0);
            commands.Clear();
            commands.SetRenderTarget(texture);
            commands.ClearRenderTarget(true,true,Color.clear);
            commands.DrawMesh(mesh,Matrix4x4.identity,appearance.modelMaterial,0,0,properties);
            Graphics.ExecuteCommandBuffer(commands);
            Draws++;
        }
        void OnDisable()=>Release();
        internal void Release()
        {
            if(!texture)return;
            if(image)image.texture=null;
            commands.Release();
            texture.Release();
            if(Application.isPlaying)Destroy(texture);
            else DestroyImmediate(texture);
            texture=null;
            previous=null;
        }
    }
}
