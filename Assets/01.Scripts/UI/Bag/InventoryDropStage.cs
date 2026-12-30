using UnityEngine;
using UnityEngine.SceneManagement;

namespace GameLab.UI
{
    // A transient local physics scene keeps the showcase independent of world collisions and time scale.
    public sealed class InventoryDropStage : MonoBehaviour
    {
        public const int MaxVisible=10;
        public Rigidbody[] bodies;
        public BoxCollider[] boxes;
        public InventoryEnvironment environment;
        public bool InWorld {get;private set;}
        public InventoryLanding glow {get;private set;}
        readonly float[] impact=new float[MaxVisible];
        readonly bool[] contacted=new bool[MaxVisible];
        bool reducedMotion;
        public void SetView(UnityEngine.UI.RawImage target,InventoryLanding dust,bool world)
        {
            glow=dust;
            InWorld=world;
            target.enabled=world;
            if(world)environment.Bind(target,Units);
            else environment.Hide();
        }
        const float Units=223.2f, Step=1f/100f;
        static readonly Quaternion CameraSpace=Quaternion.Euler(-54,0,0);
        static readonly float Foreshortening=Mathf.Sin(54*Mathf.Deg2Rad);
        readonly System.Random random=new();
        PhysicsScene physics;
        readonly BagItem[] shown=new BagItem[MaxVisible];
        readonly System.Collections.Generic.Dictionary<BagItem,(Pose pose,Vector3 size,float scale)> resting=new();
        int count;
        float elapsed,accumulator,lastRelease;
        readonly float[] releaseTime=new float[MaxVisible], releaseLength=new float[MaxVisible];
        Vector2 area;
        internal float RevealTime {get;set;}=-1;
        Vector2[] origins;
        float[] departures;
        internal RunLootView Loot {get;set;}
        System.Action reveal;
        int drawn;
        internal void PrepareLanding(InventoryPickButton[] picks)
        {
            // 낙하 전에 실제 착지 영역부터 확보
            Advance(1.6f);
            RevealTime=0;
            departures=new float[count];
            origins=new Vector2[count];
            Project(picks);
        }

        internal void BeginReveal(Vector2[] from,float[] at,System.Action draw)
        {
            reveal=draw;
            origins=from;
            departures=at;
            RevealTime=0;
        }
        internal void EndReveal(InventoryPickButton[] picks)
        {
            CancelReveal();
            Project(picks);
        }
        internal void CancelReveal()
        {
            reveal=null;
            origins=null;
            departures=null;
            RevealTime=-1;
        }
        public bool Falling {get;private set;}
        public int Contacts {get;private set;}
        public bool Isolated => physics.IsValid() && physics!=Physics.defaultPhysicsScene;
        public float Height(int index)=>bodies[index].position.y;
        readonly bool[] returned=new bool[MaxVisible];
        readonly float[] turnOffset=new float[MaxVisible], turnSpeed=new float[MaxVisible];

        public void Turn(int index,int direction)
        {
            if(!reducedMotion)turnOffset[index]+=90*direction;
        }

        float lastSpin;

        // Give even a stationary release a small twist around the floor normal. A moving hand biases
        // the direction, and a turn in progress carries through. Friction decides the final angle.
        float ReleaseSpin(float lateral,float turnRate)
        {
            float bias=Mathf.Clamp(lateral-turnRate/900f,-1,1);
            float sign=Mathf.Abs(bias)>.2f?Mathf.Sign(bias):random.Next(2)==0?-1:1;
            float speed=Range(.42f,.96f)+.18f*Mathf.Abs(bias);
            float spin=sign*speed;
            if(Mathf.Abs(spin-lastSpin)<.24f){
                if(Mathf.Abs(bias)<=.2f)spin=-spin;
                else spin=sign*(Mathf.Abs(lastSpin)<.78f?Range(1.02f,1.14f):Range(.42f,.54f));
            }
            lastSpin=spin;
            return spin;
        }

