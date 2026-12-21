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
                if (tier != 0 && tier != (d.category == ItemCategory.Consumable ? 4 : ItemText.ShowTier(d)?(int)d.tier+1:0)) continue;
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
                w.texts[1].color=!ItemText.ShowTier(data)?new Color32(212,190,153,255):
                    (int)data.tier switch {1=>new Color32(169,210,234,255),2=>new Color32(253,196,111,255),_=>new Color32(227,209,181,255)};
                icons[slot].rectTransform.localScale=Vector3.one*art.catalogScale;
                w.graphic.enabled=false;
                marks[slot].gameObject.SetActive(chosen);
                icons[slot].sprite=art.sprite;
                w.texts[0].text=data.displayName;
                w.texts[1].text=data.category==ItemCategory.Consumable?"1회용":ItemText.ShowTier(data)?ItemText.Tier(data):ItemText.Category(data);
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
            detail.texts[0].text=ItemText.Type(d)+(d.category==ItemCategory.Consumable?"　·　1회용":"");
            detail.texts[1].text=d.displayName;
            portrait.rectTransform.localScale=Vector3.one*Mathf.Min(1,entry.catalogScale*1.15f);
            int count=0;
            foreach(var cell in BagInventory.ShapeCells(d,Vector2Int.zero))count++;
            stats.texts[1].text=count+"칸";
            if(footprint)footprint.Display(d,stats.texts[1]);
            stats.texts[3].text=d.Effect is EffectKey.BladeWheel or EffectKey.PulseCore?"장비별":!ItemLinks.CanUse(d)?"패시브":d.manaCost==0?"없음":d.manaCost.ToString();
            stats.texts[4].text="효과";
            stats.texts[5].text=d.effectKey switch {
                "AdjacentAttackBonus" or "ColumnAttackBonus"=>"첫 직격 +"+d.value,
                "Mana"=>"마나 +"+d.value,
                "Heal"=>"체력 +"+d.value,
                "Block" or "RowBlockBonus"=>"방어도 +"+d.value,
                "Burn" or "Weaken" or "Boost"=>d.duration+"턴 지속",
                "PhysicalDamage" or "Pierce" or "ArcaneDamage" or "SiegeHammer" or "WindBow" or "SteelCrossbow" or "Flail" or "Censer"=>"피해 "+d.value,
                "Ember" or "MassWeaken" or "SealBuff"=>d.duration+"턴 지속",
                "RemedyPouch"=>"최대 4병","PulseCore" or "BladeWheel"=>"턴당 1회",
                "WedgeAmber"=>"그로기 +2","Gate"=>"거리별 변환","GamblerDie"=>"첫 타 +2","EchoPearl"=>"최대 3겹","TwinRuby"=>"직격 +3",
                "StraightPipe" or "ElbowPipe" or "ForkPipe"=>"연결","Crescent"=>"방어 5 / 10","Feather"=>"첫 방어 +4",
                "Moonwell"=>"마나 +1","ArenaToken"=>"무기 교체","SealedPact"=>"보석 획득",_=>"–"
            };
            detail.texts[2].text=BookRule(d);
        }

        static string BookRule(ItemRecord d)
        {
            // 오른쪽 페이지 두 줄에 발동 조건과 결과를 분리
            if (d.Effect is EffectKey.AdjacentAttackBonus or EffectKey.ColumnAttackBonus or EffectKey.RowBlockBonus)
                return ItemText.GemRule(d.Effect,d.value);
            switch(d.id)
            {
                case 11007:return "체력을 잃을 때마다 분노가 1씩 쌓입니다.\n최대 3까지 모아 공격할 때 분노당 피해 +2.";
                case 13011:return $"인접한 두 무기를 번갈아 쓰면 두 번째 직격에\n피해를 {d.value} 더합니다. 턴마다 한 번 발동합니다.";
                case 11015:return "그로기 2를 쌓고 매 턴 첫 타에 울림을 남깁니다.\n그 턴에 다른 무기로 같은 적에게 그로기 +2.";
                case 11016:return "인접 보석으로 힘을 모으고 홍옥·녹옥은 직격마다 발동합니다.\n가방에 빈칸이 있으면 처치 시 반드시, 그로기 중엔 35% 확률로 보석을 캡니다.";
                case 11017:return "직접 처치 시 피해가 오릅니다. 전투당 최대 2회.\n2회에 철제 권갑, 6회에 기사의 맹세로 진화합니다.";
                case 13013:return "그로기 1~9인 적에게 인접 무기로 그로기를 쌓으면\n턴마다 한 번, 그로기가 2 더 오릅니다.";
                case 15008:return $"작은 회복약을 최대 {d.value}병까지 담습니다.\n전투 중 주머니를 누르면 한 병을 마십니다.";
                case 15009:return $"서로 다른 직격 무기 2종 이상에 닿으면 매 턴 하나를 뽑습니다.\n첫 직격 피해가 당첨된 주사위마다 {d.value} 증가합니다.";
                case 15010:return $"인접 무기 중 하나를 무작위로 사용합니다.\n두 번째 종류부터 무기 한 종류당 직격 피해 +{d.value}%";
            }
            if(!string.IsNullOrWhiteSpace(d.description))
            {
                // 두 문장으로 된 긴 설명은 문장 경계에서 줄바꿈
                int split=d.description.IndexOf(". ",StringComparison.Ordinal);
                if(split>0 && split==d.description.LastIndexOf(". ",StringComparison.Ordinal))
                    return d.description.Replace(". ",".\n");
                return d.description;
            }
            return d.effectKey switch {
                "Mana"=>$"마나를 {d.value} 회복합니다.",
                "Heal"=>$"체력을 {d.value} 회복합니다.",
                "Block"=>$"이번 턴에 방어도를 {d.value} 얻습니다.",
                "Burn"=>$"{d.duration}턴 동안 매 턴 적에게 화상 피해를 {d.value} 줍니다.",
                "Weaken"=>$"{d.duration}턴 동안 적의 공격력이 {d.value} 감소합니다.",
                "Boost"=>$"{d.duration}턴 동안 무기 공격력이 {d.value} 증가합니다.",
                "PhysicalDamage"=>$"적에게 물리 피해를 {d.value} 줍니다.",
                "Pierce"=>$"적의 방어도를 무시하고 피해를 {d.value} 줍니다.",
                _=>ItemText.Summary(d,d.value)
            };
        }
    }
}
