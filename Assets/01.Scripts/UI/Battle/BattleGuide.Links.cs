using System.Collections.Generic;
using System.Linq;
using OZGL4.BattleCore;
using UnityEngine;

namespace GameLab.UI
{
    internal sealed partial class BattleGuide
    {
        readonly List<BagItem> partners=new();
        readonly List<BagItem> readyLinks=new();
        readonly List<BagItem> spentLinks=new();
        InventoryLinks linkView;
        float linksAt;
        bool HasLinks => readyLinks.Count+spentLinks.Count>0 ||
            inspected?.source?.Record.id is 13015 or 13016 or 13017 or 13019 or 13020 or 13024;

        void PrepareLinks(BagItem item,BattlePack pack,int slot)
        {
            linksAt=Time.unscaledTime+.095f;
            if(item.Record.Effect==EffectKey.GamblerDie)
            {
                if(pack.ChosenWeapon(item) is { } chosen)
                    (pack.Spent(item)?spentLinks:readyLinks).Add(chosen);
                return;
            }
            bool reverse=item.Record.category==ItemCategory.Gem;
            if(!reverse && !ItemLinks.Equipment(item))return;

            // 장비는 명패와 같은 결과, 보석은 연결 가능한 장비별로 한 번씩 확인
            if(reverse)
            {
                if(item.Record.Effect==EffectKey.AdjacentAttackBonus)
                {
                    foreach(var gear in ItemLinks.Trace(pack.Inventory,item,blocked: pack.Captured))
                        if(ItemLinks.Direct(gear))partners.Add(gear);
                }
                else
                {
                    foreach(var gear in pack.Inventory.Items)
                        if((ItemLinks.Equipment(gear) || item.Record.id==13024) && !pack.BoundByTree(gear) && Matches(item,gear,pack))partners.Add(gear);
                }
                foreach(var gear in partners)
                {
                    if(pack.SpentFor(item,gear)){spentLinks.Add(gear);continue;}
                    var result=pack.Forecast(gear,slot);
                    if(result.Outcomes.Count==1 && Includes(result.Outcomes[0],gear,item))
                        readyLinks.Add(gear);
                }
            }
            else
            {
                foreach(var gem in pack.Inventory.Items)
                {
                    if(pack.BoundByTree(gem))continue;
                    if(gem.Record.Effect==EffectKey.GamblerDie)
                    {
                        if(pack.ChosenWeapon(gem)==item)
                            (pack.Spent(gem)?spentLinks:readyLinks).Add(gem);
                        continue;
                    }
                    if(gem.Record.category!=ItemCategory.Gem)continue;
                    if(pack.SpentFor(gem,item))
                    {
                        if(Matches(gem,item,pack))spentLinks.Add(gem);
                    }
                    else if(projected!=null && Includes(projected,item,gem))readyLinks.Add(gem);
                }
            }
        }

        static bool Includes(BattlePack.Outcome outcome,BagItem gear,BagItem gem)
        {
            foreach(var step in outcome.Steps)
                if(step.Item==gear && step.Links.Contains(gem))return true;
            return false;
        }

        static bool Matches(BagItem gem,BagItem gear,BattlePack pack) => gem.Record.Effect switch
        {
            EffectKey.AdjacentAttackBonus or EffectKey.ColumnAttackBonus=>pack.Boosts(gem,gear),
            EffectKey.RowBlockBonus=>InventoryActions.Affects(gem,gear),
            _ when gem.Record.id==13021=>ItemLinks.Shot(pack.Inventory,gear,pack.Captured).crystal==gem,
            _ when gem.Record.id is 13015 or 13016 or 13017 or 13019 or 13020 or 13024=>ItemLinks.Contact(gem,gear),
            EffectKey.WedgeAmber=>ItemLinks.Contact(gem,gear),
            EffectKey.EchoPearl or EffectKey.TwinRuby=>ItemLinks.Contact(gem,gear),
            _=>false
        };

        void TwinStatus(BagItem ruby,BattlePack pack)
        {
            if(pack.Spent(ruby)){forecast.End("이번 턴 사용함","다음 턴에 충전");return;}
            if(readyLinks.Count>0)
            {
                var name=readyLinks.Count==1?readyLinks[0].Record.displayName:$"발동 가능 {readyLinks.Count}개";
                forecast.End(name,$"피해 +{ruby.Record.value}");
                return;
            }
            if(!partners.Any(i=>i.Record.id!=partners[0].Record.id))
            {
                forecast.End("다른 무기 필요","서로 다른 무기 2개");
                return;
            }
            forecast.End("첫 공격 대기");
        }

        void ResetLinks()
        {
            ResetRelay();
            HideLinks();
            shots.Clear();
            showPassage=false;
            partners.Clear();
            readyLinks.Clear();
            spentLinks.Clear();
        }

        void HideLinks()
        {
            HideShots();
            if(relayView && relayView.gameObject.activeSelf)relayView.gameObject.SetActive(false);
            if(!linkView || !linkView.enabled)return;
            linkView.Display(grid,null,true);
            if(!grid)return;
            foreach(var v in grid.Items)
                if(v && v.Linked && readyLinks.Contains(v.entry?.source))v.Select(false);
        }

        void PreviewLinks(bool inspecting)
        {
            if(!inspecting){HideLinks();return;}
            if((!HasLinks && shots.Count==0 && relay==null) || Time.unscaledTime<linksAt)return;
            var owner=status.panel.bag.Owner;
            if(!owner || !owner.inventory || !owner.inventory.links)return;
            var material=owner.inventory.links.material;
            if(relay!=null)PreviewRelay(material,root && root.reduceMotion);
            if(shots.Count>0)PreviewShots(material,root && root.reduceMotion);
            if(!HasLinks || linkView && linkView.enabled)return;
            var focus=inspected.source;
            if(!linkView)linkView=InventoryLinks.Attach(grid,material);
            foreach(var v in grid.Items)
            {
                if(!v.isActiveAndEnabled || v.entry?.source==null)continue;
                if(v.entry.source==focus)v.Select(true);
                else if(readyLinks.Contains(v.entry.source))v.Select(true,true);
            }
            linkView.Preview(grid,focus,root && root.reduceMotion,spentLinks);
        }
    }
}