        // Floor input is relative to the centre of the visible stone, in canvas units.
        public void DropAt(InventoryPickButton[] picks,int index,Vector2 point,Quaternion grip,Vector2 motion,float length,float turnRate)
        {
            var rb=bodies[index];
            var box=boxes[index];
            var item=picks[index].Item;
            var space=Quaternion.Inverse(CameraSpace);
            var rotation=space*grip*Quaternion.Euler(0,0,item.QuarterTurns*90);
            var half=box.size*.5f;
            float rest=half.z+.034f;
            float height=Mathf.Max(rest+.42f,Mathf.Abs((rotation*Vector3.right).y)*half.x+
                Mathf.Abs((rotation*Vector3.up).y)*half.y+half.z+.08f);
            float vertical=(CameraSpace*Vector3.up).y;
            float z=(point.y/Units-rest*vertical)/Foreshortening;
            rb.gameObject.SetActive(true);
            rb.position=transform.position+new Vector3(point.x/Units,height,z);
            rb.rotation=rotation;
            rb.linearVelocity=new Vector3(motion.x*.18f,-.16f,motion.y*.18f);
            var tumble=space*new Vector3(Range(1.9f,2.2f)-motion.y*.35f,Range(-.12f,.12f),0);
            rb.angularVelocity=tumble+Vector3.up*ReleaseSpin(motion.x,turnRate);
            rb.WakeUp();
            turnOffset[index]=turnSpeed[index]=0;
            // Keep the other bodies and any simultaneous drops on their own contact timeline.
            releaseTime[index]=lastRelease=elapsed;
            releaseLength[index]=length;
            impact[index]=-1;
            contacted[index]=false;
            returned[index]=true;
            Falling=true;
            if(reducedMotion)Advance(1.6f);
            Project(picks);
        }

