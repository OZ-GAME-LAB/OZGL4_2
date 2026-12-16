using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameLab.UI
{
    public sealed partial class UiShowcase
    {
        static string Kind(ItemRecord d)=>d.category switch {
            ItemCategory.Gem=>"gem",ItemCategory.Armor when d.effectKey=="Block"=>"shield",
            ItemCategory.Consumable when d.effectKey=="Mana"=>"tonic",
            ItemCategory.Consumable when d.effectKey!="Pierce" && d.effectKey!="Weaken"=>"potion",
            ItemCategory.Weapon=>"blade",_=>"focus"
        };

        BagEntry Equipment(BagItem item,string key,bool costs,int bonus)
        {
            var view=inventory.library.Present(item,root.reduceMotion);
            var data=item.Record;
            view.definition=item.Data;
            view.kind=Kind(data);
            view.id=key;
            view.cost=costs && data.category!=ItemCategory.Gem?data.manaCost:-1;
            view.magnitude=data.value+bonus+item.Enhancement;
            view.detail=InventoryDesk.Describe(data,view.magnitude);
            return view;
        }

        BagEntry[] Samples(UiExample example)
        {
            var list=new BagEntry[example.items.Length];
            for(int i=0;i<list.Length;i++){
                var saved=example.items[i];
                if(!saved.definition || !inventory){list[i]=saved;continue;}
                var item=new BagItem(i+1,saved.definition,saved.position);
                if(saved.tilt==-90)item.ApplyTurn(1,item.Turned(1));
                list[i]=Equipment(item,saved.id,InBattle,0);
            }
            return list;
        }

        void ProjectInventory()
        {
            if(!inventory || active.items==null || active.items.Length==0)return;
            active=active.Copy();
            if(!InBattle || active.mode=="expanded" || !testBag || inventory.Target==null){
                active.items=Samples(active);
                return;
            }
            var live=testBag.Inventory;
            var actions=new InventoryActions(live,null);
            active.cells=new List<Vector2Int>(live.OpenCells).ToArray();
            active.items=new BagEntry[live.Items.Count];
            for(int i=0;i<active.items.Length;i++){
                var it=live.Items[i];
                active.items[i]=Equipment(it,Kind(it.Record)+(i+1),true,actions.Bonus(it));
            }
        }

        public void PreviewGrid(UiExample example,List<Vector2Int> cells)
        {
            if(!Bag || LiveBag)return;
            active=active.Copy();
            active.items=Samples(example);
            active.cells=cells.ToArray();
            arrangement=active.items;
            Bag.grid.Present(cells,null,arrangement,Used(active));
        }
        void PickSlot(int i)
        {
            if(i<active.items.Length)Pick(active.items[i].id);
        }
        void DescribeGear(BagEntry entry)
        {
            if(readout!=null){
                var basic=Array.Find(samples.Resolve("battle").layout,w=>w.key==readout.key);
                readout.Apply(basic,root.style);
                MoveReadout(Bag.Folded?TalkingBag.FoldTravel:0);
            }
            Describe(entry.title+"     마나 "+entry.cost,entry.detail+"    ·    대상 선택");
        }

        // Only the workbench's first dummy has the damage and guard examples.
        void PreviewAction(BagEntry used=null)
        {
            if(!currentPanel.battle)return;
            var loss=currentPanel.battle.previewLoss;
            if(loss)loss.gameObject.SetActive(false);
            if(active.screen!="battle")return;
            bool aim=active.mode=="aim",block=active.mode=="guard";
            if(!aim && !block && active.mode!="motion")return;
            var entry=used??Array.Find(active.items,i=>block?i.kind=="shield":
                aim?i.id==selection:i.definition && i.definition.Data.effectKey is "PhysicalDamage" or "Pierce");
            int power=entry?.magnitude??0;
            if(!aim)Bag.mana.Display(active.limit-(entry?.cost??0),active.limit);
            if(block){
                int hp=previewHP;const int incoming=8;
                currentPanel.battle.defense.text=power.ToString();
                readout.texts[3].text=(hp-Mathf.Max(0,incoming-power)).ToString();
                readout.texts[4].text=$"잿빛 검병 공격 {incoming} · 막는 피해 {Mathf.Min(incoming,power)}";
                return;
            }
            if(entry?.definition && entry.definition.Data.effectKey is not ("PhysicalDamage" or "Pierce"))power=0;
            const int max=24;
            int remaining=Mathf.Max(0,max-power);
            var plate=currentPanel.Find("enemy_nameplate_0");
            if(aim){
                plate.texts[5].gameObject.SetActive(power>0);
                plate.texts[6].text=power>0?$"{remaining} HP":"";
            }else{
                plate.texts[4].text=$"{remaining} / {max}";
                var notice=currentPanel.Find("hud_event_0");
                notice.texts[0].text=entry==null?"":$"{entry.title}  ·  {entry.detail}";
            }
            if(!loss || power<=0)return;
            loss.gameObject.SetActive(true);
            loss.rectTransform.anchorMin=new Vector2((float)remaining/max,0);
            loss.color=aim?Color.white:new Color(.05f,.027f,.036f);
        }
    }
}
