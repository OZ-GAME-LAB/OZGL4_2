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
    public sealed partial class BattleHud : MonoBehaviour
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
        internal TurnReadout Turn => turn;
        internal int DisplayedLimit { get; private set; }
        internal void ShowTurn(TMP_Text[] stamp, int number, string phase)
        {
            if (turn)
                turn.SetPhase(stamp, number, phase, owner && owner.reduceMotion);
            else
            {
                stamp[0].text=$"TURN {number:00}";
                stamp[1].text=phase;
            }
        }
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
            ClearExamples();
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
#if UNITY_EDITOR
        internal UiWidget PracticeSlot(int index) => enemyLabels[index];
        internal UiWidget PracticePlate => plates.Length > 3 ? PracticeSlot(3) : null;

        internal void SetPracticePlate(int count)
        {
            // 본편의 다섯 명패는 등장 연출과 보스전이 공유한다. 연습 씬에서 부족한 자리만 늘린다.
            if (plates.Length >= count) return;
            int begin = plates.Length;
            System.Array.Resize(ref plates, count);
            System.Array.Resize(ref targets, count);
            System.Array.Resize(ref enemyLabels, count);
            System.Array.Resize(ref heads, count);
            System.Array.Resize(ref occupied, count + 1);
            intents.ResizeMarks(count);
            var source = enemyLabels[2];
            for (int i=begin; i<count; i++)
            {
                int index=i;
                var copy = Instantiate(source.anchor, source.anchor.parent, false);
                copy.name = "enemy_nameplate_" + i;
                Transform Map(Transform part) => part == source.anchor ? copy :
                    Map(part.parent).GetChild(part.GetSiblingIndex());
                plates[i] = copy;
                enemyLabels[i] = new UiWidget {
                    key = copy.name, anchor = copy,
                    graphic = Map(source.graphic.transform).GetComponent<Image>(),
                    texts = System.Array.ConvertAll(source.texts, text => Map(text.transform).GetComponent<TMP_Text>())
                };
                targets[i] = copy.GetComponent<Button>();
                targets[i].onClick.AddListener(() => Choose(index));
                intents.SetPracticeMark(i,Map(intents.PracticeMark(2)).GetComponent<TMP_Text>());
            }
        }
