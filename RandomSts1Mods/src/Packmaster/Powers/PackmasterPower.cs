namespace Packmaster.Powers;

public abstract class PackmasterPower : CustomPowerModel
{
    protected virtual string IconKey => StringHelper.Slugify(GetType().Name).ToLowerInvariant();

    public override string CustomPackedIconPath => $"res://Packmaster/images/powers/{IconKey}.png";
    public override string CustomBigIconPath => $"res://Packmaster/images/powers/big/{IconKey}.png";

    internal IEnumerable<string> AllIconPaths => [CustomPackedIconPath, CustomBigIconPath];
}
