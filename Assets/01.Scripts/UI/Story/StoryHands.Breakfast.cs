using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    public sealed partial class StoryBackdrop
    {
        Transform leftHeel,rightHeel,smallRoll;
        Vector3 smallOrigin,smallCenter,smallSize;
        Vector3[] rollModel;
        int[] rollIndices;
        Vector2 bitePoint;
        float swallow;
        bool approaching;
        Vector3 rollOrigin,rollScale;
        Quaternion rollAngle;

        void FindHeels(Transform plate)
        {
            smallRoll=platters.childCount>1?platters.GetChild(1).Find("Second roll"):null;
            rollModel=null;
            rollIndices=null;
            if(smallRoll){
                smallOrigin=smallRoll.localPosition;
                smallSize=smallRoll.localScale;
                var mesh=smallRoll.GetComponent<MeshFilter>()?.sharedMesh;
                smallCenter=mesh?mesh.bounds.center:Vector3.up*.071f;
                if(mesh && mesh.isReadable && mesh.vertexCount<32000){
                    rollModel=mesh.vertices;
                    rollIndices=mesh.triangles;
                }
            }
            if(!openLoaf)return;
            var roll=openLoaf.transform;
            rollOrigin=roll.localPosition;
            rollAngle=roll.localRotation;
            rollScale=roll.localScale;
            leftHeel=plate.Find("LeftHeel");
            rightHeel=plate.Find("RightHeel");
        }

        static float Part(float t,float start,float end)=>SmoothStep(0,1,InverseLerp(start,end,t));

        void Separate(float elapsed,bool still,bool shared)
        {
            float t=still?4:elapsed;
            if(smallRoll){
                bool taken=!shared && t>=StoryHands.RollBite+.11f;
                if(smallRoll.gameObject.activeSelf==taken)smallRoll.gameObject.SetActive(!taken);
                if(!taken)CarrySmall(shared?0:t);
            }
            if(!fullLoaf || !openLoaf)return;
            bool cut=shared && (t>=StoryHands.LeaveCrust || !leftHeel || !rightHeel);
            if(openLoaf.activeSelf!=cut)openLoaf.SetActive(cut);
            if(fullLoaf.activeSelf==cut)fullLoaf.SetActive(!cut);
            // 가까운 쪽 끝만 뗀다. 나머지 빵과 반대쪽 끝은 접시에 그대로 둔다.
            if(rightHeel && rightHeel.gameObject.activeSelf!=cut)rightHeel.gameObject.SetActive(cut);
            MovePiece(leftHeel,cut && t<StoryHands.ShareTime,t,-1);
        }

        // 단면이 갈라지기 전엔 접시 좌표, 들고 나올 땐 카메라 앞 좌표를 쓴다.
        void MovePiece(Transform heel,bool show,float t,int side)
        {
            if(!heel)return;
            if(heel.gameObject.activeSelf!=show)heel.gameObject.SetActive(show);
            if(!show)return;
            float split=StoryHands.Pull(t,side);
            float lift=StoryHands.Lift(t,side);
            float carry=StoryHands.Bring(t,side);
            var pinch=new Vector3(.115f*side,.048f,0);
            var center=Vector3.Scale(pinch,rollScale);
            float spring=side<0?Sin(PI*split):0;
            var offset=new Vector3(side*(.097f*split-.007f*lift+.006f*spring),.065f*lift+.004f*spring,-.103f*lift);
            var local=rollOrigin+rollAngle*(center+offset);
            var point=heel.parent.TransformPoint(local);
            var near=stage.ViewportToWorldPoint(new Vector3(side<0?.533f:.74f,-.24f,.76f));
            var desired=Vector3.Lerp(point,near,carry);
            // 빵이 손과 함께 접시 위를 지나오도록 먼저 앞으로 빼고 아래로 내린다.
            desired+=stage.transform.up*(.067f*Sin(PI*carry))+stage.transform.forward*(-.158f*Sin(PI*carry));
            var rotation=rollAngle*Quaternion.Euler(-11*lift,side*(-54*lift+14*carry),side*(19*split+14*carry));
            heel.localRotation=rotation;
            heel.localPosition=heel.parent.InverseTransformPoint(desired)-rotation*center;
        }

        // 가방과 겹치는 동안 무대에 있는 작은 빵의 실루엣만 가방 앞에 그린다.
        // 무대의 렌더 텍스처를 그대로 써서 조명과 손끝이 화면 전환 없이 이어진다.
        internal void BitePoint(Vector2 p)=>bitePoint=p;
        void CarrySmall(float t)
        {
            float reach=Part(t,1.09f,StoryHands.RollBite-.032f);
            float lift=Part(t,.951f,1.32f);
            swallow=Part(t,StoryHands.RollBite-.21f,StoryHands.RollBite+.067f);
            // 지퍼가 닫히면서 빵이 먼저 납작해지고, 마지막에 안으로 쏙 들어간다.
            float inside=Part(t,StoryHands.RollBite-.097f,StoryHands.RollBite+.089f);
            var scale=(1-.994f*inside)*Vector3.Lerp(Vector3.one,new Vector3(.8f,.34f,.51f),swallow);
            smallRoll.localScale=Vector3.Scale(smallSize,scale);
            var home=smallRoll.parent.TransformPoint(smallOrigin)+smallRoll.TransformVector(smallCenter);
            var start=stage.WorldToViewportPoint(home);
            var aim=bitePoint+new Vector2(79*(1-swallow),6-6*swallow);
            var uv=(new Vector2(aim.x/1920,1-aim.y/1080)-Vector2.one*.5f)*(1-inset)+Vector2.one*.5f+shift;
            var pos=Vector3.Lerp(start,new Vector3(uv.x,uv.y,start.z*.91f),reach);
            pos.y+=.124f*lift*(1-reach)+.044f*Sin(PI*reach);
            smallRoll.position=stage.ViewportToWorldPoint(pos)-smallRoll.TransformVector(smallCenter);
            approaching=pos.x<.607f;
        }

        internal void DrawRoll(VertexHelper v)
        {
            if(!Live || !smallRoll || !smallRoll.gameObject.activeInHierarchy ||
               !approaching || rollModel==null || rollIndices==null)return;
            var toClip=stage.projectionMatrix*stage.worldToCameraMatrix*smallRoll.localToWorldMatrix;
            float crop=1-inset;
            for(int i=0;i<rollModel.Length;i++){
                var clip=toClip.MultiplyPoint(rollModel[i]);
                var uv=new Vector2(clip.x,clip.y)*.5f;
                var p=(uv-shift)/crop;
                v.AddVert(new Vector3(p.x*1920,p.y*1080,0),Color.white,uv+Vector2.one*.5f);
            }
            for(int j=0;j+2<rollIndices.Length;j+=3)
                v.AddTriangle(rollIndices[j],rollIndices[j+1],rollIndices[j+2]);
        }

        internal bool SmallRollContact(out Vector2 at)
        {
            at=default;
            if(!Live || !smallRoll)return false;
            if(!smallRoll.gameObject.activeInHierarchy){
                at=bitePoint+new Vector2(81,6);
                return true;
            }
            var point=smallRoll.TransformPoint(new Vector3(.098f,.074f,0));
            var v=stage.WorldToViewportPoint(point);
            at=new Vector2(960+1920*(v.x-.5f-shift.x)/(1-inset),540-1080*(v.y-.5f-shift.y)/(1-inset));
            at=Vector2.Lerp(at,bitePoint+new Vector2(81,6),swallow);
            return true;
        }

        // 같은 탁자에서 접시가 오른쪽으로부터 들어와 멎은 뒤 손이 닿는다.
        internal void SetBread(float t,bool still)
        {
            Serve(StoryHands.LastPiece(t,still),false,true);
            if(!platters || still)return;
            float rest=1-Part(t,.025f,.86f);
            platters.localPosition=new Vector3(1.08f,0,.041f)*rest;
        }

        internal bool Contact(int side,out Vector2 at,out float distance)
        {
            at=default;
            distance=1;
            if(!Live || !leftHeel || !rightHeel || !fullLoaf || !platters || !platters.gameObject.activeInHierarchy)return false;
            Transform part=side<0?leftHeel:rightHeel;
            if(!part.gameObject.activeSelf)part=fullLoaf.transform;
            var point=part.TransformPoint(new Vector3(side*.133f,.052f,-.005f));
            var v=stage.WorldToViewportPoint(point);
            distance=Clamp(1.437f/v.z,.93f,1.42f)*(1+.7f*inset);
            at=new Vector2(960+1920*(v.x-.5f-shift.x)/(1-inset),540-1080*(v.y-.5f-shift.y)/(1-inset));
            return true;
        }
    }

    internal partial struct StoryHands
    {
        internal const float RollBite=2.104f;
        internal void LiftSmallRoll(Vector2 center)
        {
            float reach=Ease(t,.58f,.97f);
            float carry=Ease(t,1.15f,RollBite-.17f);
            float back=Ease(t,RollBite+.04f,RollBite+.68f);
            turn=24+8*carry+4*back;
            var from=new Vector2(287,456)*(1-reach);
            var exit=new Vector2(654*back+96*Sin(PI*back),695*back);
            Pin(1372+24*carry,646,393,center+from+exit);
        }

        // 카메라와 손, 빵가루, 소리가 한 번의 뜯는 순간을 공유한다.
        const float ReachCrust=.77f, BreadSpan=1.83f;
        internal const float Crack=ReachCrust+FirstTear*BreadSpan;
        internal const float RestCrust=3.02f, CrustDark=4.48f, AfterCrust=4.91f;
        internal static float LastPiece(float t,bool still)=>still?1.086f:Clamp((t-ReachCrust)/BreadSpan,0,1.086f);
        internal static float AtLoaf(float t)=>.245f*Ease(t,.14f,2.36f)+.021f*Ease(t,2.36f,4.37f);
        internal static Vector2 LoafAim(float crop)=>new Vector2(.239f,-.223f)*crop;
        internal static Vector2 AtTable(float x,float y,float crop){
            var pan=LoafAim(crop);
            return new Vector2(960+(x-960-1920*pan.x)/(1-crop),540+(y-540+1080*pan.y)/(1-crop));
        }
        internal const float LeaveCrust=.487f,FirstTear=.58f,SecondTear=.903f,ShareTime=1.768f;
        internal static float Pull(float t,int side)=>side<0?Ease(t,.519f,.804f):Ease(t,.849f,1.11f);
        internal static float Lift(float t,int side)=>side<0?Ease(t,.557f,.913f):Ease(t,.882f,1.19f);
        internal static float Bring(float t,int side)=>side<0?Ease(t,1.193f,1.733f):Ease(t,1.227f,ShareTime);

        internal void TakeCrust(int side,Vector2 bread,float distance)
        {
            bool left=side<0;
            float enter=left?Ease(t,.01f,.446f):Ease(t,.106f,.479f);
            float pluck=Pull(t,side);
            float lift=Lift(t,side);
            float toward=Bring(t,side);
            float wrist=Sin(enter*PI);
            float grip=Ease(t,.377f,.472f);
            float give=left?Sin(PI*pluck):0;
            var at=bread+new Vector2(side*((1-enter)*199+27*wrist-5*grip),622*(1-enter)-46*wrist+3*grip-4*give);
            if(left){
                turn=54-6*pluck-4*lift+11*toward+12*(1-enter)-2.7f*give;
                Pin(1316*distance,78,484,new Vector2(1920-at.x,at.y));
            }else{
                turn=16-11*lift+23*toward+18*(1-enter);
                Pin(1114*distance,637,391,at);
            }
        }
    }

    public sealed partial class StoryAir
    {
        // 조각을 뜯은 뒤 날리는 빵가루는 접시 높이에서 멎는다.
        void BreadFlakes(VertexHelper vh,float start,int side)
        {
            if(time<start || time>start+.608f || reduced)return;
            var origin=StoryHands.AtTable(1214,668,StoryHands.AtLoaf(time));
            for(int i=0;i<13;i++){
                int n=i+side*39;
                float t=time-start-.085f*Seed(n+13);
                if(t<0)continue;
                float originY=540-origin.y-47*Seed(n+51);
                float speed=122+376*Seed(n+94);
                float floor=540-origin.y-95-22*Seed(n);
                float flight=(speed+Sqrt(speed*speed+6240*(originY-floor)))/3120;
                float y=originY+t*(speed-1560*t);
                float opacity=1;
                if(t>flight){
                    float dt=t-flight;
                    y=floor+Max(0,dt*(speed*.36f-1330*dt));
                    opacity=1-Ease(dt/.122f);
                }
                if(opacity<.016f)continue;
                float x=origin.x-960+side*(98+16*Seed(n+87)+(118*Seed(n+12)+26)*t);
                float a=(1.4f+Seed(n+17)*2.7f)*opacity;
                float b=1+2*Seed(n+26);
                float shade=.72f+.28f*Sin(23*t+n);
                var crust=new Color(shade,.74f*shade,.38f*shade,opacity);
                Band(vh,x,y,-a*.71f,b*2,a,crust,new Color(1,.88f,.62f,opacity*.84f));
            }
        }
    }
}