        public static InventoryDropStage Create(InventoryDropStage prefab)
        {
            var stage=Instantiate(prefab);
            var scene=SceneManager.CreateScene("Inventory drops "+stage.GetInstanceID(),
                new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            SceneManager.MoveGameObjectToScene(stage.gameObject,scene);
            stage.transform.position=Vector3.right*128;
            stage.physics=scene.GetPhysicsScene();
            return stage;
        }
        public void Release()
        {
            environment.Hide();
            if(Isolated && gameObject.scene.isLoaded)SceneManager.UnloadSceneAsync(gameObject.scene);
        }
        public void Close()
        {
            resting.Clear();
            Loot=null;
            CancelReveal();
            System.Array.Clear(shown,0,shown.Length);
            Falling=false;
            count=0;
            environment.Hide();
        }
        void RememberPage()
        {
            if(Falling)Advance(1.6f);
            for(int i=0;i<count;i++)
                resting[shown[i]]=(new Pose(bodies[i].position,bodies[i].rotation),boxes[i].size,sizeScale);
        }
        float Range(float a,float b)=>Mathf.Lerp(a,b,(float)random.NextDouble());

        // Leave enough clearance to roll while landing. Slots have no predetermined positions.
        float Scatter(InventoryPickButton[] picks)
        {
            float scale=1;
            var used=new Rect[count];
            // Leave room to inspect a resting item above its silhouette without covering navigation.
            const float headroom=98.4f;
            for(int attempt=0;attempt<30;attempt++){
                bool fits=true;
                for(int i=0;i<count;i++){
                    Vector2 size=picks[i].Bounds*scale;
                    float radius=size.magnitude*.5f;
                    float hx=radius+21.6f,hy=radius*Foreshortening+27.6f;
                    bool placed=false;
                    for(int trial=0;trial<90;trial++){
                        var point=new Vector2(Range(hx,area.x-hx),Range(hy+headroom,area.y-hy));
                        var rect=new Rect(point.x-hx,point.y-hy,2*hx,2*hy);
                        bool free=true;
                        for(int j=0;j<i;j++)if(rect.Overlaps(used[j])){free=false;break;}
                        if(!free)continue;
                        used[i]=rect;
                        placed=true;
                        break;
                    }
                    if(!placed){fits=false;break;}
                }
                if(!fits){if(attempt%3==2)scale*=.91f;continue;}
                for(int i=0;i<count;i++){
                    var center=used[i].center-area*.5f;
                    var rb=bodies[i];
                    var size=picks[i].Bounds*scale/Units;
                    var thickness=Mathf.Clamp(Mathf.Min(size.x,size.y)*.27f,.065f,.18f);
                    boxes[i].size=new Vector3(size.x,size.y,thickness);
                    rb.gameObject.SetActive(true);
                    impact[i]=-1;
                    contacted[i]=false;
                    rb.position=transform.position+new Vector3(center.x/Units,Range(.36f,.6f),-center.y/(Units*Foreshortening));
                    rb.rotation=Quaternion.Euler(0,Range(-177,177),0)*Quaternion.Euler(Range(78,102),Range(-12,12),0);
                    rb.linearVelocity=new Vector3(Range(-.095f,.095f),Range(-.14f,.12f),Range(-.09f,.09f));
                    rb.angularVelocity=new Vector3(Range(-.4f,.4f),Range(-2.5f,2.5f),Range(-.38f,.38f));
                    rb.WakeUp();
                }
                return scale;
            }
            throw new System.InvalidOperationException("Loot area is too small");
        }
        float sizeScale;
        public void Present(InventoryPickButton[] picks,int visible,Vector2 bounds,bool reduced)
        {
            if(visible<=0){RememberPage();count=0;return;}
            if(visible>bodies.Length){
                int existing=bodies.Length;
                System.Array.Resize(ref bodies,MaxVisible);
                System.Array.Resize(ref boxes,MaxVisible);
                for(int i=existing;i<MaxVisible;i++){
                    bodies[i]=Instantiate(bodies[0],bodies[0].transform.parent,false);
                    boxes[i]=bodies[i].GetComponent<BoxCollider>();
                    bodies[i].gameObject.SetActive(false);
                }
            }
            reducedMotion=reduced;
            bool changed=count!=visible;
            for(int i=0;i<visible;i++)changed|=shown[i]!=picks[i].Item;
            if(changed){
                RememberPage();
                count=visible;
                area=bounds;
                elapsed=lastRelease=accumulator=0;
                Contacts=0;
                for(int i=0;i<bodies.Length;i++){
                    bodies[i].gameObject.SetActive(i<count);
                    if(i>=count)continue;
                    shown[i]=picks[i].Item;
                    returned[i]=false;
                    turnOffset[i]=turnSpeed[i]=0;
                }
                bool fresh=false;
                for(int i=0;i<count;i++)fresh|=!resting.ContainsKey(shown[i]);
                if(fresh)sizeScale=Scatter(picks);
                Falling=fresh;
                for(int i=0;i<count;i++){
                    if(!resting.TryGetValue(shown[i],out var saved))continue;
                    sizeScale=saved.scale;
                    impact[i]=-2;
                    contacted[i]=true;
                    boxes[i].size=saved.size;
                    bodies[i].position=saved.pose.position;
                    bodies[i].rotation=saved.pose.rotation;
                    bodies[i].Sleep();
                    Contacts++;
                }
                if(reduced)Advance(1.6f);
            }
            for(int i=0;i<count;i++)bodies[i].gameObject.SetActive(picks[i].isActiveAndEnabled && picks[i].icon.enabled);
            Project(picks);
        }
        public void Tick(InventoryPickButton[] picks,float delta=0)
        {
            if(RevealTime>=0){
                Project(picks);
                return;
            }
            bool moving=Falling;
            for(int i=0;i<count;i++){
                if(turnOffset[i]==0)continue;
                turnOffset[i]=Mathf.SmoothDamp(turnOffset[i],0,ref turnSpeed[i],.061f,Mathf.Infinity,delta);
                if(Mathf.Abs(turnOffset[i])<.08f)turnOffset[i]=turnSpeed[i]=0;
                moving=true;
            }
            if(!moving){
                if(Loot!=null && drawn!=ArtState(picks))Project(picks);
                return;
            }
            if(Falling)Advance(Mathf.Min(.08f,delta));
            Project(picks);
        }
        public void Settle(InventoryPickButton[] picks)
        {
            Advance(1.6f);
            System.Array.Clear(turnOffset,0,count);
            System.Array.Clear(turnSpeed,0,count);
            Project(picks);
        }
        void Advance(float delta)
        {
            if(!Falling)return;
            accumulator+=delta;
            while(accumulator>=Step && Falling){
                physics.Simulate(Step);
                accumulator-=Step;
                elapsed+=Step;
                int grounded=0;
                bool still=true;
                for(int i=0;i<count;i++){
                    if(!bodies[i].gameObject.activeSelf)continue;
                    KeepOnStone(i);
                    if(boxes[i].bounds.min.y<.012f){
                        grounded++;
                        if(impact[i]==-1)impact[i]=elapsed;
                    }
                    if(!bodies[i].IsSleeping())still=false;
                }
                Contacts=grounded;
                if((still && elapsed-lastRelease>1.2f) || elapsed-lastRelease>=1.5f){
                    for(int i=0;i<count;i++)if(bodies[i].gameObject.activeSelf)bodies[i].Sleep();
                    Falling=false;
                    accumulator=0;
                }
            }
        }
        void KeepOnStone(int i)
        {
            var rb=bodies[i];
            var radius=boxes[i].bounds.extents;
            var half=area/(2*Units);
            var p=rb.position-transform.position;
            float x=half.x-radius.x-.035f;
            float z=half.y/Foreshortening-radius.z-.12f;
            if(Mathf.Abs(p.x)<=x && Mathf.Abs(p.z)<=z)return;
            p.x=Mathf.Clamp(p.x,-x,x);
            p.z=Mathf.Clamp(p.z,-z,z);
            rb.position=transform.position+p;
        }
        int ArtState(InventoryPickButton[] picks)
        {
            int state=0;
            for(int i=0;i<count;i++){
                var p=picks[i];
                if(p.isActiveAndEnabled && p.icon.enabled)state|=(p.surface.Focused?2:1)<<(2*i);
            }
            return state;
        }

        public void Project(InventoryPickButton[] picks)
        {
            if(Loot!=null){
                drawn=ArtState(picks);
                Loot.Begin();
                reveal?.Invoke();
            }
            for(int i=0;i<count;i++){
                var rb=bodies[i];
                var pick=picks[i];
                var model=pick.Appearance?.model;
                var space=InWorld?Quaternion.Inverse(environment.view.transform.rotation):CameraSpace;
                float age=impact[i]==-2?2:impact[i]<0?-1:elapsed-impact[i];
                bool launching=RevealTime>=0 && i<departures.Length;
                bool staged=Loot!=null && model && pick.Appearance.modelMaterial;
                bool airborne=launching && RevealTime<departures[i]+RunLootView.Flight;
                if(launching)age=RevealTime-departures[i]-RunLootView.Flight;
                if(age>=0 && !contacted[i]){
                    contacted[i]=true;
                    if(pick.isActiveAndEnabled && pick.icon.enabled)glow.Contact(pick.Item.Record.category,returned[i]);
                }
                float lift=Mathf.SmoothStep(0,1,age/.22f)*.034f;
                // Only the visual settles just above the stone. Physics remains at rest.
                if(model){
                    var b=model.bounds.size;
                    float halfDepth=b.z*Mathf.Max(pick.Bounds.x,pick.Bounds.y)*sizeScale/(2*Units*Mathf.Max(b.x,b.y));
                    lift+=Mathf.Max(0,halfDepth-boxes[i].size.z*.5f);
                }
                pick.WorldCenter=rb.position+Vector3.up*lift;
                pick.surface.InWorld=staged || InWorld && model;
                var p=space*(pick.WorldCenter-transform.position);
                var center=new Vector2(area.x*.5f+p.x*Units,-area.y*.5f+p.y*Units);
                float height=(Mathf.Max(0,boxes[i].bounds.min.y)+lift)*Units;
                if(staged)height=(pick.WorldCenter.y-transform.position.y)*Units;
                var rot=space*rb.rotation*Quaternion.Euler(0,0,-90*pick.Item.QuarterTurns+turnOffset[i]);
                float scale=sizeScale;
                if(returned[i] && releaseLength[i]>0 && elapsed-releaseTime[i]<.22f){
                    float initialScale=releaseLength[i]/Mathf.Max(pick.Bounds.x,pick.Bounds.y);
                    scale=Mathf.SmoothStep(initialScale,sizeScale,(elapsed-releaseTime[i])/.22f);
                }
                if(airborne && !staged){
                    float t=Mathf.Clamp01((RevealTime-departures[i])/RunLootView.Flight);
                    var from=new Vector2(area.x*.5f,-area.y*.5f)+origins[i];
                    center=Vector2.Lerp(from,center,1-(1-t)*(1-t))+Vector2.up*(Mathf.Sin(Mathf.PI*t)*102);
                    scale*=Mathf.SmoothStep(0,1,t);
                    rot=Quaternion.AngleAxis((1-t)*(i%2==0?42:-45),Vector3.forward)*rot;
                    height+=Mathf.Sin(Mathf.PI*t)*85;
                }
                pick.Project(center,rot,scale,height);
                if(staged && pick.isActiveAndEnabled && pick.icon.enabled){
                    Loot.Item(pick,center-new Vector2(area.x*.5f,-area.y*.5f),height,i,
                        launching?origins[i]:Vector2.zero,launching?RevealTime-departures[i]:RunLootView.Flight);
                }
                glow.Set(i,center+new Vector2(0,-height*.58f),reducedMotion || !pick.isActiveAndEnabled || !pick.icon.enabled?-1:age,pick.Extent);
            }
            Loot?.Present();
            glow.Refresh(count);
            if(InWorld)environment.Draw(picks,count,Units,true);
        }
    }
}
