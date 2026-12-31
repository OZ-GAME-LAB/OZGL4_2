using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;

namespace GameLab.UI
{
    // 전투 결과만 표시. 슬롯과 입력 영역은 고정
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed partial class BattleItemCue : MaskableGraphic
    {
        public TalkingBag bag;
        public Image remnant;
        UiRoot root;
        public AudioClip steel,brace,arcane,elixir;
        readonly System.Collections.Generic.List<(Vector2 origin,Color color)> gems=new();
        enum Gesture { None, Blade, Guard, Cast, Drink, Denied, Shot, Pulse, Spin }
        enum Family { Physical, Magic, Chaos, Block, Weaken, Heal, Mana, Boost, Passive, Other }
        Gesture gesture;
        Family family;
        BagItemView hover,source;
        internal BagInventory BattleInventory { get; set; }
        BagInventory CueInventory => BattleInventory ?? PlayerBag.Instance.Inventory;
        BagEntry entry;
        Vector2 center,rest;
        Vector2 grip,edge,artSize,localGrip,localEdge;
        float windup,strike;
        int originalOrder=-1;
        float elapsed,lift,pitch;
        Color tint;
        internal bool FinishingGrowth
        {
            get
            {
                if(!isActiveAndEnabled)return false;
                if(growth?.Finishing==true || InfiniteStrike)return true;
                // 승리 전환 전에 코어·룰렛의 마지막 권갑 타격까지 재생
                foreach(var next in chain)if(next.mana>0)return true;
                return false;
            }
        }
        internal bool Presenting => accepted && entry!=null || growth?.Changing==true;
        int strikeMana;
        GauntletEffect infinity;
        bool InfiniteStrike=>strikeMana>0;
        bool ChargedSnap=>strikeMana>=Gauntlet.SnapMana;
        bool accepted=>gesture!=Gesture.None && gesture!=Gesture.Denied;
        float duration=>reduced?.19f:gesture switch{
            Gesture.Shot=>Max(Launch+flightTime+.22f,passageTime+.4f),
            Gesture.Blade when InfiniteStrike=>ContactAt+.8f,
            Gesture.Blade when Id==11034=>ContactAt+(signature.dice.Grade==3?.65f:.48f),
            Gesture.Blade=>ContactAt+.45f,
            Gesture.Denied=>.3f,Gesture.Drink=>.79f,Gesture.Cast=>.75f,_=>.67f
        };
        bool bound=>source && source.isActiveAndEnabled && source.entry==entry;
        bool reduced=>root && root.reduceMotion;
        // 기본 마법봉은 가방에서 마나 색상을 쓰지만 발사음은 공격 동작에 맞춘다.
        bool AttackCast => family == Family.Magic || ItemLinks.LeavesEcho(entry.source);
        bool GreatswordCast => AttackCast || ItemLinks.Direct(entry.source);

        protected override void OnEnable()
        {
            base.OnEnable();
            if(!Application.isPlaying || !bag)return;
            maskable=false;
            root=GetComponentInParent<UiRoot>();
            WeaponAudio.Load();
            bag.grid.Inspected+=Inspect;
        }

        protected override void OnDisable()
        {
            if(bag)bag.grid.Inspected-=Inspect;
            FinishSequence();chainHead=null;
            Clear();
            ClearLevels();
            infinity?.Dispose();
            infinity=null;
            growth?.Dispose();
            growth=null;
            base.OnDisable();
        }

        bool spellbladeSwing;
        bool exchangeShot => spellbladeSwing && gesture==Gesture.Shot;
        void Clear()
        {
            EndSignature();
            swinging=null;
            worldContact=false;
            spellbladeSwing=false;
            if(InfiniteStrike)infinity?.EndStrike();
            strikeMana=0;
            consumedEcho=spentRage=0;
            contacts.Clear();
            latched=ignited=false;
            notesLeft=0;
            diceLink=false;
            Land();
            rewardItem=null;
            gems.Clear();
            if(source && entry!=null){
                if(bound){
                    if(originalOrder>=0)source.transform.SetSiblingIndex(originalOrder);
                    var tr=source.icon.rectTransform;
                    tr.anchoredPosition=rest;
                    tr.localRotation=Quaternion.Euler(0,0,entry.tilt);
                }
                source.icon.rectTransform.localScale=Vector3.one;
                source.Select(false);
            }
            if(remnant)remnant.enabled=false;
            source=null;entry=null;hover=null;
            originalOrder=-1;
            flowAt=0;
            elapsed=lift=0;gesture=Gesture.None;
            SetVerticesDirty();
        }

        void Inspect(BagItemView item)
        {
            if(gesture!=Gesture.None){hover=item;return;}
            if(hover==item)return;
            Clear();
            if(item && !bag.Folded && !bag.grid.IsDragging){
                Take(item);
                hover=item;
                item.Select(true,false,true);
            }
        }

        void Take(BagItemView view)
        {
            source=view;
            entry=view.entry;
            var icon=view.icon.rectTransform;
            rest=icon.anchoredPosition;
            center=rectTransform.InverseTransformPoint(icon.position);
            pitch=bag.grid.Pitch;
            var box=icon.rect.size;
            var art=view.icon.sprite?view.icon.sprite.rect.size:box;
            artSize=art*Min(box.x/Max(1,art.x),box.y/Max(1,art.y));
        }

        internal void ShowExample(BagEntry sample,bool shortage=false)
        {
            if(sample?.source==null || sample.source.Record.category==ItemCategory.Gem)return;
            Prepare(sample.source);
            Resolve(!shortage,shortage);
        }

        // 소모 전 원래 아이콘의 위치와 회전 보관
        internal void Prepare(BagItem item)
        {
            var pointer=hover;
            float focus=source && source==pointer?lift:0;
            Clear();
            foreach(var view in bag.grid.Items){
                if(!view.isActiveAndEnabled || view.entry.source!=item)continue;
                Take(view);
                hover=pointer;
                if(pointer==view)lift=focus;
                if(item.Record.category==ItemCategory.Consumable){
                    remnant.sprite=entry.icon;
                    remnant.rectTransform.sizeDelta=view.icon.rectTransform.rect.size;
                    remnant.rectTransform.anchoredPosition=center;
                    remnant.rectTransform.localRotation=Quaternion.Euler(0,0,entry.tilt);
                    remnant.rectTransform.localScale=Vector3.one;
                    remnant.color=Color.white;
                }
                return;
            }
        }

        internal void Deny(BagItem item,bool manaShort=false)
        {
            Prepare(item);
            if (manaShort && root && bag && !bag.face.Speaking)
                root.PlayContact(root.Sounds?.manaDenied, .79f, .35f);
            Resolve(false,manaShort);
        }

        // 효과 계열은 시트 기준, 동작은 실제 사용 형태 기준
        static Family Classify(ItemRecord data) => data.category==ItemCategory.Gem && data.Effect!=EffectKey.Feather ? Family.Passive : data.Effect switch{
            EffectKey.WindBow or EffectKey.SteelCrossbow or EffectKey.SiegeHammer or EffectKey.Flail=>Family.Physical,
            EffectKey.PulseCore or EffectKey.Moonwell or EffectKey.ArcaneDamage=>Family.Mana,
            EffectKey.BladeWheel=>Family.Boost,
            EffectKey.Censer or EffectKey.Ember=>Family.Magic,
            EffectKey.RemedyPouch=>Family.Heal,
            EffectKey.SealBuff or EffectKey.MassWeaken=>Family.Weaken,
            EffectKey.Crescent or EffectKey.Feather=>Family.Block,
            EffectKey.PhysicalDamage=>Family.Physical,
            EffectKey.Burn=>Family.Magic,
            EffectKey.Pierce=>Family.Chaos,
            EffectKey.Block=>Family.Block,
            EffectKey.Weaken=>Family.Weaken,
            EffectKey.Heal=>Family.Heal,
            EffectKey.Mana=>Family.Mana,
            EffectKey.Boost=>Family.Boost,
            _=>Family.Other
        };

        Gesture Motion(ItemRecord data)
        {
            if(data.category==ItemCategory.Consumable)return bound ? Gesture.Cast : Gesture.Drink;
            if(data.Effect is EffectKey.WindBow or EffectKey.SteelCrossbow)return Gesture.Shot;
            if(data.Effect==EffectKey.PulseCore)return Gesture.Pulse;
            if(data.Effect==EffectKey.BladeWheel)return Gesture.Spin;
            if(family==Family.Block)return Gesture.Guard;
            var art=entry.appearance;
            if(family==Family.Physical || family==Family.Chaos && art!=null && art.grip!=art.edge)
                return Gesture.Blade;
            return Gesture.Cast;
        }

        AudioClip UseSound(InventorySoundSet.Feedback clips)
        {
            if(gesture==Gesture.Pulse || gesture==Gesture.Spin)return clips.relay;
            if(gesture==Gesture.Shot)return clips.rift;
            if(family==Family.Heal && gesture==Gesture.Cast)return clips.elixir;
            var clip=family switch{
                Family.Chaos=>gesture==Gesture.Blade ? clips.rift : clips.arcane,
                Family.Magic=>clips.magic,
                Family.Weaken=>clips.hex,
                Family.Block=>clips.brace,
                Family.Physical=>clips.steel,
                _=>gesture==Gesture.Drink ? clips.elixir : clips.arcane
            };
            if(clip)return clip;
            return gesture switch{
                Gesture.Blade=>steel,Gesture.Guard=>brace,Gesture.Drink=>elixir,_=>arcane
            };
        }

        internal void Resolve(bool used,bool manaShort=false,bool actual=false,ItemLinks.ProjectilePath path=default)
        {
            if(!isActiveAndEnabled || entry==null)return;
            if(manaShort)bag.mana.Denied();
            var data=entry.source.Record;
            family=Classify(data);
            if(family==Family.Passive){Clear();return;}
            gesture=used ? (actual && data.category==ItemCategory.Consumable ? Gesture.Drink : Motion(data)) : Gesture.Denied;
            elapsed=0;
            tint=!used ? new Color32(255,128,80,255) : family switch{
                Family.Physical=>new Color32(255,205,114,255),
                Family.Magic=>new Color32(255,163,75,255),
                Family.Block=>new Color32(110,211,255,255),
                Family.Weaken=>new Color32(128,218,170,255),
                Family.Heal=>new Color32(255,112,87,255),
                Family.Boost=>new Color32(255,194,75,255),
                Family.Mana=>new Color32(107,220,255,255),
                _=>new Color32(173,156,255,255)
            };
            if(used)tint=Accent(Id,tint);
            if(gesture==Gesture.Shot)Aim(actual ? path : ItemLinks.Shot(CueInventory,entry.source));
            if(gesture==Gesture.Blade && bound)FitSwing();
            if(Id==11007 || Id==11014)tint=new Color32(255,143,61,255);
            if(Id==11012)tint=new Color32(142,218,255,255);
            if(gesture==Gesture.Drink){
                remnant.enabled=!reduced;
                source=hover=null;
            }else if(bound){
                if(accepted){
                    originalOrder=source.transform.GetSiblingIndex();
                    source.transform.SetAsLastSibling();
                }
                source.Select(true);
            }
            if(!used)return;
            if(bag.Owner && bag.Owner.Run)bag.Say("",true);
            if(!actual)foreach(var other in bag.grid.Items){
                if(!other.isActiveAndEnabled || !InventoryActions.Affects(other.entry.source,entry.source))continue;
                var origin=(Vector2)rectTransform.InverseTransformPoint(other.icon.transform.position);
                gems.Add((origin,LinkInk(other.entry.source)));
            }
            var clip=UseSound(root.Feedback);
            bag.React(gesture==Gesture.Guard?BagReaction.Guard:BagReaction.Attack,!clip && clips==null);
            Score(clip);
            if(!reduced)bag.face.Look(bag.face.FollowItem(rectTransform.TransformPoint(center)),.46f);
        }

        static float Ease(float t)=>SmoothStep(0,1,t);
        static float Beat(float time,float at,float rise,float fall)
            =>time<at?Ease((time-at)/rise+1):1-Ease((time-at)/fall);

        void LateUpdate()
        {
            if(!Application.isPlaying || !root)return;
            growth?.Tick(root.HasModal || root.IsBlocked || bag.Folded || reduced);
            // if(entry==null)return;
            // 재생할 아이콘이 사라졌으면 기다리던 피해를 모두 보여 주어 전투 입력이 막히지 않게 한다.
            if(entry==null){if(chain.Count>0)FinishSequence();return;}
            if(root.HasModal || root.IsBlocked || bag.Folded || (gesture!=Gesture.Drink && !bound)){
                FinishSequence();chainHead=null;
                ClearLevels();
                Clear();return;
            }

            // 연쇄 공격 동작이 닿기 전에 끊기면 그 피해를 바로 보여 주고 남은 연쇄를 이어 간다.
            if(swinging && chainHead!=null && !swinging.IsPlayingAction)LandStrike(entry.source);
            if(swinging)
            {
                // if(!swinging.IsPlayingAction){Clear();return;}
                // 타격 전에 동작이 끊기면 전류를 내보내지 않았으므로 숫자도 지운다.
                if(!swinging.IsPlayingAction){ClearLevels();Clear();return;}
                float progress=swinging.SwingProgress;
                // 모험가 검격의 후반 감속을 보정한다. 피해 이벤트는 원본 클립에 그대로 둔다.
                if(Id==11034 && gesture==Gesture.Blade && Impacts?.Adventurer==true)
                    progress*=.56f+.44f*Pow(progress,4);
                if (gesture == Gesture.Pulse)
                {
                    if (!TraceCurrent(true)) elapsed += Time.deltaTime;
                }
                else if((Impacts?.Adventurer==true || Impacts?.Clockwork==true) && !InfiniteStrike && gesture==Gesture.Shot)
                {
                    float release = Impacts.Clockwork ? 24f / 39f : AdventurerMotion.BowRelease / AdventurerMotion.BowHit;
                    elapsed = progress < release ? Launch * progress / release :
                        Lerp(Launch, ContactAt-.0001f, InverseLerp(release,1,progress));
                }
                else if((Impacts?.Adventurer==true || Impacts?.Clockwork==true) && !InfiniteStrike &&
                        (gesture==Gesture.Blade || gesture==Gesture.Cast && AttackCast))
                    elapsed=ContactAt*Min(.99f,progress);
                else if(Impacts != null && Impacts.Greatsword && !InfiniteStrike &&
                        (gesture==Gesture.Shot || gesture==Gesture.Cast && GreatswordCast))
                {
                    // 검기가 떠날 때와 실제로 닿을 때를 나눈다. 비행 시간은 대상과의 거리에 따라 달라진다.
                    var flight = Impacts.Greatsword.Projectile;
                    float release = gesture==Gesture.Shot ? Launch : ContactAt*.56f;
                    elapsed = progress<1 || !flight ? release*progress :
                        Lerp(release,ContactAt-.0001f,flight.FlightProgress);
                }
                else if(exchangeShot)
                {
                    // 교체하는 동안에는 아이콘만 들어 올린다. 발사와 착탄은 활 동작에 맞춘다.
                    float release=SpellbladeActor.Release/SpellbladeActor.RangedImpact;
                    float lift=Launch*.16f;
                    if(progress<.53f)elapsed=lift*Clamp01(progress/.175f);
                    else if(progress<release)elapsed=Lerp(lift,Launch,InverseLerp(.53f,release,progress));
                    else elapsed=Lerp(Launch,ContactAt-.0001f,InverseLerp(release,1,progress));
                }
                else if((spellbladeSwing || Impacts != null && Impacts.Greatsword) && gesture==Gesture.Blade && !InfiniteStrike)
                    elapsed=ContactAt*Min(.99f,progress);
                else
                {
                    var lead=Min(.18f,elapsed/ContactAt+Time.deltaTime*2f);
                    elapsed=ContactAt*Lerp(lead,.99f,progress);
                }
            }
            else if (!TraceCurrent(gesture == Gesture.Pulse)) elapsed+=Time.unscaledDeltaTime;
            if(accepted && elapsed>=ContactAt)Land();
            if(gesture==Gesture.None){
                if(!hover){Clear();return;}
                float focus=reduced?0:Ease(elapsed/.135f);
                if(lift!=focus){
                    lift=focus;
                    PoseIcon(0,Vector2.up*(3f*lift),1+.05f*lift);
                }
                return;
            }
            PlayDue(elapsed);
            RevealLevels();
            if(ContinueChain())return;
            // if(!swinging && elapsed>=duration && chain.Count==0){
            // 남은 전류가 벽에 닿을 때까지 마지막 장비의 연출을 유지한다.
            if(!swinging && !Draining && elapsed>=duration && chain.Count==0){
                RevealTail();
                if(draining){routed=draining=false;route.Clear();}
                var next=hover;
                bool stay=next && next==source && bound && !reduced;
                Clear();
                if(next && next.isActiveAndEnabled){
                    Inspect(next);
                    if(stay){elapsed=.14f;PoseIcon(0,3f*Vector2.up,1.05f);lift=1;}
                }
                return;
            }
            if(!reduced){
                if(InfiniteStrike)
                {
                    float h=elapsed-ContactAt;
                    if(ChargedSnap)
                        PoseIcon(0,Vector2.zero,1+.017f*Ease(elapsed/.407f)*(1-Ease((h+.041f)/.069f))+.02f*Beat(h,.014f,.051f,.174f));
                    else
                        Animate(h<-.113f?.137f*Ease((elapsed-.025f)/.365f):h<0?Lerp(.137f,.226f,1+h/.113f):.226f+h);
                    infinity.DrawStrike(elapsed,h,ChargedSnap);
                }
                else Animate(elapsed);
            }
            SetVerticesDirty();
        }

        void PoseIcon(float angle,Vector2 offset,float scale)
        {
            bool drink=gesture==Gesture.Drink;
            var icon=drink?remnant.rectTransform:source.icon.rectTransform;
            // 회전한 그림의 네 모서리까지 수납칸 안에서 보정
            var r=rectTransform.rect;
            float a=(entry.tilt+angle)*Deg2Rad;
            var span=artSize*Abs(Cos(a))+new Vector2(artSize.y,artSize.x)*Abs(Sin(a));
            if(span.x>0 && span.y>0){
                scale=Min(scale,Min(r.width/span.x,r.height/span.y));
                var half=span*(scale*.5f);
                offset.x=Clamp(offset.x,r.xMin+half.x-center.x,r.xMax-half.x-center.x);
                offset.y=Clamp(offset.y,r.yMin+half.y-center.y,r.yMax-half.y-center.y);
            }
            icon.anchoredPosition=(drink?center:rest)+offset;
            icon.localRotation=Quaternion.Euler(0,0,entry.tilt+angle);
            icon.localScale=Vector3.one*scale;
        }

        // 가방 회전과 아이콘 종횡비를 적용한 손잡이 기준점
        void FitSwing()
        {
            var style=entry.appearance;
            bool custom=style!=null && style.grip!=style.edge;
            var handle=custom?style.grip:new Vector2(0,.34f);
            var point=custom?style.edge:new Vector2(0,-.45f);
            localGrip=Vector2.Scale(artSize,handle);
            localEdge=Vector2.Scale(artSize,point);
            grip=Rotate(localGrip,entry.tilt);
            edge=Rotate(localEdge-localGrip,entry.tilt);
            var bounds=rectTransform.rect;
            float hand=Vector2.Dot(bounds.center-center,Vector2.Perpendicular(edge))>=0?1:-1;
            windup=LimitSwing(bounds,-hand*21,.94f);
            strike=LimitSwing(bounds,hand*29,1.095f);
        }

        float LimitSwing(Rect bounds,float degrees,float scale)
        {
            float margin=.074f*pitch;
            for(int i=0;i<12;i++){
                var p=center+grip+Rotate(edge,degrees)*scale;
                if(p.x>=bounds.xMin+margin && p.x<=bounds.xMax-margin &&
                   p.y>=bounds.yMin+margin && p.y<=bounds.yMax-margin)break;
                degrees*=.82f;
            }
            return degrees;
        }

        // 접촉음과 동작 정점을 같은 초 단위로 조정
        void Animate(float t)
        {
            float focus=lift*(1-Ease(t/.09f));
            if(hover==source && source)focus+=Ease((t-duration+.15f)/.15f);
            float turn=0,scale=1+.05f*focus;
            Vector2 offset=Vector2.up*3f*focus;
            switch(gesture){
                case Gesture.Shot:
                    float pull=Beat(t,Launch,Launch,.048f);
                    float snap=Beat(t,Launch+.043f,.043f,.135f);
                    float recover=Beat(t,Launch+.177f,.101f,.14f);
                    offset+=pitch*shotAxis*(bow?-.15f*pull+.102f*snap-.029f*recover:.033f*pull-.152f*snap+.032f*recover);
                    scale+=bow?.081f*pull-.022f*snap:.041f*pull+.043f*snap;
                    break;
                case Gesture.Spin:
                    turn=-720*(1-Pow(1-Step(.016f,.55f,t),2));
                    scale+=.16f*Beat(t,.19f,.19f,.34f);
                    break;
                case Gesture.Pulse:
                    scale+=.18f*Beat(t,.16f,.14f,.23f);
                    break;
                case Gesture.Blade:
                    if(Id==Gauntlet.Id)
                    {
                        float draw=Beat(t,.137f,.137f,.077f);
                        float punch=Beat(t,.226f,.1f,.154f);
                        float recoil=Beat(t,.348f,.123f,.202f);
                        var motion=new Vector2(-5*draw+7*punch-2*recoil,-12*draw+16*punch-4*recoil);
                        offset+=Rotate(motion*(pitch/98f),entry.tilt);
                        scale+=-.083f*draw+.118f*punch-.047f*recoil;
                        turn+=9*draw-9*punch+4*recoil;
                    }
                    else Swing(t,ref turn,ref scale,ref offset);
                    break;
                case Gesture.Guard:
                    float brace=Beat(t,.085f,.085f,.042f);
                    float stop=Beat(t,.144f,.046f,.109f);
                    float rebound=Beat(t,.274f,.104f,.252f);
                    turn=-4*brace+3*stop-1.4f*rebound;
                    offset+=pitch*new Vector2(.07f*(brace-stop),.055f*brace-.044f*stop+.04f*rebound);
                    scale+=.14f*brace-.06f*stop+.14f*rebound;
                    break;
                case Gesture.Cast:
                    float gather=Beat(t,.14f,.14f,.071f);
                    float cast=Beat(t,.243f,.084f,.338f);
                    scale+=.22f*cast-.12f*gather;
                    turn=11*gather-12*cast;
                    offset.y+=pitch*(.14f*cast-.048f*gather);
                    break;
                case Gesture.Drink:
                    float fade=Ease((t-.286f)/.265f);
                    offset+=pitch*new Vector2(-.095f*Beat(t,.26f,.2f,.23f),.37f*Ease(t/.27f)+.24f*fade);
                    turn=9*Beat(t,.075f,.075f,.09f)-59*Ease((t-.072f)/.238f);
                    scale+=.09f*Beat(t,.185f,.15f,.195f)-.55f*fade;
                    remnant.color=new Color(1,1,1,1-fade);
                    break;
                case Gesture.Denied:
                    offset.x=Sin(19*t/duration)*5*(1-t/duration);
                    break;
            }
            if(accepted)MoveSignature(t,ref turn,ref offset,ref scale);
            PoseIcon(turn,offset,scale);
        }

        static Vector2 Rotate(Vector2 v,float degrees)
        {
            float a=degrees*Deg2Rad;
            return new Vector2(v.x*Cos(a)-v.y*Sin(a),v.x*Sin(a)+v.y*Cos(a));
        }
    }
}