#endif

        public int VisibleCount{get;private set;}
        [System.Serializable] public struct Anchor{
            public int id;
            public Transform head,feet;
            internal OZGL4.Monsters.MonsterAppearance appearance;
            internal OZGL4.Monsters.BossCompanion companion;
            internal bool Present => !companion || head && companion.ShowPlate;
            public bool isTargetable;
            internal bool knight;
        }
        TreantCarry carrying;
        Camera world;
        Anchor[] actors;
        Terrain terrain;
        sealed class Silhouette
        {
            public SkinnedMeshRenderer[] body;
            public Transform[] bones;
            public BossMoveArt.Tip[] canopy;
            public OZGL4.Monsters.TreantGrowth tree;
            public Vector3 treeTop, treeCenter;
            public float measuredGrowth = -1, nextSample;
            public bool settled;
            public OZGL4.Monsters.BernKnight knight;
            public float clearance=float.NaN;
            public Vector2 anchor;
            public Transform trackedHead;
        }
        Silhouette[] silhouettes;
        bool escort;
        internal bool UsesBossLayout => (presentation && presentation.PhaseTwo) || BossEffects?.PlateHead;
        internal bool EnemyAnimating => presentation && presentation.PlayingActions;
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
            slideFrame=-2;
            Entering=source && bindings is { Length: >0 };
            if(Entering){
                // HUD를 끄지 않고 다음 전투에 연결할 때도 이전 전투 문구는 여기까지만 보인다.
                numbers?.Clear();
                ArrivalStarted?.Invoke();
            }
            escort=false;
            carrying?.Reset();
            bagStatus.Carry = null;
            world=sceneCamera;actors=bindings;
            if(actors!=null)for(int i=0;i<actors.Length;i++)
                if (actors[i].feet)
                {
                    actors[i].feet.TryGetComponent(out actors[i].appearance);
                    if (actors[i].feet.TryGetComponent<OZGL4.Monsters.TreantGrowth>(out var tree) &&
                        OZGL4.Monsters.TreantTurn.Binds(tree.role))
                        tree.Carry = bagStatus.Carry = carrying ??= new TreantCarry(this);
                }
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
            // 마지막 칸은 영혼기사 전투의 경고문 영역이다. 연타 숫자도 이 칸을 피해 올라간다.
            occupied=new Rect[plates.Length+1];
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
                if(Guide==null && examples==null && i<VisibleCount && actors!=null && enemyLabels!=null)HudLayout.Enemy(enemyLabels[i]);
                targets[i].interactable=i<VisibleCount&&(actors==null||actors[i].isTargetable);
            }
            if(target>=n)Focus(0,false);
        }
        public void Focus(int i,bool active){
            target=active&&i>=0&&i<expected?i:-1;
            Guide?.Focus(target);
            if(examples!=null)for(int j=0;j<examples.Length;j++)examples[j]?.Select(j==target);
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
        public void Impact(string label,Vector2 origin,Color color,bool minimal,float hold=0){
            numbers.Show(BattleValue.Status,label,origin,minimal,color,hold:hold);
        }
        internal void BlockedStrike(Vector2 at,bool minimal)
        {
            if(BossEffects?.EclipsePulse is > 0 and var hits)
                numbers.Show(BattleValue.Block,"<size=22>막기</size> ×{0}",at,minimal,Color.white,26,pulse:hits);
            else Impact("막기",at,new Color32(170,218,255,255),minimal);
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
                BattleValue.Block=>"보호막 +"+amount,_=>amount.ToString()};
            if(kind==BattleValue.Hurt && BossEffects?.EclipsePulse is > 0 and var pulse)
                numbers.Show(kind,text,origin,minimal,Color.white,30,pulse:pulse);
            else numbers.Show(kind,text,origin,minimal,Color.white);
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
            var lines = hero.texts;
            ReadoutLine(lines[0],new Rect(159,1,116,33),22);
            ReadoutLine(lines[1],new Rect(251,2,71,33),17);
            lines[0].font=panel.style.typography.title;
            lines[0].fontStyle=FontStyles.Normal;
            lines[1].color=new Color32(235,196,143,255);
            ReadoutLine(lines[2],new Rect(193,43,62,36),25);
            ReadoutLine(lines[3],new Rect(239,43,99,36),25);
            lines[2].font=lines[3].font=lines[4].font=panel.style.typography.body;
            lines[2].fontStyle=lines[3].fontStyle=lines[4].fontStyle=FontStyles.Bold;
            lines[2].color=new Color32(255,245,227,255);
            lines[3].color=new Color32(244,228,204,255);
            ReadoutLine(lines[4],new Rect(428,41,55,40),26,TextAlignmentOptions.Center);
            lines[4].color=new Color32(185,206,222,255);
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
            var number=stamp.texts[0];
            var phase=stamp.texts[1];
            ReadoutLine(number,new Rect(151,17,53,33),24,TextAlignmentOptions.Center);
            number.font=panel.style.typography.body;
            number.fontStyle=FontStyles.Bold;
            number.raycastTarget=phase.raycastTarget=false;
            ReadoutLine(phase,new Rect(226.75f,36,112,27),23,TextAlignmentOptions.Midline);
            phase.font=panel.style.typography.title;
            phase.fontStyle=FontStyles.Normal;
            turn.Bind(this,endless,loop);
            ShowTurn(stamp.texts,1,"나의 턴");
        }

        public void ShowStatus(int hp,int maxHp,int block,int previousHp){
            bool refresh=lifeTrail.gameObject.activeSelf && DisplayedHp==hp && previousHp==hp;
            DisplayedHp=hp;
            DisplayedLimit=maxHp;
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

        public bool Project(Vector3 point,out Vector2 position) => ProjectPoint(point, out position, false);

        bool ProjectPoint(Vector3 point, out Vector2 position, bool clampToField)
        {
            position=default;
            if(!world||!canvas)return false;
            var v=world.WorldToScreenPoint(point);
            if(v.z<world.nearClipPlane||v.z>world.farClipPlane||!clampToField&&!world.pixelRect.Contains(v))return false;
            if(!RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform,v,canvas.renderMode==RenderMode.ScreenSpaceOverlay?null:canvas.worldCamera,out var local))return false;
            var area=((RectTransform)transform).rect;
            position=new Vector2(local.x-area.xMin,local.y-area.yMax);
            return clampToField || area.Contains(local);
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
            if(examples!=null)foreach(var example in examples)example?.DrawChanges(owner && owner.reduceMotion);
            numbers.Tick(Time.unscaledDeltaTime);
            if(pulse>=0){
                pulse+=Time.unscaledDeltaTime;
                float trail=1-Mathf.InverseLerp(.45f,.86f,pulse);
                if(lifeTrail.gameObject.activeSelf)lifeTrail.GetChild(1).localScale=new Vector3(trail,1,1);
                if(pulse>=.86f)pulse=-1;
            }
            ProjectAll();
            BossEffects?.DrawPlateCue();
            carrying?.Tick(owner && owner.HasModal);
            if(groundMarker!=null && ShowMarker && actors!=null && target<actors.Length &&
               actors[target].isTargetable && actors[target].feet && plates[target].gameObject.activeInHierarchy &&
               (!silhouettes[target].tree || !silhouettes[target].tree.InTransit))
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

        float bossAside, asideSpeed;
        int slideFrame = -2;

        // 머리의 이동은 그대로 투영하고, 예고를 피할 때 생긴 가로 간격만 보간한다.
        float Slide(float offset, bool immediate)
        {
            int frame = Time.frameCount;
            if (immediate || slideFrame < frame - 1)
            {
                bossAside = offset;
                asideSpeed = 0;
            }
            else if (frame != slideFrame)
            {
                float ease = offset > bossAside ? .14f : .17f;
                bossAside = Mathf.SmoothDamp(bossAside, offset, ref asideSpeed, ease, Mathf.Infinity,
                    Mathf.Min(.05f, BattleOrnament.FrameStep));
            }
            slideFrame = frame;
            return bossAside;
        }

        Vector2 PlaceBoss(Silhouette shape, Rect bounds)
        {
            var field = Field();
            var point = shape.anchor;
            float zoom = Mathf.Clamp(Mathf.Tan(36.5f * Mathf.Deg2Rad * .5f) /
                Mathf.Tan(world.fieldOfView * Mathf.Deg2Rad * .5f), .76f, 1.25f);
            float rise = shape.knight ? 50 : BossEffects.PlateRise;
            var center = point + Vector2.up * (rise * zoom + 10 - bounds.yMin);
            float ceiling = field.yMax - bounds.yMax;
            if (EnemyAnimating)
                ceiling += Mathf.SmoothStep(0, 55, Mathf.InverseLerp(-310, -162, point.y));
            center.y = Mathf.Clamp(center.y, field.yMin - bounds.yMin, ceiling);

            var cue = NoticeArea();
            float top = center.y + bounds.yMax;
            float near = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(cue.yMin - 62, cue.yMin - 4, top));
            bool reserve = shape.knight ? !EnemyAnimating : BossEffects.ReserveCue;
            float aside = reserve ? Mathf.Max(0, cue.xMax + 4 - bounds.xMin - center.x) * near : 0;
            center.x += Slide(aside, owner && owner.reduceMotion);
            if (presentation && presentation.PatternBeat is { EclipseHits: > 0 })
            {
                // 흑룡이 솟구칠 때는 명패가 머리를 따라가다가 기술명 가장자리에서 멈춘다.
                var size = ((RectTransform)transform).rect.size;
                float fit = Mathf.Min(size.x / 1920, size.y / 1080);
                float edge = cue.center.x + BattleCompass.ActionReach * fit;
                center.x += Mathf.Max(0, edge - bounds.xMin - center.x) * near;
            }
            center.x = Mathf.Clamp(center.x, field.xMin - bounds.xMin, field.xMax - bounds.xMax);
            occupied[0] = new Rect(center + bounds.min, bounds.size);
            return center;
        }

        // 내려찍기는 왕복할 때 서로 다른 묘목 앞을 지난다. 타격 시점에 맞춰 먼저 길을 비운다.
        Vector2 GroveSpace(int index, BossAlly role, Rect bounds)
        {
            if (!presentation || presentation.PlayingMove != OZGL4.Monsters.BossMove.Slam ||
                presentation.PlayingKey != MonsterActionKey.HeavyAttack ||
                presentation.SpellImpact <= 0 || occupied[0].width <= 0)
                return Vector2.zero;

            float phase = presentation.SpellFrame / presentation.SpellImpact;
            float Ease(float a, float b) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, phase));
            float gap = (occupied[0].width + bounds.width) * .5f + 8;
            if (role == BossAlly.Bud)
                return new Vector2(-gap, bounds.height + 16) * (Ease(.38f, .87f) * (1 - Ease(1.75f, 2.36f)));
            if (role == BossAlly.Shell)
            {
                // 껍질지기는 꽃지기의 머리 위를 돌아간다. 옆으로 비키기 전에 높이를 먼저 확보한다.
                float over = heads[1].height > 0 ? heads[1].yMax - heads[index].yMax - 14 : 0;
                float up = Mathf.Max(bounds.height * .46f, over);
                return new Vector2(-gap * .72f * Ease(1.31f, 1.72f) * (1 - Ease(1.85f, 2.26f)),
                    up * Ease(1.09f, 1.52f) * (1 - Ease(2.07f, 2.39f)));
            }
            return Vector2.zero;
        }

        Vector2 PlacePlate(int index,Vector2 head)
        {
            var bounds=PlateBounds(index);
            if (index == 0 && silhouettes[0].trackedHead)
                return PlaceBoss(silhouettes[0], bounds);
            if (silhouettes[index].tree)
            {
                // 기본은 각 나무의 몸통 바로 위. 문구와 배지를 포함해 겹칠 때만 기존 배치기로 비킨다.
                var box = new Rect(head.x + bounds.xMin, head.y + 18 + 94 * silhouettes[index].tree.ClearHands,
                    bounds.width, bounds.height);
                occupied[index] = NearestFree(box, index);
                return occupied[index].min - bounds.min;
            }
            if (actors[index].companion && actors[index].companion.Orb)
            {
                var at = head + Vector2.up * (bounds.height * .5f + 13);
                occupied[index] = new Rect(at + bounds.min, bounds.size);
                return at;
            }
            var center=head+Vector2.up*(24-bounds.yMin);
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
            if (actors[index].companion && actors[index].companion.FloatingWeapon)
            {
                center.y = head.y + 11 - bounds.yMin;
                if (actors[index].companion.Role == BossAlly.Bram)
                {
                    // 브람은 앞줄에 있고 이네의 지팡이는 그 뒤에 있다. 두 줄의 정면을 보존한다.
                    // 뒤쪽 지팡이의 끝까지 회피하면 대검 이름표가 지팡이 위로 뛰어오른다.
                    var field = Field();
                    center.x = Mathf.Clamp(head.x + 30, field.xMin - bounds.xMin, field.xMax - bounds.xMax);
                    center.y = Mathf.Clamp(head.y + 1 - bounds.yMin, field.yMin - bounds.yMin, field.yMax - bounds.yMax);
                    var plate = new Rect(center + bounds.min, bounds.size);
                    bool clear = true;
                    for (int i = 0; i < index; ++i)
                        if (occupied[i].Overlaps(plate)) { clear = false; break; }
                    if (clear)
                    {
                        occupied[index] = plate;
                        return center;
                    }
                }
            }
            else if (escort && index > 0)
            {
                center.y += 13;
                if (actors[index].companion)
                    center += GroveSpace(index, actors[index].companion.Role, bounds);
            }
#if UNITY_EDITOR
            if(actors[index].knight && expected==5)
            {
                // 마지막 자리가 왼쪽 가방까지 밀리지 않도록 다섯 명의 표시 폭부터 확보한다.
                var field=Field();
                float x=field.xMax-bounds.xMax;
                for(int i=expected-1;i>index;i--)
                    x-=PlateBounds(i).width+8;
                center.x=Mathf.Min(center.x,x);
            }
#endif
            var wanted=new Rect(center+bounds.min,bounds.size);
            occupied[index]=NearestFree(wanted,index);
            return occupied[index].min-bounds.min;
        }

        Rect NoticeArea()
        {
            var area=((RectTransform)transform).rect.size;
            float fit=Mathf.Min(area.x/1920,area.y/1080);
            return new Rect(area.x*.5f-266*fit,-276*fit,532*fit,190*fit);
        }

        // 기존 위치와 인접 명패의 네 변만 후보로 사용. 머리 아래로 내려가는 후보는 마지막 순위
        Rect NearestFree(Rect wanted,int count,bool reserveNotice=false)
        {
            const float gap=8;
            var field=Field();
            var best=wanted;
            var notice=NoticeArea();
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

        internal Vector2 ReadoutHint(bool top,Vector2 size)
        {
            RectTransform tr=top ? (RectTransform)turn.transform : (RectTransform)readout.transform;
            var anchor=(Vector2)((RectTransform)transform).InverseTransformPoint(tr.TransformPoint(tr.rect.center));
            var area=((RectTransform)transform).rect;
            float x=anchor.x-area.xMin+(top ? 38 : 0)-size.x*.5f;
            float y=anchor.y-area.yMax+(top ? -60-size.y : 67);
            return NearestFree(new Rect(x,y,size.x,size.y),expected,UsesBossLayout).center;
        }

        internal Vector2 DamageOrigin(int index)
        {
            // 치명타와 그로기 진입이 겹쳐도 새 상태 문구 위로 숫자가 떠오를 공간 확보
            var box=occupied[index];
            var tr=plates[index];
            float top=Mathf.Max(box.yMax,tr.anchoredPosition.y+PlateSize(tr).y*.5f+28);
            if (occupied[plates.Length].width>0)
            {
                // 위로 피하면 에단의 피해가 멀리 있는 오른쪽 설명 칸까지 넘어간다.
                // 명패 옆에서 솟도록 첫 후보를 정하고, 적이 사라져도 마지막 좌표는 유지한다.
                var center=tr.anchoredPosition;
                float half=Mathf.Max(box.width*.5f,PlateSize(tr).x*.5f);
                float side=center.x>Field().xMax-264 ? -1 : 1;
                if(index==1)side=-1;
                var spot=new Vector2(center.x+side*(half+59),Mathf.Min(center.y-23,NoticeArea().yMin-86));
                var area=NearestFree(new Rect(spot.x-47,spot.y-29,94,104),expected,true);
                return area.min+new Vector2(47,29);
            }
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
                // 베른은 혼불을 따라가므로 매 프레임 갑옷 전체를 구울 필요가 없다.
                if (feet && feet.TryGetComponent(out OZGL4.Monsters.BernKnight knight) && knight.fire)
                {
                    silhouettes[i] = new Silhouette { knight = knight, body = System.Array.Empty<SkinnedMeshRenderer>() };
                    continue;
                }
                if (feet && feet.TryGetComponent<OZGL4.Monsters.TreantGrowth>(out var tree))
                {
                    silhouettes[i] = new Silhouette { tree = tree, body = new[] { tree.body, tree.bark, tree.leaves } };
                    continue;
                }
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
        bool Crown(Silhouette shape,Matrix4x4 clip,out Vector2 crown, Vector3 viewOffset = default)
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
                // 트랜트의 축소 비율은 아래 localToWorldMatrix에서 한 번만 적용한다.
                skin.BakeMesh(sample, useScale: !shape.tree);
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
            if (!float.IsFinite(highest) || !Project(point - viewOffset, out crown)) return false;
            if (shape.tree) shape.treeTop = point - shape.tree.transform.position;
            return true;
        }

        // 성장 단계가 바뀔 때만 실제 잎·껍질·몸의 윗선을 다시 잰다. 공격이나 피격에는 자리와 높이를 유지한다.
        bool TreeAnchor(Silhouette shape, Matrix4x4 clip)
        {
            var tree = shape.tree;
            var origin = tree.transform.position;
            float growth = tree.HudGrowth;
            bool first = shape.measuredGrowth < 0;
            bool ready = tree.CanMeasureHud;
            bool changed = !Mathf.Approximately(shape.measuredGrowth, growth);
            if (first || ready && (!shape.settled || changed && Time.unscaledTime >= shape.nextSample))
            {
                if (Crown(shape, clip, out _))
                {
                    var center = tree.StanceCenter;
                    if (tree.pelvis) center = Vector3.Lerp(center, tree.pelvis.position, .55f);
                    if (first || !shape.settled) shape.treeCenter = center - origin;
                    shape.measuredGrowth = growth;
                    shape.nextSample = Time.unscaledTime + .105f;
                    shape.settled = ready;
                }
                else if (first) return false;
            }
            if (!Project(origin + shape.treeCenter, out var middle) ||
                !Project(origin + shape.treeTop, out var top)) return false;

            // 가시 덩굴목은 숙인 순간에 잎을 재도 대기 중 가장 높은 잎까지 여유를 둔다.
            // 전투 카메라에서 1080 높이 기준 몸체 원점부터 잎 끝까지 최대 132였다.
            if (tree.role == OZGL4.Monsters.TreantRole.Hook && Project(origin, out var pivot))
            {
                float fit = ((RectTransform)transform).rect.height / 1080f;
                top.y = Mathf.Max(top.y, pivot.y + 136 * fit);
            }

            // 꽃등목의 잎이 펴지고 접힐 때 계단처럼 움직이지 않도록 한다.
            float gap = top.y - middle.y;
            if (float.IsNaN(shape.clearance)) shape.clearance = gap;
            else shape.clearance = Mathf.Lerp(shape.clearance, gap, 1 - Mathf.Exp(-20 * Time.unscaledDeltaTime));
            shape.anchor = middle + Vector2.up * Mathf.Max(gap - 7, shape.clearance);
            return true;
        }

        public void ProjectAll(){
            if(actors==null||!world)return;
            if(silhouettes==null)BindSilhouettes();
            occupied[plates.Length]=expected>0 && silhouettes[0].knight ? NoticeArea() : default;
            var viewOffset = BossEffects?.PlateViewOffset() ?? Vector3.zero;
            var clip=world.projectionMatrix*world.worldToCameraMatrix;
            if (viewOffset != Vector3.zero) clip *= Matrix4x4.Translate(-viewOffset);
            // 모든 적의 머리 영역부터 확보. 다른 적이 돌진해도 명패가 얼굴을 가리지 않게 처리
            for(int i=0;i<expected;i++){
                var a=actors[i];
                var shape=silhouettes[i];
                var fixedTop=a.knight && a.head ? (Vector3?)a.head.position : a.appearance?a.appearance.StationaryCrown:null;
                var travel=a.appearance?a.appearance.HudTravel:Vector3.zero;
                // The enemy banner holds the old intent until all attacks finish.
                // Keep the queued cast visible. Clear its plate when the exit starts.
                bool hidden=!a.Present;
                if(hidden && i==target)groundMarker?.Reset();
                if (i == 0) shape.trackedHead = shape.knight ? shape.knight.fire : BossEffects?.PlateHead;
                var joint = shape.trackedHead ? shape.trackedHead : a.head;
                bool on = !hidden && a.head && ProjectPoint((fixedTop ??
                    (joint.position + (shape.trackedHead ? Vector3.zero : travel))) - viewOffset, out shape.anchor, shape.trackedHead);
                plates[i].gameObject.SetActive(on);
                heads[i]=default;
                if(!on){occupied[i]=default;continue;}
                if (shape.trackedHead)
                {
                    heads[i] = new Rect(shape.anchor.x - 61, shape.anchor.y - 83, 122, 127);
                    continue;
                }
                // 부유 무기는 고정된 HPPoint를 쓴다. 창끝과 방패의 빛줄기를 따라 명패가 움직이지 않는다.
                if (a.companion && a.companion.FloatingWeapon)
                {
                    var pylon = shape.anchor;
                    heads[i] = new Rect(pylon.x - 36, pylon.y - 96, 72, 96);
                    continue;
                }
                if (shape.tree && TreeAnchor(shape, clip))
                {
                    var tip = shape.anchor;
                    heads[i] = new Rect(tip.x - 55, tip.y - 105, 110, 105);
                    continue;
                }
                var p=shape.anchor;
                var top=p;
                if(fixedTop.HasValue && !a.knight){
                    // 멀록은 도발 표시가 켜지기 전부터 같은 자리를 확보한다.
                    var plate=plates[i];
                    var area=plate.rect;
                    if(intents && intents.MarkFrame(i) is {} badge)Include(ref area,badge);
                    var ceiling=Field().yMax-area.yMax*plate.localScale.y-PlateSize(plate).y*.5f;
                    shape.anchor.y=Mathf.Min(p.y,ceiling-24);
                    if(p.y<=ceiling)top.y=shape.anchor.y;
                    else{
                        // 머리 위가 좁으면 전열 왼쪽을 먼저 쓴다. 오른쪽 끝 개체의 자리는 비워 둔다.
                        shape.anchor.x-=PlateSize(plate).x*.25f;
                        top.x=shape.anchor.x;
                    }
                }
                else if(!a.knight && Crown(shape,clip,out var crown,viewOffset)){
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
            // 보스 연출은 LateUpdate 뒤에 끝나기도 한다. 복귀 첫 화면에 이전 카메라의 명패 위치가 남지 않게 한다.
            if (world && expected > 0 && silhouettes != null && (silhouettes[0].knight || BossEffects?.PlateHead))
                ProjectAll();
        }
        // void OnDestroy()=>numbers?.Release();
        void OnDestroy(){
            ClearExamples();
            carrying?.Dispose();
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
            if (hidingForSettings) { carrying?.Hide(); return; }
            ClearExamples();
            carrying?.Reset();
            bagStatus.Carry = null;
            pulse=-1;
            lifeTrail.gameObject.SetActive(false);
            target=-1;
            Entering=false;
            actors=null;world=null;canvas=null;presentation=null;
        }
    }
}
