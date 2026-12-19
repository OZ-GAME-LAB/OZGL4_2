using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
namespace GameLab.UI
{
    // 몬스터 모션(100) 적용 후 최종 위치 투영
    [DefaultExecutionOrder(160)]
    public sealed class BattleHud : MonoBehaviour
    {
        public RectTransform[] plates;
        public RectTransform targetRing,traveller;
        public TMP_Text health,defense,damage;
        public RectTransform lifeTrail;
        public RawImage previewLoss;
        public Button[] targets;
        public CanvasGroup value;
        public UiPanel panel;
        public BattleItemCue itemCue;
        [SerializeField] internal BattleBagStatus bagStatus = new();
        public Transform ground;
        public Shader monsterOutline;
        public BattleSymbols symbols;
        public BattleTurnBanner turnBanner;
        [SerializeField] Sprite soundOn, soundOff;
        [SerializeField] UiControl tooltipToggle;
        [SerializeField] internal BattleItemTip itemTip;
        internal bool ItemTips { get; private set; } = true;

        internal void ShowSound(bool muted)
        {
            var sound=panel.Find("control_sound_0")?.control;
            if(!sound)return;
            sound.frame.sprite=muted?soundOff:soundOn;
            sound.Refresh();
        }

        void ToggleItemTips(UiControl button)
        {
            ItemTips=!ItemTips;
            button.label.text=ItemTips?"툴팁 끄기":"툴팁 켜기";
        }

