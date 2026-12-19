using System.Linq;
using UnityEngine;

public sealed partial class BagInventory
{
    public bool CanFill(BagItem potion,BagItem pouch) =>
        !IsExpanding && potion!=null && potion.Record.id==14001 &&
        pouch!=null && pouch.Record.Effect==EffectKey.RemedyPouch && pouch.Bottles<pouch.Record.value &&
        potion.CanRemove && items.Contains(potion) && items.Contains(pouch);

    public bool Fill(BagItem potion,BagItem pouch)
    {
        if (!CanFill(potion,pouch)) return false;
        pouch.HealPerBottle=potion.Record.value;
        pouch.Bottles++;
        return Remove(potion);
    }

    internal void DrinkBottle(BagItem pouch)
    {
        if (--pouch.Bottles==0) pouch.HealPerBottle=0;
        NotifyChanged();
    }

    public bool TryPact(bool shopAhead,ItemData pact,Vector2Int spot,ItemData gem)
    {
        if (!shopAhead || !pact || !gem || IsExpanding || pact.Data.Effect!=EffectKey.SealedPact ||
            gem.Data.category!=ItemCategory.Gem || items.Any(x=>x.Record.Effect==EffectKey.SealedPact)) return false;
        using var draft=new Arrangement(this,new[]{pact,gem},2);
        return draft.Pack(draft.Offers[0],spot) && draft.Pack(draft.Offers[1]) && draft.Commit(out _);
    }

    public bool TryToken(bool shopAhead,ItemData token) => shopAhead && token && !IsExpanding &&
        token.Data.Effect==EffectKey.ArenaToken && !items.Any(x=>x.Record.Effect==EffectKey.ArenaToken) &&
        TryAdd(token,out _);

    public void ReleasePacts()
    {
        foreach (var pact in items.Where(i=>i.Record.Effect==EffectKey.SealedPact).ToArray())
        {
            items.Remove(pact);
            ItemRemoved?.Invoke(pact);
            NotifyChanged();
        }
    }
}
