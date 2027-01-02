using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GameLab.UI
{
    // Item catalogue. Trading and upgrading have their own views and selections.
    public sealed class ItemBrowser : MonoBehaviour
    {
        public UiPanel panel;
        public InventoryLibrary library;
        public Image[] icons,marks;
        public Image portrait;
        public CodexInspection inspection;
        public CodexUnlocks unlocks;
        public GameObject searchFrame, tierFrame;
        internal Image SelectedIcon=>icons[selected%PageSize];
        public ItemShapeGlyph footprint;
        ItemShapeGlyph reach;
        public Sprite bookmark;
        public Button previous,next;
        public TMP_Text counter,empty;
        readonly List<ItemAppearance> results = new();
        int page, selected;
        int PageSize=>icons.Length;
        public int Total=>results.Count;
        internal ItemAppearance CardAt(int slot)
        {
            int index = page * PageSize + slot;
            return index >= 0 && index < Total ? results[index] : null;
        }
        internal int UnlockCount { get; private set; }
        internal bool HasPages => Total > PageSize;
        internal bool ViewerButton(Button button)=>inspection && (button==inspection.reset || button==inspection.spin);
        public int Page=>page;
        internal bool OnlyCurrentItem => UnlockCount == 1;
        internal int UnlockId => OZGL4.Growth.ItemProgress.PurchaseId(CurrentId);
        public int CurrentId => selected < Total ? results[selected].item.Data.id : 0;
        [Serializable]
        public struct Section
        {
            public string mode;
            public ButtonFinish tab;
            public TMP_Text title;
        }
        public Section[] sections=Array.Empty<Section>();
        public TMP_Text tally;
        string section;
        int activeTier;
        int tierMask;

        void Awake()
        {
            void BindPage(Button button, int step)
            {
                if(!button)return;
                ButtonFinish.OutlineChoice(button,button.GetComponentInChildren<TMP_Text>(true));
                button.onClick.AddListener(()=>Flip(step));
            }
            BindPage(previous,-1);
            BindPage(next,1);
            // 추가 분류는 책을 닫거나 경로를 변경하지 않고 선택
            foreach(var tab in sections)
            {
                if(tab.mode is not ("support" or "event"))continue;
                var mode=tab.mode;
                tab.tab.GetComponent<Button>().onClick.AddListener(()=>Display(mode,0,panel.search.text));
            }
        }

        // 잠긴 아이템 필터를 쓸 수 있는 도감은 같은 검색 행을 사용한다.
        internal void LayoutSearch(bool withFilter)
        {
            var field=panel.Find("control_item-search_0");
            var rank=panel.Find("control_tier_0");
            float width=withFilter?316:457, height=withFilter?43:55;
            UiWidget.Place(field.anchor,new Rect(withFilter?269:256.5f,324.5f-height/2,width,height));
            UiWidget.Place(rank.anchor,new Rect(withFilter?599:711,324.5f-height/2,withFilter?151:206,height));
            field.graphic.enabled=!withFilter;
            rank.graphic.enabled=!withFilter;
            searchFrame.SetActive(withFilter);
            tierFrame.SetActive(withFilter);
            UiWidget.Place(field.texts[0].rectTransform,new Rect(15,0,width-30,height));
            UiWidget.Place(rank.texts[0].rectTransform,new Rect(withFilter?4:16,0,withFilter?111:161,height));
            rank.texts[0].alignment=withFilter?TextAlignmentOptions.Midline:TextAlignmentOptions.MidlineLeft;
            field.texts[0].fontSize=rank.texts[0].fontSize=withFilter?20:22;
            if(tally)UiWidget.Place(tally.rectTransform,new Rect(withFilter?599:711,303,withFilter?151:206,43));
        }

        // 티어별 고유 이름과 해금에 쓰는 계열 이름을 모두 찾을 수 있게 한다.
        string FamilyName(ItemRecord weapon)
        {
            foreach(var entry in library.entries)
                if(entry.item.Data.id==weapon.FamilyId)return entry.item.Data.displayName;
            return ItemText.Category(weapon);
        }

        internal void Refilter()=>Display(section,activeTier,panel.search.text,CurrentId);
        internal void Search(string query)=>Display(section,activeTier,query,CurrentId);

        internal void CycleTier()
        {
            int tier=0;
            if(Total==0)panel.search.SetTextWithoutNotify("");
            else
            {
                for(int level=activeTier+1;level<=3;level++)
                    if((tierMask & (1<<level))!=0){tier=level;break;}
            }
            Display(section,tier,panel.search.text,CurrentId);
        }

        public void Display(string variant,int tier=0,string query="",int focus=0)
        {
            string filter=query.Trim();
            ItemCategory? category=variant switch
            {
                "weapon"=>ItemCategory.Weapon,
                "guard"=>ItemCategory.Armor,
                "gem"=>ItemCategory.Gem,
                "use"=>ItemCategory.Consumable,
                "support"=>ItemCategory.Support,
                "event"=>ItemCategory.Event,
                _=>null
            };
            section=category.HasValue?variant:"";
            activeTier=category is ItemCategory.Consumable or ItemCategory.Event ? 0 : tier;
            var matches=new List<ItemAppearance>();
            tierMask=0;
            foreach(var art in library.entries)
            {
                var d=art.item.Data;
                if(d.HasWeaponTiers && !d.IsTierWeapon && WeaponTiers.First(d.weaponType)==1)continue;
                if(category.HasValue && category.Value!=d.category)continue;
                if(unlocks && unlocks.LockedOnly && !unlocks.IsLocked(d.id))continue;
                if(d.displayName.IndexOf(filter,StringComparison.OrdinalIgnoreCase)<0 &&
                    (!d.IsTierWeapon || FamilyName(d).IndexOf(filter,StringComparison.OrdinalIgnoreCase)<0))continue;
                int rank=ItemText.ShowTier(d)?(int)d.tier+1:0;
                if(rank!=0)tierMask|=1<<rank;
                if(activeTier!=0 && rank!=activeTier)continue;
                matches.Add(art);
            }
            Arrange(matches,focus);
            foreach(var tab in sections)
            {
                bool current=tab.mode==section;
                tab.tab.tabSelected=current;
                tab.tab.Refresh();
                tab.title.color=current?new Color32(255,216,143,255):new Color32(239,222,197,255);
            }
            var selector=panel.Find("control_tier_0");
            bool canFilter=tierMask!=0 || Total==0 || activeTier>0;
            selector.anchor.gameObject.SetActive(canFilter);
            selector.texts[0].text=Total==0?"조건 초기화":activeTier==0?"전체 티어":activeTier+"티어";
            if(tally)
            {
                tally.gameObject.SetActive(!canFilter);
                tally.text=$"총 {Total}종";
            }
            page=selected/PageSize;
            Render();
        }
        // 티어 무기는 계열로 묶고 같은 순서로 보여 준다. 기본 장비 검색은 계열 이름으로도 가능하다.
        void Arrange(List<ItemAppearance> matches,int focus)
        {
            const int columns=3;
            results.Clear();
            selected=0;
            var groups=matches.GroupBy(a=>(IsTierWeapon:a.item.Data.HasWeaponTiers || a.item.Data.IsTierWeapon,a.item.Data.FamilyId))
                .OrderBy(g=>g.Key.IsTierWeapon ? WeaponTiers.First(g.First().item.Data.weaponType)
                    : 4+(int)g.First().item.Data.category)
                .ThenBy(g=>g.Key.IsTierWeapon ? g.Key.FamilyId : 0)
                .ToList();
            UnlockCount=matches.Count;
            while(groups.Count>0){
                // 남은 칸에 통째로 들어가는 첫 묶음을 놓는다. 없으면 다음 줄까지 이어서 채운다.
                int space=columns-results.Count%columns;
                int index=groups.FindIndex(g=>g.Count()<=space);
                if(index<0)index=0;
                var group=groups[index];
                groups.RemoveAt(index);
                foreach(var entry in group.OrderBy(a=>a.item.Data.WeaponTier)){
                    var item=entry.item.Data;
                    if(item.id==focus || (focus>0 && item.IsTierWeapon && item.FamilyId==focus)){
                        selected=results.Count;
                        focus=0;
                    }
                    results.Add(entry);
                }
            }
        }

        void Flip(int dir)
        {
            int p=page+dir;
            if(p<0 || p*PageSize>=Total)return;
            page=p;
            selected=p*PageSize;
            RenderSelection();
            var root=GetComponentInParent<UiRoot>();
            if(root)root.PlayContact(root.Sounds?.pageTurn,.95f,.055f);
        }
        public bool Choose(string command)
        {
            if(!command.StartsWith("item:") || !int.TryParse(command.Substring(5),out int i))return false;
            if(i>=0 && i<PageSize && page*PageSize+i<Total){
                selected=page*PageSize+i;
                RenderSelection();
            }
            return true;
        }
        void RenderSelection()
        {
            // 연출이 끝나기 전에 선택을 바꿔도 해금한 항목은 잠금 목록에서 뺀다.
            if(unlocks && unlocks.LockedOnly && unlocks.Revealing)Refilter();
            else Render();
        }
        internal void RefreshPage()=>Render();
        void Render()
        {
            if(unlocks)unlocks.reveal.Stop();
            if(bookmark){
                var close=panel.Find("control_j-btn_5");
                close.control.normal=Color.white;
                close.control.Refresh();
                close.graphic.sprite=bookmark;
                close.graphic.type=Image.Type.Simple;
                close.graphic.preserveAspect=true;
                UiWidget.Place(close.graphic.rectTransform,new Rect(-18f,-13.2f,98.004f,147f));
                close.texts[0].gameObject.SetActive(false);
            }
            if(previous){
                counter.transform.parent.SetAsLastSibling();
                ButtonFinish.SetAvailable(previous, page>0);
                ButtonFinish.SetAvailable(next, (page+1)*PageSize<Total);
                counter.text=Total==0?"":$"{page+1}  /  {(Total+PageSize-1)/PageSize}";
                empty.gameObject.SetActive(Total==0);
                previous.gameObject.SetActive(HasPages);
                next.gameObject.SetActive(HasPages);
                counter.gameObject.SetActive(HasPages);
            }
            for(int slot=0;slot<PageSize;slot++){
                int i=page*PageSize+slot;
                var w=panel.Find("control_j-card_"+slot);
                w.anchor.gameObject.SetActive(i<Total);
                if(i>=Total)continue;
                var art=results[i];
                var data=art.item.Data;
                bool chosen=selected==i;
                w.control.command="item:"+slot;
                w.control.selected=chosen;
                w.control.button.interactable=true;
                w.control.Refresh();
                if(w.anchor.TryGetComponent<ItemHighlight>(out var highlighter))highlighter.Select(chosen);
                w.texts[0].alignment=TextAlignmentOptions.Midline;
                w.texts[0].color=chosen?new Color32(255,222,155,255):new Color32(247,236,216,255);
                w.texts[1].color=!ItemText.ShowTier(data)?new Color32(212,190,153,255):
                    (int)data.tier switch {1=>new Color32(169,210,234,255),2=>new Color32(253,196,111,255),_=>new Color32(227,209,181,255)};
                float ratio=art.sprite.rect.height/art.sprite.rect.width;
                float scale=ratio>1.35f?.9f:ratio>1.05f?.94f:.97f;
                if(art.catalogScale>1.04f)scale=.9f;
                icons[slot].rectTransform.localScale=Vector3.one*(art.catalogScale*scale);
                if(unlocks)unlocks.Card(slot,data.id);
                w.graphic.enabled=false;
                marks[slot].gameObject.SetActive(chosen);
                icons[slot].sprite=art.sprite;
                w.texts[0].text=data.displayName;
                w.texts[1].text=data.HasWeaponTiers && !data.IsTierWeapon?"기본형":
                    data.category==ItemCategory.Consumable?"1회용":ItemText.ShowTier(data)?ItemText.Tier(data):ItemText.Category(data);
            }
            ShowDetails();
            if(unlocks)unlocks.Render();
        }

        void ShowDetails()
        {
            var stats=panel.Find("panel_j-stats_0");
            var detail=panel.Find("panel_vellum_1");
            detail.anchor.gameObject.SetActive(Total>0);
            stats.anchor.gameObject.SetActive(Total>0);
            var entry=Total>0?results[selected]:null;
            bool visible=inspection && inspection.Present(entry,unlocks && unlocks.IsLocked(CurrentId));
            portrait.gameObject.SetActive(!visible && entry!=null);
            if(entry==null){
                detail.texts[0].text="";
                detail.texts[1].text="";
                detail.texts[2].text="";
                return;
            }
            var d=entry.item.Data;
            portrait.sprite=entry.sprite;
            string type=d.IsTierWeapon ? $"{FamilyName(d)}   ·   {ItemText.Tier(d)}" : ItemText.Type(d);
            detail.texts[0].text=type+(d.HasWeaponTiers && !d.IsTierWeapon?"　·　기본형":
                d.category==ItemCategory.Consumable?"　·　1회용":"");
            detail.texts[1].text=d.displayName;
            portrait.rectTransform.localScale=Vector3.one*Mathf.Min(1,entry.catalogScale*1.15f);
            int count=0;
            foreach(var cell in BagInventory.ShapeCells(d,Vector2Int.zero))count++;
            stats.texts[1].text=count+"칸";
            if(footprint)footprint.Display(d,stats.texts[1]);
            stats.texts[3].text=d.id==11034?"1~3":d.Effect is EffectKey.BladeWheel or EffectKey.PulseCore?"장비별":!ItemLinks.CanUse(d)?"패시브":d.manaCost==0?"없음":d.manaCost.ToString();
            bool range=d.id is 13015 or 13016 or 13017 or 13019 or 13020 or 13021 or 13024;
            stats.texts[2].text=range?"효과 범위":"마나";
            if(range){
                if(!reach){
                    reach=new GameObject("Gem range",typeof(RectTransform),typeof(ItemShapeGlyph)).GetComponent<ItemShapeGlyph>();
                    reach.rectTransform.SetParent(stats.texts[3].transform,false);
                    reach.raycastTarget=false;
                }
                reach.enabled=true;
                reach.ShowRange(d,stats.texts[3]);
            }else if(reach && reach.enabled){
                reach.enabled=false;
                stats.texts[3].margin=Vector4.zero;
            }
            stats.texts[4].text="효과";
            stats.texts[5].text=d.effectKey switch {
                _ when ItemText.HasRoll(d.id)=>"피해 "+ItemText.DamageRange(d,0),
                _ when d.id==13015=>"마나 −1",_ when d.id is 13016 or 13021=>"그로기 +2",
                _ when d.id==13017=>"잔열 +1",_ when d.id==13019=>"여운 +1",_ when d.id==13020=>"피해 +4",
                _ when d.id==13024=>"피해 +3",_ when d.id==ItemLinks.PrismId=>"직각 굴절",
                "AdjacentAttackBonus" or "ColumnAttackBonus"=>"첫 직격 +"+d.value,
                "Mana"=>"마나 +"+d.value,
                "Heal"=>"체력 +"+d.value,
                "Block" or "RowBlockBonus"=>"보호막 +"+d.value,
                "Burn" or "Weaken" or "Boost"=>d.duration+"턴 지속",
                "PhysicalDamage" or "Pierce" or "ArcaneDamage" or "SiegeHammer" or "WindBow" or "SteelCrossbow" or "Flail" or "Censer"=>"피해 "+d.value,
                "Ember" or "MassWeaken" or "SealBuff"=>d.duration+"턴 지속",
                "RemedyPouch"=>$"최대 {d.value}병","PulseCore" or "BladeWheel"=>"턴당 1회",
                "WedgeAmber"=>"그로기 +"+d.value,"Gate"=>"거리별 변환","GamblerDie"=>"첫 타 +"+d.value,"EchoPearl"=>"최대 "+d.value+"겹","TwinRuby"=>"직격 +"+d.value,
                "StraightPipe" or "ElbowPipe" or "ForkPipe"=>"연결","Crescent"=>$"보호막 {d.value} / {d.value*2}","Feather"=>"첫 보호막 +"+d.value,
                "ChargePipe"=>"전류 +"+d.value,
                "ValvePipe"=>"방향 전환","CopyPipe"=>$"추가 발동 {d.value}%",
                "ResetPipe"=>"전류 → "+d.value,
                "CrossPipe"=>"교차 통과","ResonancePipe"=>$"보석당 +{d.value}",
                "OverheatPipe"=>"최대 +"+d.value,
                "None" when d.id==Gauntlet.FadedShard=>"알 수 없음",
                "Moonwell"=>"마나 +"+d.value,"ArenaToken"=>"무기 교체","SealedPact"=>"보석 획득",_=>"–"
            };
            detail.texts[2].text=BookRule(entry.item);
        }

        static string BookRule(ItemData definition)
        {
            var d=definition.Data;
            // 도감은 초기 장비 기준. 획득 전에도 필요한 조건은 별도 표기
            return d.id switch
            {
                11015=>"매 턴 첫 공격으로 그로기 2와 울림을 남깁니다.\n같은 턴에 다른 종류의 무기로 그 적의 그로기를\n쌓으면 2만큼 더 쌓입니다.",
                11016=>"직격할 때마다 홍옥과 녹옥이 발동합니다.\n가방에 빈칸이 있으면 적을 처치할 때 보석을 얻습니다.\n그로기 상태인 적은 처치하지 않아도 35% 확률로 얻습니다.",
                11017=>"직접 처치하면 기본 피해가 오릅니다. 전투당 최대 2회.\n2회에 철제 권갑, 6회에 기사의 맹세로 진화합니다.",
                15008=>$"작은 회복약을 최대 {d.value}병까지 담습니다.\n전투 중 주머니를 누르면 한 병을 마십니다.",
                15009=>$"서로 다른 직격 무기 2종 이상에 닿으면 매 턴 하나를 뽑습니다.\n뽑힌 무기의 첫 직격 피해가 {d.value} 증가합니다.\n같은 무기를 뽑은 주사위 수만큼 중첩됩니다.",
                _=>ItemText.Rule(new BagItem(0,definition,Vector2Int.zero))
            };
        }
    }
}