        internal BattleGuide Guide { get; private set; }
        internal void BindGuide(OZGL4.BattleCore.BattleController battle, PlayerStatus player, EncounterEnemySide source)
        {
            ReleaseGuide();
            if(symbols?.plate && player){
                if(tooltipToggle)tooltipToggle.gameObject.SetActive(true);
                Guide=new BattleGuide(this,battle,player,source,enemyLabels);
                InspectCost=Guide.Inspect;
                CostChanged=Guide.Refresh;
            }
        }
        internal void ReleaseGuide()
        {
            if(tooltipToggle)tooltipToggle.gameObject.SetActive(false);
            Guide?.Release();
            Guide=null;
            InspectCost=null;
            CostChanged=null;
        }
        internal BattleMonsterFocus MonsterFocus { get; private set; }
        BattleGroundMarker groundMarker;
        public event System.Action<int> TargetChosen;
        internal System.Action OpenSettings,CostChanged;
        internal System.Action<BagEntry> InspectCost;
        // internal bool BossEncounter { get; set; }
        public int VisibleCount{get;private set;}
        [System.Serializable] public struct Anchor{
            public int id;
            public Transform head,feet;
            internal OZGL4.Monsters.MonsterAppearance appearance;
            public bool isTargetable;
        }
        Camera world;
        Anchor[] actors;
        Terrain terrain;
        Vector3?[] silhouettes;
        readonly List<Vector3> vertices = new();
        readonly List<SkinnedMeshRenderer> skins = new();
        Mesh sample;
        Canvas canvas;
        float pulse=-1;
        int target=-1;
        int expected;
        BattleNumbers numbers;
        UiWidget[] enemyLabels;
        public Image forecastIcon;
        public void Attach(Camera sceneCamera,Anchor[] bindings){
            world=sceneCamera;actors=bindings;
            if(actors!=null)for(int i=0;i<actors.Length;i++)
                if(actors[i].feet)actors[i].feet.TryGetComponent(out actors[i].appearance);
            if(monsterOutline && world){
                MonsterFocus ??= new BattleMonsterFocus(monsterOutline);
                MonsterFocus.Bind(world,actors);
            }
            terrain=ground?ground.GetComponent<Terrain>():null;
            InvalidateSilhouettes();
            canvas=GetComponentInParent<Canvas>()?.rootCanvas;
            ShowCount(bindings==null?0:bindings.Length);
        }
        void Awake(){
            if(tooltipToggle)tooltipToggle.Clicked+=ToggleItemTips;
            enemyLabels=new UiWidget[plates.Length];
            for(int i=0;i<plates.Length;i++)enemyLabels[i]=panel.Find("enemy_nameplate_"+i);
            numbers=new BattleNumbers(value,damage,panel.style.typography.title);
            for(int i=0;i<targets.Length;i++){
                int index=i;
                targets[i].onClick.AddListener(()=>Choose(index));
            }
        }
        void Choose(int i){
            if(actors!=null&&i<actors.Length&&actors[i].isTargetable)TargetChosen?.Invoke(actors[i].id);
            else if(actors==null)TargetChosen?.Invoke(i);
        }
        public void ShowCount(int n){
            expected=VisibleCount=Mathf.Clamp(n,0,actors==null?plates.Length:Mathf.Min(plates.Length,actors.Length));
            for(int i=0;i<plates.Length;i++){
                plates[i].gameObject.SetActive(i<VisibleCount);
                // if(i<VisibleCount && actors!=null && enemyLabels!=null)HudLayout.Enemy(enemyLabels[i]);
                if(Guide==null && i<VisibleCount && actors!=null && enemyLabels!=null)HudLayout.Enemy(enemyLabels[i]);
                targets[i].interactable=i<VisibleCount&&(actors==null||actors[i].isTargetable);
            }
            if(target>=n)Focus(0,false);
        }
        public void Focus(int i,bool active){
            target=active&&i>=0&&i<expected?i:-1;
            Guide?.Focus(target);
            if(groundMarker!=null){
                if(target<0)groundMarker.Reset();
                return;
            }
            targetRing.gameObject.SetActive(target>=0);
            if(target>=0){targetRing.SetAsLastSibling();
                var p=plates[target].anchoredPosition;
                // targetRing.anchoredPosition=new Vector2(p.x,p.y-plates[target].rect.height*.5f-28.8f);
                targetRing.anchoredPosition=new Vector2(p.x,p.y-PlateSize(plates[target]).y*.5f-28.8f);
            }
        }
        public void Impact(string label,Vector2 origin,Color color,bool minimal){
            pulse=0;
            numbers.Show(BattleValue.Status,label,origin,minimal,color);
        }
        public void ShowValue(BattleValue kind,int amount,Vector2 origin,bool minimal){
            if(amount<=0)return;
            string text=kind switch {
                BattleValue.Hurt=>"-"+amount,BattleValue.Heal=>"+"+amount,
                BattleValue.Block=>"<size=54%>방어</size> +"+amount,_=>amount.ToString()};
            pulse=0;
            numbers.Show(kind,text,origin,minimal,Color.white);
        }
        internal int DisplayedHp { get; private set; }
        public void ShowStatus(int hp,int maxHp,int block,int previousHp){
            DisplayedHp=hp;
            health.text=hp.ToString();defense.text=block.ToString();
            panel.Find("hud_traveller_0").texts[3].text="/ "+maxHp;
            float f=Mathf.Clamp01((float)hp/Mathf.Max(1,maxHp));
            lifeTrail.gameObject.SetActive(true);
            lifeTrail.anchorMin=lifeTrail.anchorMax=Vector2.up;
            lifeTrail.pivot=new Vector2(0,.5f);lifeTrail.anchoredPosition=new Vector2(142.8f,-98.4f);
            lifeTrail.sizeDelta=new Vector2(309.6f,12f);
            var bar=(RectTransform)lifeTrail.GetChild(0);
            bar.sizeDelta=new Vector2(309.6f*f,12f);
            var trail=(RectTransform)lifeTrail.GetChild(1);
            if(previousHp>hp){
                pulse=0;
                trail.localScale=Vector3.one;
            }
            trail.anchoredPosition=new Vector2(bar.sizeDelta.x,0);
            trail.sizeDelta=new Vector2(309.6f*Mathf.Clamp01((float)previousHp/Mathf.Max(1,maxHp)-f),12f);
        }
        internal void ItemContact(int index)
        {
            if (itemCue && ContactPoint(index) is Vector3 point)itemCue.HitPoint(point);
        }

        internal Vector3? ContactPoint(int index)
        {
            if (actors==null || index<0 || index>=actors.Length) return null;
            var actor=actors[index];
            if (!actor.feet || !actor.head) return null;
            var point=Vector3.Lerp(actor.feet.position,actor.head.position,.32f);
            if (!Project(point,out var local)) return null;
            var tr=(RectTransform)transform;
            return tr.TransformPoint(local+new Vector2(tr.rect.xMin,tr.rect.yMax));
        }

