using System;
using System.Linq;
using System.Collections.Generic;

namespace OZGL4.BattleCore
{
    public sealed partial class BattlePack
    {
        BagItem[] GemsAt(int id, BagItem source) => bag.Items
            .Where(g => g.Record.id == id && !BoundByTree(g) && !freshGems.Contains(g) && ItemLinks.Contact(g,source)).ToArray();

        BagItem OpalFor(BagItem item) => item != forge.opalSource && ItemLinks.Direct(item) && !item.Awakened
            ? forge.opals?.FirstOrDefault(g => !BoundByTree(g) && ItemLinks.Diagonal(g,item)) : null;
        BagItem JadeFor(BagItem item) => ItemLinks.CanStagger(item)
            ? forge.jade?.FirstOrDefault(g => !BoundByTree(g) && ItemLinks.Aligned(g,item,true)) : null;
        BagItem CitrineFor(BagItem item) => forge.citrine?.FirstOrDefault(g => !BoundByTree(g) && ItemLinks.Touches(g,item));
        BagItem BloodFor(BagItem item) => forge.bloodGem != null && !BoundByTree(forge.bloodGem) && ItemLinks.Across(forge.bloodGem,forge.bloodSource,item)
            ? forge.bloodGem : null;

        internal bool Charged(BagItem gem) => !BoundByTree(gem) && gem.Record.id switch
        {
            13015 => forge.opals?.Contains(gem) == true,
            13016 => forge.jade?.Contains(gem) == true,
            13019 => forge.moon == gem,
            13020 => forge.bloodGem == gem,
            13024 => forge.citrine?.Contains(gem) == true,
            _ => false
        };

        void ArmCitrine(BagItem bottle, List<BagItem> links)
        {
            if (forge.citrineUsed) return;
            var gems = GemsAt(13024,bottle);
            if (gems.Length == 0) return;
            forge.citrineUsed = true;
            forge.citrine = gems;
            links.AddRange(gems);
        }

        void ArmShield(BagItem item, List<BagItem> links)
        {
            if (!ItemLinks.Shield(item)) return;
            if (item.Record.id == 12008) forge.pin = item;
            if (forge.jadeUsed) return;
            var gems = GemsAt(13016,item);
            if (gems.Length == 0) return;
            forge.jadeUsed = true;
            forge.jade = gems;
            links.AddRange(gems);
        }

        void ApplyGems(BagItem item, int slot, Strike hit, int cost)
        {
            if (!ItemLinks.Direct(item)) return;
            if (cost < RawMana(item) && OpalFor(item) is { } opal && !hit.core)
            {
                hit.beat.discount = true;
                hit.links.Add(opal);
            }
            if (!Condition(slot).Exposed && hit.stagger > 0)
            {
                if (JadeFor(item) is { } jade) { hit.stagger += 2; hit.links.Add(jade); }
                if (!forge.crystalUsed && hit.path.crystal != null)
                {
                    hit.stagger += 2;
                    hit.links.Add(hit.path.crystal);
                }
            }
            if (CitrineFor(item) is { } citrine) { hit.power += 3; hit.links.Add(citrine); }
            if (BloodFor(item) is { } blood) { hit.power += 4; hit.links.Add(blood); }
        }

        void ResolveGems(BagItem item, Strike hit, List<BagItem> links, int rage)
        {
            foreach (var gem in hit.links)
                switch (gem.Record.id)
                {
                    case 13015: forge.opals = null; break;
                    case 13016: forge.jade = null; break;
                    case 13020: forge.bloodGem = forge.bloodSource = null; break;
                    case 13021: forge.crystalUsed = true; break;
                    case 13024: forge.citrine = null; break;
                }
            bool low = item.Record.id switch
            {
                11018 => !forge.dagger && hit.beat.face == 2,
                11024 => !forge.stones && hit.beat.stone == 1,
                11034 => !forge.diceUsed && Wager.red == 1,
                _ => false
            };
            if (low && !forge.opalUsed)
            {
                var gems = GemsAt(13015,item);
                if (gems.Length > 0)
                {
                    forge.opals = gems;
                    forge.opalSource = item;
                    forge.opalUsed = true;
                    links.AddRange(gems);
                }
            }
            if (echo >= 2 && !ItemLinks.LeavesEcho(item) && forge.moon == null)
            {
                forge.moon = bag.Items.FirstOrDefault(g => g.Record.id == 13019 && !BoundByTree(g) && ItemLinks.Aligned(g,item,true));
                if (forge.moon != null) links.Add(forge.moon);
            }
            if (rage < 2) return;
            foreach (var gem in GemsAt(13020,item))
            {
                if (!bag.Items.Any(w => ItemLinks.Across(gem,item,w))) continue;
                forge.bloodSource = item;
                forge.bloodGem = gem;
                forge.bloodUntil = battle.Turn + 1;
                links.Add(gem);
                break;
            }
        }
    }
}
