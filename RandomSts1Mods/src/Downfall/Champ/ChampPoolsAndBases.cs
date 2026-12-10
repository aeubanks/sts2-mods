using Downfall.Champ.Relics;
using Downfall.Core;
using Godot;

namespace Downfall.Champ;

[Pool(typeof(ChampCardPool))]
public abstract class ChampCard(
    int cost,
    CardType type,
    CardRarity rarity,
    TargetType target,
    bool showInCardLibrary = true)
    : DownfallCard(cost, type, rarity, target, showInCardLibrary)
{
    protected override string CharacterKey => TheChamp.CharKey;

    public virtual bool IsFinisher => false;
    public virtual bool IsCombo => false;

    protected override bool IsPlayable =>
        !IsFinisher
        || !IsMutable
        || Owner is null
        || ChampStances.IsInStance(Owner.Creature)
        || Owner.Relics.OfType<SignatureFinisher>().Any(r => r.IsSignatureCard(this));

    protected override bool ShouldGlowGoldInternal =>
        IsFinisher && CombatState is not null && IsPlayable;

    internal static IHoverTip BerserkerHoverTip => new HoverTip(
        new LocString("gameplay_ui", "DOWNFALL-BERSERKER_STANCE_KEYWORD.title"),
        new LocString("gameplay_ui", "DOWNFALL-BERSERKER_STANCE_KEYWORD.description"));

    internal static IHoverTip DefensiveHoverTip => new HoverTip(
        new LocString("gameplay_ui", "DOWNFALL-DEFENSIVE_STANCE_KEYWORD.title"),
        new LocString("gameplay_ui", "DOWNFALL-DEFENSIVE_STANCE_KEYWORD.description"));

    internal static IHoverTip UltimateHoverTip => new HoverTip(
        new LocString("gameplay_ui", "DOWNFALL-ULTIMATE_STANCE_KEYWORD.title"),
        new LocString("gameplay_ui", "DOWNFALL-ULTIMATE_STANCE_KEYWORD.description"));

    internal static IHoverTip FinisherHoverTip => new HoverTip(
        new LocString("gameplay_ui", "DOWNFALL-FINISHER_KEYWORD.title"),
        new LocString("gameplay_ui", "DOWNFALL-FINISHER_KEYWORD.description"));

    internal static IHoverTip ComboHoverTip => new HoverTip(
        new LocString("gameplay_ui", "DOWNFALL-COMBO_KEYWORD.title"),
        new LocString("gameplay_ui", "DOWNFALL-COMBO_KEYWORD.description"));
}

public sealed class ChampCardPool : CustomCardPoolModel
{
    public override string Title => TheChamp.CharacterId;

    public override string BigEnergyIconPath => "res://Downfall/images/champ/charui/big_energy.png";
    public override string TextEnergyIconPath => "res://Downfall/images/champ/charui/text_energy.png";

    public override Color ShaderColor => TheChamp.CharacterColor;
    public override Color DeckEntryCardColor => TheChamp.CharacterColor;

    public override bool IsColorless => false;
}

public sealed class ChampRelicPool : CustomRelicPoolModel
{
    public override Color LabOutlineColor => TheChamp.CharacterColor;

    public override string BigEnergyIconPath => "res://Downfall/images/champ/charui/big_energy.png";
    public override string TextEnergyIconPath => "res://Downfall/images/champ/charui/text_energy.png";
}

public sealed class ChampPotionPool : CustomPotionPoolModel
{
    public override Color LabOutlineColor => TheChamp.CharacterColor;

    public override string BigEnergyIconPath => "res://Downfall/images/champ/charui/big_energy.png";
    public override string TextEnergyIconPath => "res://Downfall/images/champ/charui/text_energy.png";
}

[Pool(typeof(ChampPotionPool))]
public abstract class ChampPotion : DownfallPotion
{
    protected override string CharacterKey => TheChamp.CharKey;
}

public abstract class ChampPower : DownfallPower
{
    protected override string CharacterKey => TheChamp.CharKey;
}

[Pool(typeof(ChampRelicPool))]
public abstract class ChampRelic : DownfallRelic
{
    protected override string CharacterKey => TheChamp.CharKey;
}
