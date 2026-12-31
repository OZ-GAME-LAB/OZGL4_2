using System;
using System.Collections.Generic;
using OZGL4.BattleCore;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace GameLab.UI
{
    // 인벤토리 표시와 별도로 전투 중인 가방에만 연결
    [Serializable]
    internal sealed class BattleBagStatus
    {
        public Shader shader;
        public RawImage markTemplate, echoBar, flight;
        public TMP_Text echoName, echoValue;

        enum Mark { None, Echo, Rage, Bottles, Spent, Lucky, Locked, Vine = 8, Root }
        readonly struct State
        {
            internal readonly Mark kind;
            internal readonly int value;
            internal State(Mark mark,int amount=0)
            {
                kind=mark;
                value=amount;
            }
        }

        // 한 번의 판정에서 여러 번 발동할 수 있어 각 타격 직후의 상태를 따로 보관
        sealed class Frame
        {
            internal readonly Dictionary<BagItem,State> items=new();
            internal readonly Dictionary<BagItem,int> lucky=new();
            internal int echo, fury;
            internal BagItem rootGear;

            internal void Read(BattlePack pack,Dictionary<int,EffectKey> effects)
            {
                items.Clear();
                lucky.Clear();
                rootGear=pack.RootGear;
                echo=pack.Echo;
                fury=pack.Fury;
                var inventory=pack.Inventory.Items;
                for(int i=0;i<inventory.Count;i++){
                    var item=inventory[i];
                    var record=item.Record;
                    if(!effects.TryGetValue(record.id,out var key))effects[record.id]=key=record.Effect;
                    if(key==EffectKey.GamblerDie && !pack.Spent(item) && pack.ChosenWeapon(item) is { } chosen)
                        lucky[chosen]=lucky.TryGetValue(chosen,out int n)?n+1:1;
                    if (pack.IsBound(item))
                    {
                        items[item] = new State(Mark.Vine, pack.BoundByTree(item) ? 1 : 0);
                        continue;
                    }
                    if(record.FamilyId==11007 && !pack.IsBerserker)items[item]=new State(Mark.Rage,pack.Rage(item));
                    else if(key==EffectKey.RemedyPouch)items[item]=new State(Mark.Bottles,item.Bottles);
                    else if(key==EffectKey.SealedPact)items[item]=new State(Mark.Locked);
                    else if(pack.TurnSpent(item,key) || (pack.UsedLink(record.id) && !pack.Charged(item)))
                        items[item]=new State(Mark.Spent);
                }
            }
        }

        static readonly int Params=Shader.PropertyToID("_Flight"),
            Shape=Shader.PropertyToID("_GateSpec"), Accent=Shader.PropertyToID("_PulseSpec");

        static readonly Color SpentTone = new(.54f,.53f,.53f,1);
        sealed class Stamp
        {
            readonly RawImage image;
            readonly Material ink;
            readonly TMP_Text label;
            BagItemView owner;
            BagItem source;
            Color original;
            Mark kind;
            int count,previous;
            float changed, opened = -1;

            internal Stamp(RawImage template,Material material)
            {
                ink=material;
                image=Object.Instantiate(template,template.transform.parent,false);
                image.material=ink;
                label=image.GetComponentInChildren<TMP_Text>(true);
            }

            internal void Hide()
            {
                if(owner && kind is Mark.Spent or Mark.Vine)owner.icon.color=original;
                if(image)image.gameObject.SetActive(false);
                kind=Mark.None;
                opened=-1;
                owner=null;
                source=null;
            }

            internal void Release()
            {
                Hide();
                if(image)Object.Destroy(image.gameObject);
                Object.Destroy(ink);
            }

            // ㄱ자와 T자도 실제로 차지한 칸의 오른쪽 모서리에 배치
            internal static Vector2 Corner(BagEntry item,Vector2 area,Vector2 step,bool top,float inset)
            {
                var point=area*.5f-Vector2.one*inset;
                if(!top)point.y=-point.y;
                if(item.cells==null)return point;
                int row=top?int.MaxValue:int.MinValue,right=-1;
                foreach(var pos in item.cells){
                    if(top?pos.y<row:pos.y>row){row=pos.y;right=pos.x;}
                    else if(pos.y==row)right=Mathf.Max(right,pos.x);
                }
                if(right>=0){
                    point.x-=step.x*(item.size.x-right-1);
                    point.y+=step.y*(top?-row:item.size.y-row-1);
                }
                return point;
            }

            internal bool Opening(BagItemView view, bool reduced)
            {
                if (kind != Mark.Vine || reduced || view != owner || view.entry.source != source)
                    return false;
                if (opened < 0) opened = Time.unscaledTime;
                float progress = (Time.unscaledTime - opened) / .51f;
                if (progress >= 1) return false;
                view.icon.color = original;
                ink.SetVector(Params, new Vector4((int)Mark.Vine, progress, .44f * (1 - progress), 0));
                return true;
            }

            internal void Draw(BagItemView view,State state,bool upper,bool reduced)
            {
                opened=-1;
                bool fresh=owner!=view || source!=view.entry.source || kind!=state.kind;
                if(fresh){
                    Hide();
                    owner=view;
                    source=view.entry.source;
                    kind=state.kind;
                    original=view.icon.color;
                    image.transform.SetParent(view.transform,false);
                    image.gameObject.SetActive(true);
                }
                bool update=fresh || count!=state.value;
                if(update){
                    previous=fresh?state.value:count;
                    count=state.value;
                    changed=Time.unscaledTime;
                }
                float age=reduced?2:Time.unscaledTime-changed;
                if(kind==Mark.Spent)
                    view.icon.color=Color.Lerp(original,SpentTone,Mathf.SmoothStep(0,1,age/.21f));
                var area=((RectTransform)view.transform).rect.size;
                if (kind == Mark.Vine)
                {
                    // Only cover occupied squares. A concave item may have another item in its notch.
                    bool solid = view.entry.cells == null ||
                        view.entry.cells.Length == view.entry.size.x * view.entry.size.y;
                    float cell = Mathf.Min(view.owner.Pitch, Mathf.Min(area.x, area.y));
                    Vector2 size = solid ? area : Vector2.one * cell;
                    var wrap = image.rectTransform;
                    wrap.sizeDelta = size;
                    wrap.localScale = Vector3.one;
                    wrap.anchoredPosition = solid ? Vector2.zero :
                        Corner(view.entry, area, view.owner.CellStep, true, cell * .5f);
                    label.gameObject.SetActive(false);
                    view.icon.color = Color.Lerp(original, new Color(.58f,.66f,.56f,original.a),
                        Mathf.SmoothStep(0,1,age/.27f));
                    ink.SetVector(Params,new Vector4((int)kind,0,age,0));
                    // 보스의 가시덩굴은 그대로 두고 트랜트가 붙잡은 방어구 위에는 가는 가지 한 줄만 감는다.
                    ink.SetVector(Shape,new Vector4(size.x,size.y,count == 1 ? cell * .92f : cell,1 + count));
                    return;
                }
                bool words=kind==Mark.Rage && area.x>86;
                bool corner=kind is Mark.Spent or Mark.Locked or Mark.Lucky or Mark.Root;
                bool multiple=kind==Mark.Lucky && count>1;
                float width=kind==Mark.Rage?(words?81:52):kind==Mark.Bottles?74:multiple?34:21;
                float ratio=corner?Mathf.Clamp(view.owner.Pitch/49,.83f,1):Mathf.Min(1,(area.x-1)/width);
                var r=image.rectTransform;
                r.sizeDelta=new Vector2(width,21);
                r.localScale=Vector3.one*ratio;
                float inset=10.5f*ratio+1;
                r.anchoredPosition=corner?Corner(view.entry,area,view.owner.CellStep,upper,inset):new Vector2(0,inset-area.y*.5f);
                ink.SetVector(Params,new Vector4((int)kind,count,age,previous));
                ink.SetVector(Shape,new Vector4(width,21,reduced?0:Time.unscaledTime,1));
                ink.SetVector(Accent,new Vector4(0,0,words?1:0,0));
                if(multiple){
                    r.anchoredPosition-=Vector2.right*((width-21)*.5f*ratio);
                    if(update){
                        label.rectTransform.anchoredPosition=new Vector2(6,.35f);
                        label.fontSize=14;
                        label.SetText("{0}",count);
                    }
                }
                label.gameObject.SetActive(words || multiple);
            }
        }

        Stamp rootMark;
        readonly Dictionary<BagItemView,Stamp> slots=new();
        readonly Dictionary<int,EffectKey> effects=new();
        readonly Frame live=new();
        Frame current;
        BattlePack pack;
        BagGrid grid;
        UiRoot root;
        readonly Dictionary<BagItemView,Stamp> stars=new();
        readonly Dictionary<BagItemView,ManaCostBadge> prices=new();
        ManaCostBadge badgeTemplate;
        readonly Dictionary<BagItem,int> shortOfMana=new();
        Material unavailable;
        bool checkMana;

        // 비용 숫자를 꺼도 마나 부족은 구분한다. 턴 전환이나 연출 중에는 마지막으로 보인 마나를 따른다.
        internal void ManaChanged() => checkMana=true;

        internal void ReadMana(int slot)
        {
            if(!checkMana || pack==null)return;
            checkMana=false;
            shortOfMana.Clear();
            foreach(var item in pack.Inventory.Items){
                if(!ItemLinks.CanUse(item.Record) || pack.CoreOnly(item) || pack.IsBound(item))continue;
                // 룰렛과 코어의 최저 비용, 각성, 보석 할인까지 실제 사용 판정과 맞춘다.
                if(item.Record.category is ItemCategory.Consumable or ItemCategory.Gem)continue;
                var plan=pack.Preview(item,slot);
                if(plan.MissingMana>0)shortOfMana[item]=plan.cost;
            }
        }

        // 사용 완료와 같은 밝기를 쓰되 완료 표식은 붙이지 않는다. 마나가 부족한 장비의 원화와 점유 칸만 무채색으로 보인다.
        void Shade(BagItemView view,bool dim)
        {
            if(view.frame && view.frame.TryGetComponent<InventoryLining>(out var lining))
                lining.SetUnavailable(dim);
            if(dim){
                if(!unavailable){
                    unavailable=Ink();
                    unavailable.SetVector(Params,new Vector4(-1,SpentTone.r,SpentTone.g,SpentTone.b));
                }
                if(view.icon.material!=unavailable)view.icon.material=unavailable;
            }
            else if(unavailable && view.icon.material==unavailable)view.icon.material=view.entry?.effect;
        }

        void Price(BagItemView view,bool show,bool above,int required=-1)
        {
            if(!show && prices.Count==0)return;
            prices.TryGetValue(view,out var price);
            if(!show || (required<0 && view.entry.cost<0)){
                if(price && price.gameObject.activeSelf)price.gameObject.SetActive(false);
                return;
            }
            if(!price){
                if(!badgeTemplate)badgeTemplate=Resources.Load<ManaCostBadge>("GameLab/ManaCostBadge");
                price=prices[view]=Object.Instantiate(badgeTemplate,view.transform,false);
            }
            var area=((RectTransform)view.transform).rect.size;
            var at=Stamp.Corner(view.entry,area,view.owner.CellStep,above,3);
            // 분노나 사용 표시가 있는 무기에 주사위 효과도 붙으면 윗모서리는 별이 차지한다.
            if(above && current.items.ContainsKey(view.entry.source) && current.lucky.ContainsKey(view.entry.source))
                at.y-=21*Mathf.Clamp(view.owner.Pitch/49,.83f,1)+1;
            float scale=Mathf.Min(1,Mathf.Min(view.owner.Pitch-6,area.x-5)/42);
            if(view.entry.source?.Record.id==11034){
                // 두 눈을 가리지 않도록 비용을 두 주사위 사이의 가장자리에 붙인다.
                scale*=.79f;
                Vector2 half=((RectTransform)price.transform).sizeDelta*(.5f*scale);
                if(area.x>area.y)at.x=half.x;
                else at.y=above?half.y:-half.y;
            }
            int cost=view.entry.cost;
            if(view.entry.source is {} gear && !gear.Awakened && ItemLinks.Direct(gear))
                cost=pack.ManaCost(gear);
            price.Show(required>=0?required:cost,at,scale,above,required>=0);
        }
        Material echoInk,flightInk;
        BagItem traveller;
        int echo,previousEcho,travelCount;
        float echoAt,launchAt,duration;
        bool spending;
        bool Reduced=>root && root.reduceMotion;
        Material Ink()=>new(shader){hideFlags=HideFlags.DontSave};

        RawImage rageBar;
        Material rageInk;
        int shownFury, oldFury;
        internal int? DisplayedFury => rageBar ? shownFury : null;
        float rageAt;
        readonly HashSet<BagItemView> chainHints=new();

        // 전투용 분노 보석 세 칸을 모험가 이름과 같은 줄에 둔다.
        internal void BindFury(RectTransform anchor)
        {
            if (pack==null || !markTemplate || !anchor || rageBar) return;
            rageBar=Object.Instantiate(markTemplate,anchor,false);
            rageBar.name="끓는 피";
            rageBar.raycastTarget=false;
            rageBar.material=rageInk=Ink();
            var text=rageBar.GetComponentInChildren<TMP_Text>(true);
            if(text) text.gameObject.SetActive(false);
            UiWidget.Place(rageBar.rectTransform,new Rect(48,87,74,26));
            rageBar.rectTransform.localScale=Vector3.one;
            shownFury=oldFury=0;
            rageAt=-5;
            rageBar.gameObject.SetActive(true);
            UpdateFury(true);
        }

        internal void ShowFury(int value)
        {
            if (!rageBar || shownFury==value) return;
            oldFury=shownFury;
            shownFury=value;
            rageAt=Time.unscaledTime;
        }

        internal void UpdateFury(bool playerReady)
        {
            if (!rageBar) return;
            if (playerReady) ShowFury(current.fury);
            float now=Time.unscaledTime;
            rageInk.SetVector(Params,new Vector4((int)Mark.Rage,shownFury,Reduced?2:now-rageAt,oldFury));
            rageInk.SetVector(Shape,new Vector4(55,19,Reduced?0:now,1));
            rageInk.SetVector(Accent,Vector4.zero);
        }

        internal void PreviewChain(bool visible)
        {
            if (pack==null || !grid) return;
            if (!visible || !pack.ChainReady)
            {
                foreach (var v in chainHints)
                    if (v && v.Linked && !v.Hovering) v.Select(false);
                chainHints.Clear();
                return;
            }
            foreach (var view in grid.Items)
            {
                if (!view || !view.isActiveAndEnabled || view.Hovering || view.entry?.source==null) continue;
                var item=view.entry.source;
                if (pack.CanChain(item) && pack.CanPay(item))
                {
                    chainHints.Add(view);
                    if (!view.Linked) view.Select(true,true);
                }
                else if (chainHints.Remove(view) && view.Linked) view.Select(false);
            }
        }

        int rollHeard=-1;
        internal void Bind(BattlePack model,BagGrid view,UiRoot owner)
        {
            if(model==null || !view || !shader || !markTemplate || !flight || !echoBar)return;
            if(model!=pack)rollHeard=-1;
            pack=model;
            checkMana=true;
            grid=view;
            root=owner;
            echoBar.material=echoInk=Ink();
            flight.material=flightInk=Ink();
            live.Read(pack,effects);
            current=live;
            echoAt=launchAt=-5;
            echo=previousEcho=0;
        }

        internal BagItem[] Absorbed=>pack?.Absorbed;
        internal BagItem StrikeReward=>pack?.StrikeReward;

        internal void Capture(BagItem item,ref Action contact)
        {
            if(pack==null)return;
            var frame=new Frame();
            frame.Read(pack,effects);
            var fight=pack;
            contact+=()=>{
                if(pack!=fight)return;
                int gain=frame.echo-current.echo;
                current=frame;
                if(gain>0)Launch(item,gain,false,.32f);
            };
        }

        internal void Spend(BagItem item,int amount,float seconds)
        {
            if(pack!=null && amount>0)Launch(item,amount,true,seconds);
        }

        void Launch(BagItem item,int amount,bool spend,float seconds)
        {
            if(Reduced || item==null)return;
            flight.rectTransform.SetAsLastSibling();
            launchAt=Time.unscaledTime;
            traveller=item;
            spending=spend;
            duration=Mathf.Max(.12f,seconds);
            travelCount=amount;
        }

        internal BagItem PendingVine { get; set; }
        internal TreantCarry Carry { get; set; }

        internal void Tick(bool visible,bool casting,bool showingRelay)
        {
            if(pack==null || !grid)return;
            if(!casting || Reduced){
                live.Read(pack,effects);
                current=live;
            }
            float now=Time.unscaledTime;
            Header(visible,now);
            BagItemView origin=null, marked=null;
            var views=grid.Items;
            for(int i=0;i<views.Count;i++){
                var view=views[i];
                if(!view)continue;
                var item=view.entry?.source;
                slots.TryGetValue(view,out var stamp);
                stars.TryGetValue(view,out var star);
                bool ready=visible && view.isActiveAndEnabled && item!=null;
                int required=-1;
                bool dim=ready && !showingRelay && item!=PendingVine && shortOfMana.TryGetValue(item,out required) &&
                    (!current.items.TryGetValue(item,out var mark) || mark.kind is not (Mark.Spent or Mark.Vine or Mark.Locked));
                bool priced=ready && !showingRelay && (dim || root && root.ShowManaCosts);
                bool occupied=priced && (current.items.ContainsKey(item) || current.lucky.ContainsKey(item));
                Shade(view,dim);
                if(!ready){
                    Price(view,false,false);
                    stamp?.Hide();
                    star?.Hide();
                    continue;
                }
                int id=item.Record.id;
                if(id==11034 && !casting && pack.Wager.red>0 && rollHeard!=pack.WagerRoll){
                    rollHeard=pack.WagerRoll;
                    if(root)root.PlayAccent(WeaponAudio.Clip("Roll"),.339f);
                }
                if(id is 11018 or 11034 or 11030 or 11031 or 12010 or 13015 or 13016 or 13019 or 13020 or 13024)
                    view.Parts.Observe(view.entry,pack,casting,Reduced);
                if(id==11034 && (view.Parts.Rolling || rollHeard!=pack.WagerRoll))priced=false;
                Price(view,priced,occupied,dim?required:-1);
                if(!showingRelay && current.lucky.TryGetValue(item,out int count)){
                    if(star==null)stars.Add(view,star=new Stamp(markTemplate,Ink()));
                    star.Draw(view,new State(Mark.Lucky,count),current.items.ContainsKey(item),Reduced);
                }else star?.Hide();
                if (current.rootGear == item) marked = view;
                if(item==traveller)origin=view;
                if (stamp != null && (!current.items.TryGetValue(item, out var next) || next.kind != Mark.Vine)
                    && stamp.Opening(view, Reduced)) continue;
                if (item == PendingVine || !Reduced && Carry != null &&
                    current.items.TryGetValue(item, out var rootLock) && rootLock.kind == Mark.Vine &&
                    rootLock.value == 1 && Carry.Approaching(item))
                {
                    stamp?.Hide();
                    continue;
                }
                if(current.items.TryGetValue(item,out var state)){
                    if(stamp==null)slots.Add(view,stamp=new Stamp(markTemplate,Ink()));
                    stamp.Draw(view,state,false,Reduced);
                }else stamp?.Hide();
            }
            if (marked)
            {
                rootMark ??= new Stamp(markTemplate, Ink());
                rootMark.Draw(marked, new State(Mark.Root), true, Reduced);
            }
            else rootMark?.Hide();
            Travel(origin,now);
        }

        void Header(bool visible,float now)
        {
            if(echo!=current.echo && (Reduced || spending || now-launchAt>.216f)){
                previousEcho=echo;
                echo=current.echo;
                echoAt=now;
                echoValue.text="+"+3*(echo>0?echo:previousEcho);
            }
            float age=Reduced?2:now-echoAt;
            float alpha=echo>0?(previousEcho>0?1:Mathf.SmoothStep(0,1,age/.12f)):1-Mathf.SmoothStep(0,1,(age-.1f)/.19f);
            echoBar.gameObject.SetActive(visible && alpha>0);
            if(!visible || (alpha<=0 && traveller==null))return;
            var header=(RectTransform)grid.capacity.transform.parent;
            echoBar.rectTransform.anchoredPosition=new Vector2(-10,grid.capacity.rectTransform.anchoredPosition.y+header.rect.yMax);
            if(alpha<=0)return;
            echoInk.SetVector(Params,new Vector4((int)Mark.Echo,echo,age,previousEcho));
            echoInk.SetVector(Shape,new Vector4(134,23,Reduced?0:now,1));
            echoBar.color=new Color(1,1,1,alpha);
            echoName.alpha=echoValue.alpha=alpha;
        }

        void Travel(BagItemView view,float now)
        {
            if(!view || Reduced || now>=launchAt+duration){
                traveller=null;
                flight.gameObject.SetActive(false);
                return;
            }
            var t=(now-launchAt)/duration;
            flight.gameObject.SetActive(true);
            var r=flight.rectTransform;
            var parent=(RectTransform)r.parent;
            var target=(RectTransform)view.transform;
            Vector2 start=parent.InverseTransformPoint(target.TransformPoint(target.rect.center+Vector2.up*(target.rect.height*.22f)));
            Vector2 end=parent.InverseTransformPoint(echoBar.transform.position);
            r.localPosition=(start+end)*.5f;
            r.sizeDelta=new Vector2(Mathf.Abs(start.x-end.x)+115,Mathf.Abs(start.y-end.y)+115);
            Vector2 h=(start-end)*(spending?-.5f:.5f);
            flightInk.SetVector(Accent,new Vector4(h.x,h.y,-h.x,-h.y));
            flightInk.SetVector(Params,new Vector4(7,travelCount,t,spending?-1:1));
            flightInk.SetVector(Shape,new Vector4(r.sizeDelta.x,r.sizeDelta.y,0,1));
        }

        internal void Release()
        {
            if(pack==null)return;
            PreviewChain(false);
            chainHints.Clear();
            shortOfMana.Clear();
            if(grid)foreach(var view in grid.Items)if(view)Shade(view,false);
            if(unavailable)Object.Destroy(unavailable);
            unavailable=null;
            if (rageBar) Object.Destroy(rageBar.gameObject);
            if (rageInk) Object.Destroy(rageInk);
            rageBar=null;
            rageInk=null;
            pack=null;
            grid=null;
            root=null;
            traveller=null;
            rootMark?.Release();
            rootMark = null;
            live.rootGear = null;
            live.items.Clear();
            effects.Clear();
            live.lucky.Clear();
            current=null;
            foreach(var mark in slots.Values)mark.Release();
            slots.Clear();
            foreach(var star in stars.Values)star.Release();
            stars.Clear();
            foreach(var price in prices.Values)if(price)Object.Destroy(price.gameObject);
            prices.Clear();
            if(echoBar){echoBar.gameObject.SetActive(false);echoBar.material=null;}
            if(flight){flight.gameObject.SetActive(false);flight.material=null;}
            Object.Destroy(echoInk);
            Object.Destroy(flightInk);
        }
    }
}
