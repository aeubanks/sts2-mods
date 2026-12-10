using Downfall.Core;
using Downfall.Slimebound.Powers;
using Godot;

namespace Downfall.Slimebound;

[Pool(typeof(SlimeboundCardPool))]
public abstract class SlimeCard(
    int cost,
    CardType type,
    CardRarity rarity,
    TargetType target,
    bool showInCardLibrary = true) : DownfallCard(cost, type, rarity, target, showInCardLibrary)
{
    protected override string CharacterKey => TheSlimeBoss.CharKey;

    public virtual bool IsTackle => false;
    public virtual bool IsLick => false;
    public virtual bool UsesConsumeGlow => false;

    protected override bool ShouldGlowGoldInternal =>
        UsesConsumeGlow
        && CombatState is not null
        && CombatState.HittableEnemies.Any(e => e.IsAlive && e.HasPower<SlimedPower>());

    internal static IHoverTip SplitHoverTip => new HoverTip(
        new LocString("gameplay_ui", "DOWNFALL-SPLIT_KEYWORD.title"),
        new LocString("gameplay_ui", "DOWNFALL-SPLIT_KEYWORD.description"));

    internal static IHoverTip CommandHoverTip => new HoverTip(
        new LocString("gameplay_ui", "DOWNFALL-COMMAND_KEYWORD.title"),
        new LocString("gameplay_ui", "DOWNFALL-COMMAND_KEYWORD.description"));

    internal static IHoverTip AbsorbHoverTip => new HoverTip(
        new LocString("gameplay_ui", "DOWNFALL-ABSORB_KEYWORD.title"),
        new LocString("gameplay_ui", "DOWNFALL-ABSORB_KEYWORD.description"));

    internal static IHoverTip TackleHoverTip => new HoverTip(
        new LocString("gameplay_ui", "DOWNFALL-TACKLE_KEYWORD.title"),
        new LocString("gameplay_ui", "DOWNFALL-TACKLE_KEYWORD.description"));

    internal static IHoverTip ConsumeHoverTip => new HoverTip(
        new LocString("gameplay_ui", "DOWNFALL-CONSUME_KEYWORD.title"),
        new LocString("gameplay_ui", "DOWNFALL-CONSUME_KEYWORD.description"));

    internal static IHoverTip GoopHoverTip => HoverTipFactory.FromPower<SlimedPower>();
    internal static IHoverTip PotencyHoverTip => HoverTipFactory.FromPower<PotencyPower>();
}

[Pool(typeof(SlimeboundPotionPool))]
public abstract class SlimePotion : DownfallPotion
{
    protected override string CharacterKey => TheSlimeBoss.CharKey;
}

public abstract class SlimePower : DownfallPower
{
    protected override string CharacterKey => TheSlimeBoss.CharKey;
}

[Pool(typeof(SlimeboundRelicPool))]
public abstract class SlimeRelic : DownfallRelic
{
    protected override string CharacterKey => TheSlimeBoss.CharKey;
}

public sealed class SlimeboundCardPool : CustomCardPoolModel
{
    public override string Title => TheSlimeBoss.CharacterId;

    public override string BigEnergyIconPath => "res://Downfall/images/slimebound/charui/big_energy.png";
    public override string TextEnergyIconPath => "res://Downfall/images/slimebound/charui/text_energy.png";

    public override Color ShaderColor => TheSlimeBoss.CharacterColor;
    public override Color DeckEntryCardColor => TheSlimeBoss.CharacterColor;

    public override bool IsColorless => false;
}

public sealed class SlimeboundRelicPool : CustomRelicPoolModel
{
    public override Color LabOutlineColor => TheSlimeBoss.CharacterColor;

    public override string BigEnergyIconPath => "res://Downfall/images/slimebound/charui/big_energy.png";
    public override string TextEnergyIconPath => "res://Downfall/images/slimebound/charui/text_energy.png";
}

public sealed class SlimeboundPotionPool : CustomPotionPoolModel
{
    public override Color LabOutlineColor => TheSlimeBoss.CharacterColor;

    public override string BigEnergyIconPath => "res://Downfall/images/slimebound/charui/big_energy.png";
    public override string TextEnergyIconPath => "res://Downfall/images/slimebound/charui/text_energy.png";
}
