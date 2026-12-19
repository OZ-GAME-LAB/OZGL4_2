using System;
using System.Collections.Generic;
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
        public ItemShapeGlyph footprint;
        public Sprite bookmark;
        public Button previous,next;
        public TMP_Text counter,empty;
        readonly List<ItemAppearance> results = new();
        int page, selected;
        int PageSize=>icons.Length;
        public int Total=>results.Count;
        internal bool ViewerButton(Button button)=>inspection && (button==inspection.reset || button==inspection.spin);
        public int Page=>page;
        public int CurrentId => selected < Total ? results[selected].item.Data.id : 0;
        void Awake()
        {
            if(previous)previous.onClick.AddListener(()=>Flip(-1));
            if(next)next.onClick.AddListener(()=>Flip(1));
        }
        public void Display(string variant,int tier=0,string query="",int focus=0)
        {
            string filter = query.Trim();
            int category = variant switch { "weapon" => 0, "guard" => 1, "gem" => 2, "use" => 3, _ => -1 };
            results.Clear();
            selected = 0;
            foreach (var art in library.entries)
            {
                var d = art.item.Data;
                if (category >= 0 && category != (d.category is ItemCategory.Support or ItemCategory.Event ? 2 : (int)d.category)) continue;
                if (tier != 0 && tier != (d.category == ItemCategory.Consumable ? 4 : InventoryDesk.ShowTier(d)?(int)d.tier+1:0)) continue;
                if (d.displayName.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0) continue;
                if (d.id == focus) selected = results.Count;
                results.Add(art);
            }
            panel.Find("control_tier_0").texts[0].text = Total == 0 ? "조건 초기화" :
                tier switch { 0 => "전체 티어", 4 => "소모품", _ => tier + "티어" };
            page = selected / PageSize;
            Render();
        }
        void Flip(int dir)
        {
            int p=page+dir;
            if(p<0 || p*PageSize>=Total)return;
            page=p;
            selected=p*PageSize;
            Render();
        }
        public bool Choose(string command)
        {
            if(!command.StartsWith("item:") || !int.TryParse(command.Substring(5),out int i))return false;
            if(i>=0 && i<PageSize && page*PageSize+i<Total){
                selected=page*PageSize+i;
                Render();
            }
            return true;
        }
        static string Tier(ItemRecord d)=>d.category==ItemCategory.Consumable?"소모품":((int)d.tier+1)+"티어";
        static string Category(ItemRecord d)=>d.category switch {
            ItemCategory.Weapon=>"무기",ItemCategory.Armor=>"방어",ItemCategory.Gem=>"보석",ItemCategory.Support=>"보조",ItemCategory.Event=>"이벤트",_=>"소모품"
        };
        void Render()
        {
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
                previous.gameObject.SetActive(Total>PageSize);
                next.gameObject.SetActive(Total>PageSize);
                counter.gameObject.SetActive(Total>PageSize);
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
                w.texts[1].color=!InventoryDesk.ShowTier(data)?new Color32(212,190,153,255):
                    (int)data.tier switch {1=>new Color32(169,210,234,255),2=>new Color32(253,196,111,255),_=>new Color32(227,209,181,255)};
                icons[slot].rectTransform.localScale=Vector3.one*art.catalogScale;
                w.graphic.enabled=false;
                marks[slot].gameObject.SetActive(chosen);
                icons[slot].sprite=art.sprite;
                w.texts[0].text=data.displayName;
                w.texts[1].text=data.category==ItemCategory.Consumable?"1회용":InventoryDesk.ShowTier(data)?Tier(data):Category(data);
            }
            ShowDetails();
        }

        void ShowDetails()
        {
            var stats=panel.Find("panel_j-stats_0");
            var detail=panel.Find("panel_vellum_1");
            detail.anchor.gameObject.SetActive(true);
            stats.anchor.gameObject.SetActive(Total>0);
            var entry=Total>0?results[selected]:null;
            bool visible=inspection && inspection.Present(entry);
            portrait.gameObject.SetActive(!visible && entry!=null);
            if(entry==null){
                detail.texts[0].text="";
                detail.texts[1].text="";
                detail.texts[2].text="";
                return;
            }
            var d=entry.item.Data;
            portrait.sprite=entry.sprite;
            detail.texts[0].text=InventoryDesk.Type(d)+(d.category==ItemCategory.Consumable?"　·　1회용":"");
            detail.texts[1].text=d.displayName;
            portrait.rectTransform.localScale=Vector3.one*Mathf.Min(1,entry.catalogScale*1.15f);
            int count=0;
            foreach(var cell in BagInventory.ShapeCells(d,Vector2Int.zero))count++;
            stats.texts[1].text=count+"칸";
            if(footprint)footprint.Display(d,stats.texts[1]);
            stats.texts[3].text=d.Effect is EffectKey.BladeWheel or EffectKey.PulseCore?"장비별":!ItemLinks.CanUse(d)?"패시브":d.manaCost==0?"없음":d.manaCost.ToString();
            stats.texts[4].text="효과";
            stats.texts[5].text=d.effectKey switch {
                "AdjacentAttackBonus" or "ColumnAttackBonus"=>"공격력 +"+d.value,
                "Mana"=>"마나 +"+d.value,
                "Heal"=>"체력 +"+d.value,
                "Block" or "RowBlockBonus"=>"방어도 +"+d.value,
                "Burn" or "Weaken" or "Boost"=>d.duration+"턴 지속",
                "PhysicalDamage" or "Pierce" or "ArcaneDamage" or "SiegeHammer" or "WindBow" or "SteelCrossbow" or "Flail" or "Censer"=>"피해 "+d.value,
                "Ember" or "MassWeaken" or "SealBuff"=>d.duration+"턴 지속",
                "RemedyPouch"=>"최대 4병","PulseCore" or "BladeWheel"=>"턴당 1회",
                "Gate"=>"거리별 변환","GamblerDie"=>"첫 타 +2","EchoPearl"=>"최대 3겹","TwinRuby"=>"직격 +3",
                "StraightPipe" or "ElbowPipe" or "ForkPipe"=>"연결","Crescent"=>"방어 5 / 10","Feather"=>"첫 방어 +4",
                "Moonwell"=>"마나 +1","ArenaToken"=>"무기 교체","SealedPact"=>"보석 획득",_=>"–"
            };
            detail.texts[2].text=!string.IsNullOrWhiteSpace(d.description)?d.description:d.effectKey switch {
                "AdjacentAttackBonus"=>$"상하좌우로 맞닿은 무기의 공격력이 {d.value} 증가합니다.",
                "ColumnAttackBonus"=>$"같은 열에 있는 무기의 공격력이 {d.value} 증가합니다.",
                "RowBlockBonus"=>$"같은 줄에 있는 방패의 방어도가 {d.value} 증가합니다.",
                "Mana"=>$"마나를 {d.value} 회복합니다.",
                "Heal"=>$"체력을 {d.value} 회복합니다.",
                "Block"=>$"이번 턴에 방어도를 {d.value} 얻습니다.",
                "Burn"=>$"{d.duration}턴 동안 매 턴 적에게 화상 피해를 {d.value} 줍니다.",
                "Weaken"=>$"{d.duration}턴 동안 적의 공격력이 {d.value} 감소합니다.",
                "Boost"=>$"{d.duration}턴 동안 무기 공격력이 {d.value} 증가합니다.",
                "PhysicalDamage"=>$"적에게 물리 피해를 {d.value} 줍니다.",
                "Pierce"=>$"적의 방어도를 무시하고 피해를 {d.value} 줍니다.",
                _=>InventoryDesk.Describe(d,d.value)
            };
        }
    }
}