        public bool Project(Vector3 point,out Vector2 position){
            position=default;
            if(!world||!canvas)return false;
            var v=world.WorldToScreenPoint(point);
            if(v.z<world.nearClipPlane||v.z>world.farClipPlane||!world.pixelRect.Contains(v))return false;
            if(!RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform,v,canvas.renderMode==RenderMode.ScreenSpaceOverlay?null:canvas.worldCamera,out var local))return false;
            var area=((RectTransform)transform).rect;
            position=new Vector2(local.x-area.xMin,local.y-area.yMax);
            return area.Contains(local);
        }
        void LateUpdate(){
            Guide?.Tick();
            numbers.Tick(Time.unscaledDeltaTime);
            if(pulse>=0){
                pulse+=Time.unscaledDeltaTime;
                float trail=1-Mathf.InverseLerp(.45f,.86f,pulse);
                if(lifeTrail.gameObject.activeSelf)lifeTrail.GetChild(1).localScale=new Vector3(trail,1,1);
                if(pulse>=.86f)pulse=-1;
            }
            ProjectAll();
            if(groundMarker!=null && target>=0 && actors!=null && target<actors.Length &&
               actors[target].isTargetable && actors[target].feet && plates[target].gameObject.activeInHierarchy)
                groundMarker.Draw(world, actors[target].feet);
        }
        internal static Vector2 PlateSize(RectTransform plate)=>Vector2.Scale(plate.rect.size,plate.localScale);
        Vector2 PlacePlate(int index, Vector2 head){
            // var size=plates[index].rect.size;
            var size=PlateSize(plates[index]);
            var area=((RectTransform)transform).rect.size;
            float half=size.y*.5f;
            float left=0;
            if(panel && panel.bagSlot && panel.bagSlot.gameObject.activeInHierarchy)
                left=panel.bagSlot.anchoredPosition.x+panel.bagSlot.rect.width*panel.bagSlot.localScale.x+14.4f;
            float x=Mathf.Clamp(head.x,left+size.x*.5f,area.x-size.x*.5f-12f);
            // // 단독 보스는 제목과 턴 표시 사이에 명패 배치
            // if(BossEncounter && expected==1){
                // var title=panel.Find("hud_place_0").anchor;
                // var turn=panel.Find("hud_turn-stamp_0").anchor;
                // const float gap=16.8f;
                // float min=Mathf.Max(left,title.anchoredPosition.x+title.rect.xMax)+gap+size.x*.5f;
                // float max=turn.anchoredPosition.x+turn.rect.xMin-gap-size.x*.5f;
                // if(min<=max)return new Vector2(Mathf.Clamp(x,min,max),-gap-half);
            // }
            // float top=-127.2f-half, bottom=-area.y+189.6f+half;
            // float y=Mathf.Clamp(head.y+half+9.6f,bottom,top);
            // 턴 표시와 피격 숫자 상승 거리 확보
            float top=-160f-half, bottom=-area.y+189.6f+half;
            float y=Mathf.Clamp(head.y+half+24f,bottom,top);
            // Keep clustered plates above the actors. At the top edge try the adjacent columns.
            for(int column=0;column<=2*index;column++){
                float u=x+((column+1)/2)*(column%2==0?-1:1)*(size.x+16.8f);
                if(u<left+size.x*.5f || u>area.x-size.x*.5f-12f)continue;
                float v=y;
                for(int attempt=0;attempt<=index;attempt++){
                    float before=v;
                    for(int j=0;j<index;j++){
                        var other=plates[j];if(!other.gameObject.activeSelf)continue;
                        var d=other.anchoredPosition;
                        // float gap=(size.y+other.rect.height)*.5f+16.8f;
                        // if(Mathf.Abs(u-d.x)<(size.x+other.rect.width)*.5f+14.4f && Mathf.Abs(v-d.y)<gap-.01f)
                        var adjacent=PlateSize(other);
                        float gap=(size.y+adjacent.y)*.5f+16.8f;
                        if(Mathf.Abs(u-d.x)<(size.x+adjacent.x)*.5f+14.4f && Mathf.Abs(v-d.y)<gap-.01f)
                            v=d.y+gap;
                    }
                    if(v>top)break;
                    if(v==before)return new Vector2(u,v);
                }
            }
            return new Vector2(x,y);
        }
        internal void SetGround(Terrain floor,Shader marker,BattleStageSet.MonsterLook look){
            terrain=floor;
            ground=floor.transform;
            groundMarker ??= new BattleGroundMarker(marker);
            groundMarker.Bind(floor,look);
            targetRing.gameObject.SetActive(false);
            InvalidateSilhouettes();
        }
        internal void InvalidateSilhouettes(){
            silhouettes=null;
            groundMarker?.Reset();
        }

