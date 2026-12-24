using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    // 바닥의 접지 그림자와 모델이 준비되지 않은 아이템의 표시를 담당한다.
    [RequireComponent(typeof(Image))]
    public sealed class InventoryFloorArt : BaseMeshEffect
    {
#if UNITY_EDITOR
        // The editor gallery shows the same meshes without starting a drop simulation.
        [SerializeField, HideInInspector] InventoryLibrary sampleLibrary;
        [SerializeField, HideInInspector] ItemData sampleItem;
        [SerializeField] Vector3 sampleAngles;
        protected override void OnEnable()
        {
            base.OnEnable();
            if(Application.isPlaying || !sampleLibrary || !sampleItem || !gameObject.scene.IsValid())return;
            var art=sampleLibrary.Find(sampleItem);
            if(art==null || !art.model)return;
            var size=((RectTransform)transform).rect.size;
            Pose(Quaternion.Euler(sampleAngles),Mathf.Clamp(size.magnitude*.04f,6f,12f),size,art,2.4f);
        }
        protected override void OnDisable()
        {
            if(sampleLibrary && model)model.Release();
            base.OnDisable();
        }
#endif
        readonly UIVertex[] quad=new UIVertex[4];
        public InventoryMeshView model;
        public Quaternion Rotation {get;private set;}
        public float Length {get;private set;}
        float depth,air;
        ItemAppearance source;
        bool focused;
        public bool Focused=>focused;
        public bool InWorld {get;set;}
        public Vector2 Pose(Quaternion pose, float thickness, Vector2 size,ItemAppearance art=null,float height=0)
        {
            Rotation=pose;
            Length=Mathf.Max(size.x,size.y);
            source=art;
            depth=thickness;
            air=height;
            if(model)model.Show(InWorld?null:art,pose,Length,focused,graphic.color);
            graphic.SetVerticesDirty();
            Vector2 x=pose*Vector3.right, y=pose*Vector3.up;
            return new Vector2(Mathf.Abs(x.x)*size.x+Mathf.Abs(y.x)*size.y,
                Mathf.Abs(x.y)*size.x+Mathf.Abs(y.y)*size.y);
        }

        public bool Contains(Vector2 local,Vector2 size,float padding)
        {
            // Test in screen space so a model resting on its edge still has a usable hit area.
            Vector2 x=(Rotation*Vector3.right)*(size.x*.5f);
            Vector2 y=(Rotation*Vector3.up)*(size.y*.5f);
            bool Inside(Vector2 axis)
            {
                float half=Mathf.Abs(Vector2.Dot(x,axis))+Mathf.Abs(Vector2.Dot(y,axis));
                return Mathf.Abs(Vector2.Dot(local,axis))<=half+padding*axis.magnitude;
            }
            return Inside(Vector2.Perpendicular(x)) && Inside(Vector2.Perpendicular(y)) &&
                Inside(x) && Inside(y);
        }

        public void Focus(bool value)
        {
            if(focused==value)return;
            focused=value;
            if(model && !InWorld && model.isActiveAndEnabled)model.Show(source,Rotation,Length,focused,graphic.color);
            graphic.SetVerticesDirty();
        }

        public override void ModifyMesh(VertexHelper mesh)
        {
            if(!IsActive() || mesh.currentVertCount!=4)return;
            if(InWorld){mesh.Clear();return;}
            for(int i=0;i<4;i++){
                mesh.PopulateUIVertex(ref quad[i],i);
                var p=Rotation*quad[i].position;
                p.z=0;
                quad[i].position=p;
            }
            mesh.Clear();
            // 왼쪽 위 광원. 물체 윤곽과 같은 마스크로 퍼지는 그림자와 얇은 옆면을 만든다.
            void Face(Vector2 offset,Color tint,bool top=false){
                int start=mesh.currentVertCount;
                for(int i=0;i<4;i++){
                    var v=quad[i];
                    if(top){
                        float amount=Mathf.Clamp01(.48f+(v.position.x*.58f-v.position.y)/408f);
                        v.color=(Color)v.color*Color.Lerp(Color.white,new Color(.83f,.76f,.69f),amount);
                    }
                    else v.color=tint;
                    v.position+=(Vector3)offset;
                    mesh.AddVert(v);
                }
                mesh.AddTriangle(start,start+1,start+2);
                mesh.AddTriangle(start,start+2,start+3);
            }
            void Ring(Vector2 center,float radius,int n,float opacity){
                for(int i=0;i<n;i++){
                    float a=2*Mathf.PI*i/n;
                    Face(center+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*radius,new Color(0,0,0,opacity));
                }
            }
            if(depth<=0){
                if(!model || !model.Visible)Face(Vector2.zero,Color.white,true);
                return;
            }
            var foot=new Vector2(.12f,-1)*depth+new Vector2(.14f,-.59f)*air;
            var shadow=foot+new Vector2(1.2f,-.53f)*depth;
            float contact=1/(1+air*.029166667f);
            Ring(shadow,depth*1.22f+air*.16f,10,.041f*contact);
            Ring(shadow,depth*.62f+air*.12f,8,.078f*contact);
            Ring(foot,2.52f+air*.14f,8,.115f*contact*contact);
            if(model && model.Visible)return;
            foot=new Vector2(.12f,-1)*depth;
            for(int n=Mathf.CeilToInt(depth);n>0;n--){
                float t=n/depth;
                Face(foot*t,Color.Lerp(new Color(.58f,.46f,.36f),new Color(.21f,.15f,.12f),t));
            }
            if(focused){
                for(int i=0;i<6;i++){
                    float a=Mathf.PI*i/3;
                    Face(new Vector2(Mathf.Cos(a),Mathf.Sin(a))*1.62f,new Color(1,.83f,.46f,.73f));
                }
            }
            Face(Vector2.zero,Color.white,true);
        }
    }
}
