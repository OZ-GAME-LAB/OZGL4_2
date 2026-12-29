using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using BossMoveArt = OZGL4.Monsters.BossMoveArt;
using BossAlly = OZGL4.Monsters.BossAlly;
namespace GameLab.UI
{
    // 몬스터 모션(100) 적용 후 최종 위치 투영
    [DefaultExecutionOrder(160)]
    public sealed class BattleHud : MonoBehaviour
    {
        internal BossField BossEffects { get; set; }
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
        UiRoot owner;
        CombatReadout readout;
        internal CombatReadout Readout=>readout;
        internal int DisplayedBlock {get; private set;}
        internal Shader PlateFinish {get;set;}
        internal string ShowAdventurer(PlayerStatus player, string defaultName)
        {
            if (!readout || !readout.portrait) return defaultName;
            int number = HudTrim.NumberOf(player);
            var title = readout.portrait.ShowPortrait(number);
            return number == 1 ? defaultName : title;
        }
        TurnReadout turn;
        internal bool ItemTips => !owner || owner.BattleItemTips;

        internal void ShowSound(bool muted)
        {
            var sound=panel.Find("control_sound_0")?.control;
            if(!sound)return;
            sound.frame.sprite=muted?soundOff:soundOn;
            sound.Refresh();
        }

