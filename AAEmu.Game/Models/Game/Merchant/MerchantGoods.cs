namespace AAEmu.Game.Models.Game.Merchant;

public class MerchantGoods
{
    public uint Id { get; set; } // npcId
    public List<MerchantGoodsItem> Items { get; set; }

    public MerchantGoods(uint npcId)
    {
        Id = npcId;
        Items = [];
    }

    // NOTE: If there is ever a case where one itemTemplate is sold at multiple grades, then this code needs a rework
    public bool SellsItem(uint itemTemplateId)
    {
        foreach (var i in Items)
            if (i.ItemId == itemTemplateId)
                return true;
        return false;
    }

    public void AddItemToStock(uint itemTemplateId, byte itemGrade, byte kindId)
    {
        if (SellsItem(itemTemplateId))
            return;
        Items.Add(new MerchantGoodsItem { ItemId = itemTemplateId, Grade = itemGrade, KindId = kindId });
    }
}

public class MerchantGoodsItem
{
    public uint ItemId;
    public byte Grade;
    public byte KindId;
}
