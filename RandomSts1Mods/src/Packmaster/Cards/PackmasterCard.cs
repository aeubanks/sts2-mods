using Packmaster.Character;
using Packmaster.Packs;

namespace Packmaster.Cards;

[Pool(typeof(PackmasterCardPool))]
public abstract class PackmasterCard(
    int cost,
    CardType type,
    CardRarity rarity,
    TargetType target,
    bool showInCardLibrary = true)
    : CustomCardModel(cost, type, rarity, target, showInCardLibrary), ICustomTypeTextCard
{
    protected virtual string PortraitKey =>
        System.Text.RegularExpressions.Regex.Replace(GetType().Name, "(?<!^)([A-Z])", "_$1").ToLowerInvariant();

    protected virtual string? VanillaPortraitOverride => null;

    public override string PortraitPath => VanillaPortraitOverride ?? $"res://Packmaster/images/card_portraits/{PortraitKey}.png";
    public override string CustomPortraitPath => VanillaPortraitOverride ?? $"res://Packmaster/images/card_portraits/big/{PortraitKey}.png";

    public override bool CanBeGeneratedInCombat =>
        Rarity is CardRarity.Common or CardRarity.Uncommon or CardRarity.Rare;

    public override bool CanBeGeneratedByModifiers =>
        Rarity is CardRarity.Common or CardRarity.Uncommon or CardRarity.Rare;

    protected bool HasSynergy => PackHelper.HasSynergy(this);

    public virtual IEnumerable<LocString> GetTypeModifiers()
    {
        if (Packmaster.Core.PackmasterCardModifiers.IsRipTextHalf(this))
        {
            var textPlaque = new LocString("gameplay_ui", "PACKMASTER-TEXT_CARD_TYPE");
            if (textPlaque.Exists())
                return [textPlaque];
        }

        var pack = PackRegistry.GetForCard(this);
        if (pack is null)
            return [];

        var packTitle = pack.Title;
        var packName = packTitle.Exists() ? packTitle.GetFormattedText() : pack.Id;
        var plaque = new LocString("gameplay_ui", "PACKMASTER-PACK_CARD_TYPE");
        if (!plaque.Exists())
            return [];

        plaque.Add("Pack", packName);
        return [plaque];
    }
}