        internal BattleGuide Guide { get; private set; }
        internal event System.Action<BagItem> ItemCommitted;
        internal void ReportItem(BagItem item) => ItemCommitted?.Invoke(item);
        internal void BindGuide(OZGL4.BattleCore.BattleController battle, PlayerStatus player, EncounterEnemySide source)
        {
            ReleaseGuide();
            if(symbols?.plate && player){
                if(tooltipToggle)tooltipToggle.gameObject.SetActive(false);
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
        internal BattleGroundMarker GroundMarker => groundMarker;
        OZGL4.Monsters.ChaTierView presentation;
        // 대상과 명패는 전투마다 한 번만 연다. 이후의 공격이나 설정 창은 등장이 아니다.
        internal bool Entering { get; private set; }
        internal event System.Action ArrivalStarted;
        internal bool AimingAt(int index) => ShowMarker && target == index;
        bool ShowMarker => target>=0 && !Entering;
        public event System.Action<int> TargetChosen;
        internal System.Action OpenSettings,CostChanged;
        internal System.Action<BagEntry> InspectCost;
        // internal bool BossEncounter { get; set; }
        public int VisibleCount{get;private set;}
        [System.Serializable] public struct Anchor{
            public int id;
            public Transform head,feet;
            internal OZGL4.Monsters.MonsterAppearance appearance;
            internal OZGL4.Monsters.BossCompanion companion;
            internal bool Present => !companion || head && companion.ShowPlate;
            public bool isTargetable;
        }
        Camera world;
        Anchor[] actors;
        Terrain terrain;
        sealed class Silhouette
        {
            public SkinnedMeshRenderer[] body;
            public Transform[] bones;
            public BossMoveArt.Tip[] canopy;
            public float clearance=float.NaN;
            public Vector2 anchor;
        }
        Silhouette[] silhouettes;
        bool escort;
        internal bool UsesBossLayout => presentation && presentation.PhaseTwo;
        Rect[] heads;
        readonly List<Vector3> vertices = new();
        Mesh sample;
        Canvas canvas;
        float pulse=-1;
        int target=-1;
        int expected;
        BattleNumbers numbers;
        UiWidget[] enemyLabels;
        BattleIntentView intents;
        Rect[] occupied;
        public Image forecastIcon;
        public void Attach(Camera sceneCamera,Anchor[] bindings,OZGL4.Monsters.ChaTierView source=null){
            presentation=source;
            Entering=source && bindings is { Length: >0 };
            if(Entering)ArrivalStarted?.Invoke();
            escort=false;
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
        internal void Companions(Anchor[] bindings)
        {
            actors = bindings;
            escort = bindings.Length > 1;
            for (int i = 0; i < actors.Length; i++)
            {
                if (actors[i].feet)
                {
                    actors[i].feet.TryGetComponent(out actors[i].appearance);
                    if (i > 0) actors[i].feet.TryGetComponent(out actors[i].companion);
                }
                if (i >= 3 && enemyLabels[i].EnemyLayout == null)
                    enemyLabels[i].Apply(enemyLabels[2].EnemyLayout, panel.style);
            }
            MonsterFocus?.Bind(world, actors);
            InvalidateSilhouettes();
            ShowCount(bindings.Length);
            Guide?.Extend(enemyLabels);
        }

        void Awake(){
            owner=GetComponentInParent<UiRoot>();
            intents=GetComponent<BattleIntentView>();
            occupied=new Rect[plates.Length];
            heads=new Rect[plates.Length];
            enemyLabels=new UiWidget[plates.Length];
            for(int i=0;i<plates.Length;i++)enemyLabels[i]=panel.Find("enemy_nameplate_"+i);
            numbers=new BattleNumbers(value,damage,panel.style.typography.title,occupied);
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
                plates[i].gameObject.SetActive(i<VisibleCount && (actors==null || actors[i].Present));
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
            targetRing.gameObject.SetActive(ShowMarker);
            if(target>=0){targetRing.SetAsLastSibling();
                var p=plates[target].anchoredPosition;
                // targetRing.anchoredPosition=new Vector2(p.x,p.y-plates[target].rect.height*.5f-28.8f);
                targetRing.anchoredPosition=new Vector2(p.x,p.y-PlateSize(plates[target]).y*.5f-28.8f);
            }
        }
        public void Impact(string label,Vector2 origin,Color color,bool minimal){
            numbers.Show(BattleValue.Status,label,origin,minimal,color);
        }
        internal void ReflectionValue(int damage,Vector2 at,bool minimal)
        {
            numbers.Show(BattleValue.Hurt, "반사  -" + damage, at, minimal, Color.white, 30);
        }
        public void ShowValue(BattleValue kind,int amount,Vector2 origin,bool minimal){
            if(amount<=0)return;
            string text=kind switch {
                BattleValue.Hurt=>"-"+amount,
                BattleValue.Heal=>"체력 +"+amount,
                BattleValue.Mana=>"마나 +"+amount,
                BattleValue.Block=>"방어 +"+amount,_=>amount.ToString()};
            numbers.Show(kind,text,origin,minimal,Color.white);
        }
        internal int DisplayedHp { get; private set; }
        static void ReadoutLine(TMP_Text label, Rect rect, float size, TextAlignmentOptions align=TextAlignmentOptions.MidlineLeft)
        {
            UiWidget.Place(label.rectTransform,rect);
            label.alignment=align;
            label.fontSize=label.fontSizeMax=size;
            label.fontSizeMin=size*.76f;
            label.enableAutoSizing=true;
            label.textWrappingMode=TextWrappingModes.NoWrap;
            label.color=new Color32(255,239,207,255);
        }

        internal void ArrangeStatus(UiWidget hero)
        {
            UiWidget.Place(hero.anchor,new Rect(640,879,562,124));
            if(hero.graphic)hero.graphic.enabled=false;
            if(!readout)
            {
                var old=hero.anchor.GetComponentInChildren<BattleRibbon>(true);
                if(old)old.enabled=false;
                readout=Instantiate(Resources.Load<CombatReadout>("GameLab/CombatReadout"),hero.anchor,false);
                readout.transform.SetAsFirstSibling();
            }
            if(!owner)owner=GetComponentInParent<UiRoot>();
            readout.Bind(this);
            ReadoutLine(hero.texts[0],new Rect(160,10,92,36),27);
            ReadoutLine(hero.texts[1],new Rect(257,15,90,30),20);
            hero.texts[1].color=new Color32(233,191,133,255);
            ReadoutLine(hero.texts[2],new Rect(195,49,58,34),26);
            ReadoutLine(hero.texts[3],new Rect(258,51,83,32),20);
            ReadoutLine(hero.texts[4],new Rect(433,49,65,34),24);
            lifeTrail.anchoredPosition=new Vector2(159,-98);
            lifeTrail.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,339);
        }

        internal void SetJourney(bool endless,int loop)
        {
            if(!owner)owner=GetComponentInParent<UiRoot>();
            var stamp=panel.Find("hud_turn-stamp_0");
            UiWidget.Place(stamp.anchor,new Rect(1344,59,487,82));
            if(stamp.graphic)stamp.graphic.enabled=false;
            if(tooltipToggle)tooltipToggle.gameObject.SetActive(false);
            panel.Find("control_sound_0")?.anchor.gameObject.SetActive(false);
            panel.Find("control_pause_0")?.anchor.gameObject.SetActive(false);
            if(!turn)
            {
                turn=Instantiate(Resources.Load<TurnReadout>("GameLab/TurnReadout"),stamp.anchor,false);
                turn.transform.SetAsFirstSibling();
            }
            ReadoutLine(stamp.texts[0],new Rect(205,10,100,29),18);
            stamp.texts[0].color=new Color32(240,199,139,255);
            ReadoutLine(stamp.texts[1],new Rect(101,34,193,38),27);
            turn.Bind(this,endless,loop);
        }

        public void ShowStatus(int hp,int maxHp,int block,int previousHp){
            bool refresh=lifeTrail.gameObject.activeSelf && DisplayedHp==hp && previousHp==hp;
            DisplayedHp=hp;
            DisplayedBlock=block;
            health.text=hp.ToString();defense.text=block.ToString();
            panel.Find("hud_traveller_0").texts[3].text="/ "+maxHp;
            lifeTrail.gameObject.SetActive(true);
            var bar=(RectTransform)lifeTrail.GetChild(0);
            var trail=(RectTransform)lifeTrail.GetChild(1);
            float width=lifeTrail.rect.width;
            float fill=width*Mathf.Clamp01((float)hp/Mathf.Max(1,maxHp));
            if(refresh && Mathf.Approximately(bar.sizeDelta.x,fill))return;
            bar.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,fill);
            trail.anchoredPosition=new Vector2(fill,0);
            float loss=width*Mathf.Clamp01((float)previousHp/Mathf.Max(1,maxHp))-fill;
            trail.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,Mathf.Max(0,loss));
            if(loss>0){
                pulse=0;
                trail.localScale=Vector3.one;
            }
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
        bool CanRevealTargets(){
            if(!presentation || actors==null)return true;
            if(presentation.PlayingEntrances){
                foreach(var actor in actors){
                    if(actor.isTargetable && actor.appearance && actor.appearance.EnteringField)return false;
                }
            }
            var bag=panel.bag;
            if(!bag || !bag.isActiveAndEnabled)return true;
            // 가방이 열린 뒤 전투 입력과 같은 판정을 사용한다. 별도 대기 시간은 없다.
            return !bag.Arriving && (!owner || !owner.CapturesGameInput) && bag.grid.CanPress?.Invoke()!=false;
        }
        void LateUpdate(){
            if(Entering && CanRevealTargets())Entering=false;
            Guide?.Tick();
            numbers.Tick(Time.unscaledDeltaTime);
            if(pulse>=0){
                pulse+=Time.unscaledDeltaTime;
                float trail=1-Mathf.InverseLerp(.45f,.86f,pulse);
                if(lifeTrail.gameObject.activeSelf)lifeTrail.GetChild(1).localScale=new Vector3(trail,1,1);
                if(pulse>=.86f)pulse=-1;
            }
            ProjectAll();
            if(groundMarker!=null && ShowMarker && actors!=null && target<actors.Length &&
               actors[target].isTargetable && actors[target].feet && plates[target].gameObject.activeInHierarchy)
                groundMarker.Draw(world, actors[target].feet);
        }
        internal static Vector2 PlateSize(RectTransform plate)=>Vector2.Scale(plate.rect.size,plate.localScale);
        // 명패·버튼·상태 배지의 바깥 경계. HUD 좌상단 기준, 위쪽이 +Y
        Rect PlateBounds(int index)
        {
            var plate=plates[index];
            var box=plate.rect;
            var art=enemyLabels[index]?.graphic;
            if(art) Include(ref box,art.rectTransform);
            if(intents && intents.MarkFrame(index) is { } badge && badge.gameObject.activeSelf)
                Include(ref box,badge);
            return new Rect(Vector2.Scale(box.min,plate.localScale),Vector2.Scale(box.size,plate.localScale));
        }

        static void Include(ref Rect box,RectTransform child)
        {
            var pos=(Vector2)child.localPosition;
            box=Rect.MinMaxRect(
                Mathf.Min(box.xMin,pos.x+child.rect.xMin*child.localScale.x),
                Mathf.Min(box.yMin,pos.y+child.rect.yMin*child.localScale.y),
                Mathf.Max(box.xMax,pos.x+child.rect.xMax*child.localScale.x),
                Mathf.Max(box.yMax,pos.y+child.rect.yMax*child.localScale.y));
        }

        Rect Field()
        {
            var size=((RectTransform)transform).rect.size;
            var bag=panel.bagSlot;
            float left=bag && bag.gameObject.activeInHierarchy ? bag.anchoredPosition.x+PlateSize(bag).x+14.4f : 12f;
            return Rect.MinMaxRect(left,189.6f-size.y,size.x-12f,-160f);
        }

        Vector2 PlacePlate(int index,Vector2 head)
        {
            var bounds=PlateBounds(index);
            if (actors[index].companion && actors[index].companion.Orb)
            {
                var at = head + Vector2.up * (bounds.height * .5f + 13);
                occupied[index] = new Rect(at + bounds.min, bounds.size);
                return at;
            }
            var center=head+Vector2.up*(PlateSize(plates[index]).y*.5f+24);
            if (index == 0 && UsesBossLayout)
            {
                // Keep the boss above horns and branches, clear of the centred two-line cue.
                var field = Field();
                float cueRight = ((RectTransform)transform).rect.width * .5f + 268;
                center.x = Mathf.Clamp(head.x, cueRight - bounds.xMin, field.xMax - bounds.xMax);
                center.y = field.yMax - bounds.yMax;
                occupied[index] = new Rect(center + bounds.min, bounds.size);
                return center;
            }
            if (escort && index > 0) center.y += 13;
            var wanted=new Rect(center+bounds.min,bounds.size);
            occupied[index]=NearestFree(wanted,index);
            return occupied[index].min-bounds.min;
        }

        // 기존 위치와 인접 명패의 네 변만 후보로 사용. 머리 아래로 내려가는 후보는 마지막 순위
        Rect NearestFree(Rect wanted,int count,bool reserveNotice=false)
        {
            const float gap=8;
            var field=Field();
            var best=wanted;
            var area=((RectTransform)transform).rect.size;
            float fit=Mathf.Min(area.x/1920,area.y/1080);
            var notice=new Rect(area.x*.5f-266*fit,-276*fit,532*fit,190*fit);
            int obstacles=count+expected+(reserveNotice ? 1 : 0);
            Rect Block(int i)=>i==count+expected ? notice : i<count ? occupied[i] : heads[i-count];
            float score=float.PositiveInfinity;
            for(int x=0;x<=obstacles*2;x++)
            {
                float u=wanted.x;
                if(x>0){
                    var block=Block((x-1)/2);
                    u=x%2==1 ? block.xMax+gap : block.xMin-gap-wanted.width;
                }
                u=Mathf.Clamp(u,field.xMin,field.xMax-wanted.width);
                for(int y=0;y<=obstacles*2;y++)
                {
                    float v=wanted.y;
                    if(y>0){
                        var block=Block((y-1)/2);
                        v=y%2==1 ? block.yMax+gap : block.yMin-gap-wanted.height;
                    }
                    v=Mathf.Clamp(v,field.yMin,field.yMax-wanted.height);
                    var box=new Rect(u,v,wanted.width,wanted.height);
                    float cost=(box.min-wanted.min).sqrMagnitude;
                    if(v<Mathf.Min(wanted.y,field.yMax-wanted.height)-.01f)cost+=field.size.sqrMagnitude;
                    if(cost>=score)continue;
                    for(int j=0;j<obstacles;j++)
                    {
                        var other=Block(j);
                        if(other.width<=0)continue;
                        if(box.xMin>=other.xMax+gap-.01f || box.xMax<=other.xMin-gap+.01f ||
                           box.yMin>=other.yMax+gap-.01f || box.yMax<=other.yMin-gap+.01f)continue;
                        cost+=(j<count?8:2)*field.size.sqrMagnitude;
                    }
                    if(cost>=score)continue;
                    best=box;
                    score=cost;
                    if(x==0 && y==0 && cost<field.size.sqrMagnitude)return best;
                }
            }
            return best;
        }

        internal Vector2 HintCenter(int index,Vector2 size,bool reserveNotice=false)
        {
            var box=occupied[index];
            var wanted=new Rect(box.center.x-size.x*.5f,box.yMax+10,size.x,size.y);
            return NearestFree(wanted,expected,reserveNotice).center;
        }

        internal Vector2 DamageOrigin(int index)
        {
            // 치명타와 그로기 진입이 겹쳐도 새 상태 문구 위로 숫자가 떠오를 공간 확보
            var box=occupied[index];
            var tr=plates[index];
            float top=Mathf.Max(box.yMax,tr.anchoredPosition.y+PlateSize(tr).y*.5f+28);
            return NearestFree(new Rect(tr.anchoredPosition.x-42,top+6,84,90),expected).min+new Vector2(42,22);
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
            if(occupied!=null)System.Array.Clear(occupied,0,occupied.Length);
            groundMarker?.Reset();
        }

        // 장비의 흔들림은 제외하고 머리 뼈에 연결된 몸체와 투구를 추적
        void BindSilhouettes()
        {
            silhouettes=new Silhouette[actors.Length];
            for(int i=0;i<actors.Length;i++){
                var feet=actors[i].feet;
                var parts=feet ? feet.GetComponentsInChildren<SkinnedMeshRenderer>(escort) : System.Array.Empty<SkinnedMeshRenderer>();
                var upper=System.Array.FindAll(parts,skin=>System.Array.Exists(skin.bones,
                    bone=>bone && bone.name.IndexOf("Head",System.StringComparison.OrdinalIgnoreCase)>=0));
                var shape=silhouettes[i]=new Silhouette{body=upper.Length>0?upper:parts};
                var companion=actors[i].companion;
                if(companion && shape.body.Length==1 && companion.Role is BossAlly.Bud or BossAlly.Thorn or BossAlly.Shell){
                    shape.bones=shape.body[0].bones;
                    shape.canopy=BossMoveArt.Branches(companion.Role,shape.body[0],shape.bones);
                }
            }
            if(!sample){
                sample=new Mesh{name="HUD silhouette"};
                sample.MarkDynamic();
            }
        }

        // 모션·접지·그로기 적용 후 렌더링될 자세의 화면상 최고점
        bool Crown(Silhouette shape,Matrix4x4 clip,out Vector2 crown)
        {
            float highest=float.NegativeInfinity;
            Vector3 point=default;
            foreach(var skin in shape.body){
                if(!skin || !skin.enabled || !skin.gameObject.activeInHierarchy || skin.forceRenderingOff || !skin.sharedMesh)continue;
                // 묘목 셋의 명패는 같은 포즈의 가지 끝을 투영한다. 모델이 바뀌면 원래 계산을 쓴다.
                if(shape.canopy!=null){
                    foreach(var tip in shape.canopy){
                        var worldTip=tip.Position(shape.bones);
                        var screen=clip*new Vector4(worldTip.x,worldTip.y,worldTip.z,1);
                        if(screen.w<=0 || screen.y/screen.w<=highest)continue;
                        highest=screen.y/screen.w;
                        point=worldTip;
                    }
                    continue;
                }
                skin.BakeMesh(sample,useScale:true);
                sample.GetVertices(vertices);
                var matrix=clip*skin.transform.localToWorldMatrix;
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
                if(best>=0)point=skin.transform.TransformPoint(vertices[best]);
            }
            crown=default;
            return float.IsFinite(highest) && Project(point,out crown);
        }

        public void ProjectAll(){
            if(actors==null||!world)return;
            if(silhouettes==null)BindSilhouettes();
            var clip=world.projectionMatrix*world.worldToCameraMatrix;
            // 모든 적의 머리 영역부터 확보. 다른 적이 돌진해도 명패가 얼굴을 가리지 않게 처리
            for(int i=0;i<expected;i++){
                var a=actors[i];
                var shape=silhouettes[i];
                var travel=a.appearance?a.appearance.HudTravel:Vector3.zero;
                // The enemy banner holds the old intent until all attacks finish.
                // Keep the queued cast visible. Clear its plate when the exit starts.
                bool hidden=!a.Present;
                if(hidden && i==target)groundMarker?.Reset();
                bool on=!hidden && a.head && Project(a.head.position+travel,out shape.anchor);
                plates[i].gameObject.SetActive(on);
                heads[i]=default;
                if(!on){occupied[i]=default;continue;}
                var p=shape.anchor;
                var top=p;
                if(Crown(shape,clip,out var crown)){
                    top=crown;
                    // 고개를 들 때는 즉시 확보하고 숙일 때만 천천히 복귀
                    float offset=top.y-p.y;
                    if(float.IsNaN(shape.clearance) || offset>shape.clearance)shape.clearance=offset;
                    // 게이지를 읽는 도중 명패가 내려와 다른 설명으로 바뀌는 현상 방지
                    else if(shape.clearance>offset+4 && !(intents && intents.Inspecting(i)))
                        shape.clearance=Mathf.Lerp(shape.clearance,offset+4,1-Mathf.Exp(-6*Time.unscaledDeltaTime));
                    shape.anchor.y+=shape.clearance;
                }
                // 마지막 타격을 기다리는 적은 원래 모델이 꺼져 있으므로 직전 명패 높이를 유지한다.
                else if(a.feet && !a.feet.gameObject.activeInHierarchy && !float.IsNaN(shape.clearance)){
                    shape.anchor.y+=shape.clearance;
                    top=shape.anchor;
                }
                float left=Mathf.Min(p.x,top.x)-36, right=Mathf.Max(p.x,top.x)+36;
                heads[i]=Rect.MinMaxRect(left,top.y-70,right,top.y);
            }
            for(int i=0;i<expected;i++){
                var a=actors[i];var tr=plates[i];
                bool on=tr.gameObject.activeSelf;
                if(on)tr.anchoredPosition=PlacePlate(i,silhouettes[i].anchor);
                // if(i==target){
                if(i==target && groundMarker==null){
                    Vector2 pos=default;
                    bool visible=ShowMarker && on && a.feet;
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
            targetRing.gameObject.SetActive(false);value.alpha=0;
            if(hidingForSettings)return;
            pulse=-1;
            lifeTrail.gameObject.SetActive(false);
            target=-1;
            Entering=false;
            actors=null;world=null;canvas=null;presentation=null;
        }
    }
}
