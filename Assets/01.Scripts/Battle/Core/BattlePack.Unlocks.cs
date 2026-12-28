using System;
using System.Collections.Generic;
using System.Linq;

namespace OZGL4.BattleCore
{
    public sealed partial class BattlePack
    {
        // The forecast uses the same pack. Only committed hits feed this record.
        internal sealed class Deeds
        {
            internal Action<int> reached;
            internal readonly HashSet<int> bosses=new(), goals=new();
            readonly HashSet<int> weapons=new(), weak=new(), jewels=new();
            int potion=-1, perfect=-1, shield, previousTurn=-1;
            BagItem last;
            bool pulled, blocked;

            void Count(int index)
            {
                if(goals.Add(index))reached?.Invoke(index);
            }

            internal void Step(BagItem item,List<BagItem> links,int turn,int gained)
            {
                if(item.Record.category==ItemCategory.Consumable)potion=turn;
                if(ItemLinks.Shield(item))shield+=Math.Max(0,gained);
                foreach(var linked in links)
                    if(linked.Record.category==ItemCategory.Gem && linked.Record.id!=13014)
                        jewels.Add(linked.Record.id);
                if(jewels.Count>=3)Count(8);
            }
            internal void Weak(int slot){if(weak.Add(slot) && weak.Count>=2)Count(5);}
            internal void Pulled(){pulled=true;if(blocked)Count(1);}
            internal void Block(int turn,int absorbed,int damage)
            {
                if(absorbed<=0)return;
                if(damage==0)perfect=turn+1;
                if(shield<=0)return;
                blocked=true;shield=Math.Max(0,shield-absorbed);
                if(pulled)Count(1);
            }
            internal void NextTurn(){shield=0;last=null;}
            internal void Hit(int turn,BagItem item,bool killed,bool exposed,bool flip,bool arrow,int spentEcho,BagInventory bag)
            {
                if(killed && potion==turn)Count(0);
                if(killed && exposed)Count(7);
                if(spentEcho>=2)Count(9);
                if(perfect==turn)Count(10);
                if(item==null || item.Record.category!=ItemCategory.Weapon){last=null;return;}
                if(flip)Count(2);
                if(arrow)Count(3);
                if(weapons.Add(item.Record.FamilyId) && weapons.Count>=3)Count(6);
                if(last!=null && previousTurn==turn && last.Record.FamilyId!=item.Record.FamilyId &&
                   bag.Items.Any(g=>g.Record.category==ItemCategory.Gem && ItemLinks.Touches(g,last) && ItemLinks.Touches(g,item)))
                    Count(4);
                last=item;previousTurn=turn;
            }
        }

        internal Deeds Record {get;set;}
    }
}
