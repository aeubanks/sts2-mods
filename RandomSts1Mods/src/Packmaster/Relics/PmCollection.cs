namespace Packmaster.Relics;

public sealed class PmCollection : PackmasterRelic
{
    public override RelicRarity Rarity => RelicRarity.Shop;
    public override bool HasUponPickupEffect => true;

    public override async Task AfterObtained()
    {
        Flash();
        await PackRelicHelper.OfferRandomPackCardsToDeckAsync(
            Owner,
            new LocString("relics", "PACKMASTER-PM_COLLECTION.selectionScreenPrompt"),
            minSelect: 0,
            maxSelect: int.MaxValue);
    }
}