        // 배치 시 실루엣 높이를 고정하고 돌진 이동만 추적
        void MeasureSilhouettes(){
            silhouettes=new Vector3?[actors.Length];
            var clip=world.projectionMatrix*world.worldToCameraMatrix;
            for(int i=0;i<actors.Length;i++){
                var root=actors[i].feet;
                if(!root||!actors[i].head)continue;
                root.GetComponentsInChildren(false,skins);
                float highest=float.NegativeInfinity;
                foreach(var skin in skins){
                    if(!skin.enabled || !skin.sharedMesh)continue;
                    if(!sample)sample=new Mesh {name="HUD silhouette"};
                    // 장비의 로컬 배율은 아래 변환 행렬에서 한 번만 적용
                    skin.BakeMesh(sample, useScale:true);
                    sample.GetVertices(vertices);
                    var matrix=clip*skin.localToWorldMatrix;
                    int best=-1;
                    for(int j=0;j<vertices.Count;j++){
                        var v=vertices[j];
                        float w=matrix.m30*v.x+matrix.m31*v.y+matrix.m32*v.z+matrix.m33;
                        if(w<=0)continue;
                        float y=(matrix.m10*v.x+matrix.m11*v.y+matrix.m12*v.z+matrix.m13)/w;
                        if(y<=highest)continue;
                        highest=y;
                        best=j;
                    }
                    if(best>=0) silhouettes[i]=root.InverseTransformPoint(skin.transform.TransformPoint(vertices[best]));
                }
                skins.Clear();
            }
        }

        public void ProjectAll(){
            // if(actors==null)return;
            if(actors==null||!world)return;
            if(silhouettes==null)MeasureSilhouettes();
            for(int i=0;i<expected;i++){
                var a=actors[i];var tr=plates[i];
                Vector2 p=default;
                // bool on=a.head&&Project(a.head.position,out p);
                var travel=a.appearance?a.appearance.HudTravel:Vector3.zero;
                bool on=a.head&&Project(a.head.position+travel,out p);
                if(on && a.feet && silhouettes[i] is Vector3 top && Project(a.feet.TransformPoint(top)+travel,out var crown))
                    p.y=crown.y;
                tr.gameObject.SetActive(on);
                if(on)tr.anchoredPosition=PlacePlate(i,p);
                // if(i==target){
                if(i==target && groundMarker==null){
                    Vector2 pos=default;
                    bool visible=on&&a.feet;
                    if(visible){
                        var point=a.feet.position;
                        // if(ground)point=ground.position+Vector3.ProjectOnPlane(point-ground.position,ground.up);
                        if(terrain)point.y=terrain.transform.position.y+terrain.SampleHeight(point);
                        else if(ground)point=ground.position+Vector3.ProjectOnPlane(point-ground.position,ground.up);
                        visible=Project(point,out pos);
                    }
                    targetRing.gameObject.SetActive(visible);if(visible)targetRing.anchoredPosition=pos;
                }
            }
        }
        void OnEnable(){
            if(target>=0 && target<plates.Length && panel.bag)panel.bag.face.target=plates[target];
        }
        // void OnDestroy()=>numbers?.Release();
        void OnDestroy(){
            if(tooltipToggle)tooltipToggle.Clicked-=ToggleItemTips;
            ReleaseGuide();
            MonsterFocus?.Release();
            groundMarker?.Release();
            if(sample)Destroy(sample);
            numbers?.Release();
        }
        bool hidingForSettings;
        internal void HideForSettings()
        {
            // 설정 복귀 시 적 명패와 월드 카메라 연결 유지
            hidingForSettings=true;
            try{panel.gameObject.SetActive(false);}
            finally{hidingForSettings=false;}
        }
        void OnDisable(){
            MonsterFocus?.Clear();
            groundMarker?.Reset();
            numbers?.Clear();
            targetRing.gameObject.SetActive(false);value.alpha=0;pulse=-1;
            lifeTrail.gameObject.SetActive(false);
            if(hidingForSettings)return;
            target=-1;
            actors=null;world=null;canvas=null;
        }
    }
}
