using Packmaster.Character;

namespace Packmaster.Potions;

[Pool(typeof(PackmasterPotionPool))]
public abstract class PackmasterPotion : CustomPotionModel
{
    protected virtual string IconKey => StringHelper.Slugify(GetType().Name).ToLowerInvariant();

    public override string CustomPackedImagePath => $"res://Packmaster/images/potions/{IconKey}.png";
    public override string CustomPackedOutlinePath => $"res://Packmaster/images/potions/{IconKey}_outline.png";
}
