using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GameLab.UI
{
    // The viewport stays fixed. Only the inspected mesh and its lighting rotate.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class CodexInspection : MaskableGraphic, IBeginDragHandler, IDragHandler,
        IEndDragHandler, IPointerClickHandler
    {
        public InventoryMeshView renderer3D;
        public RectTransform dial;
        public Button reset,spin;
        public TMPro.TMP_Text spinLabel;
        [Range(0,30)] public float degreesPerSecond=10;
        bool paused, reduced;
        float idle,shadowY=196.8f;
        public bool Spinning=>!paused && !reduced;
        public GameObject instructions;
        public int CurrentId => art!=null && art.item ? art.item.Data.id : 0;
        public Quaternion Pose => Quaternion.Euler(pitch,-yaw,0);
        UiRoot root;
        ItemAppearance art;
        Vector2 down;
        float yaw, pitch, initialYaw, initialPitch;
        int? owner;
        bool returning;
        const float Limit=82;
        protected override void Start()
        {
            base.Start();
            if(!Application.isPlaying)return;
            reset.onClick.AddListener(Front);
            spin.onClick.AddListener(ToggleSpin);
        }

        void ToggleSpin(){
            paused=!paused;
            idle=0;
            SyncMotion();
        }
        void SyncMotion(){
            reduced=root && root.reduceMotion;
            spin.gameObject.SetActive(!reduced);
            spinLabel.text=paused?"자동 회전":"회전 멈춤";
        }

        public bool Present(ItemAppearance value)
        {
            bool available=Application.isPlaying && value!=null && value.model && value.modelMaterial;
            renderer3D.gameObject.SetActive(available);
            reset.gameObject.SetActive(available);
            spin.gameObject.SetActive(available);
            instructions.SetActive(available);
            raycastTarget=available;
            if(!available){End();art=null;returning=false;SetVerticesDirty();return false;}
            if(!root)root=GetComponentInParent<UiRoot>();
            SyncMotion();
            if(art==value)return true;
            idle=-1.15f;
            End();
            art=value;
            yaw=pitch=0;
            returning=false;
            Draw();
            SetVerticesDirty();
            return true;
        }
        void Draw()
        {
            if(art==null || !isActiveAndEnabled)return;
            var size=art.model.bounds.size;
            float longest=Mathf.Max(size.x,size.y);
            float front=Mathf.Min(375.6f,372f*art.catalogScale*1.13f);
            float length=Mathf.Min(front,420f*longest/(size.magnitude*1.02f));
            shadowY=length*.5f*size.y/longest+10.8f;
            if(dial)dial.localRotation=Quaternion.Euler(0,0,reduced?0:-Mathf.Sin(yaw*Mathf.Deg2Rad)*12);
            renderer3D.Show(art,Pose,length,false,Color.white);
        }
        public void Front()
        {
            if(owner.HasValue || art==null)return;
            idle=-2;
            returning=true;
            if(root && root.reduceMotion){pitch=yaw=0;returning=false;Draw();}
        }
        void Update()
        {
            if(!Application.isPlaying || art==null || !root)return;
            if(reduced!=root.reduceMotion){SyncMotion();Draw();}
            if(owner.HasValue || root.HasModal || root.IsBlocked)return;
            Advance(Mathf.Min(Time.unscaledDeltaTime,.06f));
        }
        public void Advance(float dt)
        {
            if(art==null || owner.HasValue)return;
            if(!returning){
                if(!Spinning)return;
                idle+=dt;
                if(idle<=0)return;
                float ease=Mathf.SmoothStep(0,1,idle/.72f);
                yaw=Mathf.DeltaAngle(0,yaw+degreesPerSecond*dt*ease);
                pitch=Mathf.MoveTowards(pitch,0,dt*ease*14);
                Draw();
                return;
            }
            float decay=reduced?0:Mathf.Exp(-19*dt);
            yaw*=decay;pitch*=decay;
            if(Mathf.Abs(yaw)+Mathf.Abs(pitch)<.07f){yaw=pitch=0;returning=false;}
            Draw();
        }
        public void OnBeginDrag(PointerEventData e)
        {
            if(e.button!=PointerEventData.InputButton.Left || !root || root.CapturesGameInput || art==null || owner.HasValue)return;
            if(!RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform,e.pressPosition,e.pressEventCamera,out down))return;
            returning=false;
            owner=e.pointerId;
            initialYaw=yaw;initialPitch=pitch;
            root.SetDrag(Cancel);
            e.eligibleForClick=false;
        }
        public void OnDrag(PointerEventData e)
        {
            if(owner!=e.pointerId || !RectTransformUtility.ScreenPointToLocalPointInRectangle(
                rectTransform,e.position,e.pressEventCamera,out var point))return;
            var delta=point-down;
            yaw=Mathf.DeltaAngle(0,initialYaw+delta.x*.78f);
            pitch=Mathf.Clamp(initialPitch+delta.y*.61f,-Limit,Limit);
            Draw();
        }
        void End(){
            if(!owner.HasValue)return;
            owner=null;
            idle=-2.6f;
            if(root)root.SetDrag(null);
        }
        void Cancel(){End();yaw=initialYaw;pitch=initialPitch;Draw();}
        public void OnEndDrag(PointerEventData e){if(owner==e.pointerId)End();}
        public void OnPointerClick(PointerEventData e){
            if(e.button==PointerEventData.InputButton.Left && e.clickCount==2)Front();
        }
        void OnApplicationFocus(bool focused){if(!focused)End();}
        protected override void OnDisable(){End();art=null;returning=false;base.OnDisable();}

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if(art==null && Application.isPlaying)return;
            // A soft reflection on the lining, behind the silhouette.
            const int segments=96;
            void Glow(Vector2 p,float x,float y,Color c){
                int n=mesh.currentVertCount;
                mesh.AddVert(p,c,Vector2.zero);c.a=0;
                for(int i=0;i<segments;i++){
                    float a=2*Mathf.PI*i/segments;
                    mesh.AddVert(p+new Vector2(x*Mathf.Cos(a),y*Mathf.Sin(a)),c,Vector2.zero);
                    mesh.AddTriangle(n,n+1+i,n+1+(i+1)%segments);
                }
            }
            Glow(new Vector2(-12,9),307,218,new Color(.84f,.56f,.28f,.095f));
            Glow(new Vector2(0,0),188,178,new Color(.80f,.55f,.29f,.065f));
            Glow(Vector2.down*shadowY,102,10,new Color(.028f,.014f,.01f,.65f));
        }
    }
}
