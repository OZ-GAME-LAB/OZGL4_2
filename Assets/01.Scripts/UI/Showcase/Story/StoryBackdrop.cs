using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    // 배경과 글자 뒤의 그라데이션을 분리해 대사와 선택지는 항상 제자리에 둔다.
    public sealed partial class StoryBackdrop : RawImage
    {
        // 대화 중에만 현재 장소의 소형 무대를 켠다. 정지 삽화와 전투는 각자의 카메라를 쓴다.
        GameObject room;
        Camera stage;
        Light hearth;
        Transform platters;
        GameObject fullLoaf,openLoaf;
        RenderTexture target;
        Vector3 rest;
        Quaternion roadRotation;
        float warmth;
        string roomKey;
        internal bool Live=>stage && stage.enabled;

        void Stage(string key)
        {
            bool ordering=key=="bakery";
            // 실제 맵에서 촬영한 배경은 그대로 둔다. 새 무대가 있는 장소만 별도 카메라로 비춘다.
            key=key switch{
                "hearth"=>"camp","bakery" or "baskets"=>"shop",
                "seam" or "reach"=>"outpostRescue",
                _=>key
            };
            bool view=key is "camp" or "bridge" or "shop" or "outpostRescue" or "rainRoad";
            if(view && key!=roomKey){
                ReleaseRoom();
                roomKey=key;
                var prefab=Resources.Load<GameObject>("GameLab/Story/Rooms/"+key);
                if(prefab){
                    room=Instantiate(prefab,new Vector3(1240,0,1180),Quaternion.identity);
                    stage=room.GetComponentInChildren<Camera>(true);
                    rest=stage.transform.localPosition;
                    if(key=="rainRoad")roadRotation=stage.transform.localRotation;
                    hearth=room.transform.Find("Firelight")?.GetComponent<Light>();
                    warmth=hearth?hearth.intensity:0;
                    if(key=="shop"){
                        platters=room.transform.Find("Loaves");
                        if(platters && platters.childCount>0){
                            var plate=platters.GetChild(0);
                            fullLoaf=plate.Find("Morning roll")?.gameObject;
                            openLoaf=plate.Find("Shared roll")?.gameObject;
                    FindHeels(plate);
                        }
                    }
                    int width=Mathf.Clamp(Screen.width/16*16,960,1920);
                    target=RenderTexture.GetTemporary(width,width*9/16,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Default,2);
                    target.filterMode=FilterMode.Bilinear;
                    stage.targetTexture=target;
                }
            }
            if(!stage)return;
            if(ordering && platters)platters.gameObject.SetActive(false);
            if(room.activeSelf!=view)room.SetActive(view);
            stage.enabled=view;
            if(view){
                texture=target;
                distance=roomKey=="outpostRescue"?2.36f:roomKey=="rainRoad"?1.03f:1.88f;
                lantern=0;
                shafts=0;
            }
        }

        void ReleaseRoom()
        {
            if(stage){stage.enabled=false;stage.targetTexture=null;}
            if(room){room.SetActive(false);Destroy(room);}
            if(target){
                if(texture==target)texture=source;
                RenderTexture.ReleaseTemporary(target);
            }
            room=null;stage=null;target=null;roomKey=null;hearth=null;
            platters=null;fullLoaf=openLoaf=null;leftHeel=rightHeel=null;
        }

        internal void Serve(float elapsed,bool still,bool shared)
        {
            if(!platters)return;
            if(!platters.gameObject.activeSelf)platters.gameObject.SetActive(true);
            float progress=still || shared?1:Mathf.SmoothStep(0,1,Mathf.Clamp01(elapsed/.68f));
            platters.localPosition=new Vector3(.882f,0,.038f)*(1-progress);
            Separate(elapsed,still,shared);
        }

        bool full,options;
        Texture2D source,sky;
        StoryDistortion effect;
        Color tint;
        Material lens;
        float distance,shafts,lantern;

        internal void Light(float time,float intensity)
        {
            if(Live){
                if(hearth)hearth.intensity=warmth*intensity;
                float arc=Mathf.Sin(time*.31f);
                stage.transform.localPosition=rest+stage.transform.right*(arc*.005f)+stage.transform.forward*(.005f*(1-Mathf.Cos(.39f*time)));
            }
            if(lens)lens.SetVector("_Lens",new Vector4(distance,shafts,lantern*intensity,time));
        }
        float inset,cartLift;

        internal void LiftCart(float amount)
        {
            if(Mathf.Approximately(cartLift,amount))return;
            cartLift=amount;
            SetVerticesDirty();
        }

        float roll,lower;
        // 입력 좌표를 고정하고, 같은 각도로 기운 시야 안에서 바닥 쪽만 더 보여 준다.
        internal void Fall(float degrees,float drop)
        {
            if(roll==degrees && lower==drop)return;
            roll=degrees;
            lower=drop;
            SetVerticesDirty();
        }
        // 내 손과 가방을 내려다보던 시선이 끈을 멘 후에야 다시 돌문을 향한다.
        internal void RoadView(string shot,float t,bool blade,bool still)
        {
            if(roomKey!="rainRoad" || !Live)return;
            bool sling=shot=="predShoulder", wrist=shot is "predKnot" or "predUntie";
            float finish=sling?HuntShot.Up(t,1.17f,2.28f):0;
            float stoop=sling?HuntShot.Hit(t,.846f,.386f):0;
            float release=shot=="predUntie"?HuntShot.Up(t,1.282f,1.85f):0;
            float lift=wrist?1-release : blade?0:1-HuntShot.Up(t,0,.68f);
            float contact=blade||still||wrist?0:HuntShot.Hit(t,HuntShot.OnRoad+.053f,.073f);
            float retreat=blade && !sling && !still?1-HuntShot.Up(t,0,.65f):0;
            float roll=sling && !still?3.83f*HuntShot.Hit(t,1.43f,.27f)-.91f*HuntShot.Hit(t,1.97f,.14f):0;
            var head=stage.transform;
            head.localRotation=roadRotation*Quaternion.Euler(3.62f*stoop-3*lift+.73f*contact-4.6f*finish+
                .59f*retreat,(wrist?-.54f:0)+9.5f*finish+.68f*stoop,roll-.77f*lift+1.36f*retreat);
            head.localPosition=rest+new Vector3(0,.16f*lift-.022f*contact+.36f*finish-.07f*stoop,0)
                +head.forward*(.136f*stoop-.048f*lift-.18f*finish-.087f*retreat)
                +head.right*(.088f*finish-.047f*stoop);
            if(!still)head.localPosition+=head.right*(.004f*Mathf.Sin(1.81f*t));
        }

        // 흰 천을 보고 돌아가는 길. 어깨끈을 추슬러 멘 뒤, 짧게 두 걸음 나아가며 고개를 든다.
        internal void WalkOut(float time,bool still)
        {
            if(!Live || roomKey!="rainRoad")return;
            float t=still?5.7f:Mathf.Min(time,8);
            float lift=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.08f,1.1f,t));
            float a=Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,7.6f,t));
            float weight=lift*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(3.6f,5.7f,t)));
            float turn=1.7f*Mathf.Sin(t*3.113f)*weight;
            float step=Mathf.Sin(t*6.226f)*weight;
            var head=stage.transform;
            head.localRotation=roadRotation*Quaternion.Euler(6.8f-10.4f*lift-2.2f*a+.26f*step,
                1.9f+7.6f*a+.44f*turn,-4.6f*(1-lift)+.52f*turn);
            head.localPosition=rest+new Vector3(0,.098f+.203f*lift-.027f*step,0)+
                head.forward*(1.36f*a-.063f*step)+head.right*(.048f*turn+.047f*lift);
            tint=new Color(1,.946f,.864f);
        }

        Vector2 shift;
        internal void Focus(float zoom,Vector2 aim=default)
        {
            if(Mathf.Abs(zoom-inset)<.0001f && aim==shift)return;
            shift=aim;
            inset=zoom;
            SetVerticesDirty();
        }

        // 원본 맵 카메라가 비워 둔 먼 하늘만 채운다. 위치마다 능선의 방향과 높이를 맞춘다.
        void Horizon(string key)
        {
            if(!lens)return;
            var frame=key switch{
                // 세로 범위, 가로 폭, 가로 시작점, 노출
                "cart"=>new Vector4(.432f,.94f,.035f,.94f),
                "grove"=>new Vector4(.452f,-.87f,.91f,.79f),
                "arch"=>new Vector4(.565f,.897f,.058f,.85f),
                "pool"=>new Vector4(.418f,-.88f,.94f,.77f),
                "stars" or "outpost"=>new Vector4(.532f,.83f,.13f,1.02f),
                "wheel"=>new Vector4(.426f,-.87f,.91f,.79f),
                "rain"=>new Vector4(.347f,-.84f,.92f,.68f),
                "camp"=>new Vector4(.46f,-.93f,.975f,.63f),
                "outpostRescue"=>new Vector4(.48f,.83f,.13f,1.04f),
                "rainRoad"=>new Vector4(.46f,-.93f,.978f,.73f),
                _=>Vector4.zero
            };
            if(frame.x>0 && !sky){
                sky=Resources.Load<Texture2D>("GameLab/Story/Backdrops/ridges");
                if(sky)lens.SetTexture("_Ridges",sky);
            }
            if(frame.x>0 && Live)stage.backgroundColor=new Color(69/255f,97/255f,112/255f,0);
            lens.SetVector("_Horizon",sky?frame:Vector4.zero);
        }

        internal void Show(string key,bool cut,bool choosing,BagStory.Cue cue,bool reduce)
        {
            if(!lens){
                var shader=Resources.Load<Shader>("GameLab/Story/StoryFocus");
                if(shader && shader.isSupported){
                    lens=new Material(shader){hideFlags=HideFlags.HideAndDontSave,name="Story Focus"};
                    material=lens;
                }
            }
            distance=key switch{
                "ring" or "ledger" or "wrist"=>6f,
                "dawn" or "door" or "inside" or "baskets"=>1.75f,"reach"=>4.6f,
                "rain" or "outpost"=>2.8f,"grove" or "arch" or "cart" or "pool"=>1.96f,
                _=>0
            };
            shafts=key switch{"grove"=>.94f,"cart"=>.69f,"arch"=>.53f,"wheel"=>.44f,_=>0};
            lantern=key is "grove" or "arch" or "cart" or "pool"?1:0;
            Light(0,1);
            string roomName=key;
            key=key switch{"reach" or "seam" or "rainRoad"=>"outpost","door"=>"wayOut","dawn"=>"roadHome","promise"=>"outpostThread","bridge"=>"arch","keepsake"=>"blue","stitch"=>"thread","freed" or "inside" or "again"=>"wheel",
                "threshold"=>"door","signature"=>"cart","last" or "quiet"=>"lastLight","baskets"=>"bakery","ring"=>"pool","ledger"=>"cart","wrist"=>"stars",_=>key};
            bool changed=!source || source.name!=key;
            if(changed || reduce || cue!=BagStory.Cue.None)StopEffect();
            if(changed){
                source=Resources.Load<Texture2D>("GameLab/Story/Backdrops/"+key);
            }
            tint=key switch{
                "rain" or "outpost"=>new Color(.61f,.78f,.92f),
                "seam"=>new Color(.76f,.80f,1),
                "grove" or "arch" or "pool" or "cart"=>new Color(.89f,.91f,.94f),
                "stars" or "feast"=>new Color(.94f,.83f,.79f),
                _=>Color.white
            };
            texture=source;
            Stage(roomName);
            Horizon(Live?roomKey:key);
            if(Live && roomName=="reach")distance=4.6f;
            if(Live)tint=Color.white;
            if(lens)lens.SetVector("_Room",Live && roomKey!="shop"?new Vector4(1,roomKey=="camp"?1:0,0,roomKey=="camp"?1:0):Vector4.zero);
            full=cut;options=choosing;
            SetVerticesDirty();
            // 같은 배경에서 대사만 바뀌면 비와 문이 열리는 동작은 그대로 이어진다.
            if(Live || reduce || !source || cue==BagStory.Cue.None)return;
            effect=StoryDistortion.Create(source,cue,key=="lastLight");
            if(effect==null)return;
            effect.Draw(0);
            texture=effect.Frame;
        }

        void Update()
        {
            if(effect!=null && !effect.Draw(Time.unscaledDeltaTime))StopEffect();
        }

        internal void StopEffect()
        {
            if(effect==null)return;
            texture=source;
            effect.Dispose();
            effect=null;
        }

        protected override void OnDisable()
        {
            StopEffect();
            ReleaseRoom();
            if(lens){
                material=null;
                Destroy(lens);
                sky=null;
                lens=null;
            }
            base.OnDisable();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var r=rectTransform.rect;
            const int cols=24,rows=20;
            float cs=Mathf.Cos(roll*Mathf.Deg2Rad);
            float sn=Mathf.Sin(roll*Mathf.Deg2Rad);
            float width=(1-2*lower)/Mathf.Max(.1f,Mathf.Abs(cs)+Mathf.Abs(sn)*16/9);
            for(int j=0;j<=rows;j++)
            for(int i=0;i<=cols;i++){
                float u=(float)i/cols,v=(float)j/rows;
                var uv=new Vector2(u,v)*(1-inset)+Vector2.one*inset*.5f+shift;
                if(roll!=0 || lower!=0){
                    Vector2 p=uv-Vector2.one*.5f;
                    uv=new Vector2(.5f,.5f-lower)+width*new Vector2(p.x*cs-p.y*sn*9/16,p.y*cs+p.x*sn*16/9);
                }
                if(cartLift>0){
                    float right=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.06f,.66f,u));
                    float ground=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.1f,.31f,v));
                    uv.y-=cartLift*right*ground*.034f;
                }
                float edge=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.38f,0,v));
                float shade=1-(full?.89f:.73f)*edge-.52f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.78f,1,v));
                if(options){
                    float right=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.36f,.56f,u));
                    float pool=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.75f,.50f,v));
                    shade*=1-.69f*right*pool;
                }
                float x=u*2-1,y=v*2-1;
                shade*=1-.22f*x*x-.16f*x*x*y*y;
                if(QualitySettings.activeColorSpace==ColorSpace.Linear)shade=Mathf.LinearToGammaSpace(shade*shade);
                vh.AddVert(new Vector3(r.xMin+u*r.width,r.yMin+v*r.height),new Color(shade*tint.r,shade*tint.g,shade*tint.b,1),uv);
                if(i==0 || j==0)continue;
                int k=j*(cols+1)+i;
                vh.AddTriangle(k-cols-2,k-1,k);vh.AddTriangle(k-cols-2,k,k-cols-1);
            }
        }
    }
}
